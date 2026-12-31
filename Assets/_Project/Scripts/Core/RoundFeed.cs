using System;
using System.Collections.Generic;
using UnityEngine;
using Chameleon.Evidence;

namespace Chameleon.Core
{
    internal struct TutorialView
    {
        public TutorialStep Step;
        public int Completed, Total, MatchGoal;
        public bool Hidden, TargetInCage;
        public string Target, Clue;
        public float Reach, FlySeconds;
    }

    // Presentation data only. HUD components have no access to the match or its actors.
    public sealed class RoundView
    {
        internal TutorialView Tutorial;
        internal readonly List<(TutorialStep Step, bool Done)> Checklist = new();
        public RoundState Round;
        public Contribution Local;
        public int Goal, HunterGoal, Players, PhotoValue, Potential;
        public float Aperture = 1;
        public float MaskSeconds, MaskLimit, MealGain, FlyMeters;
        public Vector3 FlyScreen;
        public string Mask, FlySide, Shelter, AimName;
        public bool Disguised, Colored, Exhausted;
        public float Stamina;
        public Color Pigment;
        public bool Breath, Eyes;
        public bool Hunter, Captive, Show, ShowScore, Suspicious, HasPhoto, Rematch;
        public float Arrest, Ready, MailWarning;
        public string Objective, Context, Note, Pin, Notice, Winner;
        public readonly List<(string Name, int Points, bool Local)> Scores = new();
        public Texture2D Photo;
        public Vector3 Marker, Suspect;
        public float Distance;
    }

    [CreateAssetMenu(menuName = "Chameleon/Round Feed")]
    public sealed class RoundFeed : ScriptableObject
    {
        public event Action<RoundView> Updated;
        public event Action Closed;
        internal void Publish(RoundView view) => Updated?.Invoke(view);
        internal void Clear() => Closed?.Invoke();
    }
}
