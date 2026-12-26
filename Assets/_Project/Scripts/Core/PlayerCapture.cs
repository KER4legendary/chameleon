using Chameleon.Camouflage;
using Chameleon.Players;
using Chameleon.Poacher;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Core
{
    [DefaultExecutionOrder(-50), DisallowMultipleComponent, RequireComponent(typeof(ChameleonController))]
    public sealed class PlayerCapture : NetworkBehaviour
    {
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private PoacherConfig _config;
        private readonly NetworkVariable<PlayerRole> _role = new NetworkVariable<PlayerRole>(PlayerRole.Chameleon);
        private readonly NetworkVariable<PlayerCaptureState> _state = new NetworkVariable<PlayerCaptureState>();
        private readonly NetworkVariable<double> _revealUntil = new NetworkVariable<double>();
        private readonly NetworkVariable<double> _cutStarted = new NetworkVariable<double>(-1);
        private readonly NetworkVariable<ReleasePose> _release = new NetworkVariable<ReleasePose>();
        private CharacterController _motor;
        private ChameleonController _player;
        private Transform _mouth;
        private Vector3 _tongueScale;
        private int _strikes;
        internal double NextStrike { get; set; }
        private NetworkLocomotion _movement;
        private ChameleonCamouflage _mask;
        private PoacherController _hunter;
        private bool _held, _sent;
        private ulong _cutVictim = LobbyState.Nobody;
        private double Now => NetworkManager.ServerTime.Time;

        public bool RoundOver => _events && _events.Round && _events.Round.Ended;
        internal ChameleonController Movement => _player;
        internal float Calm => _mask ? _mask.Calmness : 1f;
        public PlayerRole Role => _role.Value;
        public PlayerCaptureState State => _state.Value;
        public bool IsFree => State == PlayerCaptureState.Free;
        public bool Escaping => IsSpawned && IsFree && _release.Value.SafeUntil > Now;
        internal bool Cutting => IsSpawned && IsFree && _cutStarted.Value >= 0;
        internal bool CanBeCaught => IsFree && !Escaping && !RoundOver;
        internal ChameleonCamouflage Mask => _mask;
        internal RoundDirector Match => _events ? _events.Round : null;
        public bool Revealed => IsSpawned && _revealUntil.Value > Now;
        public bool BlocksMask => RoundOver || !IsFree || Revealed || (_movement && !_movement.CurrentVersion);
        public uint ReleaseVersion => _release.Value.Version;
        internal Vector3 Mouth => _mouth ? _mouth.position : Center;

        // A new fly may animate before the previous one hides in the same frame.
        // Only the last visual to finish can restore the model's tongue.
        internal void SetTongueStrike(bool active)
        {
            if (!_mouth) return;
            if (active)
            {
                if (_strikes++ == 0)
                {
                    _tongueScale = _mouth.localScale;
                    _mouth.localScale = _tongueScale * .01f;
                }
            }
            else if (_strikes > 0 && --_strikes == 0) _mouth.localScale = _tongueScale;
        }
        internal Vector3 Center => transform.TransformPoint(_motor.center);
        internal CharacterController Motor => _motor;

        private void Awake()
        {
            _motor = GetComponent<CharacterController>();
            var rig = GetComponent<ChameleonRig>();
            if (rig) _mouth = rig.Tongue;
            _player = GetComponent<ChameleonController>();
            _movement = GetComponent<NetworkLocomotion>();
            _mask = GetComponent<ChameleonCamouflage>();
            _hunter = GetComponent<PoacherController>();
        }

        public override void OnNetworkSpawn()
        {
            NextStrike = 0;
            if (IsServer) _role.Value = _hunter ? PlayerRole.Poacher : PlayerRole.Chameleon;
            if (_hunter) return;
            _events.Players[OwnerClientId] = this;
            _state.OnValueChanged += Changed;
            _revealUntil.OnValueChanged += RevealChanged;
            _release.OnValueChanged += Released;
            if (!IsFree) Changed(PlayerCaptureState.Free, State);
            else if (!_movement.CurrentVersion) Released(default, _release.Value);
            if (Revealed) _mask.ForceNormal();
        }

        public override void OnNetworkDespawn()
        {
            if (_strikes > 0 && _mouth) _mouth.localScale = _tongueScale;
            _strikes = 0;
            if (IsOwner && NetworkObject.IsPlayerObject) _events.Close();
            if (_hunter) return;
            _state.OnValueChanged -= Changed;
            _revealUntil.OnValueChanged -= RevealChanged;
            _release.OnValueChanged -= Released;
            if (_events.Players.TryGetValue(OwnerClientId, out var current) && current == this)
                _events.Players.Remove(OwnerClientId);
            _motor.enabled = true;
            _held = _sent = false;
        }

        private void Changed(PlayerCaptureState previous, PlayerCaptureState next)
        {
            _player.StopMotion();
            _motor.enabled = IsFree;
            _mask.ForceNormal();
            if (!IsFree) Follow();
            else _movement.Publish(0, false);
            _events.Publish(OwnerClientId, next);
        }

        private void Released(ReleasePose previous, ReleasePose pose)
        {
            _mask.ForceNormal();
            _motor.enabled = false;
            transform.SetPositionAndRotation(pose.Position, Quaternion.Euler(0, pose.Yaw, 0));
            _motor.enabled = IsFree;
            if (IsFree) _movement.Publish(0, false);
        }

        private void RevealChanged(double previous, double until)
        {
            if (until > Now) _mask.ForceNormal();
        }

        internal bool ServerCatch()
        {
            if (!IsServer || !IsSpawned || !CanBeCaught || Role != PlayerRole.Chameleon)
                return false;
            CancelCut();
            _revealUntil.Value = 0;
            _state.Value = PlayerCaptureState.Caught;
            return true;
        }

        internal void ServerInspect(MaskTarget target, bool inspectingCopy = false)
        {
            if (!IsServer || !IsSpawned || !IsFree || !_mask || _mask.State != CamoState.Hidden ||
                _mask.TargetId != target.TargetId) return;
            // In Camp the hunter must track the actual copy. Checking the original
            // only reveals nearby, material-based camouflage in the test scenes.
            if (inspectingCopy != _mask.IsProp) return;
            if (!inspectingCopy && !target.InReach(Center, _mask.Config.AimDistance)) return;
            _revealUntil.Value = Now + _config.RevealSeconds;
        }

        internal bool ServerCage()
        {
            if (!IsServer || !IsSpawned || State != PlayerCaptureState.Caught) return false;
            _state.Value = PlayerCaptureState.Caged;
            return true;
        }

        internal bool ServerRelease(Vector3 position, float yaw)
        {
            if (!IsServer || !IsSpawned || State != PlayerCaptureState.Caught) return false;
            return FreeAt(position, yaw);
        }

        internal bool ServerRescue(Vector3 position, float yaw)
        {
            if (!IsServer || !IsSpawned || State != PlayerCaptureState.Caged) return false;
            return FreeAt(position, yaw);
        }

        private bool FreeAt(Vector3 position, float yaw)
        {
            _release.Value = new ReleasePose { Position = position, Yaw = yaw, Version = ReleaseVersion + 1, SafeUntil = Now + _config.EscapeSeconds };
            _state.Value = PlayerCaptureState.Free;
            return true;
        }

        internal void Send(RoundCommand action, int value = 0, Vector3 aim = default)
        {
            if (IsSpawned && IsOwner && !_hunter) ActionRpc(action, value, aim);
        }

        [Rpc(SendTo.Server)]
        private void ActionRpc(RoundCommand action, int value, Vector3 aim, RpcParams rpc = default)
        {
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId || _hunter || !_events.Round) return;
            _events.Round.Execute(this, action, value, aim);
        }

        // No victim ID or client time crosses the wire. Resolve and time the attempt on the host.
        [Rpc(SendTo.Server)]
        private void CutRpc(bool held, RpcParams rpc = default)
        {
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId || _hunter) return;
            _held = held && IsFree;
            if (!_held) CancelCut();
        }

        private void CancelCut()
        {
            _cutStarted.Value = -1;
            _cutVictim = LobbyState.Nobody;
            _held = false;
        }

        private bool CanCut(PoacherController hunter) => IsFree && hunter && hunter.Carrying &&
            CaptureQuery.InCone(-hunter.transform.forward, transform.position - hunter.transform.position, _config.CutArc) &&
            Vector3.Distance(Center, hunter.CarryAnchor.position) <= _config.CutReach &&
            CaptureQuery.Visible(Center, hunter.CarryAnchor.position, transform, hunter.transform);

        private void UpdateCut()
        {
            var hunter = _events.Hunter;
            if (!CanCut(hunter) || (_cutVictim != LobbyState.Nobody && _cutVictim != hunter.CarriedClientId))
            {
                _cutStarted.Value = -1;
                _cutVictim = LobbyState.Nobody;
                return;
            }
            if (_cutStarted.Value < 0)
            {
                _cutVictim = hunter.CarriedClientId;
                _cutStarted.Value = Now;
            }
            if (Now - _cutStarted.Value < _config.CutSeconds) return;
            // Stay armed while held when a tree or another player blocks all drop points.
            if (hunter.ServerDrop(_cutVictim)) CancelCut();
        }

        private void Update()
        {
            if (!IsSpawned || _hunter || RoundOver) return;
            if (IsServer && _held) UpdateCut();
            if (!IsOwner || _player.LocalInput == null) return;
            bool held = IsFree && _player.LocalInput.CutHeld;
            if (_sent != held)
            {
                _sent = held;
                CutRpc(held);
            }

            var status = new CaptureStatus { Role = Role, State = State, InRange = CanCut(_events.Hunter) };
            if (_cutStarted.Value >= 0)
            {
                status.Action = CaptureAction.Cut;
                status.Duration = _config.CutSeconds;
                status.Remaining = Mathf.Max(0, (float)(_cutStarted.Value + status.Duration - Now));
            }
            else if (Escaping)
            {
                status.Action = CaptureAction.Escape;
                status.Duration = _config.EscapeSeconds;
                status.Remaining = (float)(_release.Value.SafeUntil - Now);
            }
            else if (Revealed)
            {
                status.Action = CaptureAction.Reveal;
                status.Duration = _config.RevealSeconds;
                status.Remaining = (float)(_revealUntil.Value - Now);
            }
            _events.Show(status);
        }

        // Keep the NetworkObject at its scene root. The anchors need no NetworkObject and
        // arrive in arbitrary order at late join. Follow before the orbit camera runs.
        private void LateUpdate()
        {
            if (IsSpawned && !IsFree) Follow();
        }

        private void Follow()
        {
            Transform anchor = null;
            if (State == PlayerCaptureState.Caught && _events.Hunter) anchor = _events.Hunter.CarryAnchor;
            if (State == PlayerCaptureState.Caged && _events.Cell) anchor = _events.Cell.Anchor(OwnerClientId);
            if (anchor) transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        }
    }
}
