using System;
using UnityEngine;

namespace Chameleon.Camouflage
{
    public enum PeekStyle { Rim, Foliage, Side, UnderCap, Low }

    [Serializable]
    public struct EyeSocket
    {
        public Vector3 Position, Direction;
        [Min(.01f)] public float Radius, Spacing, Extension;
        [UnityEngine.Range(10, 180)] public float Turn;
        [Min(.1f)] public float HeightLimit;
        public PeekStyle Style;
    }

    [Serializable]
    public sealed class PropRule
    {
        public string Name;
        public EyeSocket[] Sockets;
    }

    [CreateAssetMenu(menuName = "Chameleon/Prop book")]
    public sealed class PropBook : ScriptableObject
    {
        public PropRule[] Rules;
    }
}
