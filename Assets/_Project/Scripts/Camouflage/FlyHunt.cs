using System;
using Chameleon.Core;
using Chameleon.Poacher;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    internal struct FlyMeal : INetworkSerializeByMemcpy, IEquatable<FlyMeal>
    {
        public ulong Eater;
        public double ReadyAt;
        public bool Equals(FlyMeal other) => Eater == other.Eater && ReadyAt.Equals(other.ReadyAt);
    }

    [DefaultExecutionOrder(260), RequireComponent(typeof(RoundDirector))]
    public sealed class FlyHunt : NetworkBehaviour
    {
        [SerializeField] private Vector3[] _spots;
        [SerializeField] private Mesh _body, _wing, _tongue;
        [SerializeField] private Material _paint;
        private RoundDirector _match;
        private NetworkList<FlyMeal> _meals;
        private FlyVisual[] _visuals;
        private Camera _camera;
        private bool _visible;
        private RoundConfig Config => _match.Config;

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            _meals = new NetworkList<FlyMeal>();
            _visuals = new FlyVisual[_spots.Length];
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _meals.Clear();
                for (int i = 0; i < _spots.Length; ++i) _meals.Add(default);
            }
            if (IsClient) _camera = Camera.main;
        }

        public override void OnNetworkDespawn() => HideAll();
        private void OnDisable() => HideAll();

        internal void ResetForLobby()
        {
            if (IsSpawned && IsServer)
                for (int i = 0; i < _meals.Count; ++i)
                    if (_meals[i].ReadyAt != 0) _meals[i] = default;
            HideAll();
        }

        private void HideAll()
        {
            if (!_visible) return;
            _visible = false;
            foreach (var visual in _visuals) visual?.Hide();
        }

        // All clients reconstruct the same path. Only a catch writes network data.
        internal Vector3 Position(int i, double now)
        {
            float t = (float)now + i * 2.391f;
            return _spots[i] + new Vector3(.25f * Mathf.Cos(t * 1.83f), .12f * Mathf.Sin(t * 3.73f),
                .21f * Mathf.Sin(t * 2.41f));
        }

        internal bool Nearest(Vector3 center, out Vector3 point)
        {
            point = default;
            if (!IsSpawned) return false;
            double now = _match.Now;
            float best = _match.Tutorial != null ? float.PositiveInfinity : Config.FlyHintDistance * Config.FlyHintDistance;
            bool found = false;
            for (int i = 0; i < _meals.Count; ++i)
            {
                if (_meals[i].ReadyAt > now) continue;
                Vector3 p = Position(i, now);
                float distance = (p - center).sqrMagnitude;
                if (distance >= best) continue;
                point = p;
                best = distance;
                found = true;
            }
            return found;
        }

        private void Collect(int i, Vector3 position, double now)
        {
            PlayerCapture nearest = null;
            float best = Config.FlyReach * Config.FlyReach;
            foreach (var player in _match.Actors.Players.Values)
            {
                if (!player || !player.IsSpawned || !player.IsFree || !player.Mask || !player.Motor.enabled) continue;
                float distance = (player.Center - position).sqrMagnitude;
                if (distance > best) continue;
                var charge = player.Mask.Charge;
                if (charge.Target != 0 || charge.Saved >= player.Mask.Config.CapacitySeconds ||
                    (charge.Gained > 0 && now - charge.LastMeal < Config.FlyStrikeSeconds)) continue;
                if (!CaptureQuery.Visible(player.Center, position, player.transform, player.transform)) continue;
                nearest = player;
                best = distance;
            }
            if (!nearest || !nearest.Mask.EatFly(now)) return;
            _meals[i] = new FlyMeal { Eater = nearest.OwnerClientId, ReadyAt = now + Config.FlyRespawnSeconds };
        }

        private void LateUpdate()
        {
            if (!IsSpawned || _match.Ended || _match.State.Phase == RoundPhase.Lobby)
            {
                HideAll();
                return;
            }
            _visible = true;
            double now = _match.Now;
            float range = Config.FlyViewDistance;
            for (int i = 0; i < _meals.Count; ++i)
            {
                Vector3 p = Position(i, now);
                if (IsServer && _meals[i].ReadyAt <= now) Collect(i, p, now);
                if (!IsClient) continue;
                if (_camera && (_spots[i] - _camera.transform.position).sqrMagnitude > range * range)
                {
                    _visuals[i]?.Hide();
                    continue;
                }
                var meal = _meals[i];
                float bite = (float)(now - (meal.ReadyAt - Config.FlyRespawnSeconds)) / Config.FlyStrikeSeconds;
                bool taken = meal.ReadyAt > now;
                PlayerCapture actor = null;
                if (taken && (bite >= 1f || !_match.Actors.Players.TryGetValue(meal.Eater, out actor) ||
                    !actor || !actor.IsSpawned || !actor.IsFree || actor.Mask.IsProp))
                {
                    _visuals[i]?.Hide();
                    continue;
                }
                var view = _visuals[i];
                if (view == null)
                    view = _visuals[i] = new FlyVisual(transform, _body, _wing, _tongue, _paint);
                var prey = taken ? Position(i, meal.ReadyAt - Config.FlyRespawnSeconds) : p;
                view.Pose(prey, (float)now + i * 2.391f, actor, Mathf.Clamp01(bite));
            }
        }
    }
}
