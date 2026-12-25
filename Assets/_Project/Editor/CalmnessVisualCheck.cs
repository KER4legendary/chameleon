using System;
using System.IO;
using System.Linq;
using Chameleon.Camouflage;
using Chameleon.Players;
using Chameleon.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Chameleon.EditorTools
{
    internal static class CalmnessVisualCheck
    {
        private const string Pending = "Chameleon.Calmness.VisualCheck";
        private static readonly Quaternion[] Rest = new Quaternion[6];
        private static readonly Vector3[] Offsets = new Vector3[6];
        private static readonly float[] Peak = new float[6];
        private static float _quiet, _lowest, _highest, _previous;
        private static int _crossings;
        private static double _start;
        private static Vector3 _root;
        private static Quaternion _yaw, _torso;
        private static Threat _threat;
        private sealed class Threat : IThreatSource
        {
            public CharacterController Motor;
            public Vector3 Position => Motor.bounds.center;
            public bool IsSuspicious => false;
        }
        private static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);}
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run the visual fixture in a graphics-enabled batch editor.");
            CamouflageVisualSetup.Apply();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(CamouflageSetup.PlayerPath);
            var cfg=asset.GetComponent<ChameleonCalmness>().Config;
            Check(Mathf.Approximately(ChameleonTailTwitch.TipAmplitude(1f,cfg),0f) &&
                Mathf.Approximately(ChameleonTailTwitch.TipAmplitude(cfg.CalmThreshold,cfg),cfg.CalmTipDegrees) &&
                Mathf.Approximately(ChameleonTailTwitch.TipAmplitude(cfg.NervousThreshold,cfg),cfg.NervousTipDegrees) &&
                Mathf.Approximately(ChameleonTailTwitch.TipAmplitude(0f,cfg),cfg.MaxTipDegrees),"Tail amplitude breakpoints");
            Check(CalmnessHud.FillColor(0,cfg)==cfg.NervousColor && CalmnessHud.FillColor(.5f,cfg)==cfg.MidColor && CalmnessHud.FillColor(1,cfg)==cfg.CalmColor,"HUD ramp");
            Check(asset.GetComponentInChildren<CharacterController>(true)==asset.GetComponent<CharacterController>(),"Root motor");
            var rig=asset.GetComponent<ChameleonRig>();Check(rig.IsValid(),"Tail rig");
            var renderer=asset.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach(var t in rig.Tail)
                Check(renderer && renderer.bones.Contains(t) && !t.GetComponent<Collider>() && !t.GetComponent<NetworkObject>(),
                    "Missing skinned tail bone or unexpected collider/network object");
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            SessionState.SetFloat(Pending+".Deadline",(float)EditorApplication.timeSinceStartup+80f);
            Next(1);Watch();EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]private static void Watch(){if(Application.isBatchMode){EditorApplication.update-=Tick;EditorApplication.update+=Tick;}}
        private static void Next(int p)=>SessionState.SetInt(Pending,p);
        private static float Angle(Transform t, Quaternion rest)=>Mathf.DeltaAngle(0f,(Quaternion.Inverse(rest)*t.localRotation).eulerAngles.y);
        private static void Tick()
        {
            int p=SessionState.GetInt(Pending,0);if(p==0)return;
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Pending+".Deadline",0f))throw new TimeoutException("Phase "+p);
                if(!EditorApplication.isPlaying||Time.frameCount<1)return;
                var nm=NetworkManager.Singleton;if(!nm)return;
                if(p==1){nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",0,"127.0.0.1");Check(nm.StartHost(),"Host");Next(2);return;}
                var obj=nm.LocalClient?.PlayerObject;if(!obj)return;
                var rig=obj.GetComponent<ChameleonRig>();var meter=obj.GetComponent<ChameleonCalmness>();
                var mask=obj.GetComponent<ChameleonCamouflage>();var motor=obj.GetComponent<CharacterController>();
                var hud=obj.GetComponent<CalmnessHud>();var twitch=obj.GetComponent<ChameleonTailTwitch>();
                if(p==2 && motor.isGrounded && Time.timeSinceLevelLoad>1.5f)
                {
                    var src=AssetDatabase.LoadAssetAtPath<GameObject>(CamouflageSetup.PlayerPath).GetComponent<ChameleonRig>();
                    for(int i=0;i<6;i++){Rest[i]=src.Tail[i].localRotation;Offsets[i]=src.Tail[i].localPosition;}
                    _root=obj.transform.position;_yaw=obj.transform.rotation;_torso=rig.Torso.localRotation;
                    Check(hud.ShouldDraw && hud.Percent==100 && mask.State==CamoState.Normal,"Initial owner's HUD/state");
                    Capture("normal-green",meter.Calmness,hud.Percent);
                    _threat=new Threat{Motor=motor};LocalThreats.Register(_threat);
                    var vase=GameObject.CreatePrimitive(PrimitiveType.Cube);vase.SetActive(false);
                    vase.transform.position=motor.bounds.center+Vector3.right*1.7f;
                    var m=vase.AddComponent<MaskTarget>();var so=new SerializedObject(m);
                    so.FindProperty("_targetId").ulongValue=9918273;
                    so.FindProperty("_skinMaterial").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/BootGround.mat");
                    so.ApplyModifiedPropertiesWithoutUndo();vase.SetActive(true);Physics.SyncTransforms();mask.TryMorphTo(m);
                    Check(mask.State==CamoState.Morphing,"Morph entry");Next(3);return;
                }
                if(p<3)return;
                var calm=meter.Calmness;var tip=Angle(rig.Tail[5],Rest[5]);
                if(calm>meter.Config.CalmThreshold)_quiet=Mathf.Max(_quiet,Mathf.Abs(tip));
                if(p==3 && mask.State==CamoState.Hidden && calm<=.51f)
                {
                    Check(hud.ShouldDraw && hud.Percent>38 && hud.Percent<54,"Hidden owner's middle-range HUD");
                    Capture("hidden-yellow",calm,hud.Percent);
                    var block=new MaterialPropertyBlock();
                    var skin=obj.GetComponentInChildren<SkinnedMeshRenderer>();
                    var materials=skin.sharedMaterials;
                    Check(materials.Count(EyeTrackingSetup.IsAuthoredEyeMaterial)==2,"Eye preservation");
                    for(int i=0;i<materials.Length;i++)
                    {
                        if(EyeTrackingSetup.IsAuthoredEyeMaterial(materials[i]))continue;
                        skin.GetPropertyBlock(block,i);
                        Check(materials[i]==mask.Config.BlendTemplate && block.GetFloat("_MorphBlend")>.99f,"Mask failed to cover body/tail");
                    }
                    Next(4);
                }
                if(p==4 && calm<=.12f)
                {
                    Check(hud.ShouldDraw && hud.Percent<=12 && mask.State==CamoState.Hidden,"Nervous masked owner HUD");
                    Capture("hidden-red",calm,hud.Percent);
                    _lowest=_highest=_previous=tip;_start=Time.timeAsDouble;Next(5);
                }
                if(p==5)
                {
                    _lowest=Mathf.Min(_lowest,tip);_highest=Mathf.Max(_highest,tip);
                    if(Mathf.Sign(_previous)!=Mathf.Sign(tip))_crossings++;
                    _previous=tip;
                    for(int i=0;i<6;i++)Peak[i]=Mathf.Max(Peak[i],Mathf.Abs(Angle(rig.Tail[i],Rest[i])));
                    if(Time.timeAsDouble-_start<1.3d)return;
                    Check(_quiet<=meter.Config.CalmTipDegrees+.07f && _highest>9f && _lowest< -9f && _crossings>=5,"Amplitude/frequency distinction");
                    for(int i=0;i<6;i++)Check(Peak[i]>2f && rig.Tail[i].localPosition==Offsets[i],"Each pivot rotates without translation");
                    Debug.Log($"[Calmness] Isolation: base/tip={Peak[0]:F3}/{Peak[5]:F3}, root drift={obj.transform.position-_root}, root angle={Quaternion.Angle(_yaw,obj.transform.rotation):F3}, torso angle={Quaternion.Angle(_torso,rig.Torso.localRotation):F3}, colliders={obj.GetComponentsInChildren<Collider>().Length}.");
                    Check(Peak[0]<Peak[5]*.6f && Vector3.Distance(_root,obj.transform.position)<.02f &&
                        Quaternion.Angle(_yaw,obj.transform.rotation)<.01f && Quaternion.Angle(_torso,rig.Torso.localRotation)<.01f &&
                        obj.GetComponentsInChildren<Collider>().Length==1,"Root, torso and collider isolation");
                    twitch.enabled=false;
                    for(int i=0;i<6;i++)Check(Quaternion.Angle(Rest[i],rig.Tail[i].localRotation)<.01f,"No angular drift on disable");
                    Debug.Log($"[Calmness] Tail angles: calm maximum={_quiet:F2} degrees; nervous tip=[{_lowest:F2},{_highest:F2}], sign crossings={_crossings}, segment peaks={string.Join(",",Peak.Select(v=>v.ToString("F2")))}.");
                    LocalThreats.Unregister(_threat);nm.Shutdown();Debug.Log("[Calmness] Stage 3 PASS: six nonphysical visible segments, masked and unmasked, nervous frequency, base weighting, rest restored; owner HUD percentage and color ramp.");Finish(0);
                }
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }

        // Batch has no presented IMGUI surface. Render the real player camera and compare the same frame
        // with/without the triangles weighted to tail bones; the standalone check captures the overlaid HUD.
        private static void Capture(string name,float value,int percent)
        {
            var player=NetworkManager.Singleton.LocalClient.PlayerObject;
            var tail=player.GetComponent<ChameleonRig>().Tail;
            var skin=player.GetComponentInChildren<SkinnedMeshRenderer>();
            var original=skin.sharedMesh;
            var clipped=UnityEngine.Object.Instantiate(original);
            var bones=skin.bones;
            var isTail=original.boneWeights.Select(w=>tail.Contains(bones[w.boneIndex0])).ToArray();
            var camera=Camera.main;
            var request=new UniversalRenderPipeline.SingleCameraRequest();
            var dest=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(640,360,TextureFormat.RGBA32,false);
            var old=RenderTexture.active;request.destination=dest;
            var folder=Path.Combine(Directory.GetCurrentDirectory(),"Logs","calmness-visual");
            Directory.CreateDirectory(folder);
            Color32[] Pixels(bool save)
            {
                RenderPipeline.SubmitRenderRequest(camera,request);RenderTexture.active=dest;
                tex.ReadPixels(new Rect(0,0,640,360),0,0);tex.Apply();
                if(save)File.WriteAllBytes(Path.Combine(folder,"camera-"+name+".png"),tex.EncodeToPNG());
                return tex.GetPixels32();
            }
            try
            {
                Check(RenderPipeline.SupportsRenderRequest(camera,request),"URP camera render unsupported");
                var withTail=Pixels(true);
                for(int slot=0;slot<clipped.subMeshCount;slot++)
                {
                    var indices=original.GetTriangles(slot);
                    var keep=new System.Collections.Generic.List<int>();
                    for(int j=0;j<indices.Length;j+=3)
                    {
                        if(isTail[indices[j]] || isTail[indices[j+1]] || isTail[indices[j+2]]) continue;
                        keep.Add(indices[j]);keep.Add(indices[j+1]);keep.Add(indices[j+2]);
                    }
                    clipped.SetTriangles(keep,slot,false);
                }
                skin.sharedMesh=clipped;
                var without=Pixels(false);
                int seen=0;
                for(int i=0;i<withTail.Length;i++)
                {
                    var a=withTail[i];var b=without[i];
                    if(Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b)>25)seen++;
                }
                Check(seen>10,"Tail not visible from actual orbit camera ("+seen+" pixels)");
                Debug.Log($"[Calmness] GPU {name}: visible tail pixels={seen}, HUD owner value={value:F3}, label={percent}%; device={SystemInfo.graphicsDeviceType}.");
            }
            finally
            {
                skin.sharedMesh=original;
                UnityEngine.Object.DestroyImmediate(clipped);
                RenderTexture.active=old;RenderTexture.ReleaseTemporary(dest);UnityEngine.Object.DestroyImmediate(tex);
            }
        }
        private static void Finish(int result)
        {
            if(_threat!=null)LocalThreats.Unregister(_threat);
            SessionState.EraseInt(Pending);EditorApplication.update-=Tick;EditorApplication.Exit(result);
        }
    }
}