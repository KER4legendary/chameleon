using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chameleon.Camp;
using Chameleon.Core;
using Chameleon.UI;
using Chameleon.Camouflage;
using Chameleon.Poacher;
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

        // On a clean import, Unity may create an untitled scene instead of loading build scene 0.
        [InitializeOnLoadMethod]
        private static void FirstOpen()
        {
            const string key = "Chameleon.Camp.CheckedStartup";
            if (Application.isBatchMode || SessionState.GetBool(key, false)) return;
            SessionState.SetBool(key, true);
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1
                    || PrefabStageUtility.GetCurrentPrefabStage() != null) return;
                var scene = SceneManager.GetActiveScene();
                if (!scene.isLoaded || scene.isDirty || !string.IsNullOrEmpty(scene.path)
                    || scene.GetRootGameObjects().Any(o => o.name != "Main Camera" && o.name != "Directional Light"))
                    return;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                    EditorSceneManager.OpenScene(ScenePath);
            };
        }

        [InitializeOnLoadMethod]
        private static void RegisterQuit()
        {
            GameNetworkUI.ExitPlayMode -= ExitGame;
            GameNetworkUI.ExitPlayMode += ExitGame;
        }

        private static void ExitGame() => EditorApplication.isPlaying = false;

        [MenuItem("Chameleon/Camp/Open loading scene")]
        private static void OpenIntro()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/BreathGame.unity");
        }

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

        [MenuItem("Chameleon/Camp/Views/Cabin interior")]
        private static void CabinInterior()
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
                throw new InvalidOperationException("Open Camp first.");
            var view = SceneView.lastActiveSceneView ?? EditorWindow.GetWindow<SceneView>();
            var desk = new Vector3(.06f, 1.55f, 26.86f);
            var look = Quaternion.LookRotation(desk - new Vector3(.62f, 1.94f, 24.36f));
            view.LookAt(desk, look, 1.02f, false, true);
            view.Focus();
        }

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

            var director = new SerializedObject(All<CampDirector>().Single());
            var starts = director.FindProperty("_starts");
            if (starts.arraySize != 6 || Enumerable.Range(0, starts.arraySize)
                    .Any(i => !starts.GetArrayElementAtIndex(i).objectReferenceValue))
                throw new InvalidOperationException("Camp needs six assigned spawn transforms.");
            if (!All<NetworkManager>().Single().NetworkConfig.PlayerPrefab ||
                !All<Camera>().Single().GetComponent<ChameleonOrbitCamera>())
                throw new InvalidOperationException("Missing player prefab or orbit camera.");
            var player = All<NetworkManager>().Single().NetworkConfig.PlayerPrefab;
            var hunter = director.FindProperty("_poacherPrefab").objectReferenceValue as NetworkObject;
            if (!hunter || !hunter.GetComponent<PoacherController>() || !hunter.GetComponent<NetSwing>())
                throw new InvalidOperationException("Hunter prefab, swing or threat source missing.");
            Week2Checks.Validate(scene, player, hunter.gameObject);
            MatchChecks.Validate(scene);
            var menu = new SerializedObject(All<GameNetworkUI>().Single()).FindProperty("_menuArt").objectReferenceValue as MenuArt;
            MenuChecks.Validate(menu);
            PerformanceChecks.Validate();
            RoundChecks.Validate();
            LobbyChecks.Validate();
            TutorialChecks.Validate();
            var room = All<Chameleon.Core.LobbySync>().Single();
            DisguiseChecks.Validate();
            var swarm = All<FlyHunt>().Single();
            var flies = new SerializedObject(swarm);
            var spots = flies.FindProperty("_spots");
            if (swarm.gameObject != room.gameObject || spots.arraySize != 50 ||
                Enumerable.Range(0, spots.arraySize).Select(i => spots.GetArrayElementAtIndex(i).vector3Value)
                    .Distinct().Count() != spots.arraySize ||
                new[] { "_body", "_wing", "_paint" }.Any(k => !flies.FindProperty(k).objectReferenceValue))
                throw new InvalidOperationException("Check fly perches, rendering and network object.");
            var camouflage = player.GetComponent<CamouflageAim>().Config;
            if (!camouflage || !camouflage.ColorMode || !camouflage.BlendTemplate ||
                !camouflage.BlendTemplate.HasProperty("_Adapt") || camouflage.SurfaceReach <= 0 ||
                camouflage.DropperReach <= 0 || camouflage.PoseSeconds <= 0 ||
                All<MaskTarget>().Any(t => !t.GetComponentInChildren<MeshFilter>() || !t.GetComponentInChildren<MeshRenderer>()))
                throw new InvalidOperationException("Invalid surface settings or missing shape.");
            CabinChecks.Validate();
            var door = All<CabinDoor>().Single();
            var hinge = new SerializedObject(door).FindProperty("_hinge").objectReferenceValue as Transform;
            if (door.gameObject != room.gameObject || !hinge || !hinge.GetComponent<MeshRenderer>()
                || !hinge.TryGetComponent<BoxCollider>(out var leaf) || !leaf.enabled || leaf.isTrigger
                || Mathf.Abs(leaf.center.x - leaf.size.x * .5f) > .001f || Mathf.Abs(leaf.center.z) > .001f)
                throw new InvalidOperationException("Check the networked cabin door, pivot and collider.");
            var lamps = new SerializedObject(All<CampLighting>().Single()).FindProperty("_lamps");
            if (lamps.arraySize != 7 || Enumerable.Range(0, lamps.arraySize)
                .Select(i => lamps.GetArrayElementAtIndex(i).objectReferenceValue as Light)
                .Where(light => light && light.type == LightType.Point && light.range > 0).Distinct().Count() != 7)
                throw new InvalidOperationException("Assign seven distinct point lights to CampLighting.");
            var network = All<NetworkManager>().Single().NetworkConfig;
            if (director.FindProperty("_room").objectReferenceValue != room ||
                !room.GetComponent<NetworkObject>() || !room.GetComponent<Chameleon.Core.RoundDirector>() ||
                !network.ConnectionApproval || network.ProtocolVersion != 19)
                throw new InvalidOperationException("Lobby, protocol or approval callback configuration missing.");
            ValidateVisual(player, director, "_chameleonVisual", 1);
            ValidateVisual(hunter.gameObject, director, "_poacherVisual", 2);
            var rig = player.GetComponent<ChameleonRig>();
            var skin = player.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!rig || !rig.IsValid() || !rig.Tongue || !skin || !skin.sharedMesh ||
                !skin.bones.Contains(rig.Tongue) || !skin.bones.Contains(rig.EyeL) || !skin.bones.Contains(rig.EyeR)
                || rig.Tail.Any(t => !skin.bones.Contains(t)) || !skin.bones.Contains(rig.Torso)
                || skin.sharedMaterials.Count(EyeTrackingSetup.IsAuthoredEyeMaterial) != 2)
                throw new InvalidOperationException("Invalid chameleon bones or eye materials.");
            var mask = new SerializedObject(player.GetComponent<CamouflageSkin>());
            var keep = mask.FindProperty("_unmaskedMaterials");
            var slots = mask.FindProperty("_renderers");
            if (slots.arraySize != 1 || slots.GetArrayElementAtIndex(0).objectReferenceValue != skin ||
                !skin.sharedMaterial || EyeTrackingSetup.IsAuthoredEyeMaterial(skin.sharedMaterial) ||
                skin.sharedMaterials.Length != skin.sharedMesh.subMeshCount || skin.sharedMaterials.Any(m => !m) ||
                keep.arraySize != 2 ||
                !skin.sharedMaterials.Where(EyeTrackingSetup.IsAuthoredEyeMaterial).All(m =>
                    Enumerable.Range(0, keep.arraySize).Any(i => keep.GetArrayElementAtIndex(i).objectReferenceValue == m)))
                throw new InvalidOperationException("Camp dye needs a primary skin, every submesh and both eye slots for lid closure.");
            var net = new SerializedObject(hunter.GetComponent<NetSwing>()).FindProperty("_net").objectReferenceValue as Transform;
            if (!net || net.name != "net_swing" || !net.parent || net.parent.name != "arm_R_hand"
                || !hunter.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.bones.Contains(net)))
                throw new InvalidOperationException("Net is not skinned to the right hand.");
            var ids = new HashSet<ulong>();
            MaskTargetIds.Validate(scene, ids);
            if (ids.Count < 250 || ids.Count > 300)
                throw new InvalidOperationException($"Expected 250–300 mask targets, found {ids.Count}.");
            Debug.Log($"[Camp] {meshes.Count} meshes, {ids.Count} unique mask targets, 6 spawns. Chameleon and poacher rigs OK.");
        }

        private static void ValidateVisual(GameObject actor, SerializedObject director, string key, int expected)
        {
            var visual = director.FindProperty(key).objectReferenceValue as Transform;
            if (!visual || visual.parent != actor.transform || visual.GetComponentInChildren<NetworkObject>() ||
                !actor.GetComponent<CharacterStride>() || !actor.GetComponent<ChameleonController>().Config)
                throw new InvalidOperationException("Invalid model or movement profile on " + actor.name);
            var skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length != expected) throw new InvalidOperationException("Missing skin on " + actor.name);
            foreach (var renderer in skins)
            {
                var mesh = renderer.sharedMesh;
                var bones = renderer.bones;
                if (!mesh || !renderer.rootBone || bones.Length == 0 || !mesh.isReadable ||
                    mesh.bindposes.Length != bones.Length || mesh.boneWeights.Length != mesh.vertexCount ||
                    bones.Any(b => !b || !b.IsChildOf(visual)) || mesh.subMeshCount != renderer.sharedMaterials.Length ||
                    renderer.sharedMaterials.Any(m => !m || !m.shader))
                    throw new InvalidOperationException("Invalid skin weights or surfaces on " + renderer.name);
                var bind = mesh.bindposes;
                for (int i = 0; i < bones.Length; ++i)
                {
                    var matrix = renderer.transform.worldToLocalMatrix * bones[i].localToWorldMatrix * bind[i];
                    for (int j = 0; j < 16; ++j)
                        if (Mathf.Abs(matrix[j] - Matrix4x4.identity[j]) > .0001f)
                            throw new InvalidOperationException("Mismatched rest pose on " + bones[i].name);
                }
            }
        }
    }
}
