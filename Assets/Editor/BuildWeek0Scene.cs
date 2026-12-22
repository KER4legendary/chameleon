using System;
using System.Linq;
using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    public static class BuildWeek0Scene
    {
        private const string ProjectRoot = "Assets/_Project";
        private const string ScenePath = ProjectRoot + "/Scenes/Boot.unity";
        private const string PlayerPath = ProjectRoot + "/Prefabs/Player.prefab";

        [MenuItem("Chameleon/Week 0/Build Boot Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Generate Boot in Edit Mode.");

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                if (Application.isBatchMode)
                    throw new InvalidOperationException("Refusing to overwrite an existing Boot scene in batch mode.");
                if (!EditorUtility.DisplayDialog("Week 0", "Replace the existing Boot scene?", "Replace", "Cancel"))
                    return;
            }

            EnsureFolder("Prefabs");
            EnsureFolder("Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GetOrCreatePlayer();
            Week1Setup.ApplyController();
            Week1RigSetup.Apply();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);

            var network = new GameObject("NetworkManager");
            var transport = network.AddComponent<UnityTransport>();
            var manager = network.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = prefab;
            network.AddComponent<GameNetworkUI>();

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(30f, 1f, 30f);
            ground.transform.position = Vector3.down * 0.5f;

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(ChameleonOrbitCamera));
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 8f, -7f);
            camera.transform.LookAt(Vector3.up);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath);

            var scenes = EditorBuildSettings.scenes.Where(entry => entry.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            CamouflageVisualSetup.Apply();
            Debug.Log("[Week 0] Generated " + ScenePath + " with " + PlayerPath);
        }

        private static GameObject GetOrCreatePlayer()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            if (existing != null)
            {
                if (existing.GetComponent<NetworkObject>() == null)
                    throw new InvalidOperationException(PlayerPath + " requires a root NetworkObject.");
                return existing;
            }

            var player = new GameObject("Player");
            try
            {
                player.AddComponent<NetworkObject>();
                var controller = player.AddComponent<CharacterController>();
                controller.center = Vector3.up;
                controller.height = 2f;

                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Body";
                body.transform.SetParent(player.transform, false);
                body.transform.localPosition = Vector3.up;
                Object.DestroyImmediate(body.GetComponent<CapsuleCollider>());

                var prefab = PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
                if (prefab == null)
                    throw new InvalidOperationException("Could not save " + PlayerPath);
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        private static void EnsureFolder(string name)
        {
            if (!AssetDatabase.IsValidFolder(ProjectRoot + "/" + name) &&
                string.IsNullOrEmpty(AssetDatabase.CreateFolder(ProjectRoot, name)))
                throw new InvalidOperationException("Could not create " + ProjectRoot + "/" + name);
        }
    }
}