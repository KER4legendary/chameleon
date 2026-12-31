using System;
using System.Collections.Generic;
using Chameleon.Cage;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Evidence;
using Chameleon.Players;
using Chameleon.UI;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class TutorialChecks
    {
        private static int _count;

        private static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Tutorial check failed: " + label);
            ++_count;
        }

        [MenuItem("Chameleon/Camp/Check tutorial")]
        internal static void Validate()
        {
            _count = 0;
            var config = ScriptableObject.CreateInstance<RoundConfig>();
            var mask = ScriptableObject.CreateInstance<CamouflageConfig>();
            try
            {
                var lesson = new TutorialProgress(false);
                Travel(lesson, config);
                Disguise(lesson, mask);
                Evidence(lesson, config);
                Hunter(config);
                Checklist(false);
                Checklist(true);
                foreach (TutorialStep step in Enum.GetValues(typeof(TutorialStep)))
                {
                    if (step == TutorialStep.None) continue;
                    var view = new RoundView { Tutorial = new TutorialView { Step = step } };
                    var text = TutorialHud.Instruction(view);
                    Check(!string.IsNullOrEmpty(text.Title) && !string.IsNullOrEmpty(text.Detail), step.ToString());
                }
                Debug.Log($"[Camp] {_count} tutorial checks passed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mask);
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private static TutorialStep Next(TutorialProgress lesson, bool sheltered = false, bool empty = false,
            bool carrying = false) => lesson.Next(sheltered, empty, carrying, RoundPhase.CaseBuilding, false);

        private static void Checklist(bool hunter)
        {
            var lesson = new TutorialProgress(hunter);
            var view = new RoundView { Hunter = hunter, Pin = "––––" };
            lesson.Credit(TutorialStep.Jump);
            lesson.Credit(TutorialStep.Jump);
            lesson.Credit(TutorialStep.Leave);
            lesson.Credit(TutorialStep.Free);
            lesson.Checklist(view.Checklist);
            lesson.Checklist(view.Checklist);
            Check(view.Checklist.Count == lesson.Total && lesson.Total == (hunter ? 6 : 14), "checklist size");
            Check(lesson.Completed == 1 && Next(lesson) == TutorialStep.Move, "early jump, no extra credit");
            var unique = new HashSet<TutorialStep>();
            foreach (var (step, done) in view.Checklist)
            {
                var (key, title, _) = TutorialHud.Instruction(view, step);
                Check(unique.Add(step) && !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(title) &&
                    done == (step == TutorialStep.Jump), $"checklist row {step}");
            }
            Check(unique.Contains(hunter ? TutorialStep.Cage : TutorialStep.Bait), "final task");
        }

        private static void Travel(TutorialProgress lesson, RoundConfig config)
        {
            lesson.Move(new LocomotionSnapshot { IsRunning = true, Vertical = VerticalPhase.Falling }, 10, config);
            Check(Next(lesson) == TutorialStep.Move && lesson.Completed == 0, "wall, falling");
            var motion = new LocomotionSnapshot { PlanarSpeed = config.TutorialWalkMeters };
            lesson.Move(motion, 1, config);
            Check(Next(lesson) == TutorialStep.Run, "walk distance");
            motion.IsRunning = true;
            motion.PlanarSpeed = config.TutorialRunMeters;
            lesson.Move(motion, 1, config);
            Check(Next(lesson) == TutorialStep.Jump, "run distance");
            motion.Vertical = VerticalPhase.Rising;
            lesson.Move(motion, .01f, config);
            lesson.Move(motion, .01f, config);
            Check(lesson.Completed == 3, "one jump");
        }

        private static void Disguise(TutorialProgress lesson, CamouflageConfig config)
        {
            Check(Next(lesson) == TutorialStep.Color, "color first");
            var charge = DisguiseCharge.Full(config.CapacitySeconds);
            charge.Mode = CamoState.ColorCamouflage;
            lesson.Disguise(charge, false);
            Check(Next(lesson) == TutorialStep.Shelter && charge.Begin(1, 0), "enter");
            charge.Mode = CamoState.ObjectHidden;
            lesson.Disguise(charge, false);
            Check(Next(lesson, true) == TutorialStep.Peek, "peek from a real shelter");
            Check(Next(lesson, empty: true) == TutorialStep.Fly && Next(lesson) == TutorialStep.Shelter,
                "recharge and re-enter if the visit expired");
            Check(charge.Look(true, 1, config), "eyes accepted");
            lesson.Disguise(charge, true);
            Check(Next(lesson, true) == TutorialStep.Pose, "breath credited early");
            Check(charge.Cycle(2, config), "pose accepted");
            lesson.Disguise(charge, false);
            Check(Next(lesson, true) == TutorialStep.Leave, "leave before looking for a fly");
            charge.Stop(3, true);
            Check(Next(lesson) == TutorialStep.Fly && charge.Eat(4, config.SecondsPerFly, config.CapacitySeconds), "fly");
            lesson.Disguise(charge, false);
            Check(Next(lesson) == TutorialStep.Photo, "recover charge");
        }

        private static void Evidence(TutorialProgress lesson, RoundConfig config)
        {
            var state = TutorialProgress.Begin(0, 1, config);
            var file = new Contribution();
            int goal = TutorialProgress.CaseGoal(config);
            Check(state.Phase == RoundPhase.CaseBuilding && state.SafeSpot != state.ClueSpot, "no scouting wait");
            lesson.Feedback(Response.Miss);
            Check(Next(lesson) == TutorialStep.Photo, "no credit on miss");
            Check(CaseLedger.Photograph(ref file, 1, config.Photo, 1, config), "photo");
            lesson.Feedback(Response.Photo);
            Check(CaseLedger.Submit(ref file, ref state, goal) && state.Phase == RoundPhase.CaseBuilding, "early deposit");
            lesson.Feedback(Response.Submitted);
            Check(Next(lesson) == TutorialStep.Clue, "still need clue");
            lesson.Credit(TutorialStep.Clue);
            lesson.Feedback(Response.WrongCode);
            Check(Next(lesson) == TutorialStep.Safe, "no credit on wrong code");
            Check(CaseLedger.Open(ref file, ref state, 409, 2, config), "open the safe");
            lesson.Feedback(Response.Open);
            Check(Next(lesson) == TutorialStep.Deposit, "return with journal");
            Check(CaseLedger.Submit(ref file, ref state, goal) && state.Phase == RoundPhase.Finale, "short case");
            Check(lesson.Next(false, false, false, state.Phase, false) == TutorialStep.Bait, "lure objective");
            Check(RoundRules.Lure(ref state, 5, config), "place bait");
            lesson.Feedback(Response.Bait);
            Check(lesson.Next(false, false, false, state.Phase, true) == TutorialStep.WaitForArrest, "wait for arrest");
            RoundRules.Step(ref state, config, 5, true, false);
            RoundRules.Step(ref state, config, 5 + config.ArrestSeconds, true, false);
            Check(lesson.ResumeAfterArrest(ref state, 12, config) && state.Phase == RoundPhase.CaseBuilding &&
                state.Total == 0 && state.JournalTaken == 0 && state.Result == RoundResult.None, "stay on map");
            Check(Next(lesson) == TutorialStep.Free && lesson.Completed == lesson.Total, "free practice");
            Check(config.Goal == 400 && RoundRules.Begin(0, 0, config).Phase == RoundPhase.Scouting, "normal rules unchanged");
        }

        private static void Hunter(RoundConfig config)
        {
            var lesson = new TutorialProgress(true) { Hidden = true };
            Travel(lesson, config);
            lesson.Credit(TutorialStep.Color);
            Check(Next(lesson) == TutorialStep.Inspect && lesson.Completed == 3, "no chameleon tasks");
            var seats = new Prisoners();
            Check(seats.Admit(TutorialProgress.TargetId) && seats.Index(0) == -1 &&
                seats.Index(TutorialProgress.TargetId) == 0, "target is distinct from host and empty seats");
            lesson.Credit(TutorialStep.Catch);
            Check(Next(lesson, carrying: true) == TutorialStep.Cage, "carrying takes priority over inspection");
            lesson.Credit(TutorialStep.Cage);
            Check(Next(lesson) == TutorialStep.Inspect, "resume skipped task");
            lesson.Credit(TutorialStep.Inspect);
            Check(Next(lesson) == TutorialStep.Free && lesson.Completed == lesson.Total, "hunter free practice");
            seats.Remove(TutorialProgress.TargetId);
            Check(seats.Admit(TutorialProgress.TargetId) && Next(lesson, carrying: true) == TutorialStep.Cage &&
                lesson.Completed == lesson.Total, "practice catch and cage again");
            var restart = new TutorialProgress(false);
            Check(restart.Completed == 0 && !restart.Hidden && !restart.Hunter && Next(restart) == TutorialStep.Move,
                "fresh lesson");
        }

        internal static void ValidateLive(ChameleonController player)
        {
            var match = player.Capture.Match;
            var lesson = match.Tutorial;
            if (lesson == null) return;
            var actors = match.Actors;
            if (!match.IsHost || match.Multiplayer || match.NetworkManager.ConnectedClientsIds.Count != 1 ||
                match.Ended || match.State.Phase == RoundPhase.Lobby || player.LocalInput == null ||
                lesson.Hunter != (player.Hunter != null) || !actors.Hunter || actors.Players.Count != 1 ||
                match.CaseGoal != TutorialProgress.CaseGoal(match.Config) ||
                match.State.SafeSpot != match.Config.TutorialSafeSpot || match.State.ClueSpot != match.Config.TutorialClueSpot)
                throw new InvalidOperationException("Проверьте локальный запуск обучения, роль и позиции улик.");
            if (lesson.Hunter)
            {
                const ulong id = TutorialProgress.TargetId;
                if (!actors.Players.TryGetValue(id, out var target) || !target || !target.IsSpawned ||
                    target.NetworkObject.IsPlayerObject || target.Movement.LocalInput != null ||
                    (target.State == PlayerCaptureState.Caught) != (player.Hunter.CarriedClientId == id) ||
                    (target.State == PlayerCaptureState.Caged) != (actors.Cell.Slot(id) >= 0))
                    throw new InvalidOperationException("Проверьте учебную мишень, переноску и клетку.");
            }
            else if (actors.Hunter.NetworkObject.IsPlayerObject || actors.Hunter.Movement.LocalInput != null ||
                !match.Inside(actors.Hunter.transform.position))
                throw new InvalidOperationException("Мишень для фото должна стоять в зоне ареста.");
            Debug.Log($"[Camp] Обучение, выполнено {lesson.Completed} из {lesson.Total}.");
        }
    }
}
