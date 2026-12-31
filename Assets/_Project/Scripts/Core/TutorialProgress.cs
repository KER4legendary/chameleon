using System.Collections.Generic;
using Chameleon.Camouflage;
using Chameleon.Players;

namespace Chameleon.Core
{
    internal enum TutorialStep
    {
        None, Move, Run, Jump, Color, Shelter, Peek, Pose, Breath, Fly, Photo, Clue, Safe,
        Deposit, Bait, Inspect, Catch, Cage, Leave, WaitForArrest, Free
    }

    // A lesson belongs to one local host session. Credit successful actions in any order.
    internal sealed class TutorialProgress
    {
        // The stationary chameleon and the local hunter both have NGO owner 0.
        internal const ulong TargetId = LobbyState.Nobody - 1;
        private static readonly TutorialStep[] ChameleonSteps =
        {
            TutorialStep.Move, TutorialStep.Run, TutorialStep.Jump, TutorialStep.Color,
            TutorialStep.Shelter, TutorialStep.Peek, TutorialStep.Pose, TutorialStep.Breath,
            TutorialStep.Fly, TutorialStep.Photo, TutorialStep.Clue, TutorialStep.Safe,
            TutorialStep.Deposit, TutorialStep.Bait
        };
        private static readonly TutorialStep[] HunterSteps =
        {
            TutorialStep.Move, TutorialStep.Run, TutorialStep.Jump,
            TutorialStep.Inspect, TutorialStep.Catch, TutorialStep.Cage
        };

        private readonly TutorialStep[] _steps;
        private readonly HashSet<TutorialStep> _done = new();
        private float _travel, _sprint;
        internal bool Hunter { get; }
        internal bool Hidden { get; set; }
        internal double LastArrest { get; private set; } = double.NegativeInfinity;
        internal int Completed => _done.Count;
        internal int Total => _steps.Length;

        internal TutorialProgress(bool hunter)
        {
            Hunter = hunter;
            _steps = hunter ? HunterSteps : ChameleonSteps;
        }

        internal static int CaseGoal(RoundConfig config) => config.Journal + config.Photo;

        internal static RoundState Begin(double now, int pair, RoundConfig config)
        {
            var state = RoundRules.Begin(now, pair, config, config.TutorialSafeSpot, config.TutorialClueSpot);
            state.Phase = RoundPhase.CaseBuilding;
            return state;
        }

        // Keep the map, the avatar and the lesson. Only the evidence case starts over.
        internal bool ResumeAfterArrest(ref RoundState state, double now, RoundConfig config)
        {
            if (state.Phase != RoundPhase.Results || state.Result != RoundResult.Arrest) return false;
            LastArrest = now;
            state = Begin(now, state.Pair, config);
            return true;
        }

        internal void Credit(TutorialStep step)
        {
            if (!_done.Contains(step) && System.Array.IndexOf(_steps, step) >= 0) _done.Add(step);
        }

        internal void Checklist(List<(TutorialStep Step, bool Done)> rows)
        {
            rows.Clear();
            foreach (var step in _steps) rows.Add((step, _done.Contains(step)));
        }

        internal void Move(LocomotionSnapshot motion, float dt, RoundConfig config)
        {
            if (motion.Vertical == VerticalPhase.Rising) Credit(TutorialStep.Jump);
            if (motion.PlanarSpeed <= 0 || dt <= 0) return;
            _travel += motion.PlanarSpeed * dt;
            if (motion.IsRunning) _sprint += motion.PlanarSpeed * dt;
            if (_travel >= config.TutorialWalkMeters) Credit(TutorialStep.Move);
            if (_sprint >= config.TutorialRunMeters) Credit(TutorialStep.Run);
        }

        internal void Disguise(DisguiseCharge charge, bool breath)
        {
            if (charge.Mode == CamoState.ColorCamouflage) Credit(TutorialStep.Color);
            if (charge.Mode == CamoState.ObjectHidden || charge.Mode == CamoState.ObjectPeeking)
            {
                Credit(TutorialStep.Shelter);
                if (charge.Mode == CamoState.ObjectPeeking) Credit(TutorialStep.Peek);
                if (charge.Posture != 0) Credit(TutorialStep.Pose);
            }
            if (breath) Credit(TutorialStep.Breath);
            if (charge.Gained > 0) Credit(TutorialStep.Fly);
        }

        internal void Feedback(Response response)
        {
            switch (response)
            {
                case Response.Photo: Credit(TutorialStep.Photo); break;
                case Response.Open:
                case Response.KeyUnavailable: Credit(TutorialStep.Safe); break;
                case Response.Submitted: Credit(TutorialStep.Deposit); break;
                case Response.Bait: Credit(TutorialStep.Bait); break;
            }
        }

        // Prioritize actions the player can actually perform in the current pose.
        internal TutorialStep Next(bool sheltered, bool empty, bool carrying, RoundPhase phase, bool baitActive)
        {
            if (carrying) return TutorialStep.Cage;
            if (sheltered)
            {
                if (!_done.Contains(TutorialStep.Peek)) return TutorialStep.Peek;
                if (!_done.Contains(TutorialStep.Pose)) return TutorialStep.Pose;
                if (!_done.Contains(TutorialStep.Breath)) return TutorialStep.Breath;
                return TutorialStep.Leave;
            }
            if (phase == RoundPhase.Finale)
                return baitActive ? TutorialStep.WaitForArrest : TutorialStep.Bait;
            foreach (var step in _steps)
            {
                if (_done.Contains(step)) continue;
                if (step == TutorialStep.Shelter || step == TutorialStep.Peek || step == TutorialStep.Pose)
                    return empty ? TutorialStep.Fly : TutorialStep.Shelter;
                // A player can deliver the first photo before collecting the journal.
                if (step == TutorialStep.Bait) return TutorialStep.Deposit;
                return step;
            }
            return TutorialStep.Free;
        }
    }
}
