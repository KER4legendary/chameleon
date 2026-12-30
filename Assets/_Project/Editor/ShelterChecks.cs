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
                !actor.Escaping && !actor.Mask.IsProp && actor.Mask.SecondsLeft > 2,
                "Запустите тренировку хамелеона. Нужны свободный персонаж и запас больше двух секунд.");
            var target = CamouflageAim.Pick(Camera.main, actor.transform, actor.Center, actor.Mask.Config, true);
            Check(target, "Встаньте перед отдельным предметом и наведите на него прицел.");
            actor.StartCoroutine(Run(actor, target));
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
            var beforeBlock = new MaterialPropertyBlock();
            var afterBlock = new MaterialPropertyBlock();
            var glow = Shader.PropertyToID("_AimGlow");
            var tint = Shader.PropertyToID("_BaseColor");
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
                var frame = new WaitForEndOfFrame();
                yield return frame;
                target.Paint.GetPropertyBlock(beforeBlock);
                var glowColor = mask.Config.AimGlow;
                Check(target.Paint.sharedMaterial.HasProperty(glow) &&
                    (glowColor.a > 0 ? beforeBlock.GetVector(glow) == (Vector4)glowColor : !beforeBlock.HasVector(glow)),
                    "Подсветка не соответствует настройке. Не двигайте прицел и закройте меню.");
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
                yield return new WaitForSecondsRealtime(mask.Config.EnterSeconds + mask.Config.ReopenDelay);
                yield return frame;
                Original();
                target.Paint.GetPropertyBlock(afterBlock);
                Check(!afterBlock.HasVector(glow) && beforeBlock.HasColor(tint) == afterBlock.HasColor(tint) &&
                    beforeBlock.GetColor(tint) == afterBlock.GetColor(tint), "Подсветка осталась или изменила цвет укрытия.");
                Check(mask.State == CamoState.ObjectHidden && mask.Eyes == 0 && orbit.Aperture == 0 &&
                    camera.cullingMask == 0 && mask.SecondsLeft < seconds &&
                    actor.transform.position == visit.Entry && mask.Visual.GetComponentsInChildren<Renderer>()
                        .All(r => !r.enabled || r.forceRenderingOff), "Закрытые глаза, тело, камера или часы.");
                Catch();
                Check(visit.Pigment.a == 255 && visit.LocalNormal.sqrMagnitude > .99f && visit.BodyScale > 0,
                    "Отсутствует цвет или точка крепления.");
                mask.ChangePose();
                yield return new WaitForSecondsRealtime(mask.Config.PoseSeconds);
                yield return frame;
                Check(mask.Charge.Posture == 1 && mask.Charge.Lean(mask.Now, mask.Config) < -.95f &&
                    mask.Eyes == 0 && mask.Charge.StartedAt == visit.StartedAt, "Поза, веки или запас маскировки.");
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
