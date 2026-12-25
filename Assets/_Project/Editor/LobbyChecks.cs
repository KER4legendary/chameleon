using System;
using Chameleon.Core;
using Chameleon.Cage;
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

        [MenuItem("Chameleon/Camp/Check lobby rules")]
        public static void Validate()
        {
            _count = 0;
            Check(DirectAddress.Parse(" 127.0.0.1 ", out _, out var port) && port == 7777, "localhost");
            Check(DirectAddress.Parse("192.168.10.24:8900", out var ip, out port) &&
                ip == "192.168.10.24" && port == 8900, "LAN and custom port");
            Check(DirectAddress.Parse("party.example.org:7777", out _, out _), "hostname");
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
            var rematch = s;
            Check(rematch.Launch(8), "launch with guest hunter");
            rematch.Reset(LobbyNotice.NextRound);
            Check(rematch.Phase == LobbyPhase.Waiting && rematch.ReadyCount == 1 && rematch.Count == 3 &&
                rematch.Hunter == LobbyState.Nobody && rematch.Candidate == LobbyState.Nobody &&
                rematch.StartsAt == 0 && !rematch.CanStart, "keep members but clear roles and ready flags");
            Check(rematch.Apply(0, LobbyCommand.Volunteer, 10, 3, 0) &&
                rematch.Apply(7, LobbyCommand.Ready, 10, 3, 0) &&
                rematch.Apply(42, LobbyCommand.Ready, 10, 3, 0) &&
                rematch.Apply(0, LobbyCommand.Start, 10, 3, 1) &&
                !rematch.Launch(12.99) && rematch.Launch(13) && rematch.Hunter == 0, "rematch swaps roles");
            Check(s.Leave(7) && !s.Launch(10) && s.Candidate == LobbyState.Nobody, "cancel on disconnect");
            for (ulong id = 100; id < 104; ++id) Check(s.Join(id, "Хамелеон"), "add guest");
            Check(!s.Join(111, "") && s.Count == 6, "six player limit");
            for (int i = 1; i < s.Count; ++i) s.Apply(s.At(i).Id, LobbyCommand.Ready, 12, 3, 0);
            Check(s.Apply(0, LobbyCommand.Start, 12, 3, 1) && s.Launch(15), "full party");
            Check(s.Leave(100) && s.Phase == LobbyPhase.Playing && s.Join(104, ""), "late replacement");
            Check(s.Leave(s.Hunter) && s.Phase == LobbyPhase.Waiting && s.ReadyCount == 1, "hunter disconnected");
            var roster = new Prisoners();
            Check(roster.Index(LobbyState.Nobody) == 0 && roster.Index(0) == -1, "empty is not host");
            roster.Set(0, 0);
            Check(roster.At(0) == 0 && roster.Index(0) == 0 && roster.Index(LobbyState.Nobody) == 1, "host caged");
            roster.Set(0, LobbyState.Nobody);
            Check(roster.Index(0) == -1, "host rescued");
            Debug.Log($"[Camp] {_count} lobby checks passed.");
        }
    }
}
