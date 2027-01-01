using System;
using Unity.Netcode;

namespace Chameleon.Core
{
    public enum RoundPhase : byte { Lobby, Scouting, CaseBuilding, CallReady, Results }
    public enum RoundResult : byte { None, Arrest, HunterGoal, AllCaged }
    public enum RoundCommand : byte { Photograph, Safe, Key, CallPolice }
    public enum CampCue : byte { Shutter, Key, Siren, Safe, CabinHinge, NetSnap }
    public enum Response : byte { Miss, Photo, Open, WrongCode, Freed, Confiscated, KeyUnavailable }

    public struct RoundState : INetworkSerializeByMemcpy, IEquatable<RoundState>
    {
        public RoundPhase Phase;
        public RoundResult Result;
        public byte JournalTaken;
        public int Pair, SafeSpot, ClueSpot, PhoneSpot, Safe, Total, HunterScore;
        public ulong Caller;
        public double Start, KeyReady, Finish;

        public bool Equals(RoundState s) => Phase == s.Phase && Result == s.Result && Pair == s.Pair &&
            SafeSpot == s.SafeSpot && ClueSpot == s.ClueSpot && PhoneSpot == s.PhoneSpot &&
            Safe == s.Safe && Total == s.Total && JournalTaken == s.JournalTaken && Caller == s.Caller &&
            Start == s.Start && HunterScore == s.HunterScore && KeyReady == s.KeyReady && Finish == s.Finish;

        // Both sides see the same scenery and outcome. Only the team sees when a call is possible.
        public RoundState ForRole(bool hunter)
        {
            var view = this;
            if (hunter)
            {
                if (Phase == RoundPhase.CallReady) view.Phase = RoundPhase.CaseBuilding;
                view.Pair = view.Safe = view.Total = view.JournalTaken = 0;
                view.KeyReady = 0;
                view.Caller = 0;
            }
            else view.HunterScore = 0;
            return view;
        }
    }

    public static class RoundRules
    {
        // Uniform choice among eligible indices, without retries or a temporary list.
        public static int PickIndex(int count, int previous, int occupied = -1, int other = -1)
        {
            int selected = -1, available = 0;
            for (int i = 0; i < count; ++i)
            {
                if (i == previous || i == occupied || i == other) continue;
                ++available;
                if (UnityEngine.Random.Range(0, available) == 0) selected = i;
            }
            if (selected < 0) throw new InvalidOperationException("No available round choice.");
            return selected;
        }

        public static RoundState Begin(double now, int pair, int safeSpot = 0, int clueSpot = 1, int phoneSpot = 2) =>
            new RoundState
            {
                Phase = RoundPhase.Scouting, Start = now, Pair = pair,
                SafeSpot = safeSpot, ClueSpot = clueSpot, PhoneSpot = phoneSpot
            };

        public static bool CallPolice(ref RoundState state, double now, RoundConfig cfg, ulong caller, int? goal = null)
        {
            if (state.Phase != RoundPhase.CallReady || state.Total < (goal ?? cfg.Goal)) return false;
            state.Caller = caller;
            state.Result = RoundResult.Arrest;
            state.Phase = RoundPhase.Results;
            state.Finish = now;
            return true;
        }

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

        public static void CheckCage(ref RoundState state, double now, int players, int prisoners)
        {
            if (players <= 0 || prisoners != players || state.Phase == RoundPhase.Lobby ||
                state.Phase == RoundPhase.Results) return;
            state.Phase = RoundPhase.Results;
            state.Result = RoundResult.AllCaged;
            state.Finish = now;
        }

        public static void Step(ref RoundState state, RoundConfig cfg, double now, int? goal = null)
        {
            if (state.Phase == RoundPhase.Lobby || state.Phase == RoundPhase.Results ||
                (state.Phase == RoundPhase.Scouting && now < state.Start + cfg.ScoutingSeconds)) return;
            state.Phase = state.Total >= (goal ?? cfg.Goal) ? RoundPhase.CallReady : RoundPhase.CaseBuilding;
        }
    }
}
