using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent]
    public sealed class ThreatSource : MonoBehaviour, IThreatSource
    {
        [SerializeField] private Transform _aimPoint;
        [SerializeField] private bool _isSuspicious;
        public Transform AimPoint => _aimPoint ? _aimPoint : transform;
        public Vector3 Position => AimPoint.position;
        public bool IsSuspicious => _isSuspicious;

        private void OnEnable() { if (Application.isPlaying) LocalThreats.Register(this); }
        private void OnDisable() => LocalThreats.Unregister(this);
    }

    /// <summary>Register on enable, unregister on disable/disposal. No scene scans or network writes.</summary>
    public static class LocalThreats
    {
        private static readonly List<IThreatSource> Active = new List<IThreatSource>();
        private static IThreatSource _override;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Active.Clear(); _override = null; }

        private static bool Available(IThreatSource source)
        {
            if (ReferenceEquals(source, null) || (source is Object obj && !obj)) return false;
            return !(source is Behaviour component) || component.isActiveAndEnabled;
        }
        private static int IndexOf(IThreatSource source)
        {
            for (int i = 0; i < Active.Count; i++)
                if (ReferenceEquals(Active[i], source)) return i;
            return -1;
        }
        public static void Register(IThreatSource source)
        {
            if (Available(source) && IndexOf(source) < 0) Active.Add(source);
        }
        public static void Unregister(IThreatSource source)
        {
            int index = IndexOf(source);
            if (index >= 0) Active.RemoveAt(index);
            if (ReferenceEquals(_override, source)) _override = null;
        }
        public static void SetOverride(IThreatSource source) =>
            _override = Available(source) && IndexOf(source) >= 0 ? source : null;

        // Only gaze honors the local override. A nearby secondary threat must still affect calmness.
        public static bool TryGetCurrent(Vector3 observer, out IThreatSource source)
        {
            source = _override;
            return Available(source) || TryGetNearest(observer, out source);
        }
        public static bool TryGetNearest(Vector3 observer, out IThreatSource source)
        {
            source = null;
            float best = float.PositiveInfinity;
            foreach (var candidate in Active)
            {
                if (!Available(candidate)) continue;
                float distance = (candidate.Position - observer).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                source = candidate;
            }
            return !ReferenceEquals(source, null);
        }
    }
}
