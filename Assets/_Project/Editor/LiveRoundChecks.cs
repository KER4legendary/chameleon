using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
            if (free.Count < Chameleon.Cage.Prisoners.Humans)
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
            var bots = Object.FindObjectsByType<PlayerCapture>(FindObjectsSortMode.None).Where(p => p.IsBot).ToArray();
            if (bots.Length == 0 || clients < 2)
                throw new InvalidOperationException("Дождитесь появления ботов и подключения хотя бы двух гостей.");
            match.StartCoroutine(Measure(match, manager, bots, clients));
        }

        private static IEnumerator Measure(RoundDirector match, NetworkManager manager, PlayerCapture[] bots, int clients)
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
            if (samples.Count == 0 || bots.Any(b => !b || !b.IsSpawned)) yield break;
            samples.Sort();
            float p95 = samples[Mathf.CeilToInt(.95f * samples.Count) - 1];
            Debug.Log($"[Camp] {bots.Length} ботов, {clients} гостей, {samples.Count} кадров. " +
                $"Среднее {samples.Average():F2} мс, p95 {p95:F2} мс, максимум {samples[samples.Count - 1]:F2} мс.");
        }
    }
}
