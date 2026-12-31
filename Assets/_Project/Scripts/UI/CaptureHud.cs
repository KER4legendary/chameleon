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
        private readonly HintPainter _hints = new();
        private static readonly Color Leaf = BreathStyle.Lime, Amber = BreathStyle.Sun;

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
            if (_status.State == PlayerCaptureState.Caged) return "Ты в клетке. Осмотрись мышью";
            if (_status.State == PlayerCaptureState.Caught) return "Охотник несёт тебя в клетку";
            string action = _status.Action switch
            {
                CaptureAction.Swing => "Замах",
                CaptureAction.Inspect => "Осмотр укрытия",
                CaptureAction.Place => "Посадка в клетку",
                CaptureAction.Escape => "Сачок временно не действует",
                CaptureAction.Reveal => "Тебя видно",
                _ => null
            };
            if (action != null) return action;
            if (_status.Role == PlayerRole.Chameleon) return null;
            if (_status.Carrying)
                return (_status.Prisoners >= Chameleon.Cage.Prisoners.Capacity ? "Клетка занята" : _status.InRange ? "Удерживай F для посадки" :
                    $"До клетки  {_status.CageDistance:0.0} м");
            if (_status.SwingCooldown > 0)
                return _status.InspectCooldown > 0 ? "Сачок и осмотр пока недоступны" :
                    "Сачок не готов. Удерживай ПКМ для осмотра";
            if (_status.InspectCooldown > 0) return "Осмотр недоступен. Удерживай ЛКМ для замаха";
            return "Удерживай ЛКМ для замаха или ПКМ для осмотра";
        }

        private void OnGUI()
        {
            if (!_visible || Players.ChameleonInput.Suspended || Event.current.type != EventType.Repaint) return;
            var matrix = GUI.matrix;
            float scale = BreathStyle.HudScale(Screen.width,Screen.height,MenuPreferences.HudSize);
            if (scale <= 0) return;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float x = Screen.width / scale * .5f;
            float y = Screen.height / scale - 76;
            if (_status.Occupant != LobbyState.Nobody && _status.Occupant != TutorialProgress.TargetId)
            {
                string line = _status.Prisoners > 1 ? $"В клетке   ·   {_status.Prisoners} из {Chameleon.Cage.Prisoners.Capacity}" :
                    $"В клетке   ·   {_status.OccupantName}";
                _hints.Draw(x, 34, line, maxWidth: 350);
            }
            string text = Hint();
            if (text != null)
            {
                _hints.Draw(x, y+24, text);
                Color color = _status.State != PlayerCaptureState.Free || _status.Action == CaptureAction.Reveal ? Amber : Leaf;
                if (_status.Duration > 0)
                    BreathStyle.Meter(new Rect(x-102,y+58,204,6),1-_status.Remaining/_status.Duration,color);
            }
            GUI.matrix = matrix;
        }
    }
}
