using UnityEngine;

namespace Chameleon.Players
{
    [CreateAssetMenu(menuName = "Chameleon/Player Configuration")]
    public class ChameleonConfig : ScriptableObject
    {
        [field: Header("Locomotion")]
        [field: SerializeField, Min(0f)] public float WalkSpeed { get; private set; } = 2f;
        [field: SerializeField, Range(.1f, 1f)] public float WaterMultiplier { get; private set; } = .5f;
        [field: SerializeField, Min(0f)] public float RunSpeed { get; private set; } = 4.6f;
        [field: SerializeField, Min(0f)] public float Acceleration { get; private set; } = 12f;
        [field: SerializeField, Min(0f)] public float TurnSpeed { get; private set; } = 540f;
        [field: SerializeField, Min(.1f)] public float Gravity { get; private set; } = 20f;
        [Min(.05f)] public float JumpHeight = .85f;
        [Min(.05f)] public float LandingSeconds = .18f;
        [field: SerializeField, Min(0f)] public float GroundStickSpeed { get; private set; } = 2f;
        [field: SerializeField, Min(0f)] public float RemoteSmoothing { get; private set; } = 14f;
        [field: SerializeField, Min(0f)] public float StopSpeedEpsilon { get; private set; } = 0.02f;

        [Header("Chameleon stamina (fraction per second)")]
        [Min(.01f)] public float SprintDrain = .18f;
        [Min(.01f)] public float RestRecovery = .24f;
        [Range(.05f, 1)] public float ResumeSprint = .25f;

        [field: Header("Procedural run")]
        [field: SerializeField, Min(0.01f)] public float StrideLength { get; private set; } = 1.65f;
        [field: SerializeField, Min(0f)] public float BodyRollDegrees { get; private set; } = 9f;
        [field: SerializeField, Range(0f, 0.5f)] public float SquashStretchAmount { get; private set; } = 0.09f;

        [field: Header("Procedural gait")]
        [field: SerializeField, Range(0f, 60f)] public float LegSwing { get; private set; } = 36f;
        [field: SerializeField, Range(0f, 90f)] public float KneeBend { get; private set; } = 42f;
        [field: SerializeField, Range(0f, 60f)] public float ArmSwing { get; private set; } = 29f;

        [field: SerializeField, Min(1f)] public float CameraReturn { get; private set; } = 9f;
        [field: SerializeField, Min(0f)] public float HipShift { get; private set; } = 0.018f;
        [field: SerializeField, Range(0f, 85f)] public float HideBend { get; private set; } = 55f;
        [field: SerializeField, Range(0f, 30f)] public float TurnLean { get; private set; } = 11f;
        [field: SerializeField, Range(0f, 35f)] public float ForwardLean { get; private set; } = 13f;
        [field: SerializeField, Min(0f)] public float BreathHz { get; private set; } = 0.36f;
        [field: SerializeField, Min(1f)] public float PoseResponse { get; private set; } = 14f;
        [field: Header("Visual transfer")]
        [field: SerializeField, Min(.01f)] public float TransferSeconds { get; private set; } = .32f;
        [field: SerializeField, Min(0f)] public float PickupArc { get; private set; } = 1.12f;
        [field: SerializeField, Min(0f)] public float ReleaseArc { get; private set; } = .24f;
        [field: SerializeField, Min(0f)] public float TransferLimit { get; private set; } = 4f;

        [field: Header("Orbit")]
        [field: SerializeField, Min(0f)] public float PivotHeight { get; private set; } = 1.15f;
        [field: SerializeField, Min(0f)] public float LookSensitivity { get; private set; } = 0.09f;
        [field: SerializeField, Min(0f)] public float ZoomStep { get; private set; } = 0.6f;
        [field: SerializeField, Min(0f)] public float MinDistance { get; private set; } = 3f;
        [field: SerializeField, Min(0f)] public float MaxDistance { get; private set; } = 8f;
        [field: SerializeField, Min(0f)] public float StartDistance { get; private set; } = 5f;
        [field: SerializeField] public float MinPitch { get; private set; } = -15f;
        [field: SerializeField] public float MaxPitch { get; private set; } = 75f;
        [field: SerializeField] public float StartPitch { get; private set; } = 25f;

        protected void OnValidate()
        {
            RunSpeed = Mathf.Max(WalkSpeed, RunSpeed);
            MaxDistance = Mathf.Max(MinDistance, MaxDistance);
            StartDistance = Mathf.Clamp(StartDistance, MinDistance, MaxDistance);
            MaxPitch = Mathf.Max(MinPitch, MaxPitch);
            StartPitch = Mathf.Clamp(StartPitch, MinPitch, MaxPitch);
        }
    }
}
