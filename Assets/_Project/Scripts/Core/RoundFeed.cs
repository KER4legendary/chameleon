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
        public bool Clinging, Colored, Exhausted;
        public float Stamina;
        public Color Pigment;
        public bool Breath, Eyes;
        public bool Hunter, Captive, Show, ShowScore, HasPhoto, Rematch;
        public float Ready;
        public string Objective, Context, Note, Pin, Notice, Scores, Caller;
        public Texture2D Photo;
        public Vector3 Marker;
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
