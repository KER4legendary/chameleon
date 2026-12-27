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
        [Min(.1f)] public float CapacitySeconds = 10f;
        [Min(.1f)] public float SecondsPerFly = 1f;
        [Min(.01f)] public float ObjectReach = 1.5f;
        [Min(.01f)] public float EnterSeconds = 0.22f;
        [Min(.01f)] public float ExitSeconds = 0.26f;
        [Min(.01f)] public float ExitSearch = 1.25f;
        [Min(.01f)] public float MaxLevelChange = 0.36f;
        [Min(.01f)] public float MapLimit = 49f;
        [Header("Observation")]
        [Min(.01f)] public float OpenSeconds = 0.25f;
        [Min(.01f)] public float CloseSeconds = 0.15f;
        [Min(.01f)] public float ReopenDelay = 0.25f;
        [Min(.01f)] public float PeekFov = 73f;
        [Min(.01f)] public float NearClip = 0.025f;
        [Min(.01f)] public float LookInterval = 0.08f;
        [Min(.01f)] public float EyeResponse = 15f;
        [Min(.01f)] public float BlinkPeriod = 3.3f;
        [Min(.01f)] public float BlinkDuration = 0.16f;
        [Min(.01f)] public float AlertRadius = 4f;
        [Min(.01f)] public float GlanceDegrees = 4f;
        [Header("Colour")]
        [Min(.01f)] public float ColorSeconds = 0.42f;
        [Min(.01f)] public float SampleInterval = 0.18f;
        [Min(.01f)] public float SurfaceReach = 0.8f;
        [Min(.01f)] public float BotPeekSeconds = 1.35f;
        [SerializeField] private Material _blendTemplate;
        public Material BlendTemplate => _blendTemplate;
    }
}
