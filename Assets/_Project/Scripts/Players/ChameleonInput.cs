using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.Players
{
    public sealed class ChameleonInput : IDisposable
    {
        private readonly InputActionMap _actions = new InputActionMap("Chameleon");
        private readonly InputAction _move, _sprint, _look, _zoom, _mask, _cancelMask, _holdEyes, _holdBreath, _interact, _pose, _jump, _cling;

        public static bool Suspended { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFocus() => Suspended = false;

        public Vector2 Move => Suspended ? Vector2.zero : _move.ReadValue<Vector2>();
        public bool Sprint => !Suspended && _sprint.IsPressed();
        public Vector2 Look => Suspended ? Vector2.zero : _look.ReadValue<Vector2>();
        public float Zoom => Suspended ? 0f : _zoom.ReadValue<float>();
        public bool MaskHeld => !Suspended && _mask.IsPressed();
        public bool InteractHeld => !Suspended && _interact.IsPressed();
        public bool MaskPressed => !Suspended && _mask.WasPressedThisFrame();
        public bool ClingPressed => !Suspended && _cling.WasPressedThisFrame();
        public bool PosePressed => !Suspended && _pose.WasPressedThisFrame();
        public bool CancelMaskPressed => !Suspended && _cancelMask.WasPressedThisFrame();
        public bool HoldEyesHeld => !Suspended && _holdEyes.IsPressed();
        public bool JumpPressed => !Suspended && _jump.WasPressedThisFrame();
        public bool BreathHeld(bool sheltered) => !Suspended && (_holdBreath.IsPressed() || sheltered && _jump.IsPressed());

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
            _cling = _actions.AddAction("Cling", InputActionType.Button, "<Keyboard>/v");
            _pose = _actions.AddAction("Cling pose", InputActionType.Button, "<Keyboard>/q");
            _cancelMask = _actions.AddAction("CancelMask", InputActionType.Button, "<Keyboard>/e");
            _holdEyes = _actions.AddAction("HoldEyes", InputActionType.Button, "<Mouse>/rightButton");
            _interact = _actions.AddAction("Interact", InputActionType.Button, "<Keyboard>/f");
            _jump = _actions.AddAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _holdBreath = _actions.AddAction("HoldBreath", InputActionType.Button, "<Keyboard>/leftCtrl");
            _holdBreath.AddBinding("<Keyboard>/rightCtrl");
        }

        public void Enable() => _actions.Enable();
        public void Dispose()
        {
            _actions.Disable();
            _actions.Dispose();
        }
    }
}
