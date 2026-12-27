using System;
using Chameleon.Evidence;
using Chameleon.Minigames;
using Chameleon.Poacher;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Core
{
    // Only the adapter knows about the match and the isolated simulations.
    public struct FlightState : INetworkSerializeByMemcpy
    {
        public GameFrame Frame;
        public int Version;
    }

    [DisallowMultipleComponent]
    public sealed class RoundDirector : NetworkBehaviour
    {
        [SerializeField] private RoundConfig _config;
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private Transform _safe, _clue, _mail, _fridge, _van, _zone, _lure;
        [SerializeField] private Transform[] _evidenceSpots;
        [SerializeField] private Transform[] _food;
        private readonly NetworkVariable<RoundState> _state = new NetworkVariable<RoundState>();
        private readonly NetworkVariable<FlightState> _flight = new NetworkVariable<FlightState>();
        private NetworkList<Contribution> _files;
        private readonly System.Collections.Generic.HashSet<ulong> _caught = new System.Collections.Generic.HashSet<ulong>();
        private IMinigameSession _game;
        private readonly ulong[] _crew = new ulong[GameFrame.Slots];
        private readonly int[] _draw = new int[CageGames.Count];
        private int _remaining, _version;
        private NetworkSceneManager _scenes;
        private NetworkSceneManager.VerifySceneBeforeLoadingDelegateHandler _previousFilter, _campFilter;
        private readonly double[] _inputAt = new double[GameFrame.Slots];
        private bool _fighting, _won, _resultsVisible;
        private double _nextFrame, _nextKnock;
        private static int _previousPair = -1, _previousSafeSpot = -1, _previousClueSpot = -1;
        private Vector3 _parked;
        private readonly Transform[] _passengers = new Transform[GameFrame.Slots];
        private Chameleon.Cage.Cage _cell;
        private LobbySync _room;
        internal Chameleon.Camouflage.FlyHunt Flies { get; private set; }
        internal Camouflage.ObjectReservations Reservations { get; } = new();
        internal Chameleon.Camp.WorldEffects Effects { get; private set; }
        internal Chameleon.Camp.CampWorld World { get; private set; }
        private Chameleon.Camp.CabinDoor _door;
        internal Chameleon.Camp.CabinDoor Door => _door;
        internal void DoorSound(Vector3 origin) => CueRpc(CampCue.CabinHinge, origin, 0);
        internal bool Multiplayer => _room && !_room.Practice;
        internal string NameOf(ulong id) => (id >> 63) != 0 ? "Дикий хамелеон" : _room ? _room.State.NameOf(id) : $"Игрок {id + 1}";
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
        internal Transform Fridge => _fridge;
        internal Transform Zone => _zone;
        internal Transform[] Food => _food;
        internal int InputVersion => _flight.Value.Version;
        internal GameFrame Flight => _flight.Value.Frame;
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
            foreach (var snack in _food) snack.gameObject.SetActive(false);
            PlaceEvidence(default, default);
            RenderObjects(default, 0);
        }

        public override void OnNetworkSpawn()
        {
            _events.Round = this;
            if (IsServer)
            {
                // The additive UI belongs only to a local prisoner. Do not copy it to late joiners.
                _scenes = NetworkManager.SceneManager;
                if (_scenes != null)
                {
                    string overlay = GetComponent<RoundClient>().FlightScene;
                    _previousFilter = _scenes.VerifySceneBeforeLoading;
                    _campFilter = (index, name, mode) => name != overlay &&
                        (_previousFilter == null || _previousFilter(index, name, mode));
                    _scenes.VerifySceneBeforeLoading = _campFilter;
                }
                _remaining = 0;
                _state.Value = default;
                _flight.Value = default;
                _files.Clear();
                _nextKnock = 0;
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
            if (_scenes != null && _scenes.VerifySceneBeforeLoading == _campFilter)
                _scenes.VerifySceneBeforeLoading = _previousFilter;
            _scenes = null;
            _previousFilter = _campFilter = null;
            _state.OnValueChanged -= PlaceEvidence;
            PlaceEvidence(State, default);
            _events.OnCaught -= OnCatch;
            _events.OnFreed -= OnRelease;
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= OnLeft;
            if (_events.Round == this) _events.Round = null;
            StopGame();
            Closed?.Invoke();
            RenderObjects(default, 0);
        }

        internal void ResetForLobby()
        {
            if (!IsServer || !IsSpawned) return;
            ClearMasks();
            StopGame();
            _caught.Clear();
            _remaining = 0;
            _cell.ResetSeats();
            if (World) World.ResetWorld();
            if (_door) _door.ResetForLobby();
            if (Flies) Flies.ResetForLobby();
            _files.Clear();
            _flight.Value = default;
            _state.Value = default;
            _nextKnock = 0;
            _events.Close();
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

        private void OnCatch(ulong id)
        {
            var state = State;
            if (!IsServer || !_events.Players.TryGetValue(id, out var actor) ||
                actor.State != PlayerCaptureState.Caught ||
                !RoundRules.ScoreCapture(ref state, Now, _config, _caught, id)) return;
            if (actor.IsBot)
            {
                _state.Value = state;
                if (Ended) FinishRound();
                return;
            }
            int index = Register(id);
            var file = _files[index];
            int seized = CaseLedger.Confiscate(ref file, ref state, Now, _config);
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
            CaseLedger.Confiscate(ref file, ref state, Now, _config);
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
                _previousPair = RoundRules.PickIndex(_config.Codes.Length, _previousPair);
                _previousSafeSpot = RoundRules.PickIndex(_evidenceSpots.Length, _previousSafeSpot);
                _previousClueSpot = RoundRules.PickIndex(_evidenceSpots.Length, _previousClueSpot, _previousSafeSpot);
                if (World) World.Begin();
                state = RoundRules.Begin(Now, _previousPair, _config, _previousSafeSpot, _previousClueSpot);
            }
            foreach (var actor in _events.Players.Values)
                if (actor && !actor.IsBot && actor.IsSpawned) Register(actor.OwnerClientId);
            Vector3 position = hunter.transform.position;
            RoundRules.Step(ref state, _config, Now, Inside(position),
                Near(position, _mail, _config.MailboxRadius));
            if (!state.Equals(State)) _state.Value = state;
            if (Ended) { FinishRound(); return; }
            if (_room) _room.Populate(_cell, Now);
            if (state.Phase == RoundPhase.CaseBuilding) AdvanceRecorders(hunter);
            AdvanceGame();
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
            StopGame();
            _flight.Value = default;
        }

        private void AdvanceRecorders(PoacherController hunter)
        {
            for (int i = 0; i < _files.Count; ++i)
            {
                var file = _files[i];
                if (file.Recorder != RecorderState.Listening ||
                    !_events.Players.TryGetValue(file.Owner, out var actor)) continue;
                bool audible = Near(file.MicPosition, hunter.transform, _config.MicRange) &&
                    CaptureQuery.Visible(file.MicPosition, hunter.Position, actor.transform, hunter.transform);
                if (CaseLedger.Listen(ref file, audible, Now, _config))
                {
                    FeedbackRpc(file.Owner, Response.Recorded, 0);
                    CueRpc(CampCue.Deposit, file.MicPosition, 0);
                }
                if (!file.Equals(_files[i])) _files[i] = file;
            }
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
            CueRpc(CampCue.Shutter, actor.Center, 0);
            FeedbackRpc(actor.OwnerClientId, points > 0 ? Response.Photo : Response.Miss, points);
            return true;
        }

        internal void Execute(PlayerCapture actor, RoundCommand action, int value, Vector3 aim)
        {
            if (!IsServer || !IsSpawned || Ended || !actor || actor.IsBot || !actor.IsSpawned || actor.Role != PlayerRole.Chameleon ||
                State.Phase == RoundPhase.Lobby || !_events.Players.TryGetValue(actor.OwnerClientId, out var current) ||
                current != actor) return;
            ulong id = actor.OwnerClientId;
            if (actor.State == PlayerCaptureState.Caged)
            {
                int slot = _cell.Slot(id);
                if (slot < 0 || slot >= GameFrame.Slots) return;
                if (action == RoundCommand.Pilot && _fighting && !_won && _crew[slot] == id &&
                    value >> 5 == _version && (value & 31) <= 17)
                {
                    value &= 31;
                    _game.Input(slot, value % 3 - 1, value / 3 % 3 - 1, value >= 9);
                    _inputAt[slot] = Now;
                }
                else if (action == RoundCommand.Knock && Now >= _nextKnock)
                {
                    var r = State;
                    if (RoundRules.Lure(ref r, Now, _config)) _state.Value = r;
                    _nextKnock = Now + _config.BaitCooldown;
                    CueRpc(CampCue.Knock, _cell.transform.position, 0);
                }
                return;
            }
            if (!actor.IsFree || actor.Mask.IsProp) return;
            if (action == RoundCommand.PracticeCell)
            {
                if (_room && _room.Practice && _events.Hunter && !_events.Hunter.NetworkObject.IsPlayerObject &&
                    _cell.CanPlace(_cell.transform.position) && actor.ServerCatch())
                    _cell.TryPlace(actor, _cell.transform.position);
                return;
            }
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
                case RoundCommand.Recorder:
                    if (state.Phase != RoundPhase.CaseBuilding || Now < file.MicReady) return;
                    if (file.Recorder == RecorderState.Packed)
                    {
                        if (!Physics.Raycast(actor.Center, Vector3.down, out var surface, actor.Motor.height,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                            surface.collider is CharacterController || Chameleon.Players.WaterZone.Submerged(surface.point)) return;
                        file.MicPosition = surface.point + Vector3.up * _config.MicHeight;
                        file.MicStart = -1;
                        file.Recorder = RecorderState.Listening;
                        response = Response.Listening;
                    }
                    else
                    {
                        if ((actor.Center - file.MicPosition).sqrMagnitude > _config.Reach * _config.Reach ||
                            !CaptureQuery.Visible(actor.Center, file.MicPosition, actor.transform, actor.transform)) return;
                        amount = CaseLedger.Pack(ref file, Now, _config);
                        response = Response.Packed;
                    }
                    break;
                case RoundCommand.Submit:
                    if (!Reach(actor, _mail, _config.Reach)) return;
                    amount = file.Pocket;
                    if (!CaseLedger.Submit(ref file, ref state, _config.Goal)) return;
                    response = Response.Submitted;
                    CueRpc(state.Phase == RoundPhase.Finale ? CampCue.Siren : CampCue.Deposit, _mail.position, 0);
                    break;
                case RoundCommand.Safe:
                    if (!Reach(actor, _safe, _config.Reach) || value < 0 || value > 9999 || Now < file.SafeReady) return;
                    int before = file.Pocket;
                    if (CaseLedger.Open(ref file, ref state, value, Now, _config))
                    {
                        amount = file.Pocket - before;
                        response = Response.Open;
                        CueRpc(CampCue.Safe, _safe.position, 0);
                    }
                    else response = Response.WrongCode;
                    break;
                case RoundCommand.TakeFood:
                    if (!Reach(actor, _fridge, _config.Reach) || file.Food != 0 || Now < file.FoodReady) return;
                    file.Food = (byte)UnityEngine.Random.Range(1, _food.Length + 1);
                    file.FoodReady = Now + _config.FoodCooldown;
                    response = Response.Food;
                    break;
                case RoundCommand.ThrowFood:
                    if (!_fighting || !_game.Frame.NeedsFood(_config.Boss) || file.Food == 0 ||
                        !Reach(actor, _cell.transform, _config.FoodRange)) return;
                    _game.ApplyFoodBoost(_config.FoodHeal);
                    CueRpc(CampCue.Food, actor.Center, file.Food - 1);
                    file.Food = 0;
                    response = Response.Healed;
                    break;
                case RoundCommand.Key:
                    if (file.Key == 0 || !Reach(actor, _cell.transform, _config.KeyRange) ||
                        !_cell.Rescue(_cell.OccupantClientId)) return;
                    file.Key = 0;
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
            FeedbackRpc(id, response, amount);
        }

        private GameKind DrawGame()
        {
            if (_remaining == 0)
            {
                _remaining = _draw.Length;
                for (int i = 0; i < _draw.Length; ++i) _draw[i] = i;
            }
            int index = UnityEngine.Random.Range(0, _remaining);
            int kind = _draw[index];
            _draw[index] = _draw[--_remaining];
            return (GameKind)kind;
        }

        private void AdvanceGame()
        {
            if (_won)
            {
                if (Now < _nextFrame) return;
                _nextFrame = Now + _config.Boss.InputInterval;
                bool pending = false;
                for (int i = 0; i < GameFrame.Slots; ++i)
                {
                    // A replacement in the same slot did not participate in this win.
                    if (_crew[i] == LobbyState.Nobody || _cell.At(i) != _crew[i]) continue;
                    if (_cell.Rescue(_crew[i])) _crew[i] = LobbyState.Nobody;
                    else pending = true;
                }
                if (pending) return;
                CueRpc(CampCue.Key, transform.position, 0);
                StopGame();
                _flight.Value = default;
            }

            int mask = 0, retained = 0;
            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                ulong id = _cell.At(i);
                if (id == LobbyState.Nobody) continue;
                mask |= 1 << i;
                if (_fighting && _crew[i] == id) retained |= 1 << i;
            }
            if (_fighting && retained == 0)
            {
                StopGame();
                _flight.Value = default;
            }
            if (mask == 0) return;
            if (!_fighting)
            {
                _game = CageGames.Create(DrawGame());
                _game.Start(_config.Boss, () => _won = true, () => CueRpc(CampCue.Explosion, transform.position, 0));
                _nextFrame = Now;
                _fighting = true;
                ++_version;
            }
            else if (retained != _game.Frame.Crew) _game.SetCrew(retained);

            for (int i = 0; i < GameFrame.Slots; ++i)
            {
                _crew[i] = _cell.At(i);
                if ((retained & (1 << i)) == 0) _inputAt[i] = 0;
            }
            _game.SetCrew(mask);
            if (_nextFrame > Now) return;
            for (int i = 0; i < GameFrame.Slots; ++i)
                if (Now - _inputAt[i] > _config.Boss.InputTimeout) _game.Input(i, 0, 0, false);
            double interval = 1d / _config.Boss.TickRate;
            int attempt = _game.Frame.Attempt;
            _nextFrame = Math.Max(_nextFrame, Now - 3 * interval);
            while (_nextFrame <= Now && !_won)
            {
                _game.Step();
                _nextFrame += interval;
            }
            if (attempt != _game.Frame.Attempt) ++_version;
            _flight.Value = new FlightState { Frame = _game.Frame, Version = _version };
        }

        private void StopGame()
        {
            _game?.Dispose();
            _game = null;
            _fighting = _won = false;
            Array.Clear(_inputAt, 0, _inputAt.Length);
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
