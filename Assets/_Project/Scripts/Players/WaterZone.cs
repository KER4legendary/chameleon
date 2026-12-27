using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Players
{
    // Segments follow the same centreline and surface height as the authored brook mesh.
    public sealed class WaterZone : MonoBehaviour
    {
        [SerializeField] private Vector3[] _line;
        [SerializeField] private float _halfWidth;
        [SerializeField] private Vector3 _pond;
        [SerializeField] private float _radius;
        private static readonly List<WaterZone> Zones = new List<WaterZone>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetZones() => Zones.Clear();
        private void OnEnable() => Zones.Add(this);
        private void OnDisable() => Zones.Remove(this);

        public static bool Pond(Vector3 feet, out float level)
        {
            foreach (var zone in Zones)
            {
                Vector3 center = zone.transform.TransformPoint(zone._pond);
                level = center.y;
                if (feet.y > level + .04f || feet.y < level - .48f) continue;
                feet.y = level;
                if (Vector3.Distance(feet, center) <= zone._radius - .95f) return true;
            }
            level = 0;
            return false;
        }

        public static bool Submerged(Vector3 feet)
        {
            foreach (var zone in Zones)
                if (zone && zone.Contains(zone.transform.InverseTransformPoint(feet))) return true;
            return false;
        }

        private bool Contains(Vector3 p)
        {
            if (p.y > _pond.y) return false;
            p.y = _pond.y;
            if ((p - _pond).sqrMagnitude <= _radius * _radius) return true;
            for (int i = 1; i < _line.Length; i++)
            {
                Vector3 a = _line[i - 1], segment = _line[i] - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, segment) / segment.sqrMagnitude);
                if ((p - (a + t * segment)).sqrMagnitude <= _halfWidth * _halfWidth) return true;
            }
            return false;
        }
    }
}
