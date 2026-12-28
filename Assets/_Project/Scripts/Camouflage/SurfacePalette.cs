using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // Alpha holds adaptation strength. No textures or arrays cross the wire.
    public struct ColorTransition : INetworkSerializeByMemcpy
    {
        public Color32 From, To;
        public double Since, EnabledAt;
        public Color At(double now, float seconds) => Color.Lerp(From, To, (float)(now - Since)/seconds);
    }

    // One cache per camp. Read vertex buffers once per mesh, including the 16 terrain tiles.
    internal sealed class SurfacePalette
    {
        private sealed class Paint
        {
            public Renderer Renderer;
            public Material Material;
            public Pigment Pigment;
            public bool Triangle;
            public int Id;
        }

        private sealed class Pigment
        {
            internal Color32[] Colors;
            internal int[] Indices;
            internal Vector3[] Points;

            // Box colliders do not provide a triangle index. Sample the painted face under
            // the selected point, not the average of e.g. the roof, windows and logs.
            internal Color Face(Transform frame, RaycastHit hit)
            {
                var point = frame.InverseTransformPoint(hit.point);
                var axis = frame.InverseTransformDirection(hit.normal);
                float best = .32f;
                Color sample = Mean;
                for (int i = 0; i < Indices.Length; i += 3)
                {
                    int a = Indices[i], b = Indices[i+1], c = Indices[i+2];
                    var u = Points[b] - Points[a];
                    var v = Points[c] - Points[a];
                    var cross = Vector3.Cross(u, v);
                    float det = Vector3.Dot(axis, cross);
                    if (det < .000001f) continue;
                    var d = point - Points[a];
                    float distance = Mathf.Abs(Vector3.Dot(d, cross) / det);
                    if (distance >= best) continue;
                    float x = Vector3.Dot(Vector3.Cross(d, v), axis) / det;
                    float y = Vector3.Dot(Vector3.Cross(u, d), axis) / det;
                    if (x < 0 || y < 0 || x + y > 1) continue;
                    sample = (Color)Colors[a] * (1-x-y) + (Color)Colors[b] * x + (Color)Colors[c] * y;
                    best = distance;
                }
                return sample;
            }
            internal Color Mean;

            internal Color Sample(RaycastHit hit, bool triangle)
            {
                int i = hit.triangleIndex * 3;
                if (!triangle || i < 0 || i+2 >= Indices.Length) return Mean;
                Vector3 w = hit.barycentricCoordinate;
                return (Color)Colors[Indices[i]] * w.x + (Color)Colors[Indices[i+1]] * w.y +
                    (Color)Colors[Indices[i+2]] * w.z;
            }
        }

        private readonly Dictionary<Collider, Paint> _palette = new();
        private readonly Dictionary<int, Collider> _surfaces = new();
        internal Collider Resolve(int id) => _surfaces.TryGetValue(id, out var c) && c && c.enabled &&
            c.gameObject.activeInHierarchy ? c : null;

        internal int Identify(Collider col) => col && _palette.TryGetValue(col, out var paint) &&
            Resolve(paint.Id) == col ? paint.Id : 0;

        private MaterialPropertyBlock _block;
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private static readonly int Tint = Shader.PropertyToID("_BaseColor");

        internal void Prepare(bool server)
        {
            _palette.Clear();
            _surfaces.Clear();
            _block = new MaterialPropertyBlock();
            var pigments = new Dictionary<Mesh, Pigment>();
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (col is CharacterController) continue;
                var renderer = col.GetComponent<MeshRenderer>();
                var filter = col.GetComponent<MeshFilter>();
                var paint = new Paint { Renderer = renderer, Material = renderer ? renderer.sharedMaterial : null };
                if (renderer && !col.isTrigger && !col.attachedRigidbody)
                {
                    // Scene names are authored and stable across round shuffles. Distinguish compound walls.
                    int index = System.Array.IndexOf(col.GetComponents<Collider>(), col);
                    string name = col.transform.parent ? col.transform.parent.name + "/" + col.name : col.name;
                    paint.Id = Animator.StringToHash(name + "#" + index);
                    if (!_surfaces.TryAdd(paint.Id, col)) _surfaces[paint.Id] = null;
                }
                var mesh = col is MeshCollider shape ? shape.sharedMesh : filter ? filter.sharedMesh : null;
                if (!server) { _palette[col] = paint; continue; }
                if (mesh && mesh.isReadable)
                {
                    if (!pigments.TryGetValue(mesh, out var data))
                    {
                        var colors = mesh.colors32;
                        if (colors.Length == mesh.vertexCount && colors.Length > 0)
                        {
                            Color mean = Color.clear;
                            foreach (var c in colors) mean += (Color)c;
                            data = new Pigment { Colors = colors, Indices = mesh.triangles, Points = col is MeshCollider ? null : mesh.vertices, Mean = mean / colors.Length };
                        }
                        pigments[mesh] = data;
                    }
                    paint.Pigment = data;
                    paint.Triangle = col is MeshCollider m && m.sharedMesh == mesh;
                }
                _palette[col] = paint;
            }
        }

        private Color Read(RaycastHit hit, Color fallback, bool exact = false)
        {
            if (!_palette.TryGetValue(hit.collider, out var part) || !part.Renderer) return fallback;
            Color color = exact && part.Pigment?.Points != null && !part.Triangle
                ? part.Pigment.Face(hit.transform, hit) : part.Pigment?.Sample(hit, part.Triangle) ?? Color.white;
            if (part.Material)
            {
                part.Renderer.GetPropertyBlock(_block, 0);
                if (_block.isEmpty) part.Renderer.GetPropertyBlock(_block);
                if (_block.HasColor(Tint)) color *= _block.GetColor(Tint);
                else if (part.Material.HasProperty(Tint)) color *= part.Material.GetColor(Tint);
            }
            color.a = 1;
            return color;
        }

        internal Color32 Dropper(RaycastHit hit) => Read(hit, Color.white, true);

        private bool Probe(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            int n = Physics.RaycastNonAlloc(origin, direction, _hits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var hit = _hits[i];
                if (hit.distance > distance || hit.collider is CharacterController ||
                    hit.collider.isTrigger && !MaskTargetRegistry.TryGet(hit.collider, out _)) continue;
                distance = hit.distance;
                nearest = hit;
            }
            return nearest.collider;
        }

        internal Color Sample(Vector3 center, ColorCamouflageConfig config, ref Collider previous)
        {
            Color ground = config.Ground;
            if (Probe(center, Vector3.down, 1, out var floor))
                ground = Players.WaterZone.Submerged(floor.point) ? config.Water : Read(floor, config.Timber);
            float best = config.WallReach;
            RaycastHit wall = default;
            for (int i = 0; i < 8; i++)
            {
                var d = Quaternion.Euler(0, i*45, 0) * Vector3.forward;
                if (!Probe(center, d, config.WallReach, out var hit) || hit.normal.y > .7f) continue;
                float score = hit.distance - (hit.collider == previous ? config.Hysteresis : 0);
                if (score >= best) continue;
                wall = hit;
                best = score;
            }
            previous = wall.collider;
            if (!previous) return ground;
            float weight = config.WallWeight * (1 - Mathf.SmoothStep(0, 1, wall.distance/config.WallReach));
            return Color.Lerp(ground, Read(wall, config.Timber), weight);
        }
    }
}
