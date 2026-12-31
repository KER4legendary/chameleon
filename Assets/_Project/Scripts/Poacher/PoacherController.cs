using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Poacher
{
    [DisallowMultipleComponent, RequireComponent(typeof(ChameleonController), typeof(NetSwing))]
    public sealed class PoacherController : NetworkBehaviour, IThreatSource, ILocomotionModifier
    {
        [SerializeField] private PoacherConfig _config;
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private Transform _aimPoint, _carryAnchor;
        private readonly NetworkVariable<ulong> _carriedClientId = new NetworkVariable<ulong>(LobbyState.Nobody);
        private ChameleonController _player;
        private CharacterController _motor;
        private NetSwing _swing;
        private MaskTarget _inspecting;
        private readonly NetworkVariable<double> _started = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _swingReady = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _inspectReady = new NetworkVariable<double>();
        private readonly NetworkVariable<CaptureAction> _current = new NetworkVariable<CaptureAction>();
        private CaptureAction _action { get => _current.Value; set => _current.Value = value; }
        internal CaptureAction Action => _action;
        private byte _sent, _held;

        private struct ToolInput
        {
            public const byte Net = 1, Inspect = 2, Place = 4;
            public byte Bits;
            public bool MaskHeld => (Bits & Net) != 0;
            public bool HoldEyesHeld => (Bits & Inspect) != 0;
            public bool InteractHeld => (Bits & Place) != 0;
            public static ToolInput Read(ChameleonInput local)
            {
                if (local == null) return default;
                return new ToolInput { Bits = (byte)((local.MaskHeld ? Net : 0) |
                    (local.HoldEyesHeld ? Inspect : 0) | (local.InteractHeld ? Place : 0)) };
            }
        }

        internal CharacterController Motor => _motor;
        internal SwingPose SwingPose => _swing.Pose;
        internal PoacherConfig Config => _config;
        public Transform CarryAnchor => _carryAnchor;
        public ulong CarriedClientId => _carriedClientId.Value;
        public bool Carrying => CarriedClientId != LobbyState.Nobody;
        public Vector3 Position => _aimPoint.position;
        internal ChameleonController Movement => _player;
        public bool IsSuspicious => IsSpawned && ((_events.Round && _events.Round.Suspicious) || _swing.Active || Carrying);
        public float SpeedMultiplier => !Carrying ? 1f : _config.CarryMultiplier;
        public PoacherState State => _action == CaptureAction.Place ? PoacherState.Placing :
            Carrying ? PoacherState.Carrying :
            _action == CaptureAction.Swing ? PoacherState.Swinging : PoacherState.Idle;
        private Vector3 Aim
        {
            get
            {
                var input = _player.Motion;
                float pitch = IsOwner ? _player.AimPitch : input.Pitch;
                return Quaternion.Euler(Mathf.Clamp(pitch, _config.MinPitch, _config.MaxPitch),
                    IsOwner ? transform.eulerAngles.y : input.Yaw, 0) * Vector3.forward;
            }
        }
        internal Vector3 Origin => transform.TransformPoint(_motor.center);
        private double Now => NetworkManager.ServerTime.Time;
        private float Duration
        {
            get
            {
                switch (_action)
                {
                    case CaptureAction.Swing: return _config.Swing.Windup;
                    case CaptureAction.Inspect: return _config.InspectSeconds;
                    case CaptureAction.Place: return _config.Cage.PlaceSeconds;
                    default: return 0;
                }
            }
        }

        private void Awake()
        {
            _player = GetComponent<ChameleonController>();
            _motor = GetComponent<CharacterController>();
            _swing = GetComponent<NetSwing>();
        }

        private void OnEnable() { if (Application.isPlaying) LocalThreats.Register(this); }
        private void OnDisable() => LocalThreats.Unregister(this);

        public override void OnNetworkSpawn()
        {
            _events.Hunter = this;
            if (IsServer) NetworkManager.OnClientDisconnectCallback += Disconnect;
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= Disconnect;
            if (_events.Hunter == this) _events.Hunter = null;
        }

        private void Disconnect(ulong id)
        {
            if (!IsServer || !IsSpawned || id == LobbyState.Nobody || id != CarriedClientId) return;
            _carriedClientId.Value = LobbyState.Nobody;
            ResetAction();
        }

        private void ResetAction()
        {
            _action = CaptureAction.None;
            _inspecting = null;
        }

        private void StartAction(CaptureAction action)
        {
            _started.Value = Now;
            _action = action;
            if (action == CaptureAction.Swing) _swing.Begin(_started.Value);
        }

        // A remote hunter sends button changes only. The server chooses all victims, distances
        // and times, and publishes cooldowns and progress to the owner.
        [Rpc(SendTo.Server)]
        private void ToolRpc(byte keys, RpcParams rpc = default)
        {
            if (!IsServer || !IsSpawned || !NetworkObject.IsPlayerObject ||
                rpc.Receive.SenderClientId != OwnerClientId || keys > 7) return;
            _held = keys;
        }

        private void Update()
        {
            if (!IsSpawned || !NetworkObject.IsPlayerObject) return;
            if (_events.Round && _events.Round.Ended)
            {
                if (IsServer)
                {
                    if (_action == CaptureAction.Swing) _swing.Cancel();
                    ResetAction();
                }
                return;
            }
            var input = IsOwner ? ToolInput.Read(_player.LocalInput) : default;
            if (IsOwner && !IsServer && _sent != input.Bits)
            {
                _sent = input.Bits;
                ToolRpc(_sent);
            }
            bool near = Carrying && _events.Cell && _events.Cell.CanPlace(transform.position);
            if (IsServer)
            {
                if (!IsOwner) input.Bits = _held;
                if (Carrying) Carry(input, near);
                else if (_events.Round && _events.Round.Guarded)
                {
                    if (_action == CaptureAction.Swing) _swing.Cancel();
                    ResetAction();
                }
                else Hunt(input);
            }
            if (!IsOwner) return;

            _events.Show(new CaptureStatus
            {
                Role = PlayerRole.Poacher, Carrying = Carrying, InRange = near,
                Action = _action, Duration = Duration,
                CageDistance = _events.Cell ? Vector3.Distance(transform.position, _events.Cell.transform.position) : 0,
                Remaining = Mathf.Max(0, (float)(_started.Value + Duration - Now)),
                SwingCooldown = Mathf.Max(0, (float)(_swingReady.Value - Now)),
                InspectCooldown = Mathf.Max(0, (float)(_inspectReady.Value - Now))
            });
        }

        private void Hunt(ToolInput input)
        {
            if (_action == CaptureAction.Swing)
            {
                if (!input.MaskHeld)
                {
                    _swing.Cancel();
                    ResetAction();
                }
                else if (Now - _started.Value >= Duration)
                {
                    _swingReady.Value = Now + _config.Swing.Cooldown;
                    ResetAction();
                    var victim = CaptureQuery.Catch(transform, Origin, _config, _events, Aim);
                    if (victim && victim.ServerCatch()) _carriedClientId.Value = victim.ActorId;
                }
                return;
            }
            if (_action == CaptureAction.Inspect)
            {
                if (!input.HoldEyesHeld || !_inspecting ||
                    CaptureQuery.Inspect(transform, Origin, _config, Aim) != _inspecting)
                    ResetAction();
                else if (Now - _started.Value >= Duration)
                {
                    foreach (var player in _events.Players.Values)
                        if (player) player.ServerInspect(_inspecting);
                    if (_events.Round) _events.Round.Tutorial?.Credit(TutorialStep.Inspect);
                    _inspectReady.Value = Now + _config.InspectCooldown;
                    ResetAction();
                }
                return;
            }
            if (input.MaskHeld && Now >= _swingReady.Value)
                StartAction(CaptureAction.Swing);
            else if (input.HoldEyesHeld && Now >= _inspectReady.Value)
            {
                _inspecting = CaptureQuery.Inspect(transform, Origin, _config, Aim);
                if (_inspecting) StartAction(CaptureAction.Inspect);
            }
        }

        private void Carry(ToolInput input, bool near)
        {
            if (!_events.Players.TryGetValue(CarriedClientId, out var victim) || !victim || !victim.IsSpawned)
            {
                Disconnect(CarriedClientId);
                return;
            }
            if (!near || !input.InteractHeld) { ResetAction(); return; }
            if (_action != CaptureAction.Place) StartAction(CaptureAction.Place);
            if (Now - _started.Value < Duration) return;
            if (_events.Cell.TryPlace(victim, transform.position)) _carriedClientId.Value = LobbyState.Nobody;
            ResetAction();
        }
    }
}
