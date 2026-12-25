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
        public float Remaining { get; private set; }

        public void Display(BossConfig config, SpaceFrame frame, int seat, float remaining, bool visible)
        {
            Config = config;
            Frame = frame;
            Seat = seat;
            Remaining = remaining;
            Visible = visible;
        }

        public void Hide() => Visible = false;
    }
}
