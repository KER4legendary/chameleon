using System;
using Chameleon.Camouflage;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class CamouflagePlayCheck
    {
        private const string Key = "Chameleon.Camo.TimingTest";
        private static MaskTarget _target;
        private static float _reverseStart;
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run the timing fixture in batch mode.");
            CamouflageSetup.ApplyContracts();
            var cfg = AssetDatabase.LoadAssetAtPath<CamouflageConfig>(CamouflageSetup.ConfigPath);
            var timeline = MorphTimeline.Start(10d, 0f, 1f, cfg.MorphDuration);
            var half = 10d + cfg.MorphDuration * 0.5d;
            var back = MorphTimeline.Start(half, timeline.Sample(half), 0f, cfg.MorphDuration);
            if (Mathf.Abs(timeline.Sample(half)-0.5f)>0.001f || back.Sample(half)!=timeline.Sample(half) ||
                Mathf.Abs(back.Duration-cfg.MorphDuration*0.5f)>0.001f || !timeline.Done(10d+cfg.MorphDuration))
                throw new Exception("Network-time interpolation or reversal duration failed.");
            EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            SessionState.SetInt(Key, 1);
            SessionState.SetFloat(Key+".Deadline", (float)EditorApplication.timeSinceStartup + 75f);
            RegisterCheck();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void RegisterCheck()
        {
            if (!Application.isBatchMode) return;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            var step = SessionState.GetInt(Key, 0);
            if (step == 0) return;
            try
            {
                if (EditorApplication.timeSinceStartup > SessionState.GetFloat(Key+".Deadline", 0f))
                    throw new TimeoutException("Timed out in morph test step " + step);
                if (!EditorApplication.isPlaying || Time.frameCount < 1) return;
                var nm=NetworkManager.Singleton;
                if (!nm) return;
                if (step==1)
                {
                    nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",0,"127.0.0.1");
                    if (!nm.StartHost()) throw new Exception("Local test host could not start.");
                    Next(2); return;
                }
                var obj=nm.LocalClient?.PlayerObject;
                var camo=obj?obj.GetComponent<ChameleonCamouflage>():null;
                if (!camo || !camo.IsSpawned) return;
                if (step==2)
                {
                    var fixture=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    fixture.SetActive(false);
                    fixture.transform.position=obj.GetComponent<CharacterController>().bounds.center+Vector3.right*2f;
                    _target=fixture.AddComponent<MaskTarget>();
                    var so=new SerializedObject(_target);
                    so.FindProperty("_targetId").ulongValue=98317UL;
                    so.FindProperty("_skinMaterial").objectReferenceValue=AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
                    so.ApplyModifiedPropertiesWithoutUndo();
                    fixture.SetActive(true); Physics.SyncTransforms();
                    if (!MaskTargetRegistry.TryResolve(_target.TargetId,out var resolved)||resolved!=_target)
                        throw new Exception("A live target ID did not resolve.");
                    int eyes=0; camo.EyesHoldRequested+=()=>eyes++;
                    camo.HoldEyes();
                    if (eyes!=1||camo.Calmness!=1f) throw new Exception("Eye/calmness integration contract failed.");
                    camo.TryMorphTo(_target);
                    if (camo.State!=CamoState.Morphing||!camo.IsEntering||camo.TargetId!=_target.TargetId) throw new Exception("Entry failed.");
                    Next(3);
                }
                else if (step==3 && camo.Blend>0.22f)
                {
                    _reverseStart=camo.Blend;camo.CancelMask();
                    if (camo.IsEntering||Mathf.Abs(_reverseStart-camo.Blend)>0.001f) throw new Exception("Visible discontinuity on reversal.");
                    camo.CancelMask();Next(4);
                }
                else if (step==4 && camo.State==CamoState.Normal)
                {
                    if (camo.Blend!=0f||camo.TargetId!=0) throw new Exception("Cancelled entry did not restore Normal.");
                    camo.TryMorphTo(_target); Next(5);
                }
                else if (step==5 && camo.State==CamoState.Hidden)
                {
                    if (camo.Blend!=1f||camo.SpeedMultiplier!=camo.Config.HiddenMoveMultiplier) throw new Exception("Hidden movement multiplier failed.");
                    camo.CancelMask();
                    if (camo.State!=CamoState.Morphing||camo.IsEntering||camo.TargetId!=_target.TargetId) throw new Exception("Hidden reverse failed.");
                    Next(6);
                }
                else if (step==6 && camo.State==CamoState.Normal)
                { camo.TryMorphTo(_target); Next(7); }
                else if (step==7 && camo.State==CamoState.Hidden)
                {
                    // Независимое внешнее физическое перемещение: ни Shift, ни WASD не нажаты.
                    obj.GetComponent<CharacterController>().Move(Vector3.up*2f);
                    Next(8);
                }
                else if (step==8 && camo.State==CamoState.Normal)
                {
                    if (camo.Blend!=0f||camo.TargetId!=0||camo.SpeedMultiplier!=1f) throw new Exception("Fast-motion reset was incomplete.");
                    Debug.Log("[Camo] Host Play PASS: network-time entry, continuous reversal, Hidden x0.5, full unmask, uncommanded vertical movement breaks immediately, IDs reset; eye event/calmness contract.");
                    nm.Shutdown(); Finish(0);
                }
            }
            catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        private static void Next(int n)=>SessionState.SetInt(Key,n);
        private static void Finish(int result)
        {
            SessionState.EraseInt(Key);EditorApplication.update-=Tick;
            EditorApplication.Exit(result);
        }
    }
}
