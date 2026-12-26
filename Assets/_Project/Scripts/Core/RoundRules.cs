using System;
using Unity.Netcode;

namespace Chameleon.Core
{
    public enum RoundPhase : byte { Lobby, Scouting, CaseBuilding, Finale, Results }
    public enum RoundResult : byte { None, Arrest, Departure, Loaded }
    public enum RoundCommand : byte { Photograph, Submit, Safe, TakeFood, ThrowFood, Key, Bait, Knock, Pilot }
    public enum CampCue : byte { Shutter, Deposit, Key, Food, Siren, Knock, Safe, Launch, Explosion, CabinHinge }
    public enum Response : byte { Miss, Photo, Submitted, Open, WrongCode, Nothing, Food, Healed, Freed, Bait, Locked, Confiscated }

    public struct RoundState : INetworkSerializeByMemcpy, IEquatable<RoundState>
    {
        public RoundPhase Phase;
        public RoundResult Result;
        public byte JournalTaken;
        public int Pair, SafeSpot, ClueSpot, Safe, Total;
        public ulong WinnerId;
        public double Start, Deadline, Loading, KeyReady, BaitUntil, HoldStart, Finish, MailboxSince;
        public bool Equals(RoundState s) => Phase == s.Phase && Result == s.Result && Pair == s.Pair &&
            SafeSpot == s.SafeSpot && ClueSpot == s.ClueSpot &&
            Safe == s.Safe && Total == s.Total && JournalTaken == s.JournalTaken && WinnerId == s.WinnerId &&
            Start == s.Start && Deadline == s.Deadline && Loading == s.Loading && KeyReady == s.KeyReady &&
            BaitUntil == s.BaitUntil && HoldStart == s.HoldStart && Finish == s.Finish && MailboxSince == s.MailboxSince;
    }

    public static class RoundRules
    {
        // Uniform choice among eligible indices, without retries or a temporary list.
        public static int PickIndex(int count, int previous, int occupied = -1)
        {
            int selected = -1, available = 0;
            for (int i = 0; i < count; ++i)
            {
                if (i == previous || i == occupied) continue;
                ++available;
                if (UnityEngine.Random.Range(0, available) == 0) selected = i;
            }
            if (selected < 0) throw new InvalidOperationException("No available round choice.");
            return selected;
        }

        public static RoundState Begin(double now, int pair, RoundConfig cfg, int safeSpot = 0, int clueSpot = 1) => new RoundState
        {
            Phase = RoundPhase.Scouting, Start = now, Deadline = now + cfg.Duration,
            Pair = pair, SafeSpot = safeSpot, ClueSpot = clueSpot, HoldStart = -1, MailboxSince = -1
        };

        public static bool Lure(ref RoundState state, double now, RoundConfig cfg)
        {
            if (state.Phase != RoundPhase.Finale || (state.BaitUntil > 0 && now < state.BaitUntil + cfg.BaitCooldown))
                return false;
            state.BaitUntil = now + cfg.BaitSeconds;
            return true;
        }

        public static bool Guarded(RoundState state, double now, RoundConfig cfg) =>
            state.MailboxSince >= 0 && now - state.MailboxSince >= cfg.MailboxGrace;

        public static void Step(ref RoundState state, RoundConfig cfg, double now, int prisoners, bool inZone, bool atMail)
        {
            if (state.Phase == RoundPhase.Lobby || state.Phase == RoundPhase.Results) return;
            if (now >= state.Start + cfg.ScoutingSeconds && state.Phase == RoundPhase.Scouting)
                state.Phase = RoundPhase.CaseBuilding;
            if (prisoners < cfg.DepartureCount) state.Loading = 0;
            else if (state.Loading == 0) state.Loading = now + cfg.LoadingSeconds;
            if (!atMail) state.MailboxSince = -1;
            else if (state.MailboxSince < 0) state.MailboxSince = now;

            if (state.Phase != RoundPhase.Finale || now >= state.BaitUntil || !inZone) state.HoldStart = -1;
            else if (state.HoldStart < 0) state.HoldStart = now;

            if (now >= state.Deadline) state.Result = RoundResult.Departure;
            else if (state.Loading > 0 && now >= state.Loading) state.Result = RoundResult.Loaded;
            else if (state.HoldStart >= 0 && now - state.HoldStart >= cfg.ArrestSeconds)
                state.Result = RoundResult.Arrest;
            if (state.Result != RoundResult.None)
            {
                state.Phase = RoundPhase.Results;
                state.Finish = now;
            }
        }
    }
}
