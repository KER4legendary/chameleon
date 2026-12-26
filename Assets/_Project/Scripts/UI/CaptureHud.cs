using Chameleon.Core;
using UnityEngine;

namespace Chameleon.UI
{
    [DisallowMultipleComponent]
    public sealed class CaptureHud : MonoBehaviour
    {
        [SerializeField] private CaptureEvents _events;
        private CaptureStatus _status;
        private bool _visible;
        private GUIStyle _message, _small;
        private static readonly Color Ink = new Color(.048f, .117f, .106f, .93f);
        private static readonly Color Leaf = new Color(.76f, .93f, .37f);
        private static readonly Color Amber = new Color(1f, .69f, .29f);

        private void OnEnable()
        {
            _events.OnStatus += Show;
            _events.OnClosed += Hide;
        }

        private void OnDisable()
        {
            _events.OnStatus -= Show;
            _events.OnClosed -= Hide;
            Hide();
        }

        private void Show(CaptureStatus status) { _status = status; _visible = true; }
        private void Hide() => _visible = false;

        private string Hint()
        {
            if (_status.State == PlayerCaptureState.Caged) return "Ты в клетке    ·    Мышь — осмотреться";
            if (_status.State == PlayerCaptureState.Caught) return "Ты пойман    ·    Союзник может разрезать сетку";
            string action = _status.Action switch
            {
                CaptureAction.Swing => "Замах",
                CaptureAction.Inspect => "Осмотр укрытия",
                CaptureAction.Place => "Посадка в клетку",
                CaptureAction.Cut => _status.Remaining > 0 ? "Разрез сетки" : "Нет места для спасения",
                CaptureAction.Escape => "Сачок временно не действует",
                CaptureAction.Reveal => "Тебя видно",
                _ => null
            };
            if (action != null) return $"{action}    ·    {_status.Remaining:0.0} с";
            if (_status.Role == PlayerRole.Chameleon)
                return _status.InRange ? "Удерживай F, чтобы разрезать сетку" : null;
            if (_status.DropBlocked) return "Здесь тесно    ·    Сделай шаг и нажми Q";
            if (_status.Carrying)
                return (_status.Prisoners >= Chameleon.Cage.Prisoners.Capacity ? "Клетка занята" : _status.InRange ? "Удерживай F для посадки" :
                    $"До клетки  {_status.CageDistance:0.0} м") + "    ·    Q отпустить";
            string net = _status.SwingCooldown > 0 ? $"Сачок  {_status.SwingCooldown:0.0} с" : "ЛКМ  Замах";
            string inspect = _status.InspectCooldown > 0 ? $"Осмотр  {_status.InspectCooldown:0.0} с" : "ПКМ  Осмотр";
            return $"Удерживай    ·    {net}    /    {inspect}";
        }

        private static void Fill(Rect area, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void OnGUI()
        {
            if (!_visible || Event.current.type != EventType.Repaint) return;
            if (_message == null)
            {
                _message = new GUIStyle(GUI.skin.label)
                    { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _small = new GUIStyle(_message) { fontSize = 13 };
                _small.normal.textColor = Amber;
            }
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 650f, 1.45f);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float x = Screen.width / scale * .5f;
            float y = Screen.height / scale - 76;
            if (_status.Occupant != LobbyState.Nobody)
            {
                var cell = new Rect(x - 138, 16, 276, 32);
                Fill(cell, Ink);
                GUI.Label(cell, _status.Prisoners > 1 ? $"В клетке   ·   {_status.Prisoners} из {Chameleon.Cage.Prisoners.Capacity}" : $"В клетке   ·   {_status.OccupantName}", _small);
            }
            string text = Hint();
            if (text != null)
            {
                var box = new Rect(x - 250, y, 500, 48);
                Fill(box, Ink);
                Color color = _status.State != PlayerCaptureState.Free || _status.Action == CaptureAction.Reveal ? Amber : Leaf;
                _message.normal.textColor = color;
                GUI.Label(box, text, _message);
                if (_status.Duration > 0)
                    Fill(new Rect(box.x, box.yMax - 4, box.width * Mathf.Clamp01(1 - _status.Remaining / _status.Duration), 4), color);
            }
            GUI.matrix = matrix;
        }
    }
}
