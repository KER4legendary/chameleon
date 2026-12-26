using Chameleon.Cage;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Poacher
{
    [CreateAssetMenu(menuName = "Chameleon/Poacher")]
    public sealed class PoacherConfig : ChameleonConfig
    {
        [field: SerializeField] public NetSwingConfig Swing { get; private set; }
        [field: SerializeField] public CageConfig Cage { get; private set; }
        [field: SerializeField, Range(.1f, 1f)] public float CarryMultiplier { get; private set; } = .7f;
        [field: SerializeField, Min(.1f)] public float Reach { get; private set; } = 2.5f;
        [field: SerializeField, Range(1, 180)] public float ConeDegrees { get; private set; } = 90f;
        [field: SerializeField, Min(.1f)] public float CastRadius { get; private set; } = 1.8f;
        [field: SerializeField, Min(.1f)] public float InspectReach { get; private set; } = 1.2f;
        [field: SerializeField, Min(.1f)] public float InspectSeconds { get; private set; } = 1.5f;
        [field: SerializeField, Min(0)] public float InspectCooldown { get; private set; } = 4f;
        [field: SerializeField, Min(.1f)] public float RevealSeconds { get; private set; } = 5f;
        [field: SerializeField, Min(.1f)] public float CutReach { get; private set; } = 1.5f;
        [field: SerializeField, Min(.1f)] public float CutSeconds { get; private set; } = 2f;
        [field: SerializeField, Range(0f, 10f)] public float EscapeSeconds { get; private set; } = 5f;
        [field: SerializeField, Range(30f, 180f)] public float CutArc { get; private set; } = 140f;
        [field: SerializeField, Min(.1f)] public float DropDistance { get; private set; } = 1.2f;
    }
}
