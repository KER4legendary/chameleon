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
        private bool _ready, _posed;

        private void Awake()
        {
            _meter = GetComponent<ChameleonCalmness>();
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
            double time = _meter.NetworkManager.ServerTime.Time;
            double offset = (_meter.NetworkObjectId % 16UL) * (2d * Math.PI / 16d);
            double slow = time * cfg.CalmFrequencyHz * 2d * Math.PI + offset;
            double fast = time * cfg.NervousFrequencyHz * 2d * Math.PI + offset;
            for (int i = 0; i < _bones.Length; i++)
            {
                float phase = i * cfg.PhasePerSegment;
                float weight = Mathf.Lerp(cfg.TailBaseWeight, 1f, i / (float)(_bones.Length - 1));
                float wave = Mathf.Lerp((float)Math.Sin(slow - phase), (float)Math.Sin(fast - phase), stress);
                _bones[i].localRotation = _rest[i] * Quaternion.AngleAxis(wave * weight * amplitude, Vector3.up);
            }
            _posed = true;
        }

        private void OnDisable() => Restore();
        private void Restore()
        {
            if (!_posed) return;
            for (int i = 0; i < _bones.Length; i++)
                if (_bones[i]) _bones[i].localRotation = _rest[i];
            _posed = false;
        }
    }
}
