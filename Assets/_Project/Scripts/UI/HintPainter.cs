using UnityEngine;

namespace Chameleon.UI
{
    // One small notebook sheet, in HUD coordinates. Reuse its type, paper and keycaps on larger pages.
    internal sealed class HintPainter
    {
        internal static readonly Color Ink = new(.065f, .105f, .095f);
        internal static readonly Color Paper = new(1f, .954f, .798f);
        internal static readonly Color Red = new(.73f, .18f, .105f);
        internal static readonly Color Navy = new(.14f, .22f, .28f);
        internal static readonly Color Green = new(.11f, .38f, .25f);
        internal static readonly Color Track = new(.83f, .8f, .65f);
        private static readonly Color Shadow = new(.025f, .045f, .04f, .65f);
        private static readonly Color Rule = new(.36f, .56f, .58f, .24f);
        private static readonly Color Margin = new(.86f, .45f, .34f);
        private static readonly Color Tape = new(.97f, .72f, .24f, .84f);
        private GUIStyle _font;
        private readonly GUIContent _content = new();

        private static void Fill(float x, float y, float w, float h, Color color, float r = 0) =>
            BreathStyle.Fill(new Rect(x, y, w, h), color, r);

        internal readonly struct Page : System.IDisposable
        {
            private readonly Matrix4x4 _previous;

            public Page(Rect bounds, float angle, float ruling = 17)
            {
                _previous = GUI.matrix;
                if (angle != 0) GUIUtility.RotateAroundPivot(angle, bounds.center);
                float x = bounds.x, y = bounds.y, w = bounds.width, h = bounds.height;
                Fill(x + 2, y + 4, w, h, Shadow);
                Fill(x, y, w, h, Paper);
                Fill(x + 18, y, 1, h, Margin);
                for (float line = ruling - 4; line < h; line += ruling)
                    Fill(x, y + line, w, 1, Rule);
                int holes = Mathf.Max(2, Mathf.FloorToInt(h / 27));
                float step = h <= 64 ? 18 : (h - 34) / (holes - 1);
                for (int i = 0; i < holes; i++)
                    Fill(x + 6, bounds.center.y + (i - (holes - 1) * .5f) * step - 3, 6, 6, new Color(.34f,.3f,.21f), 3);
                var sheet = GUI.matrix;
                GUIUtility.RotateAroundPivot(9, new Vector2(bounds.xMax - 33, y));
                Fill(bounds.xMax - 58, y - 5, 47, 13, Tape);
                GUI.matrix = sheet;
            }

            public void Dispose() => GUI.matrix = _previous;
        }

        private GUIStyle Font => _font ??= new GUIStyle(GUI.skin.label)
        {
            fontStyle = FontStyle.Bold, padding = new RectOffset(), wordWrap = false,
            richText = false, clipping = TextClipping.Clip
        };

        internal float Width(string text, int size)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            Font.fontSize = size;
            _content.text = text;
            return Mathf.Ceil(Font.CalcSize(_content).x);
        }

        internal void Text(Rect area, string value, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            if (string.IsNullOrEmpty(value)) return;
            Font.fontSize = size;
            Font.alignment = align;
            Font.normal.textColor = color;
            Font.wordWrap = area.height > 46;
            GUI.Label(area, Font.wordWrap ? value : BreathStyle.Fit(Font, value, area.width), Font);
            Font.wordWrap = false;
        }

        internal void Key(Rect area, string key, int size = 14)
        {
            BreathStyle.Fill(area, Navy, 2);
            Text(area, key, size, Paper, TextAnchor.MiddleCenter);
        }

        internal static void Meter(Rect track, float amount, Color color)
        {
            BreathStyle.Fill(track, Track);
            track.width *= Mathf.Clamp01(amount);
            BreathStyle.Fill(track, color);
        }

        internal void Draw(float cx, float cy, string action, string key = null, string subject = null, float maxWidth = 580)
        {
            if (string.IsNullOrEmpty(action) || Event.current.type != EventType.Repaint) return;
            bool titled = !string.IsNullOrEmpty(subject);
            bool keyed = !string.IsNullOrEmpty(key);
            int size = titled ? 20 : 16;
            float keyWidth = keyed ? Mathf.Max(30, Width(key, 14) + 18) : 0;
            float inset = 29 + (keyed ? keyWidth + 12 : 0);
            float textWidth = Mathf.Min(Mathf.Max(Width(action, size), Width(subject, 13)) + 3, maxWidth - inset - 20);
            float w = inset + textWidth + 20;
            float h = titled ? 62 : 42;
            float x = Mathf.Round(cx - w / 2);
            using var page = new Page(new Rect(x, Mathf.Round(cy - h / 2), w, h), -2);
            if (keyed) Key(new Rect(x + 29, cy - 14, keyWidth, 28), key);
            if (titled) Text(new Rect(x + inset, cy - 23, textWidth, 20), subject, 13, Red);
            Text(new Rect(x + inset, cy - (titled ? 6 : 14), textWidth, 28), action, size, Ink);
        }
    }
}
