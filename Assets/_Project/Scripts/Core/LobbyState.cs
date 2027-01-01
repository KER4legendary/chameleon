using System;
using System.Text;
using Unity.Collections;
using Unity.Netcode;

namespace Chameleon.Core
{
    // Local launch choice. Only multiplayer hosts publish a lobby.
    internal enum SessionMode { Multiplayer, Solo, Tutorial }
    public enum LobbyPhase : byte { Waiting, Countdown, Playing }
    public enum HunterMode : byte { Volunteer, Random }
    public enum LobbyCommand : byte { Ready, Wait, Volunteer, Withdraw, RandomMode, VolunteerMode, Start, Cancel, Rematch }
    public enum LobbyNotice : byte { None, Left, HunterLeft, Cancelled, NextRound, Alone }

    public struct LobbyMember
    {
        public ulong Id;
        public FixedString64Bytes Name;
        public byte Ready;
    }

    // One snapshot prevents a name, role and ready flag from belonging to different revisions.
    public struct LobbyState : INetworkSerializeByMemcpy
    {
        public const int Capacity = 6;
        public const ulong Nobody = ulong.MaxValue;
        public LobbyPhase Phase;
        public HunterMode Mode;
        public LobbyNotice Notice;
        public byte Count;
        public ulong Hunter, Candidate;
        public double StartsAt;
        private LobbyMember _a, _b, _c, _d, _e, _f;

        public static LobbyState Empty => new LobbyState { Hunter = Nobody, Candidate = Nobody };
        public LobbyMember At(int index)
        {
            switch (index)
            {
                case 0: return _a;
                case 1: return _b;
                case 2: return _c;
                case 3: return _d;
                case 4: return _e;
                case 5: return _f;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        private void Set(int index, LobbyMember member)
        {
            switch (index)
            {
                case 0: _a = member; break;
                case 1: _b = member; break;
                case 2: _c = member; break;
                case 3: _d = member; break;
                case 4: _e = member; break;
                case 5: _f = member; break;
                default: throw new ArgumentOutOfRangeException(nameof(index));
            }
        }

        public int Index(ulong id)
        {
            for (int i = 0; i < Count; ++i) if (At(i).Id == id) return i;
            return -1;
        }

        public string NameOf(ulong id)
        {
            int index = Index(id);
            return index < 0 ? $"Игрок {id + 1}" : At(index).Name.ToString();
        }

        public int ReadyCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Count; ++i) if (At(i).Ready != 0) ++count;
                return count;
            }
        }
        public bool CanStart => Phase == LobbyPhase.Waiting && Count >= 2 && ReadyCount == Count;

        public static string CleanName(string input)
        {
            var name = new StringBuilder(16);
            foreach (char c in input ?? "")
            {
                if (name.Length == 16) break;
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') name.Append(c);
                else if (c == ' ' && name.Length > 0 && name[name.Length - 1] != ' ') name.Append(c);
            }
            return name.ToString().Trim();
        }

        public bool HasName(string name)
        {
            for (int i = 0; i < Count; ++i)
                if (string.Equals(At(i).Name.ToString(), name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public bool Join(ulong id, string name)
        {
            if (id == Nobody || Count >= Capacity || Phase == LobbyPhase.Countdown || Index(id) >= 0) return false;
            string clean = CleanName(name);
            if (clean.Length == 0) clean = $"Игрок {id + 1}";
            string unique = clean;
            for (int n = 2; HasName(unique); n++) unique = clean + " " + n;
            Set(Count++, new LobbyMember
            {
                Id = id, Name = new FixedString64Bytes(unique),
                Ready = (byte)(id == NetworkManager.ServerClientId || Phase == LobbyPhase.Playing ? 1 : 0)
            });
            Notice = LobbyNotice.None;
            return true;
        }

        public void Reset(LobbyNotice notice)
        {
            Phase = LobbyPhase.Waiting;
            StartsAt = 0;
            Hunter = Candidate = Nobody;
            Notice = notice;
            for (int i = 0; i < Count; i++)
            {
                var member = At(i);
                member.Ready = (byte)(member.Id == NetworkManager.ServerClientId ? 1 : 0);
                Set(i, member);
            }
        }

        public bool Leave(ulong id)
        {
            int index = Index(id);
            if (index < 0) return false;
            for (int i = index; i + 1 < Count; ++i) Set(i, At(i + 1));
            Set(--Count, default);
            if (Candidate == id) Candidate = Nobody;
            if (Phase == LobbyPhase.Countdown) Reset(LobbyNotice.Left);
            else if (Phase == LobbyPhase.Playing && Hunter == id) Reset(LobbyNotice.HunterLeft);
            else if (Phase == LobbyPhase.Playing && Count < 2) Reset(LobbyNotice.Alone);
            return true;
        }

        // Clients submit only intent. The server supplies sender, clock and random seat.
        public bool Apply(ulong sender, LobbyCommand command, double now, float countdown, int randomSeat)
        {
            int index = Index(sender);
            if (index < 0 || Phase == LobbyPhase.Playing) return false;
            bool host = sender == NetworkManager.ServerClientId;
            if (Phase == LobbyPhase.Countdown)
            {
                if (!host || command != LobbyCommand.Cancel) return false;
                Hunter = Nobody;
                StartsAt = 0;
                Phase = LobbyPhase.Waiting;
                Notice = LobbyNotice.Cancelled;
                return true;
            }
            switch (command)
            {
                case LobbyCommand.Ready:
                case LobbyCommand.Wait:
                    if (host) return false;
                    var member = At(index);
                    member.Ready = (byte)(command == LobbyCommand.Ready ? 1 : 0);
                    Set(index, member);
                    break;
                case LobbyCommand.Volunteer:
                    if (Mode != HunterMode.Volunteer || Candidate != Nobody) return false;
                    Candidate = sender;
                    break;
                case LobbyCommand.Withdraw:
                    if (Candidate != sender) return false;
                    Candidate = Nobody;
                    break;
                case LobbyCommand.RandomMode:
                case LobbyCommand.VolunteerMode:
                    if (!host) return false;
                    var mode = command == LobbyCommand.RandomMode ? HunterMode.Random : HunterMode.Volunteer;
                    if (mode == Mode) return false;
                    Mode = mode;
                    Reset(LobbyNotice.None);
                    break;
                case LobbyCommand.Start:
                    if (!host || !CanStart || randomSeat < 0 || randomSeat >= Count) return false;
                    Hunter = Mode == HunterMode.Volunteer && Index(Candidate) >= 0 ? Candidate : At(randomSeat).Id;
                    Phase = LobbyPhase.Countdown;
                    StartsAt = now + countdown;
                    break;
                default: return false;
            }
            Notice = LobbyNotice.None;
            return true;
        }

        public bool Launch(double now)
        {
            if (Phase != LobbyPhase.Countdown || now < StartsAt || Count < 2 || Index(Hunter) < 0) return false;
            Phase = LobbyPhase.Playing;
            return true;
        }
    }

    // Local event channel shared by the menu and the scene's network component.
    public sealed class LobbyChannel
    {
        public LobbyState Snapshot { get; private set; } = LobbyState.Empty;
        public bool CanRematch { get; internal set; }
        public bool Pending { get; internal set; }
        public event Action<LobbyCommand> Requested;
        public event Action<LobbyState> Changed;
        internal event Action<bool> TutorialRestarted;
        internal void RestartTutorial(bool hunter) => TutorialRestarted?.Invoke(hunter);
        public void Send(LobbyCommand command) => Requested?.Invoke(command);
        internal void Publish(LobbyState state)
        {
            Snapshot = state;
            Changed?.Invoke(state);
        }
    }
}
