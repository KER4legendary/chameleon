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
        private readonly NetworkVariable<ReleasePose> _release = new NetworkVariable<ReleasePose>();
        private CharacterController _motor;
        private ChameleonController _player;
        private Transform _mouth;
        private NetworkLocomotion _movement;
        private ChameleonCamouflage _mask;
        private PoacherController _hunter;
        public ulong ActorId { get; private set; }
        private double Now => NetworkManager.ServerTime.Time;

        public bool RoundOver => _events && _events.Round && _events.Round.Ended;
        internal ChameleonController Movement => _player;
        internal float Calm => _mask ? _mask.Calmness : 1f;
        public PlayerRole Role => _role.Value;
        public PlayerCaptureState State => _state.Value;
        public bool IsFree => State == PlayerCaptureState.Free;
        public bool Escaping => IsSpawned && IsFree && _release.Value.SafeUntil > Now;
        internal bool CanBeCaught => IsFree && !Escaping && !RoundOver;
        internal ChameleonCamouflage Mask => _mask;
        internal RoundDirector Match => _events ? _events.Round : null;
        public bool Revealed => IsSpawned && _revealUntil.Value > Now;
        public bool BlocksMask => RoundOver || !IsFree || Revealed || (_movement && !_movement.CurrentVersion);
        public uint ReleaseVersion => _release.Value.Version;
        internal Transform RestingTongue => _mouth;
        internal Vector3 Mouth => _mouth ? _mouth.position : Center;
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
            if (IsServer) _role.Value = _hunter ? PlayerRole.Poacher : PlayerRole.Chameleon;
            if (_hunter || !NetworkObject.IsPlayerObject) return;
            Register(OwnerClientId);
        }

        internal void RegisterTutorialTarget()
        {
            if (IsServer && IsSpawned && !NetworkObject.IsPlayerObject && !_hunter)
                Register(TutorialProgress.TargetId);
        }

        private void Register(ulong id)
        {
            ActorId = id;
            _events.Players[ActorId] = this;
            _state.OnValueChanged += Changed;
            _revealUntil.OnValueChanged += RevealChanged;
            _release.OnValueChanged += Released;
            if (!IsFree) Changed(PlayerCaptureState.Free, State);
            else if (!_movement.CurrentVersion) Released(default, _release.Value);
            if (Revealed) _mask.ForceNormal();
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && NetworkObject.IsPlayerObject) _events.Close();
            // The player flag can be cleared before the despawn callback during a rematch.
            if (_hunter) return;
            _state.OnValueChanged -= Changed;
            _revealUntil.OnValueChanged -= RevealChanged;
            _release.OnValueChanged -= Released;
            if (_events.Players.TryGetValue(ActorId, out var current) && current == this)
                _events.Players.Remove(ActorId);
            _motor.enabled = true;
        }

        private void Changed(PlayerCaptureState previous, PlayerCaptureState next)
        {
            _player.StopMotion();
            _motor.enabled = IsFree;
            _mask.ForceNormal();
            if (!IsFree) Follow();
            else _movement.Publish(0, false);
            _events.Publish(ActorId, next);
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
            _revealUntil.Value = 0;
            _state.Value = PlayerCaptureState.Caught;
            return true;
        }

        internal void PublishExit() => _movement.Publish(0, false);

        internal void ServerInspect(MaskTarget target)
        {
            if (!IsServer || !IsSpawned || !IsFree || !_mask || !target || _mask.TargetId != target.TargetId) return;
            if (!_mask.IsProp && (_mask.State != CamoState.Hidden || !target.InReach(Center, _mask.Config.AimDistance))) return;
            _revealUntil.Value = Now + _config.RevealSeconds;
        }

        internal bool ServerCage()
        {
            if (!IsServer || !IsSpawned || State != PlayerCaptureState.Caught) return false;
            _state.Value = PlayerCaptureState.Caged;
            return true;
        }

        internal bool ServerRescue(Vector3 position, float yaw)
        {
            if (!IsServer || !IsSpawned || State != PlayerCaptureState.Caged) return false;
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
            if (!IsServer || rpc.Receive.SenderClientId != OwnerClientId || !NetworkObject.IsPlayerObject || _hunter || !_events.Round) return;
            _events.Round.Execute(this, action, value, aim);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || _hunter || RoundOver || _player.LocalInput == null) return;
            var status = new CaptureStatus { Role = Role, State = State };
            if (Escaping)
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
            if (State == PlayerCaptureState.Caged && _events.Cell) anchor = _events.Cell.Anchor(ActorId);
            if (anchor) transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        }
    }
}
