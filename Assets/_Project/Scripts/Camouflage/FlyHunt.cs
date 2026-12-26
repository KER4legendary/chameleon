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
                _match.Actors.OnCaught += CancelStrike;
                _meals.Clear();
                for (int i = 0; i < _spots.Length; ++i) _meals.Add(default);
            }
            if (IsClient) _camera = Camera.main;
        }

        public override void OnNetworkDespawn()
        {
            _match.Actors.OnCaught -= CancelStrike;
            HideAll();
        }

        // Even a release within the same strike must not restart the old animation.
        private void CancelStrike(ulong id)
        {
            double now = _match.Now;
            for (int i = 0; i < _meals.Count; ++i)
            {
                var meal = _meals[i];
                if (meal.Eater != id || meal.ReadyAt <= now ||
                    now >= meal.ReadyAt - Config.FlyRespawnSeconds + Config.FlyStrikeSeconds) continue;
                meal.Eater = LobbyState.Nobody;
                _meals[i] = meal;
            }
        }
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
            float best = Config.FlyHintDistance * Config.FlyHintDistance;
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

        // The orbit camera always looks through this pivot, including after wall correction.
        // Measure the miss in metres so zoom cannot increase the reach or aim tolerance.
        public static bool OnTarget(Vector3 offset, Vector3 forward, float radius)
        {
            if (!(Mathf.Abs(forward.sqrMagnitude - 1f) < .001f)) return false;
            float depth = Vector3.Dot(offset, forward);
            return depth >= 0 && (offset - forward * depth).sqrMagnitude <= radius * radius;
        }

        private Response Check(PlayerCapture actor, Vector3 fly, Vector3 forward)
        {
            if (actor.Mask.Charge.Target != 0) return Response.FlyMasked;
            if (actor.Mask.Charge.Saved >= actor.Mask.Config.CapacitySeconds) return Response.FlyFull;
            var center = actor.Center;
            if ((fly - center).sqrMagnitude > Config.FlyReach * Config.FlyReach) return Response.FlyFar;
            var pivot = actor.transform.position + Vector3.up * actor.Movement.Config.PivotHeight;
            if (!OnTarget(fly - pivot, forward, Config.FlyAimRadius)) return Response.FlyAim;
            if (!CaptureQuery.Visible(center, fly, actor.transform, actor.transform)) return Response.FlyBlocked;
            return Response.FlyReady;
        }

        // Prefer a catchable insect over a closer one off the reticle or behind cover.
        internal Response Preview(PlayerCapture actor, Vector3 forward, out int index, out Vector3 point)
        {
            point = default;
            index = -1;
            var result = Response.FlyFar;
            var center = actor.Center;
            float best = Config.FlyHintDistance * Config.FlyHintDistance;
            double now = _match.Now;
            for (int i = 0; i < _meals.Count; ++i)
            {
                if (_meals[i].ReadyAt > now) continue;
                var fly = Position(i, now);
                float distance = (fly - center).sqrMagnitude;
                if (distance > Config.FlyHintDistance * Config.FlyHintDistance) continue;
                var status = Check(actor, fly, forward);
                bool upgrade = status == Response.FlyReady && result != Response.FlyReady;
                if (result == Response.FlyReady && status != Response.FlyReady) continue;
                if (!upgrade && distance >= best) continue;
                index = i;
                point = fly;
                best = distance;
                result = status;
            }
            return result;
        }

        internal void Strike(PlayerCapture actor, int index, Vector3 forward)
        {
            if (!IsServer || !IsSpawned || !actor.IsFree || !actor.Motor.enabled || !actor.Mask ||
                index < 0 || index >= _meals.Count) return;
            double now = _match.Now;
            if (now < actor.NextStrike) return;
            actor.NextStrike = now + Config.FlyStrikeSeconds;
            var status = _meals[index].ReadyAt > now ? Response.FlyTaken : Check(actor, Position(index, now), forward);
            if (status != Response.FlyReady) { _match.Notify(actor, status); return; }
            // NGO dispatches these requests sequentially. Reserve this exact fly before the next RPC.
            if (!actor.Mask.EatFly(now)) return;
            _meals[index] = new FlyMeal { Eater = actor.OwnerClientId, ReadyAt = now + Config.FlyRespawnSeconds };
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
