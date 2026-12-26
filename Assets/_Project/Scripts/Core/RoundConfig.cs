using UnityEngine;
using Chameleon.Minigames.SpaceWar;

namespace Chameleon.Core
{
    [CreateAssetMenu(menuName = "Chameleon/Round")]
    public sealed class RoundConfig : ScriptableObject
    {
        [Header("Practice")]
        public Vector3 PracticeLogPosition = new Vector3(-4, 0, 16.3f);
        public Vector3 PracticeLogScale = new Vector3(.8f, .42f, .42f);
        [Header("Flies")]
        [Min(.1f)] public float FlyReach = 1.55f;
        [Range(.05f, .5f)] public float FlyAimRadius = .26f;
        [Min(1f)] public float FlyRespawnSeconds = 14f;
        [Min(1f)] public float FlyHintDistance = 18f;
        [Min(1f)] public float FlyViewDistance = 34f;
        [Min(.05f)] public float FlyStrikeSeconds = 0.3f;
        [Header("Cabin")]
        [Min(.1f)] public float DoorSeconds = .72f;
        [Min(1)] public float DoorReach = 2.45f;
        [Min(1)] public float DoorRoomReach = 2.95f;
        [Min(0)] public float DoorClearance = .08f;
        [Header("Match")]
        [Range(1,10)] public float CountdownSeconds = 3;
        [Min(60)] public float Duration = 780;
        [Min(0)] public float ScoutingSeconds = 12;
        [Range(1,5)] public int DepartureCount = 3;
        [Min(1)] public float LoadingSeconds = 35;
        [Min(1)] public float DriveSeconds = 6;
        [Min(1)] public float DriveDistance = 35;
        [Header("Case")]
        [Min(1)] public int Goal = 100;
        [Min(1)] public int Journal = 35;
        [Min(1)] public int Photo = 8, DaringBonus = 16;
        [Min(1)] public float CameraRange = 18;
        [Range(1,45)] public float AimTolerance = 13;
        [Min(.2f)] public float PhotoCooldown = 5;
        [Min(.2f)] public float Lockout = 3;
        [Min(.5f)] public float Reach = 2.45f;
        [Min(1)] public float ReadDistance = 4;
        [Min(1)] public float MailboxRadius = 5, MailboxGrace = 6;
        public string[] Questions = { "День рождения жены", "Дата первой охоты", "Номер нашего фургона" };
        public string[] Answers = { "Поздравить жену 20.12", "Первый трофей 04.09", "Фургон № 7316" };
        public string[] Codes = { "2012", "0409", "7316" };
        [Header("Rescue")]
        [Min(1)] public float FoodHeal = 2, FoodRange = 6, FoodCooldown = 12;
        [Min(1)] public float KeyCooldown = 35;
        [Min(.1f)] public float ThrowSeconds = .65f;
        public BossConfig Boss;
        [Header("Red hand")]
        [Min(1)] public float ZoneRadius = 8;
        [Min(.1f)] public float ArrestSeconds = 5;
        [Min(1)] public float BaitSeconds = 25;
        [Min(1)] public float BaitCooldown = 6;
        [Header("Feedback")]
        [Range(.03f, .3f)] public float PreviewInterval = .08f;
        [Min(.1f)] public float NoticeSeconds = 2.5f;
        [Min(1)] public float HearingRange = 28;
        [Header("Footsteps")]
        [Min(1)] public float WalkRange = 10, RunRange = 17, GateRunRange = 25;
        [Min(1)] public float GateRadius = 5, GateWarning = 6;
        [Range(0, 1)] public float WalkVolume = .34f, RunVolume = .57f, GateRunVolume = .75f;
        [Range(0, 1)] public float HiddenDamping = .6f;
        [Range(0, 1)] public float OwnStepScale = .68f;

        public float StepVolume(float distance, bool running, bool courierAtGate, float hidden, bool own)
        {
            bool loud = running && courierAtGate;
            float range = loud ? GateRunRange : running ? RunRange : WalkRange;
            float gain = loud ? GateRunVolume : running ? RunVolume : WalkVolume;
            float attenuation = own ? OwnStepScale : Mathf.Clamp01(1 - distance / range);
            return gain * attenuation * (1 - HiddenDamping * Mathf.Clamp01(hidden));
        }

        [Min(.1f)] public float StepLength = 1.15f;
        [Min(.1f)] public float TwitchInterval = 1.2f;
        [Min(1)] public float MusicRange = 15;
    }
}
