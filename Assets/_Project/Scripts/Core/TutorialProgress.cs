using System.Collections.Generic;
using Chameleon.Camouflage;
using Chameleon.Players;

namespace Chameleon.Core
{
    internal enum TutorialStep
    {
        None, Move, Run, Jump, Color, Cling, Pose, Breath, Photo, Clue, Safe,
        CallPolice, Catch, Cage, Leave, Free
    }

    // A lesson belongs to one local host session. Credit successful actions in any order.
    internal sealed class TutorialProgress
    {
        // The stationary chameleon and the local hunter both have NGO owner 0.
        internal const ulong TargetId = LobbyState.Nobody - 1;
        private static readonly TutorialStep[] ChameleonSteps =
        {
            TutorialStep.Move, TutorialStep.Run, TutorialStep.Jump, TutorialStep.Color,
            TutorialStep.Cling, TutorialStep.Pose, TutorialStep.Breath,
            TutorialStep.Photo, TutorialStep.Clue, TutorialStep.Safe, TutorialStep.CallPolice
        };
        private static readonly TutorialStep[] HunterSteps =
        {
            TutorialStep.Move, TutorialStep.Run, TutorialStep.Jump,
            TutorialStep.Catch, TutorialStep.Cage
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

        internal static RoundState Begin(double now, int pair, RoundConfig config, int spotCount,
            int previousPhone = -1)
        {
            int phone = RoundRules.PickIndex(spotCount, previousPhone, config.TutorialSafeSpot, config.TutorialClueSpot);
            var state = RoundRules.Begin(now, pair, config.TutorialSafeSpot, config.TutorialClueSpot, phone);
            state.Phase = RoundPhase.CaseBuilding;
            return state;
        }

        // Keep the map, the avatar and the lesson. Only the evidence case starts over.
        internal bool ResumeAfterArrest(ref RoundState state, double now, RoundConfig config, int spotCount)
        {
            if (state.Phase != RoundPhase.Results || state.Result != RoundResult.Arrest) return false;
            LastArrest = now;
            Credit(TutorialStep.CallPolice);
            state = Begin(now, state.Pair, config, spotCount, state.PhoneSpot);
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

        internal void Disguise(CamoState mode, ClingPose pose, bool breath)
        {
            if (mode == CamoState.ColorCamouflage) Credit(TutorialStep.Color);
            if (mode == CamoState.Clinging)
            {
                Credit(TutorialStep.Cling);
                if (pose != ClingPose.Spread) Credit(TutorialStep.Pose);
            }
            if (breath) Credit(TutorialStep.Breath);
        }

        internal void Feedback(Response response)
        {
            switch (response)
            {
                case Response.Photo: Credit(TutorialStep.Photo); break;
                case Response.Open:
                case Response.KeyUnavailable: Credit(TutorialStep.Safe); break;
            }
        }

        internal TutorialStep Next(bool clinging, bool carrying, RoundPhase phase)
        {
            if (carrying) return TutorialStep.Cage;
            if (clinging) return _done.Contains(TutorialStep.Pose) ? TutorialStep.Leave : TutorialStep.Pose;
            if (!Hunter && phase == RoundPhase.CallReady) return TutorialStep.CallPolice;
            foreach (var step in _steps)
            {
                if (_done.Contains(step)) continue;
                if (step == TutorialStep.Pose) return TutorialStep.Cling;
                if (step == TutorialStep.CallPolice) return TutorialStep.Photo;
                return step;
            }
            return TutorialStep.Free;
        }
    }
}
