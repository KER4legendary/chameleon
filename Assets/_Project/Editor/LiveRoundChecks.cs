using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Cell = Chameleon.Cage.Cage;

namespace Chameleon.EditorTools
{
    internal static class LiveRoundChecks
    {
        private static RoundDirector Host()
        {
            var match = Object.FindObjectsByType<RoundDirector>(FindObjectsSortMode.None)
                .SingleOrDefault(m => m.IsSpawned && m.IsServer && !m.Ended && m.State.Phase != RoundPhase.Lobby);
            if (!match) throw new InvalidOperationException("Начните раунд хостом в Camp.");
            return match;
        }

        [MenuItem("Chameleon/Camp/Check live view")]
        public static void CheckView()
        {
            var camera = Camera.main;
            var orbit = camera ? camera.GetComponent<ChameleonOrbitCamera>() : null;
            var player = orbit ? orbit.Target : null;
            if (!player || !player.IsSpawned || !player.IsOwner || !player.NetworkObject.IsPlayerObject ||
                !player.Capture || !player.Capture.Match)
                throw new InvalidOperationException("Начните тренировку или сетевой раунд в Camp.");
            if (orbit.FirstPerson != (player.Hunter != null))
                throw new InvalidOperationException("Режим камеры не соответствует роли.");
            var report = player.Capture.Report;
            if (player.Hunter ? report.Team.Length != 0 || !report.Local.Equals(default) ||
                !report.Round.Equals(report.Round.ForRole(true)) : report.Round.HunterScore != 0)
                throw new InvalidOperationException("В отчёте есть прогресс другой стороны.");
            var match = player.Capture.Match;
            var spots = new SerializedObject(match).FindProperty("_evidenceSpots");
            var point = spots.GetArrayElementAtIndex(report.Round.PhoneSpot).objectReferenceValue as Transform;
            if (!point || !match.Phone.gameObject.activeInHierarchy || match.Phone.position != point.position)
                throw new InvalidOperationException("Проверьте положение телефона.");
            if (player.Hunter)
            {
                var art = player.Capture.Match.Effects;
                var config = player.Hunter.Config;
                var eye = player.transform.position + Vector3.up * config.PivotHeight;
                if (!art || !art.Glove || !art.Sleeve || !art.HandNet || !art.Paint ||
                    Vector3.Distance(camera.transform.position, eye) > .01f ||
                    !Mathf.Approximately(camera.nearClipPlane, config.NearPlane) ||
                    !Mathf.Approximately(camera.fieldOfView, config.FirstPersonFov) ||
                    player.GetComponentsInChildren<Renderer>().Any(r =>
                        r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly))
                    throw new InvalidOperationException("Проверьте позицию глаз, видимость тела и снаряжение охотника.");
            }
            else if (!(player.Stamina >= 0 && player.Stamina <= 1))
                throw new InvalidOperationException("Выносливость вне допустимых границ.");
            TutorialChecks.ValidateLive(player);
            foreach (var actor in Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None))
            {
                if (!actor.IsSpawned || !actor.Mask) continue;
                if (!actor.NetworkObject.IsPlayerObject && !(actor.Match && actor.Match.Tutorial?.Hunter == true &&
                    actor.ActorId == TutorialProgress.TargetId && actor.Movement.LocalInput == null))
                    throw new InvalidOperationException("Обнаружен неигровой хамелеон.");
                var mask = actor.Mask;
                if (!mask.Immobilized) continue;
                var body = mask.Visual.GetComponentInChildren<SkinnedMeshRenderer>();
                var rig = actor.GetComponent<ChameleonRig>();
                if (!body || !rig || actor.Motor.enabled || !mask.IsClinging || mask.TargetId != 0 || !body.enabled)
                    throw new InvalidOperationException($"Некорректная маскировка игрока {actor.ActorId}.");
                var c = mask.Cling;
                if (!mask.Support || (int)c.Pose > 5 || c.Normal.sqrMagnitude < .99f ||
                    c.Dye.To.a != 255 || body.forceRenderingOff ||
                    Vector3.Distance(actor.transform.position + actor.Motor.center, c.Center) > .01f ||
                    (c.Weight(mask.Now, mask.Config) >= .999f &&
                        (Vector3.Dot(mask.Visual.forward, -c.Normal) < .99f ||
                        rig.EyeL.localScale.y > .1f || rig.EyeR.localScale.y > .1f)))
                    throw new InvalidOperationException($"Проверьте контакт, окраску и глаза игрока {actor.ActorId}.");
                Debug.Log($"[Camp] Игрок {actor.ActorId}, поверхность {c.Surface} в {c.Point}, " +
                    $"{c.Previous} → {c.Pose} с {c.PoseAt:F3}, цвет {c.Dye.To}.");
            }
            Debug.Log("[Camp] Камера, роль и состояние маскировки проверены.");
        }

        [MenuItem("Chameleon/Camp/Check live returns")]
        public static void CheckReturns()
        {
            var cell = Host().GetComponent<Cell>();
            var motor = NetworkManager.Singleton.NetworkConfig.PlayerPrefab.GetComponent<CharacterController>();
            var fields = new SerializedObject(cell);
            var sites = fields.FindProperty("_returns");
            var traps = fields.FindProperty("_traps");
            Physics.SyncTransforms();
            var free = new List<Vector3>();
            for (int i = 0; i < sites.arraySize; ++i)
            {
                var site = sites.GetArrayElementAtIndex(i).vector3Value;
                if (!cell.IsReturnClear(site, motor, out var feet)) continue;
                if (WaterZone.Submerged(feet)) throw new InvalidOperationException("Точка в воде.");
                free.Add(site);
            }
            if (free.Count < Chameleon.Cage.Prisoners.Capacity)
                throw new InvalidOperationException("Мало свободных мест для группы.");
            for (int i = 0; i < traps.arraySize; ++i)
                if (cell.IsReturnClear(traps.GetArrayElementAtIndex(i).vector3Value, motor, out _))
                    throw new InvalidOperationException("Разрешён выход на капкан.");
            foreach (var actor in Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None))
                if (actor.IsSpawned && cell.IsReturnClear(actor.transform.position, motor, out _))
                    throw new InvalidOperationException("Разрешён выход на персонажа.");
            var probe = new GameObject("Return check");
            try
            {
                probe.transform.position = free[0] + Vector3.up * .45f;
                probe.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                if (cell.IsReturnClear(free[0], motor, out _))
                    throw new InvalidOperationException("Разрешён выход в препятствие.");
            }
            finally
            {
                Object.DestroyImmediate(probe);
                Physics.SyncTransforms();
            }
            Debug.Log($"[Camp] Выходы проверены. Свободно {free.Count} из {sites.arraySize}.");
        }

        [MenuItem("Chameleon/Camp/Sample host load (60 s)")]
        public static void Sample()
        {
            var match = Host();
            var manager = NetworkManager.Singleton;
            int clients = manager.ConnectedClientsIds.Count - 1;
            if (clients < 2)
                throw new InvalidOperationException("Подключите хотя бы двух гостей.");
            match.StartCoroutine(Measure(match, manager, clients));
        }

        private static IEnumerator Measure(RoundDirector match, NetworkManager manager, int clients)
        {
            double start = Time.realtimeSinceStartupAsDouble;
            var samples = new List<float>(16384);
            yield return null;
            while (Time.realtimeSinceStartupAsDouble - start < 60)
            {
                if (!match.IsSpawned || match.Ended || match.State.Phase == RoundPhase.Lobby ||
                    manager.ConnectedClientsIds.Count != clients + 1)
                {
                    Debug.LogWarning("[Camp] Замер прерван из-за изменения состава или завершения раунда.");
                    yield break;
                }
                samples.Add(Time.unscaledDeltaTime * 1000);
                yield return null;
            }
            if (samples.Count == 0) yield break;
            samples.Sort();
            float p95 = samples[Mathf.CeilToInt(.95f * samples.Count) - 1];
            Debug.Log($"[Camp] {clients} гостей, {samples.Count} кадров. " +
                $"Среднее {samples.Average():F2} мс, p95 {p95:F2} мс, максимум {samples[samples.Count - 1]:F2} мс.");
        }
    }
}
