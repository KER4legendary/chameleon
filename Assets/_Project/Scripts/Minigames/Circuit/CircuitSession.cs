using System;

namespace Chameleon.Minigames.Circuit
{
    public sealed class CircuitSession : TrialSession
    {
        protected override GameKind Kind => GameKind.Circuit;
        protected override int Target => Config.Boards;
        protected override float Limit => Config.PowerUp + Config.BoardSeconds;

        // Board encodes the remaining switches. Rendering their XOR always gives a solvable grid.
        public static int Lights(int switches)
        {
            int result = 0;
            for (int i = 0; i < 9; ++i)
            {
                if ((switches & (1 << i)) == 0) continue;
                for (int j = 0; j < 9; ++j)
                    if (Math.Abs(i % 3 - j % 3) + Math.Abs(i / 3 - j / 3) <= 1) result ^= 1 << j;
            }
            return result;
        }

        protected override void BeginStage()
        {
            var rng = new Random(State.Seed);
            int count = 4 + (int)(State.MaxHealth - State.Health) % 4;
            State.Board = 0;
            while (count > 0)
            {
                int bit = 1 << rng.Next(9);
                if ((State.Board & bit) != 0) continue;
                State.Board |= bit;
                --count;
            }
        }

        protected override void ResetPosition(ref Pilot p, int slot)
        {
            base.ResetPosition(ref p, slot);
            p.X = p.Y = 1;
        }

        protected override bool Play(int slot, ref Pilot p, Control keys, float dt)
        {
            if (State.Age < Config.PowerUp) return false;
            if (keys.Tap == 1) p.Y = Math.Max(0, p.Y - 1);
            if (keys.Tap == 2) p.X = Math.Max(0, p.X - 1);
            if (keys.Tap == 3) p.Y = Math.Min(2, p.Y + 1);
            if (keys.Tap == 4) p.X = Math.Min(2, p.X + 1);
            if (!keys.Pressed) return false;
            p.Shot = Config.FireInterval;
            State.Board ^= 1 << (int)(p.X + p.Y * 3);
            return Lights(State.Board) == 0;
        }
    }
}
