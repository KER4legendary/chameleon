namespace Chameleon.Camouflage
{
    public enum CamoState { Normal, ColorCamouflage, EnteringObject, ObjectHidden, ObjectPeeking, LeavingObject, Revealed,
        Morphing, Hidden, // Boot and Glade only
        Clinging, Detaching
    }

    public interface ICamouflage
    {
        CamoState State { get; }
        float Calmness { get; }
        void TryMorphTo(MaskTarget target);
        void HoldEyes();
    }

    public interface ICalmnessSource { float Calmness { get; } }
}
