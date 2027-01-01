using Chameleon.Camouflage;
using Chameleon.Core;
using UnityEngine;

namespace Chameleon.UI
{
    [DisallowMultipleComponent, RequireComponent(typeof(ChameleonCalmness))]
    public sealed class CalmnessHud : MonoBehaviour
    {
        private readonly HintPainter _hints = new();
        private ChameleonCalmness _meter;
        private int _percent = -1;
        private string _label;
        public bool ShouldDraw => isActiveAndEnabled && _meter && _meter.IsSpawned && _meter.IsClient && _meter.IsOwner && _meter.NetworkObject.IsPlayerObject;
        public int Percent => Mathf.RoundToInt(Mathf.Clamp01(_meter.Calmness) * 100f);

        private void Awake() => _meter = GetComponent<ChameleonCalmness>();
        public static Color FillColor(float value, CalmnessConfig cfg) => value < .5f
            ? Color.Lerp(cfg.NervousColor, cfg.MidColor, value * 2f)
            : Color.Lerp(cfg.MidColor, cfg.CalmColor, (value - .5f) * 2f);

        internal static Rect Panel(float width) => new Rect(width - 286, 21, 264, 52);
        internal static Rect Track(Rect panel) => new Rect(panel.x + 32, panel.y + 33, 216, 8);

        private void OnGUI()
        {
            if (!ShouldDraw || Players.ChameleonInput.Suspended || Event.current.type != EventType.Repaint) return;
            float scale = BreathStyle.HudScale(Screen.width, Screen.height, MenuPreferences.HudSize);
            if (scale <= 0) return;
            var matrix = GUI.matrix;
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
                var panel = Panel(Screen.width / scale);
                using var sheet = new HintPainter.Page(panel, 0, 27);
                float value = _meter.Calmness;
                int percent = Percent;
                if (percent != _percent) { _percent = percent; _label = $"{percent}%"; }
                _hints.Text(new Rect(panel.x + 32, panel.y + 4, 154, 26), "Спокойствие", 15, HintPainter.Ink);
                _hints.Text(new Rect(panel.x + 190, panel.y + 4, 58, 26), _label, 15,
                    value < .25f ? HintPainter.Red : HintPainter.Navy, TextAnchor.MiddleRight);
                HintPainter.Meter(Track(panel), value, FillColor(value, _meter.Config));
            }
            finally { GUI.matrix = matrix; }
        }
    }
}
