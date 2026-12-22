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

        public LocomotionSnapshot Motion => _motion.Value;

        private void Awake() => _controller = GetComponent<ChameleonController>();

        internal void Publish(float measuredSpeed, bool running)
        {
            if (!IsSpawned || !IsOwner)
                return;
            var next = new LocomotionSnapshot
            {
                Position = transform.position,
                Yaw = transform.eulerAngles.y,
                PlanarSpeed = measuredSpeed,
                IsRunning = running
            };
            if (!_motion.Value.Equals(next))
                _motion.Value = next;
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
                Publish(0f, false);
            else if (!_motion.Value.Equals(default))
                transform.SetPositionAndRotation(Motion.Position, Quaternion.Euler(0f, Motion.Yaw, 0f));
        }

        private void Update()
        {
            if (!IsSpawned || IsOwner)
                return;
            var t = 1f - Mathf.Exp(-_controller.Config.RemoteSmoothing * Time.deltaTime);
            var motion = Motion;
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, motion.Position, t),
                Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, motion.Yaw, 0f), t));
        }
    }
}
