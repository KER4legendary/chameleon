using System;
using Chameleon.Camouflage;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    public static class CalmnessSetup
    {
        private const string Root = "Assets/_Project";
        public const string ConfigPath = Root + "/Configs/Calmness.asset";
        public const string DummyPath = Root + "/Prefabs/DebugThreatDummy.prefab";

        public static CalmnessConfig GetConfig()
        {
            var cfg=AssetDatabase.LoadAssetAtPath<CalmnessConfig>(ConfigPath);
            if(cfg)return cfg;
            if(AssetDatabase.LoadMainAssetAtPath(ConfigPath))throw new InvalidOperationException("Unexpected asset at "+ConfigPath);
            cfg=ScriptableObject.CreateInstance<CalmnessConfig>();
            AssetDatabase.CreateAsset(cfg,ConfigPath);AssetDatabase.SaveAssets();return cfg;
        }

        internal static void Bind(GameObject root)
        {
            // Hidden + held breath is only 0.30 m/s: a nonzero per-move cutoff drops valid steps at high FPS.
            root.GetComponent<CharacterController>().minMoveDistance=0f;
            var meter=root.GetComponent<ChameleonCalmness>();
            if(!meter)meter=root.AddComponent<ChameleonCalmness>();
            var serialized=new SerializedObject(meter);
            serialized.FindProperty("_config").objectReferenceValue=GetConfig();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var camouflage=new SerializedObject(root.GetComponent<ChameleonCamouflage>());
            var source=camouflage.FindProperty("_calmnessSource");
            if(source.objectReferenceValue && source.objectReferenceValue!=meter)
                throw new InvalidOperationException("Player already has another calmness provider; keeping its reference.");
            source.objectReferenceValue=meter;
            camouflage.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void BindVisuals(GameObject root, Material skin)
        {
            if (!root.GetComponent<ChameleonTailTwitch>()) root.AddComponent<ChameleonTailTwitch>();
            if (!root.GetComponent<Chameleon.UI.CalmnessHud>()) root.AddComponent<Chameleon.UI.CalmnessHud>();
            var rig = root.GetComponent<Chameleon.Players.ChameleonRig>();
            if (!rig || !rig.IsValid()) throw new InvalidOperationException("Bind the six tail joints first.");
            var fallback = root.transform.Find("CapsuleVisual");
            if (!fallback || !rig.Tail[0].IsChildOf(fallback)) return; // Real skinned rigs already supply the mesh.
            const float rootRadius = .105f, tipRadius = .032f, overlap = 1.24f;
            for (int i = 0; i < rig.Tail.Count; i++)
            {
                var joint = rig.Tail[i];
                if (joint.Find("FallbackTailLink")) continue; // Do not replace existing or artist-edited visuals.
                Vector3 delta = i + 1 < rig.Tail.Count
                    ? joint.InverseTransformPoint(rig.Tail[i + 1].position)
                    : joint.InverseTransformVector(joint.position - rig.Tail[i - 1].position);
                if (delta.sqrMagnitude < 1e-8f) throw new InvalidOperationException("Zero-length capsule tail segment.");
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "FallbackTailLink";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                var t = go.transform;
                t.SetParent(joint, false);
                t.localPosition = .5f * delta;
                t.localRotation = Quaternion.FromToRotation(Vector3.forward, delta.normalized);
                float radius = Mathf.Lerp(rootRadius, tipRadius, i / (float)(rig.Tail.Count - 1));
                t.localScale = new Vector3(2f * radius, 2f * radius, delta.magnitude * overlap);
                go.GetComponent<MeshRenderer>().sharedMaterial = skin;
            }
        }
        [MenuItem("Chameleon/Week 1/Prepare Calmness and Debug Dummy")]
        public static void Prepare()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use in Edit Mode.");
            var cfg=GetConfig();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath))return;
            if(AssetDatabase.LoadMainAssetAtPath(DummyPath))throw new InvalidOperationException("Unexpected asset at "+DummyPath);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)throw new InvalidOperationException("URP/Lit is required.");
            string matPath=Root+"/Materials/DebugThreatDummy.mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(!mat)
            {
                if(AssetDatabase.LoadMainAssetAtPath(matPath))throw new InvalidOperationException("Unexpected material asset.");
                mat=new Material(shader){name="DebugThreatDummy"};
                mat.SetColor("_BaseColor",new Color(.97f,.46f,.09f));AssetDatabase.CreateAsset(mat,matPath);
            }
            var go=new GameObject("DebugThreatDummy");
            try
            {
                var body=GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name="Debug body";body.transform.SetParent(go.transform,false);body.transform.localPosition=Vector3.up*.92f;
                body.transform.localScale=new Vector3(.7f,.92f,.7f);Object.DestroyImmediate(body.GetComponent<Collider>());
                body.GetComponent<MeshRenderer>().sharedMaterial=mat;
                var point=new GameObject("AimPoint");point.transform.SetParent(go.transform,false);point.transform.localPosition=Vector3.up*1.6f;
                var dummy=go.AddComponent<DebugThreatDummy>();var so=new SerializedObject(dummy);
                so.FindProperty("_config").objectReferenceValue=cfg;so.FindProperty("_aimPoint").objectReferenceValue=point.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(go,DummyPath,out bool saved);
                if(!saved)throw new InvalidOperationException("Failed to save optional debug dummy.");
            }
            finally{Object.DestroyImmediate(go);}
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Chameleon/Week 1/Add Debug Threat Dummy to Current Scene")]
        public static void AddToScene()
        {
            Prepare();
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance,"Add optional debug threat");
            instance.transform.position=GetConfig().DebugCenterOffset;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            Selection.activeGameObject=instance;
        }
    }
}
