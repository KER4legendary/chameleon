using UnityEngine;

namespace Chameleon.Minigames.Circuit
{
    internal sealed class CircuitPanel : TrialPanel
    {
        protected override string Name => "ЩИТОК";
        protected override Color Accent => new Color(.29f, .94f, .9f);
        protected override string Controls => "WASD   •   Шаг курсора       Пробел   •   Переключить крест";
        protected override string Rules => "Погасите все лампы. Кнопка меняет свою лампу и соседние по вертикали и горизонтали. Подсказка мигает на нужной кнопке.";

        protected override void Paint()
        {
            bool warming = F.Age < C.PowerUp;
            int lamps = CircuitSession.Lights(F.Board);
            int hint = F.Board & -F.Board;
            Label(12, 83, 688, warming ? "Питание включается…" : "Твой курсор бирюзовый", White);
            for (int i = 0; i < 9; ++i)
            {
                float x = 138 + 148*(i%3), y = 141 + 148*(i/3);
                Box(x, y, 140, 140, Ink);
                bool on = (lamps & (1 << i)) != 0;
                float r = warming ? 38*F.Age/C.PowerUp : 38;
                Box(x+70-r, y+70-r, 2*r, 2*r, on ? Gold : Slate);
                if (F.Age >= C.HintAfter && hint == (1 << i) && (int)(F.Time*3)%2 == 0)
                    Box(x+60, y+60, 20, 20, White);
                for (int j = 0; j < GameFrame.Slots; ++j)
                {
                    Pilot p = F.At(j);
                    if (!F.Joined(j) || p.Health <= 0 || (int)(p.X+3*p.Y) != i) continue;
                    if (j != Local) Box(x+6+26*j, y+118, 22, 8, Mist);
                    else
                    {
                        Box(x, y, 140, 5, Accent);
                        Box(x, y+135, 140, 5, Accent);
                        Box(x, y, 5, 140, Accent);
                        Box(x+135, y, 5, 140, Accent);
                    }
                }
            }
            Timer(1 - (F.Age-C.PowerUp)/C.BoardSeconds);
        }
    }
}
