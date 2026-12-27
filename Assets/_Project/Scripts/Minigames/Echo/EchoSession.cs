using System;

namespace Chameleon.Minigames.Echo
{
    public sealed class EchoSession : TrialSession
    {
        protected override GameKind Kind => GameKind.Echo;
        protected override int Target => Config.EchoRounds;
        protected override float Limit => ShowTime(State, Config) + Config.EchoAnswer;

        public static float ShowTime(GameFrame f, BossConfig c) => (f.Board + 1) * c.EchoBeat;
        public static int Symbol(GameFrame f, int index)
        {
            // The same four symbols on every platform, without allocating per repaint.
            uint sequence = (uint)f.Seed;
            for (int i = 0; i <= index; ++i) sequence = unchecked(sequence * 1664525u + 1013904223u);
            return 1 + (int)(sequence >> 30);
        }

        protected override void BeginStage()
        {
            State.Board = Math.Min(8, Config.EchoStart + (int)(State.MaxHealth - State.Health) / 2);
        }

        protected override bool Play(int slot, ref Pilot p, Control keys, float dt)
        {
            if (State.Age < ShowTime(State, Config) || keys.Tap == 0) return false;
            if (keys.Tap != Symbol(State, p.Progress))
            {
                Miss(ref p);
                p.Progress = 0;
                return false;
            }
            p.Shot = Config.FireInterval;
            return ++p.Progress == State.Board;
        }
    }
}
