using System;
using UnityEngine;
using Chameleon.Evidence;

namespace Chameleon.Core
{
    // Presentation data only. HUD components have no access to the match or its actors.
    public sealed class RoundView
    {
        public RoundState Round;
        public Contribution Local;
        public int Goal, Players, PhotoValue, Potential;
        public float MaskSeconds, MaskLimit, MealGain, FlyMeters;
        public Vector3 FlyScreen;
        public string Mask, FlySide;
        public bool Disguised, FlyReady;
        public bool Breath, Eyes;
        public bool Hunter, Show, ShowScore, Suspicious, HasPhoto, Rematch;
        public float Seconds, Arrest, Ready, MailWarning;
        public string Objective, Context, Note, Pin, Notice, Scores, Winner;
        public Texture2D Photo;
        public Vector3 Marker, Suspect, ActionScreen;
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
