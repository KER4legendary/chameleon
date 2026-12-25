using UnityEngine;

namespace Chameleon.Camouflage
{
    [CreateAssetMenu(menuName = "Chameleon/Calmness Configuration")]
    public sealed class CalmnessConfig : ScriptableObject
    {
        [field: Header("Tail follow-through")]
        [field: SerializeField, Min(1f)] public float TrailResponse { get; private set; } = 18f;
        [field: SerializeField, Range(0, 8)] public float TurnDrag { get; private set; } = 4f;
        [field: SerializeField, Range(0, 6)] public float StrideWag { get; private set; } = 2.5f;
        [field: Header("Calmness and breath")]
        [field: SerializeField, Range(0f,1f)] public float StartCalmness { get; private set; } = 1f;
        [field: SerializeField, Min(.01f)] public float Radius { get; private set; } = 6f;
        [field: SerializeField, Min(0f)] public float DrainRate { get; private set; } = .18f;
        [field: SerializeField, Min(0f)] public float RecoveryRate { get; private set; } = .12f;
        [field: SerializeField, Range(0f,1f)] public float BreathMoveMultiplier { get; private set; } = .3f;

        [field: Header("Tail (degrees, hertz and radians per segment)")]
        [field: SerializeField, Range(0.01f,1f)] public float CalmThreshold { get; private set; } = .7f;
        [field: SerializeField, Range(0f,.99f)] public float NervousThreshold { get; private set; } = .3f;
        [field: SerializeField, Min(0f)] public float CalmTipDegrees { get; private set; } = .6f;
        [field: SerializeField, Min(0f)] public float NervousTipDegrees { get; private set; } = 8f;
        [field: SerializeField, Min(0f)] public float MaxTipDegrees { get; private set; } = 14f;
        [field: SerializeField, Min(0f)] public float CalmFrequencyHz { get; private set; } = .6f;
        [field: SerializeField, Min(0f)] public float NervousFrequencyHz { get; private set; } = 4.5f;
        [field: SerializeField] public float PhasePerSegment { get; private set; } = .55f;
        [field: SerializeField, Range(0f,1f)] public float TailBaseWeight { get; private set; } = .35f;

        [field: Header("HUD")]
        [field: SerializeField] public Color CalmColor { get; private set; } = new Color(.2f,.81f,.36f);
        [field: SerializeField] public Color MidColor { get; private set; } = new Color(1f,.81f,.16f);
        [field: SerializeField] public Color NervousColor { get; private set; } = new Color(.93f,.2f,.15f);

        [field: Header("Optional debug mannequin (metres and seconds)")]
        [field: SerializeField] public Vector3 DebugCenterOffset { get; private set; } = new Vector3(6f,0f,0f);
        [field: SerializeField, Min(0f)] public float DebugAmplitude { get; private set; } = 5f;
        [field: SerializeField, Min(.01f)] public float DebugPeriod { get; private set; } = 12f;

        private void OnValidate()
        {
            Radius = Mathf.Max(.01f, Radius); DebugPeriod = Mathf.Max(.01f, DebugPeriod);
            CalmThreshold = Mathf.Clamp(CalmThreshold, .01f, 1f);
            NervousThreshold = Mathf.Clamp(NervousThreshold, 0f, CalmThreshold - .001f);
            NervousTipDegrees = Mathf.Max(CalmTipDegrees, NervousTipDegrees);
            MaxTipDegrees = Mathf.Max(NervousTipDegrees, MaxTipDegrees);
        }
    }
}
