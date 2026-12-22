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
        private NetworkLocomotion _network;
        private ILocomotionModifier[] _modifiers;
        private ChameleonInput _input;
        private Transform _movementFrame;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;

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
            _network = GetComponent<NetworkLocomotion>();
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
            if (!isActiveAndEnabled || !IsClient || !IsOwner || _input != null)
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
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        public static Vector3 CameraRelativeDirection(Vector2 input, float yaw)
        {
            var axes = Vector2.ClampMagnitude(input, 1f);
            return Quaternion.Euler(0f, yaw, 0f) * new Vector3(axes.x, 0f, axes.y);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || _input == null || Time.deltaTime <= 0f)
                return;

            var dt = Time.deltaTime;
            var direction = CameraRelativeDirection(_input.Move, _movementFrame ? _movementFrame.eulerAngles.y : 0f);
            var sprint = _input.Sprint && direction.sqrMagnitude > 0f;
            var target = direction * ((sprint ? _config.RunSpeed : _config.WalkSpeed) * CurrentSpeedMultiplier);
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, target, _config.Acceleration * dt);
            if (_horizontalVelocity.sqrMagnitude > _config.StopSpeedEpsilon * _config.StopSpeedEpsilon)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(_horizontalVelocity), _config.TurnSpeed * dt);

            if (_motor.isGrounded && _verticalVelocity <= 0f)
                _verticalVelocity = -_config.GroundStickSpeed;
            else
                _verticalVelocity -= _config.Gravity * dt;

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
