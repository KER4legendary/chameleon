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
            try
            {
                var lesson = new TutorialProgress(false);
                Travel(lesson, config);
                Disguise(lesson);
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
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        private static TutorialStep Next(TutorialProgress lesson, bool clinging = false,
            bool carrying = false) => lesson.Next(clinging, carrying, RoundPhase.CaseBuilding);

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
            Check(view.Checklist.Count == lesson.Total && lesson.Total == (hunter ? 5 : 11), "checklist size");
            Check(lesson.Completed == 1 && Next(lesson) == TutorialStep.Move, "early jump, no extra credit");
            var unique = new HashSet<TutorialStep>();
            foreach (var (step, done) in view.Checklist)
            {
                var (key, title, _) = TutorialHud.Instruction(view, step);
                Check(unique.Add(step) && !string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(title) &&
                    done == (step == TutorialStep.Jump), $"checklist row {step}");
            }
            Check(unique.Contains(hunter ? TutorialStep.Cage : TutorialStep.CallPolice), "final task");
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

        private static void Disguise(TutorialProgress lesson)
        {
            Check(Next(lesson) == TutorialStep.Color, "color first");
            lesson.Disguise(CamoState.ColorCamouflage, ClingPose.Spread, false);
            Check(Next(lesson) == TutorialStep.Cling, "find a surface");
            lesson.Disguise(CamoState.Clinging, ClingPose.Spread, false);
            Check(Next(lesson, true) == TutorialStep.Pose, "cycle pose while attached");
            Check(Next(lesson) == TutorialStep.Cling, "attach again if detached too early");
            lesson.Disguise(CamoState.Clinging, ClingPose.Reach, false);
            Check(Next(lesson, true) == TutorialStep.Leave, "leave before exploring");
            Check(Next(lesson) == TutorialStep.Breath, "hold breath");
            lesson.Disguise(CamoState.Normal, ClingPose.Spread, true);
            Check(Next(lesson) == TutorialStep.Photo, "free to take a photo");
        }

        private static void Evidence(TutorialProgress lesson, RoundConfig config)
        {
            const int spots = 4;
            var state = TutorialProgress.Begin(0, 1, config, spots);
            var file = new Contribution();
            int goal = TutorialProgress.CaseGoal(config);
            Check(state.Phase == RoundPhase.CaseBuilding && state.SafeSpot != state.ClueSpot &&
                state.PhoneSpot != state.SafeSpot && state.PhoneSpot != state.ClueSpot, "distinct destinations");
            int phone = state.PhoneSpot;
            lesson.Feedback(Response.Miss);
            Check(Next(lesson) == TutorialStep.Photo, "no credit on miss");
            Check(CaseLedger.Photograph(ref file, ref state, 1, config.Photo, 1, config), "photo");
            lesson.Feedback(Response.Photo);
            RoundRules.Step(ref state, config, 1, goal);
            Check(!RoundRules.CallPolice(ref state, 1, config, 0, goal), "no early call");
            Check(Next(lesson) == TutorialStep.Clue, "still need clue");
            lesson.Credit(TutorialStep.Clue);
            lesson.Feedback(Response.WrongCode);
            Check(Next(lesson) == TutorialStep.Safe, "no credit on wrong code");
            Check(CaseLedger.Open(ref file, ref state, 409, 2, config), "open the safe");
            lesson.Feedback(Response.Open);
            RoundRules.Step(ref state, config, 2, goal);
            Check(state.Phase == RoundPhase.CallReady && state.Total == goal &&
                lesson.Next(false, false, state.Phase) == TutorialStep.CallPolice, "short case without scouting wait");
            Check(!RoundRules.CallPolice(ref state, 3, config, 0), "match still requires full case");
            Check(RoundRules.CallPolice(ref state, 3, config, 0, goal), "call the police");
            Check(lesson.ResumeAfterArrest(ref state, 3, config, spots) && state.Phase == RoundPhase.CaseBuilding &&
                state.Total == 0 && state.JournalTaken == 0 && state.Result == RoundResult.None &&
                state.PhoneSpot != phone, "stay on map with a new phone location");
            Check(Next(lesson) == TutorialStep.Free && lesson.Completed == lesson.Total, "free practice");
            Check(config.Goal == 400 && RoundRules.Begin(0, 0).Phase == RoundPhase.Scouting, "normal rules unchanged");
        }

        private static void Hunter(RoundConfig config)
        {
            var lesson = new TutorialProgress(true) { Hidden = true };
            Travel(lesson, config);
            lesson.Credit(TutorialStep.Color);
            Check(Next(lesson) == TutorialStep.Catch && lesson.Completed == 3, "no chameleon tasks");
            var seats = new Prisoners();
            Check(seats.Admit(TutorialProgress.TargetId) && seats.Index(0) == -1 &&
                seats.Index(TutorialProgress.TargetId) == 0, "target is distinct from host and empty seats");
            lesson.Credit(TutorialStep.Catch);
            Check(Next(lesson, carrying: true) == TutorialStep.Cage, "carry the target to the cage");
            lesson.Credit(TutorialStep.Cage);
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
            else if (actors.Hunter.NetworkObject.IsPlayerObject || actors.Hunter.Movement.LocalInput != null)
                throw new InvalidOperationException("Проверьте неподвижную мишень для фото.");
            Debug.Log($"[Camp] Обучение, выполнено {lesson.Completed} из {lesson.Total}.");
        }
    }
}
