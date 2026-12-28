using Chameleon.Camouflage;
using UnityEngine;

namespace Chameleon.Players
{
    [DefaultExecutionOrder(-10), DisallowMultipleComponent, RequireComponent(typeof(Camera), typeof(AudioListener))]
    public sealed class ChameleonOrbitCamera : MonoBehaviour
    {
        private static ChameleonOrbitCamera _instance;
        private static ChameleonController _localPlayer;
        private OrbitView _view;
        private ChameleonController _target;

        private uint _visit;
        private Vector2 _angles;
        internal float Aperture { get; private set; } = 1;
        internal bool InShelter => _target && _target.Capture && _target.Capture.Mask && _target.Capture.Mask.IsProp;
        public ChameleonController Target => _target;
        private Poacher.HunterView _hands;
        internal bool FirstPerson => _hands != null;
        public float Distance => FirstPerson ? 0 : _view.Distance;
        public float Yaw => _view.Yaw;
        public float Pitch => _view.Pitch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() { _instance = null; _localPlayer = null; }

        private void OnEnable()
        {
            if (_instance && _instance != this)
            {
                Debug.LogError("Only one active orbit camera and listener are allowed.", this);
                GetComponent<Camera>().enabled = false;
                GetComponent<AudioListener>().enabled = false;
                enabled = false;
                return;
            }
            _instance = this;
            if (_localPlayer) Bind(_localPlayer);
        }

        private void OnDisable()
        {
            if (_instance != this) return;
            Unbind(_target);
            _instance = null;
        }

        internal static void RegisterOwner(ChameleonController player)
        {
            if (!player || !player.IsSpawned || !player.IsClient || !player.IsOwner) return;
            _localPlayer = player;
            if (_instance) _instance.Bind(player);
        }

        internal static void ReleaseOwner(ChameleonController player)
        {
            if (_localPlayer == player) _localPlayer = null;
            if (_instance) _instance.Unbind(player);
        }

        public void Bind(ChameleonController owner)
        {
            if (!owner || !owner.IsSpawned || !owner.IsClient || !owner.IsOwner || _target == owner) return;
            if (_target) Unbind(_target);
            _target = owner;
            _view.Reset(owner.Config, owner.transform.eulerAngles.y);
            _target.SetMovementFrame(transform);
            if (owner.Hunter) _hands = new Poacher.HunterView(owner.Hunter);
            PlaceCamera();
        }

        public void Unbind(ChameleonController owner)
        {
            if (_target != owner) return;
            _hands?.Restore();
            _hands = null;
            if (!_target) return;
            _target.SetMovementFrame(null);
            _target = null;
            _visit = 0;
            Aperture = 1;
        }

        // Turn before the motor reads the camera for strafing and the server receives tool input.
        private void Update()
        {
            if (!FirstPerson || !_target || _target.LocalInput == null) return;
            Step(_target.LocalInput.Look * Chameleon.Core.MenuPreferences.Sensitivity, 0);
        }

        internal void DrawHands(Camera camera) => _hands?.Draw(camera);

        private void LateUpdate()
        {
            if (!_target || _target.LocalInput == null) return;
            if (FirstPerson) { PlaceCamera(); return; }
            Step(_target.LocalInput.Look * Chameleon.Core.MenuPreferences.Sensitivity, _target.LocalInput.Zoom);
        }

        public void Step(Vector2 look, float wheel)
        {
            if (!_target) return;
            if (InShelter)
            {
                var mask = _target.Capture.Mask;
                var visit = mask.Charge;
                if (_visit != visit.Version)
                {
                    _visit = visit.Version;
                    _angles = visit.View.Clamp(new Vector2(Yaw, 0));
                }
                bool looking = mask.State == CamoState.ObjectPeeking && _target.LocalInput.HoldEyesHeld;
                if (looking)
                {
                    _angles += new Vector2(look.x, -look.y) * _target.Config.LookSensitivity;
                    _angles = visit.View.Clamp(_angles);
                    mask.AimEyes(_angles);
                }
                // A delayed close acknowledgement must never reopen the view after button-up.
                float visible = Observation.Aperture(mask.Eyes, looking);
                Aperture = looking ? visible : Mathf.Min(Aperture, visible);
                if (mask.State == CamoState.EnteringObject)
                {
                    Aperture = 1 - Mathf.SmoothStep(0, 1, (float)(mask.Now - visit.StartedAt) / mask.Config.EnterSeconds);
                    PlaceCamera();
                    return;
                }
                if (Aperture <= 0 || (!looking && mask.State == CamoState.ObjectPeeking) || ChameleonInput.Suspended ||
                    !MaskTargetRegistry.TryResolve(visit.Target, out var item) ||
                    !visit.View.Clear(item, visit.Contact, mask.Config.NearClip)) Aperture = 0;
                transform.SetPositionAndRotation(visit.View.Center, Quaternion.Euler(_angles.y, _angles.x, 0));
                return;
            }
            _visit = 0;
            Aperture = Mathf.MoveTowards(Aperture, 1, _target.Config.CameraReturn * Time.deltaTime);
            _view.Advance(_target.Config, look, FirstPerson ? 0 : wheel);
            PlaceCamera();
        }

        private void PlaceCamera()
        {
            if (FirstPerson)
            {
                transform.SetPositionAndRotation(_target.transform.position + Vector3.up * _target.Config.PivotHeight,
                    Quaternion.Euler(Pitch, Yaw, 0));
                return;
            }
            var pose = _view.PoseAt(_target.transform.position, _target.Config);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    public struct OrbitView
    {
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Distance { get; private set; }

        public void Reset(ChameleonConfig config, float yaw)
        {
            Yaw = yaw;
            Pitch = Mathf.Clamp(config.StartPitch, config.MinPitch, config.MaxPitch);
            Distance = Mathf.Clamp(config.StartDistance, config.MinDistance, config.MaxDistance);
        }

        public void Advance(ChameleonConfig config, Vector2 look, float wheel)
        {
            Yaw = Mathf.Repeat(Yaw + look.x * config.LookSensitivity, 360f);
            Pitch = Mathf.Clamp(Pitch - look.y * config.LookSensitivity, config.MinPitch, config.MaxPitch);
            // Устройства отдают разные единицы дельты. Одно событие прокрутки — один шаг конфига.
            if (wheel != 0f)
                Distance = Mathf.Clamp(Distance - Mathf.Sign(wheel) * config.ZoomStep, config.MinDistance, config.MaxDistance);
        }

        public Pose PoseAt(Vector3 playerPosition, ChameleonConfig config)
        {
            var rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            var pivot = playerPosition + Vector3.up * config.PivotHeight;
            return new Pose(pivot + rotation * (Vector3.back * Distance), rotation);
        }
    }
}
