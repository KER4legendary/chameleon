using UnityEngine;

namespace Chameleon.Camouflage
{
    /// <summary>One eye's rest pose and optical frame, independent of the other eye.</summary>
    public sealed class EyeAimPose
    {
        private readonly Transform _bone;
        private readonly Quaternion _rest, _frame, _inverseBasis;
        private readonly Vector3 _pivot;
        private readonly bool _headSpace;
        private Quaternion _applied;
        private Vector2 _angles;
        public Vector2 Angles => _angles;

        public EyeAimPose(Transform bone, Vector3 forward, Vector3 up, bool headSpace = false)
        {
            _bone = bone;
            _pivot = bone.localPosition;
            _rest = bone.localRotation;
            _headSpace = headSpace;
            var basis = Quaternion.LookRotation(forward, up);
            _inverseBasis = Quaternion.Inverse(basis);
            // The authored pupils point down and up respectively. Limit gaze in the shared
            // head frame, then undo the mesh's optical offset exactly once at the pivot.
            _frame = headSpace ? Quaternion.identity : _rest * basis;
            _applied = _frame * _inverseBasis;
        }

        public static bool ValidAxes(Vector3 forward, Vector3 up) =>
            forward.sqrMagnitude > Mathf.Epsilon && up.sqrMagnitude > Mathf.Epsilon &&
            Vector3.Cross(forward.normalized, up.normalized).sqrMagnitude > 0.0001f;

        public void Step(Vector3? worldTarget, EyeTrackingConfig config, float deltaTime, bool held, Vector2 offset = default)
        {
            if (!_bone) return;
            _bone.localPosition = _pivot;
            if (held) { _bone.localRotation = _applied; return; }
            Vector2 desired = Vector2.zero;
            if (worldTarget.HasValue)
            {
                // InverseTransformPoint includes parent scale (e.g. wobble squash/stretch).
                var localPoint = _bone.parent ? _bone.parent.InverseTransformPoint(worldTarget.Value) : worldTarget.Value;
                var dir = Quaternion.Inverse(_frame) * (localPoint - _pivot);
                // Behind the head, use one lateral direction for both pupils. Looking
                // straight back otherwise produces opposite yaw clamps at the midline.
                if (_headSpace && dir.z < 0) dir.x = localPoint.x;
                if (dir.sqrMagnitude > Mathf.Epsilon)
                {
                    float horizontal = new Vector2(dir.x, dir.z).magnitude;
                    float yaw = horizontal > Mathf.Epsilon ?
                        Mathf.Atan2(dir.x, _headSpace ? Mathf.Abs(dir.z) : dir.z) * Mathf.Rad2Deg : _angles.x;
                    float pitch = Mathf.Atan2(dir.y, horizontal) * Mathf.Rad2Deg;
                    desired = new Vector2(Mathf.Clamp(yaw, -config.MaxYawDegrees, config.MaxYawDegrees),
                        Mathf.Clamp(pitch, -config.MaxPitchDegrees, config.MaxPitchDegrees));
                }
            }
            desired.x = Mathf.Clamp(desired.x + offset.x, -config.MaxYawDegrees, config.MaxYawDegrees);
            desired.y = Mathf.Clamp(desired.y + offset.y, -config.MaxPitchDegrees, config.MaxPitchDegrees);
            _angles = Vector2.MoveTowards(_angles, desired, Mathf.Max(0f, deltaTime) * config.TurnDegreesPerSecond);
            Apply();
        }

        public void FreezeAt(Vector2 angles, EyeTrackingConfig config)
        {
            _angles = new Vector2(Mathf.Clamp(angles.x, -config.MaxYawDegrees, config.MaxYawDegrees),
                Mathf.Clamp(angles.y, -config.MaxPitchDegrees, config.MaxPitchDegrees));
            _bone.localPosition = _pivot;
            Apply();
        }

        private void Apply()
        {
            _applied = _frame * Quaternion.Euler(-_angles.y, _angles.x, 0) * _inverseBasis;
            _bone.localRotation = _applied;
        }

        public void Restore()
        {
            _angles = Vector2.zero;
            _applied = _frame * _inverseBasis;
            if (_bone) _bone.SetLocalPositionAndRotation(_pivot, _rest);
        }
    }
}
