using Chameleon.Core;
using UnityEngine;

namespace Chameleon.UI
{
    public sealed class RoundHud : MonoBehaviour
    {
        [SerializeField] private RoundFeed _feed;
        private RoundView _view;
        private readonly HintPainter _hints = new();
        private static readonly Color Ink = HintPainter.Ink, Paper = HintPainter.Paper, Red = HintPainter.Red,
            Navy = HintPainter.Navy, Green = HintPainter.Green, Honey = BreathStyle.Sun;

        private void OnEnable() { _feed.Updated += Show; _feed.Closed += Clear; }
        private void OnDisable() { _feed.Updated -= Show; _feed.Closed -= Clear; Clear(); }
        private void Show(RoundView view) => _view = view;
        private void Clear() => _view = null;

        private static void Box(float x, float y, float w, float h, Color color) =>
            BreathStyle.Fill(new Rect(x, y, w, h), color);

        private void Label(float x, float y, float w, string text, Color color, int size = 14,
            bool center = false, float height = 28) =>
            _hints.Text(new Rect(x, y, w, height), text, size, color,
                center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);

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
            float scale = BreathStyle.HudScale(Screen.width, Screen.height, MenuPreferences.HudSize);
            if (scale <= 0) return;
            var old = GUI.matrix;
            int depth = GUI.depth;
            try
            {
                GUI.depth = -5;
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
                float w = Screen.width / scale, h = Screen.height / scale;
                if (_view.ShowScore)
                {
                    if (_view.Tutorial.Total > 0) TutorialHud.Checklist(_view, _hints, w, h);
                    else Board(w, h);
                }
                else
                {
                    if (_view.Tutorial.Total > 0) TutorialHud.Draw(_view, _hints, w);
                    if (_view.Disguised) Shelter(w, h);
                    else
                    {
                        Scores(w);
                        Equipment(w, h);
                        Actions(w, h);
                    }
                }
            }
            finally
            {
                GUI.matrix = old;
                GUI.depth = depth;
            }
        }

        private void Scores(float w)
        {
            // Leave room for the owner-only calmness strip on the player prefab.
            float y = _view.Hunter ? 22 : CalmnessHud.Panel(w).yMax + 14;
            float x = w - 286;
            using var sheet = new HintPainter.Page(new Rect(x, y, 264, 144), 1.25f, 24);
            ScorePair(x + 32, y + 6, 216);
            var local = _view.Local;
            Label(x + 32, y + 73, 113, _view.Hunter ? $"Сейф   {_view.Round.Safe}" : $"С собой   {local.Pocket}", Ink);
            Label(x + 148, y + 73, 111, _view.Hunter ? $"Игроки   {_view.Players}" : $"Сдано   {local.Delivered}", Ink);
            _hints.Key(new Rect(x + 32, y + 109, 39, 23), "Tab", 13);
            Label(x + 81, y + 106, 165, _view.Tutorial.Total > 0 ? "Все задания" : "Вклад команды", Navy);
        }

        private void ScorePair(float x, float y, float width)
        {
            var s = _view.Round;
            float half = (width - 16) / 2;
            void Side(float start, string title, int value, int goal, Color ink)
            {
                Label(start, y, half, title, ink, 13);
                Label(start, y + 22, half, $"{value} / {goal}", Ink, 19);
                HintPainter.Meter(new Rect(start, y + 54, half, 5), (float)value / goal, ink);
            }
            Side(x, "ДЕЛО", s.Total, _view.Goal, Green);
            Side(x + half + 16, "ОХОТА", s.HunterScore, _view.HunterGoal, Red);
        }

        private void Equipment(float w, float h)
        {
            if (_view.Hunter || _view.Captive)
            {
                _hints.Draw(120, 45, _view.Hunter ? "Охотник" : "Хамелеон", "Esc");
                return;
            }

            const float x = 53, y = 22;
            bool mask = _view.MaskLimit > 0;
            bool guide = mask && (_view.MealGain > 0 || _view.FlySide != null);
            bool held = _view.Eyes || _view.Breath;
            float height = 104 + (mask ? 77 : 0) + (guide ? 26 : 0) + (held ? 26 : 0);
            using (new HintPainter.Page(new Rect(21, y, 256, height), -1.25f, 26))
            {
                Label(x, y + 7, 152, "Хамелеон", Ink, 19);
                _hints.Key(new Rect(x + 169, y + 12, 39, 21), "Esc", 12);
                string camera = _view.Round.Phase != RoundPhase.CaseBuilding ? "Камера выкл." :
                    _view.Ready > 0 ? "Перезарядка" : "Снимок";
                _hints.Key(new Rect(x, y + 43, 26, 21), "X", 13);
                Label(x + 34, y + 39, 111, camera, Navy);
                if (_view.Local.Key != 0) Label(x + 152, y + 39, 59, "Ключ", Red, 14, true);
                Stamina(x, y + 69);
                float next = y + 98;
                if (mask)
                {
                    var pigment = _view.Pigment;
                    pigment.a = 1;
                    _hints.Key(new Rect(x, next + 4, 26, 21), "C", 13);
                    Label(x + 34, next, 170, _view.Colored ? "Вернуть цвет   ∞" : "Принять цвет", Navy);
                    if (_view.Colored)
                    {
                        Box(x + 191, next + 6, 17, 17, Navy);
                        Box(x + 193, next + 8, 13, 13, pigment);
                    }
                    float ratio = _view.MaskSeconds / _view.MaskLimit;
                    Label(x, next + 30, 150, ratio > 0 ? "ЛКМ   Укрытие" : "Поймай муху", Ink);
                    _hints.Text(new Rect(x + 155, next + 30, 53, 28), $"{ratio:0%}", 14, Navy, TextAnchor.MiddleRight);
                    Charge(x, next + 59, 208);
                    next += 72;
                }
                if (guide)
                {
                    Label(x, next, 213, _view.MealGain > 0 ? $"Муха поймана   +{_view.MealGain:0.#} с" :
                        $"Муха {_view.FlySide}   ·   {_view.FlyMeters:0} м", Green);
                    next += 26;
                }
                if (held) Label(x, next, 215, _view.Eyes && _view.Breath ? "Взгляд и дыхание задержаны" :
                    _view.Eyes ? "Взгляд зафиксирован" : "Дыхание задержано", Green, 13);
            }

            var p = _view.FlyScreen;
            if (guide && _view.Tutorial.Target == null && p.z > 0 && p.x > .035f && p.x < .965f && p.y > .18f && p.y < .86f)
            {
                float left = p.x * w, top = (1-p.y)*h - 25;
                for (int i = 0; i < 5; i++)
                {
                    Box(left-8+i, top+i, 4, 2, Honey);
                    Box(left+4-i, top+i, 4, 2, Honey);
                }
            }
        }

        private void Stamina(float x, float y)
        {
            Label(x, y, 111, _view.Exhausted ? "Отдых" : "Выносливость", Ink, 13);
            HintPainter.Meter(new Rect(x+113, y+11, 95, 7), _view.Stamina, _view.Exhausted ? Red : Green);
        }

        private void Charge(float x, float y, float width)
        {
            int slots = Mathf.Clamp(Mathf.CeilToInt(_view.MaskLimit), 1, 20);
            float step = (width + 3) / slots;
            float amount = _view.MaskSeconds / _view.MaskLimit * slots;
            for (int i = 0; i < slots; ++i)
                HintPainter.Meter(new Rect(x + i * step, y, step - 3, 8), amount - i, _view.MaskSeconds <= 1 ? Red : Green);
        }

        private void Shelter(float w, float h)
        {
            float y = h - 110;
            using (new HintPainter.Page(new Rect(21, 22, 256, 46), -1))
                Stamina(53, 31);
            using (new HintPainter.Page(new Rect(w/2-216, y, 432, 88), .8f, 29))
            {
                Label(w/2-185, y+4, 380, _view.Shelter, Ink, 21, true);
                Charge(w/2-182, y+39, 380);
                Label(w/2-191, y+54, 395, "Q   Поза · " + _view.Mask + "      E / ЛКМ   Выйти", Navy, 14, true);
            }
            if (_view.Eyes)
                _hints.Draw(w/2, y-50, _view.Breath ? "Дыхание задержано" : "Задержать дыхание", "Ctrl", "Охотник видит твои глаза");
            else
            {
                if (_view.Aperture == 0)
                    _hints.Draw(w/2, h*.41f, "В укрытии", subject: _view.Breath ? "Дыхание задержано" : null);
                _hints.Draw(w/2, y-42, "Удерживай, чтобы выглянуть", "ПКМ");
            }
        }

        private void Actions(float w, float h)
        {
            if (!_view.Hunter && !_view.Captive)
            {
                if (_view.Potential > 0)
                    _hints.Draw(w/2, h/2-57, $"Снимок  +{_view.Potential}", "X");
                if (_view.AimName != null)
                    _hints.Draw(w/2, h/2+85, "Спрятаться", "ЛКМ", _view.AimName, 360);
                else if (_view.Mask != null)
                    _hints.Draw(w/2, h/2+85, _view.Mask, maxWidth: w-640);
            }
            float band = h-123;
            string objective = _view.Tutorial.Target == null ? _view.Objective :
                $"{_view.Tutorial.Target}    ·    {_view.Distance:0.#} м";
            if (!string.IsNullOrEmpty(objective))
            {
                float width = Mathf.Min(568, _hints.Width(objective, 15) + 36);
                float x = (w-width)/2;
                Box(x, band, width, 34, Navy);
                Label(x+8, band+3, width-16, objective, Paper, 15, true);
                if (_view.Suspicious) Box(x, band+30, width * _view.Arrest, 4, Honey);
            }
            _hints.Draw(w/2, band-44, _view.Context, maxWidth: 650);
            if (_view.Notice != null || _view.Suspicious)
                _hints.Draw(w/2, _view.Tutorial.Total > 0 && !_view.Tutorial.Hidden ? 187 : 91,
                    _view.Notice ?? "Охотник заметил приманку", maxWidth: w-620);
            if (_view.Note != null)
            {
                using var sheet = new HintPainter.Page(new Rect(w-286, 255, 264, 139), -1, 22);
                Label(w-254, 264, 216, "ЗАПИСКА", Red, 13);
                Label(w-254, 288, 216, _view.Note, Ink, 16, false, 96);
            }
            else if (_view.HasPhoto) Photo(w-224, 252);
            if (_view.Pin != null)
            {
                using var sheet = new HintPainter.Page(new Rect(w/2-223, h/2-81, 446, 162), -1);
                Label(w/2-206, h/2-69, 412, "КОД СЕЙФА", Red, 14, true);
                Label(w/2-206, h/2-40, 412, _view.Pin, Ink, 40, true, 60);
                Label(w/2-206, h/2+34, 412, "0–9   Набор     Backspace   Стереть     Enter   Открыть     R   Отмена", Navy, 12, true);
            }
            else DrawMarker(w,h);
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
            if (_view.Tutorial.Target != null)
            {
                TutorialHud.Marker(_view, w, h);
                return;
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
            var s = _view.Round;
            bool end = s.Phase == RoundPhase.Results;
            string title = !end ? "Вклад команды" : s.Result == RoundResult.Arrest ?
                "Браконьер арестован" : s.Result == RoundResult.AllCaged ? "Все хамелеоны в клетке" : "Охотник победил";
            int rows = Mathf.Clamp(_view.Scores.Count, 5, 10);
            float height = 248 + 31 * rows;
            float x = w/2-232, y = (h-height)/2;
            Box(0, 0, w, h, new Color(.02f,.06f,.06f,end ? .56f : .38f));
            using (new HintPainter.Page(new Rect(x, y, 464, height), -1, 31))
            {
                Label(x+35, y+11, 408, title, Ink, 25, false, 40);
                ScorePair(x+35, y+52, 396);
                Label(x+35, y+125, 214, "ХАМЕЛЕОН", Navy, 12);
                _hints.Text(new Rect(x+306, y+125, 125, 28), "ОЧКИ", 12, Navy, TextAnchor.MiddleRight);
                for (int i = 0; i < rows && i < _view.Scores.Count; i++)
                {
                    var row = _view.Scores[i];
                    float top = y + 155 + 31 * i;
                    if (i == rows-1 && _view.Scores.Count > rows)
                    {
                        // Contributions can outlive a disconnected participant.
                        int total = 0;
                        for (int j = i; j < _view.Scores.Count; j++) total += _view.Scores[j].Points;
                        row = ($"Ещё игроков   {_view.Scores.Count-i}", total, false);
                    }
                    if (row.Local) Box(x+31, top+1, 406, 26, new Color(1,.79f,.14f,.38f));
                    Label(x+36, top, 294, row.Name, Ink, 17);
                    if (row.Local) Label(x+328, top, 38, "ВЫ", Green, 12);
                    _hints.Text(new Rect(x+369, top, 62, 28), row.Points.ToString(), 17, Green, TextAnchor.MiddleRight);
                }
                if (_view.Scores.Count == 0) Label(x+35, y+155, 396, "Пока нет участников", Navy);
                Label(x+35, y+height-78, 397, s.Total >= _view.Goal ? $"Золотая муха   ·   {_view.Winner}" :
                    "Решающая улика пока не сдана", Red, 16);
                _hints.Key(new Rect(x+35, y+height-39, 43, 24), end ? "Esc" : "Tab");
                string back = _view.Rematch ? "Меню  ·  Вернуть всех в лобби" : "Меню  ·  Выйти из сессии";
                Label(x+89, y+height-41, 356, end ? back : "Отпусти, чтобы вернуться", Navy);
            }
            if (_view.HasPhoto && !end) Photo(x+494, y+50);
        }
    }
}
