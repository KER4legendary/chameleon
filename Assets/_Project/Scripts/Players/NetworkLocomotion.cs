using Chameleon.Core;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
    [DisallowMultipleComponent]
    public sealed class NetworkLocomotion : NetworkBehaviour
    {
        private readonly NetworkVariable<LocomotionSnapshot> _motion = new NetworkVariable<LocomotionSnapshot>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private ChameleonController _controller;

        private PlayerCapture _capture;
        internal bool CurrentVersion => !_capture || _capture.ReleaseVersion == _motion.Value.ReleaseVersion;
        private uint Visit => _capture && _capture.Mask ? _capture.Mask.Attachment.Version : 0;
        private bool CanMove => (!_capture || _capture.IsFree && (!_capture.Mask || !_capture.Mask.Immobilized)) &&
            CurrentVersion && Visit == _motion.Value.VisitVersion;
        public LocomotionSnapshot Motion => CanMove && (!_capture || !_capture.RoundOver) ? _motion.Value : default;

        private void Awake()
        {
            _controller = GetComponent<ChameleonController>();
            _capture = GetComponent<PlayerCapture>();
        }

        internal void Publish(float measuredSpeed, bool running, VerticalPhase vertical = VerticalPhase.Grounded)
        {
            if (!IsSpawned || !IsOwner)
                return;
            var next = new LocomotionSnapshot
            {
                VisitVersion = Visit,
                Position = transform.position,
                Yaw = transform.eulerAngles.y,
                Pitch = _controller.AimPitch,
                ReleaseVersion = _capture ? _capture.ReleaseVersion : 0,
                PlanarSpeed = measuredSpeed,
                IsRunning = running,
                Vertical = vertical
            };
            if (!_motion.Value.Equals(next))
                _motion.Value = next;
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
                Publish(0f, false);
            else if (CanMove && !_motion.Value.Equals(default))
                transform.SetPositionAndRotation(_motion.Value.Position, Quaternion.Euler(0f, _motion.Value.Yaw, 0f));
        }

        private void Update()
        {
            if (!IsSpawned || IsOwner || !CanMove || (_capture && _capture.RoundOver) || _motion.Value.Equals(default))
                return;
            var t = 1f - Mathf.Exp(-_controller.Config.RemoteSmoothing * Time.deltaTime);
            var motion = Motion;
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, motion.Position, t),
                Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, motion.Yaw, 0f), t));
        }
    }
}
