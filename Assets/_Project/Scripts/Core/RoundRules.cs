using System;
using Unity.Netcode;

namespace Chameleon.Core
{
    public enum RoundPhase : byte { Lobby, Scouting, CaseBuilding, Finale, Results }
    public enum RoundResult : byte { None, Arrest, HunterGoal, AllCaged }
    public enum RoundCommand : byte { Photograph, Submit, Safe, Key, Bait }
    public enum CampCue : byte { Shutter, Deposit, Key, Food, Siren, Knock, Safe, Launch, Explosion, CabinHinge, NetSnap }
    public enum Response : byte { Miss, Photo, Submitted, Open, WrongCode, Freed, Bait, Confiscated, KeyUnavailable }

    public struct RoundState : INetworkSerializeByMemcpy, IEquatable<RoundState>
    {
        public RoundPhase Phase;
        public RoundResult Result;
        public byte JournalTaken;
        public int Pair, SafeSpot, ClueSpot, Safe, Total, HunterScore;
        public ulong WinnerId;
        public double Start, KeyReady, BaitUntil, HoldStart, Finish, MailboxSince;
        public bool Equals(RoundState s) => Phase == s.Phase && Result == s.Result && Pair == s.Pair &&
            SafeSpot == s.SafeSpot && ClueSpot == s.ClueSpot &&
            Safe == s.Safe && Total == s.Total && JournalTaken == s.JournalTaken && WinnerId == s.WinnerId &&
            Start == s.Start && HunterScore == s.HunterScore && KeyReady == s.KeyReady &&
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
            Phase = RoundPhase.Scouting, Start = now,
            Pair = pair, SafeSpot = safeSpot, ClueSpot = clueSpot, HoldStart = -1, MailboxSince = -1
        };

        public static bool Lure(ref RoundState state, double now, RoundConfig cfg)
        {
            if (state.Phase != RoundPhase.Finale || (state.BaitUntil > 0 && now < state.BaitUntil + cfg.BaitCooldown))
                return false;
            state.HoldStart = -1;
            state.BaitUntil = now + cfg.BaitSeconds;
            return true;
        }

        public static bool Guarded(RoundState state, double now, RoundConfig cfg) =>
            state.MailboxSince >= 0 && now - state.MailboxSince >= cfg.MailboxGrace;

        public static bool ScoreCapture(ref RoundState state, double now, RoundConfig cfg,
            System.Collections.Generic.HashSet<ulong> captives, ulong victim, bool bot = false)
        {
            if (state.Phase == RoundPhase.Lobby || state.Phase == RoundPhase.Results || !captives.Add(victim)) return false;
            if (bot)
            {
                state.HunterScore -= cfg.BotCapturePenalty;
                return true;
            }
            state.HunterScore += cfg.CaptureReward;
            if (state.HunterScore >= cfg.HunterGoal)
            {
                state.Phase = RoundPhase.Results;
                state.Result = RoundResult.HunterGoal;
                state.Finish = now;
            }
            return true;
        }

        // A key needs a free teammate. Without this terminal state a full cage would last forever.
        public static void CheckCage(ref RoundState state, double now, int players, int prisoners)
        {
            if (players <= 0 || prisoners != players || state.Phase == RoundPhase.Lobby ||
                state.Phase == RoundPhase.Results) return;
            state.Phase = RoundPhase.Results;
            state.Result = RoundResult.AllCaged;
            state.Finish = now;
        }

        public static void Step(ref RoundState state, RoundConfig cfg, double now, bool inZone, bool atMail)
        {
            if (state.Phase == RoundPhase.Lobby || state.Phase == RoundPhase.Results) return;
            if (now >= state.Start + cfg.ScoutingSeconds && state.Phase == RoundPhase.Scouting)
                state.Phase = RoundPhase.CaseBuilding;
            if (!atMail) state.MailboxSince = -1;
            else if (state.MailboxSince < 0) state.MailboxSince = now;

            if (state.Phase != RoundPhase.Finale || !inZone) state.HoldStart = -1;
            else if (state.HoldStart >= 0 && state.HoldStart + cfg.ArrestSeconds <= Math.Min(now, state.BaitUntil))
            {
                state.Result = RoundResult.Arrest;
                state.Phase = RoundPhase.Results;
                state.Finish = now;
            }
            else if (now >= state.BaitUntil) state.HoldStart = -1;
            else if (state.HoldStart < 0) state.HoldStart = now;
        }
    }
}
