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
        private bool _color;
        private readonly WatchEyes _eyes = new();
        private Transform _visual;
        private Vector3 _scale;
        private bool[] _off;
        public float AppliedBlend { get; private set; }

        private void Awake() => _morph = GetComponent<ChameleonCamouflage>();
        private void LateUpdate()
        {
            if (_morph.IsProp && MaskTargetRegistry.TryResolve(_morph.TargetId, out var prop))
            {
                Attach(prop);
                return;
            }
            RestoreBody();
            if (_morph.IsSpawned && !_morph.Revealed && _morph.Actor && _morph.Actor.Match &&
                _morph.Actor.IsFree && !_morph.Actor.RoundOver)
            {
                var tint = _morph.Tint;
                float seconds = _morph.Config.ColorMode.Transition;
                Color sample = tint.At(_morph.Now, seconds);
                if (sample.a > .001f)
                {
                    if (!_color)
                    {
                        Restore();
                        var paint = _morph.Config.BlendTemplate;
                        _binding = new SkinBlendBinding(_renderers, paint, paint, _unmaskedMaterials);
                        _color = true;
                    }
                    AppliedBlend = sample.a;
                    float progress = Mathf.Clamp01((float)(_morph.Now-tint.EnabledAt) / seconds);
                    _binding.SetPigment(sample, progress, transform.position.y);
                    return;
                }
            }
            if (_color) Restore();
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

        private void Attach(MaskTarget prop)
        {
            if (!_visual)
            {
                Restore();
                _visual = _morph.Visual;
                _scale = _visual.localScale;
                _off ??= new bool[_renderers.Length];
                for (int i = 0; i < _off.Length; i++) _off[i] = _renderers[i].forceRenderingOff;
                var paint = _morph.Config.BlendTemplate;
                _binding = new SkinBlendBinding(_renderers, paint, paint, _unmaskedMaterials);
                _color = true;
            }

            var visit = _morph.Charge;
            var clock = _morph.Now;
            float amount = 1 - visit.Body(clock, _morph.Config);
            Vector3 surface = prop.transform.TransformPoint(visit.LocalContact);
            Vector3 normal = prop.transform.TransformDirection(visit.LocalNormal);
            Vector3 up = Mathf.Abs(normal.y) > .85f ? prop.transform.forward : Vector3.up;
            float lean = visit.Lean(clock, _morph.Config);
            var rotation = Quaternion.LookRotation(-normal, up) * Quaternion.Euler(0, 0, lean * 53);
            // Flatten the belly against the surface. The root and the server's exit stay
            // on the entry side. Stride resets this visual transform before each draw.
            Vector3 center = surface + normal * (.09f * visit.BodyScale);
            Vector3 anchor = center - rotation * Vector3.up * (.36f * visit.BodyScale);
            var foot = visit.Mode == CamoState.LeavingObject ? visit.Exit : visit.Entry;
            _visual.SetPositionAndRotation(Vector3.Lerp(foot, anchor, amount),
                Quaternion.Slerp(_visual.rotation, rotation, amount));
            _visual.localScale = Vector3.Scale(_scale, Vector3.Lerp(Vector3.one,
                new Vector3(1, 1, .53f) * visit.BodyScale, amount));

            // Only hide the local body inside its own observation camera.
            for (int i = 0; i < _renderers.Length; i++)
                _renderers[i].forceRenderingOff = _off[i] || (_morph.IsOwner && amount >= .999f);
            Color pigment = visit.Pigment;
            pigment.a = amount;
            _binding.SetPigment(pigment, 1, _visual.position.y);
            AppliedBlend = amount;
            _eyes.Draw(_morph);
        }

        private void RestoreBody()
        {
            if (!_visual) return;
            _visual.localScale = _scale;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i]) _renderers[i].forceRenderingOff = _off[i];
            _visual = null;
        }

        private void Restore()
        {
            RestoreBody();
            _binding?.Dispose();
            _binding = null; _color = false; _mask = null; AppliedBlend = 0f;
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

        public void SetPigment(Color color, float progress, float feet)
        {
            foreach (var part in _parts)
            {
                if (!part.Renderer) continue;
                for (int i = 0; i < part.Working.Length; ++i)
                {
                    var block = part.Working[i];
                    if (block == null) continue;
                    block.SetColor(MaskColor, color);
                    block.SetFloat(Blend, color.a);
                    block.SetVector("_Adapt", new Vector4(1, progress, feet, 0));
                    part.Renderer.SetPropertyBlock(block, i);
                }
            }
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
