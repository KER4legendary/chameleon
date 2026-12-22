using System;
using Chameleon.Camouflage;
using Chameleon.Players;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    public static class EyeTrackingSetup
    {
        public const string ConfigPath = "Assets/_Project/Configs/EyeTracking.asset";
        private const string MaterialsDir = "Assets/_Project/Materials/";
        private const float WhiteDiameter = 0.30f, PupilDiameter = 0.14f, PupilDepth = 0.055f, PupilOffset = 0.142f;
        [MenuItem("Chameleon/Week 1/Apply Eye Tracking")]
        public static void Apply() => CamouflageVisualSetup.Apply();
        [MenuItem("Chameleon/Week 1/Ensure Eye Tracking Config")]
        public static void EnsureConfig() => GetConfig();

        public static EyeTrackingConfig GetConfig()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<EyeTrackingConfig>(ConfigPath);
            if (cfg) return cfg;
            if (AssetDatabase.LoadMainAssetAtPath(ConfigPath))
                throw new InvalidOperationException("Another asset occupies " + ConfigPath);
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Configs"))
                AssetDatabase.CreateFolder("Assets/_Project", "Configs");
            cfg = ScriptableObject.CreateInstance<EyeTrackingConfig>();
            AssetDatabase.CreateAsset(cfg, ConfigPath);
            AssetDatabase.SaveAssets();
            return cfg;
        }

        // Called with prefab contents before skin renderer selection so repeated setup is idempotent.
        internal static void Bind(GameObject root)
        {
            var rig=root.GetComponent<ChameleonRig>();
            if (!rig || !rig.EyeL || !rig.EyeR) throw new InvalidOperationException("Eye tracking requires the Week 1 rig.");
            var eyes=root.GetComponent<ChameleonEyeTracking>();
            if (!eyes) eyes=root.AddComponent<ChameleonEyeTracking>();
            var serialized=new SerializedObject(eyes);
            serialized.FindProperty("_config").objectReferenceValue=GetConfig();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var fallback=root.transform.Find("CapsuleVisual");
            if (!fallback || !rig.EyeL.IsChildOf(fallback) || !rig.EyeR.IsChildOf(fallback)) return;
            var white=Mat("FallbackEyeWhite",new Color(0.94f,0.95f,0.82f));
            var dark=Mat("FallbackEyePupil",new Color(0.035f,0.05f,0.032f));
            Visual(rig.EyeL,-1f,white,dark);Visual(rig.EyeR,1f,white,dark);
        }

        private static Material Mat(string name,Color color)
        {
            string path=MaterialsDir+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat)return mat;
            if(AssetDatabase.LoadMainAssetAtPath(path))throw new InvalidOperationException("Unexpected asset at "+path);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)throw new InvalidOperationException("URP/Lit not installed.");
            mat=new Material(shader){name=name};mat.SetColor("_BaseColor",color);AssetDatabase.CreateAsset(mat,path);return mat;
        }

        private static void Visual(Transform eye,float side,Material white,Material dark)
        {
            // Migrate only the exact old, empty capsule pivot; never shift an artist's eye or mesh.
            if(eye.childCount==0 && (eye.localPosition-new Vector3(side*0.22f,0.55f,0.27f)).sqrMagnitude<0.000001f)
                eye.localPosition=new Vector3(side*0.34f,0.55f,0.35f);
            Sphere(eye,"FallbackEyeball",Vector3.zero,Vector3.one*WhiteDiameter,white);
            Sphere(eye,"FallbackPupil",Vector3.forward*PupilOffset,new Vector3(PupilDiameter,PupilDiameter,PupilDepth),dark);
        }

        private static void Sphere(Transform pivot,string name,Vector3 position,Vector3 scale,Material material)
        {
            if(pivot.Find(name))return;
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(pivot,false);go.transform.localPosition=position;go.transform.localScale=scale;
            go.GetComponent<MeshRenderer>().sharedMaterial=material;
        }

        internal static bool IsEyeRenderer(Renderer r,ChameleonRig rig) => rig &&
            (rig.EyeL && r.transform.IsChildOf(rig.EyeL) || rig.EyeR && r.transform.IsChildOf(rig.EyeR));

        internal static bool IsAuthoredEyeMaterial(Material m) => m &&
            (m.name.Equals("mat_eye_white",StringComparison.OrdinalIgnoreCase) || m.name.Equals("mat_eye_pupil",StringComparison.OrdinalIgnoreCase));
    }
}
