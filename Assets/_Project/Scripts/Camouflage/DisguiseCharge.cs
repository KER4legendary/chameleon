using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // One server snapshot. Looking, changing colour and repeated requests cannot move the deadline.
    public struct DisguiseCharge : INetworkSerializeByMemcpy
    {
        public ulong Target;
        public uint Version;
        public CamoState Mode;
        public double StartedAt, LastMeal, ChangedAt, ClosedAt;
        public float Saved, Gained, Opening;
        public Vector3 Entry, Exit, Contact;
        public bool RestoreColor;
        public Observation View;
        public Color32 Pigment;
        public Vector3 LocalContact, LocalNormal;
        public float BodyScale;
        public byte Posture, PreviousPosture;
        public double PoseAt;

        // Pose changes never touch the visit deadline or the interpolation clock of the lids.
        public bool Cycle(double now, CamouflageConfig config)
        {
            if ((Mode != CamoState.ObjectHidden && Mode != CamoState.ObjectPeeking) ||
                Remaining(now) <= 0 || now < PoseAt + config.PoseSeconds) return false;
            PreviousPosture = Posture;
            Posture = (byte)((Posture + 1) % 3);
            PoseAt = now;
            return true;
        }

        public float Lean(double now, CamouflageConfig config)
        {
            float Side(byte p) => p == 1 ? -1 : p == 2 ? 1 : 0;
            return Mathf.SmoothStep(Side(PreviousPosture), Side(Posture), (float)(now - PoseAt) / config.PoseSeconds);
        }

        public static DisguiseCharge Full(float seconds) => new DisguiseCharge { Saved = Mathf.Max(0, seconds) };

        public float Remaining(double now) => Target == 0 || Mode == CamoState.LeavingObject ? Saved :
            Mathf.Max(0, Saved - Mathf.Max(0, (float)(now - StartedAt)));

        public bool Begin(ulong target, double now)
        {
            if (target == 0 || Target != 0 || Saved <= 0 ||
                (Mode != CamoState.Normal && Mode != CamoState.ColorCamouflage)) return false;
            Posture = PreviousPosture = 0;
            PoseAt = double.NegativeInfinity;
            RestoreColor = Mode == CamoState.ColorCamouflage;
            Target = target;
            StartedAt = ChangedAt = now;
            Mode = CamoState.EnteringObject;
            Opening = 0;
            return true;
        }

        public float Body(double now, CamouflageConfig config)
        {
            if (Mode == CamoState.EnteringObject)
                return 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01((float)(now - StartedAt) / config.EnterSeconds));
            if (Mode != CamoState.LeavingObject) return Target == 0 ? 1 : 0;
            // Reverse an interrupted entrance at its current scale. On a full exit let the eyes retract first.
            float from = 1 - Mathf.Clamp01((float)(ChangedAt - StartedAt) / config.EnterSeconds);
            float delay = Opening * Mathf.Min(config.CloseSeconds, config.ExitSeconds * .5f);
            float t = Mathf.Clamp01(((float)(now - ChangedAt) - delay) / (config.ExitSeconds - delay));
            return Mathf.SmoothStep(0, 1, from + (1 - from) * t);
        }

        public float Eyes(double now, CamouflageConfig config)
        {
            if (Target == 0) return 0;
            float elapsed = Mathf.Max(0, (float)(now - ChangedAt));
            return Mode == CamoState.ObjectPeeking
                ? Mathf.Clamp01(Opening + elapsed / config.OpenSeconds)
                : Mathf.Clamp01(Opening - elapsed / config.CloseSeconds);
        }

        public bool Look(bool open, double now, CamouflageConfig config)
        {
            if (open ? Mode != CamoState.ObjectHidden || now < ClosedAt + config.ReopenDelay || Remaining(now) <= 0
                     : Mode != CamoState.ObjectPeeking) return false;
            Opening = Eyes(now, config);
            ChangedAt = now;
            Mode = open ? CamoState.ObjectPeeking : CamoState.ObjectHidden;
            if (!open) ClosedAt = now;
            return true;
        }

        public bool Leave(double now, CamouflageConfig config)
        {
            if (Target == 0 || Mode == CamoState.LeavingObject) return false;
            Look(false, now, config);
            Opening = Eyes(now, config);
            ChangedAt = now;
            Saved = Remaining(now);
            Mode = CamoState.LeavingObject;
            return true;
        }

        public void Stop(double now, bool voluntary = false)
        {
            Saved = Remaining(now);
            Target = 0;
            Posture = PreviousPosture = 0;
            Pigment = default;
            StartedAt = ChangedAt = 0;
            Opening = 0;
            Mode = voluntary && RestoreColor ? CamoState.ColorCamouflage : CamoState.Normal;
            RestoreColor = false;
        }

        public bool Eat(double now, float seconds, float limit)
        {
            if (Target != 0 || Saved >= limit || seconds <= 0) return false;
            float next = Mathf.Min(limit, Saved + seconds);
            Gained = next - Saved;
            Saved = next;
            LastMeal = now;
            return true;
        }
    }
}
