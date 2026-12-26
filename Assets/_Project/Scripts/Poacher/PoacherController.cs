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
        private PlayerCapture _inspectedCopy;
        private readonly NetworkVariable<double> _started = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _swingReady = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _inspectReady = new NetworkVariable<double>();
        private readonly NetworkVariable<CaptureAction> _current = new NetworkVariable<CaptureAction>();
        private CaptureAction _action { get => _current.Value; set => _current.Value = value; }
        internal CaptureAction Action => _action;
        private readonly NetworkVariable<bool> _dropBlocked = new NetworkVariable<bool>();
        private byte _sent, _held;
        private bool _dropQueued;

        private struct ToolInput
        {
            public const byte Net = 1, Inspect = 2, Place = 4, Drop = 8;
            public byte Bits;
            public bool NetHeld => (Bits & Net) != 0;
            public bool HoldEyesHeld => (Bits & Inspect) != 0;
            public bool InteractHeld => (Bits & Place) != 0;
            public bool DropPressed => (Bits & Drop) != 0;
            public static ToolInput Read(ChameleonInput local)
            {
                if (local == null) return default;
                return new ToolInput { Bits = (byte)((local.NetHeld ? Net : 0) |
                    (local.HoldEyesHeld ? Inspect : 0) | (local.InteractHeld ? Place : 0) |
                    (local.DropPressed ? Drop : 0)) };
            }
        }

        internal CharacterController Motor => _motor;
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
        private Vector3 Origin => transform.TransformPoint(_motor.center);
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
            _dropBlocked.Value = false;
            ResetAction();
        }

        private void ResetAction()
        {
            _action = CaptureAction.None;
            _inspecting = null;
            _inspectedCopy = null;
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
                rpc.Receive.SenderClientId != OwnerClientId || keys > 15) return;
            _held = (byte)(keys & ~ToolInput.Drop);
            if ((keys & ToolInput.Drop) != 0 && Carrying) _dropQueued = true;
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
            bool near = _events.Cell && _events.Cell.CanPlace(transform.position);
            if (IsServer)
            {
                if (!IsOwner)
                {
                    input.Bits = (byte)(_held | (_dropQueued ? ToolInput.Drop : 0));
                    _dropQueued = false;
                }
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
                Action = _action, Duration = Duration, DropBlocked = _dropBlocked.Value,
                CageDistance = _events.Cell ? Vector3.Distance(transform.position, _events.Cell.transform.position) : 0,
                Remaining = Mathf.Max(0, (float)(_started.Value + Duration - Now)),
                SwingCooldown = Mathf.Max(0, (float)(_swingReady.Value - Now)),
                InspectCooldown = Mathf.Max(0, (float)(_inspectReady.Value - Now))
            });
        }

        // Offer the same inspection hint for real props and copies. Never mark hidden players.
        internal string SearchHint(Vector3 forward)
        {
            if (_action == CaptureAction.Inspect) return "Не отводи взгляд до конца осмотра";
            if (_action == CaptureAction.Swing) return "Удерживай ЛКМ и веди цель";
            // Raising either tool turns the body towards the orbit camera's yaw.
            forward.y = 0;
            forward = forward.normalized;
            foreach (var actor in _events.Players.Values)
            {
                if (!actor || !actor.IsSpawned || !actor.CanBeCaught || actor.Mask.IsProp) continue;
                var delta = actor.transform.position - transform.position;
                if (delta.sqrMagnitude <= _config.Reach * _config.Reach &&
                    CaptureQuery.InCone(forward, delta, _config.ConeDegrees) &&
                    CaptureQuery.Visible(Origin, actor.Center, transform, actor.transform))
                    return Now >= _swingReady.Value ? "ЛКМ   Удерживай для поимки" : "Веди цель до готовности сачка";
            }
            if (Now >= _inspectReady.Value && CaptureQuery.Inspect(transform, Origin, _config, _events, out _, forward))
                return "ПКМ   Удерживай для осмотра предмета";
            return "Слушай шаги • проверь сейф и дорогу к ящику";
        }

        private void Hunt(ToolInput input)
        {
            if (_action == CaptureAction.Swing)
            {
                if (!input.NetHeld)
                {
                    _swing.Cancel();
                    ResetAction();
                }
                else if (Now - _started.Value >= Duration)
                {
                    _swingReady.Value = Now + _config.Swing.Cooldown;
                    ResetAction();
                    var victim = CaptureQuery.Catch(transform, Origin, _config, _events);
                    if (victim && victim.ServerCatch()) _carriedClientId.Value = victim.OwnerClientId;
                }
                return;
            }
            if (_action == CaptureAction.Inspect)
            {
                if (!input.HoldEyesHeld || !_inspecting ||
                    CaptureQuery.Inspect(transform, Origin, _config, _events, out var copy) != _inspecting ||
                    copy != _inspectedCopy)
                    ResetAction();
                else if (Now - _started.Value >= Duration)
                {
                    if (_inspectedCopy) _inspectedCopy.ServerInspect(_inspecting, true);
                    else
                    {
                        foreach (var player in _events.Players.Values)
                            if (player) player.ServerInspect(_inspecting);
                    }
                    _inspectReady.Value = Now + _config.InspectCooldown;
                    ResetAction();
                }
                return;
            }
            if (input.NetHeld && Now >= _swingReady.Value)
                StartAction(CaptureAction.Swing);
            else if (input.HoldEyesHeld && Now >= _inspectReady.Value)
            {
                _inspecting = CaptureQuery.Inspect(transform, Origin, _config, _events, out _inspectedCopy);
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
            if (_dropBlocked.Value && (_player.Motion.PlanarSpeed > _config.StopSpeedEpsilon || input.InteractHeld))
                _dropBlocked.Value = false;
            if (input.DropPressed)
            {
                ServerDrop(CarriedClientId);
                return;
            }
            if (!near || !input.InteractHeld) { ResetAction(); return; }
            if (_action != CaptureAction.Place) StartAction(CaptureAction.Place);
            if (Now - _started.Value < Duration) return;
            if (_events.Cell.TryPlace(victim, transform.position)) _carriedClientId.Value = LobbyState.Nobody;
            ResetAction();
        }

        internal bool ServerDrop(ulong id)
        {
            if (!IsServer || id == LobbyState.Nobody || CarriedClientId != id ||
                !_events.Players.TryGetValue(id, out var victim) || !victim || !victim.IsSpawned) return false;
            ResetAction();
            Physics.SyncTransforms();
            _dropBlocked.Value = !CaptureQuery.FindDrop(transform, Origin, victim.Motor, _config.DropDistance, out var position);
            if (_dropBlocked.Value || !victim.ServerRelease(position, transform.eulerAngles.y)) return false;
            _carriedClientId.Value = LobbyState.Nobody;
            return true;
        }
    }
}
