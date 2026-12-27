using UnityEngine;
using Chameleon.UI;

namespace Chameleon.Minigames
{
    // Local additive scene. The feed contains only values, never map or network objects.
    public sealed class ArcadeView : MonoBehaviour
    {
        [SerializeField] private FlightFeed _feed;
        private readonly TrialPanel[] _panels =
        {
            null, new Pins.PinPanel(), new Echo.EchoPanel(), new Circuit.CircuitPanel(), new Courier.CourierPanel()
        };

        private void OnGUI()
        {
            if (!_feed || !_feed.Visible || Event.current.type != EventType.Repaint ||
                _feed.Frame.Kind == GameKind.Space || !_feed.Frame.Joined(_feed.Seat)) return;
            _panels[(int)_feed.Frame.Kind].Render(_feed);
        }
    }

    internal abstract class TrialPanel
    {
        protected static readonly Color Ink = BreathStyle.Ink, Slate = BreathStyle.Pine,
            Mist = BreathStyle.Mist, Gold = BreathStyle.Sun, Danger = BreathStyle.Coral, White = BreathStyle.Cream;
        protected abstract Color Accent { get; }
        protected abstract string Name { get; }
        protected abstract string Controls { get; }
        protected abstract string Rules { get; }
        protected abstract void Paint();
        protected GameFrame F;
        protected BossConfig C;
        protected int Local;
        protected Pilot Me => F.At(Local);
        private GUIStyle _style;

        protected static void Box(float x, float y, float w, float h, Color color)
        {
            BreathStyle.Fill(new Rect(x,y,w,h),color,Mathf.Min(h,w) > 24 ? 10 : 2);
        }

        protected void Label(float x, float y, float w, string value, Color color, int size = 18, float h = 40)
        {
            _style.fontSize = size;
            _style.normal.textColor = color;
            GUI.Label(new Rect(x, y, w, h), value, _style);
        }

        protected void Timer(float ratio)
        {
            Box(46, 617, 620, 6, Ink);
            Box(46, 617, 620 * Mathf.Clamp01(ratio), 6, ratio < .2f ? Danger : Accent);
        }

        public void Render(FlightFeed feed)
        {
            F = feed.Frame;
            C = feed.Config;
            Local = feed.Seat;
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 740f);
            if (scale <= 0) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label)
                { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var matrix = GUI.matrix;
            int depth = GUI.depth;
            GUI.depth = -100;
            BreathStyle.Fill(new Rect(0,0,Screen.width,Screen.height),BreathStyle.Shade);
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width/2 - 540*scale, Screen.height/2 - 350*scale, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            BreathStyle.Panel(new Rect(0,0,712,700),Accent,25);
            BreathStyle.Panel(new Rect(730,0,350,700),Gold,25);
            Box(22,87,668,549,Slate);
            Box(26,638,660,49,Slate);
            Box(747,198,316,210,Slate);
            Box(750,551,310,38,Slate);
            BreathStyle.Badge(24,22,false,48);
            Label(12, 24, 688, Name, Accent, 30, 48);
            Label(730, 22, 350, feed.Score, Gold, 17);
            Label(730, 76, 350, $"Готово   {F.MaxHealth-F.Health:0} / {F.MaxHealth:0}", White, 25);
            Label(730, 115, 350, $"Попытка {F.Attempt}", Mist, 16);
            Box(757, 173, 296, 7, Ink);
            Box(757, 173, 296 * (1 - F.Health / F.MaxHealth), 7, Accent);
            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                float y = 201 + i*42;
                var p = F.At(i);
                Label(748, y, 116, i == Local ? "ВЫ" : "Игрок " + (i+1), F.Joined(i) ? White : Mist, 15);
                BreathStyle.Meter(new Rect(874,y+15,172,10), F.Joined(i) ? (float)p.Health/C.TrialLives : 0,
                    p.Shield > 0 ? Danger : i == Local ? Accent : Gold);
            }
            Label(750, 422, 310, Rules, White, 17, 119);
            Label(750, 550, 310, "R   Стук     •     Tab   Лагерь", Gold, 15);
            Label(750, 598, 310, "Еда лечит всех. Общая победа освобождает всю группу.", Mist, 16, 74);
            Paint();
            Label(12, 643, 688, Controls, White, 18);
            if (F.Retry > 0 || Me.Health <= 0 || F.Health <= 0)
            {
                Box(44, 283, 624, 112, Ink);
                Label(44, 307, 624, F.Health <= 0 ? "Свобода! Ищем место для выхода…" :
                    F.Retry > 0 ? $"Новая попытка через {F.Retry:0.0} с" : "Жди еду или победу группы", Gold, 23, 62);
            }
            GUI.matrix = matrix;
            GUI.depth = depth;
        }
    }
}
