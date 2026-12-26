using System;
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
    internal static class EyePoseCheck
    {
        private const string Key="Chameleon.Eyes.PoseTest";
        private static ThreatSource _target; private static Mouse _mouse;
        private static InputSettings.BackgroundBehavior _previousBackground;
        private static InputSettings.EditorInputBehaviorInPlayMode _previousEditor;
        private static Quaternion _left,_right,_restLeft,_restRight,_bodyRotation;
        private static Vector3 _bodyScale,_rootPosition,_lastIdlePosition; private static float _when,_stableSince = -1f;

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Requires batch mode.");
            EyeTrackingSetup.Apply();var cfg=EyeTrackingSetup.GetConfig();Geometry(cfg);
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            SessionState.SetFloat(Key+".Deadline",(float)EditorApplication.timeSinceStartup+80f);
            Next(1);Watch();EditorApplication.EnterPlaymode();
        }
        private static void Check(bool yes,string s){if(!yes)throw new Exception(s);}
        internal static void CheckPlayer(GameObject player)
        {
            var tracker = player.GetComponent<ChameleonEyeTracking>();
            Check(tracker && tracker.Config, "Missing eye tracking");
            var rig = player.GetComponent<ChameleonRig>();
            var head = new SerializedObject(player.GetComponent<CharacterStride>()).FindProperty("_head").objectReferenceValue;
            Check(rig.EyeL.parent == head && rig.EyeR.parent == head, "Eyes must follow the animated head");
            var settings = new SerializedObject(tracker);
            var parent = new GameObject("Eye pose check");
            try
            {
                parent.transform.localScale = new Vector3(.9f, 1.15f, 1.02f);
                foreach (var source in new[] { rig.EyeL, rig.EyeR })
                {
                    string side = source == rig.EyeL ? "_left" : "_right";
                    var forward = settings.FindProperty(side + "Forward").vector3Value;
                    var up = settings.FindProperty(side + "Up").vector3Value;
                    var eye = new GameObject(side).transform;
                    eye.SetParent(parent.transform, false);
                    eye.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
                    var pose = new EyeAimPose(eye, forward, up, true);
                    for (int i = 0; i < 100; ++i)
                    {
                        parent.transform.rotation = Quaternion.Euler(i, i * 7, -i);
                        var target = parent.transform.TransformPoint(source.localPosition + Vector3.up * 2 + Vector3.forward);
                        pose.Step(target, tracker.Config, 2, false);
                        var limit = Quaternion.Euler(-tracker.Config.MaxPitchDegrees, 0, 0) * Vector3.forward;
                        Check(Vector3.Angle(eye.localRotation * forward, limit) < .1f, "Pupil pitch in head space");
                        var locked = new StealthPose().Change(true, false, pose.Angles, pose.Angles);
                        pose.FreezeAt(locked.Left, tracker.Config);
                        pose.Step(null, tracker.Config, 1, true);
                        Check(Vector3.Angle(eye.localRotation * forward, limit) < .1f, "Replicated lock");
                        pose.Restore();
                        Check(eye.localPosition == source.localPosition &&
                            Quaternion.Angle(eye.localRotation, source.localRotation) < .1f, "Eye pose drift");
                    }
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        private static void Geometry(EyeTrackingConfig cfg)
        {
            var head=new GameObject("rotated scaled test head");
            try
            {
                head.transform.SetPositionAndRotation(new Vector3(3,5,-2),Quaternion.Euler(22,107,-31));
                head.transform.localScale=new Vector3(.82f,1.31f,1.08f);
                for(int side=-1;side<=1;side+=2)
                {
                    var eye=new GameObject("optical axes").transform;eye.SetParent(head.transform,false);
                    eye.localPosition=new Vector3(.36f*side,.13f,.19f);var pivot=eye.localPosition;
                    var rest=eye.localRotation=Quaternion.Euler(12*side,26*side,19);
                    var fwd=side<0?Vector3.right:Vector3.up;var up=side<0?Vector3.up:Vector3.back;
                    var basis=Quaternion.LookRotation(fwd,up);
                    var pose=new EyeAimPose(eye,fwd,up);
                    Vector3 Target(float yaw,float pitch)=>head.transform.TransformPoint(pivot + rest*basis*Quaternion.Euler(-pitch,yaw,0)*Vector3.forward*3f);
                    for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2)
                    {
                        pose.Step(Target(sx*120f,sy*64f),cfg,2f,false);
                        var expected=new Vector2(sx*60,sy*30);Check(Vector2.Distance(pose.Angles,expected)<.01f,"Independent yaw/pitch clamp");
                        var dir=(Target(expected.x,expected.y)-eye.position).normalized;
                        Check(Vector3.Angle(eye.TransformVector(fwd),dir)<.08f,"Optical axes or head-space clamp incorrect");
                    }
                    var frozen=eye.localRotation;head.transform.rotation*=Quaternion.Euler(-29,48,17);
                    eye.localRotation=rest;pose.Step(Target(-42,14),cfg,.2f,true);
                    Check(Quaternion.Angle(frozen,eye.localRotation)<.08f,"Held local orientation not preserved under head movement");
                    pose.Step(Target(-42,14),cfg,.01f,false);
                    Check(Quaternion.Angle(frozen,eye.localRotation)<3.1f,"Release snapped");
                    pose.Step(Target(-42,14),cfg,2f,false);
                    Check(Vector3.Angle(eye.TransformVector(fwd),Target(-42,14)-eye.position)<.08f,"Tracking after head rotation");
                    pose.Step(null,cfg,2f,false);
                    Check(Quaternion.Angle(eye.localRotation,rest)<.08f&&eye.localPosition==pivot,"Neutral must restore rest without moving pivot");
                }
            }
            finally{Object.DestroyImmediate(head);}
            Debug.Log("[Eyes] Geometry PASS: both optical bases, four signed clamp corners, rotated & nonuniformly scaled parent, true frozen local orientation, smooth release and neutral.");
        }
        [InitializeOnLoadMethod]private static void Watch(){if(Application.isBatchMode){EditorApplication.update-=Tick;EditorApplication.update+=Tick;}}
        private static void Tick()
        {
            int phase=SessionState.GetInt(Key,0);if(phase==0)return;
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".Deadline",0f))throw new TimeoutException("Phase "+phase);
                if(!EditorApplication.isPlaying||Time.frameCount<1)return;
                var nm=NetworkManager.Singleton;if(!nm)return;
                if(phase==1){nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",0,"127.0.0.1");Check(nm.StartHost(),"host");Next(2);return;}
                var obj=nm.LocalClient?.PlayerObject;if(!obj)return;
                var rig=obj.GetComponent<ChameleonRig>();var eyes=obj.GetComponent<ChameleonEyeTracking>();
                var motion=obj.GetComponent<ChameleonController>();var camo=obj.GetComponent<ChameleonCamouflage>();
                var worldTime=Time.realtimeSinceStartup;
                if(phase==2 && motion.LocalInput!=null && obj.GetComponent<CharacterController>().isGrounded)
                {
                    // Observe the natural idle baseline after spawning, before any ThreatSource exists.
                    if(_stableSince<0f || Vector3.Distance(_lastIdlePosition,obj.transform.position)>.0005f)
                    {
                        _lastIdlePosition=obj.transform.position; _stableSince=worldTime; return;
                    }
                    if(worldTime-_stableSince<.4f)return;
                    var skin=obj.GetComponentInChildren<SkinnedMeshRenderer>();
                    Check(eyes && eyes.Config && skin && rig.IsValid(),"Eye bindings/geometry missing.");
                    foreach(var eye in new[]{rig.EyeL,rig.EyeR})
                        Check(Array.IndexOf(skin.bones,eye)>=0 && !eye.GetComponent<Collider>(),"Eye not skinned or has collider.");
                    var so=new SerializedObject(obj.GetComponent<CamouflageSkin>());
                    var keep=so.FindProperty("_unmaskedMaterials");
                    Check(keep.arraySize==2,"Both eye materials must be excluded from camouflage.");
                    for(int i=0;i<keep.arraySize;i++)
                    {
                        var mat=keep.GetArrayElementAtIndex(i).objectReferenceValue as Material;
                        Check(EyeTrackingSetup.IsAuthoredEyeMaterial(mat) && Array.IndexOf(skin.sharedMaterials,mat)>=0,
                            "Incorrect protected eye material.");
                    }
                    _restLeft=rig.EyeL.localRotation;_restRight=rig.EyeR.localRotation;_bodyRotation=rig.Torso.localRotation;
                    _bodyScale=rig.Torso.localScale;_rootPosition=obj.transform.position;
                    _target=new GameObject("runtime threat").AddComponent<ThreatSource>();
                    _target.transform.position=(rig.EyeL.position+rig.EyeR.position)*.5f+obj.transform.forward*.2f;
                    Next(3);
                }
                else if(phase==3 && eyes.LeftAngles.x>8 && eyes.RightAngles.x< -8)
                {
                    _previousBackground=InputSystem.settings.backgroundBehavior;_previousEditor=InputSystem.settings.editorInputBehaviorInPlayMode;
                    InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    _mouse=InputSystem.AddDevice<Mouse>();InputSystem.QueueStateEvent(_mouse,new MouseState().WithButton(MouseButton.Right));Next(4);
                }
                else if(phase==4 && motion.LocalInput.HoldEyesHeld)
                {
                    _left=rig.EyeL.localRotation;_right=rig.EyeR.localRotation;
                    _target.transform.position=rig.EyeR.position+obj.transform.TransformVector(new Vector3(3,3,1));_when=worldTime;Next(5);
                }
                else if(phase==5 && worldTime-_when>.32f)
                {
                    Check(Quaternion.Angle(_left,rig.EyeL.localRotation)<.08f&&Quaternion.Angle(_right,rig.EyeR.localRotation)<.08f,"RMB did not freeze eye bones");
                    InputSystem.QueueStateEvent(_mouse,new MouseState());Next(6);
                }
                else if(phase==6 && Vector2.Distance(eyes.LeftAngles,new Vector2(60,30))<.06f && Vector2.Distance(eyes.RightAngles,new Vector2(60,30))<.06f)
                {
                    Check(Quaternion.Angle(_left,rig.EyeL.localRotation)>10f,"Release did not reacquire");
                    _target.enabled=false;Next(7);
                }
                else if(phase==7 && eyes.LeftAngles.sqrMagnitude<.00001f && eyes.RightAngles.sqrMagnitude<.00001f)
                {
                    Check(Quaternion.Angle(_restLeft,rig.EyeL.localRotation)<.08f && Quaternion.Angle(_restRight,rig.EyeR.localRotation)<.08f,"No target did not restore eye bones");
                    var rootDelta=obj.transform.position-_rootPosition;var torsoDelta=Quaternion.Angle(_bodyRotation,rig.Torso.localRotation);
                    var scaleDelta=Vector3.Distance(_bodyScale,rig.Torso.localScale);
                    Debug.Log($"[Eyes] Idle root from {_rootPosition.ToString("F4")} to {obj.transform.position.ToString("F4")}; torso delta={torsoDelta:F4} degrees, scale delta={scaleDelta:F4}, state={camo.State}");
                    Check(torsoDelta<.08f,"Torso rotation changed: "+torsoDelta);
                    Check(scaleDelta<.00001f,"Torso scale changed: "+scaleDelta);
                    Check(rootDelta.magnitude<.025f,"Root delta: "+rootDelta.ToString("F4"));
                    Check(camo.State==CamoState.Normal,"Unexpected camouflage change: "+camo.State);
                    nm.Shutdown();Debug.Log("[Eyes] Boot host PASS: independent convergence, real RMB freezes moving-target gaze, release tracks to yaw 60 pitch 30, source disable restores rest. Player/torso unchanged; skinned eyes/pupils, no colliders, excluded from morph.");Finish(0);
                }
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        private static void Next(int n)=>SessionState.SetInt(Key,n);
        private static void Finish(int result)
        {
            if(_mouse!=null){InputSystem.RemoveDevice(_mouse);_mouse=null;InputSystem.settings.backgroundBehavior=_previousBackground;InputSystem.settings.editorInputBehaviorInPlayMode=_previousEditor;}
            SessionState.EraseInt(Key);EditorApplication.update-=Tick;EditorApplication.Exit(result);
        }
    }
}
