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
        [Header("Camp disguise")]
        [Min(.1f)] public float CapacitySeconds = 5f;
        [Min(.1f)] public float SecondsPerFly = 1f;
        [Min(.1f)] public float MaxPropSize = 1.8f;
        [Min(.01f)] public float PropSettleSeconds = .2f;
        [SerializeField] private Material _blendTemplate;
        public Material BlendTemplate => _blendTemplate;

        // IsRunning is published only for actual movement. Water and breath holding
        // can reduce a sprint below the speed threshold for ordinary walking.
        public bool BreaksDisguise(bool running, float speed, float settle) =>
            running || (settle >= 1f && speed > BreakSpeed);
    }
}
