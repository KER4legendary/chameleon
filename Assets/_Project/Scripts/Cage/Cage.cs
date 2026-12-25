using System;
using Chameleon.Core;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Cage
{
    // One atomic roster. A leaving player does not change anyone else's seat or pilot index.
    public struct Prisoners : INetworkSerializeByMemcpy, IEquatable<Prisoners>
    {
        public const int Capacity = 5;
        private ulong _a, _b, _c, _d, _e;
        // Zero-filled network storage means empty. Client 0 (the host) is encoded as 1.
        public ulong At(int i) => unchecked((i == 0 ? _a : i == 1 ? _b : i == 2 ? _c : i == 3 ? _d : _e) - 1UL);
        public int Index(ulong id)
        {
            for (int i = 0; i < Capacity; ++i) if (At(i) == id) return i;
            return -1;
        }
        public void Set(int i, ulong id)
        {
            id = unchecked(id + 1UL);
            switch (i)
            {
                case 0: _a = id; break;
                case 1: _b = id; break;
                case 2: _c = id; break;
                case 3: _d = id; break;
                case 4: _e = id; break;
            }
        }
        public bool Equals(Prisoners p) => _a == p._a && _b == p._b && _c == p._c && _d == p._d && _e == p._e;
    }

    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed class Cage : NetworkBehaviour
    {
        [SerializeField] private CageConfig _config;
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private Transform _door, _seat;
        [SerializeField] private Transform[] _extraSeats, _exits;
        private readonly NetworkVariable<Prisoners> _roster = new NetworkVariable<Prisoners>();
        private Quaternion _closed;
        private float _open;
        private int _lastCount;
        private double _openUntil;
        public Transform Seat => _seat;
        public int Slot(ulong id) => id == LobbyState.Nobody ? -1 : _roster.Value.Index(id);
        public ulong At(int index) => _roster.Value.At(index);
        public Transform Anchor(ulong id)
        {
            int index = Slot(id);
            if (_events.Round && _events.Round.Departing) return _events.Round.Passenger(index);
            return index <= 0 ? Seat : _extraSeats[index - 1];
        }
        public int Count
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Prisoners.Capacity; ++i) if (At(i) != LobbyState.Nobody) ++count;
                return count;
            }
        }
        public ulong OccupantClientId
        {
            get
            {
                for (int i = 0; i < Prisoners.Capacity; ++i) if (At(i) != LobbyState.Nobody) return At(i);
                return LobbyState.Nobody;
            }
        }
        public bool CanPlace(Vector3 position) => IsSpawned && _roster.Value.Index(LobbyState.Nobody) >= 0 &&
            Vector3.Distance(position, transform.position) <= _config.Radius;

        private void Awake() => _closed = _door.localRotation;
        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _roster.Value = default;
                NetworkManager.OnClientDisconnectCallback += Vacate;
            }
            _events.Cell = this;
            _lastCount = Count;
            _openUntil = 0;
            SetOpen(_lastCount == 0 ? 1f : 0f);
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= Vacate;
            if (_events.Cell == this) _events.Cell = null;
            SetOpen(1);
        }

        internal void ResetSeats()
        {
            if (IsServer) _roster.Value = default;
        }

        private void Vacate(ulong id)
        {
            if (!IsSpawned || !IsServer || id == LobbyState.Nobody) return;
            var seats = _roster.Value;
            seats.Set(seats.Index(id), LobbyState.Nobody);
            _roster.Value = seats;
        }

        internal bool TryPlace(PlayerCapture victim, Vector3 position)
        {
            if (!IsServer || !CanPlace(position) || !victim ||
                Slot(victim.OwnerClientId) >= 0 || victim.State != PlayerCaptureState.Caught) return false;
            var seats = _roster.Value;
            seats.Set(seats.Index(LobbyState.Nobody), victim.OwnerClientId);
            _roster.Value = seats;
            if (victim.ServerCage()) return true;
            Vacate(victim.OwnerClientId);
            return false;
        }

        internal bool Rescue(ulong id)
        {
            if (!IsServer || Slot(id) < 0 || !_events.Players.TryGetValue(id, out var player) || !player) return false;
            var motor = player.Motor;
            Physics.SyncTransforms();
            for (int n = 0; n < _exits.Length; ++n)
            {
                var point = _exits[(Slot(id) + n) % _exits.Length];
                Vector3 p = point.position;
                if (Physics.CheckCapsule(p + Vector3.up * motor.radius, p + Vector3.up * (motor.height - motor.radius),
                    motor.radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (!player.ServerRescue(p, point.eulerAngles.y)) return false;
                Vacate(id);
                return true;
            }
            return false;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            int count = Count;
            double now = NetworkManager.ServerTime.Time;
            if (count != _lastCount)
            {
                _lastCount = count;
                _openUntil = now + _config.DoorSeconds;
            }
            var hunter = _events.Hunter;
            bool placing = hunter && hunter.Action == CaptureAction.Place;
            float target = count == 0 || placing || now < _openUntil ||
                (_events.Round && _events.Round.Departing) ? 1f : 0f;
            if (_open != target) SetOpen(Mathf.MoveTowards(_open, target, Time.deltaTime / _config.DoorSeconds));
        }

        private void SetOpen(float amount)
        {
            _open = amount;
            _door.localRotation = _closed * Quaternion.Euler(0, Mathf.SmoothStep(0, _config.OpenDegrees, amount), 0);
        }
    }
}
