using UnityEngine;

namespace Chameleon.Minigames.SpaceWar
{
    [CreateAssetMenu(menuName = "Chameleon/Space War")]
    public sealed class BossConfig : ScriptableObject
    {
        [Range(.05f,.3f)] public float InputInterval = .16f;
        [Min(.35f)] public float InputTimeout = .5f;
        [Range(10,30)] public int TickRate = 20;
        [Min(1)] public float Health = 52, PilotHealth = 6;
        [Min(0)] public float ExtraHealth = 32;
        [Min(.1f)] public float Speed = .55f, FireInterval = .29f, ShotDamage = 1;
        [Min(.1f)] public float Recovery = 1.05f, Retry = 3;
        [Min(.1f)] public float OrbitRate = 1.16f, OrbitSpan = .35f;
        [Range(.03f,.25f)] public float HitWidth = .105f;
        [Min(.1f)] public float MeteorGap = .48f, MeteorSpeed = .32f;
        [Min(.01f)] public float MeteorRadius = .044f;
        [Min(.1f)] public float BeamPeriod = 4.5f, Warning = 1.1f, BeamDuration = .48f;
        [Range(.02f,.3f)] public float BeamRadius = .089f;
    }
}
