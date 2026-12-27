using UnityEngine;

namespace Chameleon.Minigames.Courier
{
    internal sealed class CourierPanel : TrialPanel
    {
        protected override string Name => "КУРЬЕР";
        protected override Color Accent => new Color(1f, .59f, .28f);
        protected override string Controls => "WASD   •   Пронеси ключ в зелёный шлюз";
        protected override string Rules => "Пройди через два движущихся окна. Касание красного луча возвращает на старт и отнимает жизнь. Первый доставленный ключ открывает следующий шлюз.";

        protected override void Paint()
        {
            const float x = 46, y = 144, w = 620, h = 425;
            Label(10, 87, 692, F.Board == 0 ? "Вправо" : "Влево", Accent, 22);
            Box(x, y, w, h, Ink);
            for (int i = 0; i < 10; ++i) Box(x, y+(i+.5f)*h/10, w, 1, Slate);
            Box(x + (F.Board == 0 ? w*(1-CourierSession.Dock) : 0), y, w*CourierSession.Dock, h, new Color(.16f,.56f,.31f));
            for (int i = 0; i < 2; ++i)
            {
                float a = x + w*(CourierSession.Gate(i)-CourierSession.GateWidth);
                float width = w*2*CourierSession.GateWidth;
                float gap = CourierSession.Gap(F, C, i);
                float upper = Mathf.Clamp01(gap-C.GateGap)*h;
                float lower = Mathf.Clamp01(gap+C.GateGap)*h;
                Box(a, y, width, upper, Danger);
                Box(a, y+lower, width, h-lower, Danger);
                Box(a, y+upper-5, width, 5, White);
                Box(a, y+lower, width, 5, White);
            }
            for (int j = 0; j < GameFrame.Slots; ++j)
            {
                int i = (Local+j+1)%GameFrame.Slots;
                Pilot p = F.At(i);
                if (!F.Joined(i) || p.Health <= 0) continue;
                float u = x+w*p.X, v = y+h*p.Y;
                Color key = i == Local ? Accent : Mist;
                Box(u-8,v-10,16,16,key);
                Box(u-4,v-6,8,8,Ink);
                Box(u-2,v+6,4,13,key);
                Box(u-2,v+15,10,4,key);
                Label(u-30,v-43,60,i == Local ? "ВЫ" : (i+1).ToString(),White,13);
            }
            Timer(1 - F.Age/C.TripSeconds);
        }
    }
}
