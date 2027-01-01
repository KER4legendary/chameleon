using UnityEngine;

namespace Chameleon.UI
{
    // One asset shared by the lightweight loading scene and the playable camp.
    [CreateAssetMenu(menuName = "Chameleon/Menu art")]
    public sealed class MenuArt : ScriptableObject
    {
        public Texture2D Dusk, BreathGame, Canopy, GameTitle, Friends, Tutorial, Settings, Exit, Location;
        public AudioClip Click;
        [Header("Presentation (seconds)")]
        [Min(.1f)] public float IntroSeconds = 1.85f;
        [Min(.05f)] public float FadeIn = .48f;
        [Min(.05f)] public float FadeOut = .57f;
        [Min(8)] public float FlightSeconds = 48f;
        [Header("Camp overview")]
        public Vector3 NearFocus = new Vector3(0, 2, 19);
        public Vector3 FarFocus = new Vector3(0, 2, 3);
        [Min(1)] public float NearSize = 12.5f;
        [Min(1)] public float FarSize = 34f;

        public bool Complete => Click && Dusk && BreathGame && Canopy && GameTitle && Friends && Tutorial && Settings && Exit && Location;

        internal void DrawIntro(float elapsed, float opacity)
        {
            if (opacity <= 0f) return;
            Color previous = GUI.color;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / FadeIn);
            GUI.color = new Color(1, 1, 1, opacity);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Dusk);
            float width = Mathf.Min(Screen.width * .59f, Screen.height * .33f) * Mathf.Lerp(.91f, 1f, t);
            float height = width * .75f;
            GUI.color = new Color(1, 1, 1, opacity * t);
            GUI.DrawTexture(new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height), BreathGame);
            GUI.color = previous;
        }

        // Orthographic dolly from the clearing to the trails and pond. Leave room on the
        // left for the title and limit wide views to the authored terrain.
        public Pose Overview(float seconds, float aspect, out float size)
        {
            float t = .5f - .5f * Mathf.Cos(2f * Mathf.PI * seconds / FlightSeconds);
            float yaw = Mathf.Lerp(24, -8, t);
            float pitch = Mathf.Lerp(35, 44, t);
            var tilt = Quaternion.Euler(pitch, yaw, 0);
            float span = Mathf.Max(.5f, aspect);
            var focus = Vector3.Lerp(NearFocus, FarFocus, t);
            float shift = Mathf.Lerp(.17f, .04f, t);
            // Project the outermost viewport rays onto the ground. The terrain extends
            // 72 m either side of the origin. Allow for the pivot's height and relief.
            float halfWidth = span * (1f + 2f * shift);
            float halfDepth = 1f / Mathf.Sin(pitch * Mathf.Deg2Rad);
            float x = Mathf.Cos(yaw * Mathf.Deg2Rad);
            float z = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad));
            float boundX = (68f - Mathf.Abs(focus.x)) / (halfWidth * x + halfDepth * z);
            float boundZ = (67f - Mathf.Abs(focus.z)) / (halfWidth * z + halfDepth * x);
            size = Mathf.Min(Mathf.Lerp(NearSize, FarSize, t), Mathf.Min(boundX, boundZ));
            float offset = shift * 2f * size * span;
            var position = focus - tilt * new Vector3(offset, 0, Mathf.Lerp(93f, 103f, t));
            return new Pose(position, tilt);
        }
    }
}
