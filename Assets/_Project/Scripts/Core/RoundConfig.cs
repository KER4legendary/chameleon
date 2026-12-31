using UnityEngine;

namespace Chameleon.Core
{
    [CreateAssetMenu(menuName = "Chameleon/Round")]
    public sealed class RoundConfig : ScriptableObject
    {
        [Header("Tutorial")]
        [Min(.1f)] public float TutorialWalkMeters = 2, TutorialRunMeters = 4;
        [Min(0)] public int TutorialClueSpot, TutorialSafeSpot = 3;
        [Header("Flies")]
        [Min(.1f)] public float FlyReach = 1.55f;
        [Min(1f)] public float FlyRespawnSeconds = 14f;
        [Min(1f)] public float FlyHintDistance = 18f;
        [Min(1f)] public float FlyViewDistance = 34f;
        [Min(.05f)] public float FlyStrikeSeconds = 0.3f;
        [Header("Cabin")]
        [Min(.1f)] public float DoorSeconds = .72f;
        [Min(1)] public float DoorReach = 2.45f;
        [Min(1)] public float DoorRoomReach = 2.95f;
        [Min(0)] public float DoorClearance = .08f;
        [Min(.1f)] public float FurnitureReach = 1.67f, FurnitureDelay = .32f, RopeSpeed = 4;
        [Header("Match")]
        [Range(1,10)] public float CountdownSeconds = 3;
        [Min(1)] public int HunterGoal = 250, CaptureReward = 10;
        [Min(0)] public float ScoutingSeconds = 12;
        [Min(1)] public float DriveSeconds = 6;
        [Min(1)] public float DriveDistance = 35;
        [Min(0)] public int BotCapturePenalty = 10;
        [Header("Case")]
        [Min(1)] public int Goal = 400;
        [Min(1)] public int Journal = 80;
        [Min(1)] public int Photo = 10, CarryPhoto = 25;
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
        [Min(1)] public float KeyRange = 3.3f;
        [Min(1)] public float KeyCooldown = 35;
        [Header("Red hand")]
        [Min(1)] public float ZoneRadius = 8;
        [Min(.1f)] public float ArrestSeconds = 5;
        [Min(1)] public float BaitSeconds = 25;
        [Min(1)] public float BaitCooldown = 6;
        [Header("Actions")]
        [Min(.05f)] public float ReachSeconds = .45f;
        [Min(.05f)] public float RaiseCamera = .3f;
        [Min(.02f)] public float FlashDuration = .22f;
        [Min(.05f)] public float LowerCamera = .42f;
        [Min(.01f)] public float FlashSize = .43f;
        [Min(.1f)] public float FlashRange = 5.5f;
        [Min(0)] public float FlashIntensity = 1.65f;
        [Header("Feedback")]
        [Range(.03f, .3f)] public float PreviewInterval = .08f;
        [Min(.1f)] public float NoticeSeconds = 2.5f;
        [Min(1)] public float HearingRange = 28;
        [Min(.1f)] public float StepLength = 1.15f;
        [Min(.1f)] public float TwitchInterval = 1.2f;
        [Min(1)] public float MusicRange = 15;
    }
}
