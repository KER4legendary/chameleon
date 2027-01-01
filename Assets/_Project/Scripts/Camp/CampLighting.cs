using UnityEngine;

namespace Chameleon.Camp
{
    // Standard Lit characters use the scene lights directly. Painted meshes share the same
    // positions, colours and intensities, even when a large terrain tile spans many lights.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CampLighting : MonoBehaviour
    {
        [SerializeField] private Light[] _lamps;
        private const int Count = 7;
        private static readonly int Points = Shader.PropertyToID("_CampPoints");
        private static readonly int Tints = Shader.PropertyToID("_CampTints");
        private static readonly int Active = Shader.PropertyToID("_CampLighting");
        private readonly Vector4[] _points = new Vector4[Count], _tints = new Vector4[Count];
        private float _fire, _stove;
        private bool _animated;
        private static readonly int Entry = Shader.PropertyToID("_CabinEntry");
        private static readonly int Leaf = Shader.PropertyToID("_CabinLeaf");

        // Match the projected opening to the visible door, including a half-open pause.
        internal static void SetDoorway(Vector3 hinge, float width, float height, float angle)
        {
            float a = angle * Mathf.Deg2Rad;
            Shader.SetGlobalVector(Entry, new Vector4(hinge.x, hinge.y, hinge.z, width));
            Shader.SetGlobalVector(Leaf, new Vector4(width * Mathf.Cos(a), width * Mathf.Sin(a), height, 0));
        }

        private void OnEnable() => UpdateLighting();
        private void Update() => UpdateLighting();

        private void UpdateLighting()
        {
            if (_lamps == null || _lamps.Length != Count) return;
            // Keep the authored values untouched in the Scene view.
            if (Application.isPlaying && _lamps[0] && _lamps[2])
            {
                if (!_animated)
                {
                    _fire = _lamps[0].intensity;
                    _stove = _lamps[2].intensity;
                    _animated = true;
                }
                float time = Time.unscaledTime;
                _lamps[0].intensity = _fire * (1f + .085f * Mathf.Sin(time*8.6f) + .038f * Mathf.Sin(time*13.4f));
                _lamps[2].intensity = _stove * (1f + .047f * Mathf.Sin(time*5.7f) + .031f * Mathf.Cos(time*11.1f));
            }
            for (int i = 0; i < Count; ++i)
            {
                var lamp = _lamps[i];
                if (!lamp)
                {
                    _tints[i] = default;
                    continue;
                }
                Vector3 p = lamp.transform.position;
                _points[i] = new Vector4(p.x, p.y, p.z, 1f / Mathf.Max(.01f, lamp.range * lamp.range));
                Color c = lamp.color;
                _tints[i] = new Vector4(c.r, c.g, c.b, lamp.isActiveAndEnabled ? lamp.intensity : 0f);
            }
            Shader.SetGlobalVectorArray(Points, _points);
            Shader.SetGlobalVectorArray(Tints, _tints);
            Shader.SetGlobalFloat(Active, 1f);
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(Active, 0f);
            if (!_animated) return;
            _animated = false;
            if (_lamps == null || _lamps.Length != Count) return;
            if (_lamps[0]) _lamps[0].intensity = _fire;
            if (_lamps[2]) _lamps[2].intensity = _stove;
        }
    }
}
