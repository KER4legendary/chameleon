using UnityEngine;

namespace Chameleon.Cage
{
    [CreateAssetMenu(menuName = "Chameleon/Cage")]
    public sealed class CageConfig : ScriptableObject
    {
        [field: SerializeField, Min(.1f)] public float Radius { get; private set; } = 3.2f;
        [field: SerializeField, Min(.1f)] public float PlaceSeconds { get; private set; } = 1.5f;
        [field: SerializeField, Min(.01f)] public float DoorSeconds { get; private set; } = .55f;
        [field: SerializeField, Min(.1f)] public float Lift { get; private set; } = 2.45f;
        [Min(1)] public float HunterClearance = 10, CageClearance = 8;
        [Min(1)] public float TrapClearance = 2, ActorClearance = 1.5f;
    }
}
