using System;
using Unity.Netcode;

namespace Chameleon.Core
{
    public enum RoundPhase : byte { Lobby, Scouting, CaseBuilding, Finale, Results }
    public enum RoundResult : byte { None, Arrest, Departure, Loaded }
    public enum RoundCommand : byte { Photograph, Submit, Safe, TakeFood, ThrowFood, Key, Bait, Knock, Pilot, Strike }
    public enum CampCue : byte { Shutter, Deposit, Key, Food, Siren, Knock, Safe, Launch, Explosion, CabinHinge }
    public enum Response : byte { Miss, Photo, Submitted, Open, WrongCode, Nothing, Food, Healed, Freed, Bait, Locked, Confiscated,
        FlyReady, FlyTaken, FlyFar, FlyBlocked, FlyAim, FlyFull, FlyMasked, MaskRun, MaskJump, MaskEmpty, MaskAim, BaitReady }

    public struct RoundState : INetworkSerializeByMemcpy, IEquatable<RoundState>
    {
        public RoundPhase Phase;
        public RoundResult Result;
        public byte JournalTaken;
        public int Pair, Safe, Total;
        public ulong WinnerId;
        public double Start, Deadline, Loading, KeyReady, BaitUntil, HoldStart, Finish, MailboxSince;
        public bool Equals(RoundState s) => Phase == s.Phase && Result == s.Result && Pair == s.Pair &&
            Safe == s.Safe && Total == s.Total && JournalTaken == s.JournalTaken && WinnerId == s.WinnerId &&
            Start == s.Start && Deadline == s.Deadline && Loading == s.Loading && KeyReady == s.KeyReady &&
            BaitUntil == s.BaitUntil && HoldStart == s.HoldStart && Finish == s.Finish && MailboxSince == s.MailboxSince;
    }

    public static class RoundRules
    {
        public static RoundState Begin(double now, int pair, RoundConfig cfg) => new RoundState
        {
            Phase = RoundPhase.Scouting, Start = now, Deadline = now + cfg.Duration,
            Pair = pair, HoldStart = -1, MailboxSince = -1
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

        public static void Step(ref RoundState state, RoundConfig cfg, double now, int prisoners, bool inZone, bool atMail)
        {
            if (state.Phase == RoundPhase.Lobby || state.Phase == RoundPhase.Results) return;
            if (now >= state.Start + cfg.ScoutingSeconds && state.Phase == RoundPhase.Scouting)
                state.Phase = RoundPhase.CaseBuilding;
            if (prisoners < cfg.DepartureCount) state.Loading = 0;
            else if (state.Loading == 0) state.Loading = now + cfg.LoadingSeconds;
            if (!atMail) state.MailboxSince = -1;
            else if (state.MailboxSince < 0) state.MailboxSince = now;

            // A tick can cross both deadlines. Credit a complete hold within the
            // bait window, including one ending exactly at its right edge.
            bool captured = state.Phase == RoundPhase.Finale && inZone && state.HoldStart >= 0 &&
                state.HoldStart + cfg.ArrestSeconds <= Math.Min(now, state.BaitUntil);
            if (!captured)
            {
                if (state.Phase != RoundPhase.Finale || now >= state.BaitUntil || !inZone) state.HoldStart = -1;
                else if (state.HoldStart < 0) state.HoldStart = now;
            }

            if (now >= state.Deadline) state.Result = RoundResult.Departure;
            else if (state.Loading > 0 && now >= state.Loading) state.Result = RoundResult.Loaded;
            else if (captured) state.Result = RoundResult.Arrest;
            if (state.Result != RoundResult.None)
            {
                state.Phase = RoundPhase.Results;
                state.Finish = now;
            }
        }
    }
}
