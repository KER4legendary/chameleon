using UnityEngine;

namespace Chameleon.Minigames.Echo
{
    internal sealed class EchoPanel : TrialPanel
    {
        private static readonly string[] Names = { "", "W", "A", "S", "D" };
        protected override string Name => "ЭХО";
        protected override Color Accent => new Color(.61f, .65f, 1f);
        protected override string Controls => "W A S D   •   Повторяй по одной клавише, отпуская её";
        protected override string Rules => "Сначала запомни вспышки. После показа повтори цепочку. Ошибка сбрасывает твой ввод. Для перехода хватит одной верной цепочки.";

        protected override void Paint()
        {
            float show = EchoSession.ShowTime(F, C);
            bool playing = F.Age < show;
            int index = (int)(F.Age / C.EchoBeat);
            int key = index < F.Board && F.Age % C.EchoBeat < .78f*C.EchoBeat ? EchoSession.Symbol(F, index) : 0;
            Label(20, 107, 672, playing ? "Запоминай" : "Твоя очередь", playing ? Gold : Accent, 24);
            for (int i = 1; i <= 4; ++i)
            {
                float x = 293 + (i == 2 ? -140 : i == 4 ? 140 : 0);
                float y = i == 1 ? 184 : 324;
                bool lit = i == key;
                float inset = lit ? -6 : 0;
                Box(x+inset, y+inset, 126-2*inset, 122-2*inset, lit ? Gold : Ink);
                Label(x, y, 126, Names[i], lit ? Ink : Mist, lit ? 56 : 40, 122);
            }
            float start = 356 - 34*F.Board;
            for (int i = 0; i < F.Board; ++i)
            {
                bool entered = !playing && i < Me.Progress;
                Box(start+68*i, 506, 58, 60, entered ? Accent : Ink);
                if (entered) Label(start+68*i, 506, 58, Names[EchoSession.Symbol(F, i)], Ink, 22, 60);
                else if (i == index) Box(start+68*i, 560, 58, 6, Gold);
            }
            Timer(playing ? 1 - F.Age/show : 1 - (F.Age-show)/C.EchoAnswer);
        }
    }
}
