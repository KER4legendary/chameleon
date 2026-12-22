using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent, RequireComponent(typeof(Collider))]
    public sealed class MaskTarget : MonoBehaviour
    {
        [SerializeField] private ulong _targetId;
        [SerializeField] private Material _skinMaterial;
        [SerializeField] private string _displayName;
        public ulong TargetId => _targetId;
        public Material SkinMaterial => _skinMaterial;
        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? name : _displayName;
        public bool IsConfigured => _targetId != 0 && _skinMaterial;

        private void OnEnable() { if (Application.isPlaying) MaskTargetRegistry.Add(this); }
        private void OnDisable() { if (Application.isPlaying) MaskTargetRegistry.Remove(this); }
    }

    public static class MaskTargetRegistry
    {
        private static readonly Dictionary<ulong, HashSet<MaskTarget>> Targets = new Dictionary<ulong, HashSet<MaskTarget>>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Targets.Clear();

        internal static void Add(MaskTarget target)
        {
            if (!target.IsConfigured)
            {
                Debug.LogError($"MaskTarget {target.name} needs a baked scene ID and a skin material.", target);
                return;
            }
            if (!Targets.TryGetValue(target.TargetId, out var set))
                Targets.Add(target.TargetId, set = new HashSet<MaskTarget>());
            set.Add(target);
            if (set.Count > 1)
                Debug.LogError($"Duplicate MaskTarget ID {target.TargetId}; ambiguous targets will not resolve.", target);
        }

        internal static void Remove(MaskTarget target)
        {
            if (!Targets.TryGetValue(target.TargetId, out var set)) return;
            set.Remove(target);
            if (set.Count == 0) Targets.Remove(target.TargetId);
        }

        public static bool TryResolve(ulong id, out MaskTarget target)
        {
            target = null;
            if (id == 0 || !Targets.TryGetValue(id, out var set) || set.Count != 1) return false;
            foreach (var t in set) target = t;
            return target && target.isActiveAndEnabled && target.IsConfigured;
        }
    }
}
