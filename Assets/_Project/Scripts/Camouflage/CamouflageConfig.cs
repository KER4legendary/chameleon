using UnityEngine;

namespace Chameleon.Camouflage
{
    [CreateAssetMenu(menuName = "Chameleon/Camouflage Configuration")]
    public sealed class CamouflageConfig : ScriptableObject
    {
        [field: SerializeField, Min(0f)] public float AimDistance { get; private set; } = 3f;
        [field: SerializeField, Min(0.01f)] public float MorphDuration { get; private set; } = 2.5f;
        [field: SerializeField, Range(0f, 1f)] public float HiddenMoveMultiplier { get; private set; } = 0.5f;
        [field: SerializeField, Min(0f)] public float BreakSpeed { get; private set; } = 1.5f;
        [field: SerializeField] public LayerMask AimMask { get; private set; } = Physics.DefaultRaycastLayers;
        [SerializeField] private Material _blendTemplate;
        public Material BlendTemplate => _blendTemplate;
    }
}
