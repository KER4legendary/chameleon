using System;
using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent, RequireComponent(typeof(CamouflageAim), typeof(CharacterController))]
    public sealed class ChameleonCamouflage : NetworkBehaviour, ICamouflage, ILocomotionModifier
    {
        // Camp uses a server-owned charge. Boot and Glade retain their isolated tint exercises.
        private readonly NetworkVariable<DisguiseCharge> _charge = new NetworkVariable<DisguiseCharge>();
        private bool InCamp => _capture && _capture.Match;
        public float SecondsLeft => IsSpawned ? _charge.Value.Remaining(NetworkManager.ServerTime.Time) : 0f;
        internal DisguiseCharge Charge => _charge.Value;
        internal bool IsProp => InCamp && State == CamoState.Hidden;
        internal float Settle => Mathf.Clamp01((float)(NetworkManager.ServerTime.Time - _charge.Value.StartedAt) /
            Config.PropSettleSeconds);

        private readonly NetworkVariable<CamoState> _state = new NetworkVariable<CamoState>(
            CamoState.Normal, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<ulong> _targetId = new NetworkVariable<ulong>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<MorphTimeline> _timeline = new NetworkVariable<MorphTimeline>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        [SerializeField] private MonoBehaviour _calmnessSource;
        private readonly NetworkVariable<StealthPose> _pose = new NetworkVariable<StealthPose>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        internal StealthPose Pose => _capture && !_capture.IsFree ? default : _pose.Value;
        internal void PublishPose(bool hold, bool breath, Vector2 left, Vector2 right)
        {
            if (!ControlsMask) return;
            var next = _capture && !_capture.IsFree ? default : _pose.Value.Change(hold, breath, left, right);
            if (!_pose.Value.Equals(next)) _pose.Value = next;
        }

        private CamouflageAim _aim;
        private PlayerCapture _capture;
        private CharacterController _motor;
        private ICalmnessSource _calmness;
        private Vector3 _previousPosition;
        private bool _canMeasure;

        public event Action EyesHoldRequested;
        public bool Revealed => _capture && _capture.Revealed;
        private bool Blocked => _capture && _capture.BlocksMask;
        public CamoState State => Blocked ? CamoState.Normal : !InCamp ? _state.Value :
            _charge.Value.Target != 0 && SecondsLeft > 0f ? CamoState.Hidden : CamoState.Normal;
        public ulong TargetId => State == CamoState.Normal ? 0 : InCamp ? _charge.Value.Target : _targetId.Value;
        public float Calmness => _calmness == null ? 1f : Mathf.Clamp01(_calmness.Calmness);
        // Match speed to the material transition so walking never breaks a just-completed morph.
        public float SpeedMultiplier => State == CamoState.Normal ? 1f :
            Mathf.Lerp(1f, _aim.Config.HiddenMoveMultiplier, Blend);
        public float Blend => State == CamoState.Hidden ? 1f : State == CamoState.Normal || !IsSpawned ? 0f :
            _timeline.Value.Sample(NetworkManager.ServerTime.Time);
        public bool IsEntering => State == CamoState.Morphing && _timeline.Value.To > _timeline.Value.From;
        public CamouflageConfig Config => _aim.Config;

        private void Awake()
        {
            _aim = GetComponent<CamouflageAim>();
            _capture = GetComponent<PlayerCapture>();
            _motor = GetComponent<CharacterController>();
            _calmness = _calmnessSource as ICalmnessSource;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) _charge.Value = DisguiseCharge.Full(Config.CapacitySeconds);
            _aim.PrimaryPressed += OnPrimary;
            _aim.CancelPressed += CancelMask;
            ResetMeasurement();
        }
        public override void OnNetworkDespawn()
        {
            _aim.PrimaryPressed -= OnPrimary;
            _aim.CancelPressed -= CancelMask;
            _canMeasure = false;
        }
        public override void OnGainedOwnership() => ResetMeasurement();
        private void ResetMeasurement() { _previousPosition = transform.position; _canMeasure = false; }

        private bool ControlsMask => IsSpawned && IsOwner && IsClient;
        private void OnPrimary(MaskTarget candidate)
        {
            if (State == CamoState.Normal) TryMorphTo(candidate); else CancelMask();
        }

        public void TryMorphTo(MaskTarget target)
        {
            if (!ControlsMask || Blocked || State != CamoState.Normal || !target ||
                !MaskTargetRegistry.TryResolve(target.TargetId, out var unique) || unique != target) return;
            var center = _motor.bounds.center;
            var surface = target.Surface;
            if (!surface || !surface.enabled) return;
            if (surface is MeshCollider mesh && !mesh.convex)
            {
                if (CamouflageAim.Pick(Camera.main, transform, center, Config) != target) return;
            }
            else if (Vector3.Distance(center, surface.ClosestPoint(center)) > Config.AimDistance) return;
            if (InCamp)
            {
                if (SecondsLeft > 0) SetPropRpc(target.TargetId);
                return;
            }
            _targetId.Value = target.TargetId;
            Begin(0f, 1f);
        }

        [Rpc(SendTo.Server)]
        private void SetPropRpc(ulong id, RpcParams rpc = default)
        {
            if (!IsServer || !IsSpawned || rpc.Receive.SenderClientId != OwnerClientId || !InCamp) return;
            SetProp(id);
        }

        internal void HideBot(MaskTarget target)
        {
            if (!IsServer || !IsSpawned || !InCamp || !_capture.IsBot || Blocked || IsProp) return;
            // Wild avatars recharge on their own cooldown, leaving flies for players.
            _charge.Value = DisguiseCharge.Full(Config.CapacitySeconds);
            SetProp(target.TargetId);
        }

        private void SetProp(ulong id)
        {
            if (id == 0) { StopProp(); return; }
            var match = _capture.Match;
            var charge = _charge.Value;
            if (Blocked || match.State.Phase == RoundPhase.Lobby || !charge.Begin(id, match.Now) ||
                !MaskTargetRegistry.TryResolve(id, out var item) || !item.CanCopyShape ||
                !item.InReach(_capture.Center, Config.AimDistance)) return;
            if (!Chameleon.Poacher.CaptureQuery.Visible(_capture.Center, item.ClosestTo(_capture.Center),
                transform, item.transform)) return;
            _charge.Value = charge;
        }

        private void StopProp()
        {
            if (!IsServer || !IsSpawned || _charge.Value.Target == 0) return;
            var charge = _charge.Value;
            charge.Stop(NetworkManager.ServerTime.Time);
            _charge.Value = charge;
        }

        internal bool EatFly(double now)
        {
            if (!IsServer || !IsSpawned || !InCamp || !_capture.IsFree || _capture.RoundOver ||
                _capture.Match.State.Phase == RoundPhase.Lobby) return false;
            var charge = _charge.Value;
            if (!charge.Eat(now, Config.SecondsPerFly, Config.CapacitySeconds)) return false;
            _charge.Value = charge;
            return true;
        }

        public void ForceNormal()
        {
            if (InCamp) { StopProp(); return; }
            if (!ControlsMask) return;
            Complete(0);
            ResetMeasurement();
        }

        public void CancelMask()
        {
            if (!ControlsMask || State == CamoState.Normal ||
                (State == CamoState.Morphing && !IsEntering)) return;
            if (InCamp) { SetPropRpc(0); return; }
            Begin(Blend, 0f);
        }

        private void Begin(float from, float to)
        {
            var now = NetworkManager.ServerTime.Time;
            _timeline.Value = MorphTimeline.Start(now, from, to, Config.MorphDuration);
            _state.Value = CamoState.Morphing;
            if (_timeline.Value.Done(now)) Complete(to);
        }

        public void HoldEyes()
        {
            if (ControlsMask) EyesHoldRequested?.Invoke();
        }

        private void Complete(float endpoint)
        {
            if (endpoint > 0f) _state.Value = CamoState.Hidden;
            else
            {
                _state.Value = CamoState.Normal;
                _targetId.Value = 0;
                _timeline.Value = default;
            }
        }

        private void LateUpdate()
        {
            if (InCamp)
            {
                if (!IsSpawned || !IsServer || _charge.Value.Target == 0) return;
                var motion = _capture.Movement.Motion;
                // Use the published speed instead of network interpolation. Allow one short
                // settling interval for a walking player to slow down after transforming.
                if (Blocked || SecondsLeft <= 0 || !MaskTargetRegistry.TryResolve(_charge.Value.Target, out _) ||
                    (motion.PlanarSpeed > Config.BreakSpeed && (motion.IsRunning || Settle >= 1)))
                    StopProp();
                return;
            }
            if (!ControlsMask) return;
            var current = transform.position;
            var dt = Time.deltaTime;
            var speed = _canMeasure && dt > 0f ? Vector3.Distance(current, _previousPosition) / dt : 0f;
            _previousPosition = current;
            _canMeasure = true;
            if (State == CamoState.Normal) return;
            if (!MaskTargetRegistry.TryResolve(TargetId, out _)) { Complete(0f); return; }
            if (State == CamoState.Morphing && _timeline.Value.Done(NetworkManager.ServerTime.Time))
                Complete(_timeline.Value.To);
            // Измерение после CharacterController.Move: учитывает толчок, перенос и вертикальное движение без Shift.
            if (State == CamoState.Hidden && speed > Config.BreakSpeed)
                Complete(0f);
        }
    }
}
