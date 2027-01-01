using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // Contact, safe return and colour travel as one server-owned snapshot.
    internal struct SurfaceAttachment : INetworkSerializeByMemcpy
    {
        internal uint Version;
        internal CamoState Mode;
        internal Vector3 Entry, Exit;
        internal bool RestoreColor;
        internal SurfaceCling Cling;

        internal void Stop(bool voluntary)
        {
            Cling = default;
            Mode = voluntary && RestoreColor ? CamoState.ColorCamouflage : CamoState.Normal;
            RestoreColor = false;
        }
    }

    internal enum ClingPose : byte { Spread, Reach, Squat, Hug, Diagonal, Curl }

    // One immutable contact on stationary scenery. No ticking timers or RPC history needed by a new peer.
    internal struct SurfaceCling
    {
        internal int Surface;
        internal Vector3 Point, Normal;
        internal ClingPose Previous, Pose;
        internal double Since, PoseAt, ReleasedAt;
        internal float ReleaseWeight;
        internal bool Releasing;
        internal ColorTransition Dye;
        internal bool Active => Surface != 0;
        internal Vector3 Center => Point + Normal * .098f;

        internal float Weight(double now, CamouflageConfig config) => !Active ? 0 : Releasing
            ? Mathf.SmoothStep(ReleaseWeight, 0, (float)(now - ReleasedAt) / config.ExitSeconds)
            : Mathf.SmoothStep(0, 1, (float)(now - Since) / config.EnterSeconds);

        internal float Transition(double now, CamouflageConfig config) =>
            Mathf.SmoothStep(0, 1, (float)(now - PoseAt) / config.PoseSeconds);

        internal bool Cycle(double now, CamouflageConfig config)
        {
            if (!Active || Releasing || now < PoseAt + config.PoseSeconds) return false;
            Previous = Pose;
            Pose = Pose == ClingPose.Curl ? ClingPose.Spread : Pose + 1;
            PoseAt = now;
            return true;
        }

        internal void Release(double now, CamouflageConfig config)
        {
            if (Releasing) return;
            ReleaseWeight = Weight(now, config);
            ReleasedAt = now;
            Releasing = true;
        }
    }
}
