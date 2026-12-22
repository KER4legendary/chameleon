using System;
using Chameleon.Players;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    public static class Week1Setup
    {
        private const string ConfigFolder = "Assets/_Project/Configs";
        private const string ConfigPath = ConfigFolder + "/Chameleon.asset";
        private const string PlayerPath = "Assets/_Project/Prefabs/Player.prefab";

        [MenuItem("Chameleon/Week 1/Apply Controller")]
        public static void ApplyController()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Apply the player setup in Edit Mode.");
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath))
                throw new InvalidOperationException("Build the Week 0 Boot scene and Player prefab first.");

            var config = AssetDatabase.LoadAssetAtPath<ChameleonConfig>(ConfigPath);
            if (!config)
            {
                if (!AssetDatabase.IsValidFolder(ConfigFolder))
                    AssetDatabase.CreateFolder("Assets/_Project", "Configs");
                config = ScriptableObject.CreateInstance<ChameleonConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            var root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var oldMove = root.GetComponent<SimplePlayerMove>();
                if (oldMove) Object.DestroyImmediate(oldMove);
                var oldNet = root.GetComponent<OwnerNetTransform>();
                if (oldNet) Object.DestroyImmediate(oldNet);
                var controller = root.GetComponent<ChameleonController>();
                if (!controller) controller = root.AddComponent<ChameleonController>();
                var serialized = new SerializedObject(controller);
                serialized.FindProperty("_config").objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath, out var saved);
                if (!saved) throw new InvalidOperationException("Failed to save " + PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            VerifyController();
        }

        public static void VerifyController()
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var controller = root ? root.GetComponent<ChameleonController>() : null;
            if (!controller || !controller.Config || !root.GetComponent<CharacterController>() ||
                !root.GetComponent<NetworkLocomotion>() || root.GetComponent<OwnerNetTransform>() ||
                root.GetComponent<SimplePlayerMove>())
                throw new InvalidOperationException("Incorrect Week 1 player wiring.");

            var direction = ChameleonController.CameraRelativeDirection(Vector2.up, 90f);
            if (Vector3.Distance(direction, Vector3.right) > 0.001f ||
                ChameleonController.CameraRelativeDirection(Vector2.one, 0f).magnitude > 1.001f)
                throw new InvalidOperationException("Camera-relative or diagonal movement is incorrect.");
            Debug.Log("[Week 1] Controller prefab/config verified, camera yaw and diagonal verified.");
        }
    }
}
