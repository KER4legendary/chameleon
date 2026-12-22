using System;
using Chameleon.Players;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Chameleon.EditorTools
{
    internal static class Week1CameraPlayCheck
    {
        private const string Key = "Chameleon.Week1.CameraTest";
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the local host camera check in batch mode.");
            Week1CameraSetup.Apply();
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            SessionState.SetInt(Key, 1);
            SessionState.SetFloat(Key + ".Deadline", (float)EditorApplication.timeSinceStartup + 60f);
            RegisterCheck();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void RegisterCheck()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            var step = SessionState.GetInt(Key, 0);
            if (step == 0) return;
            try
            {
                if (EditorApplication.timeSinceStartup > SessionState.GetFloat(Key + ".Deadline", 0f))
                    throw new TimeoutException("Timed out in camera test step " + step);
                if (!EditorApplication.isPlaying || Time.frameCount < 1) return;
                var nm = NetworkManager.Singleton;
                var camera = Camera.main ? Camera.main.GetComponent<ChameleonOrbitCamera>() : null;
                if (step == 1)
                {
                    if (!nm || !camera) return;
                    nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 0, "127.0.0.1");
                    if (!nm.StartHost()) throw new InvalidOperationException("Localhost camera test host failed.");
                    SessionState.SetInt(Key, 2);
                }
                else if (step == 2)
                {
                    var playerObject = nm != null && nm.LocalClient != null ? nm.LocalClient.PlayerObject : null;
                    var player = playerObject ? playerObject.GetComponent<ChameleonController>() : null;
                    if (!player || !camera || !camera.Target) return;
                    if (camera.Target != player || !player.IsOwner || !player.IsClient || player.LocalInput == null ||
                        Camera.allCamerasCount != 1) throw new InvalidOperationException("Camera not bound to the single local owner.");
                    CheckMouse(player, camera);
                    nm.Shutdown();
                    SessionState.SetInt(Key, 3);
                }
                else if (step == 3 && camera && !camera.Target)
                {
                    Debug.Log("[Week 1] Orbit Play PASS: bound to local NGO owner, single camera, virtual mouse rotation/zoom, unbound on disconnect.");
                    Finish(0);
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(1); }
        }

        private static void CheckMouse(ChameleonController player, ChameleonOrbitCamera camera)
        {
            var oldFocus = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var beforeYaw = camera.Yaw;
                var beforeDistance = camera.Distance;
                var from = camera.transform.position;
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(30f, -10f), scroll = Vector2.up });
                InputSystem.Update();
                camera.Step(player.LocalInput.Look, player.LocalInput.Zoom);
                if (Mathf.Abs(Mathf.DeltaAngle(beforeYaw, camera.Yaw)) < 0.1f || camera.Distance >= beforeDistance ||
                    Vector3.Distance(from, camera.transform.position) < 0.01f)
                    throw new InvalidOperationException("Virtual mouse failed to rotate or zoom the actual scene camera.");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldFocus;
                InputSystem.settings.backgroundBehavior = oldBackground;
            }
        }

        private static void Finish(int result)
        {
            SessionState.EraseInt(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(result);
        }
    }
}
