using System;
using Chameleon.Camouflage;
using Chameleon.Players;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Chameleon.EditorTools
{
    internal static class CalmnessThreatCheck
    {
        private const string Key="Chameleon.Calmness.ThreatCheck";
        private static DebugThreatDummy _dummy;
        private static Proxy _proxy;
        private static Vector3 _center;
        private static float _start,_minX,_maxX;
        private static int _samples;

        // A plain C# adapter models a future hunter without referencing ThreatSource/MonoBehaviour.
        private sealed class Proxy : IThreatSource, IDisposable
        {
            public Vector3 Position { get; set; }
            public bool IsSuspicious { get; set; }
            public Proxy(Vector3 pos,bool suspicious){Position=pos;IsSuspicious=suspicious;LocalThreats.Register(this);}
            public void Dispose()=>LocalThreats.Unregister(this);
        }
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run the check in batch mode.");
            CalmnessSetup.Prepare();var cfg=CalmnessSetup.GetConfig();var at=cfg.DebugCenterOffset;
            Check(Mathf.Approximately(cfg.Radius,6f)&&Mathf.Approximately(cfg.DrainRate,.18f)&&Mathf.Approximately(cfg.RecoveryRate,.12f)&&Mathf.Approximately(cfg.BreathMoveMultiplier,.3f),"Default calmness configuration");
            for(int i=0;i<5;i++)
            {
                float sign=i==1?1f:i==3?-1f:0f;
                Check(Vector3.Distance(DebugThreatDummy.PositionAt(at,cfg.DebugPeriod*i*.25,cfg),at+Vector3.right*(sign*cfg.DebugAmplitude))<.0001f,"Sine phase "+i);
            }
            var scene=EditorSceneManager.OpenScene(Week1CameraSetup.BootPath);
            foreach(var root in scene.GetRootGameObjects())Check(!root.GetComponentInChildren<DebugThreatDummy>(true),"Production Boot unexpectedly has a dummy.");
            SessionState.SetFloat(Key+".Deadline",(float)EditorApplication.timeSinceStartup+80f);
            Next(1);Watch();EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]private static void Watch(){if(Application.isBatchMode){EditorApplication.update-=Tick;EditorApplication.update+=Tick;}}
        private static void Check(bool state,string message){if(!state)throw new Exception(message);}
        private static void Tick()
        {
            int p=SessionState.GetInt(Key,0);if(p==0)return;
            try
            {
                if(EditorApplication.timeSinceStartup>SessionState.GetFloat(Key+".Deadline",0f))throw new TimeoutException("Step "+p);
                if(!EditorApplication.isPlaying||Time.frameCount<1)return;
                var nm=NetworkManager.Singleton;if(!nm)return;
                if(p==1)
                {
                    var origin=Vector3.one*1400;
                    var marker=new GameObject("regular distant marker").AddComponent<ThreatSource>();
                    marker.transform.position=origin+Vector3.right*4;
                    using(var fake=new Proxy(origin+Vector3.right,true))
                    {
                        LocalThreats.Register(fake);LocalThreats.SetOverride(marker);
                        Check(LocalThreats.TryGetCurrent(origin,out var eye)&&ReferenceEquals(eye,marker),"Gaze override lost");
                        Check(LocalThreats.TryGetNearest(origin,out var close)&&ReferenceEquals(close,fake)&&close.IsSuspicious,"Independent nearest provider or suspicious flag lost");
                        fake.IsSuspicious=false;
                        Check(LocalThreats.TryGetNearest(origin,out close)&&ReferenceEquals(close,fake)&&!close.IsSuspicious,"Flag must not forbid proximity");
                        marker.enabled=false;Check(LocalThreats.TryGetCurrent(origin,out eye)&&ReferenceEquals(eye,fake),"Disabled override fallback");
                        LocalThreats.SetOverride(fake);
                    }
                    Check(!LocalThreats.TryGetCurrent(origin,out _)&&!LocalThreats.TryGetNearest(origin,out _),"Idempotent removal after double registration");
                    Object.DestroyImmediate(marker.gameObject);
                    nm.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",0,"127.0.0.1");
                    Check(nm.StartHost(),"Cannot start host");Next(2);return;
                }
                var obj=nm.LocalClient?.PlayerObject;if(!obj)return;var eyes=obj.GetComponent<ChameleonEyeTracking>();
                if(p==2)
                {
                    var cfg=CalmnessSetup.GetConfig();_center=cfg.DebugCenterOffset;
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(CalmnessSetup.DummyPath);
                    _dummy=Object.Instantiate(prefab,_center,Quaternion.identity).GetComponent<DebugThreatDummy>();
                    Check(_dummy&&_dummy.Config==cfg&&!_dummy.GetComponent<NetworkObject>(),"Prefab must be configured and local.");
                    _start=Time.realtimeSinceStartup;_minX=float.PositiveInfinity;_maxX=float.NegativeInfinity;_samples=0;Next(3);
                }
                else if(p==3)
                {
                    // Editor callback may sample the preceding completed Player frame.
                    if(Time.realtimeSinceStartup-_start<.15f)return;
                    float expected=DebugThreatDummy.PositionAt(_center,nm.ServerTime.Time,_dummy.Config).x;
                    Check(Mathf.Abs(_dummy.transform.position.x-expected)<.9f,"Live sine does not follow NGO clock");
                    Check(LocalThreats.TryGetNearest(_dummy.Position,out var near)&&ReferenceEquals(near,_dummy),"Dummy not registered");
                    _minX=Mathf.Min(_minX,_dummy.transform.position.x);_maxX=Mathf.Max(_maxX,_dummy.transform.position.x);_samples++;
                    if(Time.realtimeSinceStartup-_start<1.4f || _samples<5 || _maxX-_minX<.1f)return;
                    var span=_maxX-_minX;_dummy.enabled=false;Check(!LocalThreats.TryGetNearest(_center,out _),"Disabled dummy stayed in registry");
                    Object.Destroy(_dummy.gameObject);_dummy=null;_proxy=new Proxy(obj.transform.position+new Vector3(15,1.5f,20),true);
                    LocalThreats.SetOverride(_proxy);Debug.Log($"[Calmness] Debug mannequin actual motion span={span:F3}m from server time, no network object.");Next(4);
                }
                else if(p==4 && eyes.LeftAngles.x>25f && eyes.RightAngles.x>25f)
                {_proxy.Position=obj.transform.position+new Vector3(-15,1.5f,20);Next(5);}
                else if(p==5 && eyes.LeftAngles.x< -25f && eyes.RightAngles.x< -25f)
                {_proxy.Dispose();_proxy=null;Next(6);}
                else if(p==6 && eyes.LeftAngles.sqrMagnitude<.0001f&&eyes.RightAngles.sqrMagnitude<.0001f)
                {nm.Shutdown();Debug.Log("[Calmness] Stage 1 PASS: generic non-Unity hunter adapter, override vs nearest, lifetime/duplicates, suspicious flag, sine prefab, both actual eyes reacquire and return to rest; production Boot unchanged.");Finish(0);}
            }catch(Exception e){Debug.LogException(e);Finish(1);}
        }
        private static void Next(int n)=>SessionState.SetInt(Key,n);
        private static void Finish(int result){_proxy?.Dispose();_proxy=null;SessionState.EraseInt(Key);EditorApplication.update-=Tick;EditorApplication.Exit(result);}
    }
}
