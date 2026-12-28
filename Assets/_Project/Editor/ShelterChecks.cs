using System;
using System.Collections;
using System.Linq;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using Chameleon.Poacher;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Chameleon.EditorTools
{
    internal static class ShelterChecks
    {
        private static void Check(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("Проверка укрытия. " + detail);
        }

        [MenuItem("Chameleon/Camp/Check live shelter")]
        private static void Visit()
        {
            var actor = Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None)
                .SingleOrDefault(a => a.IsSpawned && a.IsServer && a.IsOwner && a.Mask);
            Check(actor && actor.Match && !actor.Match.Multiplayer && actor.IsFree && !actor.BlocksMask &&
                !actor.Escaping && !actor.Mask.Immobilized && actor.Mask.SecondsLeft > 2,
                "Запустите тренировку хамелеона. Нужны свободный персонаж и запас больше двух секунд.");
            var target = CamouflageAim.Pick(Camera.main, actor.transform, actor.Center, actor.Mask.Config, true);
            Check(target, "Встаньте перед отдельным предметом и наведите на него прицел.");
            actor.StartCoroutine(Run(actor, target));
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

        private static IEnumerator CheckCling(PlayerCapture actor)
        {
            var mask = actor.Mask;
            float seconds = mask.SecondsLeft;
            var frame = new WaitForEndOfFrame();
            mask.AimSurface(Camera.main, false);
            yield return new WaitForSecondsRealtime(mask.Config.EnterSeconds + mask.Config.PoseSeconds);
            yield return frame;
            try
            {
                Check(mask.IsClinging && !mask.IsProp && !actor.Motor.enabled && mask.Support, "Нет контакта.");
                var cling = mask.Cling;
                Check(!mask.TrySurface(cling.Surface, cling.Point + Vector3.up * 10, true), "Пипетка вне радиуса.");
                Check(mask.TrySurface(cling.Surface, cling.Point, true), "Повторная проба цвета.");
                for (int i = 0; i < 6; ++i)
                {
                    Check(mask.SecondsLeft == seconds && !mask.EatFly(mask.Now) &&
                        mask.Cling.Point == cling.Point && (int)mask.Cling.Pose == i, "Поза или запас.");
                    LiveRoundChecks.CheckView();
                    CheckPaws(mask);
                    mask.ChangePose();
                    yield return new WaitForSecondsRealtime(mask.Config.PoseSeconds + .05f);
                    yield return frame;
                }
                mask.CancelMask();
                yield return new WaitForSecondsRealtime(mask.Config.ExitSeconds + .05f);
                yield return frame;
                Check(!mask.Immobilized && actor.Motor.enabled && mask.SecondsLeft == seconds &&
                    ShelterAccess.Stable(actor, actor.transform.position), "Выход или запас.");
                Debug.Log("[Camp] Все шесть поз, пипетка и выход проверены.");
            }
            finally
            {
                if (mask && mask.IsSpawned && mask.IsClinging) mask.ForceNormal();
            }
        }

        private static IEnumerator Run(PlayerCapture actor, MaskTarget target)
        {
            var mask = actor.Mask;
            var book = actor.Match.Reservations;
            var camera = Camera.main;
            var orbit = camera.GetComponent<ChameleonOrbitCamera>();
            var hunter = new GameObject("Shelter check sight line");
            var rules = new SerializedObject(actor).FindProperty("_config").objectReferenceValue as PoacherConfig;
            var before = target.transform.localToWorldMatrix;
            var mesh = target.Shape.sharedMesh;
            var paint = target.Paint.sharedMaterials;
            var shape = target.Surface;
            bool trigger = shape.isTrigger;
            bool colored = mask.Colored;
            float seconds = mask.SecondsLeft;
            void Original()
            {
                Check(target && MaskTargetRegistry.TryResolve(target.TargetId, out var item) && item == target &&
                    target.transform.localToWorldMatrix == before && target.Shape.sharedMesh == mesh &&
                    target.Paint.enabled && !target.Paint.forceRenderingOff && paint.SequenceEqual(target.Paint.sharedMaterials) &&
                    target.Surface == shape && shape.enabled && shape.isTrigger == trigger, "Изменился исходный предмет.");
            }
            void Catch()
            {
                Check(CaptureQuery.Catch(hunter.transform, actor.Center, rules, actor.Match.Actors) == actor,
                    "Сачок не попал в занятый предмет.");
            }

            try
            {
                mask.SetColor(true);
                Check(mask.Colored && mask.SecondsLeft == seconds && mask.Tint.To.a > 0, "Окраска или расход.");
                Check(mask.Enter(target), "Нет безопасного входа. Выберите доступное укрытие.");
                var visit = mask.Charge;
                hunter.transform.position = visit.Entry;
                Vector3 aim = Vector3.ProjectOnPlane(visit.Contact - actor.Center, Vector3.up);
                if (aim.sqrMagnitude > .0001f) hunter.transform.forward = aim;
                Check(book.Owns(actor.ActorId, target.TargetId, visit.Version) &&
                    !actor.Motor.enabled && !mask.EatFly(mask.Now), "Резервирование, движение или муха.");
                Catch();
                var frame = new WaitForEndOfFrame();
                yield return new WaitForSecondsRealtime(mask.Config.EnterSeconds + mask.Config.ReopenDelay);
                yield return frame;
                Original();
                Check(mask.State == CamoState.ObjectHidden && mask.Eyes == 0 && orbit.Aperture == 0 &&
                    camera.cullingMask == 0 && mask.SecondsLeft < seconds &&
                    actor.transform.position == visit.Entry && mask.Visual.GetComponentsInChildren<Renderer>()
                        .All(r => !r.enabled || r.forceRenderingOff), "Закрытые глаза, тело, камера или часы.");
                Catch();
                Check(!mask.IsClinging && !mask.Charge.Cling.Active, "Прятка запустила прилипание.");
                mask.SetLook(true);
                Check(mask.State == CamoState.ObjectPeeking && mask.Charge.StartedAt == visit.StartedAt,
                    "Наблюдение не началось или сбросило таймер.");
                Catch();
                mask.SetLook(false);
                mask.Leave();
                Catch();
                Original();
                yield return new WaitForSecondsRealtime(mask.Config.ExitSeconds);
                yield return frame;
                Original();
                Check(mask.Colored && !book.Occupied(target.TargetId) && actor.Motor.enabled &&
                    ShelterAccess.Stable(actor, actor.transform.position) &&
                    Vector3.Distance(visit.Entry, actor.transform.position) <= mask.Config.ExitSearch + mask.Config.MaxLevelChange,
                    "Возврат управления, положение, окраска или освобождение предмета.");
                Debug.Log($"[Camp] Укрытие «{target.DisplayName}» проверено. Остаток {mask.SecondsLeft:0.00} с.");
            }
            finally
            {
                Object.DestroyImmediate(hunter);
                if (mask && mask.IsSpawned)
                {
                    if (mask.IsProp) mask.ForceNormal();
                    mask.SetColor(colored);
                }
            }
        }
    }
}
