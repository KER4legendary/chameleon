using Chameleon.Core;
using UnityEngine;

namespace Chameleon.UI
{
    public sealed class RoundHud : MonoBehaviour
    {
        [SerializeField] private RoundFeed _feed;
        private RoundView _view;
        private GUIStyle _style;
        private readonly HintPainter _hints = new();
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

        private void OnGUI()
        {
            if (_view == null || Event.current.type != EventType.Repaint) return;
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
            bool tutorial = _view.Tutorial.Total > 0;
            if (_view.ShowScore)
            {
                if (tutorial) TutorialHud.Checklist(_view, _hints, w, h);
                else Board(w, h);
            }
            else
            {
                if (tutorial) TutorialHud.Draw(_view, _hints, w);
                float y = 69;
                var local = _view.Local;
                bool urgent = s.Phase == RoundPhase.CallReady;
                Color accent = _view.Hunter || urgent ? Honey : Leaf;
                int score = _view.Hunter ? s.HunterScore : s.Total;
                BreathStyle.Panel(new Rect(16,y,294,_view.Hunter || _view.Captive ? 111 : 164),urgent ? Honey : BreathStyle.Pine);
                Label(32,y+9,262,_view.Hunter ? "ОХОТА" : "УЛИКИ КОМАНДЫ",accent,13);
                Label(32,y+32,262,$"{score} / {_view.Goal}",Paper,19);
                BreathStyle.Meter(new Rect(32,y+66,260,7),(float)score/_view.Goal,accent);
                Label(32,y+78,262,_view.Hunter ? $"Хамелеонов в игре   {_view.Players}" :
                    $"У тебя   {local.Pocket}     /     В сейфе   {s.Safe}",Paper,14);
                if (!_view.Hunter && !_view.Captive)
                {
                    string camera = _view.Clinging ? "На поверхности" : s.Phase != RoundPhase.CaseBuilding ? "Камера выключена" :
                        _view.Ready > 0 ? "Камера заряжается" : "X   Снимок";
                    Label(32, y+103, 265, camera +
                        (local.Key != 0 ? "    •   Ключ" : ""), Honey, 14);
                    DrawStamina(32, y+131);
                    float belowMask = y + 172;
                    belowMask = DrawDisguise(belowMask, w, h);
                    if (_view.Eyes || _view.Breath)
                    {
                        float ty = belowMask;
                        Box(16, ty, 286, 35, Ink);
                        Label(32, ty+3, 265, _view.Eyes && _view.Breath ? "Взгляд и дыхание задержаны" :
                            _view.Eyes ? "Взгляд зафиксирован" : "Дыхание задержано", Mist, 14);
                    }
                    if (_view.Potential > 0)
                    {
                        _hints.Draw(w/2, h/2-57, $"Снимок  +{_view.Potential}", "X");
                    }
                }
                string objective = _view.Tutorial.Target == null ? _view.Objective :
                    $"{_view.Tutorial.Target}    ·    {_view.Distance:0.#} м";
                if (!string.IsNullOrEmpty(objective))
                {
                    Box(w/2-284, h-123, 568, 34, Ink);
                    Label(w/2-280, h-121, 560, objective, Paper, 15, true);
                }
                _hints.Draw(w/2, h-153, _view.Context, maxWidth: 650);
                if (_view.Notice != null)
                    _hints.Draw(w/2, tutorial && !_view.Tutorial.Hidden ? 187 : 97, _view.Notice);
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
                else if (_view.Tutorial.Target != null) TutorialHud.Marker(_view, w, h);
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
                Label(32, y+2, 260, "ЛКМ / V   Прилипнуть", Leaf, 14);
                y += 38;
            }
            return y;
        }

        private void Photo(float x, float y)
        {
            Box(x, y, 200, 220, Paper);
            GUI.DrawTexture(new Rect(x+8, y+8, 184, 184), _view.Photo);
            Label(x, y+191, 200, $"Последний кадр   +{_view.PhotoValue}", Ink, 13, true);
        }

        private void DrawMarker(float w, float h)
        {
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
            string title = !end ? (_view.Hunter ? "Охота" : "Улики команды") : s.Result == RoundResult.Arrest ?
                "Браконьер арестован" : s.Result == RoundResult.AllCaged ? "Все хамелеоны в клетке" : "Охотник победил";
            float x = w/2-230, y = h/2-207;
            Box(0, 0, w, h, new Color(.02f,.06f,.06f,end ? .56f : .22f));
            bool hunterWon = end ? s.Result != RoundResult.Arrest : _view.Hunter;
            var accent = _view.Hunter ? Honey : Leaf;
            int score = _view.Hunter ? s.HunterScore : s.Total;
            string label = _view.Hunter ? "ОХОТА" : "ДЕЛО";
            BreathStyle.Panel(new Rect(x,y,460,414), hunterWon ? Honey : Leaf, 25);
            BreathStyle.Badge(w/2-30,y-31,hunterWon,60);
            BreathStyle.Fill(new Rect(x+24,y+116,412,158),BreathStyle.Shade,14);
            BreathStyle.Meter(new Rect(x+45,y+333,370,6),(float)score/_view.Goal,accent);
            Label(x, y+32, 460, title, Paper, 26, true, 46);
            Label(x, y+78, 460, $"{label}   {score} / {_view.Goal}", accent, 15, true);
            if (_view.Hunter)
            {
                Label(x, y+147, 460, $"Хамелеонов в игре   {_view.Players}", Mist, 17, true);
                Label(x, y+193, 460, "ЛКМ   Сачок       F   Посадить в клетку", Paper, 16, true);
            }
            else
            {
                Label(x, y+111, 460, _view.Scores, Mist, 17, true, 168);
                string status = s.Result == RoundResult.Arrest ? $"Вызов полиции   ·   {_view.Caller}" :
                    s.Phase == RoundPhase.CallReady ? "Дело собрано   ·   Найдите телефон" : $"Улик в сейфе   {s.Safe}";
                Label(x, y+284, 460, status, Honey, 18, true);
            }
            Label(x, y+348, 460, _view.Rematch ? "Esc    /    Вернуть всех в лобби" : end ? "Esc    /    Выйти из сессии" : "Отпустите Tab, чтобы вернуться", Paper, 14, true);
            if (_view.HasPhoto && !end) Photo(x+484, y+50);
        }
    }
}
