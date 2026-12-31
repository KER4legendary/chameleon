using System;
using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DefaultExecutionOrder(-20), DisallowMultipleComponent, RequireComponent(typeof(CamouflageAim), typeof(CharacterController))]
    public sealed class ChameleonCamouflage : NetworkBehaviour, ICamouflage, ILocomotionModifier
    {
        // Camp uses a server-owned charge. Boot and Glade retain their isolated tint exercises.
        private readonly NetworkVariable<DisguiseCharge> _charge = new NetworkVariable<DisguiseCharge>();
        private bool InCamp => _capture && _capture.Match;
        public float SecondsLeft => IsSpawned ? _charge.Value.Remaining(NetworkManager.ServerTime.Time) : 0f;
        internal DisguiseCharge Charge => _charge.Value;
        internal bool IsProp => InCamp && IsSpawned && _capture.IsFree && _charge.Value.Target != 0;
        internal double Now => NetworkManager.ServerTime.Time;
        internal Transform Visual => _capture.Movement.Stride.Visual;
        internal PropBook Book => _capture.Match.World.Book;
        internal PlayerCapture Actor => _capture;
        internal float Eyes => IsProp ? Charge.Eyes(Now, Config) : 0;
        internal string Refusal => _reasonUntil > Now ? _reason : null;
        private string _reason;
        private double _reasonUntil;
        private ObjectReservations _reservations;
        private readonly ShelterAccess.Crowd _crowd = new();
        private bool _requested;
        private double _retry;
        private readonly NetworkVariable<ColorTransition> _tint = new();
        private double _sampleAt;
        private Collider _cover;
        private Color _average;
        internal ColorTransition Tint => _tint.Value;
        internal bool Colored => State == CamoState.ColorCamouflage;
        private readonly NetworkVariable<Vector2> _look = new();
        internal Vector2 Look => _look.Value;
        private double _nextLook;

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
        public CamoState State => !InCamp ? (Blocked ? CamoState.Normal : _state.Value) :
            !_capture.IsFree || _capture.RoundOver ? CamoState.Normal :
            Revealed ? CamoState.Revealed : Charge.Mode;
        public ulong TargetId => InCamp ? (IsProp ? Charge.Target : 0) : State == CamoState.Normal ? 0 : _targetId.Value;
        public float Calmness => _calmness == null ? 1f : Mathf.Clamp01(_calmness.Calmness);
        public float SpeedMultiplier => InCamp ? (IsProp ? 0 : 1) : Mathf.Lerp(1f, Config.HiddenMoveMultiplier, Blend);
        public float Blend => InCamp ? (IsProp ? 1 : 0) : State == CamoState.Hidden ? 1f :
            State == CamoState.Normal || !IsSpawned ? 0f : _timeline.Value.Sample(Now);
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
            if (IsServer)
            {
                _charge.Value = DisguiseCharge.Full(Config.CapacitySeconds);
                _tint.Value = default;
            }
            _charge.OnValueChanged += VisitChanged;
            if (_charge.Value.Target != 0) VisitChanged(default, Charge);
            _aim.PrimaryPressed += OnPrimary;
            _aim.CancelPressed += CancelMask;
            ResetMeasurement();
        }
        public override void OnNetworkDespawn()
        {
            _charge.OnValueChanged -= VisitChanged;
            _reservations?.Release(_capture.ActorId, Charge);
            _reservations = null;
            _crowd.Restore(_motor, true);
            _requested = false;
            _aim.PrimaryPressed -= OnPrimary;
            _aim.CancelPressed -= CancelMask;
            _canMeasure = false;
        }
        public override void OnGainedOwnership() => ResetMeasurement();
        private void ResetMeasurement() { _previousPosition = transform.position; _canMeasure = false; }

        private bool ControlsMask => IsSpawned && IsOwner && IsClient;
        private void OnPrimary(MaskTarget candidate)
        {
            if (InCamp ? !IsProp : State == CamoState.Normal) TryMorphTo(candidate); else CancelMask();
        }

        public void TryMorphTo(MaskTarget target)
        {
            if (!ControlsMask || Blocked || (InCamp ? IsProp : State != CamoState.Normal) || !target ||
                !MaskTargetRegistry.TryResolve(target.TargetId, out var unique) || unique != target) return;
            if (InCamp)
            {
                if (SecondsLeft > 0) ShelterRpc(target.TargetId, Charge.Version);
                return;
            }
            var center = _motor.bounds.center;
            var surface = target.Surface;
            if (!surface || !surface.enabled) return;
            if (surface is MeshCollider mesh && !mesh.convex)
            {
                if (CamouflageAim.Pick(Camera.main, transform, center, Config) != target) return;
            }
            else if (Vector3.Distance(center, surface.ClosestPoint(center)) > Config.AimDistance) return;
            _targetId.Value = target.TargetId;
            Begin(0f, 1f);
        }

        private bool Playing => IsSpawned && InCamp && !Blocked && !_capture.Movement.Riding &&
            _capture.Match.State.Phase != RoundPhase.Lobby;
        private bool Authorized(RpcParams rpc, uint version) => IsServer && Playing && NetworkObject.IsPlayerObject &&
            rpc.Receive.SenderClientId == OwnerClientId && Charge.Version == version;

        [Rpc(SendTo.Server)]
        private void ShelterRpc(ulong id, uint version, RpcParams rpc = default)
        {
            if (!Authorized(rpc, version)) return;
            if (id == 0) Leave();
            else if (!IsProp && MaskTargetRegistry.TryResolve(id, out var item)) Enter(item);
        }

        [Rpc(SendTo.Owner)]
        private void DeniedRpc(bool occupied)
        {
            _reason = occupied ? "Здесь уже кто-то прячется" : "Подойди ближе или освободи место для выхода";
            _reasonUntil = Now + _capture.Match.Config.NoticeSeconds;
        }

        internal bool Enter(MaskTarget item)
        {
            if (!IsServer || !Playing || IsProp || !item || !item.HasShape ||
                !MaskTargetRegistry.TryResolve(item.TargetId, out var active) || active != item) return false;
            var visit = Charge;
            if (!visit.Begin(item.TargetId, Now)) return false;
            Physics.SyncTransforms();
            visit.Entry = transform.position;
            if (!ShelterAccess.Reach(item, _capture.Center, transform, Config.ObjectReach, out visit.Contact))
            {
                DeniedRpc(false);
                return false;
            }
            _reservations = _capture.Match.Reservations;
            if (_reservations.Occupied(item.TargetId))
            {
                DeniedRpc(true);
                return false;
            }
            if (!ShelterAccess.Stable(_capture, visit.Entry) ||
                !ShelterAccess.FindExit(_capture, visit, out visit.Exit))
            {
                DeniedRpc(false);
                return false;
            }
            if (!Observation.Select(item, Book, ref visit, Config.NearClip))
            {
                DeniedRpc(false);
                return false;
            }
            BindSurface(item, ref visit);
            if (!_reservations.TryEnter(_capture.ActorId, ref visit))
            {
                DeniedRpc(true);
                return false;
            }
            _tint.Value = default;
            _look.Value = visit.View.Clamp(new Vector2(transform.eulerAngles.y, 0));
            _charge.Value = visit;
            return true;
        }

        private void BindSurface(MaskTarget item, ref DisguiseCharge visit)
        {
            // ClosestPoint returns the query itself inside a trigger. Cast back from outside
            // to find the actual face, including when standing on a low prop.
            var bounds = item.Surface.bounds;
            Vector3 outward = (_capture.Center - visit.Contact).normalized;
            if (outward == Vector3.zero) outward = Vector3.up;
            float depth = bounds.size.magnitude;
            var ray = new Ray(visit.Contact + outward * depth, -outward);
            Vector3 surface = visit.Contact;
            if (item.Surface.Raycast(ray, out var hit, depth + _motor.radius))
            {
                surface = hit.point;
                outward = hit.normal;
            }
            visit.Pigment = _capture.Match.World.Palette.ObjectColor(item, hit);
            visit.LocalContact = item.transform.InverseTransformPoint(surface);
            visit.LocalNormal = item.transform.InverseTransformDirection(outward);
            Vector3 size = bounds.size;
            float span = Mathf.Max(Vector3.ProjectOnPlane(Vector3.right * size.x, outward).magnitude,
                Vector3.ProjectOnPlane(Vector3.up * size.y, outward).magnitude,
                Vector3.ProjectOnPlane(Vector3.forward * size.z, outward).magnitude);
            visit.BodyScale = Mathf.Clamp(span / _motor.height, .24f, .86f);
        }

        internal void ChangePose()
        {
            if (ControlsMask && IsProp) PoseRpc(Charge.Version);
        }

        [Rpc(SendTo.Server)]
        private void PoseRpc(uint version, RpcParams rpc = default)
        {
            if (!Authorized(rpc, version)) return;
            var visit = Charge;
            if (visit.Cycle(Now, Config)) Commit(visit);
        }

        // Stale movement packets cannot pull a released guest back to the entrance.
        private void VisitChanged(DisguiseCharge before, DisguiseCharge after)
        {
            if (after.Target == before.Target && after.Version == before.Version) return;
            _requested = false;
            _retry = 0;
            if (!_capture || !_capture.IsFree) return;
            _crowd.Restore(_motor, true);
            _capture.Movement.StopMotion();
            _motor.enabled = false;
            transform.position = after.Target == 0 ? after.Exit : after.Entry;
            if (after.Target != 0) return;
            _motor.enabled = true;
            _crowd.Separate(_motor);
            _capture.PublishExit();
        }

        internal void Leave()
        {
            var visit = Charge;
            if (!IsServer || !IsProp || !visit.Leave(Now, Config)) return;
            if (ShelterAccess.FindExit(_capture, visit, out var point)) visit.Exit = point;
            Commit(visit);
        }

        private void Commit(DisguiseCharge visit)
        {
            _reservations.Update(_capture.ActorId, visit);
            _charge.Value = visit;
        }

        private void Finish(bool normal)
        {
            if (!IsSpawned || !IsServer) return;
            var visit = Charge;
            if (visit.Target != 0)
            {
                _reservations?.Release(_capture.ActorId, visit);
                if (_capture.IsFree && ShelterAccess.FindExit(_capture, visit, out var point)) visit.Exit = point;
            }
            visit.Stop(Now, normal);
            _charge.Value = visit;
            if (visit.Mode == CamoState.ColorCamouflage) SampleColor(true);
            else _tint.Value = default;
        }

        internal void RequestLook(bool held)
        {
            if (!ControlsMask || !IsProp) return;
            bool open = State == CamoState.ObjectPeeking;
            if (held == _requested && (open == held || Now < _retry)) return;
            _retry = Now + Config.ReopenDelay;
            _requested = held;
            LookRpc(held, Charge.Version);
        }

        [Rpc(SendTo.Server)]
        private void LookRpc(bool held, uint version, RpcParams rpc = default)
        {
            if (Authorized(rpc, version)) SetLook(held);
        }

        internal void SetLook(bool open)
        {
            var visit = Charge;
            if (!IsServer || !Playing || !IsProp || !visit.Look(open, Now, Config)) return;
            if (open && (!MaskTargetRegistry.TryResolve(visit.Target, out var item) ||
                !visit.View.Clear(item, visit.Contact, Config.NearClip))) return;
            Commit(visit);
        }

        internal void AimEyes(Vector2 angles)
        {
            if (State != CamoState.ObjectPeeking || Now < _nextLook) return;
            _nextLook = Now + Config.LookInterval;
            if (ControlsMask) GazeRpc(angles, Charge.Version);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        private void GazeRpc(Vector2 angles, uint version, RpcParams rpc = default)
        {
            if (Authorized(rpc, version) && State == CamoState.ObjectPeeking &&
                Mathf.Abs(angles.x) <= 720 && Mathf.Abs(angles.y) <= 90) _look.Value = Charge.View.Clamp(angles);
        }

        private void AdvanceVisit()
        {
            var visit = Charge;
            if (!_capture.IsFree || Revealed || _capture.RoundOver || _capture.Match.State.Phase == RoundPhase.Lobby ||
                !MaskTargetRegistry.TryResolve(visit.Target, out var item)) { Finish(false); return; }
            if (visit.Mode == CamoState.LeavingObject)
            {
                if (Now >= visit.ChangedAt + Config.ExitSeconds) Finish(true);
            }
            else if (SecondsLeft <= 0) Leave();
            else if (visit.Mode == CamoState.ObjectPeeking && !visit.View.Clear(item, visit.Contact, Config.NearClip))
                SetLook(false);
            else if (visit.Mode == CamoState.EnteringObject && Now >= visit.StartedAt + Config.EnterSeconds)
            {
                visit.Mode = CamoState.ObjectHidden;
                Commit(visit);
            }
        }

        internal void ToggleColor()
        {
            if (ControlsMask && Playing && !IsProp) ColorRpc(!Colored, Charge.Version);
        }

        [Rpc(SendTo.Server)]
        private void ColorRpc(bool on, uint version, RpcParams rpc = default)
        {
            if (Authorized(rpc, version)) SetColor(on);
        }

        internal void SetColor(bool on)
        {
            if (!IsServer || !Playing || IsProp || on == Colored) return;
            var charge = Charge;
            charge.Mode = on ? CamoState.ColorCamouflage : CamoState.Normal;
            _charge.Value = charge;
            if (on) SampleColor(true);
            else
            {
                var old = Tint.At(Now, Config.ColorMode.Transition);
                var clear = old;
                clear.a = 0;
                _tint.Value = new ColorTransition { From = old, To = clear, Since = Now, EnabledAt = Tint.EnabledAt };
            }
        }

        private void SampleColor(bool first)
        {
            var cfg = Config.ColorMode;
            _sampleAt = Now + 1d / cfg.SamplesPerSecond;
            if (first) _cover = null;
            Color surface = _capture.Match.World.Palette.Sample(_capture.Center, cfg, ref _cover);
            _average = first ? surface : Color.Lerp(_average, surface, cfg.Average);
            var motion = _capture.Movement.Motion;
            _average.a = cfg.Strength(motion.PlanarSpeed, motion.IsRunning);
            Color32 next = _average;
            Color32 last = Tint.To;
            if (!first && Math.Abs(next.r-last.r)+Math.Abs(next.g-last.g)+Math.Abs(next.b-last.b) < 9 &&
                next.a == last.a) return;
            Color current = first ? _average : Tint.At(Now, cfg.Transition);
            _tint.Value = new ColorTransition { From = current, To = next, Since = Now, EnabledAt = first ? Now : Tint.EnabledAt };
        }

        internal bool EatFly(double now)
        {
            if (!IsServer || !IsSpawned || !InCamp || !_capture.IsFree || _capture.RoundOver ||
                _capture.Match.State.Phase == RoundPhase.Lobby) return false;
            var charge = _charge.Value;
            // A beginner who ran out while reading should have time for a full second attempt.
            float gain = _capture.Match.Tutorial != null ? Config.CapacitySeconds : Config.SecondsPerFly;
            if (!charge.Eat(now, gain, Config.CapacitySeconds)) return false;
            _charge.Value = charge;
            return true;
        }

        public void ForceNormal()
        {
            if (InCamp) { Finish(false); return; }
            if (!ControlsMask) return;
            Complete(0);
            ResetMeasurement();
        }

        public void CancelMask()
        {
            if (!ControlsMask || State == CamoState.Normal ||
                (State == CamoState.Morphing && !IsEntering)) return;
            if (InCamp) { if (IsProp) ShelterRpc(0, Charge.Version); return; }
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
                _crowd.Restore(_motor, !_motor.enabled);
                if (!IsSpawned || !IsServer) return;
                if (Charge.Target != 0) AdvanceVisit();
                else if (Colored && Now >= _sampleAt) SampleColor(false);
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
