using System;
using System.Collections.Generic;
using Chameleon.Camouflage;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Chameleon.EditorTools
{
    public static class CamouflageSetup
    {
        public const string ConfigPath = "Assets/_Project/Configs/Camouflage.asset";
        public const string PlayerPath = "Assets/_Project/Prefabs/Player.prefab";
        [MenuItem("Chameleon/Week 1/Apply Camouflage Contracts")]
        public static void ApplyContracts()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<CamouflageConfig>(ConfigPath);
            if (!cfg)
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Configs")) AssetDatabase.CreateFolder("Assets/_Project", "Configs");
                cfg = ScriptableObject.CreateInstance<CamouflageConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }
            var root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var aim = root.GetComponent<CamouflageAim>();
                if (!aim) aim = root.AddComponent<CamouflageAim>();
                if (!root.GetComponent<ChameleonCamouflage>()) root.AddComponent<ChameleonCamouflage>();
                CalmnessSetup.Bind(root);
                var so = new SerializedObject(aim);
                so.FindProperty("_config").objectReferenceValue = cfg;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath, out var saved);
                if (!saved) throw new InvalidOperationException("Could not save camouflage input on the player.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        public static void VerifyContracts()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the fixture in batch mode.");
            ApplyContracts();
            var prior = EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            try
            {
                var cfg = AssetDatabase.LoadAssetAtPath<CamouflageConfig>(ConfigPath);
                var center = new Vector3(271f, 151f, 270f);
                var camera = new GameObject("Test camera").AddComponent<Camera>();
                camera.targetTexture = new RenderTexture(64, 64, 16);
                camera.transform.position = center - Vector3.forward * 6f;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.position = center + Vector3.forward * 2.4f;
                var target = go.AddComponent<MaskTarget>();
                var so = new SerializedObject(target);
                so.FindProperty("_skinMaterial").objectReferenceValue = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
                so.ApplyModifiedPropertiesWithoutUndo();
                MaskTargetIds.BakeScene(scene);
                var id = target.TargetId;
                if (id == 0) throw new Exception("Target ID not assigned.");
                go.name = "Renamed";
                MaskTargetIds.BakeScene(scene);
                if (target.TargetId != id) throw new Exception("Persisted ID was not stable.");
                Physics.SyncTransforms();
                if (CamouflageAim.Pick(camera, null, center, cfg) != target) throw new Exception("Aimed target in the player's 3m range was missed.");
                go.transform.position = center + Vector3.forward * 4.1f; Physics.SyncTransforms();
                if (CamouflageAim.Pick(camera, null, center, cfg)) throw new Exception("Out-of-range target selected.");
                go.transform.position = center + Vector3.forward * 2.4f;
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = center + Vector3.forward; Physics.SyncTransforms();
                if (CamouflageAim.Pick(camera, null, center, cfg)) throw new Exception("Target behind a wall selected.");
                var copy = UnityEngine.Object.Instantiate(go);
                try { MaskTargetIds.Validate(scene, new HashSet<ulong>()); throw new Exception("Duplicate ID was not rejected."); }
                catch (BuildFailedException) { }
                MaskTargetIds.BakeScene(scene);
                MaskTargetIds.Validate(scene, new HashSet<ulong>());
                if (copy.GetComponent<MaskTarget>().TargetId == target.TargetId) throw new Exception("Duplicate repair failed.");
                var rt = camera.targetTexture; camera.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt);
                Debug.Log("[Camo] Contracts PASS: stable nonzero ID, duplicate rejected/repaired, centered orbit-camera aim from player reaches 3m, out-of-range and occlusion rejected.");
            }
            finally
            {
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(prior);
                EditorSceneManager.CloseScene(scene,true);
            }
        }
    }
}
