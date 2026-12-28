using Chameleon.Core;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camp
{
    // One RPC carries the desired destination. Late arrivals reconstruct the current
    // pose from the same clock, including a door stopped by another player.
    public struct DoorMotion : INetworkSerializeByMemcpy
    {
        public double Since;
        public float From;
        public byte Goal, Held;
        public bool Opening => Goal != 0;
        public float At(double now, float duration) => Held != 0 ? From :
            Mathf.MoveTowards(From, Goal, Mathf.Max(0, (float)(now - Since)) / duration);

        public static float Angle(float t) => Mathf.SmoothStep(0f, 90f, t);

        // Distance to the swept line segment, expanded by the capsule and leaf thickness.
        // Coordinates are horizontal relative to the hinge with +Z pointing into the lodge.
        public static bool Intersects(float x, float z, float radius, float width, float from, float to)
        {
            float a = Mathf.Clamp(Mathf.Atan2(z, x) * Mathf.Rad2Deg,
                Angle(Mathf.Min(from, to)), Angle(Mathf.Max(from, to))) * Mathf.Deg2Rad;
            float dx = Mathf.Cos(a), dz = Mathf.Sin(a);
            float projected = Mathf.Clamp(x * dx + z * dz, 0, width);
            x -= dx * projected;
            z -= dz * projected;
            return x*x + z*z < radius*radius;
        }
    }

    [DefaultExecutionOrder(-110), RequireComponent(typeof(RoundDirector))]
    public sealed class CabinDoor : NetworkBehaviour
    {
        [SerializeField] private Transform _hinge;
        private RoundDirector _match;
        private readonly NetworkVariable<DoorMotion> _motion = new NetworkVariable<DoorMotion>();
        private float _width, _height, _halfDepth, _previous;
        private float Duration => _match.Config.DoorSeconds;

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            var leaf = _hinge.GetComponent<BoxCollider>();
            _width = leaf.size.x;
            _height = leaf.size.y;
            _halfDepth = leaf.size.z * .5f;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) _motion.Value = default;
            Apply(_motion.Value.At(_match.Now, Duration));
        }

        public override void OnNetworkDespawn() => Apply(0);

        internal void ResetForLobby()
        {
            if (IsSpawned && IsServer) _motion.Value = default;
            Apply(0);
        }

        private void Apply(float t)
        {
            _previous = t;
            float angle = DoorMotion.Angle(t);
            _hinge.localRotation = Quaternion.Euler(0, -angle, 0);
            CampLighting.SetDoorway(_hinge.position, _width, _height, angle);
            Physics.SyncTransforms();
        }

        private bool CanUse(ulong sender)
        {
            if (!IsSpawned || _match.Ended || _match.State.Phase == RoundPhase.Lobby) return false;
            var actors = _match.Actors;
            Vector3 position;
            PlayerCapture user;
            if (actors.Players.TryGetValue(sender, out var actor))
            {
                if (!actor || !actor.IsSpawned || !actor.IsFree || actor.Mask.Immobilized) return false;
                user = actor;
                position = actor.transform.position;
            }
            else
            {
                var hunter = actors.Hunter;
                if (!hunter || !hunter.IsSpawned || !hunter.NetworkObject.IsPlayerObject ||
                    hunter.OwnerClientId != sender) return false;
                user = hunter.Movement.Capture;
                position = hunter.transform.position;
            }
            Vector3 local = position - _hinge.position;
            local.x -= _width * .5f;
            // Keep the outside interaction inside the recessed porch and off the side walls.
            float reach = local.z < 0 ? _match.Config.DoorReach : _match.Config.DoorRoomReach;
            return Mathf.Abs(local.x) <= (local.z < 0 ? _width * .52f : _width * .82f)
                && Mathf.Abs(local.y) < .65f && local.x*local.x + local.z*local.z <= reach*reach &&
                Poacher.CaptureQuery.Visible(user.Center, _hinge.TransformPoint(new Vector3(_width*.5f, .8f, 0)),
                    user.transform, _hinge);
        }

        internal bool Sweeps(Vector3 feet, float radius)
        {
            var p = feet - _hinge.position;
            return p.y < _height && DoorMotion.Intersects(p.x, p.z, radius + _halfDepth + _match.Config.DoorClearance,
                _width, 0, 1);
        }

        private bool Blocks(CharacterController motor, float from, float to)
        {
            Vector3 p = motor.transform.position - _hinge.position;
            if (to > from && p.z <= -motor.radius) return false;
            return DoorMotion.Intersects(p.x, p.z, motor.radius + _halfDepth + _match.Config.DoorClearance,
                _width, from, to);
        }

        private bool Occupied(float from, float to)
        {
            var actors = _match.Actors;
            foreach (var actor in actors.Players.Values)
                if (actor && actor.IsSpawned && actor.IsFree && !actor.Mask.Immobilized && Blocks(actor.Motor, from, to)) return true;
            var hunter = actors.Hunter;
            return hunter && hunter.IsSpawned && Blocks(hunter.Motor, from, to);
        }

        internal string Interact(ulong localPlayer, bool pressed)
        {
            if (!CanUse(localPlayer)) return null;
            var state = _motion.Value;
            if (state.Held != 0) return "Дверь остановилась. Освободите проход";
            if (state.At(_match.Now, Duration) != state.Goal)
                return state.Opening ? "Дверь открывается…" : "Дверь закрывается…";
            bool open = !state.Opening;
            if (Occupied(state.Goal, open ? 1f : 0f)) return "Освободите место для двери";
            if (pressed) SetDoorRpc(open);
            return open ? "G   Открыть дверь" : "G   Закрыть дверь";
        }

        [Rpc(SendTo.Server)]
        private void SetDoorRpc(bool open, RpcParams rpc = default)
        {
            if (!IsServer || !CanUse(rpc.Receive.SenderClientId)) return;
            var state = _motion.Value;
            if (state.Held != 0 || state.Opening == open || state.At(_match.Now, Duration) != state.Goal) return;
            byte goal = (byte)(open ? 1 : 0);
            if (Occupied(state.Goal, goal)) return;
            _motion.Value = new DoorMotion { Since = _match.Now, From = state.Goal, Goal = goal };
            if (_match.Actors.Players.TryGetValue(rpc.Receive.SenderClientId, out var actor))
                actor.Movement.Gesture(false, default);
            else _match.Actors.Hunter.Movement.Gesture(false, default);
            _match.DoorSound(_hinge.position);
        }

        private void Update()
        {
            if (!IsSpawned) return;
            var state = _motion.Value;
            double now = _match.Now;
            float t = state.At(now, Duration);
            if (IsServer && _previous != state.Goal)
            {
                bool blocked = Occupied(_previous, state.Goal);
                if (blocked != (state.Held != 0))
                {
                    state.Held = (byte)(blocked ? 1 : 0);
                    state.Since = now;
                    state.From = t = _previous;
                    _motion.Value = state;
                }
            }
            if (_previous != t) Apply(t);
        }
    }
}
