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
            _left = new EyeAimPose(rig.EyeL, _leftForward, _leftUp);
            _right = new EyeAimPose(rig.EyeR, _rightForward, _rightUp);
        }
        private void OnEnable() { if (_morph) _morph.EyesHoldRequested += HoldThisFrame; }
        private void OnDisable()
        {
            if (_morph) _morph.EyesHoldRequested -= HoldThisFrame;
            _heldFrame = -1; _left?.Restore(); _right?.Restore();
        }
        private void HoldThisFrame() => _heldFrame = Time.frameCount;

        private void LateUpdate()
        {
            if (!_morph.IsSpawned || !_morph.IsClient)
            {
                _left.Restore(); _right.Restore(); return;
            }
            bool held = _heldFrame == Time.frameCount && _morph.IsOwner;
            Vector3? point = !held && LocalThreats.TryGetCurrent(transform.position, out var threat)
                ? threat.AimPoint.position : (Vector3?)null;
            _left.Step(point, _config, Time.deltaTime, held);
            _right.Step(point, _config, Time.deltaTime, held);
        }
    }
}
