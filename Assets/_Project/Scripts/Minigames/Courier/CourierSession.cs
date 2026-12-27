using System;

namespace Chameleon.Minigames.Courier
{
    public sealed class CourierSession : TrialSession
    {
        protected override GameKind Kind => GameKind.Courier;
        protected override int Target => Config.Trips;
        protected override float Limit => Config.TripSeconds;
        public const float GateWidth = .032f, Dock = .09f;
        public static float Gate(int i) => (i + 1) / 3f;
        public static float Gap(GameFrame f, BossConfig c, int i) =>
            .5f + .29f * (float)Math.Sin(f.Age * c.GateSpeed + i * Math.PI + f.Seed);

        protected override void BeginStage() => State.Board = State.Seed % 2;
        protected override void ResetPosition(ref Pilot p, int slot)
        {
            base.ResetPosition(ref p, slot);
            p.X = State.Board == 0 ? .05f : .95f;
            p.Y = .5f;
        }

        protected override bool Play(int slot, ref Pilot p, Control keys, float dt)
        {
            float distance = dt * Config.CourierSpeed / Math.Max(1f, (float)Math.Sqrt(keys.X * keys.X + keys.Y * keys.Y));
            float old = p.X;
            p.X = Math.Max(.04f, Math.Min(.96f, p.X + distance * keys.X));
            p.Y = Math.Max(.04f, Math.Min(.96f, p.Y + distance * keys.Y));
            for (int i = 0; i < 2; ++i)
            {
                if (Math.Max(old, p.X) < Gate(i) - GateWidth || Math.Min(old, p.X) > Gate(i) + GateWidth ||
                    Math.Abs(p.Y - Gap(State, Config, i)) <= Config.GateGap) continue;
                Miss(ref p);
                ResetPosition(ref p, slot);
                return false;
            }
            return State.Board == 0 ? p.X >= 1 - Dock : p.X <= Dock;
        }
    }
}
