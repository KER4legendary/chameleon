using System;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Core
{
    // Reject in-flight owner positions from before the rescue.
    public struct ReleasePose : INetworkSerializable, IEquatable<ReleasePose>
    {
        public uint Version;
        public Vector3 Position;
        public float Yaw;
        public double SafeUntil;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Version);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref SafeUntil);
        }

        public bool Equals(ReleasePose other) => Version == other.Version &&
            Position.Equals(other.Position) && Yaw.Equals(other.Yaw) && SafeUntil.Equals(other.SafeUntil);
    }
}
