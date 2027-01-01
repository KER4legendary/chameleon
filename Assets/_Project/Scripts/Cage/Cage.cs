using Chameleon.Players;
using Chameleon.Core;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Cage
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed class Cage : NetworkBehaviour
    {
        [SerializeField] private CageConfig _config;
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private Transform _door, _seat;
        [SerializeField] private Transform[] _extraSeats;
        [SerializeField] private Vector3[] _returns, _traps;
        private int[] _order;
        private readonly NetworkVariable<Prisoners> _roster = new NetworkVariable<Prisoners>();
        private Vector3 _closed;
        private float _open;
        private int _lastCount;
        private double _openUntil;
        public Transform Seat => _seat;
        public int Slot(ulong id) => id == LobbyState.Nobody ? -1 : _roster.Value.Index(id);
        public ulong At(int index) => _roster.Value.At(index);
        public Transform Anchor(ulong id)
        {
            int index = Slot(id);
            if (index >= 0 && index < Prisoners.Capacity && _events.Round && _events.Round.Departing) return _events.Round.Passenger(index);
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
        public bool CanPlace(Vector3 position)
        {
            var hunter = _events.Hunter;
            if (!IsSpawned || !hunter || _roster.Value.Index(LobbyState.Nobody) < 0 ||
                Vector3.Distance(position, transform.position) > _config.Radius) return false;
            var height = Vector3.up * hunter.Motor.center.y;
            return Poacher.CaptureQuery.Visible(position + height, transform.position + height,
                hunter.transform, transform);
        }

        private void Awake()
        {
            _closed = _door.localPosition;
            _order = new int[_returns.Length];
        }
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
            seats.Remove(id);
            _roster.Value = seats;
        }

        internal bool TryPlace(PlayerCapture victim, Vector3 position)
        {
            if (!IsServer || !CanPlace(position) || !victim ||
                Slot(victim.ActorId) >= 0 || victim.State != PlayerCaptureState.Caught) return false;
            var seats = _roster.Value;
            if (!seats.Admit(victim.ActorId)) return false;
            _roster.Value = seats;
            if (victim.ServerCage()) return true;
            Vacate(victim.ActorId);
            return false;
        }

        internal bool Unlock(ref Chameleon.Evidence.Contribution file, PlayerCapture rescuer)
        {
            if (!IsServer || !IsSpawned || !rescuer || !rescuer.IsFree || rescuer.Mask.Immobilized ||
                file.Owner != rescuer.ActorId || file.Key == 0 || !_events.Round ||
                !_events.Round.Reach(rescuer, transform, _events.Round.Config.KeyRange)) return false;
            if (!Release(OccupantClientId)) return false;
            file.Key = 0;
            return true;
        }

        internal bool Release(ulong id)
        {
            if (!IsServer || !IsSpawned || Slot(id) < 0 ||
                !_events.Players.TryGetValue(id, out var player) || !player) return false;
            if (!TryReturn(player.Motor, out var feet) ||
                !player.ServerRescue(feet, Random.Range(0f, 360f))) return false;
            Vacate(id);
            return true;
        }

        private bool TryReturn(CharacterController motor, out Vector3 feet)
        {
            feet = default;
            if (!IsSpawned || !IsServer || !_events.Hunter) return false;
            Physics.SyncTransforms();
            Vector3 candidate = default;
            int index = ReturnSites.Pick(_order, i => IsReturnClear(_returns[i], motor, out candidate));
            feet = candidate;
            return index >= 0;
        }

        public bool IsReturnClear(Vector3 site, CharacterController motor, out Vector3 feet)
        {
            feet = default;
            if (!IsServer || !IsSpawned || !_events.Hunter) return false;
            if (!Physics.Raycast(site + Vector3.up, Vector3.down, out var hit, 2f, ~0,
                QueryTriggerInteraction.Ignore) || !(hit.collider is MeshCollider) ||
                !hit.collider.name.StartsWith("Soil_", System.StringComparison.Ordinal) ||
                Vector3.Angle(hit.normal, Vector3.up) > motor.slopeLimit || WaterZone.Submerged(hit.point)) return false;
            if (Vector3.Distance(hit.point, transform.position) < _config.CageClearance ||
                Vector3.Distance(hit.point, _events.Hunter.transform.position) < _config.HunterClearance) return false;
            foreach (var trap in _traps)
                if (Vector3.Distance(hit.point, trap) < _config.TrapClearance) return false;
            foreach (var actor in _events.Players.Values)
                if (actor && Vector3.Distance(hit.point, actor.transform.position) < _config.ActorClearance) return false;

            float r = motor.radius + motor.skinWidth;
            feet = hit.point + Vector3.up * (motor.skinWidth * 2 + r * (1f / hit.normal.y - 1f));
            return !Physics.CheckCapsule(feet + Vector3.up * r, feet + Vector3.up * (motor.height - motor.radius),
                r, ~0, QueryTriggerInteraction.Collide);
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
            _door.localPosition = _closed + Vector3.up * Mathf.SmoothStep(0, _config.Lift, amount);
        }
    }
}
