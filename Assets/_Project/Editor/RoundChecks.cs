using System;
using Chameleon.Core;
using Chameleon.Cage;
using Chameleon.Evidence;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class RoundChecks
    {
        private static int _count;
        private static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Round check failed: " + label);
            ++_count;
        }

        [MenuItem("Chameleon/Camp/Check round rules")]
        public static void Validate()
        {
            _count = 0;
            var config = ScriptableObject.CreateInstance<RoundConfig>();
            try
            {
                Placement();
                Cell();
                Evidence(config);
                Finish(config);
                Debug.Log($"[Camp] {_count} round rule checks passed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private static void Placement()
        {
            var saved = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(17);
                int safe = -1, clue = -1, phone = -1;
                for (int i = 0; i < 32; ++i)
                {
                    int nextSafe = RoundRules.PickIndex(4, safe);
                    int nextClue = RoundRules.PickIndex(4, clue, nextSafe);
                    int nextPhone = RoundRules.PickIndex(4, phone, nextSafe, nextClue);
                    Check(nextPhone >= 0 && nextPhone < 4 && nextPhone != phone &&
                        nextPhone != nextSafe && nextPhone != nextClue && nextSafe >= 0 && nextSafe < 4 && nextSafe != safe &&
                        nextClue >= 0 && nextClue < 4 && nextClue != clue && nextSafe != nextClue,
                        "separate spots without repeats");
                    safe = nextSafe;
                    clue = nextClue;
                    phone = nextPhone;
                }
                var state = RoundRules.Begin(0, 1, safe, clue, phone);
                Check(state.SafeSpot == safe && state.ClueSpot == clue && state.PhoneSpot == phone, "round positions");
                var changed = state;
                changed.PhoneSpot = safe;
                Check(!state.Equals(changed), "phone spot replication");
                changed = state;
                changed.SafeSpot = clue;
                Check(!state.Equals(changed), "safe spot replication");
                changed = state;
                changed.ClueSpot = safe;
                Check(!state.Equals(changed), "clue spot replication");
            }
            finally { UnityEngine.Random.state = saved; }
        }

        private static void Cell()
        {
            var seats = new Prisoners();
            for (int i = 0; i < Prisoners.Capacity; ++i)
                Check(seats.Admit((ulong)i) && seats.Index((ulong)i) == i, "player seats");
            Check(!seats.Admit(10) && !seats.Admit(0), "capacity and duplicates");
            seats.Remove(0);
            Check(seats.Admit(12) && seats.Index(12) == 0 && seats.Index(4) == 4, "replace host, stable slots");
            var order = new int[10];
            Check(ReturnSites.Pick(order, i => false) == -1, "no unsafe fallback");
            int visited = 0;
            for (int i = 0; i < 64; ++i)
            {
                int site = ReturnSites.Pick(order, n => n == 4 || n == 7);
                Check(site == 4 || site == 7, "only valid returns");
                visited |= 1 << site;
            }
            Check(visited == ((1 << 4) | (1 << 7)), "random returns");
        }

        private static void Evidence(RoundConfig c)
        {
            var state = RoundRules.Begin(-c.ScoutingSeconds, 1);
            var file = new Contribution { Owner = 17 };
            Check(CaseLedger.PhotoValue(float.NaN, false, c) == 0, "invalid distance");
            Check(CaseLedger.PhotoValue(c.CameraRange + 1, true, c) == 0, "photo range");
            int normal = CaseLedger.PhotoValue(1, false, c);
            int carry = CaseLedger.PhotoValue(c.CameraRange, true, c);
            Check(normal == 10 && carry == 25 && c.Goal == 400, "tariff");
            Check(!CaseLedger.Photograph(ref file, ref state, 1, normal, -1, c), "scouting");
            RoundRules.Step(ref state, c, 0);
            Check(state.Phase == RoundPhase.CaseBuilding, "scouting ends");
            Check(CaseLedger.Photograph(ref file, ref state, 1, carry, 0, c), "shot during carry");
            Check(!CaseLedger.Photograph(ref file, ref state, 2, normal, .1, c), "cooldown");
            Check(!CaseLedger.Photograph(ref file, ref state, 1, normal, 6, c) && file.Pocket == 25, "no replay or repricing");
            Check(CaseLedger.Photograph(ref file, ref state, 2, normal, 6, c), "new shot");
            int near = normal + carry;
            Check(file.Pocket == near && state.Total == near, "team credit at shutter");
            CaseLedger.Confiscate(ref file, ref state);
            Check(file.Pocket == 0 && state.Safe == near && state.Total == 0, "confiscation");
            Check(!CaseLedger.Open(ref file, ref state, 1234, 21, c), "wrong code");
            Check(!CaseLedger.Open(ref file, ref state, 409, 22, c), "lockout");
            Check(CaseLedger.Open(ref file, ref state, 409, 25, c), "leading zero");
            Check(file.Key == 1 && file.Pocket == c.Journal + near && state.Safe == 0, "recover case");
            CaseLedger.Open(ref file, ref state, 409, 30, c);
            Check(file.Pocket == c.Journal + near, "journal once");
            var duplicate = new Contribution { Owner = 42 };
            Check(CaseLedger.Open(ref duplicate, ref state, 409, 30, c) && duplicate.Key == 0,
                "no second key during cooldown");
            var lost = file;
            var alternate = state;
            CaseLedger.Confiscate(ref lost, ref alternate);
            Check(lost.Key == 0 && CaseLedger.Open(ref duplicate, ref alternate, 409, 34, c) &&
                duplicate.Key == 1, "key returns to safe when its carrier is caught");
            var second = new Contribution { Owner = 33 };
            int sequence = 0;
            double now = 40;
            while (state.Total < c.Goal)
            {
                Check(CaseLedger.Photograph(ref second, ref state, ++sequence, carry, now, c), "team shot");
                RoundRules.Step(ref state, c, now);
                now += c.PhotoCooldown;
            }
            Check(state.Phase == RoundPhase.CallReady && state.Total == file.Pocket + second.Pocket, "ready");
            Check(!CaseLedger.Photograph(ref second, ref state, ++sequence, carry, now, c), "case complete");
            CaseLedger.Confiscate(ref second, ref state);
            Check(!RoundRules.CallPolice(ref state, now, c, file.Owner), "no call after loss");
            RoundRules.Step(ref state, c, now);
            Check(state.Phase == RoundPhase.CaseBuilding && state.Total == file.Pocket, "recover case first");
            Check(CaseLedger.Open(ref file, ref state, 409, now, c), "return photos");
            RoundRules.Step(ref state, c, now);
            Check(state.Phase == RoundPhase.CallReady && state.Safe == 0, "ready again");
        }

        private static void Finish(RoundConfig c)
        {
            var state = RoundRules.Begin(0, 1);
            Check(!RoundRules.CallPolice(ref state, 5, c, 33), "no call while scouting");
            RoundRules.Step(ref state, c, 20);
            Check(!RoundRules.CallPolice(ref state, 20, c, 33), "no early call");
            state.Total = c.Goal;
            state.Safe = 10;
            state.KeyReady = 40;
            state.JournalTaken = 1;
            state.HunterScore = c.CaptureReward;
            RoundRules.Step(ref state, c, 30);
            var hunter = state.ForRole(true);
            var team = state.ForRole(false);
            Check(hunter.HunterScore == c.CaptureReward && hunter.Phase == RoundPhase.CaseBuilding &&
                hunter.Total == 0 && hunter.Safe == 0 && hunter.JournalTaken == 0 && hunter.KeyReady == 0 &&
                hunter.Pair == 0, "hunter cannot see case progress");
            Check(team.HunterScore == 0 && team.Total == c.Goal && team.Phase == RoundPhase.CallReady &&
                team.PhoneSpot == hunter.PhoneSpot, "team cannot see hunter progress");
            Check(RoundRules.CallPolice(ref state, 31, c, 33) && !RoundRules.CallPolice(ref state, 32, c, 17) &&
                state.Result == RoundResult.Arrest && state.Phase == RoundPhase.Results &&
                state.Finish == 31 && state.Caller == 33 && state.ForRole(true).Caller == 0, "one call ends round");
            var captives = new System.Collections.Generic.HashSet<ulong>();
            Check(!RoundRules.ScoreCapture(ref state, 90, c, captives, 0), "arrest terminal");
            state = RoundRules.Begin(0, 0);
            RoundRules.Step(ref state, c, 9999);
            Check(state.Result == RoundResult.None, "no timeout");
            RoundRules.CheckCage(ref state, 9999, 0, 0);
            RoundRules.CheckCage(ref state, 9999, 2, 1);
            Check(state.Result == RoundResult.None, "practice or rescuer still free");
            RoundRules.CheckCage(ref state, 9999, 2, 2);
            Check(state.Result == RoundResult.AllCaged && state.Phase == RoundPhase.Results, "last player seated");
            state = RoundRules.Begin(0, 0);
            c.BotCapturePenalty = 7;
            Check(RoundRules.ScoreCapture(ref state, 1, c, captives, 9, true) &&
                state.HunterScore == -7 && !RoundRules.ScoreCapture(ref state, 1, c, captives, 9, true),
                "no reward and only one penalty for a non-player");
            state = RoundRules.Begin(0, 0);
            for (int i = 1; i <= 25; ++i)
            {
                Check(RoundRules.ScoreCapture(ref state, 10000+i, c, captives, 0) && state.HunterScore == 10*i, "capture");
                Check(!RoundRules.ScoreCapture(ref state, 10000+i, c, captives, 0) && state.HunterScore == 10*i, "duplicate catch");
                captives.Remove(0);
                Check((state.Phase == RoundPhase.Results) == (i == 25), "hunter threshold");
            }
            Check(state.Result == RoundResult.HunterGoal && !RoundRules.ScoreCapture(ref state, 11000, c, captives, 0), "hunter terminal");
            state = RoundRules.Begin(11001, 0);
            Check(state.HunterScore == 0 && state.Total == 0 && state.Result == RoundResult.None, "new round");
        }
    }
}
