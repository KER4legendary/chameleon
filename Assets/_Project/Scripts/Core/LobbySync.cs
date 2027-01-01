using System.Collections.Generic;
using System.Text;
using Chameleon.Camouflage;
using Unity.Netcode;
using UnityEngine;
using Manager = Unity.Netcode.NetworkManager;

namespace Chameleon.Core
{
    // One persistent, scene-owned NetworkObject. Player objects exist only during a round.
    [DisallowMultipleComponent, RequireComponent(typeof(RoundDirector))]
    public sealed class LobbySync : NetworkBehaviour
    {
        private readonly NetworkVariable<LobbyState> _state = new NetworkVariable<LobbyState>(LobbyState.Empty);
        private readonly Dictionary<ulong, string> _reserved = new Dictionary<ulong, string>();
        private readonly Dictionary<ulong, NetworkObject> _avatars = new Dictionary<ulong, NetworkObject>();
        private readonly HashSet<int> _used = new HashSet<int>();
        private readonly Dictionary<ulong, int> _locations = new Dictionary<ulong, int>();
        private LobbyChannel _channel;
        private Manager _manager;
        private RoundDirector _round;
        private Transform[] _points;
        private NetworkObject _hunter, _chameleon, _practiceTarget;
        private Vector3 _practicePosition;
        private CharacterController _hunterMotor, _chameleonMotor;
        private bool _practice, _practiceHunter, _hostConnected;
        public LobbyState State => _state.Value;
        public bool Practice => _practice;
        internal TutorialProgress Tutorial { get; private set; }

        private void Awake() => _round = GetComponent<RoundDirector>();

        internal void Bind(Manager manager, LobbyChannel channel, Transform[] points, NetworkObject hunter,
                           Vector3 practicePosition)
        {
            _manager = manager;
            _channel = channel;
            _points = points;
            _hunter = hunter;
            _chameleon = manager.NetworkConfig.PlayerPrefab.GetComponent<NetworkObject>();
            _practicePosition = practicePosition;
            _hunterMotor = _hunter.GetComponent<CharacterController>();
            _chameleonMotor = _chameleon.GetComponent<CharacterController>();
            _channel.Requested += Send;
            _channel.TutorialRestarted += RestartTutorial;
            _manager.ConnectionApprovalCallback = Approve;
            _manager.OnClientConnectedCallback += Connected;
            _manager.OnClientDisconnectCallback += Disconnected;
            _manager.OnServerStopped += Stopped;
        }

        internal void Unbind()
        {
            if (_channel != null) _channel.Requested -= Send;
            if (_channel != null) _channel.TutorialRestarted -= RestartTutorial;
            if (!_manager) return;
            _manager.ConnectionApprovalCallback = null;
            _manager.OnClientConnectedCallback -= Connected;
            _manager.OnClientDisconnectCallback -= Disconnected;
            _manager.OnServerStopped -= Stopped;
        }

        internal void Prepare(SessionMode mode, bool practiceHunter)
        {
            Clear();
            _practice = mode != SessionMode.Multiplayer;
            _practiceHunter = _practice && practiceHunter;
            if (mode == SessionMode.Tutorial) Tutorial = new TutorialProgress(_practiceHunter);
        }

        private void RestartTutorial(bool hunter)
        {
            if (Tutorial == null || !IsSpawned || !IsHost || _manager.ShutdownInProgress) return;
            ClearMatch();
            _practiceHunter = hunter;
            Tutorial = new TutorialProgress(hunter);
            // Update admits the host again after the old PlayerObject has despawned.
        }

        private void Stopped(bool wasHost) => Clear();

        private void Clear()
        {
            _practice = _practiceHunter = _hostConnected = false;
            _practiceTarget = null;
            Tutorial = null;
            _reserved.Clear();
            _locations.Clear();
            _used.Clear();
            _avatars.Clear();
            if (_channel != null) _channel.Pending = _channel.CanRematch = false;
            _channel?.Publish(LobbyState.Empty);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) { _state.Value = LobbyState.Empty; _hostConnected = _manager.IsHost; }
            else Clear(); // A previous attempt to start a local host could have failed before spawning.
            _state.OnValueChanged += Changed;
            Changed(default, State);
        }

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= Changed;
            Clear();
        }

        private void Changed(LobbyState before, LobbyState after) => _channel?.Publish(after);

        private void Approve(Manager.ConnectionApprovalRequest request, Manager.ConnectionApprovalResponse response)
        {
            ulong id = request.ClientNetworkId;
            response.Pending = false;
            response.CreatePlayerObject = false;
            response.Approved = false;
            bool server = id == Manager.ServerClientId;
            if (!server && _practice) { response.Reason = "Идёт одиночная тренировка."; return; }
            if (!server && State.Phase == LobbyPhase.Countdown) { response.Reason = "Идёт отсчёт. Повторите вход через несколько секунд."; return; }
            if (!server && _round.Ended) { response.Reason = "Раунд завершён. Дождитесь следующей игры."; return; }
            if (!server && State.Count + _reserved.Count >= LobbyState.Capacity)
            {
                response.Reason = "В комнате уже шесть игроков.";
                return;
            }
            byte[] data = request.Payload;
            if (data != null && data.Length > 64) { response.Reason = "Слишком длинное имя."; return; }
            _reserved[id] = data == null ? "" : LobbyState.CleanName(Encoding.UTF8.GetString(data));
            response.Approved = true;
        }

        private void Connected(ulong id)
        {
            if (!_manager.IsServer) return;
            if (id == Manager.ServerClientId)
            {
                _hostConnected = true;
                // The host may be approved before in-scene objects have spawned.
                if (!IsSpawned) return;
            }
            Admit(id);
        }

        private void Admit(ulong id)
        {
            if (State.Index(id) >= 0 || _avatars.ContainsKey(id)) return;
            _reserved.TryGetValue(id, out string name);
            _reserved.Remove(id);
            if (id == Manager.ServerClientId && string.IsNullOrEmpty(name))
                name = Encoding.UTF8.GetString(_manager.NetworkConfig.ConnectionData ?? new byte[0]);
            if (_practice)
            {
                if (!Spawn(id, _practiceHunter)) return;
                if (_practiceHunter)
                {
                    if (Tutorial == null) return;
                    if (!ShelterAccess.FindSpawn(_practicePosition, _chameleonMotor, out var feet)) return;
                    _practiceTarget = Instantiate(_chameleon, feet, _points[0].rotation);
                    _practiceTarget.Spawn(true);
                    _practiceTarget.GetComponent<PlayerCapture>().RegisterTutorialTarget();
                    return;
                }
                var marker = _points[_points.Length - 1];
                var post = new Vector3(marker.position.x - 1.64f, .01f, marker.position.z - 1.42f);
                if (!ShelterAccess.FindSpawn(post, _hunterMotor, out var dummy)) return;
                _practiceTarget = Instantiate(_hunter, dummy, marker.rotation);
                _practiceTarget.Spawn(true);
                return;
            }
            var next = State;
            if (!next.Join(id, name))
            {
                if (id != Manager.ServerClientId) _manager.DisconnectClient(id, "Состав уже изменился. Повторите вход.");
                return;
            }
            _state.Value = next;
            if (next.Phase == LobbyPhase.Playing) Spawn(id, false);
        }

        private void Disconnected(ulong id)
        {
            if (!_manager.IsServer || id == Manager.ServerClientId) return;
            _reserved.Remove(id);
            if (_locations.TryGetValue(id, out int index)) _used.Remove(index);
            _locations.Remove(id);
            _avatars.Remove(id);
            if (!IsSpawned || _manager.ShutdownInProgress) return;
            var next = State;
            if (!next.Leave(id)) return;
            if (State.Phase == LobbyPhase.Playing && next.Phase == LobbyPhase.Waiting) ClearMatch();
            _state.Value = next;
        }

        private void Send(LobbyCommand command)
        {
            if (!IsSpawned || !IsClient || _practice) return;
            if (IsServer) Receive(Manager.ServerClientId, command);
            else RoomRpc(command);
        }

        [Rpc(SendTo.Server)]
        private void RoomRpc(LobbyCommand command, RpcParams rpc = default)
        {
            if (IsServer) Receive(rpc.Receive.SenderClientId, command);
        }

        private void Receive(ulong sender, LobbyCommand command)
        {
            var next = State;
            if (command == LobbyCommand.Rematch)
            {
                if (sender != Manager.ServerClientId || next.Phase != LobbyPhase.Playing || !_round.Ended) return;
                next.Reset(LobbyNotice.NextRound);
                ClearMatch();
            }
            else
            {
                if (command == LobbyCommand.Start && _reserved.Count != 0) return;
                int seat = command == LobbyCommand.Start && next.Count > 0 ? UnityEngine.Random.Range(0, next.Count) : 0;
                if (!next.Apply(sender, command, _manager.ServerTime.Time, _round.Config.CountdownSeconds, seat)) return;
            }
            _state.Value = next;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || _manager.ShutdownInProgress) return;
            _channel.Pending = _reserved.Count > 0;
            _channel.CanRematch = State.Phase == LobbyPhase.Playing && _round.Ended;
            if (_hostConnected && State.Count == 0 && !_avatars.ContainsKey(Manager.ServerClientId))
                Admit(Manager.ServerClientId);
            var next = State;
            if (next.Phase != LobbyPhase.Playing)
            {
                if (!next.Launch(_manager.ServerTime.Time)) return;
                _state.Value = next;
            }
            if (_avatars.Count == next.Count) return;
            for (int i = 0; i < next.Count; ++i)
            {
                ulong id = next.At(i).Id;
                Spawn(id, id == next.Hunter);
            }
        }

        private bool Spawn(ulong owner, bool hunter)
        {
            if (_avatars.ContainsKey(owner)) return true;
            int last = _points.Length - 1;
            int index = hunter ? last : 0;
            while (!hunter && index < last && _used.Contains(index)) ++index;
            if (!hunter && index >= last) return false;
            var point = _points[index];
            var prefab = hunter ? _hunter : _chameleon;
            var marker = _practice && !hunter ? _practicePosition : point.position;
            if (!ShelterAccess.FindSpawn(marker, hunter ? _hunterMotor : _chameleonMotor, out var feet))
                return false; // Retry while the match is active, never spawn inside scenery.
            var player = Instantiate(prefab, feet, point.rotation);
            player.SpawnAsPlayerObject(owner, true);
            _avatars.Add(owner, player);
            _locations.Add(owner, index);
            _used.Add(index);
            return true;
        }

        private void ClearMatch()
        {
            if (_practiceTarget && _practiceTarget.IsSpawned) _practiceTarget.Despawn(true);
            _practiceTarget = null;
            foreach (var actor in _avatars.Values)
                if (actor && actor.IsSpawned) actor.Despawn(true);
            _avatars.Clear();
            _locations.Clear();
            _used.Clear();
            _round.ResetForLobby();
        }
    }
}
