using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent, RequireComponent(typeof(ChameleonController), typeof(CharacterController))]
    public sealed class ChameleonCalmness : NetworkBehaviour, ICalmnessSource, ILocomotionModifier
    {
        [SerializeField] private CalmnessConfig _config;
        private readonly NetworkVariable<byte> _encoded = new NetworkVariable<byte>(byte.MaxValue,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private ChameleonController _player;
        private CharacterController _motor;
        private float _precise;
        private bool _hasLocalState;
        private bool Controls => IsSpawned && IsClient && IsOwner && _hasLocalState;

        public CalmnessConfig Config => _config;
        public float Calmness => Controls || !IsSpawned ? _precise : Decode(_encoded.Value);
        public byte EncodedCalmness => _encoded.Value;
        public bool IsHoldingBreath => Controls && (_motor.enabled || (_player.Capture && _player.Capture.Mask.IsProp)) && _player.LocalInput?.BreathHeld == true;
        public float SpeedMultiplier => IsHoldingBreath ? _config.BreathMoveMultiplier : 1f;

        private void Awake()
        {
            _player = GetComponent<ChameleonController>();
            _motor = GetComponent<CharacterController>();
            _precise = _config ? Mathf.Clamp01(_config.StartCalmness) : 1f;
            if (!_config) { Debug.LogError("Player requires a CalmnessConfig.", this); enabled = false; }
        }
        public override void OnNetworkSpawn()
        {
            _hasLocalState = IsClient && IsOwner && NetworkObject.IsPlayerObject && _config;
            if (!_hasLocalState) return;
            _precise = Mathf.Clamp01(_config.StartCalmness);
            Publish();
        }
        public override void OnGainedOwnership()
        {
            if (_hasLocalState || !IsSpawned || !IsClient || !NetworkObject.IsPlayerObject || !_config) return;
            _precise = Decode(_encoded.Value);
            _hasLocalState = true;
        }
        public override void OnLostOwnership() => _hasLocalState = false;
        public override void OnNetworkDespawn() => _hasLocalState = false;

        public static byte Encode(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * byte.MaxValue);
        public static float Decode(byte value) => value / (float)byte.MaxValue;

        public static float Advance(float current, float distance, bool held, float deltaTime, CalmnessConfig config)
        {
            current = Mathf.Clamp01(current);
            if (held || deltaTime <= 0f) return current;
            distance = Mathf.Max(0f, distance);
            float rate = distance < config.Radius
                ? -config.DrainRate * (1f - distance / config.Radius)
                : config.RecoveryRate;
            return Mathf.Clamp01(current + rate * deltaTime);
        }

        private void Update()
        {
            if (!Controls) return;
            bool held = IsHoldingBreath;
            if (held) return; // Freeze both directions; keep the owner's exact float even across a network tick.
            var origin = transform.TransformPoint(_motor.center);
            float distance = LocalThreats.TryGetNearest(origin, out var threat)
                ? Vector3.Distance(origin, threat.Position) : float.PositiveInfinity;
            _precise = Advance(_precise, distance, false, Time.deltaTime, _config);
            Publish();
        }
        private void Publish()
        {
            byte next = Encode(_precise);
            if (_encoded.Value != next) _encoded.Value = next;
        }
    }
}
