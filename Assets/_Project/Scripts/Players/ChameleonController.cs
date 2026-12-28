using Chameleon.Poacher;
using Chameleon.Core;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
    // A held Shift cannot toggle sprint on and off on alternating frames at zero.
    public struct SprintReserve
    {
        public float Level { get; private set; }
        public bool Exhausted { get; private set; }
        public static SprintReserve Full => new SprintReserve { Level = 1 };

        public void Step(ChameleonConfig config, bool running, float dt)
        {
            if (dt <= 0) return;
            Level = Mathf.Clamp01(Level + dt * (running ? -config.SprintDrain : config.RestRecovery));
            if (Level <= 0) Exhausted = true;
            else if (Level >= config.ResumeSprint) Exhausted = false;
        }
    }

    // Move the capsule once per frame. Resolve floor and ceiling contacts from that same move.
    public struct JumpMotion
    {
        public VerticalPhase Phase { get; private set; }
        private float _velocity;

        public float Displacement(ChameleonConfig config, bool grounded, bool pressed, float dt)
        {
            if (grounded && Phase == VerticalPhase.Grounded)
            {
                if (!pressed) return -config.GroundStickSpeed * dt;
                _velocity = Mathf.Sqrt(2 * config.Gravity * config.JumpHeight);
                Phase = VerticalPhase.Rising;
            }
            float distance = (_velocity - .5f * config.Gravity * dt) * dt;
            _velocity -= config.Gravity * dt;
            return distance;
        }

        public void Resolve(CollisionFlags collisions, ChameleonConfig config)
        {
            if ((collisions & CollisionFlags.Above) != 0 && _velocity > 0) _velocity = 0;
            if ((collisions & CollisionFlags.Below) != 0 && _velocity <= 0)
            {
                _velocity = 0;
                Phase = VerticalPhase.Grounded;
            }
            // Ignore momentary losses of contact on stairs and uneven ground.
            else if (_velocity <= 0 && (Phase == VerticalPhase.Rising || _velocity < -config.GroundStickSpeed))
                Phase = VerticalPhase.Falling;
        }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(NetworkLocomotion))]
    public sealed class ChameleonController : NetworkBehaviour
    {
        [SerializeField] private ChameleonConfig _config;
        private CharacterController _motor;
        private PoacherController _hunter;
        private PlayerCapture _capture;
        private NetworkLocomotion _network;
        internal CharacterStride Stride { get; private set; }
        private ILocomotionModifier[] _modifiers;
        private ChameleonInput _input;
        private Transform _movementFrame;
        private Vector3 _horizontalVelocity;
        private JumpMotion _jump;
        internal PlayerCapture Capture => _capture;
        internal bool Sheltered => _capture && _capture.Mask && _capture.Mask.IsProp;
        internal bool HoldingBreath => _input?.BreathHeld(Sheltered) == true;

        private SprintReserve _reserve;
        public float Stamina => _reserve.Level;
        public bool Exhausted => _reserve.Exhausted;
        internal PoacherController Hunter => _hunter;
        internal float AimPitch => _hunter && _movementFrame ? Mathf.DeltaAngle(0, _movementFrame.eulerAngles.x) : 0;
        public ChameleonConfig Config => _config;
        public LocomotionSnapshot Motion => _network.Motion;
        public ChameleonInput LocalInput => _input;
        public float CurrentSpeedMultiplier
        {
            get
            {
                float combined = 1f;
                if (_modifiers == null) return combined;
                foreach (var modifier in _modifiers)
                {
                    if (modifier is Behaviour b && (!b || !b.isActiveAndEnabled)) continue;
                    combined *= Mathf.Max(0f, modifier.SpeedMultiplier);
                }
                return combined;
            }
        }
        public void SetMovementFrame(Transform frame) => _movementFrame = frame;

        private void Awake()
        {
            _motor = GetComponent<CharacterController>();
            _hunter = GetComponent<PoacherController>();
            _capture = GetComponent<PlayerCapture>();
            _network = GetComponent<NetworkLocomotion>();
            Stride = GetComponent<CharacterStride>();
            _modifiers = GetComponents<ILocomotionModifier>();
        }

        public override void OnNetworkSpawn()
        {
            _reserve = SprintReserve.Full;
            UpdateInputOwnership();
        }
        public override void OnGainedOwnership() => UpdateInputOwnership();
        public override void OnLostOwnership() => ReleaseInput();
        public override void OnNetworkDespawn() => ReleaseInput();
        private void OnEnable() { if (IsSpawned) UpdateInputOwnership(); }
        private void OnDisable() => ReleaseInput();

        private void UpdateInputOwnership()
        {
            if (!isActiveAndEnabled || !IsClient || !IsOwner || !NetworkObject.IsPlayerObject || _input != null)
                return;
            if (!_config)
            {
                Debug.LogError("Player requires a ChameleonConfig.", this);
                return;
            }
            _input = new ChameleonInput();
            _input.Enable();
            ChameleonOrbitCamera.RegisterOwner(this);
        }

        private void ReleaseInput()
        {
            ChameleonOrbitCamera.ReleaseOwner(this);
            _input?.Dispose();
            _input = null;
            _movementFrame = null;
            StopMotion();
        }

        private Vector3 _approach, _waypoint, _landing;
        private bool _align;
        private float _ropeSpeed, _ropeTimeout;
        internal bool Riding => _ropeSpeed > 0 && Time.time <= _ropeTimeout;
        internal void StartRide(bool up, Vector3 deck, Vector3 end, float speed)
        {
            if ((!IsOwner && !IsServer) || !_motor.enabled || Riding) return;
            StopMotion();
            if (IsOwner && _capture && _capture.Mask) _capture.Mask.CancelMask();
            _waypoint = deck + (up ? new Vector3(-1.24f,3.08f,-2.46f) : new Vector3(1.36f,3.08f,-2.46f));
            _align = up;
            _approach = new Vector3(_waypoint.x, transform.position.y, _waypoint.z);
            _landing = end;
            _ropeSpeed = speed;
            _ropeTimeout = Time.time + 12 / speed;
        }

        private void Ride(float dt)
        {
            var delta = (_align ? _approach : _waypoint) - transform.position;
            _motor.Move(Vector3.ClampMagnitude(delta, _ropeSpeed * dt));
            _network.Publish(0, false, VerticalPhase.Rope);
            if (_align)
            {
                _align = (_approach - transform.position).sqrMagnitude > .012f;
                return;
            }
            if ((_waypoint - transform.position).sqrMagnitude > .018f) return;
            if (_waypoint == _landing) _ropeSpeed = 0;
            _waypoint = _landing;
        }

        internal void StopMotion()
        {
            _ropeSpeed = 0;
            _horizontalVelocity = Vector3.zero;
            _jump = default;
        }

        // Play transient actions only after the server has accepted them.
        internal void Gesture(bool photo, Vector3 aim)
        {
            if (IsServer && IsSpawned)
                GestureRpc(photo, aim, NetworkManager.ServerTime.Time);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void GestureRpc(bool photo, Vector3 aim, double start, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId || !Stride) return;
            Stride.Gesture(photo, aim, start);
        }

        public static Vector3 CameraRelativeDirection(Vector2 input, float yaw)
        {
            var axes = Vector2.ClampMagnitude(input, 1f);
            return Quaternion.Euler(0f, yaw, 0f) * new Vector3(axes.x, 0f, axes.y);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || (_capture && _capture.RoundOver) || _input == null || Time.deltaTime <= 0f)
                return;

            var dt = Time.deltaTime;
            if (!_motor.enabled || Sheltered || Riding)
            {
                if (!_hunter) _reserve.Step(_config, false, dt);
                if (_motor.enabled && Riding) Ride(dt);
                return;
            }
            var direction = CameraRelativeDirection(_input.Move, _movementFrame ? _movementFrame.eulerAngles.y : 0f);
            var sprint = _input.Sprint && (_hunter ? !_hunter.Carrying : !Exhausted) && direction.sqrMagnitude > 0f;
            var target = direction * ((sprint ? _config.RunSpeed : _config.WalkSpeed) * CurrentSpeedMultiplier);
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, target, _config.Acceleration * dt);
            if (_hunter && _movementFrame)
                transform.rotation = Quaternion.Euler(0, _movementFrame.eulerAngles.y, 0);
            else if (_horizontalVelocity.sqrMagnitude > _config.StopSpeedEpsilon * _config.StopSpeedEpsilon)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(_horizontalVelocity), _config.TurnSpeed * dt);

            float vertical = _jump.Displacement(_config, _motor.isGrounded, _input.JumpPressed, dt);
            var before = transform.position;
            var collisions = _motor.Move(_horizontalVelocity * dt + Vector3.up * vertical);
            _jump.Resolve(collisions, _config);
            var delta = transform.position - before;
            var speed = new Vector2(delta.x, delta.z).magnitude / dt;
            if (speed < _config.StopSpeedEpsilon)
                speed = 0f;
            bool running = sprint && speed > 0;
            if (!_hunter) _reserve.Step(_config, running, dt);
            _network.Publish(speed, running, _jump.Phase);
        }
    }
}
