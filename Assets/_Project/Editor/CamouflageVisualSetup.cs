using System;
using System.Linq;
using Chameleon.Camouflage;
using Chameleon.Players;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Chameleon.EditorTools
{
    public static class CamouflageVisualSetup
    {
        private const string Root = "Assets/_Project";
        private const string RenderDir = Root + "/Rendering";
        private const string MaterialsDir = Root + "/Materials";
        private const string UrpPackage = "Packages/com.unity.render-pipelines.universal";

        [MenuItem("Chameleon/Week 1/Apply URP and Morph Skin")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Set up rendering in Edit Mode.");
            CamouflageSetup.ApplyContracts();
            EnsureFolder("Rendering"); EnsureFolder("Materials");
            var pipeline = GraphicsSettings.defaultRenderPipeline;
            if (pipeline && !(pipeline is UniversalRenderPipelineAsset))
                throw new InvalidOperationException("Existing non-URP pipeline will not be overwritten.");
            if (!pipeline)
            {
                var rendererPath=RenderDir+"/Week1Renderer.asset";
                var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                if (!data)
                {
                    data=ScriptableObject.CreateInstance<UniversalRendererData>();
                    data.postProcessData=AssetDatabase.LoadAssetAtPath<PostProcessData>(UrpPackage+"/Runtime/Data/PostProcessData.asset");
                    AssetDatabase.CreateAsset(data, rendererPath);
                    ResourceReloader.ReloadAllNullIn(data, UrpPackage);
                    EditorUtility.SetDirty(data);
                }
                var path=RenderDir+"/Week1URP.asset";
                var urp=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!urp)
                {
                    urp=UniversalRenderPipelineAsset.Create(data);
                    AssetDatabase.CreateAsset(urp,path);
                }
                GraphicsSettings.defaultRenderPipeline=urp;
            }
            if (QualitySettings.renderPipeline && !(QualitySettings.renderPipeline is UniversalRenderPipelineAsset))
                throw new InvalidOperationException("Current quality profile overrides URP.");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(Root+"/Shaders/ChameleonMorph.shader");
            if (!shader) throw new InvalidOperationException("Morph shader missing.");
            var template=Mat("MaskBlend",shader,Color.white);
            var baseline=Mat("CapsuleSkin",shader,new Color(0.52f,0.78f,0.41f,1f));
            var ground=Mat("BootGround",Shader.Find("Universal Render Pipeline/Lit"),new Color(0.42f,0.45f,0.39f,1f));
            var config=AssetDatabase.LoadAssetAtPath<CamouflageConfig>(CamouflageSetup.ConfigPath);
            var cfg=new SerializedObject(config);
            cfg.FindProperty("_blendTemplate").objectReferenceValue=template;cfg.ApplyModifiedPropertiesWithoutUndo();
            var root=PrefabUtility.LoadPrefabContents(CamouflageSetup.PlayerPath);
            try
            {
                EyeTrackingSetup.Bind(root);
                CalmnessSetup.BindVisuals(root,baseline);
                var rig=root.GetComponent<ChameleonRig>();
                var skin=root.GetComponent<CamouflageSkin>();
                if (!skin)skin=root.AddComponent<CamouflageSkin>();
                var renderers=root.GetComponentsInChildren<Renderer>(true)
                    .Where(r=>(r is MeshRenderer || r is SkinnedMeshRenderer) && r.gameObject.activeInHierarchy && !EyeTrackingSetup.IsEyeRenderer(r,rig)).ToArray();
                if (renderers.Length==0) throw new InvalidOperationException("No active visual skin renderers found.");
                var capsule=root.transform.Find("CapsuleVisual");
                foreach(var r in renderers)
                    if(capsule && r.transform.IsChildOf(capsule) && r.name=="Body" && IsBuiltin(r.sharedMaterial))
                        r.sharedMaterial=baseline;
                var so=new SerializedObject(skin);
                var slots=so.FindProperty("_renderers");slots.arraySize=renderers.Length;
                for(int i=0;i<renderers.Length;i++)slots.GetArrayElementAtIndex(i).objectReferenceValue=renderers[i];
                var keep=so.FindProperty("_unmaskedMaterials");
                var mats=Enumerable.Range(0,keep.arraySize).Select(i=>keep.GetArrayElementAtIndex(i).objectReferenceValue as Material)
                    .Concat(renderers.SelectMany(r=>r.sharedMaterials).Where(EyeTrackingSetup.IsAuthoredEyeMaterial))
                    .Where(m=>m).Distinct().ToArray();
                keep.arraySize=mats.Length;
                for(int i=0;i<mats.Length;i++)keep.GetArrayElementAtIndex(i).objectReferenceValue=mats[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root,CamouflageSetup.PlayerPath,out var saved);
                if (!saved)throw new InvalidOperationException("Could not save camouflage skin renderer bindings.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var scene=SceneManager.GetSceneByPath(Week1CameraSetup.BootPath);
            bool alreadyOpen=scene.IsValid()&&scene.isLoaded;
            if(!alreadyOpen) scene=EditorSceneManager.OpenScene(Week1CameraSetup.BootPath,OpenSceneMode.Additive);
            try
            {
                var floor=scene.GetRootGameObjects().FirstOrDefault(o=>o.name=="Ground");
                var renderer=floor?floor.GetComponent<Renderer>():null;
                var cam=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Camera>()).SingleOrDefault();
                var sun=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Light>()).FirstOrDefault(l=>l.type==LightType.Directional);
                bool repaint=renderer&&IsBuiltin(renderer.sharedMaterial);
                bool addCam=cam&&!cam.GetComponent<UniversalAdditionalCameraData>();
                bool addSun=sun&&!sun.GetComponent<UniversalAdditionalLightData>();
                if(repaint||addCam||addSun)
                {
                    if(scene.isDirty)throw new InvalidOperationException("Save other Boot edits first.");
                    if(repaint)renderer.sharedMaterial=ground;
                    if(addCam)cam.GetUniversalAdditionalCameraData();
                    if(addSun)sun.gameObject.AddComponent<UniversalAdditionalLightData>();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene,Week1CameraSetup.BootPath))throw new Exception("Could not save URP scene settings.");
                }
            }
            finally{if(!alreadyOpen)EditorSceneManager.CloseScene(scene,true);}
            AssetDatabase.SaveAssets();
            if (ShaderUtil.GetShaderMessages(shader).Any(x=>x.severity.ToString()=="Error")) throw new Exception("Shader import reported an error.");
            Debug.Log("[Camo] URP pipeline and renderer, Boot materials, body bindings and shader template ready.");
        }

        private static bool IsBuiltin(Material m)
        {
            if(!m)return true;
            var path=AssetDatabase.GetAssetPath(m);
            return path=="Resources/unity_builtin_extra" || path=="Library/unity default resources" || m.name=="Default-Material" && string.IsNullOrEmpty(path);
        }
        private static void EnsureFolder(string name)
        {
            if(!AssetDatabase.IsValidFolder(Root+"/"+name) && string.IsNullOrEmpty(AssetDatabase.CreateFolder(Root,name)))
                throw new Exception("Could not create "+name);
        }
        private static Material Mat(string name,Shader shader,Color color)
        {
            if(!shader)throw new ArgumentNullException(nameof(shader));
            var path=MaterialsDir+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat)
            {
                mat=new Material(shader){name=name};mat.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(mat,path);
            }
            return mat;
        }
    }
}
