using Chameleon.Poacher;
using Chameleon.Core;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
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
        private float _verticalVelocity;
        private readonly Chameleon.Camouflage.PropMotion _props = new Chameleon.Camouflage.PropMotion();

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

        public override void OnNetworkSpawn() => UpdateInputOwnership();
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
            _network.Publish(0, false);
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
            _verticalVelocity = 0f;
            _props.Reset();
        }

        public static Vector3 CameraRelativeDirection(Vector2 input, float yaw)
        {
            var axes = Vector2.ClampMagnitude(input, 1f);
            return Quaternion.Euler(0f, yaw, 0f) * new Vector3(axes.x, 0f, axes.y);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || !_motor.enabled || (_capture && _capture.RoundOver) || _input == null || Time.deltaTime <= 0f)
                return;

            var dt = Time.deltaTime;
            if (Riding) { Ride(dt); return; }
            var direction = CameraRelativeDirection(_input.Move, _movementFrame ? _movementFrame.eulerAngles.y : 0f);
            var sprint = _input.Sprint && (!_hunter || !_hunter.Carrying) && direction.sqrMagnitude > 0f;
            var target = direction * ((sprint ? _config.RunSpeed : _config.WalkSpeed) * CurrentSpeedMultiplier);
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, target, _config.Acceleration * dt);
            // With a tool raised the hunter can aim while stationary or backing away.
            bool aiming = _hunter && !_hunter.Carrying && _movementFrame &&
                (_input.MaskHeld || _input.HoldEyesHeld);
            if (aiming)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.Euler(0, _movementFrame.eulerAngles.y, 0), _config.TurnSpeed * dt);
            else if (_horizontalVelocity.sqrMagnitude > _config.StopSpeedEpsilon * _config.StopSpeedEpsilon)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(_horizontalVelocity), _config.TurnSpeed * dt);

            if (_motor.isGrounded && _verticalVelocity <= 0f)
                _verticalVelocity = -_config.GroundStickSpeed;
            else
                _verticalVelocity -= _config.Gravity * dt;

            if (_capture && _capture.Mask)
                _props.Drive(_capture.Mask, direction, dt, ref _horizontalVelocity, ref _verticalVelocity);
            var before = transform.position;
            _motor.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * dt);
            var delta = transform.position - before;
            var speed = new Vector2(delta.x, delta.z).magnitude / dt;
            if (speed < _config.StopSpeedEpsilon)
                speed = 0f;
            _network.Publish(speed, sprint && speed > 0f);
        }
    }
}
