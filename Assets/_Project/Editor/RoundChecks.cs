using System;
using Chameleon.Core;
using Chameleon.Cage;
using Chameleon.Evidence;
using Chameleon.Minigames;
using Chameleon.Minigames.SpaceWar;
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
            var boss = ScriptableObject.CreateInstance<BossConfig>();
            try
            {
                Placement(config);
                Cell();
                Evidence(config);
                Finish(config);
                TrialChecks.Validate(boss, Check);
                Flight(boss);
                Debug.Log($"[Camp] {_count} round rule checks passed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
                UnityEngine.Object.DestroyImmediate(boss);
            }
        }

        private static void Placement(RoundConfig c)
        {
            var saved = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(17);
                int safe = -1, clue = -1;
                for (int i = 0; i < 32; ++i)
                {
                    int nextSafe = RoundRules.PickIndex(3, safe);
                    int nextClue = RoundRules.PickIndex(3, clue, nextSafe);
                    Check(nextSafe >= 0 && nextSafe < 3 && nextSafe != safe &&
                        nextClue >= 0 && nextClue < 3 && nextClue != clue && nextSafe != nextClue,
                        "separate spots without repeats");
                    safe = nextSafe;
                    clue = nextClue;
                }
                var state = RoundRules.Begin(0, 1, c, safe, clue);
                Check(state.SafeSpot == safe && state.ClueSpot == clue, "round positions");
                var changed = state;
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
            Check(Prisoners.Humans == GameFrame.Slots, "input slots");
            Check(seats.Admit(1UL << 63, true) && seats.Index(1UL << 63) == Prisoners.Humans && seats.Index(0) == -1, "bot and host are distinct");
            seats.Remove(1UL << 63);
            for (int i = 0; i < Prisoners.Bots; ++i)
                Check(seats.Admit((ulong)i + 100, true) && seats.At(Prisoners.Humans + i) == (ulong)i + 100, "bot seats");
            Check(!seats.Admit(200, true), "player seats reserved");
            for (int i = 0; i < Prisoners.Humans; ++i)
                Check(seats.Admit((ulong)i, false) && seats.Index((ulong)i) == i, "player seats");
            Check(!seats.Admit(10, false) && !seats.Admit(0, false), "capacity and duplicates");
            seats.Remove(0);
            Check(seats.Admit(12, false) && seats.Index(12) == 0 && seats.Index(4) == 4, "replace host, stable slots");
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
            var state = RoundRules.Begin(0, 1, c);
            var file = new Contribution { Owner = 17 };
            Check(CaseLedger.PhotoValue(float.NaN, false, c) == 0, "invalid distance");
            Check(CaseLedger.PhotoValue(c.CameraRange + 1, true, c) == 0, "photo range");
            int normal = CaseLedger.PhotoValue(1, false, c);
            int carry = CaseLedger.PhotoValue(c.CameraRange, true, c);
            Check(normal == 10 && carry == 25 && c.Goal == 400, "tariff");
            Check(CaseLedger.Photograph(ref file, 1, carry, 0, c), "shot during carry");
            Check(!CaseLedger.Photograph(ref file, 2, normal, .1, c), "cooldown");
            Check(!CaseLedger.Photograph(ref file, 1, normal, 6, c) && file.Pocket == 25, "no replay or repricing");
            Check(CaseLedger.Photograph(ref file, 2, normal, 6, c), "new shot");
            file.Recorder = RecorderState.Listening;
            file.MicStart = -1;
            CaseLedger.Listen(ref file, true, 6, c);
            CaseLedger.Listen(ref file, false, 8, c);
            Check(!CaseLedger.Listen(ref file, true, 11, c) && CaseLedger.Listen(ref file, true, 15, c), "continuous recording");
            Check(CaseLedger.Pack(ref file, 16, c) == c.Recording && CaseLedger.Pack(ref file, 17, c) == 0, "one recording");
            var pending = new Contribution { Recorder = RecorderState.Ready };
            var bag = state;
            Check(CaseLedger.Confiscate(ref pending, ref bag, 17, c) == c.Recording &&
                CaseLedger.Confiscate(ref pending, ref bag, 17, c) == 0 && bag.Safe == c.Recording, "uncollected recording seized once");
            int near = 35 + c.Recording;
            Check(!CaseLedger.Submit(ref file, ref state, c.Goal), "cannot submit before scouting ends");
            RoundRules.Step(ref state, c, 20, false, false);
            Check(state.Phase == RoundPhase.CaseBuilding, "scouting ends");
            CaseLedger.Confiscate(ref file, ref state, 20, c);
            Check(file.Pocket == 0 && state.Safe == near, "confiscation");
            Check(!CaseLedger.Open(ref file, ref state, 1234, 21, c), "wrong code");
            Check(!CaseLedger.Open(ref file, ref state, 409, 22, c), "lockout");
            Check(CaseLedger.Open(ref file, ref state, 409, 25, c), "leading zero");
            Check(file.Key == 1 && file.Pocket == c.Journal + near && state.Safe == 0, "recover case");
            CaseLedger.Open(ref file, ref state, 409, 30, c);
            Check(file.Pocket == c.Journal + near, "journal once");
            Check(CaseLedger.Submit(ref file, ref state, c.Goal), "submit");
            Check(!CaseLedger.Submit(ref file, ref state, c.Goal), "no duplicate");
            Check(file.Delivered == state.Total && file.Pocket == 0, "personal score");
            var second = new Contribution { Owner = 33, Pocket = c.Goal - state.Total };
            CaseLedger.Submit(ref second, ref state, c.Goal);
            Check(state.Phase == RoundPhase.Finale && state.WinnerId == 33, "golden fly");
            CaseLedger.Confiscate(ref second, ref state, 31, c);
            Check(state.Total == c.Goal && state.Safe == 0, "delivered evidence survives");
        }

        private static void Finish(RoundConfig c)
        {
            var state = RoundRules.Begin(0, 0, c);
            Check(!RoundRules.Lure(ref state, 5, c), "no early bait");
            RoundRules.Step(ref state, c, 10, false, true);
            Check(RoundRules.Guarded(state, 10+c.MailboxGrace, c), "mailbox");
            RoundRules.Step(ref state, c, 20, false, false);
            Check(!RoundRules.Guarded(state, 20, c), "leaving mailbox");
            state.Phase = RoundPhase.Finale;
            Check(RoundRules.Lure(ref state, 24, c) && !RoundRules.Lure(ref state, 25, c), "one bait");
            RoundRules.Step(ref state, c, 26, true, false);
            RoundRules.Step(ref state, c, 28, false, false);
            Check(state.HoldStart < 0 && state.Result == RoundResult.None, "exit resets arrest");
            RoundRules.Step(ref state, c, 30, true, false);
            RoundRules.Step(ref state, c, 30+c.ArrestSeconds, true, false);
            Check(state.Result == RoundResult.Arrest && state.Phase == RoundPhase.Results, "arrest");
            var captives = new System.Collections.Generic.HashSet<ulong>();
            Check(!RoundRules.ScoreCapture(ref state, 90, c, captives, 0), "arrest terminal");
            state = RoundRules.Begin(0, 0, c);
            RoundRules.Step(ref state, c, 9999, false, false);
            Check(state.Result == RoundResult.None, "no timeout");
            for (int i = 1; i <= 25; ++i)
            {
                Check(RoundRules.ScoreCapture(ref state, 10000+i, c, captives, 0) && state.HunterScore == 10*i, "capture");
                Check(!RoundRules.ScoreCapture(ref state, 10000+i, c, captives, 0) && state.HunterScore == 10*i, "duplicate catch");
                captives.Remove(0);
                Check((state.Phase == RoundPhase.Results) == (i == 25), "hunter threshold");
            }
            Check(state.Result == RoundResult.HunterGoal && !RoundRules.ScoreCapture(ref state, 11000, c, captives, 0), "hunter terminal");
            state = RoundRules.Begin(11001, 0, c);
            Check(state.HunterScore == 0 && state.Total == 0 && state.Result == RoundResult.None, "new round");
        }

        private static void Flight(BossConfig c)
        {
            int wins = 0, losses = 0;
            using (var game = new SpaceSession())
            {
                game.Start(c, () => ++wins, () => ++losses);
                game.SetCrew(1);
                game.Input(0, 1, 1, false);
                game.Step();
                Check(game.Frame.A.X > .5f && game.Frame.A.Y > .8f, "pilot moves");
                game.SetCrew(5);
                Check(game.Frame.MaxHealth == c.Health + c.ExtraHealth && game.Frame.Joined(2), "co-op");
                game.SetCrew(4);
                Check(game.Frame.C.Health > 0 && game.Frame.A.Health == 0, "stable seats");
                game.SetCrew(0);
                game.Step();
                Check(wins == 0 && losses == 0, "empty crew");
                c.OrbitSpan = 0;
                c.PilotHealth = 1;
                c.Recovery = .1f;
                c.Warning = .2f;
                game.Start(c, () => ++wins, () => ++losses);
                game.SetCrew(1);
                for (int i = 0; i < c.TickRate * 2; ++i) game.Step();
                Check(losses == 1 && game.Frame.Retry > 0, "loss and delay");
                for (int i = 0; i < c.TickRate * 5 && game.Frame.Attempt == 1; ++i) game.Step();
                Check(game.Frame.Attempt == 2 && game.Frame.A.Health > 0, "retry without disconnect");
                c.PilotHealth = 5;
                c.Health = 2;
                game.Start(c, () => ++wins, () => ++losses);
                game.SetCrew(1);
                for (int i = 0; i < c.TickRate / 4; ++i) game.Step();
                Check(game.Frame.A.Health < c.PilotHealth, "beam damage");
                game.ApplyFoodBoost(50);
                Check(game.Frame.A.Health == c.PilotHealth, "food cap");
                game.Input(0, 0, 0, true);
                for (int i = 0; i < c.TickRate * 2; ++i) game.Step();
                Check(wins == 1 && game.Frame.Health == 0, "victory once");
            }
        }
    }
}
