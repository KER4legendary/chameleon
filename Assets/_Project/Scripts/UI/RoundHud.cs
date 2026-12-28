using Chameleon.Core;
using UnityEngine;

namespace Chameleon.UI
{
    public sealed class RoundHud : MonoBehaviour
    {
        [SerializeField] private RoundFeed _feed;
        private RoundView _view;
        private GUIStyle _style;
        private static readonly Color Ink = BreathStyle.Ink, Mist = BreathStyle.Mist, Leaf = BreathStyle.Lime,
            Honey = BreathStyle.Sun, Paper = BreathStyle.Cream;

        private void OnEnable() { _feed.Updated += Show; _feed.Closed += Clear; }
        private void OnDisable() { _feed.Updated -= Show; _feed.Closed -= Clear; Clear(); }
        private void Show(RoundView view) => _view = view;
        private void Clear() => _view = null;

        private static void Box(float x, float y, float w, float h, Color c)
        {
            var area = new Rect(x,y,w,h);
            if (c == Ink && w > 100 && h >= 29) BreathStyle.Panel(area, BreathStyle.Pine, 12);
            else BreathStyle.Fill(area,c,h <= 12 ? 3 : 0);
        }

        private void Label(float x, float y, float width, string text, Color color, int size = 15,
            bool center = false, float height = 28)
        {
            _style.fontSize = size;
            _style.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            _style.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, height), height <= 42 ? BreathStyle.Fit(_style, text, width) : text, _style);
        }

        private Texture2D _lid;
        private void OnDestroy() { if (_lid) Destroy(_lid); }

        private void DrawLids(float aperture)
        {
            if (!_lid)
            {
                const int n = 256;
                _lid = new Texture2D(n, n, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                {
                    float edge = 2f*x/(n-1)-1;
                    float t = y/(n-1f) + .28f*edge*edge;
                    Color c = Color.Lerp(new Color(.068f,.128f,.15f), new Color(.015f,.04f,.072f), t);
                    c.a = Mathf.SmoothStep(0, 1, t/.065f);
                    _lid.SetPixel(x, y, c);
                }
                _lid.Apply(false,true);
            }
            int depth = GUI.depth;
            GUI.depth = -3;
            float w = Screen.width, h = Screen.height;
            float height = h * Mathf.Lerp(.55f, -.3f, aperture);
            Box(0,0,w,h,new Color(.016f,.038f,.065f,1-aperture));
            GUI.DrawTexture(new Rect(0,height-h,w,h),_lid);
            GUI.DrawTextureWithTexCoords(new Rect(0,h-height,w,h),_lid,new Rect(0,1,1,-1));
            GUI.depth = depth;
        }

        private void OnGUI()
        {
            if (_view == null || Event.current.type != EventType.Repaint) return;
            if (_view.Aperture < 1) DrawLids(_view.Aperture);
            if (!_view.Show) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label)
                { richText = false, clipping = TextClipping.Clip, fontStyle = FontStyle.Bold, padding = new RectOffset(), wordWrap = false };
            float scale = BreathStyle.HudScale(Screen.width,Screen.height,MenuPreferences.HudSize);
            if (scale <= 0) return;
            var old = GUI.matrix;
            int depth = GUI.depth;
            GUI.depth = -5;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var s = _view.Round;
            if (_view.ShowScore) Board(w, h);
            else if (_view.Disguised)
            {
                float y = h - 132;
                DrawStamina(32, 78);
                BreathStyle.Panel(new Rect(w/2-216,y,432,112),_view.Eyes ? Honey : Leaf);
                if (!_view.Eyes && _view.Aperture == 0)
                {
                    float wave = 2 * Mathf.Sin(Time.unscaledTime*2);
                    BreathStyle.Badge(w/2-30, h*.41f+wave, false, 60);
                    Label(w/2-200,h*.41f+72,400,"В УКРЫТИИ",Leaf,15,true);
                }
                Label(w/2-209, y+5, 418, _view.Shelter, Paper, 21, true);
                for (int i = 0; i < 10; ++i)
                {
                    float x = w/2-190+38*i;
                    Box(x, y+42, 34, 7, Mist * .3f);
                    Box(x, y+42, 34*Mathf.Clamp01(10*_view.MaskSeconds/_view.MaskLimit-i), 7,
                        _view.MaskSeconds <= 1 ? Honey : Leaf);
                }
                Label(w/2-210, y+55, 420, _view.Eyes ? "Глаза видны охотнику  ·  Пробел  Дыхание" : "Удерживай ПКМ, чтобы выглянуть",
                    _view.Eyes ? Honey : Leaf, 16, true);
                Label(w/2-210, y+79, 420, "E / ЛКМ   Выйти из предмета", Mist, 14, true);
            }
            else
            {
                float y = 69;
                var local = _view.Local;
                bool urgent = s.Phase == RoundPhase.Finale;
                BreathStyle.Panel(new Rect(16,y,294,_view.Hunter || _view.Captive ? 111 : 164),urgent ? Honey : BreathStyle.Pine);
                Label(32,y+9,122,"ДЕЛО",Leaf,13);
                Label(165,y+9,128,"ОХОТА",Honey,13);
                Label(32,y+32,128,$"{s.Total} / {_view.Goal}",Paper,19);
                Label(165,y+32,128,$"{s.HunterScore} / {_view.HunterGoal}",Paper,19);
                BreathStyle.Meter(new Rect(32,y+66,116,7),(float)s.Total/_view.Goal,Leaf);
                BreathStyle.Meter(new Rect(165,y+66,125,7),(float)s.HunterScore/_view.HunterGoal,Honey);
                Label(32,y+78,262,_view.Hunter ? $"Сейф {s.Safe}    Игроки {_view.Players}" :
                    $"С собой   {local.Pocket}     /     Сдано   {local.Delivered}",Paper,14);
                if (!_view.Hunter && !_view.Captive)
                {
                    string camera = _view.Clinging ? "На поверхности" : s.Phase != RoundPhase.CaseBuilding ? "Камера выключена" :
                        _view.Ready > 0 ? "Камера заряжается" : "X   Снимок";
                    Label(32, y+103, 265, camera +
                        (local.Key != 0 ? "    •   Ключ" : ""), Honey, 14);
                    DrawStamina(32, y+131);
                    float belowMask = y + 172;
                    if (_view.MaskLimit > 0) belowMask = DrawDisguise(belowMask, w, h);
                    if (_view.Eyes || _view.Breath)
                    {
                        float ty = belowMask;
                        Box(16, ty, 286, 35, Ink);
                        Label(32, ty+3, 265, _view.Eyes && _view.Breath ? "Взгляд и дыхание задержаны" :
                            _view.Eyes ? "Взгляд зафиксирован" : "Дыхание задержано", Mist, 14);
                    }
                    if (_view.Potential > 0)
                    {
                        Box(w/2-57, h/2+23, 114, 29, Ink);
                        Label(w/2-57, h/2+23, 114, $"X   +{_view.Potential} очк.", Leaf, 15, true);
                    }
                }
                float band = h-123;
                Box(w/2-284, band, 568, 34, Ink);
                Label(w/2-280, band+2, 560, _view.Objective, Paper, 15, true);
                if (_view.Suspicious) Box(w/2-284, band+30, 568 * _view.Arrest, 4, Honey);
                if (!string.IsNullOrEmpty(_view.Context))
                {
                    Box(w/2-311, band-39, 622, 34, Ink);
                    Label(w/2-305, band-36, 610, _view.Context, Leaf, 16, true);
                }
                if (_view.Notice != null || _view.Suspicious)
                {
                    string alert = _view.Notice ?? "ПРИМАНКА   /   ПОДОЗРЕНИЕ";
                    BreathStyle.Panel(new Rect(w/2-210,63,420,36),Honey,11);
                    Label(w/2-210, 67, 420, alert, Honey, 15, true);
                }
                if (_view.Note != null)
                {
                    Box(w-308, 148, 288, 139, Paper);
                    Box(w-285, 140, 50, 16, Honey);
                    Label(w-290, 165, 258, "ЗАПИСКА", Ink, 12);
                    _style.wordWrap = true;
                    Label(w-290, 185, 258, _view.Note, Ink, 16, false, 85);
                    _style.wordWrap = false;
                }
                else if (_view.HasPhoto) Photo(w-220, 144);
                if (_view.Pin != null)
                {
                    Box(w/2-206, h/2-81, 412, 162, Ink);
                    Label(w/2-206, h/2-69, 412, "КОД СЕЙФА", Leaf, 14, true);
                    Label(w/2-206, h/2-40, 412, _view.Pin, Paper, 40, true, 60);
                    Label(w/2-206, h/2+34, 412, "0–9   Набор     Enter   Открыть     R   Отмена", Mist, 14, true);
                }
                else DrawMarker(w,h);
            }
            GUI.matrix = old;
            GUI.depth = depth;
        }

        private void DrawStamina(float x, float y)
        {
            Color accent = _view.Exhausted ? Honey : Leaf;
            Label(x, y-3, 135, _view.Exhausted ? "Отдых" : "Выносливость", accent, 14);
            BreathStyle.Meter(new Rect(x+117,y+7,142,8), _view.Stamina, accent);
        }

        private float DrawDisguise(float y, float w, float h)
        {
            Box(16, y, 286, 33, Ink);
            var pigment = _view.Pigment;
            pigment.a = 1;
            if (_view.Clinging)
            {
                Box(w/2-5, h/2-5, 10, 10, Paper);
                Box(w/2-4, h/2-4, 8, 8, pigment);
            }
            Box(28, y+10, 13, 13, _view.Clinging || _view.Colored ? pigment : Mist);
            Label(49, y+2, 245, _view.Clinging ? "ЛКМ   Взять цвет под прицелом" : _view.Colored ? "C   Окраска включена   ·   ∞" : "C   Принять цвет поверхности",
                _view.Colored ? Leaf : Mist, 14);
            y += 38;
            if (!_view.Clinging)
            {
                Box(16, y, 286, 33, Ink);
                Label(32, y+2, 260, "V   Прижаться к поверхности", Leaf, 14);
                y += 38;
            }
            float seconds = _view.MaskSeconds;
            bool snack = _view.MealGain > 0;
            bool guide = _view.FlySide != null;
            float height = snack || guide ? 118 : 91;
            Color accent = seconds <= 1f ? Honey : Leaf;
            BreathStyle.Panel(new Rect(16,y,294,height),seconds <= 1 ? BreathStyle.Orange : BreathStyle.Pine);
            Label(32, y+1, 180, "ЗАПАС УКРЫТИЯ", accent, 13);
            Label(225, y, 70, $"{seconds / _view.MaskLimit:0%}", Paper, 16, true);
            int slots = Mathf.Clamp(Mathf.CeilToInt(_view.MaskLimit), 1, 20);
            float width = 258f / slots;
            for (int i = 0; i < slots; ++i)
            {
                float x = 32 + width * i;
                Box(x, y+32, width-4, 7, new Color(.18f,.31f,.29f));
                float amount = Mathf.Clamp01(seconds / _view.MaskLimit * slots - i);
                if (amount > 0) Box(x, y+32, (width-4)*amount, 7, accent);
            }
            _style.wordWrap = true;
            Label(32, y+42, 265, _view.Mask, Paper, 14, false, 44);
            _style.wordWrap = false;
            if (snack)
                Label(32, y+84, 248, seconds == _view.MaskLimit ? "Муха съедена   ·   Полный запас" :
                    "Муха съедена   ·   Запас пополнен", Leaf, 14);
            else if (guide)
                Label(32, y+84, 255, $"Муха {_view.FlySide}   ·   {_view.FlyMeters:0} м", Honey, 14);
            var p = _view.FlyScreen;
            if (guide && p.z > 0 && p.x > .035f && p.x < .965f && p.y > .18f && p.y < .86f)
            {
                // A gold chevron floats above the insect and leaves the reticle clear.
                float x = p.x * w, top = (1-p.y)*h - 25;
                for (int i = 0; i < 5; i++)
                {
                    Box(x-8+i, top+i, 4, 2, Honey);
                    Box(x+4-i, top+i, 4, 2, Honey);
                }
            }
            return y + height + 6;
        }

        private void Photo(float x, float y)
        {
            Box(x, y, 200, 220, Paper);
            GUI.DrawTexture(new Rect(x+8, y+8, 184, 184), _view.Photo);
            Label(x, y+191, 200, $"Последний кадр   +{_view.PhotoValue}", Ink, 13, true);
        }

        private void DrawMarker(float w, float h)
        {
            Vector3 suspect = _view.Suspect;
            if (suspect.z > 0 && suspect.x > 0 && suspect.x < 1 && suspect.y > 0 && suspect.y < 1)
            {
                float left = Mathf.Clamp(suspect.x * w - 80, 8, w - 168);
                float top = Mathf.Clamp((1-suspect.y) * h - 24, 108, h-200);
                Box(left, top, 160, 25, Ink);
                Label(left, top-2, 160, $"ПОДОЗРЕНИЕ   {_view.Arrest:0%}", Honey, 12, true);
            }
            Vector3 p = _view.Marker;
            if (p.z == 0 || _view.Distance < 4) return;
            float x = Mathf.Clamp(p.z < 0 ? (p.x > .5f ? 0 : w) : p.x*w, 32, w-32);
            float y = p.z < 0 ? h/2 : Mathf.Clamp((1-p.y)*h, 115, h-180);
            if (Mathf.Abs(x-w/2) < 20 && Mathf.Abs(y-h/2) < 20) y -= 42;
            Box(x-8, y-8, 16, 16, Ink);
            Box(x-4, y-4, 8, 8, Honey);
        }

        private void Board(float w, float h)
        {
            RoundState s = _view.Round;
            bool end = s.Phase == RoundPhase.Results;
            string title = !end ? "Вклад команды" : s.Result == RoundResult.Arrest ?
                "Браконьер арестован" : s.Result == RoundResult.AllCaged ? "Все хамелеоны в клетке" : "Охотник победил";
            float x = w/2-230, y = h/2-207;
            Box(0, 0, w, h, new Color(.02f,.06f,.06f,end ? .56f : .22f));
            bool hunterWon = end && s.Result != RoundResult.Arrest;
            BreathStyle.Panel(new Rect(x,y,460,414), hunterWon ? Honey : Leaf, 25);
            BreathStyle.Badge(w/2-30,y-31,hunterWon,60);
            BreathStyle.Fill(new Rect(x+24,y+116,412,158),BreathStyle.Shade,14);
            BreathStyle.Meter(new Rect(x+45,y+333,175,6),(float)s.Total/_view.Goal, Leaf);
            BreathStyle.Meter(new Rect(x+240,y+333,175,6),(float)s.HunterScore/_view.HunterGoal, Honey);
            Label(x, y+32, 460, title, Paper, 26, true, 46);
            Label(x, y+78, 460, $"ДЕЛО  {s.Total}/{_view.Goal}       ОХОТА  {s.HunterScore}/{_view.HunterGoal}", Leaf, 15, true);
            Label(x, y+111, 460, _view.Scores, Mist, 17, true, 168);
            Label(x, y+284, 460, s.Total >= _view.Goal ? $"Золотая муха   ·   {_view.Winner}" :
                "Решающая улика пока не сдана", Honey, 18, true);
            Label(x, y+348, 460, _view.Rematch ? "Esc    /    Вернуть всех в лобби" : end ? "Esc    /    Выйти из сессии" : "Отпустите Tab, чтобы вернуться", Paper, 14, true);
            if (_view.HasPhoto && !end) Photo(x+484, y+50);
        }
    }
}
