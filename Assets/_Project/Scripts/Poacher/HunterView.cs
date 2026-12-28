using Chameleon.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleon.Poacher
{
    // Camera-local equipment only. Remote players see the original full body, bones and net.
    internal sealed class HunterView
    {
        private readonly PoacherController _owner;
        private readonly Renderer[] _body;
        private readonly ShadowCastingMode[] _shadows;
        private readonly Collider[] _walls = new Collider[16];
        private float _inspect, _place, _carry, _clearance = 1;

        internal HunterView(PoacherController owner)
        {
            _owner = owner;
            _body = owner.GetComponentsInChildren<Renderer>(true);
            _shadows = new ShadowCastingMode[_body.Length];
            for (int i = 0; i < _body.Length; i++)
            {
                _shadows[i] = _body[i].shadowCastingMode;
                _body[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        internal void Restore()
        {
            for (int i = 0; i < _body.Length; i++)
                if (_body[i]) _body[i].shadowCastingMode = _shadows[i];
        }

        internal const float MinimumDepth = .12f;
        internal const float GripSpacing = .24f;

        // Both models share one rigid grip frame. Local +Z is the shaft, +Y the hoop normal.
        internal static Pose Grip(SwingPose swing, float aspect, float use, float carry, float bob)
        {
            float width = Mathf.Clamp(aspect / 1.45f, .52f, 1);
            var position = new Vector3(width * (.265f - .075f * swing.Hit + .024f * swing.Draw),
                Mathf.Min(-.215f, -.242f + bob - .035f * carry - .042f * use),
                .525f + .146f * swing.Hit - .064f * swing.Draw + .035f * use);
            return new Pose(position, swing.GripRotation(carry, use));
        }

        internal void Draw(Camera camera)
        {
            if (!_owner || !_owner.IsSpawned) return;
            var player = _owner.Movement;
            var round = player.Capture.Match;
            if (!round || !round.Effects) return;
            var art = round.Effects;
            var cfg = _owner.Config;
            float ease = 1 - Mathf.Exp(-Time.deltaTime * cfg.PoseResponse);
            _inspect = Mathf.Lerp(_inspect, _owner.Action == CaptureAction.Inspect ? 1 : 0, ease);
            _place = Mathf.Lerp(_place, _owner.Action == CaptureAction.Place ? 1 : 0, ease);
            _carry = Mathf.Lerp(_carry, _owner.Carrying ? 1 : 0, ease);
            var swing = _owner.SwingPose;
            var stride = player.Stride.Motion;
            float sway = .017f * Mathf.Sin(stride.Phase * 2 * Mathf.PI) * stride.Weight;
            float bounce = .046f * stride.Airborne - .058f * stride.Landing;
            float use = Mathf.Max(_inspect, Mathf.Max(_place, player.Stride.ReachWeight));
            var pose = Grip(swing, camera.aspect, use, _carry, sway + bounce);
            Quaternion grip = pose.rotation;
            Vector3 right = pose.position;
            Vector3 left = right + grip * (Vector3.forward * GripSpacing);

            // Include the complete motion envelope at this pose, from the camera to the rim.
            // A central ray misses door frames and the side of the hoop at oblique angles.
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            Include(ref bounds, art.Glove.bounds, left, grip);
            Include(ref bounds, art.HandNet.bounds, right, grip);
            // The camera is inside the envelope. Smaller scales are wholly inside the tested box.
            // Pull in immediately, ease out only after there is room for the entire rig.
            float minimum = cfg.NearPlane / MinimumDepth;
            float scale = 1;
            while (!Clear(camera.transform, bounds, scale, cfg.HandClearance))
            {
                if (scale <= minimum) { _clearance = minimum; return; }
                scale = Mathf.Max(minimum, scale * .76f);
            }
            _clearance = Mathf.Min(scale, Mathf.Lerp(_clearance, scale, ease));
            var draw = new RenderParams(art.Paint) { camera = camera, shadowCastingMode = ShadowCastingMode.Off };
            void Hand(Mesh mesh, Vector3 point, Quaternion rotation)
            {
                var t = camera.transform;
                var matrix = Matrix4x4.TRS(t.TransformPoint(point * _clearance), t.rotation * rotation,
                    Vector3.one * _clearance);
                Graphics.RenderMesh(draw, mesh, 0, matrix);
            }
            Hand(art.Glove, left, grip);
            Hand(art.HandNet, right, grip);
        }

        private static void Include(ref Bounds bounds, Bounds mesh, Vector3 at, Quaternion rotation)
        {
            Vector3 half = mesh.extents;
            for (int i = 0; i < 8; ++i)
            {
                var corner = new Vector3((i & 1) == 0 ? half.x : -half.x,
                    (i & 2) == 0 ? half.y : -half.y, (i & 4) == 0 ? half.z : -half.z);
                bounds.Encapsulate(at + rotation * (mesh.center + corner));
            }
        }

        private bool Clear(Transform camera, Bounds bounds, float scale, float margin)
        {
            // Attached characters have no enabled movement capsule.
            foreach (var actor in _owner.Movement.Capture.Match.Actors.Players.Values)
            {
                if (!actor || !actor.Mask || !actor.Mask.IsClinging) continue;
                var point = camera.InverseTransformPoint(actor.Center);
                if (bounds.SqrDistance(point / scale) * scale * scale < .38f * .38f) return false;
            }
            int n = Physics.OverlapBoxNonAlloc(camera.TransformPoint(bounds.center * scale),
                bounds.extents * scale + Vector3.one * margin, _walls, camera.rotation, Physics.AllLayers,
                QueryTriggerInteraction.Ignore);
            if (n == _walls.Length) return false;
            for (int i = 0; i < n; i++)
                if (!_walls[i].transform.IsChildOf(_owner.transform)) return false;
            return true;
        }
    }
}
