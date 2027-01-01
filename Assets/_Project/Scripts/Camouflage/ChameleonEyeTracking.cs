using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    [RequireComponent(typeof(ChameleonRig), typeof(ChameleonCamouflage))]
    public sealed class ChameleonEyeTracking : MonoBehaviour
    {
        [SerializeField] private EyeTrackingConfig _config;
        [Header("Optical axes in each eye bone's local coordinates")]
        [SerializeField] private Vector3 _leftForward = Vector3.forward, _leftUp = Vector3.up;
        [SerializeField] private Vector3 _rightForward = Vector3.forward, _rightUp = Vector3.up;
        private ChameleonCamouflage _morph;
        private EyeAimPose _left, _right;
        private ChameleonController _motion;
        private Transform _tongue, _eyeL, _eyeR;
        private Vector3 _leftScale, _rightScale, _leftCenter, _rightCenter;
        private float _closed;
        private Quaternion _tongueRest;
        private Vector3 _previous;
        private Vector2 _angle, _velocity;
        private float _phase;
        private int _heldFrame = -1;
        public Vector2 LeftAngles => _left?.Angles ?? Vector2.zero;
        public Vector2 RightAngles => _right?.Angles ?? Vector2.zero;
        public EyeTrackingConfig Config => _config;

        private void Awake()
        {
            _morph = GetComponent<ChameleonCamouflage>();
            var rig = GetComponent<ChameleonRig>();
            if (!_config || !rig.EyeL || !rig.EyeR || rig.EyeL == rig.EyeR ||
                !EyeAimPose.ValidAxes(_leftForward, _leftUp) || !EyeAimPose.ValidAxes(_rightForward, _rightUp))
            {
                Debug.LogError("Eyes need two distinct pivots, a config and non-collinear optical axes.", this);
                enabled = false; return;
            }
            _motion = GetComponent<ChameleonController>();
            _eyeL = rig.EyeL;
            _eyeR = rig.EyeR;
            _leftScale = _eyeL.localScale;
            _rightScale = _eyeR.localScale;
            _leftCenter = _eyeL.localPosition;
            _rightCenter = _eyeR.localPosition;
            _tongue = rig.Tongue;
            if (_tongue) _tongueRest = _tongue.localRotation;
            _left = new EyeAimPose(rig.EyeL, _leftForward, _leftUp);
            _right = new EyeAimPose(rig.EyeR, _rightForward, _rightUp);
        }
        private void OnEnable() { if (_morph) _morph.EyesHoldRequested += HoldThisFrame; }
        private void OnDisable()
        {
            if (_morph) _morph.EyesHoldRequested -= HoldThisFrame;
            _heldFrame = -1; _left?.Restore(); _right?.Restore(); ResetTongue(); CloseEyes(0);
        }
        private void HoldThisFrame() => _heldFrame = Time.frameCount;

        private void CloseEyes(float amount)
        {
            if (amount == _closed || !_eyeL || !_eyeR) return;
            _closed = amount;
            // Retract along the two socket axes, independent of the last gaze rotation.
            // Flattening the eyeballs in their own rotating frames leaves discs sticking out.
            var inset = _config.ClosedEyeInset * amount;
            float scale = Mathf.Lerp(1, _config.ClosedEyeScale, amount);
            _eyeL.localPosition = _leftCenter + new Vector3(inset.x, -inset.y, -inset.z);
            _eyeR.localPosition = _rightCenter - inset;
            _eyeL.localScale = _leftScale * scale;
            _eyeR.localScale = _rightScale * scale;
        }

        private void LateUpdate()
        {
            if (!_morph.IsSpawned || !_morph.IsClient)
            {
                _left.Restore(); _right.Restore(); ResetTongue(); CloseEyes(0); return;
            }
            if (_morph.IsOwner && _morph.NetworkObject.IsPlayerObject)
                _morph.PublishPose(_heldFrame == Time.frameCount, _motion && _motion.HoldingBreath,
                    _left.Angles, _right.Angles);
            var posture = _morph.Pose;
            float closed = _morph.IsClinging ? _morph.Cling.Weight(_morph.Now, _morph.Config) : 0;
            CloseEyes(closed);
            bool held = posture.Locked || closed > 0;
            if (posture.Locked && !_morph.IsOwner)
            {
                _left.FreezeAt(posture.Left, _config);
                _right.FreezeAt(posture.Right, _config);
            }
            Vector3? point = !held && LocalThreats.TryGetCurrent(transform.position, out var threat)
                ? threat.Position : (Vector3?)null;
            float speed = _motion ? _motion.Motion.PlanarSpeed : 0f;
            float amount = _motion ? Mathf.Clamp01(speed / _motion.Config.RunSpeed) : 0;
            _phase = Mathf.Repeat(_phase + speed * Time.deltaTime * _config.EyeCycles, 2 * Mathf.PI);
            float bob = amount * _config.BobDegrees;
            _left.Step(point, _config, Time.deltaTime, held, bob * new Vector2(Mathf.Sin(_phase), Mathf.Cos(_phase)));
            _right.Step(point, _config, Time.deltaTime, held, bob * new Vector2(Mathf.Cos(_phase), -Mathf.Sin(_phase)));
            if (!_tongue || Time.deltaTime <= 0) return;
            Vector3 current = transform.forward * speed;
            Vector3 acceleration = transform.InverseTransformDirection((current - _previous) / Time.deltaTime);
            _previous = current;
            Vector2 force = new Vector2(acceleration.z, -acceleration.x) * _config.TongueInertia;
            force.x += Mathf.Sin(2 * _phase) * bob;
            Vector2 target = Vector2.ClampMagnitude(force, _config.TongueDegrees);
            // Integrate in small steps to keep the spring stable on a long frame.
            float dt = Mathf.Min(.1f, Time.deltaTime);
            int steps = Mathf.CeilToInt(dt * 120);
            dt /= steps;
            float k = _config.TongueSpring * _config.TongueSpring;
            for (int i = 0; i < steps; i++)
            {
                _velocity += ((target - _angle) * k - _velocity * _config.TongueDrag) * dt;
                _angle = Vector2.ClampMagnitude(_angle + _velocity * dt, _config.TongueDegrees);
            }
            _tongue.localRotation = _tongueRest * Quaternion.Euler(_angle.x, _angle.y, 0);
        }

        private void ResetTongue()
        {
            _angle = _velocity = Vector2.zero;
            _previous = Vector3.zero;
            if (_tongue) _tongue.localRotation = _tongueRest;
        }
    }
}
