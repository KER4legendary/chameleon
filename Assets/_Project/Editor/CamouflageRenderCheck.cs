using System;
using System.IO;
using System.Linq;
using Chameleon.Camouflage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace Chameleon.EditorTools
{
    internal static class CamouflageRenderCheck
    {
        private const string Key="Chameleon.Camo.GpuCheck";
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run the GPU fixture in batch mode.");
            // Не открываем добавочную сцену рядом с несохранённой Untitled при пакетном запуске.
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            CamouflageVisualSetup.Apply();
            SessionState.SetBool(Key,true);
            SessionState.SetFloat(Key+".Deadline",(float)EditorApplication.timeSinceStartup+80f);
            RegisterCheck(); EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod] private static void RegisterCheck()
        {
            if(!Application.isBatchMode)return;
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        private static void Tick()
        {
            if(!SessionState.GetBool(Key,false))return;
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".Deadline",0f))throw new TimeoutException("No active graphics pipeline.");
                if(!EditorApplication.isPlaying||Time.frameCount<3||!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))return;
                SessionState.EraseBool(Key); EditorApplication.update-=Tick;
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) throw new Exception("No GPU: do not claim a visual pass.");
                RenderFixture(); EditorApplication.Exit(0);
            }
            catch(Exception e){SessionState.EraseBool(Key); EditorApplication.update-=Tick; Debug.LogException(e);EditorApplication.Exit(1);}
        }

        private static void RenderFixture()
        {
            var cfg=AssetDatabase.LoadAssetAtPath<CamouflageConfig>(CamouflageSetup.ConfigPath);
            var template=cfg.BlendTemplate;
            if(!template||!template.shader.isSupported)throw new Exception("Morph shader is not supported on this device.");
            var originalA=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var originalB=new Material(originalA);var target=new Material(originalA);
            var texA=Map(0.22f,0.76f);var texB=Map(0.76f,0.22f);
            var srcColor=new Color(0.95f,0.32f,0.18f);
            originalA.SetColor("_BaseColor",srcColor);originalB.SetColor("_BaseColor",srcColor);
            target.SetColor("_BaseColor",new Color(0.16f,0.34f,0.96f));
            void SetMap(Material m,Texture tex,float x){m.SetTexture("_BaseMap",tex);m.SetTextureScale("_BaseMap",Vector2.zero);m.SetTextureOffset("_BaseMap",new Vector2(x,0.5f));}
            SetMap(originalA,texA,0.75f);SetMap(originalB,texA,0.75f);SetMap(target,texB,0.25f);
            var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.layer=30;cube.transform.position=new Vector3(510f,170f,415f);
            var r=cube.GetComponent<MeshRenderer>();var filter=cube.GetComponent<MeshFilter>();
            var mesh=Object.Instantiate(filter.sharedMesh);var tri=mesh.triangles;mesh.subMeshCount=2;
            mesh.SetTriangles(tri.Take(18).ToArray(),0);mesh.SetTriangles(tri.Skip(18).ToArray(),1);filter.sharedMesh=mesh;
            r.sharedMaterials=new[]{originalA,originalB};
            var block=new MaterialPropertyBlock();int marker=Shader.PropertyToID("_CamoTestMarker");block.SetFloat(marker,17f);r.SetPropertyBlock(block,1);
            var cam=new GameObject("Camo sample camera").AddComponent<Camera>();cam.enabled=false;
            cam.cullingMask=1<<30;cam.orthographic=true;cam.orthographicSize=0.8f;cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=Color.black;cam.allowHDR=false;cam.allowMSAA=false;cam.transform.position=cube.transform.position-Vector3.forward*3f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var light=new GameObject("Camo sample light").AddComponent<Light>();light.type=LightType.Directional;
            light.transform.rotation=Quaternion.identity;light.intensity=2f;light.cullingMask=1<<30;
            var rt=new RenderTexture(64,64,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);rt.Create();
            var read=new Texture2D(64,64,TextureFormat.RGBA32,false,true);
            var folder=Path.Combine(Directory.GetCurrentDirectory(),"Logs","camo-visual");Directory.CreateDirectory(folder);
            Color Capture(string name)
            {
                var old=RenderTexture.active;
                try
                {
                    var request=new UniversalRenderPipeline.SingleCameraRequest {destination=rt};
                    if(!RenderPipeline.SupportsRenderRequest(cam,request)) throw new Exception("Active URP does not support a camera request."); RenderPipeline.SubmitRenderRequest(cam,request);
                    RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,64,64),0,0);read.Apply();
                    if(name!=null)File.WriteAllBytes(Path.Combine(folder,name+".png"),read.EncodeToPNG());
                    return read.GetPixel(32,32);
                }
                finally{RenderTexture.active=old;}
            }

            try
            {
                Color start,mid,end,otherBase,otherTarget;
                using(var bind=new SkinBlendBinding(new Renderer[]{r},template,target))
                {
                    bind.SetBlend(0f); start=Capture("normal");
                    bind.SetBlend(0.5f); mid=Capture("half");
                    bind.SetBlend(1f); end=Capture("hidden");
                }
                if(r.sharedMaterials[0]!=originalA||r.sharedMaterials[1]!=originalB||filter.sharedMesh!=mesh)
                    throw new Exception("Original slots/geometry not restored.");
                block.Clear();r.GetPropertyBlock(block,1);
                if(block.GetFloat(marker)!=17f||originalA.GetColor("_BaseColor")!=srcColor||target.GetTexture("_BaseMap")!=texB)
                    throw new Exception("Property block or shared source material was mutated.");
                SetMap(originalA,texA,0.25f);SetMap(originalB,texA,0.25f);SetMap(target,texB,0.75f);
                using(var bind=new SkinBlendBinding(new Renderer[]{r},template,target))
                {
                    bind.SetBlend(0f);otherBase=Capture(null);
                    bind.SetBlend(1f);otherTarget=Capture(null);
                }
                Debug.Log($"[Camo] GPU pixels start={start}, midpoint={mid}, hidden={end}, UV probes={otherBase}/{otherTarget}; device={SystemInfo.graphicsDeviceType}.");
                if(start.r<=start.b+0.03f||end.b<=end.r+0.03f||mid.b<=start.b+0.015f||mid.r<=end.r+0.015f||
                    Mathf.Abs(start.r-otherBase.r)<0.02f||Mathf.Abs(end.b-otherTarget.b)<0.02f)
                    throw new Exception("GPU pixels do not show independent texture UVs, colors and intermediate blend.");
                if(ShaderUtil.GetShaderMessages(template.shader).Any(x=>x.severity.ToString()=="Error"))
                    throw new Exception("GPU shader compilation error.");
                Debug.Log("[Camo] GPU PASS: two maps with independent UVs, interpolated tint/texture in real URP render, two original material slots/property block restored, unchanged geometry.");
            }
            finally
            {
                Object.DestroyImmediate(cam.gameObject);Object.DestroyImmediate(light.gameObject);Object.DestroyImmediate(cube);
                Object.DestroyImmediate(mesh);Object.DestroyImmediate(originalA);Object.DestroyImmediate(originalB);Object.DestroyImmediate(target);
                Object.DestroyImmediate(texA);Object.DestroyImmediate(texB);Object.DestroyImmediate(read);rt.Release();Object.DestroyImmediate(rt);
            }
        }
        private static Texture2D Map(float a,float b)
        {
            var t=new Texture2D(2,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            t.SetPixels(new[]{new Color(a,a,a),new Color(b,b,b)});t.Apply();return t;
        }
    }
}
