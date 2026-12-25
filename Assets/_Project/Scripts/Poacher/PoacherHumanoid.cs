using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Poacher
{
    // Build the Humanoid reference pose on a detached copy. The original bind pose,
    // net_swing and procedural gait stay untouched.
    [DisallowMultipleComponent]
    public sealed class PoacherHumanoid : MonoBehaviour
    {
        [SerializeField] private Transform _model;
        public Avatar Rig { get; private set; }

        private static readonly (string Name, HumanBodyBones Slot)[] Mapping =
        {
            ("pelvis", HumanBodyBones.Hips), ("spine", HumanBodyBones.Spine),
            ("chest", HumanBodyBones.Chest), ("neck", HumanBodyBones.Neck), ("head", HumanBodyBones.Head),
            ("arm_L_upper", HumanBodyBones.LeftUpperArm), ("arm_L_lower", HumanBodyBones.LeftLowerArm),
            ("arm_L_hand", HumanBodyBones.LeftHand), ("arm_R_upper", HumanBodyBones.RightUpperArm),
            ("arm_R_lower", HumanBodyBones.RightLowerArm), ("arm_R_hand", HumanBodyBones.RightHand),
            ("leg_L_upper", HumanBodyBones.LeftUpperLeg), ("leg_L_lower", HumanBodyBones.LeftLowerLeg),
            ("leg_L_foot", HumanBodyBones.LeftFoot), ("leg_R_upper", HumanBodyBones.RightUpperLeg),
            ("leg_R_lower", HumanBodyBones.RightLowerLeg), ("leg_R_foot", HumanBodyBones.RightFoot)
        };

        private void Awake()
        {
            Rig = BuildAvatar();
            if (!Rig || !Rig.isValid || !Rig.isHuman)
            {
                Debug.LogWarning("Invalid hunter Humanoid. Procedural motion remains available.", this);
                return;
            }
            var animator = _model.gameObject.AddComponent<Animator>();
            animator.enabled = false;
            animator.applyRootMotion = false;
            animator.avatar = Rig;
        }

        private void OnDestroy()
        {
            if (Rig) Destroy(Rig);
        }

        public Avatar BuildAvatar()
        {
            var copy = Instantiate(_model, Vector3.zero, Quaternion.identity);
            copy.name = _model.name;
            copy.gameObject.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var skeleton = copy.GetComponentsInChildren<Transform>(true);
                var bones = new Dictionary<string, Transform>();
                foreach (var bone in skeleton) bones.Add(bone.name, bone);
                Align(bones, "arm_L", "hand", Vector3.left);
                Align(bones, "arm_R", "hand", Vector3.right);
                Align(bones, "leg_L", "foot", Vector3.down);
                Align(bones, "leg_R", "foot", Vector3.down);
                var pose = new SkeletonBone[skeleton.Length];
                for (int i = 0; i < pose.Length; i++)
                {
                    Transform t = skeleton[i];
                    pose[i] = new SkeletonBone
                        { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale };
                }
                var human = new HumanBone[Mapping.Length];
                var names = HumanTrait.BoneName;
                for (int i = 0; i < human.Length; ++i)
                    human[i] = new HumanBone
                    {
                        humanName = names[(int)Mapping[i].Slot], boneName = Mapping[i].Name,
                        limit = new HumanLimit { useDefaultValues = true }
                    };
                var avatar = AvatarBuilder.BuildHumanAvatar(copy.gameObject, new HumanDescription
                {
                    human = human, skeleton = pose,
                    lowerArmTwist = .5f, upperArmTwist = .5f, lowerLegTwist = .5f, upperLegTwist = .5f,
                    armStretch = .05f, legStretch = .05f
                });
                if (avatar) avatar.name = "Poacher Humanoid";
                return avatar;
            }
            finally
            {
                copy.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(copy.gameObject);
                else DestroyImmediate(copy.gameObject);
            }
        }

        private static void Align(Dictionary<string, Transform> bones, string limb, string end, Vector3 direction)
        {
            Transform a = bones[limb + "_upper"], b = bones[limb + "_lower"], c = bones[limb + "_" + end];
            a.rotation = Quaternion.FromToRotation(b.position - a.position, direction) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, direction) * b.rotation;
            c.rotation = Quaternion.identity;
        }
    }
}
