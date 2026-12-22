using System;
using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent, RequireComponent(typeof(CamouflageAim), typeof(CharacterController))]
    public sealed class ChameleonCamouflage : NetworkBehaviour, ICamouflage, ILocomotionModifier
    {
        private readonly NetworkVariable<CamoState> _state = new NetworkVariable<CamoState>(
            CamoState.Normal, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<ulong> _targetId = new NetworkVariable<ulong>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<MorphTimeline> _timeline = new NetworkVariable<MorphTimeline>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        [SerializeField] private MonoBehaviour _calmnessSource;
        private CamouflageAim _aim;
        private CharacterController _motor;
        private ICalmnessSource _calmness;
        private Vector3 _previousPosition;
        private bool _canMeasure;

        public event Action EyesHoldRequested;
        public CamoState State => _state.Value;
        public ulong TargetId => _targetId.Value;
        public float Calmness => _calmness == null ? 1f : Mathf.Clamp01(_calmness.Calmness);
        public float SpeedMultiplier => State == CamoState.Hidden ? _aim.Config.HiddenMoveMultiplier : 1f;
        public float Blend => State == CamoState.Hidden ? 1f : State == CamoState.Normal || !IsSpawned ? 0f :
            _timeline.Value.Sample(NetworkManager.ServerTime.Time);
        public bool IsEntering => State == CamoState.Morphing && _timeline.Value.To > _timeline.Value.From;
        public CamouflageConfig Config => _aim.Config;

        private void Awake()
        {
            _aim = GetComponent<CamouflageAim>();
            _motor = GetComponent<CharacterController>();
            _calmness = _calmnessSource as ICalmnessSource;
        }

        public override void OnNetworkSpawn()
        {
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
            if (!ControlsMask || State != CamoState.Normal || !target ||
                !MaskTargetRegistry.TryResolve(target.TargetId, out var unique) || unique != target) return;
            var center = _motor.bounds.center;
            var surface = target.GetComponent<Collider>();
            if (!surface || !surface.enabled) return;
            if (surface is MeshCollider mesh && !mesh.convex)
            {
                if (CamouflageAim.Pick(Camera.main, transform, center, Config) != target) return;
            }
            else if (Vector3.Distance(center, surface.ClosestPoint(center)) > Config.AimDistance) return;
            _targetId.Value = target.TargetId;
            Begin(0f, 1f);
        }

        public void CancelMask()
        {
            if (!ControlsMask || State == CamoState.Normal ||
                (State == CamoState.Morphing && !IsEntering)) return;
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
