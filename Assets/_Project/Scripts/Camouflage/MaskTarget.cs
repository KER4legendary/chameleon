using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent, RequireComponent(typeof(Collider))]
    public sealed class MaskTarget : MonoBehaviour
    {
        [SerializeField] private ulong _targetId;
        [SerializeField] private Material _skinMaterial;
        [SerializeField] private string _displayName;
        public ulong TargetId => _targetId;
        public Material SkinMaterial => _skinMaterial;
        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? name : _displayName;
        public bool IsConfigured => _targetId != 0 && _skinMaterial;

        public MeshFilter Shape { get; private set; }
        public MeshRenderer Paint { get; private set; }
        public bool CanCopyShape => Shape && Shape.sharedMesh && Paint && Paint.sharedMaterial;
        private Collider _surface;
        internal Collider Surface => _surface;
        internal bool InReach(Vector3 origin, float distance)
        {
            if (!_surface || !_surface.enabled) return false;
            return Vector3.Distance(origin, ClosestTo(origin)) <= distance;
        }

        internal Vector3 ClosestTo(Vector3 origin)
        {
            if (!(_surface is MeshCollider mesh) || mesh.convex) return _surface.ClosestPoint(origin);
            Vector3 delta = _surface.bounds.center - origin;
            return _surface.Raycast(new Ray(origin, delta), out var hit, delta.magnitude + _surface.bounds.extents.magnitude)
                ? hit.point : _surface.bounds.center;
        }

        private void OnEnable()
        {
            _surface = GetComponent<Collider>();
            Shape = GetComponent<MeshFilter>();
            Paint = GetComponent<MeshRenderer>();
            if (Application.isPlaying) MaskTargetRegistry.Add(this);
        }
        private void OnDisable() { if (Application.isPlaying) MaskTargetRegistry.Remove(this); }
    }

    public static class MaskTargetRegistry
    {
        private static readonly Dictionary<ulong, HashSet<MaskTarget>> Targets = new Dictionary<ulong, HashSet<MaskTarget>>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Targets.Clear(); Surfaces.Clear(); }

        private static readonly Dictionary<Collider, MaskTarget> Surfaces = new Dictionary<Collider, MaskTarget>();
        internal static bool TryGet(Collider collider, out MaskTarget target) =>
            Surfaces.TryGetValue(collider, out target) && TryResolve(target.TargetId, out var item) && item == target;

        internal static void Add(MaskTarget target)
        {
            if (!target.IsConfigured)
            {
                Debug.LogError($"MaskTarget {target.name} needs a baked scene ID and a skin material.", target);
                return;
            }
            if (!Targets.TryGetValue(target.TargetId, out var set))
                Targets.Add(target.TargetId, set = new HashSet<MaskTarget>());
            set.Add(target);
            if (target.Surface) Surfaces[target.Surface] = target;
            if (set.Count > 1)
                Debug.LogError($"Duplicate MaskTarget ID {target.TargetId}; ambiguous targets will not resolve.", target);
        }

        internal static void Remove(MaskTarget target)
        {
            if (!Targets.TryGetValue(target.TargetId, out var set)) return;
            set.Remove(target);
            if (target.Surface) Surfaces.Remove(target.Surface);
            if (set.Count == 0) Targets.Remove(target.TargetId);
        }

        public static bool TryResolve(ulong id, out MaskTarget target)
        {
            target = null;
            if (id == 0 || !Targets.TryGetValue(id, out var set) || set.Count != 1) return false;
            foreach (var t in set) target = t;
            return target && target.isActiveAndEnabled && target.IsConfigured;
        }
    }
}
