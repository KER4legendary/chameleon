using UnityEngine;

namespace Chameleon.Players
{
    [CreateAssetMenu(menuName = "Chameleon/Player Configuration")]
    public sealed class ChameleonConfig : ScriptableObject
    {
        [field: Header("Locomotion")]
        [field: SerializeField, Min(0f)] public float WalkSpeed { get; private set; } = 2f;
        [field: SerializeField, Min(0f)] public float RunSpeed { get; private set; } = 4.5f;
        [field: SerializeField, Min(0f)] public float Acceleration { get; private set; } = 12f;
        [field: SerializeField, Min(0f)] public float TurnSpeed { get; private set; } = 540f;
        [field: SerializeField, Min(0f)] public float Gravity { get; private set; } = 20f;
        [field: SerializeField, Min(0f)] public float GroundStickSpeed { get; private set; } = 2f;
        [field: SerializeField, Min(0f)] public float RemoteSmoothing { get; private set; } = 14f;
        [field: SerializeField, Min(0f)] public float StopSpeedEpsilon { get; private set; } = 0.02f;

        [field: Header("Procedural run")]
        [field: SerializeField, Min(0.01f)] public float StrideLength { get; private set; } = 1.65f;
        [field: SerializeField, Min(0f)] public float BodyRollDegrees { get; private set; } = 9f;
        [field: SerializeField, Range(0f, 0.5f)] public float SquashStretchAmount { get; private set; } = 0.09f;

        [field: Header("Orbit")]
        [field: SerializeField, Min(0f)] public float PivotHeight { get; private set; } = 1.15f;
        [field: SerializeField, Min(0f)] public float LookSensitivity { get; private set; } = 0.15f;
        [field: SerializeField, Min(0f)] public float ZoomStep { get; private set; } = 0.6f;
        [field: SerializeField, Min(0f)] public float MinDistance { get; private set; } = 3f;
        [field: SerializeField, Min(0f)] public float MaxDistance { get; private set; } = 8f;
        [field: SerializeField, Min(0f)] public float StartDistance { get; private set; } = 5f;
        [field: SerializeField] public float MinPitch { get; private set; } = -15f;
        [field: SerializeField] public float MaxPitch { get; private set; } = 75f;
        [field: SerializeField] public float StartPitch { get; private set; } = 25f;

        private void OnValidate()
        {
            RunSpeed = Mathf.Max(WalkSpeed, RunSpeed);
            MaxDistance = Mathf.Max(MinDistance, MaxDistance);
            StartDistance = Mathf.Clamp(StartDistance, MinDistance, MaxDistance);
            MaxPitch = Mathf.Max(MinPitch, MaxPitch);
            StartPitch = Mathf.Clamp(StartPitch, MinPitch, MaxPitch);
        }
    }
}
