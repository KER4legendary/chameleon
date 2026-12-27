using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleon.Camouflage
{
    [DefaultExecutionOrder(100), DisallowMultipleComponent, RequireComponent(typeof(ChameleonCamouflage))]
    public sealed class CamouflageSkin : MonoBehaviour
    {
        [SerializeField] private Renderer[] _renderers;
        [SerializeField] private Material[] _unmaskedMaterials;
        private ChameleonCamouflage _morph;
        private SkinBlendBinding _binding;
        private Material _mask;
        private PropShell _shell;
        public float AppliedBlend { get; private set; }

        private void Awake() => _morph = GetComponent<ChameleonCamouflage>();
        private void LateUpdate()
        {
            if (_morph.IsSpawned && _morph.IsProp &&
                MaskTargetRegistry.TryResolve(_morph.TargetId, out var item) && item.CanCopyShape)
            {
                if (_binding != null) Restore();
                if (_shell == null) _shell = new PropShell(transform, _renderers);
                _shell.Show(item, _morph);
                AppliedBlend = 1f;
                return;
            }
            if (_morph.IsSpawned && _morph.CanExitSmoothly && _shell?.Leaving() == true) return;
            _shell?.Hide();
            if (_morph.IsSpawned && _morph.Revealed)
            {
                if (_mask || _binding == null)
                {
                    Restore();
                    var glow = _morph.Config.BlendTemplate;
                    if (glow) _binding = new SkinBlendBinding(_renderers, glow, glow, _unmaskedMaterials, true);
                }
                return;
            }
            if (!_morph.IsSpawned || _morph.State == CamoState.Normal ||
                !MaskTargetRegistry.TryResolve(_morph.TargetId, out var target)) { Restore(); return; }
            var template = _morph.Config.BlendTemplate;
            if (!template || !target.SkinMaterial) { Restore(); return; }
            if (_binding == null || _mask != target.SkinMaterial)
            {
                Restore();
                _binding = new SkinBlendBinding(_renderers, template, target.SkinMaterial, _unmaskedMaterials);
                _mask = target.SkinMaterial;
            }
            AppliedBlend = _morph.Blend;
            _binding.SetBlend(AppliedBlend);
        }

        private void Restore()
        {
            _shell?.Hide();
            _binding?.Dispose();
            _binding = null; _mask = null; AppliedBlend = 0f;
        }
        private void OnDisable() => Restore();
    }

    public sealed class SkinBlendBinding : IDisposable
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), MaskMap = Shader.PropertyToID("_MaskMap");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), MaskColor = Shader.PropertyToID("_MaskColor");
        private static readonly int BaseST = Shader.PropertyToID("_BaseMap_ST"), MaskST = Shader.PropertyToID("_MaskMap_ST");
        private static readonly int Blend = Shader.PropertyToID("_MorphBlend");
        private readonly List<Part> _parts = new List<Part>();
        private float _last = -1f;

        private sealed class Part
        {
            public Renderer Renderer;
            public Material[] Originals;
            public MaterialPropertyBlock[] OriginalBlocks, Working;
        }

        public SkinBlendBinding(Renderer[] renderers, Material template, Material mask, Material[] unmasked = null, bool reveal = false)
        {
            if (!template || !mask) throw new ArgumentNullException("A blend template and mask material are required.");
            if (renderers == null) return;
            foreach (var renderer in renderers)
            {
                if (!renderer) continue;
                var originals = renderer.sharedMaterials;
                var part = new Part { Renderer = renderer, Originals = originals,
                    OriginalBlocks = new MaterialPropertyBlock[originals.Length], Working = new MaterialPropertyBlock[originals.Length] };
                var swapped = (Material[])originals.Clone();
                for (int i = 0; i < originals.Length; i++)
                {
                    if (!originals[i] || (unmasked != null && Array.IndexOf(unmasked, originals[i]) >= 0)) continue;
                    var old = new MaterialPropertyBlock(); renderer.GetPropertyBlock(old, i);
                    part.OriginalBlocks[i] = old.isEmpty ? null : old;
                    var work = new MaterialPropertyBlock();
                    if (old.isEmpty) renderer.GetPropertyBlock(work); else renderer.GetPropertyBlock(work, i);
                    ReadSurface(originals[i], work, out var baseColor, out var baseTex, out var baseST);
                    ReadSurface(mask, null, out var maskColor, out var maskTex, out var maskST);
                    work.SetColor(BaseColor, baseColor); work.SetColor(MaskColor, maskColor);
                    work.SetTexture(BaseMap, baseTex); work.SetTexture(MaskMap, maskTex);
                    work.SetVector(BaseST, baseST); work.SetVector(MaskST, maskST);
                    work.SetFloat(Blend, 0f);
                    work.SetFloat("_Reveal", reveal ? 1f : 0f);
                    part.Working[i] = work; swapped[i] = template;
                }
                renderer.sharedMaterials = swapped;
                _parts.Add(part);
            }
            SetBlend(0f);
        }

        private static void ReadSurface(Material mat, MaterialPropertyBlock overrides,
            out Color color, out Texture tex, out Vector4 st)
        {
            var c = mat.HasProperty("_BaseColor") ? "_BaseColor" : MainProperty(mat, ShaderPropertyFlags.MainColor) ?? "_Color";
            color = overrides != null && overrides.HasColor(c) ? overrides.GetColor(c) :
                mat.HasProperty(c) ? mat.GetColor(c) : Color.white;
            var map = mat.HasProperty("_BaseMap") ? "_BaseMap" : MainProperty(mat, ShaderPropertyFlags.MainTexture) ?? (mat.HasProperty("_MainTex") ? "_MainTex" : null);
            tex = null; st = new Vector4(1f, 1f, 0f, 0f);
            if (map != null)
            {
                tex = overrides != null && overrides.HasTexture(map) ? overrides.GetTexture(map) : mat.GetTexture(map);
                var scale = mat.GetTextureScale(map); var offset = mat.GetTextureOffset(map);
                var key = map + "_ST";
                st = overrides != null && overrides.HasVector(key) ? overrides.GetVector(key) :
                    new Vector4(scale.x, scale.y, offset.x, offset.y);
            }
            if (!tex) tex = Texture2D.whiteTexture;
        }

        private static string MainProperty(Material material, ShaderPropertyFlags flag)
        {
            var shader = material.shader;
            if (!shader) return null;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
                if ((shader.GetPropertyFlags(i) & flag) != 0) return shader.GetPropertyName(i);
            return null;
        }

        public void SetBlend(float blend)
        {
            blend = Mathf.Clamp01(blend);
            if (blend == _last) return;
            _last = blend;
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                for (int i = 0; i < part.Working.Length; i++)
                {
                    var b = part.Working[i]; if (b == null) continue;
                    b.SetFloat(Blend, blend);
                    part.Renderer.SetPropertyBlock(b, i);
                }
            }
        }

        public void Dispose()
        {
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                part.Renderer.sharedMaterials = part.Originals;
                for (int i = 0; i < part.Originals.Length; i++)
                    if (part.Working[i] != null) part.Renderer.SetPropertyBlock(part.OriginalBlocks[i], i);
            }
            _parts.Clear();
        }
    }
}
