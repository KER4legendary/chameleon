using UnityEngine;

namespace Chameleon.Minigames.SpaceWar
{
    [CreateAssetMenu(menuName = "Chameleon/Flight Feed")]
    public sealed class FlightFeed : ScriptableObject
    {
        public BossConfig Config { get; private set; }
        public SpaceFrame Frame { get; private set; }
        public int Seat { get; private set; }
        public bool Visible { get; private set; }
        public string Score { get; private set; }

        public void Display(BossConfig config, SpaceFrame frame, int seat, string score, bool visible)
        {
            Config = config;
            Frame = frame;
            Seat = seat;
            Score = score;
            Visible = visible;
        }

        public void Hide() => Visible = false;
    }
}
