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
        [SerializeField] private int _rule;
        internal int RuleIndex => _rule;
        internal MeshFilter[] Parts { get; private set; }
        internal MeshRenderer[] Renderers { get; private set; }
        internal Bounds LocalBounds { get; private set; }
        internal Vector3 CopyScale(PropBalance balance, float limit)
        {
            Vector3 scale = transform.lossyScale;
            Vector3 size = Vector3.Scale(LocalBounds.size, scale);
            float length = Mathf.Max(.001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            float min = balance?.Minimum ?? 0;
            float max = Mathf.Max(min, Mathf.Min(balance?.Maximum ?? limit, limit));
            return scale * (Mathf.Clamp(length, min, max) / length);
        }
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

        // A table can hide the bottom edge of a visible item from a short chameleon.
        // Test a second point on the actual collider, within the same reach and through no walls.
        internal bool VisibleFrom(Vector3 origin, Transform actor, float reach)
        {
            bool Clear(Vector3 point) => (point-origin).sqrMagnitude <= reach*reach &&
                Poacher.CaptureQuery.Visible(origin, point, actor, transform);
            if (Clear(ClosestTo(origin))) return true;
            if (!_surface.isTrigger || _surface.bounds.max.y <= origin.y) return false;
            var high = origin;
            high.y = _surface.bounds.max.y;
            return Clear(ClosestTo(high));
        }

        private void OnEnable()
        {
            _surface = GetComponent<Collider>();
            Parts = GetComponentsInChildren<MeshFilter>();
            Renderers = new MeshRenderer[Parts.Length];
            Shape = null;
            Paint = null;
            var combined = new Bounds();
            for (int i = 0; i < Parts.Length; i++)
            {
                var part = Parts[i];
                var paint = Renderers[i] = part.GetComponent<MeshRenderer>();
                if (!part.sharedMesh || !paint || !paint.enabled || !paint.sharedMaterial) continue;
                Bounds b = part.sharedMesh.bounds;
                if (!Shape)
                {
                    Shape = part;
                    Paint = paint;
                    combined = new Bounds(transform.InverseTransformPoint(part.transform.TransformPoint(b.center)), Vector3.zero);
                }
                for (int j = 0; j < 8; j++)
                {
                    Vector3 corner = b.center + Vector3.Scale(b.extents,
                        new Vector3((j&1)==0 ? -1 : 1, (j&2)==0 ? -1 : 1, (j&4)==0 ? -1 : 1));
                    combined.Encapsulate(transform.InverseTransformPoint(part.transform.TransformPoint(corner)));
                }
            }
            LocalBounds = combined;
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
