using System;
using System.Linq;
using Chameleon.Players;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    public static class Week1RigSetup
    {
        private const string PlayerPath = "Assets/_Project/Prefabs/Player.prefab";
        private const string ModelsFolder = "Assets/_Project/Art/Models/Chameleon";
        private const string FallbackName = "CapsuleVisual";
        private const string ModelName = "ChameleonModel";
        private const float EyeSpread = 0.22f, EyeHeight = 0.55f, EyeForward = 0.27f;
        private const float TailStart = -0.32f, TailHeight = -0.28f, TailSpacing = -0.16f;

        [MenuItem("Chameleon/Week 1/Apply Rig and Wobble")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Apply the rig in Edit Mode.");
            Week1Setup.VerifyController();
            var root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var rig = root.GetComponent<ChameleonRig>();
                if (!rig) rig = root.AddComponent<ChameleonRig>();
                var fallback = root.transform.Find(FallbackName);
                bool existingArtistRig = rig.IsValid() && (!fallback || !rig.Torso.IsChildOf(fallback));
                if (!existingArtistRig)
                {
                    var model = root.transform.Find(ModelName);
                    if (!model && AssetDatabase.IsValidFolder(ModelsFolder))
                    {
                        var models = AssetDatabase.FindAssets("t:Model", new[] { ModelsFolder })
                            .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
                            .Where(x => x && Find(x.transform, "eye_L") && Find(x.transform, "eye_R") &&
                                        (Find(x.transform, "spine") || Find(x.transform, "pelvis")) &&
                                        Enumerable.Range(1, ChameleonRig.TailSegments).All(i => Find(x.transform, TailName(i))))
                            .ToArray();
                        if (models.Length > 1)
                            throw new InvalidOperationException("Several valid rigs found; bind the desired rig on the Player prefab.");
                        if (models.Length == 1)
                        {
                            var instance = (GameObject)PrefabUtility.InstantiatePrefab(models[0], root.scene);
                            instance.name = ModelName;
                            model = instance.transform;
                            model.SetParent(root.transform, false);
                        }
                    }
                    Transform torso, left, right;
                    var tail = new Transform[ChameleonRig.TailSegments];
                    if (model)
                    {
                        torso = Find(model, "spine");
                        if (!torso) torso = Find(model, "pelvis");
                        left = Find(model, "eye_L");
                        right = Find(model, "eye_R");
                        for (var i = 0; i < tail.Length; i++) tail[i] = Find(model, TailName(i + 1));
                        if (!torso || !left || !right || tail.Any(t => !t))
                            throw new InvalidOperationException("The selected model is missing required rig bones.");
                        if (fallback) fallback.gameObject.SetActive(false);
                        var capsule = root.transform.Find("Body");
                        if (capsule) capsule.gameObject.SetActive(false);
                    }
                    else
                    {
                        var body = root.transform.Find("Body");
                        if (!fallback && !body)
                            throw new InvalidOperationException("Neither a rigged model nor the Week 0 capsule was found.");
                        fallback = Child(root.transform, FallbackName, Vector3.zero);
                        var pelvis = Child(fallback, "pelvis", body ? body.localPosition : Vector3.up);
                        torso = Child(pelvis, "spine", Vector3.zero);
                        if (body) body.SetParent(torso, true);
                        left = Child(torso, "eye_L", new Vector3(-EyeSpread, EyeHeight, EyeForward));
                        right = Child(torso, "eye_R", new Vector3(EyeSpread, EyeHeight, EyeForward));
                        var parent = pelvis;
                        for (var i = 0; i < tail.Length; i++)
                        {
                            var offset = i == 0 ? new Vector3(0f, TailHeight, TailStart) : new Vector3(0f, 0f, TailSpacing);
                            parent = tail[i] = Child(parent, TailName(i + 1), offset);
                        }
                    }
                    var serialized = new SerializedObject(rig);
                    serialized.FindProperty("_torso").objectReferenceValue = torso;
                    serialized.FindProperty("_eyeL").objectReferenceValue = left;
                    serialized.FindProperty("_eyeR").objectReferenceValue = right;
                    var bones = serialized.FindProperty("_tail");
                    bones.arraySize = tail.Length;
                    for (var i = 0; i < tail.Length; i++) bones.GetArrayElementAtIndex(i).objectReferenceValue = tail[i];
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!root.GetComponent<ChameleonWobble>()) root.AddComponent<ChameleonWobble>();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath, out var saved);
                if (!saved) throw new InvalidOperationException("Unable to save the rigged Player prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Verify();
        }

        private static string TailName(int segment) => $"tail_{segment:00}";
        private static Transform Find(Transform parent, string name) =>
            parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase));

        private static Transform Child(Transform parent, string name, Vector3 localPosition)
        {
            var child = parent.Find(name);
            if (child) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = localPosition;
            return child;
        }

        public static void Verify()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var rig = root.GetComponent<ChameleonRig>();
                var wobble = root.GetComponent<ChameleonWobble>();
                var config = root.GetComponent<ChameleonController>().Config;
                if (!rig || !rig.IsValid() || !wobble) throw new InvalidOperationException("Incomplete prefab rig.");
                var torso = rig.Torso;
                var rotation = torso.localRotation;
                var scale = torso.localScale;
                var motor = root.GetComponent<CharacterController>();
                var rootPose = root.transform.localToWorldMatrix;
                var height = motor.height;
                var width = motor.radius;
                wobble.CaptureRestPose();
                var running = new LocomotionSnapshot { IsRunning = true, PlanarSpeed = config.RunSpeed };
                wobble.Advance(running, config.StrideLength / (8f * config.RunSpeed));
                if ((config.BodyRollDegrees > 0f && Quaternion.Angle(rotation, torso.localRotation) < 0.01f) ||
                    (config.SquashStretchAmount > 0f && torso.localScale == scale) ||
                    root.transform.localToWorldMatrix != rootPose || motor.height != height || motor.radius != width)
                    throw new InvalidOperationException("Running must animate the torso only.");
                wobble.Advance(default, 0f);
                if (torso.localRotation != rotation || torso.localScale != scale)
                    throw new InvalidOperationException("Torso did not return to its rest pose.");
                Debug.Log("[Week 1] Rig PASS: two eyes, six tail links, run roll + squash/stretch, unchanged root/collider, idle rest restored.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
