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
        private static readonly Color Ink = new Color(.042f, .109f, .101f, .975f);
        private static readonly Color Leaf = new Color(.76f, .93f, .37f);
        private static readonly Color Cream = new Color(1f, .97f, .86f);
        private static readonly Color Muted = new Color(.71f, .8f, .74f);
        private static readonly Color Pine = new Color(.14f, .25f, .21f);
        private static readonly Color Shade = new Color(.076f, .167f, .152f);
        private static readonly Color Amber = new Color(1f, .74f, .35f);
        [SerializeField] private string _sessionTitle = "Тестовая площадка";

        [SerializeField] private MenuArt _menuArt;
        private StartMenu _front;
        public static event Action ExitPlayMode;

        private NetworkManager _manager;
        private UnityTransport _transport;
        private GUIStyle _title, _caption, _button, _field, _small;
        private string _ip = "127.0.0.1", _port = DirectAddress.DefaultPort.ToString();
        private string _nickname = "", _status = "", _endpoint = "";
        private bool _hunter, _menu, _joined, _connecting, _practice, _online;
        private List<string> _addresses;
        private int _address;
        private ushort _activePort;
        private float _copiedUntil;
        private Task<IPAddress[]> _lookup;

        public event Action<bool, bool> HostStarting;
        public LobbyChannel Room { get; } = new LobbyChannel();
        public bool ShowMap => _front != null && _front.Page != MenuPage.Friends &&
            !_manager.IsListening && !_connecting;
        internal Pose Overview(float aspect, out float size) => _menuArt.Overview(_front.Flight, aspect, out size);
        private bool Camp => HostStarting != null;
        private bool Waiting => Camp && !_practice && Room.Snapshot.Count > 0 &&
            Room.Snapshot.Phase != LobbyPhase.Playing;

        private void Awake()
        {
            _manager = GetComponent<NetworkManager>();
            _transport = GetComponent<UnityTransport>();
            if (_menuArt && !Application.isBatchMode) _front = new StartMenu(_menuArt);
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
            if (_front != null && !_connecting && !_manager.IsListening && !_manager.ShutdownInProgress)
                _front.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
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
                if (!_practice) _hunter = Camp && Room.Snapshot.Hunter == _manager.LocalClientId;
                SetMenu(false);
            }
            if (_joined && Keyboard.current?.escapeKey.wasPressedThisFrame == true) SetMenu(!_menu);
        }

        private void SetMenu(bool open)
        {
            _menu = open;
            ChameleonInput.Suspended = open || Waiting;
            if (Application.isBatchMode) return;
            Cursor.lockState = _joined && !open ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = open || !_joined;
        }

        private void ResetSession()
        {
            _lookup = null;
            _joined = _connecting = _online = _practice = _hunter = false;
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
            if (_manager.IsListening) _manager.Shutdown();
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

        private void StartHost(bool multiplayer, bool practiceHunter = false)
        {
            _practice = Camp && !multiplayer;
            if (_practice) _activePort = DirectAddress.DefaultPort;
            else if (!ushort.TryParse(_port, out _activePort) || _activePort == 0)
            {
                _status = "Введите порт от 1 до 65535.";
                return;
            }
            Identity();
            _address = 0;
            _addresses = DirectAddress.Local();
            _transport.SetConnectionData("127.0.0.1", _activePort, _practice ? "127.0.0.1" : "0.0.0.0");
            _hunter = _practice && practiceHunter;
            HostStarting?.Invoke(multiplayer, _hunter);
            if (!_manager.StartHost()) { ResetSession(); _status = "Порт недоступен. Попробуйте другой."; }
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
            _practice = false;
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

        private static void Fill(Rect area, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void Text(float x, float y, float width, string text, Color color, bool bold = false)
        {
            var style = bold ? _caption : _small;
            style.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, 24), text, style);
        }

        private bool Button(Rect area, string caption, bool primary = false, bool active = true)
        {
            Color background = !active ? Shade : primary ? Leaf : Pine;
            if (active && area.Contains(Event.current.mousePosition)) background = Color.Lerp(background, Color.white, .13f);
            Fill(area, background);
            bool pressed = active && GUI.Button(area, GUIContent.none, GUIStyle.none);
            _button.normal.textColor = !active ? Muted : primary ? Ink : Cream;
            GUI.Label(area, caption, _button);
            return pressed;
        }

        private void OnGUI()
        {
            if (_title == null)
            {
                _title = Label(33, Cream, true);
                _caption = Label(13, Leaf, true);
                _small = Label(13, Muted);
                _button = Label(15, Cream, true);
                _button.alignment = TextAnchor.MiddleCenter;
                _field = new GUIStyle(GUI.skin.textField) { fontSize = 16, alignment = TextAnchor.MiddleLeft,
                    padding = new RectOffset(12, 8, 0, 0), richText = false };
            }

            if (ShowMap)
            {
                var page = _front.Page;
                _front.Draw();
                if (page == MenuPage.Settings || page == MenuPage.ConfirmExit) DrawPanel(page);
                return;
            }

            if (_joined && !_menu)
            {
                var center = new Vector2(Screen.width * .5f, Screen.height * .5f);
                Fill(new Rect(center.x - 3, center.y - 3, 6, 6), Ink);
                Fill(new Rect(center.x - 2, center.y - 2, 4, 4), Cream);
                Fill(new Rect(16, 16, 158, 34), Ink);
                Text(28, 21, 140, _hunter ? "Охотник   ·   Esc" : "Хамелеон   ·   Esc", Leaf, true);
                return;
            }

            bool room = Waiting && _manager.IsListening;
            bool home = !_connecting && !_manager.IsListening;
            float width = room ? 474 : 424;
            float height = room ? 668 : home ? 556 : _joined ? 494 : 254;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 728f, 1.65f);
            if (scale <= 0f) return;
            var previous = GUI.matrix;
            int oldDepth = GUI.depth;
            GUI.depth = -20;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.BeginGroup(new Rect(38f, (Screen.height / scale - height) / 2f, width, height));
            Fill(new Rect(0, 0, width, height), Ink);
            Fill(new Rect(0, 0, width, 4), Leaf);
            Text(26, 19, width-52, "CHAMELEON    /    " + _sessionTitle.ToUpperInvariant(), Leaf, true);
            GUI.Label(new Rect(25, 41, width-50, 48), room ? "Перед игрой" : home && Camp ? "Играть с друзьями" : "Дай показания", _title);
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
            Text(26, 93, 376, Camp ? "2–6 игроков    /    Один охотник против хамелеонов" : "Тест движения хамелеона", Muted);
            Text(26, 134, 244, "ВАШ НИК", Cream, true);
            Text(306, 134, 90, "ПОРТ", Cream, true);
            _nickname = GUI.TextField(new Rect(26, 161, 268, 39), _nickname, 16, _field);
            _port = GUI.TextField(new Rect(306, 161, 92, 39), _port, 5, _field);
            if (Button(new Rect(26, 212, 372, 46), Camp ? "Создать лобби" : "Создать игру", true)) StartHost(true);
            Fill(new Rect(26, 279, 372, 1), Pine);
            Text(26, 293, 372, "ПОДКЛЮЧИТЬСЯ К ХОСТУ", Cream, true);
            _ip = GUI.TextField(new Rect(26, 321, 249, 42), _ip, 260, _field);
            if (Button(new Rect(285, 321, 113, 42), "Войти")) StartClient();
            Text(26, 368, 372, "Вставьте IP:порт или укажите порт в поле выше.", Muted);
            if (Camp)
            {
                if (Button(new Rect(26, 407, 184, 40), "Соло · Хамелеон")) StartHost(false);
                if (Button(new Rect(214, 407, 184, 40), "Соло · Охотник")) StartHost(false, true);
                if (_front != null && Button(new Rect(26, 455, 372, 37), "Назад в меню"))
                {
                    GUI.FocusControl(null);
                    _front.Go(MenuPage.Title);
                }
            }
            _small.normal.textColor = string.IsNullOrEmpty(_status) ? Muted : Amber;
            _small.wordWrap = true;
            GUI.Label(new Rect(26, 499, 372, 48), string.IsNullOrEmpty(_status) ?
                "Пустой ник заменится номером игрока." : _status, _small);
            _small.wordWrap = false;
        }

        private void Connecting()
        {
            Text(26, 102, 372, _lookup != null ? "Поиск адреса…" : _manager.ShutdownInProgress ?
                "Закрываем соединение…" : "Подключаемся…", Leaf, true);
            Text(26, 129, 372, _manager.IsHost ? "Подготовка лагеря" : _endpoint, Cream);
            if (Button(new Rect(26, 176, 372, 44), "Отменить")) Exit();
        }

        private void DrawRoom(LobbyState state)
        {
            bool host = _manager.IsHost;
            ulong self = _manager.LocalClientId;
            int local = state.Index(self);
            bool countdown = state.Phase == LobbyPhase.Countdown;
            bool choose = state.Mode == HunterMode.Volunteer;
            Text(358, 56, 95, $"{state.Count} ИЗ 6", Leaf, true);
            string endpoint = host && _addresses != null ? _addresses[_address] + ":" + _activePort : _endpoint;
            Fill(new Rect(26, 98, 422, 55), Shade);
            Text(38, 101, 225, host ? "АДРЕС ДЛЯ ДРУЗЕЙ" : "АДРЕС ХОСТА", Muted, true);
            Text(38, 123, 224, endpoint, Cream, true);
            if (host && _addresses != null && _addresses.Count > 1 &&
                Button(new Rect(261, 107, 50, 36), $"{_address+1}/{_addresses.Count}"))
                _address = (_address + 1) % _addresses.Count;
            if (Button(new Rect(319, 107, 121, 36), Time.unscaledTime < _copiedUntil ? "Скопировано" : "Копировать"))
            {
                GUIUtility.systemCopyBuffer = endpoint;
                _copiedUntil = Time.unscaledTime + 1.4f;
            }
            Text(26, 156, 422, endpoint.StartsWith("127.") ? "Этот адрес работает только на этом ПК." :
                host ? "Кнопка с номером меняет адрес локальной сети или VPN." : "Вы подключены к комнате.", Muted);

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
                int remaining = Mathf.Max(0, Mathf.CeilToInt((float)(state.StartsAt - _manager.ServerTime.Time)));
                Text(26, 456, 422, "ОХОТНИК    /    " + state.NameOf(state.Hunter), Amber, true);
                GUI.Label(new Rect(26, 486, 422, 48), state.Hunter == self ? "Вы охотник" : "Вы хамелеон", _title);
                Text(26, 542, 422, $"Выходим в лагерь через {remaining} с", Leaf, true);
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
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 728f, 1.65f);
            if (scale <= 0f) return;
            float height = options ? 454 : 216;
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.BeginGroup(new Rect(58, (Screen.height / scale - height) * .5f, 432, height));
            Fill(new Rect(0, 0, 432, height), Ink);
            Fill(new Rect(0, 0, 432, 5), Leaf);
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
                Text(26, 343, 380, Application.isEditor ? "Полный экран применяется в сборке." :
                    "При возврате в меню настройки сохранятся.", Muted);
                if (Button(new Rect(26, 381, 380, 48), "Готово", true)) _front.Go(MenuPage.Title);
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
            Text(26, 103, 372, _hunter ? "ОХОТНИК" : "ХАМЕЛЕОН", Leaf, true);
            Text(26, 132, 372, _practice ? "Тренировка" : _manager.IsHost ? $"Хост   /   UDP {_activePort}" : _endpoint, Muted);
            if (Camp && !_hunter) Text(26, 154, 372, "Маскировка до 5 с    •    Подойди к мухе для +1 с", Leaf);
            Text(26, 178, 372, "WASD   Ходьба       Shift   Бег       Мышь   Обзор", Cream);
            Text(26, 208, 372, _hunter ? "ЛКМ   Замах       ПКМ   Осмотр" : "ЛКМ   Маскировка       E   Снять", Cream);
            Text(26, 238, 372, _hunter ? "F   Посадить       Q   Отпустить" : "ПКМ   Взгляд       Пробел   Дыхание", Cream);
            if (Camp) Text(26, 268, 372, _hunter ? "G   Дверь дома" :
                "C Фото   T Запись   R Улики   V Еда   F Помощь   G Дверь", Cream);
            if (Camp) Text(26, 289, 372, _hunter ? "+10 за поимку   •   250 для победы" :
                _practice ? "B   Пройти испытание клетки" : "400 в ящик   •   Затем приманка и арест", Leaf);
            if (Button(new Rect(26, 317, 372, 43), "Продолжить", true)) SetMenu(false);
            if (Room.CanRematch && Button(new Rect(26, 370, 372, 43), "Вернуть всех в лобби")) Room.Send(LobbyCommand.Rematch);
            if (Button(new Rect(26, 427, 372, 43), _manager.IsHost ? "Завершить сессию" : "Выйти из сессии")) Exit();
        }
    }
}
