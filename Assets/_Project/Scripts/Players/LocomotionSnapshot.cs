using System;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
    public struct LocomotionSnapshot : INetworkSerializable, IEquatable<LocomotionSnapshot>
    {
        public Vector3 Position;
        public float Yaw;
        public uint ReleaseVersion;
        public float PlanarSpeed;
        public bool IsRunning, Airborne, Jumping;
        public float GroundTravel;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref ReleaseVersion);
            serializer.SerializeValue(ref PlanarSpeed);
            serializer.SerializeValue(ref IsRunning);
            serializer.SerializeValue(ref Airborne);
            serializer.SerializeValue(ref Jumping);
            serializer.SerializeValue(ref GroundTravel);
        }

        public bool Equals(LocomotionSnapshot other) =>
            ReleaseVersion == other.ReleaseVersion && Position.Equals(other.Position) && Yaw.Equals(other.Yaw) &&
            PlanarSpeed.Equals(other.PlanarSpeed) && IsRunning == other.IsRunning &&
            Airborne == other.Airborne && Jumping == other.Jumping && GroundTravel.Equals(other.GroundTravel);
    }
}
