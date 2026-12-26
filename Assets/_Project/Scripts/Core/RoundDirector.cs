using System;
using Chameleon.Evidence;
using Chameleon.Minigames.SpaceWar;
using Chameleon.Poacher;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Core
{
    // Only the adapter knows about both the match and the flight simulation.
    public struct FlightState : INetworkSerializeByMemcpy
    {
        public SpaceFrame Frame;
    }

    [DisallowMultipleComponent]
    public sealed class RoundDirector : NetworkBehaviour
    {
        [SerializeField] private RoundConfig _config;
        [SerializeField] private CaptureEvents _events;
        [SerializeField] private Transform _safe, _mail, _fridge, _van, _zone, _lure;
        [SerializeField] private Transform[] _food;
        [SerializeField] private Transform _gate;
        internal bool NearGate(Vector3 position, float margin = 0) =>
            _gate && Near(position, _gate, _config.GateRadius + margin);
        private readonly NetworkVariable<RoundState> _state = new NetworkVariable<RoundState>();
        private readonly NetworkVariable<FlightState> _flight = new NetworkVariable<FlightState>();
        private NetworkList<Contribution> _files;
        private readonly SpaceSession _game = new SpaceSession();
        private readonly double[] _inputAt = new double[SpaceFrame.Slots];
        private bool _fighting, _won, _resultsVisible;
        private double _nextFrame, _nextKnock;
        private static int _previousPair = -1;
        private Vector3 _parked;
        private readonly Transform[] _passengers = new Transform[SpaceFrame.Slots];
        private Chameleon.Cage.Cage _cell;
        private LobbySync _room;
        private NetworkSceneManager _scenes;
        private NetworkSceneManager.VerifySceneBeforeLoadingDelegateHandler _previousFilter, _campFilter;
        internal Chameleon.Camouflage.FlyHunt Flies { get; private set; }
        private Chameleon.Camp.CabinDoor _door;
        internal Chameleon.Camp.CabinDoor Door => _door;
        internal void DoorSound(Vector3 origin) => CueRpc(CampCue.CabinHinge, origin, 0);
        internal bool Multiplayer => _room && !_room.Practice;
        internal string NameOf(ulong id) => _room ? _room.State.NameOf(id) : $"Игрок {id + 1}";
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
        internal Transform Fridge => _fridge;
        internal Transform Zone => _zone;
        internal Transform[] Food => _food;
        internal SpaceFrame Flight => _flight.Value.Frame;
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
            RenderObjects(default, 0);
        }

        public override void OnNetworkSpawn()
        {
            _events.Round = this;
            if (IsServer)
            {
                // NGO enumerates additive scenes for late joiners. Only the local
                // captive's RoundClient should ever load or unload the flight view.
                var client = GetComponent<RoundClient>();
                _scenes = NetworkManager.SceneManager;
                if (_scenes != null && client && !string.IsNullOrEmpty(client.FlightScene))
                {
                    string flight = client.FlightScene;
                    _previousFilter = _scenes.VerifySceneBeforeLoading;
                    _campFilter = (index, name, mode) => name != flight &&
                        (_previousFilter == null || _previousFilter(index, name, mode));
                    _scenes.VerifySceneBeforeLoading = _campFilter;
                }
                _state.Value = default;
                _flight.Value = default;
                _files.Clear();
                _nextKnock = 0;
                _events.OnCaught += OnCatch;
                NetworkManager.OnClientDisconnectCallback += OnLeft;
            }
            RenderObjects(State, Now);
        }

        public override void OnNetworkDespawn()
        {
            if (_scenes != null && _scenes.VerifySceneBeforeLoading == _campFilter)
                _scenes.VerifySceneBeforeLoading = _previousFilter;
            _scenes = null;
            _campFilter = _previousFilter = null;
            _events.OnCaught -= OnCatch;
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= OnLeft;
            if (_events.Round == this) _events.Round = null;
            StopGame();
            Closed?.Invoke();
            RenderObjects(default, 0);
        }

        internal void ResetForLobby()
        {
            if (!IsServer || !IsSpawned) return;
            StopGame();
            _cell.ResetSeats();
            if (_door) _door.ResetForLobby();
            if (Flies) Flies.ResetForLobby();
            _files.Clear();
            _flight.Value = default;
            _state.Value = default;
            _nextKnock = 0;
            _events.Close();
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

        private void OnCatch(ulong id)
        {
            if (!IsServer || Ended) return;
            int index = Register(id);
            var file = _files[index];
            var state = State;
            int seized = file.Pocket;
            CaseLedger.Confiscate(ref file, ref state);
            _state.Value = state;
            _files[index] = file;
            if (seized > 0) FeedbackRpc(id, Response.Confiscated, seized);
        }

        private void OnLeft(ulong id)
        {
            if (!IsSpawned || !IsServer || Ended) return;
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
                if (_events.Players.Count == 0) return;
                int count = _config.Codes.Length;
                int pair = UnityEngine.Random.Range(0, count);
                if (pair == _previousPair && count > 1) pair = (pair + UnityEngine.Random.Range(1, count)) % count;
                _previousPair = pair;
                state = RoundRules.Begin(Now, pair, _config);
            }
            foreach (var actor in _events.Players.Values)
                if (actor && actor.IsSpawned) Register(actor.OwnerClientId);
            Vector3 position = hunter.transform.position;
            RoundRules.Step(ref state, _config, Now, _cell.Count, Inside(position),
                Near(position, _mail, _config.MailboxRadius));
            if (!state.Equals(State)) _state.Value = state;
            if (Ended)
            {
                CueRpc(CampCue.Siren, _zone.position, 0);
                StopGame();
                _flight.Value = default;
                return;
            }
            AdvanceGame();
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
            int value = CaseLedger.PhotoValue(distance, _config);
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

        private bool Photo(PlayerCapture actor, Vector3 aim, ref Contribution file)
        {
            if (file.CameraReady > Now || !_events.Hunter ||
                !(aim.sqrMagnitude > .98f && aim.sqrMagnitude < 1.02f)) return false;
            CueRpc(CampCue.Shutter, actor.Center, 0);
            int points = Preview(actor, aim, out var distance) > 0
                ? CaseLedger.Photograph(ref file, distance, Now, _config) : 0;
            if (points == 0) file.CameraReady = Now + _config.PhotoCooldown;
            FeedbackRpc(actor.OwnerClientId, points > 0 ? Response.Photo : Response.Miss, points);
            return true;
        }

        internal void Execute(PlayerCapture actor, RoundCommand action, int value, Vector3 aim)
        {
            if (!IsServer || !IsSpawned || Ended || !actor || !actor.IsSpawned || actor.Role != PlayerRole.Chameleon ||
                State.Phase == RoundPhase.Lobby || !_events.Players.TryGetValue(actor.OwnerClientId, out var current) ||
                current != actor) return;
            ulong id = actor.OwnerClientId;
            if (actor.State == PlayerCaptureState.Caged)
            {
                int slot = _cell.Slot(id);
                if (slot < 0) return;
                if (action == RoundCommand.Pilot && _fighting && value >= 0 && value <= 17)
                {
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
            if (!actor.IsFree) return;
            if (action == RoundCommand.Strike)
            {
                if (Flies) Flies.Strike(actor, value, aim);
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
                    if (state.Phase != RoundPhase.CaseBuilding || !Photo(actor, aim, ref file)) return;
                    _files[index] = file;
                    return;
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
                    if (file.Key == 0 || !Reach(actor, _cell.transform, _config.Reach) ||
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

        private void AdvanceGame()
        {
            int mask = 0;
            for (int i = 0; i < SpaceFrame.Slots; ++i)
                if (_cell.At(i) != LobbyState.Nobody) mask |= 1 << i;
            if (mask == 0)
            {
                if (!_fighting) return;
                StopGame();
                _flight.Value = default;
                return;
            }
            if (!_fighting)
            {
                _game.Start(_config.Boss, () => _won = true, () => CueRpc(CampCue.Explosion, transform.position, 0));
                _nextFrame = Now;
                _fighting = true;
            }
            _game.SetCrew(mask);
            if (_won)
            {
                for (int i = 0; i < SpaceFrame.Slots; ++i)
                    if (_cell.At(i) != LobbyState.Nobody) _cell.Rescue(_cell.At(i));
                if (_cell.Count == 0) CueRpc(CampCue.Key, transform.position, 0);
                return;
            }
            if (_nextFrame > Now) return;
            for (int i = 0; i < SpaceFrame.Slots; ++i)
                if (Now - _inputAt[i] > _config.Boss.InputTimeout) _game.Input(i, 0, 0, false);
            double interval = 1d / _config.Boss.TickRate;
            // Do not simulate a backlog of damage after a suspended host resumes.
            _nextFrame = Math.Max(_nextFrame, Now - 3 * interval);
            while (_nextFrame <= Now && !_won)
            {
                _game.Step();
                _nextFrame += interval;
            }
            _flight.Value = new FlightState { Frame = _game.Frame };
        }

        private void StopGame()
        {
            _game.Dispose();
            _fighting = _won = false;
            Array.Clear(_inputAt, 0, _inputAt.Length);
        }

        internal void LocalNotice(Response response) => Feedback?.Invoke(NetworkManager.LocalClientId, response, 0);

        internal void Notify(PlayerCapture actor, Response response)
        {
            if (IsServer && IsSpawned) FeedbackRpc(actor.OwnerClientId, response, 0);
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
