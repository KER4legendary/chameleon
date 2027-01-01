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
        private float _place, _carry, _clearance = 1;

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
        internal const float GripSpacing = .16f;
        internal const float RimDistance = .54f;

        internal static Pose Grip(SwingPose swing, float aspect, float use, float carry, float bob)
        {
            float width = Mathf.Clamp(aspect / 1.45f, .52f, 1);
            var position = new Vector3(width * (.32f - .12f * swing.Hit + .035f * swing.Draw),
                -.30f + bob * .45f - .035f * carry - .042f * use,
                .68f + .135f * swing.Hit - .025f * swing.Draw + .035f * use);
            return new Pose(position, swing.GripRotation(carry, use));
        }

        // Gloves stay locked to the wood. Each sleeve follows its own wrist from below the frame.
        internal static void Sleeve(Vector3 grip, Quaternion rotation, int side, out Pose pose, out Vector3 stretch)
        {
            var elbow = new Vector3(.375f * side, -.435f, .255f);
            var wrist = grip + rotation * new Vector3(-side * .075f, -.066f, -.03f);
            var forearm = wrist - elbow;
            pose = new Pose(elbow, Quaternion.LookRotation(forearm, Vector3.up));
            stretch = new Vector3(1, 1, forearm.magnitude);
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
            _place = Mathf.Lerp(_place, _owner.Action == CaptureAction.Place ? 1 : 0, ease);
            _carry = Mathf.Lerp(_carry, _owner.Carrying ? 1 : 0, ease);
            var swing = _owner.SwingPose;
            var stride = player.Stride.Motion;
            float sway = .017f * Mathf.Sin(stride.Phase * 2 * Mathf.PI) * stride.Weight;
            float bounce = .046f * stride.Airborne - .058f * stride.Landing;
            float use = Mathf.Max(_place, player.Stride.ReachWeight);
            var pose = Grip(swing, camera.aspect, use, _carry, sway + bounce);
            Quaternion grip = pose.rotation;
            Vector3 right = pose.position;
            Vector3 left = right + grip * (Vector3.forward * GripSpacing);

            Sleeve(right, grip, 1, out var rightArm, out var rightScale);
            Sleeve(left, grip, -1, out var leftArm, out var leftScale);
            // Include the complete motion envelope at this pose, from the camera to the rim.
            // A central ray misses door frames and the side of the hoop at oblique angles.
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            Include(ref bounds, art.Sleeve.bounds, leftArm.position, leftArm.rotation, leftScale);
            Include(ref bounds, art.Sleeve.bounds, rightArm.position, rightArm.rotation, rightScale);
            Include(ref bounds, art.Glove.bounds, left, grip, Vector3.one);
            Include(ref bounds, art.HandNet.bounds, right, grip, Vector3.one);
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
            void Part(Mesh mesh, Vector3 point, Quaternion rotation, Vector3 size)
            {
                var t = camera.transform;
                var matrix = Matrix4x4.TRS(t.TransformPoint(point * _clearance), t.rotation * rotation,
                    size * _clearance);
                Graphics.RenderMesh(draw, mesh, 0, matrix);
            }
            Part(art.Sleeve, leftArm.position, leftArm.rotation, leftScale);
            Part(art.Sleeve, rightArm.position, rightArm.rotation, rightScale);
            Part(art.Glove, left, grip, Vector3.one);
            Part(art.HandNet, right, grip, Vector3.one);
        }

        private static void Include(ref Bounds bounds, Bounds mesh, Vector3 at, Quaternion rotation, Vector3 size)
        {
            Vector3 half = mesh.extents;
            for (int i = 0; i < 8; ++i)
            {
                var corner = new Vector3((i & 1) == 0 ? half.x : -half.x,
                    (i & 2) == 0 ? half.y : -half.y, (i & 4) == 0 ? half.z : -half.z);
                bounds.Encapsulate(at + rotation * Vector3.Scale(mesh.center + corner, size));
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
