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
        public ulong TargetId => _targetId;
        public Material SkinMaterial => _skinMaterial;
        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? name : _displayName;
        public bool IsConfigured => _targetId != 0 && _skinMaterial;

        public MeshFilter Shape { get; private set; }
        public MeshRenderer Paint { get; private set; }
        internal bool HasShape => Shape && Shape.sharedMesh && Paint && Paint.sharedMaterial;
        private Collider _surface;
        internal Collider Surface => _surface;
        internal Collider[] Surfaces { get; private set; }
        internal bool InReach(Vector3 origin, float distance)
        {
            if (!_surface || !_surface.enabled) return false;
            return ClosestTo(origin, out var contact) && Vector3.Distance(origin, contact) <= distance;
        }

        private bool ClosestTo(Vector3 origin, out Vector3 contact)
        {
            if (!(_surface is MeshCollider mesh) || mesh.convex)
            {
                contact = _surface.ClosestPoint(origin);
                return true;
            }
            // Non-convex colliders do not implement ClosestPoint. A ray through the centre
            // of a chair or cart may hit only air, so sample both sides before giving up.
            var bounds = mesh.bounds;
            var middle = bounds.center;
            middle.y = Mathf.Lerp(middle.y, Mathf.Clamp(origin.y, bounds.min.y, bounds.max.y), .93f);
            var side = Vector3.Cross(Vector3.up, middle - origin).normalized;
            float width = Vector3.Scale(side, bounds.extents).magnitude;
            for (int i = 0; i < 4; ++i)
            {
                Vector3 goal = i == 0 ? middle : i == 1 ? bounds.center :
                    bounds.center + side * (i == 2 ? width * .6f : -width * .6f);
                var delta = goal - origin;
                if (!mesh.Raycast(new Ray(origin, delta), out var hit, delta.magnitude + bounds.extents.magnitude))
                    continue;
                contact = hit.point;
                return true;
            }
            contact = default;
            return false;
        }

        // A table can hide the bottom edge of a visible item from a short chameleon.
        // Test a second point on the actual collider, within the same reach and through no walls.
        internal bool ContactFrom(Vector3 origin, Transform actor, float reach, out Vector3 contact)
        {
            bool Clear(Vector3 point) => (point-origin).sqrMagnitude <= reach*reach &&
                Poacher.CaptureQuery.Visible(origin, point, actor, transform);
            if (ClosestTo(origin, out contact) && Clear(contact)) return true;
            if (_surface.bounds.max.y <= origin.y) return false;
            var high = origin;
            high.y = _surface.bounds.max.y;
            return ClosestTo(high, out contact) && Clear(contact);
        }

        private Vector3[] _sockets;

        // Authored local points are projected onto the individual variant (logs, trees, rocks).
        // Cache in local space so a new round can freely rotate, move and scale this item.
        internal Vector3[] SocketPositions(EyeSocket[] sockets)
        {
            if (_sockets != null) return _sockets;
            _sockets = new Vector3[sockets.Length];
            Vector3[] vertices = Shape.sharedMesh.isReadable ? Shape.sharedMesh.vertices : null;
            for (int i = 0; i < sockets.Length; i++)
            {
                var socket = sockets[i];
                Vector3 axis = socket.Direction.normalized;
                Vector3 point = socket.Position;
                float distance = float.NegativeInfinity;
                float closest = float.MaxValue;
                Vector3 fallback = LocalBounds.ClosestPoint(point);
                if (vertices != null)
                {
                    foreach (var v in vertices)
                    {
                        Vector3 local = transform.InverseTransformPoint(Shape.transform.TransformPoint(v));
                        Vector3 delta = local - point;
                        if (delta.sqrMagnitude < closest) { fallback = local; closest = delta.sqrMagnitude; }
                        float depth = Vector3.Dot(delta, axis);
                        if (depth > Mathf.Max(.21f, socket.Extension * 2) && socket.Style != PeekStyle.Side) continue;
                        if (Vector3.ProjectOnPlane(delta, axis).sqrMagnitude < socket.Spacing * socket.Spacing)
                            distance = Mathf.Max(distance, depth);
                    }
                }
                _sockets[i] = float.IsNegativeInfinity(distance) ? fallback : point + axis*distance;
            }
            return _sockets;
        }

        private void OnEnable()
        {
            _surface = GetComponent<Collider>();
            Surfaces = GetComponentsInChildren<Collider>();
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
            foreach (var col in target.Surfaces)
                if (col.GetComponentInParent<MaskTarget>() == target) Surfaces[col] = target;
            if (set.Count > 1)
                Debug.LogError($"Duplicate MaskTarget ID {target.TargetId}; ambiguous targets will not resolve.", target);
        }

        internal static void Remove(MaskTarget target)
        {
            if (!Targets.TryGetValue(target.TargetId, out var set)) return;
            set.Remove(target);
            foreach (var col in target.Surfaces)
                if (Surfaces.TryGetValue(col, out var owner) && owner == target) Surfaces.Remove(col);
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
