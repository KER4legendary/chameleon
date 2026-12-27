using UnityEngine;

namespace Chameleon.Minigames.Pins
{
    internal sealed class PinPanel : TrialPanel
    {
        protected override string Name => "ШТИФТЫ";
        protected override Color Accent => new Color(.55f, .95f, .42f);
        protected override string Controls => "Пробел   •   Зафиксировать штифт";
        protected override string Rules => "Нажми, когда белая риска в зелёной зоне. У каждого один шанс за проход. Достаточно одного попадания на группу.";

        protected override void Paint()
        {
            float t = F.Age / C.PinPeriod;
            float target = PinSession.Window(F);
            if (F.Board != 0) { t = 1 - t; target = 1 - target; }
            for (int i = 0; i < F.MaxHealth; ++i)
            {
                float step = 590 / F.MaxHealth;
                float px = 61 + i*step;
                bool done = i < F.MaxHealth - F.Health;
                float py = done ? 136 : 174;
                Box(px, 112, step*.72f, 122, Ink);
                Box(px+2, py, step*.72f-4, 54, done ? Accent : Gold);
                Box(px+2, py+7, step*.72f-4, 4, White);
            }
            Box(46, 310, 620, 92, Ink);
            Box(46 + 620*(target-C.PinTolerance), 318, 1240*C.PinTolerance, 76, Accent);
            for (int i = 0; i <= 20; ++i) Box(46 + i*31, 408, 2, i%5 == 0 ? 21 : 10, Mist);
            Box(42 + 620*t, 294, 8, 124, White);
            Label(40, 464, 632, Me.Progress > 0 ? "Промах. Жди нового прохода" :
                Mathf.Abs(t-target) <= C.PinTolerance ? "СЕЙЧАС" : "Следи за риской", Me.Progress > 0 ? Danger : White, 24);
            Timer(1 - F.Age / C.PinPeriod);
        }
    }
}
