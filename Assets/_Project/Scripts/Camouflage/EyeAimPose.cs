using UnityEngine;

namespace Chameleon.Camouflage
{
    /// <summary>One eye's rest pose and optical frame, independent of the other eye.</summary>
    public sealed class EyeAimPose
    {
        private readonly Transform _bone;
        private readonly Quaternion _rest, _basis;
        private Quaternion _applied;
        private Vector2 _angles;
        public Vector2 Angles => _angles;

        public EyeAimPose(Transform bone, Vector3 forward, Vector3 up)
        {
            _bone = bone;
            _rest = _applied = bone.localRotation;
            _basis = Quaternion.LookRotation(forward, up);
        }

        public static bool ValidAxes(Vector3 forward, Vector3 up) =>
            forward.sqrMagnitude > Mathf.Epsilon && up.sqrMagnitude > Mathf.Epsilon &&
            Vector3.Cross(forward.normalized, up.normalized).sqrMagnitude > 0.0001f;

        public void Step(Vector3? worldTarget, EyeTrackingConfig config, float deltaTime, bool held, Vector2 offset = default)
        {
            if (!_bone) return;
            if (held) { _bone.localRotation = _applied; return; }
            Vector2 desired = Vector2.zero;
            if (worldTarget.HasValue)
            {
                // InverseTransformPoint includes parent scale (e.g. wobble squash/stretch).
                var localPoint = _bone.parent ? _bone.parent.InverseTransformPoint(worldTarget.Value) : worldTarget.Value;
                var dir = Quaternion.Inverse(_rest * _basis) * (localPoint - _bone.localPosition);
                if (dir.sqrMagnitude > Mathf.Epsilon)
                {
                    float horizontal = new Vector2(dir.x, dir.z).magnitude;
                    float yaw = horizontal > Mathf.Epsilon ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : _angles.x;
                    float pitch = Mathf.Atan2(dir.y, horizontal) * Mathf.Rad2Deg;
                    desired = new Vector2(Mathf.Clamp(yaw, -config.MaxYawDegrees, config.MaxYawDegrees),
                        Mathf.Clamp(pitch, -config.MaxPitchDegrees, config.MaxPitchDegrees));
                }
            }
            desired.x = Mathf.Clamp(desired.x + offset.x, -config.MaxYawDegrees, config.MaxYawDegrees);
            desired.y = Mathf.Clamp(desired.y + offset.y, -config.MaxPitchDegrees, config.MaxPitchDegrees);
            _angles = Vector2.MoveTowards(_angles, desired, Mathf.Max(0f, deltaTime) * config.TurnDegreesPerSecond);
            _applied = _angles == Vector2.zero ? _rest :
                _rest * _basis * Quaternion.Euler(-_angles.y, _angles.x, 0f) * Quaternion.Inverse(_basis);
            _bone.localRotation = _applied;
        }

        public void FreezeAt(Vector2 angles, EyeTrackingConfig config)
        {
            _angles = new Vector2(Mathf.Clamp(angles.x, -config.MaxYawDegrees, config.MaxYawDegrees),
                Mathf.Clamp(angles.y, -config.MaxPitchDegrees, config.MaxPitchDegrees));
            _applied = _rest * _basis * Quaternion.Euler(-_angles.y, _angles.x, 0) * Quaternion.Inverse(_basis);
            _bone.localRotation = _applied;
        }

        public void Restore()
        {
            _angles = Vector2.zero;
            _applied = _rest;
            if (_bone) _bone.localRotation = _rest;
        }
    }
}
