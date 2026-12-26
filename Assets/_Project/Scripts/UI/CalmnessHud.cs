using Chameleon.Camouflage;
using UnityEngine;

namespace Chameleon.UI
{
    // One passive, non-interactive IMGUI meter on the local player's view. No canvas or input map.
    [DisallowMultipleComponent, RequireComponent(typeof(ChameleonCalmness))]
    public sealed class CalmnessHud : MonoBehaviour
    {
        private const float Margin = 16f, Width = 206f, Height = 50f, Inset = 10f, TrackHeight = 8f;
        private ChameleonCalmness _meter;
        private GUIStyle _style;
        private int _percent = -1;
        private string _label;
        public bool ShouldDraw => isActiveAndEnabled && _meter && _meter.IsSpawned && _meter.IsClient && _meter.IsOwner && _meter.NetworkObject.IsPlayerObject;
        public int Percent => Mathf.RoundToInt(Mathf.Clamp01(_meter.Calmness) * 100f);

        private void Awake() => _meter = GetComponent<ChameleonCalmness>();
        public static Color FillColor(float value, CalmnessConfig cfg) => value < .5f
            ? Color.Lerp(cfg.NervousColor, cfg.MidColor, value * 2f)
            : Color.Lerp(cfg.MidColor, cfg.CalmColor, (value - .5f) * 2f);

        private void OnGUI()
        {
            if (!ShouldDraw || Event.current.type != EventType.Repaint) return;
            float width = Mathf.Min(Width, Screen.width - 2f * Margin);
            if (width <= 2f * Inset) return;
            var panel = new Rect(Screen.width - Margin - width, Margin, width, Height);
            var track = new Rect(panel.x + Inset, panel.yMax - Inset - TrackHeight, width - Inset * 2f, TrackHeight);
            float value = _meter.Calmness;
            Color previous = GUI.color;
            try
            {
                Draw(panel, new Color(.055f, .075f, .08f, .94f));
                Draw(track, new Color(.19f, .23f, .22f));
                var fill = track; fill.width *= Mathf.Clamp01(value);
                if (fill.width > 0f) Draw(fill, FillColor(value, _meter.Config));
                GUI.color = Color.white;
                _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 15, fontStyle = FontStyle.Bold };
                int percent = Percent;
                if (percent != _percent) { _percent = percent; _label = $"Спокойствие: {percent}%"; }
                GUI.Label(new Rect(track.x, panel.y + 2f, track.width, 27f), _label, _style);
            }
            finally { GUI.color = previous; }
        }
        private static void Draw(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
