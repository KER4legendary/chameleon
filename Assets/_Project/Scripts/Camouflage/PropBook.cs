using System;
using UnityEngine;

namespace Chameleon.Camouflage
{
    public enum PropClass { Small, Medium, Large, Natural, Special }
    public enum Trick : byte { None, Wheel, Clang, Light, Scatter, Float, Hop, Squeak, Roll }
    public enum Tell : byte { None, Eyes, Tail, Lid, Feet, Bag, Toe, Blink, Bounce, Crate, Chair, Metal, Bush, Leaves, Straps, Tyre }

    [Serializable]
    public sealed class PropBalance
    {
        public string Name;
        [Min(.05f)] public float Speed = 1, Moving = 1, Resting = 1;
        [Min(.01f)] public float Minimum = .44f, Maximum = 1.8f;
        [Min(0)] public float Sway = 3, Volume = 1;
    }

    [Serializable]
    public sealed class PropRule
    {
        public string Name;
        public PropClass Category;
        public Tell Reaction;
        public Trick Ability;
        public string Hint;
        [Min(.05f)] public float Cooldown, Duration;
        [Min(0)] public float Power;
    }

    [CreateAssetMenu(menuName = "Chameleon/Prop book")]
    public sealed class PropBook : ScriptableObject
    {
        public PropBalance[] Classes;
        public PropRule[] Rules;
        [Min(.1f)] public float ReactionPeriod = 1.4f, ReactionSeconds = .45f, Hearing = 9;
        [Min(0)] public float StillThreshold = .07f, RollBrake = 9, SlopeGain = 3;
        [Min(.05f)] public float ExitSeconds = .17f;
        [UnityEngine.Range(.05f,1)] public float Control = .32f;
    }
}
