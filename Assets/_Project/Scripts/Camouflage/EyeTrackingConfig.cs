using UnityEngine;

namespace Chameleon.Camouflage
{
    [CreateAssetMenu(menuName = "Chameleon/Eye Tracking Configuration")]
    public sealed class EyeTrackingConfig : ScriptableObject
    {
        [field: SerializeField, Range(0f, 180f)] public float MaxYawDegrees { get; private set; } = 60f;
        [field: SerializeField, Range(0f, 90f)] public float MaxPitchDegrees { get; private set; } = 30f;
        [field: SerializeField, Min(0f)] public float TurnDegreesPerSecond { get; private set; } = 240f;
    }
}
