using System;
using Chameleon.Players;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Chameleon.EditorTools
{
    public static class Week1InputCheck
    {
        public static void Run()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("This virtual-device check runs in batch mode only.");
            Week1Setup.ApplyController();
            SessionState.SetBool(Pending, true);
            SessionState.SetFloat(Pending + ".Deadline", (float)EditorApplication.timeSinceStartup + 60f);
            WatchPlayMode();
            EditorApplication.EnterPlaymode();
        }

        private const string Pending = "Chameleon.Week1.CheckInput";

        [InitializeOnLoadMethod]
        private static void WatchPlayMode()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            if (EditorApplication.timeSinceStartup > SessionState.GetFloat(Pending + ".Deadline", 0f))
            {
                SessionState.EraseBool(Pending);
                Debug.LogError("[Week 1] Timed out waiting for Play Mode.");
                EditorApplication.Exit(1);
                return;
            }
            if (!EditorApplication.isPlaying || Time.frameCount < 1) return;
            SessionState.EraseBool(Pending);
            EditorApplication.update -= Tick;
            VerifyAndExit();
        }
        private static void VerifyAndExit()
        {
            try { VerifyActions(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        internal static void VerifyActions()
        {
            var previous = InputSystem.settings.editorInputBehaviorInPlayMode;
            var previousBackground = InputSystem.settings.backgroundBehavior;
            bool suspended = ChameleonInput.Suspended;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                ChameleonInput.Suspended = false;
                using var input = new ChameleonInput();
                input.Enable();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.D, Key.LeftShift, Key.E));
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(6f, -3f), scroll = new Vector2(0f, 1f) }.WithButton(MouseButton.Left));
                InputSystem.Update();
                if (Vector2.Distance(input.Move, Vector2.one.normalized) > 0.01f || !input.Sprint ||
                    input.Look.x <= 0f || input.Look.y >= 0f || input.Zoom <= 0f || !input.MaskPressed || !input.CancelMaskPressed)
                    throw new InvalidOperationException($"Action check failed: {input.Move}, {input.Sprint}, {input.Look}, {input.Zoom}");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                if (!input.JumpPressed || input.BreathHeld)
                    throw new InvalidOperationException("Space must only request a jump.");
                foreach (var ctrl in new[] { Key.LeftCtrl, Key.RightCtrl })
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(ctrl));
                    InputSystem.Update();
                    if (!input.BreathHeld)
                        throw new InvalidOperationException($"{ctrl} must hold breath.");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    InputSystem.Update();
                    if (input.BreathHeld) throw new InvalidOperationException($"{ctrl} release did not resume breathing.");
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q, Key.F, Key.RightShift, Key.LeftCtrl));
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                InputSystem.Update();
                if (!input.PosePressed || !input.InteractHeld || !input.HoldEyesHeld || !input.Sprint ||
                    !input.BreathHeld || input.MaskHeld)
                    throw new InvalidOperationException("Q, F, RMB, right Shift and Ctrl must remain independent.");
                ChameleonInput.Suspended = true;
                if (input.BreathHeld || input.HoldEyesHeld || input.InteractHeld || input.Sprint || input.PosePressed)
                    throw new InvalidOperationException("Menu must suspend gameplay input.");
                ChameleonInput.Suspended = false;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                if (input.Move != Vector2.zero || input.Sprint || input.BreathHeld || input.HoldEyesHeld || input.InteractHeld)
                    throw new InvalidOperationException("Actions did not return to neutral.");
                Debug.Log("[Week 1] Movement, jump, breath, look, wheel, mask and release PASS.");
            }
            finally
            {
                ChameleonInput.Suspended = suspended;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = previous;
                InputSystem.settings.backgroundBehavior = previousBackground;
            }
        }
    }
}
