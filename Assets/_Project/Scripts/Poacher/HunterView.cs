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
            Vector3 left = new Vector3(-.29f + .115f * use, -.245f + .1f * use + sway, .41f + .19f * use);
            Vector3 right = new Vector3(.29f - .11f * swing.Hit, -.21f + .11f * swing.Draw - sway - .04f * _carry,
                .45f + .18f * swing.Hit - .045f * swing.Draw);
            left.y += bounce;
            right.y += bounce;
            Quaternion grip = Quaternion.Euler(16 - 17 * swing.Draw + 26 * swing.Hit + 8 * swing.Follow + 12 * _carry,
                13 - 16 * swing.Hit, -8 + 14 * swing.Draw);

            // Include the complete motion envelope at this pose, from the camera to the rim.
            // A central ray misses door frames and the side of the hoop at oblique angles.
            var bounds = new Bounds(Vector3.zero, Vector3.zero);
            Include(ref bounds, art.Glove.bounds, left, Quaternion.identity);
            Include(ref bounds, art.HandNet.bounds, right, grip);
            // Avoid slicing the sleeves on the near plane at wide aspect ratios.
            float minimum = Mathf.Max(.17f, cfg.NearPlane / .16f);
            float scale = 1;
            while (scale > minimum && !Clear(camera.transform, bounds, scale, cfg.HandClearance)) scale *= .74f;
            _clearance = Mathf.Min(scale, Mathf.Lerp(_clearance, scale, ease));
            if (_clearance <= minimum) return;
            var draw = new RenderParams(art.Paint) { camera = camera, shadowCastingMode = ShadowCastingMode.Off };
            void Hand(Mesh mesh, Vector3 point, Quaternion rotation)
            {
                var t = camera.transform;
                var matrix = Matrix4x4.TRS(t.TransformPoint(point * _clearance), t.rotation * rotation,
                    Vector3.one * _clearance);
                Graphics.RenderMesh(draw, mesh, 0, matrix);
            }
            Hand(art.Glove, left, Quaternion.identity);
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
