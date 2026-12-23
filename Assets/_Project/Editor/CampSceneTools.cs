using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleon.Camp;
using Chameleon.Players;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Chameleon.EditorTools
{
    internal static class CampSceneTools
    {
        private const string ScenePath = "Assets/_Project/Scenes/Camp.unity";

        private static readonly (string Name, Vector3 Target, Vector3 Offset, float Width)[] Views =
        {
            ("Overview", new Vector3(0, 1, 4.7f), new Vector3(0, 87, -104), 109f),
            ("Campfire", new Vector3(1, 1.95f, 21), new Vector3(-9, 27, -42), 31f),
            ("Pond", new Vector3(-28, 1, -22), new Vector3(8, 24, -40), 40f),
            ("Lookout", new Vector3(32, 8, 32), new Vector3(-22, 29, -45), 36f),
            ("Van", new Vector3(-38, 1.8f, -38), new Vector3(-31, 35, -36), 14f)
        };

        [MenuItem("Chameleon/Camp/Open")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before opening Camp.");
            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            Frame(0);
        }

        [MenuItem("Chameleon/Camp/Views/Campfire")]
        private static void Campfire() => Frame(1);

        [MenuItem("Chameleon/Camp/Views/Pond")]
        private static void Pond() => Frame(2);

        [MenuItem("Chameleon/Camp/Views/Lookout")]
        private static void Lookout() => Frame(3);

        [MenuItem("Chameleon/Camp/Views/Van")]
        private static void Van() => Frame(4);

        private static void Frame(int index)
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
                throw new InvalidOperationException("Open Camp first.");
            var shot = Views[index];
            var view = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
            view.LookAt(shot.Target, Quaternion.LookRotation(-shot.Offset), shot.Width * .6f, true);
            view.Focus();
        }

        [MenuItem("Chameleon/Camp/Export views")]
        public static void ExportViews()
        {
            Validate();
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Camp views need an active graphics device.");

            const int width = 1800, height = 1200;
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Camp");
            Directory.CreateDirectory(folder);
            var temp = EditorUtility.CreateGameObjectWithHideFlags("Camp views", HideFlags.HideAndDontSave, typeof(Camera));
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                var cam = temp.GetComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.aspect = (float)width / height;
                cam.GetUniversalAdditionalCameraData().renderShadows = true;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(cam, request))
                    throw new InvalidOperationException("An active URP pipeline is required.");
                foreach (var shot in Views)
                {
                    cam.transform.SetPositionAndRotation(shot.Target + shot.Offset, Quaternion.LookRotation(-shot.Offset));
                    cam.orthographicSize = shot.Width * .5f / cam.aspect;
                    RenderPipeline.SubmitRenderRequest(cam, request);
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(folder, shot.Name + ".png"), pixels.EncodeToPNG());
                    RenderTexture.active = previous;
                }
                Debug.Log($"[Camp] Saved {Views.Length} views in {folder}");
                if (!Application.isBatchMode) EditorUtility.RevealInFinder(Path.Combine(folder, "Overview.png"));
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        [MenuItem("Chameleon/Camp/Validate")]
        public static void Validate()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("Open Camp first.");
            var roots = scene.GetRootGameObjects();
            T[] All<T>() where T : Component =>
                roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

            var meshes = new HashSet<Mesh>();
            var shaders = new HashSet<Shader>();
            foreach (var filter in All<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh || mesh.vertexCount == 0 || !mesh.HasVertexAttribute(VertexAttribute.Color)
                    || !mesh.HasVertexAttribute(VertexAttribute.Normal) || mesh.GetIndexCount(0) == 0)
                    throw new InvalidOperationException("Invalid mesh on " + filter.name);
                meshes.Add(mesh);
                var material = filter.GetComponent<Renderer>().sharedMaterial;
                if (!material || !material.shader || (shaders.Add(material.shader) &&
                    ShaderUtil.GetShaderMessages(material.shader).Any(m => m.severity.ToString() == "Error")))
                    throw new InvalidOperationException("Invalid material on " + filter.name);
            }
            if (meshes.Count == 0 || All<MeshCollider>().Any(c => !c.sharedMesh))
                throw new InvalidOperationException("Missing Camp geometry or collision mesh.");

            var starts = new SerializedObject(All<CampDirector>().Single()).FindProperty("_starts");
            if (starts.arraySize != 6 || Enumerable.Range(0, starts.arraySize)
                    .Any(i => !starts.GetArrayElementAtIndex(i).objectReferenceValue))
                throw new InvalidOperationException("Camp needs six assigned spawn transforms.");
            if (!All<NetworkManager>().Single().NetworkConfig.PlayerPrefab ||
                !All<Camera>().Single().GetComponent<ChameleonOrbitCamera>())
                throw new InvalidOperationException("Missing player prefab or orbit camera.");
            var ids = new HashSet<ulong>();
            MaskTargetIds.Validate(scene, ids);
            if (ids.Count != 104)
                throw new InvalidOperationException($"Expected 104 mask targets, found {ids.Count}.");
            Debug.Log($"[Camp] {meshes.Count} meshes, {ids.Count} unique mask targets, 6 spawns.");
        }
    }
}
