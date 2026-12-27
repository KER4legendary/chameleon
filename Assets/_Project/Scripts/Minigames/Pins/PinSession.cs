namespace Chameleon.Minigames.Pins
{
    public sealed class PinSession : TrialSession
    {
        protected override GameKind Kind => GameKind.Pins;
        protected override int Target => Config.PinCount;
        protected override float Limit => Config.PinPeriod;

        public static float Window(GameFrame f) => .38f + .44f * (f.Seed % 13) / 12;
        protected override void BeginStage() { State.Board = State.Seed % 2; }

        protected override bool Play(int slot, ref Pilot p, Control keys, float dt)
        {
            if (!keys.Pressed || p.Progress != 0) return false;
            p.Progress = 1;
            p.Shot = Config.FireInterval;
            if (System.Math.Abs(State.Age / Limit - Window(State)) <= Config.PinTolerance) return true;
            Miss(ref p);
            // Only one penalty per sweep, even when nobody else presses.
            p.Shield = Limit - State.Age + dt;
            return false;
        }
    }
}
