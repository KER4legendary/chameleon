using System;
using System.Collections.Generic;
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
        [SerializeField] private Transform _safe, _clue, _phone, _van;
        [SerializeField] private Transform[] _evidenceSpots;
        private RoundState _authority, _placed;
        private readonly Dictionary<ulong, Contribution> _files = new();
        private readonly HashSet<ulong> _caught = new();
        private bool _resultsVisible;
        private static int _previousPair = -1, _previousSafeSpot = -1, _previousClueSpot = -1, _previousPhoneSpot = -1;
        private Vector3 _parked;
        private readonly Transform[] _passengers = new Transform[Chameleon.Cage.Prisoners.Capacity];
        private Chameleon.Cage.Cage _cell;
        private LobbySync _room;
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
        internal PlayerCapture LocalPlayer
        {
            get
            {
                if (_events.Players.TryGetValue(NetworkManager.LocalClientId, out var actor)) return actor;
                var hunter = _events.Hunter;
                return hunter && hunter.IsOwner && hunter.NetworkObject.IsPlayerObject ? hunter.Movement.Capture : null;
            }
        }

        public RoundState State
        {
            get
            {
                if (IsServer) return _authority;
                var local = IsSpawned ? LocalPlayer : null;
                return local ? local.Report.Round : default;
            }
        }
        public bool Ended => State.Phase == RoundPhase.Results;
        public bool Departing => Ended && State.Result != RoundResult.Arrest;
        public Transform Passenger(int slot) => slot < 0 || slot >= _passengers.Length ? _van : _passengers[slot];
        internal RoundConfig Config => _config;
        internal CaptureEvents Actors => _events;
        internal Transform Phone => _phone;
        internal Transform Safe => _safe;
        internal Transform Clue => _clue;
        internal double Now => NetworkManager.ServerTime.Time;
        internal event Action<ulong, Response, int> Feedback;
        internal event Action<CampCue, Vector3, int> Sound;
        internal event Action Closed;

        private void Awake()
        {
            _cell = GetComponent<Chameleon.Cage.Cage>();
            _room = GetComponent<LobbySync>();
            Effects = GetComponent<Chameleon.Camp.WorldEffects>();
            World = GetComponent<Chameleon.Camp.CampWorld>();
            _door = GetComponent<Chameleon.Camp.CabinDoor>();
            _parked = _van.position;
            for (int i = 0; i < _passengers.Length; ++i)
            {
                var place = new GameObject("Van seat " + (i + 1)).transform;
                place.SetParent(_van, false);
                place.localPosition = new Vector3(-1.85f + (i / 2) * 1.15f, 1.1f, i % 2 == 0 ? -.57f : .57f);
                _passengers[i] = place;
            }
            PlaceEvidence(default, default);
            RenderObjects(default, 0);
        }

        public override void OnNetworkSpawn()
        {
            _events.Round = this;
            if (IsServer)
            {
                _authority = default;
                _files.Clear();
                _caught.Clear();
                _events.OnCaught += OnCatch;
                _events.OnFreed += OnRelease;
                NetworkManager.OnClientDisconnectCallback += OnLeft;
            }
            RenderObjects(State, Now);
        }

        public override void OnNetworkDespawn()
        {
            ClearMasks();
            _authority = default;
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
            _files.Clear();
            _authority = default;
            _events.Close();
            if (Tutorial != null) Closed?.Invoke();
        }

        private void PlaceEvidence(RoundState before, RoundState after)
        {
            bool active = after.Phase != RoundPhase.Lobby;
            if (active)
            {
                if (before.Phase != RoundPhase.Lobby && before.SafeSpot == after.SafeSpot &&
                    before.ClueSpot == after.ClueSpot && before.PhoneSpot == after.PhoneSpot) return;
                var safe = _evidenceSpots[after.SafeSpot];
                var clue = _evidenceSpots[after.ClueSpot];
                var phone = _evidenceSpots[after.PhoneSpot];
                _phone.SetPositionAndRotation(phone.position, phone.rotation);
                _safe.SetPositionAndRotation(safe.position, safe.rotation);
                _clue.SetPositionAndRotation(clue.position, clue.rotation);
            }
            _safe.gameObject.SetActive(active);
            _clue.gameObject.SetActive(active);
            _phone.gameObject.SetActive(active);
        }

        private void RenderObjects(RoundState s, double now)
        {
            if (!_placed.Equals(s))
            {
                PlaceEvidence(_placed, s);
                _placed = s;
            }
            bool results = s.Phase == RoundPhase.Results;
            if (results && !_resultsVisible) _events.Close();
            _resultsVisible = results;
            float departure = s.Phase == RoundPhase.Results && s.Result != RoundResult.Arrest
                ? Mathf.Clamp01((float)(now - s.Finish) / _config.DriveSeconds) : 0;
            _van.position = _parked + _van.right * (_config.DriveDistance * departure * departure);
        }

        private void Publish(RoundState state)
        {
            RoundRules.Step(ref state, _config, Now, CaseGoal);
            _authority = state;
            var hunter = _events.Hunter;
            if (hunter && hunter.IsSpawned && hunter.NetworkObject.IsPlayerObject)
                hunter.Movement.Capture.Report = new RoundReport { Round = state.ForRole(true) };

            var report = new RoundReport { Round = state.ForRole(false) };
            foreach (var file in _files.Values)
                report.Team.Add(new TeamEntry { Owner = file.Owner, Pocket = file.Pocket });
            foreach (var actor in _events.Players.Values)
            {
                if (!actor || !actor.IsSpawned || !_files.TryGetValue(actor.ActorId, out report.Local)) continue;
                actor.Report = report;
            }
        }

        private void OnRelease(ulong id) => _caught.Remove(id);

        internal bool ReturnTutorialTarget()
        {
            if (!IsSpawned || !IsHost || Tutorial?.Hunter != true ||
                !_cell.Release(TutorialProgress.TargetId)) return false;
            var state = State;
            state.HunterScore = 0;
            Publish(state);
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
            if (_files.TryGetValue(id, out var file))
            {
                int seized = CaseLedger.Confiscate(ref file, ref state);
                _files[id] = file;
                if (seized > 0) actor.FeedbackRpc(Response.Confiscated, seized);
            }
            Publish(state);
            if (Ended) FinishRound();
        }

        private void OnLeft(ulong id)
        {
            if (!IsSpawned || !IsServer || Ended) return;
            OnRelease(id);
            if (!_files.TryGetValue(id, out var file)) return;
            _files.Remove(id);
            var state = State;
            CaseLedger.Confiscate(ref file, ref state);
            Publish(state);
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
                _previousPair = RoundRules.PickIndex(_config.Codes.Length, _previousPair);
                if (Tutorial != null)
                    state = TutorialProgress.Begin(Now, _previousPair, _config, _evidenceSpots.Length, _previousPhoneSpot);
                else
                {
                    _previousSafeSpot = RoundRules.PickIndex(_evidenceSpots.Length, _previousSafeSpot);
                    _previousClueSpot = RoundRules.PickIndex(_evidenceSpots.Length, _previousClueSpot, _previousSafeSpot);
                    int phone = RoundRules.PickIndex(_evidenceSpots.Length, _previousPhoneSpot,
                        _previousSafeSpot, _previousClueSpot);
                    state = RoundRules.Begin(Now, _previousPair, _previousSafeSpot, _previousClueSpot, phone);
                }
                _previousPhoneSpot = state.PhoneSpot;
                if (World) World.Begin();
            }
            bool joined = false;
            foreach (var actor in _events.Players.Values)
            {
                if (!actor || !actor.IsSpawned || !actor.NetworkObject.IsPlayerObject || _files.ContainsKey(actor.ActorId)) continue;
                _files.Add(actor.ActorId, new Contribution { Owner = actor.ActorId });
                joined = true;
            }
            RoundRules.Step(ref state, _config, Now, CaseGoal);
            if (Multiplayer) RoundRules.CheckCage(ref state, Now, _events.Players.Count, _cell.Count);
            if (joined || !state.Equals(State)) Publish(state);
            if (Ended) FinishRound();
        }

        private void ClearMasks()
        {
            if (IsServer)
                foreach (var actor in _events.Players.Values)
                    if (actor && actor.IsSpawned && actor.Mask) actor.Mask.ForceNormal();
        }

        private void FinishRound()
        {
            ClearMasks();
            if (State.Result == RoundResult.Arrest) CueRpc(CampCue.Siren, _phone.position, 0);
        }

        internal static bool Near(Vector3 position, Transform point, float range) =>
            (position - point.position).sqrMagnitude <= range * range;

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

        private bool Photo(PlayerCapture actor, int sequence, Vector3 aim, ref Contribution file, ref RoundState state)
        {
            if (file.CameraReady > Now || !_events.Hunter ||
                !(aim.sqrMagnitude > .98f && aim.sqrMagnitude < 1.02f)) return false;
            int points = Preview(actor, aim, out _);
            if (!CaseLedger.Photograph(ref file, ref state, sequence, points, Now, _config)) return false;
            actor.Movement.Gesture(true, aim);
            actor.FeedbackRpc(points > 0 ? Response.Photo : Response.Miss, points);
            return true;
        }

        internal void Execute(PlayerCapture actor, RoundCommand action, int value, Vector3 aim)
        {
            if (!IsServer || !IsSpawned || Ended || !actor || !actor.NetworkObject.IsPlayerObject || !actor.IsSpawned || actor.Role != PlayerRole.Chameleon ||
                State.Phase == RoundPhase.Lobby || !_events.Players.TryGetValue(actor.OwnerClientId, out var current) ||
                current != actor) return;
            ulong id = actor.OwnerClientId;
            if (!actor.IsFree || actor.Mask.Immobilized) return;
            if (!_files.TryGetValue(id, out var file)) return;
            var state = State;
            int amount = 0;
            Response response;
            switch (action)
            {
                case RoundCommand.Photograph:
                    if (!Photo(actor, value, aim, ref file, ref state)) return;
                    _files[id] = file;
                    Publish(state);
                    return;
                case RoundCommand.CallPolice:
                    if (!Reach(actor, _phone, _config.Reach) ||
                        !RoundRules.CallPolice(ref state, Now, _config, id, CaseGoal)) return;
                    actor.Movement.Gesture(false, default);
                    if (Tutorial != null && Tutorial.ResumeAfterArrest(ref state, Now, _config, _evidenceSpots.Length))
                    {
                        _previousPhoneSpot = state.PhoneSpot;
                        _files[id] = new Contribution { Owner = id };
                        CueRpc(CampCue.Siren, _phone.position, 0);
                    }
                    Publish(state);
                    if (Ended) FinishRound();
                    return;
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
                default: return;
            }
            _files[id] = file;
            Publish(state);
            actor.Movement.Gesture(false, default);
            actor.FeedbackRpc(response, amount);
        }

        internal void Notify(ulong id, Response response, int amount) => Feedback?.Invoke(id, response, amount);

        [Rpc(SendTo.ClientsAndHost)]
        private void CueRpc(CampCue cue, Vector3 origin, int variant) => Sound?.Invoke(cue, origin, variant);
    }
}
