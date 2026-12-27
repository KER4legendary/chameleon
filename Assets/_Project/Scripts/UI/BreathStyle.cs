using UnityEngine;

namespace Chameleon.UI
{
    // Pure IMGUI drawing. Can also be used from the isolated trial scene.
    public static class BreathStyle
    {
        public static readonly Color Ink = new(.047f,.137f,.106f,.98f);
        public static readonly Color Pine = new(.137f,.302f,.196f);
        public static readonly Color Shade = new(.082f,.21f,.147f);
        public static readonly Color Lime = new(.76f,.97f,.28f);
        public static readonly Color Cream = new(1,.98f,.84f);
        public static readonly Color Mist = new(.76f,.85f,.71f);
        public static readonly Color Sun = new(1,.83f,.19f);
        public static readonly Color Orange = new(.93f,.52f,.065f);
        public static readonly Color Coral = new(1,.43f,.31f);
        private static readonly Color Night = new(.022f,.068f,.048f,.89f);

        public static float HudScale(int width, int height, float preference) =>
            Mathf.Min(width / 1040f, height / 624f, Mathf.Min(width / 1220f, height / 740f) * preference);

        public static void Fill(Rect area, Color color, float radius = 0)
        {
            if (area.width <= 0 || area.height <= 0) return;
            GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0,
                Mathf.Min(radius, Mathf.Min(area.width,area.height)*.5f));
        }

        public static void Panel(Rect r, Color accent, float radius = 16)
        {
            Fill(new Rect(r.x,r.y+4,r.width,r.height), Night, radius);
            Fill(r, accent, radius);
            Fill(new Rect(r.x+2,r.y+2,r.width-4,r.height-4), Ink, radius-2);
            Fill(new Rect(r.x+radius,r.y+3,r.width-2*radius,2), new Color(1,1,.75f,.12f), 1);
        }

        public static void ButtonFace(Rect r, bool primary, bool enabled, float lift)
        {
            Fill(new Rect(r.x,r.y+3,r.width,r.height), Night, 12);
            Fill(r, enabled ? primary ? Orange : Lime : Pine, 12);
            var body = new Rect(r.x+2,r.y+2,r.width-4,r.height-6);
            Fill(body, Color.Lerp(enabled ? primary ? Sun : Pine : Shade, Cream, lift*.14f), 10);
            Fill(new Rect(r.x+4,r.y+3,r.width-8,r.height*.38f),
                new Color(1,1,.8f,primary && enabled ? .29f : .056f), 9);
        }

        public static void Meter(Rect track, float amount, Color color)
        {
            Fill(track, Night, 6);
            track.width *= Mathf.Clamp01(amount);
            Fill(track, color, 6);
            if (track.width > 6 && track.height > 5)
                Fill(new Rect(track.x+3,track.y+1,track.width-6,2), new Color(1,1,.84f,.42f), 2);
        }

        public static void Badge(float x, float y, bool hunter, float size)
        {
            var accent = hunter ? Sun : Lime;
            float s = size / 40;
            void Oval(float a,float b,float w,float h,Color c) =>
                Fill(new Rect(x+a*s,y+b*s,w*s,h*s),c,20*s);
            Oval(0,0,40,40,Night);
            if (hunter)
            {
                Oval(6,5,28,21,accent);
                Oval(9,8,22,15,Pine);
                for (int i = 0; i < 3; i++)
                {
                    Oval(13+6*i,8,1.5f,15,accent);
                    Oval(10,11+4*i,20,1.5f,accent);
                }
                Oval(17,24,6,13,Orange);
                Oval(18,24,4,11,accent);
            }
            else
            {
                Oval(5,12,30,21,accent);
                for (int i=0;i<2;i++)
                {
                    float a=6+14*i;
                    Oval(a,6,14,18,accent);
                    Oval(a+2,8,10,14,Cream);
                    Oval(a+5,11,7,9,Ink);
                    Oval(a+6,11,3,3,Cream);
                }
                Oval(12,25,16,3,Pine);
            }
        }

        // Clip by rendered width, preserving Cyrillic and UTF-16 surrogate pairs.
        public static string Fit(GUIStyle style, string text, float width)
        {
            if (string.IsNullOrEmpty(text) || style.CalcSize(new GUIContent(text)).x <= width) return text;
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1)/2;
                if (style.CalcSize(new GUIContent(text.Substring(0,mid)+"…")).x <= width) lo = mid;
                else hi = mid-1;
            }
            if (lo > 0 && char.IsHighSurrogate(text[lo-1])) lo--;
            return text.Substring(0,lo)+"…";
        }
    }
}
