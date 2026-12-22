using System;
using System.Collections.Generic;
using System.Linq;
using Chameleon.Camouflage;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleon.EditorTools
{
    [InitializeOnLoad]
    public sealed class MaskTargetIds : IPreprocessBuildWithReport, IProcessSceneWithReport
    {
        private static readonly HashSet<ulong> BuildIds = new HashSet<ulong>();
        static MaskTargetIds() => EditorSceneManager.sceneSaving += OnSaving;
        public int callbackOrder => 0;

        private static IEnumerable<MaskTarget> All(Scene s) =>
            s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MaskTarget>(true));
        private static bool IsInstanceScene(Scene scene) =>
            scene.IsValid() && scene.isLoaded && PrefabStageUtility.GetCurrentPrefabStage()?.scene != scene &&
            !EditorSceneManager.IsPreviewScene(scene);

        private static void OnSaving(Scene scene, string path)
        {
            if (!IsInstanceScene(scene)) return;
            var used = new HashSet<ulong>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var other = SceneManager.GetSceneAt(i);
                if (IsInstanceScene(other)) foreach (var t in All(other)) if (t.TargetId != 0) used.Add(t.TargetId);
            }
            foreach (var target in All(scene))
                if (target.TargetId == 0) Assign(target, path, used);
        }

        [MenuItem("Chameleon/Week 1/Bake Mask Target IDs (loaded scenes)")]
        public static void BakeLoaded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Bake IDs in Edit Mode.");
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(IsInstanceScene).OrderBy(s => s.path, StringComparer.Ordinal).ToArray();
            BakeScenes(scenes);
        }

        public static void BakeScene(Scene scene) => BakeScenes(new[] { scene });

        private static void BakeScenes(Scene[] scenes)
        {
            var used = new HashSet<ulong>(scenes.SelectMany(All).Select(t => t.TargetId).Where(id => id != 0));
            var seen = new HashSet<ulong>();
            foreach (var s in scenes) foreach (var target in All(s))
            {
                if (target.TargetId != 0 && seen.Add(target.TargetId)) continue;
                Assign(target, s.path, used);
                seen.Add(target.TargetId);
                EditorSceneManager.MarkSceneDirty(s);
            }
        }

        private static void Assign(MaskTarget target, string path, HashSet<ulong> used)
        {
            // Путь служит только первоначальным seed. После запекания перенос/переименование ID не меняют.
            var indices = new Stack<int>();
            for (var t = target.transform; t; t = t.parent) indices.Push(t.GetSiblingIndex());
            var key = path + ":" + string.Join("/", indices);
            ulong id = 14695981039346656037UL;
            unchecked { foreach (var c in key) { id ^= c; id *= 1099511628211UL; } }
            while (id == 0 || !used.Add(id)) unchecked { id++; }
            var serialized = new SerializedObject(target);
            serialized.FindProperty("_targetId").ulongValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            EditorUtility.SetDirty(target);
        }

        public void OnPreprocessBuild(BuildReport report) => BuildIds.Clear();
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report != null) Validate(scene, BuildIds);
        }

        public static void Validate(Scene scene, HashSet<ulong> seen)
        {
            foreach (var t in All(scene))
            {
                if (!t.IsConfigured || !t.GetComponent<Collider>() || !seen.Add(t.TargetId))
                    throw new BuildFailedException($"Invalid mask target in {scene.path}: {t.name}, ID={t.TargetId}. Check collider/material and bake unique scene IDs.");
            }
        }
    }
}
