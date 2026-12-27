using System;

namespace Chameleon.Minigames
{
    public enum GameKind : byte { Space, Pins, Echo, Circuit, Courier }

    public struct Pilot
    {
        public float X, Y, Health, Shield, Shot;
        public int Progress;
    }

    public struct GameFrame
    {
        public const int Slots = 5;
        public GameKind Kind;
        public int Crew, Attempt, Board, Seed;
        public float Age;
        public float Time, Health, MaxHealth, Retry;
        public Pilot A, B, C, D, E;
        public Pilot At(int i)
        {
            switch (i)
            {
                case 0: return A;
                case 1: return B;
                case 2: return C;
                case 3: return D;
                case 4: return E;
                default: throw new ArgumentOutOfRangeException(nameof(i));
            }
        }
        internal void Put(int i, Pilot p)
        {
            switch (i)
            {
                case 0: A = p; break;
                case 1: B = p; break;
                case 2: C = p; break;
                case 3: D = p; break;
                case 4: E = p; break;
            }
        }
        public bool NeedsFood(BossConfig config)
        {
            if (Health <= 0 || Retry > 0) return false;
            for (int i = 0; i < Slots; ++i)
                if (Joined(i) && At(i).Health < (Kind == GameKind.Space ? config.PilotHealth : config.TrialLives)) return true;
            return false;
        }

        public bool Joined(int i) => (Crew & (1 << i)) != 0;
    }
}
