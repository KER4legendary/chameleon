using System;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DefaultExecutionOrder(220), DisallowMultipleComponent, RequireComponent(typeof(ChameleonRig), typeof(ChameleonCalmness))]
    public sealed class ChameleonTailTwitch : MonoBehaviour
    {
        private readonly Transform[] _bones = new Transform[ChameleonRig.TailSegments];
        private readonly Quaternion[] _rest = new Quaternion[ChameleonRig.TailSegments];
        private ChameleonCalmness _meter;
        private CharacterStride _stride;
        private readonly float[] _trail = new float[ChameleonRig.TailSegments];
        private bool _ready, _posed;

        private void Awake()
        {
            _meter = GetComponent<ChameleonCalmness>();
            _stride = GetComponent<CharacterStride>();
            var rig = GetComponent<ChameleonRig>();
            if (!rig.IsValid()) { Debug.LogWarning("Tail animation requires six bound rig segments.", this); return; }
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i] = rig.Tail[i];
                _rest[i] = _bones[i].localRotation;
            }
            _ready = true;
        }

        public static float TipAmplitude(float calmness, CalmnessConfig cfg)
        {
            float c = Mathf.Clamp01(calmness);
            if (c >= cfg.CalmThreshold)
                return Mathf.Lerp(cfg.CalmTipDegrees, 0f, Mathf.InverseLerp(cfg.CalmThreshold, 1f, c));
            if (c > cfg.NervousThreshold)
                return Mathf.Lerp(cfg.NervousTipDegrees, cfg.CalmTipDegrees, Mathf.InverseLerp(cfg.NervousThreshold, cfg.CalmThreshold, c));
            return Mathf.Lerp(cfg.MaxTipDegrees, cfg.NervousTipDegrees, Mathf.InverseLerp(0f, cfg.NervousThreshold, c));
        }

        private void LateUpdate()
        {
            if (!_ready || !_meter.IsSpawned || !_meter.IsClient) { Restore(); return; }
            var cfg = _meter.Config;
            float calm = _meter.Calmness, amplitude = TipAmplitude(calm, cfg);
            // Crossfade fixed-frequency waves. Changing calmness must not rewind the phase mid-twitch.
            float stress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cfg.CalmThreshold, cfg.NervousThreshold, calm));
            var gait = _stride ? _stride.Motion : default;
            float moving = gait.Weight * (1f - gait.Hidden);
            float lag = 1 - Mathf.Exp(-Time.deltaTime * cfg.TrailResponse);
            float curl = gait.Turn * cfg.TurnDrag * moving;
            double time = _meter.NetworkManager.ServerTime.Time;
            double offset = (_meter.NetworkObjectId % 16UL) * (2d * Math.PI / 16d);
            double slow = time * cfg.CalmFrequencyHz * 2d * Math.PI + offset;
            double fast = time * cfg.NervousFrequencyHz * 2d * Math.PI + offset;
            for (int i = 0; i < _bones.Length; i++)
            {
                float phase = i * cfg.PhasePerSegment;
                float weight = Mathf.Lerp(cfg.TailBaseWeight, 1f, i / (float)(_bones.Length - 1));
                float wave = Mathf.Lerp((float)Math.Sin(slow - phase), (float)Math.Sin(fast - phase), stress);
                _trail[i] = Mathf.Lerp(_trail[i], i == 0 ? curl : _trail[i-1], lag);
                float step = Mathf.Sin(2 * Mathf.PI * gait.Phase - phase);
                float wag = step * cfg.StrideWag * moving + _trail[i];
                _bones[i].localRotation = _rest[i] * Quaternion.Euler(-moving * .6f,
                    wave * weight * amplitude + wag, 0);
            }
            _posed = true;
        }

        private void OnDisable() => Restore();
        private void Restore()
        {
            if (!_posed) return;
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i]) _bones[i].localRotation = _rest[i];
            Array.Clear(_trail, 0, _trail.Length);
            _posed = false;
        }
    }
}
