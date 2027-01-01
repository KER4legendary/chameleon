using System;
using Chameleon.Core;
using Chameleon.Cage;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class LobbyChecks
    {
        private static int _count;
        private static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Lobby check failed: " + label);
            _count++;
        }

        [MenuItem("Chameleon/Camp/Set up Unity Relay")]
        private static void OpenServices()
        {
            SettingsService.OpenProjectSettings("Project/Services");
            Debug.Log(RelayRequest.Linked
                ? "[Camp] Проект привязан. В Play Mode выберите «Играть с друзьями → По коду → Создать комнату»."
                : "[Camp] В Services выберите организацию и привяжите проект Unity Cloud. Затем перезапустите Play Mode.");
        }

        [MenuItem("Chameleon/Camp/Check live Relay")]
        private static void CheckRelay()
        {
            var manager = NetworkManager.Singleton;
            if (!Application.isPlaying || !manager || !manager.IsListening || !manager.IsConnectedClient ||
                manager.ShutdownInProgress || !RelayRequest.Linked)
                throw new InvalidOperationException("В Play Mode создайте комнату или войдите по коду.");
            var transport = manager.GetComponent<UnityTransport>();
            if (!transport || transport.Protocol != UnityTransport.ProtocolType.RelayUnityTransport || transport.UseWebSockets)
                throw new InvalidOperationException("Ожидалось подключение через Unity Relay по UDP.");
            if (manager.IsHost && manager.ConnectedClientsIds.Count < 2)
                throw new InvalidOperationException("Хост запущен. Для проверки дождитесь входа хотя бы одного гостя.");
            Debug.Log("[Camp] Подтверждено подключение гостя к хосту через Unity Relay.");
        }

        [MenuItem("Chameleon/Camp/Check lobby rules")]
        public static void Validate()
        {
            _count = 0;
            Check(RelayRequest.TryCode("  ab3-c9d\n", out var code) && code == "AB3C9D", "normalize pasted Relay code");
            Check(RelayRequest.TryCode("A B 3 C 9 D", out code) && code == "AB3C9D", "spaced Relay code");
            foreach (string invalid in new[] { null, "", "ABCDE", "ABCDEFG", "AB!CD9", "АБВГДЕ", "10.0.0.1:7777" })
                Check(!RelayRequest.TryCode(invalid, out code) && code == "", "reject invalid Relay code");
            Check(DirectAddress.Parse(" 127.0.0.1 ", out _, out var port) && port == 7777, "localhost");
            Check(DirectAddress.Parse("192.168.10.24:8900", out var ip, out port) &&
                ip == "192.168.10.24" && port == 8900, "LAN and custom port");
            Check(DirectAddress.Parse("party.example.org:7777", out _, out _), "hostname");
            Check(DirectAddress.TryInvitation("  party.example.org ", 8090, out var invitation) &&
                invitation == "party.example.org:8090", "advertise active UDP port");
            Check(DirectAddress.TryInvitation("192.168.10.24:9000", 7777, out invitation) &&
                DirectAddress.Parse(invitation, out ip, out port) && ip == "192.168.10.24" && port == 9000,
                "custom external port survives copy and paste");
            Check(!DirectAddress.TryInvitation("example.org", 0, out _) &&
                !DirectAddress.TryInvitation("bad host:8080", 7777, out _), "invalid invitation");
            foreach (string invalid in new[] { "", "0.0.0.0", "127.1", "localhost:0", "192.168.10.7:65536",
                "127.0.0.1:7777:4", "256.50.0.1", "http://host", "a..b", "192.168.01.2" })
                Check(!DirectAddress.Parse(invalid, out _, out _), "reject " + invalid);

            var s = LobbyState.Empty;
            Check(s.Join(0, "Саша") && !s.CanStart, "host alone");
            Check(!s.Join(0, "Саша") && !s.Join(LobbyState.Nobody, ""), "unique ids");
            Check(s.Join(7, "Саша") && s.NameOf(7) != s.NameOf(0), "duplicate nicknames");
            Check(s.Join(42, "Мая") && s.Count == 3 && s.ReadyCount == 1, "two guests");
            Check(!s.Apply(0, LobbyCommand.Start, 0, 3, 0), "wait for guests");
            Check(!s.Apply(7, LobbyCommand.RandomMode, 0, 3, 1), "only host selects mode");
            Check(!s.Apply(99, LobbyCommand.Ready, 0, 3, 0), "stranger ignored");
            Check(s.Apply(7, LobbyCommand.Volunteer, 0, 3, 0), "guest volunteer");
            Check(!s.Apply(42, LobbyCommand.Volunteer, 0, 3, 0), "one seat");
            Check(!s.Apply(42, LobbyCommand.Withdraw, 0, 3, 0), "cannot remove other volunteer");
            Check(s.Apply(7, LobbyCommand.Withdraw, 0, 3, 0) && s.Candidate == LobbyState.Nobody, "withdraw");
            Check(s.Apply(0, LobbyCommand.Volunteer, 0, 3, 0) && s.Candidate == 0, "host volunteer");
            Check(s.Apply(0, LobbyCommand.RandomMode, 0, 3, 0) && s.Candidate == LobbyState.Nobody, "switch mode");
            Check(!s.Apply(7, LobbyCommand.Volunteer, 0, 3, 0), "random blocks reservations");
            for (int i = 1; i < s.Count; ++i) s.Apply(s.At(i).Id, LobbyCommand.Ready, 0, 3, 0);
            Check(s.CanStart && !s.Apply(7, LobbyCommand.Start, 0, 3, 1), "only host launches");
            for (int i = 0; i < s.Count; ++i)
            {
                var copy = s;
                Check(copy.Apply(0, LobbyCommand.Start, 12, 3, i) && copy.Hunter == copy.At(i).Id, "pool " + i);
                Check(!copy.Join(23, "") && !copy.Apply(7, LobbyCommand.Wait, 13, 3, 0), "countdown locked");
                Check(!copy.Launch(14.99) && copy.Launch(15) && !copy.Launch(16), "start once");
            }
            s.Apply(0, LobbyCommand.VolunteerMode, 0, 3, 0);
            Check(s.ReadyCount == 1, "renew readiness on mode change");
            s.Apply(7, LobbyCommand.Ready, 0, 3, 0);
            s.Apply(42, LobbyCommand.Ready, 0, 3, 0);
            Check(s.Apply(0, LobbyCommand.Start, 1, 3, 2) && s.Hunter == 42, "random fallback");
            Check(s.Apply(0, LobbyCommand.Cancel, 2, 3, 0) && !s.Launch(5), "host cancels");
            s.Apply(7, LobbyCommand.Volunteer, 5, 3, 0);
            Check(s.Apply(0, LobbyCommand.Start, 5, 3, 2) && s.Hunter == 7, "volunteer wins");
            Check(s.Leave(7) && !s.Launch(10) && s.Candidate == LobbyState.Nobody, "cancel on disconnect");
            for (ulong id = 100; id < 104; ++id) Check(s.Join(id, "Хамелеон"), "add guest");
            Check(!s.Join(111, "") && s.Count == 6, "six player limit");
            for (int i = 1; i < s.Count; ++i) s.Apply(s.At(i).Id, LobbyCommand.Ready, 12, 3, 0);
            Check(s.Apply(0, LobbyCommand.Start, 12, 3, 1) && s.Launch(15), "full party");
            Check(s.Leave(100) && s.Phase == LobbyPhase.Playing && s.Join(104, ""), "late replacement");
            Check(s.Leave(s.Hunter) && s.Phase == LobbyPhase.Waiting && s.ReadyCount == 1, "hunter disconnected");
            var roster = new Prisoners();
            Check(roster.Index(LobbyState.Nobody) == 0 && roster.Index(0) == -1, "empty is not host");
            roster.Admit(0);
            Check(roster.At(0) == 0 && roster.Index(0) == 0 && roster.Index(LobbyState.Nobody) == 1, "host caged");
            roster.Remove(0);
            Check(roster.Index(0) == -1, "host rescued");
            Debug.Log($"[Camp] {_count} lobby checks passed.");
        }
    }
}
