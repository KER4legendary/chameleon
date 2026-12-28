using System;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
    public enum VerticalPhase : byte { Grounded, Rising, Falling, Rope }

    public struct LocomotionSnapshot : INetworkSerializable, IEquatable<LocomotionSnapshot>
    {
        public Vector3 Position;
        public float Yaw, Pitch;
        public uint ReleaseVersion, VisitVersion;
        public float PlanarSpeed;
        public bool IsRunning;
        public VerticalPhase Vertical;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref Pitch);
            serializer.SerializeValue(ref ReleaseVersion);
            serializer.SerializeValue(ref VisitVersion);
            serializer.SerializeValue(ref PlanarSpeed);
            serializer.SerializeValue(ref IsRunning);
            serializer.SerializeValue(ref Vertical);
        }

        public bool Equals(LocomotionSnapshot other) =>
            VisitVersion == other.VisitVersion && ReleaseVersion == other.ReleaseVersion && Position.Equals(other.Position) && Yaw.Equals(other.Yaw) && Pitch.Equals(other.Pitch) &&
            PlanarSpeed.Equals(other.PlanarSpeed) && IsRunning == other.IsRunning && Vertical == other.Vertical;
    }
}
