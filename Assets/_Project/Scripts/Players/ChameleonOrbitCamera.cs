using UnityEngine;

namespace Chameleon.Players
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera), typeof(AudioListener))]
    public sealed class ChameleonOrbitCamera : MonoBehaviour
    {
        private static ChameleonOrbitCamera _instance;
        private static ChameleonController _localPlayer;
        private OrbitView _view;
        private ChameleonController _target;

        public ChameleonController Target => _target;
        public float Distance => _view.Distance;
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
            PlaceCamera();
        }

        public void Unbind(ChameleonController owner)
        {
            if (!_target || _target != owner) return;
            _target.SetMovementFrame(null);
            _target = null;
        }

        private void LateUpdate()
        {
            if (!_target || _target.LocalInput == null) return;
            Step(_target.LocalInput.Look * Chameleon.Core.MenuPreferences.Sensitivity, _target.LocalInput.Zoom);
        }

        public void Step(Vector2 look, float wheel)
        {
            if (!_target) return;
            _view.Advance(_target.Config, look, wheel);
            PlaceCamera();
        }

        private void PlaceCamera()
        {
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
