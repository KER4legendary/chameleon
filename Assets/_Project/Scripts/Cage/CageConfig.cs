using UnityEngine;

namespace Chameleon.Cage
{
    [CreateAssetMenu(menuName = "Chameleon/Cage")]
    public sealed class CageConfig : ScriptableObject
    {
        [field: SerializeField, Min(.1f)] public float Radius { get; private set; } = 2f;
        [field: SerializeField, Min(.1f)] public float PlaceSeconds { get; private set; } = 1.5f;
        [field: SerializeField, Min(.01f)] public float DoorSeconds { get; private set; } = .55f;
        [field: SerializeField, Range(0, 130)] public float OpenDegrees { get; private set; } = 100f;
    }
}
