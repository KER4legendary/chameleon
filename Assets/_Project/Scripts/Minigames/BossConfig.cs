using UnityEngine;

namespace Chameleon.Minigames
{
    [CreateAssetMenu(menuName = "Chameleon/Cage games")]
    public sealed class BossConfig : ScriptableObject
    {
        [Range(.05f,.3f)] public float InputInterval = .16f;
        [Min(.35f)] public float InputTimeout = .5f;
        [Range(10,30)] public int TickRate = 20;
        [Min(1)] public float PilotHealth = 12, TrialLives = 5;
        [Header("Космическая война")]
        [Min(1)] public float Health = 116;
        [Min(0)] public float ExtraHealth = 96;
        [Min(.1f)] public float Speed = .55f, FireInterval = .29f, ShotDamage = 1;
        [Min(.1f)] public float Recovery = 1.05f, Retry = 3;
        [Min(.1f)] public float OrbitRate = 1.16f, OrbitSpan = .35f;
        [Range(.03f,.25f)] public float HitWidth = .105f;
        [Min(.1f)] public float MeteorGap = .43f, MeteorSpeed = .32f;
        [Min(.01f)] public float MeteorRadius = .044f;
        [Min(.1f)] public float BeamPeriod = 4.5f, Warning = 1.1f, BeamDuration = .48f;
        [Range(.02f,.3f)] public float BeamRadius = .089f;
        [Header("Штифты")]
        [Min(1)] public int PinCount = 20;
        [Min(1)] public float PinPeriod = 2.8f;
        [Range(.04f, .22f)] public float PinTolerance = .085f;
        [Header("Эхо")]
        [Range(2, 9)] public int EchoRounds = 6;
        [Range(2, 5)] public int EchoStart = 3;
        [Min(.3f)] public float EchoBeat = .87f;
        [Min(3)] public float EchoAnswer = 12;
        [Header("Щиток")]
        [Min(1)] public int Boards = 6;
        [Min(5)] public float BoardSeconds = 36;
        [Min(1)] public float HintAfter = 14;
        [Min(.1f)] public float PowerUp = 2;
        [Header("Курьер")]
        [Min(1)] public int Trips = 10;
        [Min(.1f)] public float CourierSpeed = .41f, GateSpeed = 1.65f;
        [Range(.08f,.35f)] public float GateGap = .19f;
        [Min(3)] public float TripSeconds = 15;
    }
}
