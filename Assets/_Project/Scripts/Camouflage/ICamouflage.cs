namespace Chameleon.Camouflage
{
    public enum CamoState { Normal, Morphing, Hidden }

    public interface ICamouflage
    {
        CamoState State { get; }
        float Calmness { get; }
        void TryMorphTo(MaskTarget target);
        void HoldEyes();
    }

    public interface ICalmnessSource { float Calmness { get; } }
}
