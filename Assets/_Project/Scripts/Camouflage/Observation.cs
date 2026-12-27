using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // One world-space solution shared by the host, external meshes and the first-person camera.
    public struct Observation
    {
        public Vector3 Center, Axis;
        public float Radius, Spacing, Extension, Facing, Turn;
        public PeekStyle Style;

        public Vector2 Clamp(Vector2 angles) => new Vector2(
            Mathf.Repeat(Facing + Mathf.Clamp(Mathf.DeltaAngle(Facing, angles.x), -Turn, Turn), 360),
            Mathf.Clamp(angles.y, -67, 63));

        public static float Aperture(float eyes, bool looking) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(looking ? .44f : .76f, 1, eyes));

        internal static bool Select(MaskTarget item, PropBook book, ref DisguiseCharge visit, float near)
        {
            var sockets = book.Rules[item.RuleIndex].Sockets;
            var frame = item.transform;
            float best = float.MaxValue;
            var points = item.SocketPositions(sockets);
            for (int i = 0; i < points.Length; i++)
            {
                var socket = sockets[i];
                float scale = Mathf.Abs(frame.lossyScale.x);
                float r = Mathf.Clamp(socket.Radius * scale, .028f, .135f);
                Vector3 axis = frame.TransformDirection(socket.Direction.normalized);
                Vector3 surface = frame.TransformPoint(points[i]);
                Vector3 center = surface + axis * r;
                if (center.y > frame.position.y + socket.HeightLimit || center.y < frame.position.y + r ||
                    WaterZone.Submerged(center)) continue;
                Vector3 horizontal = Vector3.ProjectOnPlane(axis, Vector3.up);
                if (horizontal.sqrMagnitude < .35f) horizontal = visit.Entry - center;
                float distance = (center - visit.Contact).sqrMagnitude;
                float spacing = Mathf.Max(2*r, socket.Spacing * scale);
                if (distance >= best || !Clear(item, visit.Contact, center, r, spacing, near)) continue;
                visit.View = new Observation
                {
                    Center = center, Axis = axis, Radius = r, Spacing = spacing, Extension = socket.Extension * scale,
                    Style = socket.Style, Facing = Mathf.Atan2(horizontal.x, horizontal.z) * Mathf.Rad2Deg,
                    Turn = socket.Turn
                };
                best = distance;
            }
            return best < float.MaxValue;
        }

        internal bool Clear(MaskTarget item, Vector3 from, float near) =>
            Clear(item, from, Center, Radius, Spacing, near);

        // Queries run serially on Unity's main thread. A saturated buffer fails closed.
        private static readonly Collider[] Around = new Collider[32];
        private static readonly RaycastHit[] Between = new RaycastHit[32];

        private static bool Clear(MaskTarget item, Vector3 from, Vector3 to, float radius, float spacing, float near)
        {
            // Cover the swept pair at every yaw without treating the floor under a small prop as a wall.
            float half = Mathf.Max(radius * 1.08f + spacing * .5f, near * 2.4f);
            var extent = new Vector3(half, Mathf.Max(radius * 1.1f, near * 1.35f), half);
            int n = Physics.OverlapBoxNonAlloc(to, extent, Around, Quaternion.identity, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            if (n == Around.Length) return false;
            for (int i = 0; i < n; ++i)
                if (!(Around[i] is CharacterController) && !Around[i].transform.IsChildOf(item.transform)) return false;
            Vector3 delta = to - from;
            n = Physics.RaycastNonAlloc(from, delta, Between, delta.magnitude, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            if (n == Between.Length) return false;
            for (int i = 0; i < n; ++i)
                if (!(Between[i].collider is CharacterController) && !Between[i].transform.IsChildOf(item.transform)) return false;
            return true;
        }
    }

    internal sealed class WatchEyes
    {
        private Quaternion _gaze;
        private uint _visit;
        internal void Draw(ChameleonCamouflage mask)
        {
            float amount = Mathf.SmoothStep(0, 1, mask.Eyes);
            if (amount <= 0 || !mask.IsClient || mask.IsOwner && !mask.Actor.IsBot) return;
            var actor = mask.Actor;
            var effects = actor.Match.Effects;
            var cfg = mask.Config;
            var charge = mask.Charge;
            Observation view = charge.View;
            var angles = view.Clamp(mask.Look);
            float time = (float)(mask.Now - charge.StartedAt);
            float lift = view.Style == PeekStyle.Foliage ? amount*amount :
                view.Style == PeekStyle.Low ? Mathf.Sqrt(amount) : amount;
            Vector3 position = view.Center - view.Axis * ((1-lift) * view.Extension);
            var target = Quaternion.Euler(angles.y, angles.x, 0);
            if (_visit != charge.Version) { _visit = charge.Version; _gaze = target; }
            _gaze = Quaternion.Slerp(_gaze, target, 1-Mathf.Exp(-cfg.EyeResponse * Time.deltaTime));
            var hunter = actor.Match.Actors.Hunter;
            float alert = hunter ? Mathf.Clamp01(1 - Vector3.Distance(position, hunter.Position) / cfg.AlertRadius) : 0;
            float nervous = mask.Pose.Breath ? 0 : 1 - mask.Calmness;
            float blink = Mathf.Repeat(time, cfg.BlinkPeriod);
            float shut = blink < cfg.BlinkDuration && charge.Mode == CamoState.ObjectPeeking
                ? Mathf.Sin(Mathf.PI * blink / cfg.BlinkDuration) : 0;
            float lid = (1 - shut) * amount * (60 + 15 * alert);
            float radius = view.Radius * amount;
            for (int side = -1; side <= 1; side += 2)
            {
                float phase = time * (2 + 5*nervous) + side;
                float motion = cfg.GlanceDegrees * (.55f + nervous) * Mathf.Sin(phase);
                Vector3 point = position + _gaze * Vector3.right * (side * view.Spacing * .5f) +
                    Vector3.up * (radius * .051f * Mathf.Cos(phase));
                var iris = _gaze * Quaternion.Euler(motion, -side*(2 + alert*6), 0);
                effects.DrawEye(cfg.EyeShell, point, _gaze, radius);
                if (shut < .65f) effects.DrawEye(cfg.EyePupil, point, iris, radius * (1-.055f*alert));
                effects.DrawEye(cfg.EyeLid, point, _gaze * Quaternion.Euler(-lid, 0, 0), radius);
                effects.DrawEye(cfg.EyeLid, point, _gaze * Quaternion.Euler(180+lid, 0, 0), radius);
            }
        }
    }
}
