using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Chameleon.Core
{
    /// Прототипный UI недели 0: хост/клиент по IP (IMGUI, без канвасов).
    /// Порт 7777. Steam не используется — см. AGENTS.md.
    public sealed class GameNetworkUI : MonoBehaviour
    {
        private const ushort Port = 7777;
        [SerializeField] private string _sessionTitle = "Неделя 0 — пустая катка";

        private string _ip = "127.0.0.1";
        private string _status = "Выбери режим.";
        private GUIStyle _labelStyle;
        private GUIStyle _bigStyle;

        private void OnGUI()
        {
            _labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 14 };
            _bigStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };

            GUILayout.BeginArea(new Rect(20f, 20f, 340f, 300f), GUI.skin.box);
            GUILayout.Label("Chameleon: Дай показания", _bigStyle);
            GUILayout.Label(_sessionTitle, _labelStyle);
            GUILayout.Space(8f);

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                GUILayout.Label("NetworkManager отсутствует в сцене!");
                GUILayout.EndArea();
                return;
            }

            if (nm.IsClient || nm.IsServer)
            {
                var role = nm.IsHost ? "ХОСТ" : nm.IsServer ? "СЕРВЕР" : "КЛИЕНТ";
                GUILayout.Label($"Режим: {role}", _bigStyle);
                GUILayout.Label($"Игроков в сессии: {nm.ConnectedClientsList.Count}", _labelStyle);
                GUILayout.Space(8f);
                if (GUILayout.Button("Выйти из сессии", GUILayout.Height(30f)))
                {
                    nm.Shutdown();
                    _status = "Сессия закрыта.";
                }
            }
            else
            {
                GUILayout.Label("IP сервера (127.0.0.1 для локального теста):", _labelStyle);
                _ip = GUILayout.TextField(_ip);
                GUILayout.Space(4f);
                if (GUILayout.Button("Создать игру (хост)", GUILayout.Height(34f)))
                    StartHost(nm);
                if (GUILayout.Button("Подключиться", GUILayout.Height(34f)))
                    StartClient(nm);
                GUILayout.Space(4f);
                GUILayout.Label(_status, _labelStyle);
            }

            GUILayout.EndArea();
        }

        private void StartHost(NetworkManager nm)
        {
            var transport = nm.GetComponent<UnityTransport>();
            transport.ConnectionData.Address = "0.0.0.0";
            transport.ConnectionData.Port = Port;
            transport.ConnectionData.ServerListenAddress = "0.0.0.0";

            if (nm.StartHost())
                _status = $"Хост поднят, порт {Port}. Друзья подключаются по твоему IP.";
            else
                _status = "Ошибка подъёма хоста — смотри Console.";
        }

        private void StartClient(NetworkManager nm)
        {
            var transport = nm.GetComponent<UnityTransport>();
            transport.ConnectionData.Address = _ip;
            transport.ConnectionData.Port = Port;

            if (nm.StartClient())
                _status = $"Подключаюсь к {_ip}:{Port} ...";
            else
                _status = "Ошибка подключения — смотри Console.";
        }
    }
}
