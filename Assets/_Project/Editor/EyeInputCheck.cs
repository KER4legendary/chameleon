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
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    internal static class EyeInputCheck
    {
        private const string Key = "Chameleon.Eyes.ContractTest";
        private static int _count, _releasedCount, _frame;
        private static Mouse _mouse;
        private static InputSettings.BackgroundBehavior _oldBackground;
        private static InputSettings.EditorInputBehaviorInPlayMode _oldEditor;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Requires batch mode.");
            var cfg = EyeTrackingSetup.GetConfig();
            if (cfg.MaxYawDegrees != 60f || cfg.MaxPitchDegrees != 30f || cfg.TurnDegreesPerSecond != 240f)
                throw new Exception("Test expects the default eye config.");
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            SessionState.SetFloat(Key+".Deadline", (float)EditorApplication.timeSinceStartup + 70f);
            Next(1); Watch(); EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        private static void Watch()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        private static void Check(bool yes,string s) { if (!yes) throw new Exception(s); }

        private static void VerifySelector()
        {
            Vector3 at = Vector3.one * 1250f;
            var near = new GameObject("near").AddComponent<ThreatSource>();
            var far = new GameObject("far").AddComponent<ThreatSource>();
            near.transform.position=at+Vector3.right; far.transform.position=at+Vector3.right*3f;
            var tip = new GameObject("aim point").transform;
            tip.SetParent(far.transform,false); tip.position=at+Vector3.up*.25f;
            var so=new SerializedObject(far);so.FindProperty("_aimPoint").objectReferenceValue=tip;so.ApplyModifiedPropertiesWithoutUndo();
            Check(LocalThreats.TryGetCurrent(at,out var pick)&&ReferenceEquals(pick,far)&&far.AimPoint==tip,"Optional world aim point");
            LocalThreats.SetOverride(near);
            Check(LocalThreats.TryGetCurrent(at,out pick)&&ReferenceEquals(pick,near),"Local override");
            near.enabled=false;
            Check(LocalThreats.TryGetCurrent(at,out pick)&&ReferenceEquals(pick,far),"Disabled override must fall back");
            Object.DestroyImmediate(far.gameObject);
            Check(!LocalThreats.TryGetCurrent(at,out _),"No threat must return none");
            near.enabled=true;
            Check(LocalThreats.TryGetCurrent(at,out pick)&&ReferenceEquals(pick,near),"Re-enabled source");
            LocalThreats.SetOverride(near); Object.DestroyImmediate(near.gameObject);
            Check(!LocalThreats.TryGetCurrent(at,out _),"Destroyed override must be removed");
        }
        private static void Tick()
        {
            var phase=SessionState.GetInt(Key,0); if (phase==0) return;
            try
            {
                if (EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".Deadline",0f))
                    throw new TimeoutException("Timed out in phase "+phase+", holds="+_count);
                if (!EditorApplication.isPlaying || Time.frameCount<1) return;
                var nm=NetworkManager.Singleton; if (!nm) return;
                if (phase==1)
                {
                    VerifySelector();
                    nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",0,"127.0.0.1");
                    Check(nm.StartHost(),"Local test host could not start");Next(2);return;
                }
                var obj=nm.LocalClient?.PlayerObject; if (!obj) return;
                var camo=obj.GetComponent<ChameleonCamouflage>();
                var input=obj.GetComponent<ChameleonController>().LocalInput; if(input==null) return;
                if (phase==2)
                {
                    Week1InputCheck.VerifyActions();
                    _oldBackground=InputSystem.settings.backgroundBehavior; _oldEditor=InputSystem.settings.editorInputBehaviorInPlayMode;
                    InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    _mouse=InputSystem.AddDevice<Mouse>();
                    _count=0;camo.EyesHoldRequested+=OnHold;
                    InputSystem.QueueStateEvent(_mouse,new MouseState().WithButton(MouseButton.Right));
                    Next(3);
                }
                else if (phase==3 && _count>=4)
                {
                    Check(input.HoldEyesHeld&&!input.MaskPressed&&!input.CancelMaskPressed,"RMB conflicted with mask inputs");
                    InputSystem.QueueStateEvent(_mouse,new MouseState());Next(4);
                }
                else if (phase==4 && !input.HoldEyesHeld)
                {
                    _releasedCount=_count;_frame=Time.frameCount;Next(5);
                }
                else if (phase==5 && Time.frameCount>=_frame+4)
                {
                    Check(_releasedCount==_count && camo.State==CamoState.Normal,"RMB did not release cleanly");
                    camo.EyesHoldRequested-=OnHold;nm.Shutdown();
                    Debug.Log("[Eyes] Stage 1 PASS: optional aim point, nearest, override, disable, destroy, re-enable, none; real owner RMB -> ICamouflage.HoldEyes on "+_count+" frames then no calls on release; no morph input.");Finish(0);
                }
            }
            catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        private static void OnHold()=>_count++;
        private static void Next(int n)=>SessionState.SetInt(Key,n);
        private static void Finish(int result)
        {
            if(_mouse!=null) {InputSystem.RemoveDevice(_mouse);_mouse=null;InputSystem.settings.backgroundBehavior=_oldBackground; InputSystem.settings.editorInputBehaviorInPlayMode=_oldEditor;}
            SessionState.EraseInt(Key);EditorApplication.update-=Tick;EditorApplication.Exit(result);
        }
    }
}
