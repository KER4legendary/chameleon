using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.Players
{
    public sealed class ChameleonInput : IDisposable
    {
        private readonly InputActionMap _actions = new InputActionMap("Chameleon");
        private readonly InputAction _move, _sprint, _look, _zoom, _mask, _cancelMask, _holdEyes, _holdBreath;

        public Vector2 Move => _move.ReadValue<Vector2>();
        public bool Sprint => _sprint.IsPressed();
        public Vector2 Look => _look.ReadValue<Vector2>();
        public float Zoom => _zoom.ReadValue<float>();
        public bool MaskPressed => _mask.WasPressedThisFrame();
        public bool CancelMaskPressed => _cancelMask.WasPressedThisFrame();
        public bool HoldEyesHeld => _holdEyes.IsPressed();
        public bool BreathHeld => _holdBreath.IsPressed();

        public ChameleonInput()
        {
            _move = _actions.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _sprint = _actions.AddAction("Sprint", InputActionType.Button);
            _sprint.AddBinding("<Keyboard>/leftShift");
            _sprint.AddBinding("<Keyboard>/rightShift");
            _look = _actions.AddAction("Look", InputActionType.Value, "<Mouse>/delta");
            _zoom = _actions.AddAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y");
            _mask = _actions.AddAction("Mask", InputActionType.Button, "<Mouse>/leftButton");
            _cancelMask = _actions.AddAction("CancelMask", InputActionType.Button, "<Keyboard>/e");
            _holdEyes = _actions.AddAction("HoldEyes", InputActionType.Button, "<Mouse>/rightButton");
            _holdBreath = _actions.AddAction("HoldBreath", InputActionType.Button, "<Keyboard>/space");
        }

        public void Enable() => _actions.Enable();
        public void Dispose()
        {
            _actions.Disable();
            _actions.Dispose();
        }
    }
}
