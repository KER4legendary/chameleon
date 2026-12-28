using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camp
{
    // One session per Camp scene. Only the server allocates starting positions.
    [DefaultExecutionOrder(200)]
    public sealed class CampDirector : MonoBehaviour
    {
        [SerializeField] private NetworkManager _manager;
        [SerializeField] private ChameleonOrbitCamera _view;
        [SerializeField] private Transform[] _starts;

        [SerializeField] private NetworkObject _poacherPrefab;
        [Header("Lobby camera and visual-only prefab children")]
        [SerializeField] private Transform _chameleonVisual, _poacherVisual;
        [SerializeField] private Vector3 _portraitPosition, _chameleonPosition, _poacherPosition;
        [SerializeField] private float _portraitPitch, _portraitFov, _chameleonYaw, _poacherYaw;
        private GameObject _portrait;
        private PortraitPose _lizardPose, _poacherPose;

        // Menu models contain only the visual hierarchy. Share the in-game breathing curve
        // without enabling input, physics or networking on the clones.
        private sealed class PortraitPose
        {
            private readonly Transform _chest, _head, _arm, _eyeL, _eyeR, _tongue, _tail;
            private readonly Quaternion _chestRest, _headRest, _armRest, _leftRest, _rightRest, _tongueRest, _tailRest;
            private readonly ChameleonConfig _config;
            private readonly bool _hunter;
            private CharacterPerformance _performance;

            public PortraitPose(Transform model, ChameleonConfig config, bool hunter)
            {
                _config = config;
                _hunter = hunter;
                var hip = model.Find("root/pelvis");
                _chest = hip.Find("spine/chest");
                _head = _chest.Find("neck/head");
                _arm = _chest.Find("arm_R_upper");
                _chestRest = _chest.localRotation;
                _headRest = _head.localRotation;
                _armRest = _arm.localRotation;
                if (hunter) return;
                _eyeL = _head.Find("eye_L");
                _eyeR = _head.Find("eye_R");
                _tongue = _head.Find("tongue");
                _tail = hip.Find("tail_01");
                _leftRest = _eyeL.localRotation;
                _rightRest = _eyeR.localRotation;
                _tongueRest = _tongue.localRotation;
                _tailRest = _tail.localRotation;
            }

            public void Advance(float time)
            {
                var pose = _performance.Step(_config, new MotionInput { Hunter = _hunter, Time = time },
                    Time.unscaledDeltaTime);
                float glance = Mathf.SmoothStep(0, 1, Mathf.Sin(time * 1.15f));
                _chest.localRotation = _chestRest * Quaternion.Euler(pose.Chest);
                _head.localRotation = _headRest * Quaternion.Euler(pose.Head) *
                    Quaternion.Euler(0, (_hunter ? 8 : -10) * glance, 3 * glance);
                _arm.localRotation = _armRest * Quaternion.Euler(pose.ArmR);
                if (_hunter) return;
                _eyeL.localRotation = _leftRest * Quaternion.Euler(6 * Mathf.Sin(time * 2), 14 * glance, 0);
                _eyeR.localRotation = _rightRest * Quaternion.Euler(5 * Mathf.Cos(time * 2), -8 * glance, 0);
                _tongue.localRotation = _tongueRest * Quaternion.Euler(6 * Mathf.Sin(time * 3), 0, 0);
                _tail.localRotation = _tailRest * Quaternion.Euler(0, 7 * Mathf.Sin(time * 2), 0);
            }
        }
        private float _gameFov;
        private GameNetworkUI _lobby;
        [SerializeField] private LobbySync _room;

        private readonly RaycastHit[] _obstructions = new RaycastHit[16];
        private Camera _camera;
        private int _gameLayers;
        private float _gameNear;
        private float _clearDistance;
        private ChameleonController _lastTarget;

        private void Awake()
        {
            _camera = _view.GetComponent<Camera>();
            _lobby = _manager.GetComponent<GameNetworkUI>();
            _gameFov = _camera.fieldOfView;
            _gameLayers = _camera.cullingMask;
            _gameNear = _camera.nearClipPlane;
        }

        private void Start()
        {
            // Clone only the skinned hierarchies. They carry no input, colliders or network objects.
            _portrait = new GameObject("Lobby models");
            _portrait.transform.SetParent(transform, false);
            var lizard = Instantiate(_chameleonVisual, _chameleonPosition, Quaternion.Euler(0, _chameleonYaw, 0), _portrait.transform);
            var hunter = Instantiate(_poacherVisual, _poacherPosition, Quaternion.Euler(0, _poacherYaw, 0), _portrait.transform);
            _lizardPose = new PortraitPose(lizard, _manager.NetworkConfig.PlayerPrefab.GetComponent<ChameleonController>().Config, false);
            _poacherPose = new PortraitPose(hunter, _poacherPrefab.GetComponent<ChameleonController>().Config, true);
        }

        private void OnEnable()
        {
            _room.Bind(_manager, _lobby.Room, _starts, _poacherPrefab, _chameleonPosition);
            _lobby.HostStarting += _room.Prepare;
        }

        private void OnDisable()
        {
            if (_lobby && _room) _lobby.HostStarting -= _room.Prepare;
            if (_room) _room.Unbind();
        }

        private void LateUpdate()
        {
            bool preview = !_view.Target && !_lobby.ShowMap;
            if (_portrait.activeSelf != preview) _portrait.SetActive(preview);
            _camera.orthographic = !preview && !_view.Target;
            _camera.fieldOfView = preview ? _portraitFov : _gameFov;
            bool hidden = _view.InShelter;
            _camera.cullingMask = hidden && (_view.Aperture <= 0 || ChameleonInput.Suspended) ? 0 : _gameLayers;
            _camera.nearClipPlane = _gameNear;
            if (_view.FirstPerson && _view.Target)
            {
                var config = (Poacher.PoacherConfig)_view.Target.Config;
                _camera.nearClipPlane = config.NearPlane;
                _camera.fieldOfView = config.FirstPersonFov;
                _lastTarget = null;
                _view.DrawHands(_camera);
            }
            else if (hidden && _view.Target.Capture.Mask.State != Camouflage.CamoState.EnteringObject)
            {
                var config = _view.Target.Capture.Mask.Config;
                _camera.fieldOfView = config.PeekFov;
                _camera.nearClipPlane = config.NearClip;
                _clearDistance = 0;
                _lastTarget = _view.Target;
            }
            else if (_view.Target)
                KeepPlayerVisible();
            else if (preview)
            {
                _lizardPose.Advance(Time.unscaledTime);
                _poacherPose.Advance(Time.unscaledTime + .8f);
                _view.transform.SetPositionAndRotation(_portraitPosition, Quaternion.Euler(_portraitPitch, 0, 0));
            }
            else
            {
                var frame = _lobby.Overview(_camera.aspect, out float size);
                _camera.orthographicSize = size;
                _view.transform.SetPositionAndRotation(frame.position, frame.rotation);
            }
        }

        // The orbit controller has already set the requested pose this frame.
        // Pull the camera forward when a wall, trunk or hillside blocks its near plane.
        private void KeepPlayerVisible()
        {
            var target = _view.Target;
            Vector3 pivot = target.transform.position + Vector3.up * target.Config.PivotHeight;
            var mask = target.Capture.Mask;
            if (mask && mask.IsClinging)
            {
                // A short lever in front of the wall lets the player aim the dropper by orbiting.
                _camera.nearClipPlane = mask.Config.NearClip;
                var cling = mask.Cling;
                pivot = cling.Point + cling.Normal * .4f;
            }
            Vector3 direction = -_view.transform.forward;
            float distance = _view.Distance;
            float halfHeight = _camera.nearClipPlane * Mathf.Tan(_camera.fieldOfView * Mathf.Deg2Rad * .5f);
            float radius = new Vector3(halfHeight * _camera.aspect, halfHeight, _camera.nearClipPlane).magnitude;
            int count = Physics.SphereCastNonAlloc(pivot, radius, direction, _obstructions, distance,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
            {
                var hit = _obstructions[i];
                if (hit.collider is CharacterController || hit.transform.IsChildOf(target.transform)) continue;
                distance = Mathf.Min(distance, hit.distance);
            }
            if (_lastTarget != target) _clearDistance = distance;
            _lastTarget = target;
            // Cut in immediately at a wall. Ease out once the path is clear.
            float recovery = 1f - Mathf.Exp(-target.Config.CameraReturn * Time.deltaTime);
            _clearDistance = Mathf.Min(distance, Mathf.Lerp(_clearDistance, distance, recovery));
            _view.transform.position = pivot + direction * _clearDistance;
        }
    }
}
