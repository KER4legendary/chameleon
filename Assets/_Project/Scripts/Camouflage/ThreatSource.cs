using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent]
    public sealed class ThreatSource : MonoBehaviour
    {
        [SerializeField] private Transform _aimPoint;
        public Transform AimPoint => _aimPoint ? _aimPoint : transform;

        private void OnEnable() { if (Application.isPlaying) LocalThreats.Register(this); }
        private void OnDisable() => LocalThreats.Unregister(this);
    }

    /// <summary>A local presentation choice. No scene scans, target IDs or network writes.</summary>
    public static class LocalThreats
    {
        private static readonly List<ThreatSource> Active = new List<ThreatSource>();
        private static ThreatSource _override;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Active.Clear(); _override = null; }

        internal static void Register(ThreatSource source)
        {
            if (source && !Active.Contains(source)) Active.Add(source);
        }
        internal static void Unregister(ThreatSource source)
        {
            Active.Remove(source);
            if (_override == source) _override = null;
        }

        public static void SetOverride(ThreatSource source)
        {
            _override = source && source.isActiveAndEnabled && Active.Contains(source) ? source : null;
        }

        public static bool TryGetCurrent(Vector3 observer, out ThreatSource source)
        {
            source = _override;
            if (source && source.isActiveAndEnabled) return true;
            source = null;
            float best = float.PositiveInfinity;
            foreach (var candidate in Active)
            {
                if (!candidate || !candidate.isActiveAndEnabled) continue;
                float distance = (candidate.AimPoint.position - observer).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                source = candidate;
            }
            return source != null;
        }
    }
}
