using UnityEngine;

namespace Chameleon.Camouflage
{
    [CreateAssetMenu(menuName = "Chameleon/Colour adaptation")]
    public sealed class ColorCamouflageConfig : ScriptableObject
    {
        [Range(0,1)] public float Still = .90f, Walk = .75f, Run = .50f;
        [Min(.05f)] public float Transition = .8f;
        [Range(5,10)] public int SamplesPerSecond = 7;
        [Min(.05f)] public float WallReach = .6f;
        [Range(0,1)] public float WallWeight = .72f, Average = .48f;
        [Min(0)] public float Hysteresis = .06f, StillThreshold = .05f;
        public Color Ground = new(.52f,.54f,.29f), Timber = new(.55f,.34f,.19f), Water = new(.25f,.54f,.58f);
        public float Strength(float speed, bool sprint) => speed <= StillThreshold ? Still : sprint ? Run : Walk;
    }
}
