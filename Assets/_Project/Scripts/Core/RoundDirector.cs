using System;
using Chameleon.Evidence;
using Chameleon.Poacher;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Core
{
    [DisallowMultipleComponent]
    public sealed class RoundDirector : NetworkBehaviour
    {
        [SerializeField] private RoundConfig _config;
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private Transform _safe, _clue, _mail, _van, _zone, _lure;
        [SerializeField] private Transform[] _evidenceSpots;
        private readonly NetworkVariable<RoundState> _state = new NetworkVariable<RoundState>();
        private NetworkList<Contribution> _files;
        private readonly System.Collections.Generic.HashSet<ulong> _caught = new System.Collections.Generic.HashSet<ulong>();
        private bool _resultsVisible;
        private static int _previousPair = -1, _previousSafeSpot = -1, _previousClueSpot = -1;
        private Vector3 _parked;
        private readonly Transform[] _passengers = new Transform[Chameleon.Cage.Prisoners.Capacity];
        private Chameleon.Cage.Cage _cell;
        private LobbySync _room;
        internal Chameleon.Camouflage.FlyHunt Flies { get; private set; }
        internal Camouflage.ObjectReservations Reservations { get; } = new();
        internal Chameleon.Camp.WorldEffects Effects { get; private set; }
        internal Chameleon.Camp.CampWorld World { get; private set; }
        private Chameleon.Camp.CabinDoor _door;
        internal Chameleon.Camp.CabinDoor Door => _door;
        internal void Shutter(Vector3 origin) => Sound?.Invoke(CampCue.Shutter, origin, 0);
        internal void DoorSound(Vector3 origin) => CueRpc(CampCue.CabinHinge, origin, 0);
        internal bool Multiplayer => _room && !_room.Practice;
        internal TutorialProgress Tutorial => _room ? _room.Tutorial : null;
        internal int CaseGoal => Tutorial == null ? _config.Goal : TutorialProgress.CaseGoal(_config);
        internal string NameOf(ulong id) => Tutorial != null ? (id == TutorialProgress.TargetId ? "Мишень" : "Вы") :
            _room ? _room.State.NameOf(id) : $"Игрок {id + 1}";
        public RoundState State => _state.Value;
        public bool Ended => State.Phase == RoundPhase.Results;
        public bool Departing => Ended && State.Result != RoundResult.Arrest;
        public bool Suspicious => State.Phase == RoundPhase.Finale && State.BaitUntil > Now;
        public bool Guarded => State.Phase != RoundPhase.Lobby && !Ended && RoundRules.Guarded(State, Now, _config);
        public Transform Passenger(int slot) => slot < 0 || slot >= _passengers.Length ? _van : _passengers[slot];
        internal RoundConfig Config => _config;
        internal CaptureEvents Actors => _events;
        internal Transform Mail => _mail;
        internal Transform Safe => _safe;
        internal Transform Clue => _clue;
        internal Transform Zone => _zone;
        internal NetworkList<Contribution> Scores => _files;
        internal double Now => NetworkManager.ServerTime.Time;
        internal event Action<ulong, Response, int> Feedback;
        internal event Action<CampCue, Vector3, int> Sound;
        internal event Action Closed;

        private void Awake()
        {
            _files = new NetworkList<Contribution>();
            _cell = GetComponent<Chameleon.Cage.Cage>();
            _room = GetComponent<LobbySync>();
            Effects = GetComponent<Chameleon.Camp.WorldEffects>();
            World = GetComponent<Chameleon.Camp.CampWorld>();
            _door = GetComponent<Chameleon.Camp.CabinDoor>();
            Flies = GetComponent<Chameleon.Camouflage.FlyHunt>();
            _parked = _van.position;
            for (int i = 0; i < _passengers.Length; ++i)
            {
                var place = new GameObject("Van seat " + (i + 1)).transform;
                place.SetParent(_van, false);
                place.localPosition = new Vector3(-1.85f + (i / 2) * 1.15f, 1.1f, i % 2 == 0 ? -.57f : .57f);
                _passengers[i] = place;
            }
            _zone.localScale = new Vector3(_config.ZoneRadius / 8f, 1, _config.ZoneRadius / 8f);
            PlaceEvidence(default, default);
            RenderObjects(default, 0);
        }

        public override void OnNetworkSpawn()
        {
            _events.Round = this;
            if (IsServer)
            {
                _state.Value = default;
                _files.Clear();
                _caught.Clear();
                _events.OnCaught += OnCatch;
                _events.OnFreed += OnRelease;
                NetworkManager.OnClientDisconnectCallback += OnLeft;
            }
            _state.OnValueChanged += PlaceEvidence;
            PlaceEvidence(default, State);
            RenderObjects(State, Now);
        }

        public override void OnNetworkDespawn()
        {
            ClearMasks();
            _state.OnValueChanged -= PlaceEvidence;
            PlaceEvidence(State, default);
            _events.OnCaught -= OnCatch;
            _events.OnFreed -= OnRelease;
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= OnLeft;
            if (_events.Round == this) _events.Round = null;
            Closed?.Invoke();
            RenderObjects(default, 0);
        }

        internal void ResetForLobby()
        {
            if (!IsServer || !IsSpawned) return;
            ClearMasks();
            _caught.Clear();
            _cell.ResetSeats();
            if (World) World.ResetWorld();
            if (_door) _door.ResetForLobby();
            if (Flies) Flies.ResetForLobby();
            _files.Clear();
            _state.Value = default;
            _events.Close();
            if (Tutorial != null) Closed?.Invoke();
        }

        private void PlaceEvidence(RoundState before, RoundState after)
        {
            bool active = after.Phase != RoundPhase.Lobby;
            if (active)
            {
                if (before.Phase != RoundPhase.Lobby && before.SafeSpot == after.SafeSpot &&
                    before.ClueSpot == after.ClueSpot) return;
                var safe = _evidenceSpots[after.SafeSpot];
                var clue = _evidenceSpots[after.ClueSpot];
                _safe.SetPositionAndRotation(safe.position, safe.rotation);
                _clue.SetPositionAndRotation(clue.position, clue.rotation);
            }
            _safe.gameObject.SetActive(active);
            _clue.gameObject.SetActive(active);
        }

        private void RenderObjects(RoundState s, double now)
        {
            bool results = s.Phase == RoundPhase.Results;
            if (results && !_resultsVisible) _events.Close();
            _resultsVisible = results;
            bool finale = s.Phase == RoundPhase.Finale;
            if (_zone.gameObject.activeSelf != finale) _zone.gameObject.SetActive(finale);
            bool show = finale && s.BaitUntil > now;
            if (_lure.gameObject.activeSelf != show) _lure.gameObject.SetActive(show);
            float departure = s.Phase == RoundPhase.Results && s.Result != RoundResult.Arrest
                ? Mathf.Clamp01((float)(now - s.Finish) / _config.DriveSeconds) : 0;
            _van.position = _parked + _van.right * (_config.DriveDistance * departure * departure);
        }

        internal int FileIndex(ulong id)
        {
            for (int i = 0; i < _files.Count; ++i) if (_files[i].Owner == id) return i;
            return -1;
        }

        private int Register(ulong id)
        {
            int index = FileIndex(id);
            if (index >= 0) return index;
            _files.Add(new Contribution { Owner = id });
            return _files.Count - 1;
        }

        private void OnRelease(ulong id) => _caught.Remove(id);

        internal bool ReturnTutorialTarget()
        {
            if (!IsSpawned || !IsHost || Tutorial?.Hunter != true ||
                !_cell.Release(TutorialProgress.TargetId)) return false;
            var state = State;
            state.HunterScore = 0;
            _state.Value = state;
            return true;
        }

        private void OnCatch(ulong id)
        {
            var state = State;
            if (!IsServer || !_events.Players.TryGetValue(id, out var actor) ||
                actor.State != PlayerCaptureState.Caught ||
                !RoundRules.ScoreCapture(ref state, Now, _config, _caught, id,
                    !actor.NetworkObject.IsPlayerObject && Tutorial == null)) return;
            CueRpc(CampCue.NetSnap, actor.Center, 0);
            if (!actor.NetworkObject.IsPlayerObject)
            {
                _state.Value = state;
                if (Ended) FinishRound();
                return;
            }
            int index = Register(id);
            var file = _files[index];
            int seized = CaseLedger.Confiscate(ref file, ref state);
            _state.Value = state;
            _files[index] = file;
            if (Ended) FinishRound();
            if (seized > 0) FeedbackRpc(id, Response.Confiscated, seized);
        }

        private void OnLeft(ulong id)
        {
            if (!IsSpawned || !IsServer || Ended) return;
            OnRelease(id);
            int index = FileIndex(id);
            if (index < 0) return;
            var file = _files[index];
            var state = State;
            CaseLedger.Confiscate(ref file, ref state);
            _state.Value = state;
            if (file.Delivered == 0) _files.RemoveAt(index);
            else _files[index] = file;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer && !Ended && (!_room || _room.Practice || _room.State.Phase == LobbyPhase.Playing)) Advance();
            RenderObjects(State, Now);
        }

        private void Advance()
        {
            var hunter = _events.Hunter;
            if (!hunter) return;
            var state = State;
            if (state.Phase == RoundPhase.Lobby)
            {
                if (_events.Players.Count == 0 && !(_room && _room.Practice)) return;
                if (Tutorial != null)
                    state = TutorialProgress.Begin(Now, RoundRules.PickIndex(_config.Codes.Length, -1), _config);
                else
                {
                    _previousPair = RoundRules.PickIndex(_config.Codes.Length, _previousPair);
                    _previousSafeSpot = RoundRules.PickIndex(_evidenceSpots.Length, _previousSafeSpot);
                    _previousClueSpot = RoundRules.PickIndex(_evidenceSpots.Length, _previousClueSpot, _previousSafeSpot);
                    state = RoundRules.Begin(Now, _previousPair, _config, _previousSafeSpot, _previousClueSpot);
                }
                if (World) World.Begin();
            }
            foreach (var actor in _events.Players.Values)
                if (actor && actor.IsSpawned && actor.NetworkObject.IsPlayerObject) Register(actor.OwnerClientId);
            Vector3 position = hunter.transform.position;
            RoundRules.Step(ref state, _config, Now, Inside(position),
                Near(position, _mail, _config.MailboxRadius));
            if (Multiplayer) RoundRules.CheckCage(ref state, Now, _events.Players.Count, _cell.Count);
            if (Tutorial != null && Tutorial.ResumeAfterArrest(ref state, Now, _config))
            {
                for (int i = 0; i < _files.Count; ++i)
                    _files[i] = new Contribution { Owner = _files[i].Owner };
                CueRpc(CampCue.Siren, _zone.position, 0);
            }
            if (!state.Equals(State)) _state.Value = state;
            if (Ended) FinishRound();
        }

        private void ClearMasks()
        {
            if (IsServer)
                foreach (var actor in _events.Players.Values)
                    if (actor && actor.IsSpawned && actor.Mask) actor.Mask.ForceNormal();
            Reservations.Clear();
        }

        private void FinishRound()
        {
            ClearMasks();
            CueRpc(CampCue.Siren, _zone.position, 0);
        }

        internal static bool Near(Vector3 position, Transform point, float range) =>
            (position - point.position).sqrMagnitude <= range * range;

        internal bool Inside(Vector3 position)
        {
            var delta = position - _zone.position;
            delta.y = 0;
            return delta.sqrMagnitude <= _config.ZoneRadius * _config.ZoneRadius;
        }

        internal bool Reach(PlayerCapture actor, Transform target, float distance)
        {
            if (!Near(actor.transform.position, target, distance)) return false;
            return CaptureQuery.Visible(actor.Center, target.position + Vector3.up * actor.Motor.center.y,
                actor.transform, target);
        }

        // Preview and server use the same test. Only Photo updates the authoritative ledger.
        internal int Preview(PlayerCapture actor, Vector3 aim, out float distance)
        {
            var hunter = _events.Hunter;
            distance = 0;
            if (!hunter || !(aim.sqrMagnitude > .98f && aim.sqrMagnitude < 1.02f)) return 0;
            distance = Vector3.Distance(actor.transform.position, hunter.transform.position);
            int value = CaseLedger.PhotoValue(distance, hunter.Carrying, _config);
            if (value == 0) return 0;
            Vector3 origin = actor.Center;
            Vector3 chest = Vector3.Lerp(hunter.transform.position, hunter.Position, .58f);
            float threshold = Mathf.Cos(_config.AimTolerance * Mathf.Deg2Rad);
            bool visible = (Vector3.Dot(aim, (chest - origin).normalized) >= threshold &&
                CaptureQuery.Visible(origin, chest, actor.transform, hunter.transform)) ||
                (Vector3.Dot(aim, (hunter.Position - origin).normalized) >= threshold &&
                CaptureQuery.Visible(origin, hunter.Position, actor.transform, hunter.transform));
            return visible ? value : 0;
        }

        private bool Photo(PlayerCapture actor, int sequence, Vector3 aim, ref Contribution file)
        {
            if (file.CameraReady > Now || !_events.Hunter ||
                !(aim.sqrMagnitude > .98f && aim.sqrMagnitude < 1.02f)) return false;
            int points = Preview(actor, aim, out _);
            if (!CaseLedger.Photograph(ref file, sequence, points, Now, _config)) return false;
            actor.Movement.Gesture(true, aim);
            FeedbackRpc(actor.OwnerClientId, points > 0 ? Response.Photo : Response.Miss, points);
            return true;
        }

        internal void Execute(PlayerCapture actor, RoundCommand action, int value, Vector3 aim)
        {
            if (!IsServer || !IsSpawned || Ended || !actor || !actor.NetworkObject.IsPlayerObject || !actor.IsSpawned || actor.Role != PlayerRole.Chameleon ||
                State.Phase == RoundPhase.Lobby || !_events.Players.TryGetValue(actor.OwnerClientId, out var current) ||
                current != actor) return;
            ulong id = actor.OwnerClientId;
            if (!actor.IsFree || actor.Mask.IsProp) return;
            int index = Register(id);
            var file = _files[index];
            var state = State;
            int amount = 0;
            Response response;
            switch (action)
            {
                case RoundCommand.Photograph:
                    if (state.Phase != RoundPhase.CaseBuilding || !Photo(actor, value, aim, ref file)) return;
                    _files[index] = file;
                    return;
                case RoundCommand.Submit:
                    if (!Reach(actor, _mail, _config.Reach)) return;
                    amount = file.Pocket;
                    if (!CaseLedger.Submit(ref file, ref state, CaseGoal)) return;
                    response = Response.Submitted;
                    CueRpc(state.Phase == RoundPhase.Finale ? CampCue.Siren : CampCue.Deposit, _mail.position, 0);
                    break;
                case RoundCommand.Safe:
                    if (!Reach(actor, _safe, _config.Reach) || value < 0 || value > 9999 || Now < file.SafeReady) return;
                    int before = file.Pocket;
                    if (CaseLedger.Open(ref file, ref state, value, Now, _config))
                    {
                        amount = file.Pocket - before;
                        response = file.Key != 0 ? Response.Open : Response.KeyUnavailable;
                        CueRpc(CampCue.Safe, _safe.position, 0);
                    }
                    else response = Response.WrongCode;
                    break;
                case RoundCommand.Key:
                    if (!_cell.Unlock(ref file, actor)) return;
                    response = Response.Freed;
                    CueRpc(CampCue.Key, transform.position, 0);
                    break;
                case RoundCommand.Bait:
                    if (!Inside(actor.transform.position) || !RoundRules.Lure(ref state, Now, _config)) return;
                    response = Response.Bait;
                    CueRpc(CampCue.Knock, _lure.position, 0);
                    break;
                default: return;
            }
            _files[index] = file;
            if (!state.Equals(State)) _state.Value = state;
            actor.Movement.Gesture(false, default);
            FeedbackRpc(id, response, amount);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void FeedbackRpc(ulong id, Response response, int amount)
        {
            if (NetworkManager.LocalClientId == id) Feedback?.Invoke(id, response, amount);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void CueRpc(CampCue cue, Vector3 origin, int variant) => Sound?.Invoke(cue, origin, variant);
    }
}
