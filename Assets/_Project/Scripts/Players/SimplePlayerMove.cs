using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
    /// Прототипное движение недели 0: WASD, камера сверху-сзади.
    /// Двигается только владелец; удалённые копии лерпит OwnerNetTransform.
    [RequireComponent(typeof(CharacterController))]
    public sealed class SimplePlayerMove : NetworkBehaviour
    {
        [SerializeField] private float _speed = 5f;
        [SerializeField] private Vector3 _cameraOffset = new Vector3(0f, 8f, -7f);

        private CharacterController _controller;
        private Transform _camera;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
                return;

            if (_camera == null && Camera.main != null)
                _camera = Camera.main.transform;

            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude > 1f)
                input.Normalize();

            _controller.Move(input * (_speed * Time.deltaTime));
            if (!_controller.isGrounded)
                _controller.Move(Physics.gravity * (Time.deltaTime * 0.5f));

            if (_camera != null)
            {
                _camera.position = transform.position + _cameraOffset;
                _camera.LookAt(transform.position + Vector3.up * 1.5f);
            }
        }
    }
}
