using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Chameleon.Players;
using Chameleon.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Chameleon.Core
{
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed class GameNetworkUI : MonoBehaviour
    {
        private const string CodeHelp = "Введи 6 символов. Подойдут латинские буквы и цифры.";
        private static string LinkHelp => Application.isEditor
            ? "Привяжи проект через Chameleon → Camp → Set up Unity Relay."
            : "Для этой сборки доступен вход по адресу.";
        private static readonly Color Ink = BreathStyle.Ink, Leaf = BreathStyle.Lime, Cream = BreathStyle.Cream,
            Muted = BreathStyle.Mist, Pine = BreathStyle.Pine, Shade = BreathStyle.Shade, Amber = BreathStyle.Sun;
        private AudioSource _click;
        private readonly Dictionary<Vector2, float> _lift = new();
        private readonly HintPainter _hints = new();
        private bool _pauseSettings;
        private float _opened;
        private int _screen = -1;
        [SerializeField] private string _sessionTitle = "Тестовая площадка";

        [SerializeField] private MenuArt _menuArt;
        private StartMenu _front;
        public static event Action ExitPlayMode;

        private NetworkManager _manager;
        private UnityTransport _transport;
        private GUIStyle _title, _caption, _button, _field, _small, _codeLabel;
        private string _ip = "", _port = DirectAddress.DefaultPort.ToString();
        private string _nickname = "", _status = "", _endpoint = "";
        private bool _hunter, _menu, _joined, _connecting, _online;
        private SessionMode _mode;
        private List<(string Network, string Host)> _addresses;
        private string _publicAddress = "";
        private int _address;
        private ushort _activePort;
        private float _copiedUntil;
        private Task<IPAddress[]> _lookup;
        private RelayRequest _relay;
        private bool _byCode, _resetTransport;
        private string _inputCode = "", _roomCode;

        internal event Action<SessionMode, bool> HostStarting;
        public LobbyChannel Room { get; } = new LobbyChannel();
        public bool ShowMap => _front != null && _front.Page != MenuPage.Friends &&
            !_manager.IsListening && !_manager.ShutdownInProgress && !_connecting;
        internal Pose Overview(float aspect, out float size) => _menuArt.Overview(_front.Flight, aspect, out size);
        private bool Camp => HostStarting != null;
        private bool Waiting => Camp && _mode == SessionMode.Multiplayer && Room.Snapshot.Count > 0 &&
            Room.Snapshot.Phase != LobbyPhase.Playing;

        private void Awake()
        {
            _manager = GetComponent<NetworkManager>();
            _transport = GetComponent<UnityTransport>();
            _byCode = RelayRequest.Linked;
            if (_menuArt && !Application.isBatchMode)
            {
                _front = new StartMenu(_menuArt);
                _click = gameObject.AddComponent<AudioSource>();
                _click.playOnAwake = false;
                _click.spatialBlend = 0;
            }
            _nickname = PlayerPrefs.GetString("Chameleon.DisplayName", "");
            _ip = PlayerPrefs.GetString("Chameleon.LastHost", _ip);
        }

        private void OnEnable() => Room.Changed += RefreshRoom;

        private void RefreshRoom(LobbyState state)
        {
            if (state.Count == 0) return;
            if (state.Phase == LobbyPhase.Playing)
            {
                _hunter = state.Hunter == _manager.LocalClientId;
                return;
            }
            _joined = _connecting = false;
            _hunter = false;
            SetMenu(false);
        }

        private void Update()
        {
            if (_relay != null)
            {
                if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) Exit();
                else if (_relay.Completed) FinishRelay();
                return;
            }
            if (_resetTransport)
            {
                if (_manager.IsListening || _manager.ShutdownInProgress) return;
                _transport.SetConnectionData("127.0.0.1", DirectAddress.DefaultPort);
                _resetTransport = false;
            }
            if (_front != null && !_connecting && !_manager.IsListening && !_manager.ShutdownInProgress)
            {
                var previous = _front.Page;
                _front.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
                if (previous != _front.Page) Click();
                if (_front.Page == MenuPage.Tutorial)
                {
                    _front.Go(MenuPage.Title);
                    if (Camp) StartHost(SessionMode.Tutorial);
                    return;
                }
            }
            if (_lookup != null)
            {
                if (!_lookup.IsCompleted) return;
                var result = _lookup;
                _lookup = null;
                if (result.Status == TaskStatus.RanToCompletion)
                {
                    foreach (var ip in result.Result)
                        if (ip.AddressFamily == AddressFamily.InterNetwork) { Connect(ip.ToString()); return; }
                }
                _status = "Не удалось определить IPv4 хоста.";
                _connecting = false;
                return;
            }
            if (!_manager.IsListening)
            {
                if (_joined || _connecting || _online)
                {
                    string reason = _manager.DisconnectReason;
                    _status = !string.IsNullOrEmpty(reason) && reason.Length <= 80 ? reason :
                        _roomCode != null ? "Связь с комнатой потеряна. Проверь интернет и код у хоста." :
                        _connecting ? "Хост недоступен. Проверьте адрес и порт." : "Соединение закрыто.";
                    ResetSession();
                }
                return;
            }
            _online = true;
            if (Waiting || _manager.ShutdownInProgress || !_manager.IsConnectedClient) return;
            var player = _manager.LocalClient?.PlayerObject;
            if (!_joined && player && player.IsSpawned)
            {
                _joined = true;
                _connecting = false;
                if (_mode == SessionMode.Multiplayer) _hunter = Camp && Room.Snapshot.Hunter == _manager.LocalClientId;
                SetMenu(false);
            }
            if (_joined && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                if (_pauseSettings) CloseSettings();
                else SetMenu(!_menu);
            }
        }

        private void SetMenu(bool open)
        {
            if (!open && _pauseSettings) CloseSettings();
            _menu = open;
            ChameleonInput.Suspended = open || Waiting;
            if (Application.isBatchMode) return;
            Cursor.lockState = _joined && !open ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = open || !_joined;
        }

        private void ResetSession()
        {
            _relay?.Cancel();
            _relay = null;
            if (_roomCode != null)
            {
                _resetTransport = true;
                _roomCode = null;
                _inputCode = "";
            }
            _addresses = null;
            _endpoint = "";
            _lookup = null;
            _joined = _connecting = _online = _hunter = false;
            _mode = SessionMode.Multiplayer;
            _copiedUntil = 0;
            Room.Publish(LobbyState.Empty);
            SetMenu(false);
        }

        private void OnDisable()
        {
            if (_front?.Page == MenuPage.Settings) MenuPreferences.Save();
            Room.Changed -= RefreshRoom;
            ResetSession();
        }

        private void Exit()
        {
            if (_manager.IsListening && !_manager.ShutdownInProgress) _manager.Shutdown();
            ResetSession();
            _status = "";
        }

        private void Identity()
        {
            _nickname = LobbyState.CleanName(_nickname);
            PlayerPrefs.SetString("Chameleon.DisplayName", _nickname);
            if (Camp) _manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(_nickname);
            _status = "";
            _front?.Go(MenuPage.Friends);
            GUI.FocusControl(null);
        }

        private void BeginRelay(bool hosting)
        {
            if (!Camp || _connecting || _manager.IsListening || _manager.ShutdownInProgress) return;
            if (!RelayRequest.Linked)
            {
                _status = LinkHelp;
                return;
            }
            string code = "";
            if (!hosting && !RelayRequest.TryCode(_inputCode, out code))
            {
                _status = CodeHelp;
                return;
            }

            Identity();
            _inputCode = code;
            _connecting = true;
            _relay = new RelayRequest(hosting, code);
        }

        // Consume a completed request once, on the main thread, before NGO starts.
        private void FinishRelay()
        {
            var request = _relay;
            _relay = null;
            if (request.Error != null)
            {
                _connecting = false;
                _status = request.Error;
                return;
            }
            _roomCode = request.Code;
            _mode = SessionMode.Multiplayer;
            _hunter = false;
            try
            {
                request.Configure(_transport);
                if (request.Hosting) HostStarting?.Invoke(_mode, false);
                if (request.Hosting ? _manager.StartHost() : _manager.StartClient())
                {
                    _online = true;
                    return;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[Camp] Relay transport: {error.GetType().Name}");
            }
            Exit();
            _status = "Не удалось подключиться к Relay. Проверь интернет и попробуй снова.";
        }

        private void StartHost(SessionMode mode, bool practiceHunter = false)
        {
            bool practice = mode != SessionMode.Multiplayer;
            // Training never takes the multiplayer port, even when another build is running.
            if (mode == SessionMode.Tutorial) _activePort = 0;
            else if (practice) _activePort = DirectAddress.DefaultPort;
            else if (!ushort.TryParse(_port, out _activePort) || _activePort == 0)
            {
                _status = "Введите порт от 1 до 65535.";
                return;
            }
            _mode = mode;
            if (mode == SessionMode.Tutorial)
            {
                // The title shortcut also runs from Update, outside the IMGUI form.
                _manager.NetworkConfig.ConnectionData = Array.Empty<byte>();
                _status = "";
            }
            else Identity();
            _address = 0;
            if (!practice) _addresses = DirectAddress.Local();
            _transport.SetConnectionData(mode == SessionMode.Tutorial, "127.0.0.1", _activePort,
                practice ? "127.0.0.1" : "0.0.0.0");
            _hunter = practice && practiceHunter;
            HostStarting?.Invoke(mode, _hunter);
            if (!_manager.StartHost())
            {
                ResetSession();
                if (mode == SessionMode.Tutorial)
                {
                    _front.Notice = "Не удалось открыть лагерь. Попробуй ещё раз.";
                    return;
                }
                _status = practice ? "Не удалось открыть лагерь. Проверь, свободен ли локальный порт." :
                    "Порт недоступен. Попробуйте другой.";
            }
            else _online = true;
        }

        private void StartClient()
        {
            _ip = _ip.Trim();
            if (!DirectAddress.Parse(_ip, out var host, out _activePort))
            {
                _status = "Введите IPv4 или домен. Пример 192.168.1.5:7777";
                return;
            }
            if (_ip.IndexOf(':') < 0 && (!ushort.TryParse(_port, out _activePort) || _activePort == 0))
            {
                _status = "Введите порт от 1 до 65535.";
                return;
            }
            Identity();
            _mode = SessionMode.Multiplayer;
            _connecting = true;
            _endpoint = host + ":" + _activePort;
            if (IPAddress.TryParse(host, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                Connect(host);
            else
            {
                try { _lookup = Dns.GetHostAddressesAsync(host); }
                catch (Exception) { _connecting = false; _status = "Не удалось найти хост."; }
            }
        }

        private void Connect(string host)
        {
            _transport.SetConnectionData(host, _activePort);
            _connecting = _manager.StartClient();
            if (!_connecting) _status = "Не удалось подключиться.";
            else PlayerPrefs.SetString("Chameleon.LastHost", _activePort == DirectAddress.DefaultPort ? _ip : _endpoint);
        }

        private static GUIStyle Label(int size, Color color, bool bold = false)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(),
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                richText = false, wordWrap = false, clipping = TextClipping.Clip
            };
            style.normal.textColor = color;
            return style;
        }

        private static void Fill(Rect area, Color color) => BreathStyle.Fill(area, color, 8);

        private void Text(float x, float y, float width, string text, Color color, bool bold = false)
        {
            var style = bold ? _caption : _small;
            style.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, 24), BreathStyle.Fit(style, text, width), style);
        }

        private void Click()
        {
            if (_click && _menuArt.Click && MenuPreferences.Clicks) _click.PlayOneShot(_menuArt.Click,.23f);
        }

        private bool Button(Rect area, string caption, bool primary = false, bool active = true)
        {
            var key = area.position;
            _lift.TryGetValue(key, out float hover);
            bool hot = active && area.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint)
                _lift[key] = hover = Mathf.MoveTowards(hover, hot ? 1 : 0, 10 * Time.unscaledDeltaTime);
            var face = area;
            face.y -= 2*hover;
            BreathStyle.ButtonFace(face, primary, active, hover);
            bool pressed = active && GUI.Button(area, GUIContent.none, GUIStyle.none);
            _button.normal.textColor = !active ? Muted : primary ? Ink : Cream;
            face.y -= 1;
            GUI.Label(face, BreathStyle.Fit(_button, caption, area.width-12), _button);
            if (pressed) Click();
            return pressed;
        }

        private string Field(Rect r, string text, int length, string key)
        {
            bool focus = GUI.GetNameOfFocusedControl() == key;
            Fill(r, focus ? Amber : Pine);
            Fill(new Rect(r.x+2,r.y+2,r.width-4,r.height-4),Shade);
            GUI.SetNextControlName(key);
            return GUI.TextField(r, text, length, _field);
        }

        private bool RoleCard(float x, bool hunter)
        {
            Rect r = new Rect(x,411,182,77);
            bool hot = r.Contains(Event.current.mousePosition);
            BreathStyle.Panel(r, hot ? Cream : hunter ? Amber : Leaf, 12);
            BreathStyle.Badge(x+10,427,hunter,40);
            Text(x+57,424,120,hunter ? "Охотник" : "Хамелеон",hunter ? Amber : Leaf,true);
            Text(x+57,449,120,hunter ? "Поймай 25 раз" : "Собери улики",Cream);
            if (!GUI.Button(r,GUIContent.none,GUIStyle.none)) return false;
            Click();
            return true;
        }

        private void CloseSettings()
        {
            if (_pauseSettings) { _pauseSettings = false; MenuPreferences.Save(); }
            else _front.Go(MenuPage.Title);
        }

        private void OnGUI()
        {
            if (_title == null)
            {
                _title = Label(33, Cream, true);
                _codeLabel = Label(26, Cream, true);
                _codeLabel.alignment = TextAnchor.MiddleCenter;
                _caption = Label(13, Leaf, true);
                _small = Label(13, Muted);
                _button = Label(15, Cream, true);
                _button.alignment = TextAnchor.MiddleCenter;
                _field = new GUIStyle(GUIStyle.none) { fontSize = 16, alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(12, 8, 0, 0), richText = false, clipping = TextClipping.Clip };
                _field.normal.textColor = _field.focused.textColor = _field.hover.textColor = _field.active.textColor = Cream;
            }

            if (ShowMap)
            {
                var page = _front.Page;
                _front.Draw();
                if (page != _front.Page) Click();
                if (page == MenuPage.Settings || page == MenuPage.ConfirmExit) DrawPanel(page);
                if (_front.Notice != null)
                {
                    float zoom = BreathStyle.HudScale(Screen.width, Screen.height, 1);
                    if (zoom <= 0) return;
                    var matrix = GUI.matrix;
                    GUI.matrix = Matrix4x4.Scale(new Vector3(zoom, zoom, 1));
                    _hints.Draw(Screen.width / zoom * .71f, Screen.height / zoom * .5f, _front.Notice);
                    GUI.matrix = matrix;
                }
                return;
            }

            if (_joined && !_menu)
            {
                float zoom = BreathStyle.HudScale(Screen.width,Screen.height,MenuPreferences.HudSize);
                if (zoom <= 0) return;
                var matrix = GUI.matrix;
                GUI.matrix = Matrix4x4.Scale(new Vector3(zoom,zoom,1));
                var center = new Vector2(Screen.width/zoom*.5f, Screen.height/zoom*.5f);
                Fill(new Rect(center.x-4,center.y-4,8,8), Ink);
                Fill(new Rect(center.x-2,center.y-2,4,4), Cream);
                if (!Camp) _hints.Draw(126, 44, _hunter ? "Охотник" : "Хамелеон", "Esc");
                GUI.matrix = matrix;
                return;
            }

            if (_pauseSettings)
            {
                int depth = GUI.depth;
                GUI.depth = -20;
                DrawPanel(MenuPage.Settings);
                GUI.depth = depth;
                return;
            }
            bool room = Waiting && _manager.IsListening && !_manager.ShutdownInProgress && !_resetTransport;
            bool home = !_connecting && !_manager.IsListening && !_manager.ShutdownInProgress && !_resetTransport;
            float width = room ? 474 : 424;
            float height = room ? 668 : home ? 598 : _joined ? 642 : 254;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 728f);
            if (scale <= 0f) return;
            var previous = GUI.matrix;
            int oldDepth = GUI.depth;
            GUI.depth = -20;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            int screen = room ? 1 : home ? 2 : _joined ? 3 : 4;
            if (screen != _screen) { _screen = screen; _opened = Time.unscaledTime; _lift.Clear(); }
            float slide = Mathf.SmoothStep(20,0,(Time.unscaledTime-_opened)*5);
            if (_joined) BreathStyle.Fill(new Rect(0,0,Screen.width/scale,Screen.height/scale),new Color(.01f,.045f,.03f,.52f));
            GUI.BeginGroup(new Rect(38f-slide, (Screen.height / scale - height) / 2f, width, height+6));
            BreathStyle.Panel(new Rect(0, 0, width, height), Leaf, 24);
            Text(26, 19, width-52, "CHAMELEON    /    " + _sessionTitle.ToUpperInvariant(), Leaf, true);
            GUI.Label(new Rect(25, 41, width-50, 48), room ? "Перед игрой" : home && Camp ? "Играть с друзьями" : _joined ? "Пауза" : "Дай показания", _title);
            if (room) DrawRoom(Room.Snapshot);
            else if (home) Home();
            else if (_joined) Pause();
            else Connecting();
            GUI.EndGroup();
            GUI.depth = oldDepth;
            GUI.matrix = previous;
        }

        private void Home()
        {
            if (Camp)
            {
                if (Button(new Rect(26, 92, 181, 35), "По коду", _byCode)) SelectMode(true);
                if (Button(new Rect(217, 92, 181, 35), "По адресу", !_byCode)) SelectMode(false);
            }
            else Text(26, 93, 376, "Тест движения хамелеона", Muted);
            bool code = Camp && _byCode;
            bool available = !code || RelayRequest.Linked;
            Text(26, 134, 244, "ВАШ НИК", Cream, true);
            _nickname = Field(new Rect(26, 161, code ? 372 : 268, 39), _nickname, 16, "nickname");
            if (!code)
            {
                Text(306, 134, 90, "ПОРТ", Cream, true);
                _port = Field(new Rect(306, 161, 92, 39), _port, 5, "port");
            }
            string create = code ? "Создать комнату" : Camp ? "Создать лобби" : "Создать игру";
            if (Button(new Rect(26, 212, 372, 46), create, true, available))
            {
                if (code) BeginRelay(true);
                else StartHost(SessionMode.Multiplayer);
            }
            Fill(new Rect(26, 279, 372, 1), Pine);
            Text(26, 293, 372, code ? "КОД ОТ ДРУГА" : "ПРИГЛАШЕНИЕ ОТ ДРУГА", Cream, true);
            string key = code ? "code" : "ip";
            string value = Field(new Rect(26, 321, 186, 42), code ? _inputCode : _ip, code ? 32 : 260, key);
            if (code) _inputCode = value;
            else _ip = value;
            if (value.Length == 0 && GUI.GetNameOfFocusedControl() != key)
                Text(38, 330, 158, code ? "6 символов" : "IP или домен", Muted);
            if (Button(new Rect(220, 321, 94, 42), "Вставить", false, available)) PasteInvitation(code);
            if (Button(new Rect(322, 321, 76, 42), "Войти", false, available && !string.IsNullOrWhiteSpace(value)))
            {
                if (code) BeginRelay(false);
                else StartClient();
            }
            if (Camp)
            {
                Text(26, 377, 372, "СОЛО   ·   ТРЕНИРОВКА", Leaf, true);
                if (RoleCard(26, false)) StartHost(SessionMode.Solo);
                if (RoleCard(216, true)) StartHost(SessionMode.Solo, true);
                if (_front != null && Button(new Rect(26, 502, 372, 37), "Назад в меню"))
                {
                    GUI.FocusControl(null);
                    _front.Go(MenuPage.Title);
                }
            }
            string help = !available ? LinkHelp : code ? "2–6 игроков. Код для друзей появится в лобби." :
                Camp ? "Создай лобби и скопируй приглашение для друзей." : "Ник необязателен. Можно указать порт в адресе.";
            _small.normal.textColor = available && string.IsNullOrEmpty(_status) ? Muted : Amber;
            _small.wordWrap = true;
            GUI.Label(new Rect(26, 545, 372, 45), string.IsNullOrEmpty(_status) ? help : _status, _small);
            _small.wordWrap = false;
        }

        private void SelectMode(bool byCode)
        {
            GUI.FocusControl(null);
            _byCode = byCode;
            _status = "";
        }

        private void PasteInvitation(bool code)
        {
            string value = GUIUtility.systemCopyBuffer?.Trim() ?? "";
            GUI.FocusControl(null);
            _status = "";
            if (code)
            {
                if (!RelayRequest.TryCode(value, out _inputCode)) _status = CodeHelp;
            }
            else if (value.Length <= 260 && DirectAddress.Parse(value, out _, out _)) _ip = value;
            else _status = "В буфере нет адреса. Попроси друга скопировать приглашение из лобби.";
        }

        private void Connecting()
        {
            bool closing = _manager.ShutdownInProgress || _resetTransport;
            string progress = closing ? "Закрываем соединение…" : _relay != null ?
                (_relay.Hosting ? "Создаём комнату…" : "Ищем комнату…") :
                _lookup != null ? "Поиск адреса…" : "Подключаемся…";
            Text(26, 102, 372, progress, Leaf, true);
            if (closing) return;
            Text(26, 129, 372, _relay != null || _roomCode != null ? "Unity Relay" :
                _manager.IsHost ? "Подготовка лагеря" : _endpoint, Cream);
            if (Button(new Rect(26, 176, 372, 44), "Отменить")) Exit();
        }

        private void CopyInvite(Rect area, string value)
        {
            if (!Button(area, Time.unscaledTime < _copiedUntil ? "Скопировано" : "Копировать", false,
                !string.IsNullOrEmpty(value))) return;
            GUIUtility.systemCopyBuffer = value;
            _copiedUntil = Time.unscaledTime + 1.4f;
        }

        private void DrawInvitation(bool host)
        {
            if (_roomCode != null)
            {
                Fill(new Rect(26, 98, 422, 55), Shade);
                Text(38, 114, 110, "КОД КОМНАТЫ", Leaf, true);
                GUI.Label(new Rect(146, 100, 165, 51), _roomCode, _codeLabel);
                CopyInvite(new Rect(319, 107, 121, 36), _roomCode);
                Text(26, 156, 422, "Поделись кодом с друзьями. Он действует, пока хост в игре.", Muted);
                return;
            }
            bool choose = host && _addresses != null;
            bool custom = choose && _address == _addresses.Count;
            string endpoint = _endpoint;
            Fill(new Rect(26, 98, 422, 55), Shade);
            if (custom)
            {
                string previous = _publicAddress;
                _publicAddress = Field(new Rect(32, 107, 184, 36), previous, 260, "public");
                if (_publicAddress != previous) _copiedUntil = 0;
                if (_publicAddress.Length == 0 && GUI.GetNameOfFocusedControl() != "public")
                    Text(43, 113, 164, "Внешний IP или домен", Muted);
                DirectAddress.TryInvitation(_publicAddress, _activePort, out endpoint);
            }
            else
            {
                if (choose) endpoint = _addresses[_address].Host + ":" + _activePort;
                Text(38, 101, 175, choose ? _addresses[_address].Network : "Адрес хоста", Muted);
                Text(38, 123, choose ? 179 : 262, endpoint, Cream, true);
            }
            if (choose && Button(new Rect(223, 107, 89, 36), $"Сеть {_address + 1}/{_addresses.Count + 1}"))
            {
                GUI.FocusControl(null);
                _address = (_address + 1) % (_addresses.Count + 1);
                _copiedUntil = 0;
            }
            CopyInvite(new Rect(319, 107, 121, 36), endpoint);
            string hint = custom ? "Для входа извне нужен проброс UDP на порт " + _activePort + "." :
                endpoint.StartsWith("127.") ? "Вход только с этого компьютера." :
                host ? "Отправь приглашение друзьям в той же сети." : "Ты в лобби.";
            Text(26, 156, 422, hint, Muted);
        }

        private void DrawRoom(LobbyState state)
        {
            bool host = _manager.IsHost;
            ulong self = _manager.LocalClientId;
            int local = state.Index(self);
            bool countdown = state.Phase == LobbyPhase.Countdown;
            bool choose = state.Mode == HunterMode.Volunteer;
            Text(358, 56, 95, $"{state.Count} ИЗ 6", Leaf, true);
            DrawInvitation(host);

            Text(26, 190, 258, "УЧАСТНИКИ", Leaf, true);
            Text(334, 190, 114, $"Готовы   {state.ReadyCount} / {state.Count}", Cream, true);
            for (int i = 0; i < LobbyState.Capacity; ++i)
            {
                float y = 219 + i * 36;
                bool taken = i < state.Count;
                var member = state.At(i);
                bool mine = taken && member.Id == self;
                Fill(new Rect(26, y, 422, 32), mine ? Pine : Shade);
                if (mine) Fill(new Rect(26, y, 3, 32), Leaf);
                Text(38, y + 4, 27, $"0{i+1}", Muted);
                if (!taken) { Text(68, y + 4, 260, "Свободно", Muted); continue; }
                Text(68, y+4, 162, member.Name.ToString(), mine ? Leaf : Cream, true);
                string badge = member.Id == NetworkManager.ServerClientId ? "Хост" : "";
                if (mine) badge += badge.Length == 0 ? "Вы" : " · Вы";
                Text(231, y+4, 75, badge, Muted);
                bool marked = member.Id == (countdown ? state.Hunter : state.Candidate);
                Text(310, y+4, 86, marked ? "Охотник" : countdown ? "Хамелеон" : "", Amber, true);
                Fill(new Rect(420,y+12,8,8), member.Ready != 0 ? Leaf : Muted);
            }

            if (countdown)
            {
                BreathStyle.Badge(370,488,state.Hunter == self,57);
                Text(26, 456, 422, "ОХОТНИК    /    " + state.NameOf(state.Hunter), Amber, true);
                GUI.Label(new Rect(26, 486, 422, 48), state.Hunter == self ? "Вы охотник" : "Вы хамелеон", _title);
                Text(26, 542, 422, "Выходим в лагерь…", Leaf, true);
                if (Button(new Rect(26, 601, 422, 43), host ? "Отменить старт" : "Выйти из лобби"))
                {
                    if (host) Room.Send(LobbyCommand.Cancel);
                    else Exit();
                }
                return;
            }

            if (host)
            {
                if (Button(new Rect(26, 449, 207, 36), "По желанию", choose)) Room.Send(LobbyCommand.VolunteerMode);
                if (Button(new Rect(241, 449, 207, 36), "Случайно", !choose)) Room.Send(LobbyCommand.RandomMode);
            }
            else Text(26, 454, 422, choose ? "ОХОТНИК ПО ЖЕЛАНИЮ" : "СЛУЧАЙНЫЙ ОХОТНИК", Leaf, true);

            if (choose)
            {
                bool mine = state.Candidate == self;
                bool free = state.Candidate == LobbyState.Nobody;
                string label = mine ? "Отказаться от роли охотника" : free ? "Хочу быть охотником" :
                    "Охотник   ·   " + state.NameOf(state.Candidate);
                if (Button(new Rect(26, 497, 422, 38), label, false, mine || free))
                    Room.Send(mine ? LobbyCommand.Withdraw : LobbyCommand.Volunteer);
            }
            else Text(26, 502, 422, "У каждого игрока равный шанс стать охотником.", Cream);
            Text(26, 544, 422, host && Room.Pending ? "Игрок подключается. Ждём загрузки лагеря…" : RoomHint(state), Amber);
            Text(26, 566, 422, host ? "Хост запускает раунд, когда все гости готовы." : "Зелёная точка означает готовность.", Muted);
            if (Button(new Rect(26, 601, 124, 43), host ? "Закрыть" : "Выйти")) Exit();
            if (host)
            {
                if (Button(new Rect(160, 601, 288, 43), "Начать раунд", true, state.CanStart && !Room.Pending)) Room.Send(LobbyCommand.Start);
            }
            else if (local >= 0)
            {
                bool ready = state.At(local).Ready != 0;
                if (Button(new Rect(160, 601, 288, 43), ready ? "Отменить готовность" : "Я готов", !ready))
                    Room.Send(ready ? LobbyCommand.Wait : LobbyCommand.Ready);
            }
        }

        private static string RoomHint(LobbyState s)
        {
            switch (s.Notice)
            {
                case LobbyNotice.Left: return "Игрок вышел. Подтвердите готовность заново.";
                case LobbyNotice.HunterLeft: return "Охотник вышел. Выберите нового для следующей игры.";
                case LobbyNotice.Alone: return "Остался один игрок. Пригласите друзей.";
                case LobbyNotice.Cancelled: return "Хост отменил старт.";
                case LobbyNotice.NextRound: return "Новая партия. Выберите роли и подтвердите готовность.";
            }
            if (s.Count < 2) return "Для старта нужен ещё один игрок.";
            if (s.Mode == HunterMode.Volunteer && s.Candidate == LobbyState.Nobody)
                return "Без добровольца охотник выпадет случайно.";
            return s.CanStart ? "Все готовы к старту." : "Ждём готовности остальных игроков.";
        }

        private void DrawPanel(MenuPage page)
        {
            bool options = page == MenuPage.Settings;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 728f);
            if (scale <= 0f) return;
            float height = options ? 643 : 216;
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.BeginGroup(new Rect(58, (Screen.height / scale - height) * .5f, 432, height));
            BreathStyle.Panel(new Rect(0, 0, 432, height), Leaf, 22);
            GUI.Label(new Rect(25, 18, 389, 54), options ? "Настройка" : "Выйти из игры?", _title);
            if (options)
            {
                int sound = Adjust(90, "Общая громкость", MenuPreferences.Volume, 0, 100);
                int sensitivity = Adjust(162, "Чувствительность мыши",
                    Mathf.RoundToInt(MenuPreferences.Sensitivity * 100f), 50, 200);
                MenuPreferences.SetVolume(sound);
                MenuPreferences.SetSensitivity(sensitivity);
                Text(26, 244, 215, "На весь экран", Cream, true);
                if (Button(new Rect(248, 236, 158, 40), MenuPreferences.Fullscreen ? "Включено" : "Выключено"))
                    MenuPreferences.SetFullscreen(!MenuPreferences.Fullscreen);
                Text(26, 296, 215, "Движение камеры в меню", Cream, true);
                if (Button(new Rect(248, 288, 158, 40), MenuPreferences.AnimateMap ? "Включено" : "Выключено"))
                    MenuPreferences.ToggleMap();
                MenuPreferences.SetHudSize(Adjust(345, "Размер интерфейса", Mathf.RoundToInt(MenuPreferences.HudSize*100),80,110));
                Text(26, 423, 215, "Звуки кнопок", Cream, true);
                if (Button(new Rect(248,415,158,40),MenuPreferences.Clicks ? "Включено" : "Выключено"))
                    MenuPreferences.ToggleClicks();
                MenuPreferences.SetMusicVolume(Adjust(474, "Музыка в лагере", MenuPreferences.MusicVolume, 0, 100));
                Text(26, 535, 380, Application.isEditor ? "Полный экран применяется в сборке." :
                    "При возврате в меню настройки сохранятся.", Muted);
                if (Button(new Rect(26, 570, 380, 48), "Готово", true)) CloseSettings();
            }
            else
            {
                Text(26, 83, 380, "Игра закроется.", Muted);
                if (Button(new Rect(26, 139, 182, 48), "Назад", true)) _front.Go(MenuPage.Title);
                if (Button(new Rect(221, 139, 185, 48), "Выйти"))
                {
                    if (Application.isEditor) ExitPlayMode?.Invoke();
                    else Application.Quit();
                }
            }
            GUI.EndGroup();
            GUI.matrix = previous;
        }

        private int Adjust(float y, string title, int value, int min, int max)
        {
            Text(26, y + 6, 215, title, Cream, true);
            if (Button(new Rect(248, y, 42, 37), "−", false, value > min)) value -= 10;
            if (Button(new Rect(364, y, 42, 37), "+", false, value < max)) value += 10;
            value = Mathf.Clamp(value, min, max);
            Text(306, y + 6, 56, value + "%", Leaf, true);
            Fill(new Rect(26, y + 48, 380, 4), Pine);
            Fill(new Rect(26, y + 48, 380 * Mathf.InverseLerp(min, max, value), 4), Leaf);
            return value;
        }

        private void Pause()
        {
            Text(26, 103, 116, _hunter ? "ОХОТНИК" : "ХАМЕЛЕОН", Leaf, true);
            if (Camp) Text(148, 103, 250, _hunter ? "Поймай всех или набери очки" : "Собери улики и вызови наряд", Cream);
            if (_roomCode != null)
            {
                Text(26, 132, 233, $"Код комнаты    {_roomCode}", Amber, true);
                CopyInvite(new Rect(277, 129, 121, 30), _roomCode);
            }
            else Text(26, 132, 372, _mode == SessionMode.Tutorial ? "Обучение    ·    T   Скрыть или вернуть подсказки" :
                _mode == SessionMode.Solo ? "Тренировка" : _manager.IsHost ? $"Хост   /   UDP {_activePort}" : _endpoint, Muted);
            Text(26, 165, 372, "WASD   Ходьба       Shift   Бег       Пробел   Прыжок", Cream);
            Text(26, 193, 372, _hunter ? "Мышь   Обзор от первого лица" : "Мышь   Обзор       Колесо   Зум", Cream);
            if (_hunter)
            {
                Text(26, 221, 372, "Удерживай ЛКМ для замаха сачком", Cream);
                Text(26, 249, 372, "Удерживай F у клетки, чтобы посадить пленника", Cream);
            }
            else
            {
                Text(26, 221, 372, Camp ? "ЛКМ / V   Прилипнуть     V / E   Отлипнуть" : "ЛКМ   Маскировка       E   Снять", Cream);
                Text(26, 249, 372, "Удерживай Ctrl, чтобы задержать дыхание", Cream);
                Text(26, 277, 372, Camp ? "ПКМ   Взгляд     ЛКМ на стене   Пипетка" : "ПКМ   Фиксация взгляда", Cream);
                if (Camp)
                {
                    Text(26, 305, 372, "C   Окраска       Q   Сменить позу", Cream);
                    Text(26, 333, 372, "X   Фото       R   Сейф, ключ и звонок 112", Cream);
                }
            }
            if (Camp)
            {
                float y = _hunter ? 277 : 361;
                Text(26, y, 372, "G   Дверь       H   Предметы и канат       L   Свет", Cream);
                Text(26, y + 24, 372, _mode == SessionMode.Tutorial ? "Tab   Все задания" : _hunter ? "Tab   Очки охотника" : "Tab   Вклад команды", Leaf);
                if (_hunter && _mode == SessionMode.Tutorial)
                    Text(26, y + 48, 372, "R   Вернуть мишень из клетки на карту", Cream);
            }
            if (Button(new Rect(26, 419, 372, 43), "Продолжить", true)) SetMenu(false);
            if (_mode == SessionMode.Tutorial)
            {
                if (Button(new Rect(26, 472, 181, 43), "Начать заново")) RestartTutorial(_hunter);
                if (Button(new Rect(217, 472, 181, 43), "Настройки")) _pauseSettings = true;
                if (Button(new Rect(26, 525, 372, 43), _hunter ? "Обучение за хамелеона" : "Обучение за охотника"))
                    RestartTutorial(!_hunter);
                if (Button(new Rect(26, 578, 372, 43), "В главное меню")) Exit();
                return;
            }
            if (_front != null && Button(new Rect(26,472,372,43),"Настройки")) _pauseSettings = true;
            if (Room.CanRematch && Button(new Rect(26, 525, 372, 43), "Вернуть всех в лобби")) Room.Send(LobbyCommand.Rematch);
            if (Button(new Rect(26, 578, 372, 43), _manager.IsHost ? "Завершить сессию" : "Выйти из сессии")) Exit();
        }

        private void RestartTutorial(bool hunter)
        {
            _hunter = hunter;
            Room.RestartTutorial(hunter);
            SetMenu(false);
        }
    }
}
