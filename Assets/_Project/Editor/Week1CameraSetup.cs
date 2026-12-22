using System;
using System.Linq;
using Chameleon.Players;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleon.EditorTools
{
    public static class Week1CameraSetup
    {
        public const string BootPath = "Assets/_Project/Scenes/Boot.unity";
        private const string PlayerPath = "Assets/_Project/Prefabs/Player.prefab";

        [MenuItem("Chameleon/Week 1/Apply Boot Camera")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Apply the orbit camera in Edit Mode.");
            var scene = SceneManager.GetSceneByPath(BootPath);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (!alreadyOpen) scene = EditorSceneManager.OpenScene(BootPath, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) throw new InvalidOperationException("Save other Boot edits first.");
                var cameras = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).ToArray();
                var listeners = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).ToArray();
                if (cameras.Length != 1 || listeners.Length != 1 || listeners[0].gameObject != cameras[0].gameObject ||
                    !cameras[0].CompareTag("MainCamera") || !cameras[0].isActiveAndEnabled || !listeners[0].isActiveAndEnabled)
                    throw new InvalidOperationException("Boot must have exactly one enabled MainCamera with its own AudioListener.");
                if (!cameras[0].GetComponent<ChameleonOrbitCamera>())
                {
                    cameras[0].gameObject.AddComponent<ChameleonOrbitCamera>();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene, BootPath)) throw new InvalidOperationException("Could not save Boot.");
                }
                var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
                if (player.GetComponentsInChildren<Camera>(true).Length != 0 ||
                    player.GetComponentsInChildren<AudioListener>(true).Length != 0)
                    throw new InvalidOperationException("Do not replicate cameras or listeners in the player prefab.");
                VerifyOrbit(player.GetComponent<ChameleonController>().Config);
                Debug.Log("[Week 1] Boot camera PASS: one scene camera/listener, none on Player; yaw, pitch, near/far zoom and pivot.");
            }
            finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void VerifyOrbit(ChameleonConfig config)
        {
            var view = new OrbitView();
            view.Reset(config, 0f);
            view.Advance(config, new Vector2(30f, -2000f), 1f);
            if (view.Yaw <= 0f || view.Pitch != config.MaxPitch || view.Distance >= config.StartDistance)
                throw new InvalidOperationException("Orbit rotation and zoom are not responding.");
            for (int i = 0; i < 128; i++) view.Advance(config, Vector2.zero, 1f);
            if (view.Distance != config.MinDistance) throw new InvalidOperationException("Minimum zoom incorrect.");
            for (int i = 0; i < 128; i++) view.Advance(config, new Vector2(0f, 100f), -1f);
            if (view.Distance != config.MaxDistance || view.Pitch != config.MinPitch)
                throw new InvalidOperationException("Maximum zoom or minimum pitch incorrect.");
            var pos = new Vector3(3f, 0f, 7f);
            var pivot = pos + Vector3.up * config.PivotHeight;
            var pose = view.PoseAt(pos, config);
            if (Mathf.Abs(Vector3.Distance(pivot, pose.position) - view.Distance) > 0.001f ||
                Vector3.Angle(pose.rotation * Vector3.forward, pivot - pose.position) > 0.1f)
                throw new InvalidOperationException("Camera does not orbit/face its configured pivot.");
        }
    }
}
