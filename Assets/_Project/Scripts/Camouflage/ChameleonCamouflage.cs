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
        internal SurfaceCling Cling => Charge.Cling;
        internal bool IsClinging => InCamp && IsSpawned && _capture.IsFree && Cling.Active;
        internal bool Immobilized => IsProp || IsClinging;
        internal Collider Support => _capture.Match.World.Palette.Resolve(Cling.Surface);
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
            Revealed ? CamoState.Revealed : IsClinging ?
                (Cling.Releasing ? CamoState.Detaching : CamoState.Clinging) : Charge.Mode;
        public ulong TargetId => InCamp ? (IsProp ? Charge.Target : 0) : State == CamoState.Normal ? 0 : _targetId.Value;
        public float Calmness => _calmness == null ? 1f : Mathf.Clamp01(_calmness.Calmness);
        public float SpeedMultiplier => InCamp ? (Immobilized ? 0 : 1) : Mathf.Lerp(1f, Config.HiddenMoveMultiplier, Blend);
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
            if (Charge.Locked) VisitChanged(default, Charge);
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
            if (InCamp ? !Immobilized : State == CamoState.Normal) TryMorphTo(candidate); else CancelMask();
        }

        public void TryMorphTo(MaskTarget target)
        {
            if (!ControlsMask || Blocked || (InCamp ? Immobilized : State != CamoState.Normal) || !target ||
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
            if (!IsServer || !Playing || Immobilized || !item || !item.HasShape ||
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

        internal void AimSurface(Camera camera, bool sample)
        {
            if (!ControlsMask || !Playing || !camera || IsProp || sample != IsClinging) return;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            float length = Vector3.Distance(ray.origin, _capture.Center) + Config.SurfaceReach + Config.DropperReach;
            RaycastHit first = default;
            foreach (var hit in Physics.RaycastAll(ray, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.distance >= length) continue;
                first = hit;
                length = hit.distance;
            }
            int id = _capture.Match.World.Palette.Identify(first.collider);
            if (id == 0) { SurfaceHint(sample); return; }
            SurfaceRpc(id, first.point, sample, Charge.Version);
        }

        private void SurfaceHint(bool sample)
        {
            _reason = sample ? "Выбери точку на той же поверхности" : "Подойди к свободной стене или стволу";
            _reasonUntil = Now + _capture.Match.Config.NoticeSeconds;
        }

        [Rpc(SendTo.Owner)]
        private void SurfaceDeniedRpc(bool sample) => SurfaceHint(sample);

        [Rpc(SendTo.Server)]
        private void SurfaceRpc(int id, Vector3 point, bool sample, uint version, RpcParams rpc = default)
        {
            if (!Authorized(rpc, version) || sample != IsClinging || IsProp) return;
            if (!TrySurface(id, point, sample)) SurfaceDeniedRpc(sample);
        }

        // Clients request a point only. Recast from the player on the server for reach, sight,
        // support, normal and colour. Never trust a client-provided pigment or transform.
        internal bool TrySurface(int id, Vector3 point, bool sample)
        {
            if (!IsServer || !Playing || IsProp || IsClinging != sample || Cling.Releasing ||
                (sample && (id != Cling.Surface || Now - Cling.Dye.Since < Config.LookInterval))) return false;
            Physics.SyncTransforms();
            var palette = _capture.Match.World.Palette;
            var support = palette.Resolve(id);
            if (!support || id == 0) return false;
            var visit = Charge;
            var cling = visit.Cling;
            var origin = sample ? cling.Point + cling.Normal * .32f : _capture.Center;
            Vector3 delta = point - origin;
            float reach = sample ? Config.DropperReach : Config.SurfaceReach;
            if (!(delta.sqrMagnitude > .0001f && delta.sqrMagnitude <= reach * reach)) return false;
            if (!Physics.Raycast(origin, delta, out var hit, delta.magnitude + .035f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.collider != support || (hit.point - point).sqrMagnitude > .035f * .035f) return false;
            if (!sample)
            {
                if (Mathf.Abs(hit.normal.y) > Config.MaxNormalY || _capture.Movement.Motion.Vertical != VerticalPhase.Grounded)
                    return false;
                cling = new SurfaceCling { Point = hit.point, Normal = hit.normal, Surface = id, Since = Now, PoseAt = Now };
                // Clinging disables the motor, so a physics query alone misses occupied contacts.
                foreach (var other in _capture.Match.Actors.Players.Values)
                    if (other && other != _capture && other.Mask && other.Mask.IsClinging &&
                        ShelterAccess.TouchesCling(other.Mask.Cling, cling.Center, _motor.radius, _motor.height))
                        return false;
                visit.Cling = cling;
                visit.Entry = transform.position;
                visit.Contact = hit.point;
                if (!ShelterAccess.Stable(_capture, visit.Entry) ||
                    !ShelterAccess.Stable(_capture, cling.Center - _motor.center) ||
                    !ShelterAccess.FindExit(_capture, visit, out visit.Exit) ||
                    !ClingRig.Supported(support, cling, transform)) return false;
                visit.Version = _capture.Match.Reservations.NextVersion();
                visit.RestoreColor = Colored;
                visit.Mode = CamoState.Normal;
            }
            Color32 pigment = palette.Dropper(hit);
            Color current = (sample ? cling.Dye : Tint).At(Now, Config.ColorMode.Transition);
            if (current.a == 0) current = new Color32(pigment.r, pigment.g, pigment.b, 0);
            cling.Dye = new ColorTransition { From = current, To = pigment, Since = Now, EnabledAt = cling.Since };
            visit.Cling = cling;
            _charge.Value = visit;
            return true;
        }

        internal void ChangePose()
        {
            if (ControlsMask && IsClinging) PoseRpc(Charge.Version);
        }

        [Rpc(SendTo.Server)]
        private void PoseRpc(uint version, RpcParams rpc = default)
        {
            if (!Authorized(rpc, version)) return;
            var visit = Charge;
            if (visit.Cling.Cycle(Now, Config)) _charge.Value = visit;
        }

        [Rpc(SendTo.Server)]
        private void DetachRpc(uint version, RpcParams rpc = default)
        {
            if (!Authorized(rpc, version) || !IsClinging || Cling.Releasing) return;
            var visit = Charge;
            if (!ShelterAccess.FindExit(_capture, visit, out visit.Exit))
            {
                DeniedRpc(false);
                return;
            }
            visit.Cling.Release(Now, Config);
            _charge.Value = visit;
        }

        // Stale movement packets cannot pull a released guest back to the entrance.
        private void VisitChanged(DisguiseCharge before, DisguiseCharge after)
        {
            if (after.Locked == before.Locked && after.Version == before.Version) return;
            _requested = false;
            _retry = 0;
            if (!_capture || !_capture.IsFree) return;
            _crowd.Restore(_motor, true);
            _capture.Movement.StopMotion();
            _motor.enabled = false;
            transform.position = after.Cling.Active ? after.Cling.Center - _motor.center :
                after.Target != 0 ? after.Entry : after.Exit;
            if (after.Locked) return;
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
            if (visit.Target != 0) _reservations?.Release(_capture.ActorId, visit);
            if (visit.Locked && _capture.IsFree && ShelterAccess.FindExit(_capture, visit, out var point))
                visit.Exit = point;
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
            if (ControlsMask && Playing && !Immobilized) ColorRpc(!Colored, Charge.Version);
        }

        [Rpc(SendTo.Server)]
        private void ColorRpc(bool on, uint version, RpcParams rpc = default)
        {
            if (Authorized(rpc, version)) SetColor(on);
        }

        internal void SetColor(bool on)
        {
            if (!IsServer || !Playing || Immobilized || on == Colored) return;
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
            if (!charge.Eat(now, Config.SecondsPerFly, Config.CapacitySeconds)) return false;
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
            if (InCamp)
            {
                if (IsProp) ShelterRpc(0, Charge.Version);
                else if (IsClinging) DetachRpc(Charge.Version);
                return;
            }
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
                else if (Cling.Active)
                {
                    if (!Playing || !Support) Finish(false);
                    else if (Cling.Releasing && Now >= Cling.ReleasedAt + Config.ExitSeconds) Finish(true);
                }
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
