using UnityEngine;

namespace Chameleon.Camouflage
{
    [CreateAssetMenu(menuName = "Chameleon/Eye Tracking Configuration")]
    public sealed class EyeTrackingConfig : ScriptableObject
    {
        [field: SerializeField, Range(0f, 180f)] public float MaxYawDegrees { get; private set; } = 60f;
        [field: SerializeField, Range(0f, 90f)] public float MaxPitchDegrees { get; private set; } = 30f;
        [field: SerializeField, Min(0f)] public float TurnDegreesPerSecond { get; private set; } = 240f;
        [Range(0,30)] public float BobDegrees = 12f;
        [Min(.05f)] public float EyeCycles = 1.65f;
        [Tooltip("Inward, downward and backward travel in the head's local space when clinging.")]
        public Vector3 ClosedEyeInset = new Vector3(.023f, .0045f, .030f);
        [Range(.01f, 1f)] public float ClosedEyeScale = .96f;
        [Min(.05f)] public float TongueSpring = 16f;
        [Min(.05f)] public float TongueDrag = 10f;
        [Range(0,45)] public float TongueDegrees = 26f;
        [Min(.01f)] public float TongueInertia = 2.1f;
    }
}
