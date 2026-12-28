using System;
using System.Reflection;
using Chameleon.Camouflage;
using Chameleon.Players;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

namespace Chameleon.EditorTools
{
    internal static class CalmnessPlayCheck
    {
        private const string Pending="Chameleon.Calmness.PlayTest";
        private static double _start;
        private static float _atStart, _held, _walk;
        private static Vector3 _walkStart;
        private static Follow _near,_far;
        private static Keyboard _keyboard;
        private static InputSettings.BackgroundBehavior _background;
        private static InputSettings.EditorInputBehaviorInPlayMode _editor;
        private static MaskTarget _vase;
        private sealed class Follow : IThreatSource
        {
            public CharacterController Motor; public float Distance;
            public Vector3 Position => Motor.bounds.center + Vector3.forward * Distance;
            public bool IsSuspicious => false;
        }
        private static void Check(bool yes,string msg){if(!yes)throw new Exception(msg);}
        private static void Near(float actual,float expected,float eps,string s)=>Check(Mathf.Abs(actual-expected)<eps,$"{s}: actual={actual:F5} expected={expected:F5}");
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run the fixture in batch mode.");
            CamouflageSetup.ApplyContracts();var cfg=CalmnessSetup.GetConfig();
            Near(ChameleonCalmness.Advance(.5f,0f,false,.5f,cfg),.41f,.00001f,"Point-blank");
            Near(ChameleonCalmness.Advance(.5f,cfg.Radius*.5f,false,.5f,cfg),.455f,.00001f,"Half radius");
            Near(ChameleonCalmness.Advance(.5f,cfg.Radius,false,.5f,cfg),.56f,.00001f,"Boundary recovers");
            Near(ChameleonCalmness.Advance(.5f,float.PositiveInfinity,false,.5f,cfg),.56f,.00001f,"No threat recovers");
            Near(ChameleonCalmness.Advance(.48f,0f,true,6f,cfg),.48f,.00001f,"Hold near");
            Near(ChameleonCalmness.Advance(.52f,10f,true,6f,cfg),.52f,.00001f,"Hold far");
            Check(ChameleonCalmness.Advance(.1f,0f,false,9f,cfg)==0f && ChameleonCalmness.Advance(.9f,10f,false,9f,cfg)==1f,"Clamp endpoints");
            float chunked=.8f;for(int i=0;i<60;i++)chunked=ChameleonCalmness.Advance(chunked,cfg.Radius*.5f,false,1f/60f,cfg);
            Near(chunked,ChameleonCalmness.Advance(.8f,cfg.Radius*.5f,false,1f,cfg),.00001f,"Frame independence");
            for(int i=0;i<=1000;i++){var v=i/1000f;Near(ChameleonCalmness.Decode(ChameleonCalmness.Encode(v)),v,.5f/255f+.000001f,"Byte precision");}
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            SessionState.SetFloat(Pending+".Deadline",(float)EditorApplication.timeSinceStartup+85f);Next(1);Watch();EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]private static void Watch(){if(Application.isBatchMode){EditorApplication.update-=Tick;EditorApplication.update+=Tick;}}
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
                var cam=obj.GetComponent<ChameleonCamouflage>();var value=obj.GetComponent<ChameleonCalmness>();
                var drive=obj.GetComponent<ChameleonController>();var motor=obj.GetComponent<CharacterController>();var now=Time.timeAsDouble;
                if(p==2 && drive.LocalInput!=null && motor.isGrounded)
                {
                    Near(value.Calmness,1f,.00001f,"Starts calm");Near(((ICamouflage)cam).Calmness,value.Calmness,.00001f,"ICamouflage source");
                    var variable=(NetworkVariable<byte>)typeof(ChameleonCalmness).GetField("_encoded",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(value);
                    Check(variable.CanClientWrite(nm.LocalClientId)&&!variable.CanClientWrite(nm.LocalClientId+1)&&variable.CanClientRead(nm.LocalClientId+1),"Real NGO owner write/everyone read permissions");
                    _background=InputSystem.settings.backgroundBehavior;_editor=InputSystem.settings.editorInputBehaviorInPlayMode;
                    InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    _keyboard=InputSystem.AddDevice<Keyboard>();
                    _near=new Follow{Motor=motor,Distance=value.Config.Radius*.5f};_far=new Follow{Motor=motor,Distance=value.Config.Radius*3f};
                    LocalThreats.Register(_near);LocalThreats.Register(_far);LocalThreats.SetOverride(_far);
                    _start=now;_atStart=cam.Calmness;Next(3);
                }
                else if(p==3 && now-_start>.95d)
                {
                    var rate=(_atStart-cam.Calmness)/(float)(now-_start);
                    Near(rate,value.Config.DrainRate*.5f,.012f,"Measured drain per second at half radius despite distant gaze override");
                    Near(cam.Calmness,value.Calmness,.000001f,"Live interface");Near(ChameleonCalmness.Decode(value.EncodedCalmness),value.Calmness,.0021f,"Replicated byte");
                    Debug.Log($"[Calmness] Measured near drain={rate:F4}/s; owner={value.Calmness:F4}; network byte={value.EncodedCalmness}.");
                    Keys(Key.LeftCtrl,Key.D);Next(4);
                }
                else if(p==4 && value.IsHoldingBreath && drive.Motion.PlanarSpeed>.54f)
                {_start=now;_held=cam.Calmness;_walkStart=obj.transform.position;Next(5);}
                else if(p==5 && now-_start>.36d)
                {
                    Near(cam.Calmness,_held,.000001f,"Frozen during drain");
                    var delta=obj.transform.position-_walkStart;_walk=new Vector2(delta.x,delta.z).magnitude/(float)(now-_start);
                    Debug.Log($"[Calmness] Walk average={_walk:F4}, frame={drive.Motion.PlanarSpeed:F4}, dt={Time.deltaTime:F5}, held={value.IsHoldingBreath}, move={drive.LocalInput.Move}, minMove={motor.minMoveDistance}.");
                    Near(_walk,.6f,.06f,"Physical breath walk");Near(drive.CurrentSpeedMultiplier,.3f,.00001f,"Breath multiplier");
                    _near.Distance=value.Config.Radius;_start=now;Next(6);
                }
                else if(p==6 && now-_start>.36d)
                {
                    Near(cam.Calmness,_held,.000001f,"Frozen during recovery at boundary");
                    LocalThreats.Unregister(_near);LocalThreats.Unregister(_far);Keys();Next(7);
                }
                else if(p==7 && !value.IsHoldingBreath)
                {_start=now;_atStart=cam.Calmness;Next(8);}
                else if(p==8 && now-_start>.4d)
                {
                    var rate=(cam.Calmness-_atStart)/(float)(now-_start);
                    Near(rate,value.Config.RecoveryRate,.018f,"Measured no-threat recovery after release");
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.SetActive(false);go.transform.position=motor.bounds.center+Vector3.forward*2f;
                    _vase=go.AddComponent<MaskTarget>();var so=new SerializedObject(_vase);so.FindProperty("_targetId").ulongValue=8765123;
                    so.FindProperty("_skinMaterial").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/BootGround.mat");
                    so.ApplyModifiedPropertiesWithoutUndo();go.SetActive(true);Physics.SyncTransforms();cam.TryMorphTo(_vase);
                    Check(cam.State==CamoState.Morphing,"Regression: mask entry");
                    Debug.Log($"[Calmness] Measured no-threat recovery={rate:F4}/s, Ctrl froze both directions, unmasked walk={_walk:F3}m/s.");
                    Next(9);
                }
                else if(p==9 && cam.State==CamoState.Hidden)
                {Keys(Key.LeftCtrl,Key.D);_start=now;_walkStart=obj.transform.position;Next(10);}
                else if(p==10 && now-_start>.40d && value.IsHoldingBreath)
                {
                    Near(drive.CurrentSpeedMultiplier,.15f,.00001f,"Hidden and breath multiplication");var delta=obj.transform.position-_walkStart;float average=new Vector2(delta.x,delta.z).magnitude/(float)(now-_start);
                    Near(average,.30f,.045f,"Physical combined walk");
                    Check(cam.State==CamoState.Hidden,"Slow hidden walk should preserve mask");
                    Debug.Log($"[Calmness] Hidden+Ctrl physical walk={average:F3}m/s multiplier={drive.CurrentSpeedMultiplier:F3}.");
                    Keys(Key.LeftCtrl);Next(11);
                }
                else if(p==11 && drive.Motion.PlanarSpeed<.025f)
                {motor.Move(Vector3.up*1.6f);Next(12);}
                else if(p==12 && cam.State==CamoState.Normal)
                {
                    Check(value.IsHoldingBreath&&cam.TargetId==0 && Mathf.Approximately(drive.CurrentSpeedMultiplier,.3f),"External push must break only mask");
                    Keys();nm.Shutdown();Debug.Log("[Calmness] Stage 2 PASS: exact duration/radius/boundary/clamps/byte; actual Boot owner drain, release recovery and Ctrl freeze; NGO write/read permissions; real combined movement; external push breaks hidden while breathing.");Finish(0);
                }
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        private static void Keys(params Key[] keys)=>InputSystem.QueueStateEvent(_keyboard,new KeyboardState(keys));
        private static void Next(int n)=>SessionState.SetInt(Pending,n);
        private static void Finish(int result)
        {
            if(_near!=null)LocalThreats.Unregister(_near);if(_far!=null)LocalThreats.Unregister(_far);
            if(_keyboard!=null){InputSystem.RemoveDevice(_keyboard);_keyboard=null;InputSystem.settings.backgroundBehavior=_background;InputSystem.settings.editorInputBehaviorInPlayMode=_editor;}
            SessionState.EraseInt(Pending);EditorApplication.update-=Tick;EditorApplication.Exit(result);
        }
    }
}
