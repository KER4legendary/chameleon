using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.Players
{
    public sealed class ChameleonInput : IDisposable
    {
        private readonly InputActionMap _actions = new InputActionMap("Chameleon");
        private readonly InputAction _move, _sprint, _look, _zoom, _primary, _use, _holdEyes, _holdBreath, _cut, _jump, _drop;

        public static bool Suspended { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetFocus() => Suspended = false;

        public Vector2 Move => Suspended ? Vector2.zero : _move.ReadValue<Vector2>();
        public bool Sprint => !Suspended && _sprint.IsPressed();
        public Vector2 Look => Suspended ? Vector2.zero : _look.ReadValue<Vector2>();
        public float Zoom => Suspended ? 0f : _zoom.ReadValue<float>();
        public bool NetHeld => !Suspended && _primary.IsPressed();
        public bool TonguePressed => !Suspended && _primary.WasPressedThisFrame();
        public bool JumpPressed => !Suspended && _jump.WasPressedThisFrame();
        public bool FireHeld => !Suspended && _jump.IsPressed();
        public bool CutHeld => !Suspended && _cut.IsPressed();
        public bool InteractHeld => !Suspended && _use.IsPressed();
        public bool DropPressed => !Suspended && _drop.WasPressedThisFrame();
        public bool MaskPressed => !Suspended && _use.WasPressedThisFrame();
        public bool HoldEyesHeld => !Suspended && _holdEyes.IsPressed();
        public bool BreathHeld => !Suspended && _holdBreath.IsPressed();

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
            _primary = _actions.AddAction("TongueOrNet", InputActionType.Button, "<Mouse>/leftButton");
            _cut = _actions.AddAction("Cut", InputActionType.Button, "<Keyboard>/e");
            _holdEyes = _actions.AddAction("HoldEyes", InputActionType.Button, "<Mouse>/rightButton");
            _use = _actions.AddAction("MaskOrPlace", InputActionType.Button, "<Keyboard>/f");
            _drop = _actions.AddAction("Drop", InputActionType.Button, "<Keyboard>/q");
            _jump = _actions.AddAction("JumpOrFire", InputActionType.Button, "<Keyboard>/space");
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
