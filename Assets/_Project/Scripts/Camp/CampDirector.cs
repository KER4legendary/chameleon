using System.Collections.Generic;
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

        private readonly Dictionary<ulong, int> _assigned = new Dictionary<ulong, int>();
        private readonly RaycastHit[] _obstructions = new RaycastHit[16];
        private Camera _camera;
        private Pose _overview;

        private void Awake()
        {
            _camera = _view.GetComponent<Camera>();
            _overview = new Pose(_view.transform.position, _view.transform.rotation);
        }

        private void OnEnable()
        {
            _manager.ConnectionApprovalCallback = Approve;
            _manager.OnClientDisconnectCallback += Release;
            _manager.OnServerStopped += Clear;
        }

        private void OnDisable()
        {
            if (_manager)
            {
                _manager.OnClientDisconnectCallback -= Release;
                _manager.OnServerStopped -= Clear;
                _manager.ConnectionApprovalCallback = null;
            }
            _assigned.Clear();
        }

        private void Clear(bool wasHost) => _assigned.Clear();
        private void Release(ulong clientId) => _assigned.Remove(clientId);

        private void Approve(NetworkManager.ConnectionApprovalRequest request,
                             NetworkManager.ConnectionApprovalResponse response)
        {
            int index = 0;
            while (index < _starts.Length && _assigned.ContainsValue(index))
                index++;

            response.Pending = false;
            response.Approved = index < _starts.Length;
            response.CreatePlayerObject = response.Approved;
            if (!response.Approved)
            {
                response.Reason = "Все места в лагере заняты.";
                return;
            }

            _assigned[request.ClientNetworkId] = index;
            response.Position = _starts[index].position;
            response.Rotation = _starts[index].rotation;
        }

        private void LateUpdate()
        {
            if (_view.Target)
            {
                if (_camera.orthographic)
                    _camera.orthographic = false;
                KeepPlayerVisible();
                return;
            }
            if (_camera.orthographic) return;
            _camera.orthographic = true;
            _view.transform.SetPositionAndRotation(_overview.position, _overview.rotation);
        }

        // The orbit controller has already set the requested pose this frame.
        // Pull the camera forward when a wall, trunk or hillside blocks its near plane.
        private void KeepPlayerVisible()
        {
            var target = _view.Target;
            Vector3 pivot = target.transform.position + Vector3.up * target.Config.PivotHeight;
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
            _view.transform.position = pivot + direction * distance;
        }
    }
}
