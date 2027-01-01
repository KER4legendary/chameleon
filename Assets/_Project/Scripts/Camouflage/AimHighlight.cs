using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // One local observer. Never write the shared material or the pigment sampled by SurfacePalette.
    internal sealed class AimHighlight
    {
        private static readonly int Glow = Shader.PropertyToID("_AimGlow");
        private readonly List<MaterialPropertyBlock> _originals = new();
        private MaterialPropertyBlock _working;
        private MeshRenderer[] _parts;
        private Color _color;

        internal void Show(MaskTarget target, Color color)
        {
            var parts = target && color.a > 0 ? target.Renderers : null;
            if (parts == _parts && color == _color) return;
            Clear();
            if (parts == null) return;

            _parts = parts;
            _color = color;
            _working ??= new MaterialPropertyBlock();
            for (int i = 0; i < parts.Length; ++i)
            {
                if (i == _originals.Count) _originals.Add(new MaterialPropertyBlock());
                var part = parts[i];
                if (!part) continue;
                part.GetPropertyBlock(_originals[i]);
                part.GetPropertyBlock(_working);
                _working.SetVector(Glow, color);
                part.SetPropertyBlock(_working);
            }
        }

        internal void Clear()
        {
            if (_parts == null) return;
            for (int i = 0; i < _parts.Length; ++i)
            {
                var part = _parts[i];
                if (!part) continue;
                // A new round can replace the whole block with a fresh prop tint.
                part.GetPropertyBlock(_working);
                if (!_working.HasVector(Glow)) continue;
                var original = _originals[i];
                part.SetPropertyBlock(original.isEmpty ? null : original);
            }
            _parts = null;
        }
    }
}
