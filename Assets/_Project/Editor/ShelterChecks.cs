using System;
using System.Collections;
using System.Linq;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    internal static class ShelterChecks
    {
        private static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Проверка прилипания. " + detail);
        }

        [MenuItem("Chameleon/Camp/Check live cling")]
        private static void Cling()
        {
            var actor = Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None)
                .SingleOrDefault(a => a.IsSpawned && a.IsServer && a.IsOwner && a.Mask);
            Check(actor && actor.Match && actor.IsFree && !actor.BlocksMask && !actor.Mask.Immobilized,
                "Запустите раунд за хамелеона на хосте и наведите прицел на стену или ствол.");
            actor.StartCoroutine(CheckCling(actor));
        }

        // Measure the actual skinned skeleton after LateUpdate, independently of the IK targets.
        private static void CheckPaws(ChameleonCamouflage mask)
        {
            var bones = mask.Visual.GetComponentsInChildren<Transform>();
            var contact = mask.Cling;
            var support = mask.Support;
            foreach (int side in new[] { -1, 1 })
            {
                string suffix = side < 0 ? "L" : "R";
                var fingers = new Vector3(side * .010f, -.063f, .042f);
                var palm = Vector3.Cross(fingers, new Vector3(side * .78f, 0, -.62f)).normalized;
                Measure("arm_" + suffix + "_hand", palm * (side * .014f));
                Measure("leg_" + suffix + "_foot", Vector3.down * .042f);
            }

            void Measure(string name, Vector3 pad)
            {
                var point = bones.Single(t => t.name == name).TransformPoint(pad);
                var ray = new Ray(point + contact.Normal * .1f, -contact.Normal);
                Check(support && support.Raycast(ray, out var hit, .2f) &&
                    Vector3.Distance(hit.point, point) <= .025f,
                    $"Проверьте контакт {name} с опорой в позе {contact.Pose}.");
            }
        }

        private static void CheckPigment(ChameleonCamouflage mask, SkinnedMeshRenderer skin)
        {
            var slots = skin.sharedMaterials;
            Check(slots.Length == skin.sharedMesh.subMeshCount && slots.Length > 0, "Нет материала у части модели.");
            var block = new MaterialPropertyBlock();
            Color target = mask.Cling.Dye.To;
            for (int i = 0; i < slots.Length; ++i)
            {
                skin.GetPropertyBlock(block, i);
                var adapt = block.GetVector("_Adapt");
                var tint = block.GetColor("_MaskColor");
                Check(slots[i] == mask.Config.BlendTemplate && block.GetFloat("_MorphBlend") >= .999f &&
                    adapt.x == 1 && adapt.y == 1 && adapt.w == 1 &&
                    Mathf.Abs(tint.r - target.r) < .005f && Mathf.Abs(tint.g - target.g) < .005f &&
                    Mathf.Abs(tint.b - target.b) < .005f, $"Материал {i} не принял цвет поверхности.");
            }
        }

        private static IEnumerator CheckCling(PlayerCapture actor)
        {
            var mask = actor.Mask;
            var rig = actor.GetComponent<ChameleonRig>();
            var skin = mask.Visual.GetComponentInChildren<SkinnedMeshRenderer>();
            Check(rig && rig.IsValid() && skin, "Нет модели или костей глаз.");
            var left = rig.EyeL.localPosition;
            var right = rig.EyeR.localPosition;
            var leftScale = rig.EyeL.localScale;
            var rightScale = rig.EyeR.localScale;
            var frame = new WaitForEndOfFrame();
            mask.AimSurface(Camera.main, false);
            yield return new WaitForSecondsRealtime(Mathf.Max(mask.Config.EnterSeconds, mask.Config.PoseSeconds,
                mask.Config.ColorMode.Transition) + .05f);
            yield return frame;
            try
            {
                Check(mask.IsClinging && mask.TargetId == 0 && !actor.Motor.enabled && mask.Support, "Нет контакта.");
                Check(rig.EyeL.localPosition.z < left.z && rig.EyeR.localPosition.z < right.z,
                    "Глаза должны убираться под веки.");
                CheckPigment(mask, skin);
                var cling = mask.Cling;
                Check(!mask.TrySurface(cling.Surface, cling.Point + Vector3.up * 10, true), "Пипетка вне радиуса.");
                Check(mask.TrySurface(cling.Surface, cling.Point, true), "Повторная проба цвета.");
                for (int i = 0; i < 6; ++i)
                {
                    Check(mask.Cling.Point == cling.Point && (int)mask.Cling.Pose == i, "Поза или точка опоры.");
                    LiveRoundChecks.CheckView();
                    CheckPaws(mask);
                    mask.ChangePose();
                    yield return new WaitForSecondsRealtime(mask.Config.PoseSeconds + .05f);
                    yield return frame;
                }
                mask.CancelMask();
                yield return new WaitForSecondsRealtime(mask.Config.ExitSeconds + .05f);
                yield return frame;
                Check(!mask.Immobilized && actor.Motor.enabled &&
                    ShelterAccess.Stable(actor, actor.transform.position), "Небезопасный выход.");
                Check(rig.EyeL.localPosition == left && rig.EyeR.localPosition == right &&
                    rig.EyeL.localScale == leftScale && rig.EyeR.localScale == rightScale,
                    "Не восстановилось исходное положение глаз.");
                Debug.Log("[Camp] Все материалы, глаза, шесть поз, пипетка и выход проверены.");
            }
            finally
            {
                if (mask && mask.IsSpawned && mask.IsClinging) mask.ForceNormal();
            }
        }
    }
}
