using UnityEngine;

namespace Chameleon.Poacher
{
    [CreateAssetMenu(menuName = "Chameleon/Net Swing")]
    public sealed class NetSwingConfig : ScriptableObject
    {
        [field: SerializeField, Min(.01f)] public float Windup { get; private set; } = .6f;
        [field: SerializeField, Min(.01f)] public float Recovery { get; private set; } = .42f;
        [field: SerializeField, Min(0f)] public float Cooldown { get; private set; } = 2f;
        [field: SerializeField, Range(0f, 200f)] public float SwingDegrees { get; private set; } = 178f;
        [field: SerializeField, Range(0f, 60f)] public float LiftDegrees { get; private set; } = 28f;
        [field: SerializeField, Min(1f)] public float CancelResponse { get; private set; } = 19f;
        [field: SerializeField, Range(0f, 45f)] public float FollowDegrees { get; private set; } = 30f;
        [field: SerializeField, Range(.1f, .85f)] public float DrawFraction { get; private set; } = 0.58f;
    }
}
