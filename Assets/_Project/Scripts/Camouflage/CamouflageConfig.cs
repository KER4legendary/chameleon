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
        [Tooltip("Local highlight on the targeted prop. Alpha controls strength.")]
        public Color AimGlow = new(1f, .82f, .09f, .22f);
        [Header("Camp disguise")]
        [Min(.01f)] public float EnterSeconds = 0.22f;
        [Min(.01f)] public float ExitSeconds = 0.26f;
        [Min(.01f)] public float ExitSearch = 1.25f;
        [Min(.01f)] public float MaxLevelChange = 0.36f;
        [Min(.01f)] public float MapLimit = 49f;
        [Header("Surface cling")]
        [Min(.1f)] public float SurfaceReach = 1.5f;
        [Min(.1f)] public float DropperReach = 1.25f;
        [Range(0, 1)] public float MaxNormalY = .55f;
        [Min(.05f)] public float PoseSeconds = .38f;
        [Min(.01f)] public float NearClip = 0.025f;
        [Min(.01f)] public float LookInterval = 0.08f;
        public ColorCamouflageConfig ColorMode;
        [SerializeField] private Material _blendTemplate;
        public Material BlendTemplate => _blendTemplate;
    }
}
