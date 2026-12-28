using Chameleon.Core;
using Chameleon.Camouflage;
using Chameleon.Poacher;
using UnityEngine;

namespace Chameleon.Players
{
    // NetSwing owns the hunter's right elbow and net. Wobble owns the spine.
    // The animation never moves a NetworkObject or a CharacterController.
    [DefaultExecutionOrder(60), DisallowMultipleComponent, RequireComponent(typeof(ChameleonController))]
    public sealed class CharacterStride : MonoBehaviour
    {
        [SerializeField] private Transform _thighL, _shinL, _footL, _armL;
        [SerializeField] private Transform _thighR, _shinR, _footR, _armR;
        [SerializeField] private Transform _chest, _head, _elbowL, _elbowR;
        // Heel length, ankle height and toe length measured from the skinned mesh in bind pose.
        [SerializeField] private Vector3 _sole;
        [SerializeField] private Transform _visual;
        internal Transform Visual => _visual;
        private Vector3 _bindScale;
        private Quaternion _handRestL, _handRestR;
        private Vector3 _visualRest, _lastPosition, _transferFrom;
        private Quaternion _visualFacing, _lastRotation, _transferRotation;
        private PlayerCaptureState _previousState;
        private float _transfer = 1f;
        private ChameleonController _motor;
        private PlayerCapture _capture;
        private PoacherController _hunter;
        private NetSwing _net;
        private CharacterPerformance _motion;
        private Side _left, _right;
        private Transform _pelvis;
        private Vector3 _pelvisRest;
        private Quaternion _chestRest, _headRest;
        private float _soleHeight;
        private bool _posed, _pendingShot;
        private Transform _handL, _handR;
        private Vector3 _aim;
        private double _reachAt = double.NegativeInfinity, _photoAt = double.NegativeInfinity;
        internal float ReachWeight { get; private set; }

        internal void Gesture(bool photo, Vector3 aim, double start)
        {
            if (!photo) { _reachAt = start; return; }
            _aim = aim;
            _photoAt = start;
            _pendingShot = true;
        }
        public CharacterPerformance Motion => _motion;

        private sealed class Side
        {
            private readonly Transform _thigh, _shin, _foot, _arm, _elbow;
            private readonly Quaternion _hipRest, _kneeRest, _footRest, _armRest, _elbowRest;

            internal Side(Transform thigh, Transform shin, Transform foot, Transform arm, Transform elbow)
            {
                _thigh = thigh;
                _shin = shin;
                _foot = foot;
                _arm = arm;
                _elbow = elbow;
                _hipRest = thigh.localRotation;
                _kneeRest = shin.localRotation;
                _footRest = foot.localRotation;
                _armRest = arm.localRotation;
                if (elbow) _elbowRest = elbow.localRotation;
            }

            internal void Pose(float hip, float knee, float toe, Vector3 arm, float elbow)
            {
                _thigh.localRotation = _hipRest * Quaternion.Euler(hip, 0, 0);
                _shin.localRotation = _kneeRest * Quaternion.Euler(knee, 0, 0);
                _foot.localRotation = _footRest * Quaternion.Euler(toe - hip - knee, 0, 0);
                _arm.localRotation = _armRest * Quaternion.Euler(arm);
                if (_elbow) _elbow.localRotation = _elbowRest * Quaternion.Euler(elbow, 0, 0);
            }
        }

        private void Awake()
        {
            _visualRest = _visual.localPosition;
            _bindScale = _visual.localScale;
            _visualFacing = _visual.localRotation;
            _motor = GetComponent<ChameleonController>();
            _capture = GetComponent<PlayerCapture>();
            _hunter = GetComponent<PoacherController>();
            _net = GetComponent<NetSwing>();
            _handL = _elbowL.Find("arm_L_hand");
            _handR = _elbowR.Find("arm_R_hand");
            if (_handL && _handR) { _handRestL = _handL.localRotation; _handRestR = _handR.localRotation; }
            _pelvis = _thighL.parent;
            _pelvisRest = _pelvis.localPosition;
            _chestRest = _chest.localRotation;
            _headRest = _head.localRotation;
            _soleHeight = LowestContact();
            _left = new Side(_thighL, _shinL, _footL, _armL, _elbowL);
            _right = new Side(_thighR, _shinR, _footR, _armR, _net ? null : _elbowR);
        }

        private float LowestContact()
        {
            return Mathf.Min(Contact(_footL), Contact(_footR));
        }

        private float Contact(Transform foot)
        {
            var frame = _pelvis.parent;
            var heel = foot.TransformPoint(new Vector3(0, -_sole.y, -_sole.x));
            var toe = foot.TransformPoint(new Vector3(0, -_sole.y, _sole.z));
            return Mathf.Min(frame.InverseTransformPoint(heel).y, frame.InverseTransformPoint(toe).y);
        }

        private void LateUpdate()
        {
            if (!_motor.IsSpawned) { Restore(); return; }
            var mask = _capture ? _capture.Mask : null;
            var match = _capture ? _capture.Match : null;
            float camera = 0, flash = 0;
            ReachWeight = 0;
            if (match)
            {
                var config = match.Config;
                float age = (float)(match.Now - _photoAt);
                float sinceFlash = age - config.RaiseCamera;
                if (_pendingShot && sinceFlash >= 0)
                {
                    _pendingShot = false;
                    match.Shutter(_capture.Center);
                    // Even a delayed packet or a dropped frame must show the peak once.
                    _photoAt = match.Now - config.RaiseCamera;
                    age = config.RaiseCamera;
                    sinceFlash = 0;
                }
                if (_capture.IsFree && (!mask || !mask.Immobilized))
                {
                    float reachTime = Mathf.Clamp01((float)(match.Now - _reachAt) / config.ReachSeconds);
                    ReachWeight = Mathf.Sin(Mathf.PI * reachTime);
                    camera = Mathf.SmoothStep(0, 1, age / config.RaiseCamera) *
                        Mathf.SmoothStep(1, 0, (sinceFlash - config.FlashDuration) / config.LowerCamera);
                    if (sinceFlash >= 0) flash = Mathf.SmoothStep(1, 0, sinceFlash / config.FlashDuration);
                }
            }
            var motion = _motor.Motion;
            var input = new MotionInput
            {
                Hunter = _hunter,
                Speed = motion.PlanarSpeed,
                Vertical = motion.Vertical,
                Yaw = transform.eulerAngles.y,
                Time = (float)(_motor.NetworkManager.ServerTime.Time % 3600d) + (_motor.NetworkObjectId % 23) * .27f,
                Mask = mask ? mask.Blend : 0,
                HeldBreath = mask && mask.Pose.Breath,
                Capture = _capture ? _capture.State : PlayerCaptureState.Free,
                Action = _hunter ? _hunter.Action : CaptureAction.None,
                Reach = ReachWeight,
                Camera = camera,
                Carry = _hunter && _hunter.Carrying,
                Swing = _net ? _net.Pose : default
            };
            if (!_hunter && _capture) Transfer(input.Capture, Time.deltaTime);
            Apply(_motion.Step(_motor.Config, input, Time.deltaTime));
            if (_net && _hunter) _net.Align(_hunter, ReachWeight);
            if (camera > 0 && _handL && _handR && match && match.Effects)
            {
                Vector3 flat = Vector3.ProjectOnPlane(_aim, Vector3.up);
                if (flat.sqrMagnitude > .001f)
                    _visual.rotation = Quaternion.Slerp(_visual.rotation, Quaternion.LookRotation(flat), camera);
                var rotation = Quaternion.Slerp(_visual.rotation, Quaternion.LookRotation(_aim), camera);
                var grip = (_handL.position + _handR.position) * .5f;
                match.Effects.DrawCamera(grip, rotation, camera, flash);
            }
            _posed = true;
        }

        // Interpolate the mesh only. The physical anchor, input authority and spawn checks
        // change instantly. On late join the first observed state is already the correct pose.
        private void Transfer(PlayerCaptureState state, float dt)
        {
            var cfg = _motor.Config;
            _visual.localScale = _bindScale;
            if (_handL && _handR) { _handL.localRotation = _handRestL; _handR.localRotation = _handRestR; }
            _visual.localPosition = _visualRest;
            _visual.localRotation = _visualFacing;
            if (_posed && state != _previousState)
            {
                _transferFrom = _lastPosition;
                _transferRotation = _lastRotation;
                _transfer = 0;
            }
            if (_transfer < 1)
            {
                var destination = _visual.position;
                if (Vector3.Distance(destination, _transferFrom) > cfg.TransferLimit) _transfer = 1;
                _transfer = Mathf.Min(1, _transfer + dt / cfg.TransferSeconds);
                float t = Mathf.SmoothStep(0, 1, _transfer);
                float arc = state == PlayerCaptureState.Caught ? cfg.PickupArc : cfg.ReleaseArc;
                var point = Vector3.Lerp(_transferFrom, destination, t) + Vector3.up * (4 * arc * t * (1 - t));
                _visual.SetPositionAndRotation(point, Quaternion.Slerp(_transferRotation, _visual.rotation, t));
            }
            _previousState = state;
            _lastPosition = _visual.position;
            _lastRotation = _visual.rotation;
        }

        private void Apply(JointPose pose)
        {
            _chest.localRotation = _chestRest * Quaternion.Euler(pose.Chest);
            _head.localRotation = _headRest * Quaternion.Euler(pose.Head);
            _left.Pose(pose.HipL, pose.KneeL, pose.ToeL, pose.ArmL, pose.ElbowL);
            _right.Pose(pose.HipR, pose.KneeR, pose.ToeR, pose.ArmR, pose.ElbowR);
            _pelvis.localPosition = _pelvisRest;
            float plant = (_soleHeight - LowestContact()) * (1 - _motion.Airborne);
            _pelvis.localPosition += new Vector3(pose.Sway, plant + pose.Lift, 0);
        }

        internal void PlantPaws(ChameleonCamouflage mask) =>
            ClingRig.Apply(mask, _pelvis, _chest, _head, _handL, _handR, _footL, _footR);

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (!_posed) return;
            _posed = false;
            _motion = default;
            _transfer = 1;
            _visual.localScale = _bindScale;
            if (_handL && _handR) { _handL.localRotation = _handRestL; _handR.localRotation = _handRestR; }
            _visual.localPosition = _visualRest;
            _visual.localRotation = _visualFacing;
            Apply(default);
            _pelvis.localPosition = _pelvisRest;
        }
    }
}
