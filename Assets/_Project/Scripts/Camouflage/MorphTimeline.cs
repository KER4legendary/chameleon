using System;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    public struct MorphTimeline : INetworkSerializable, IEquatable<MorphTimeline>
    {
        public double StartedAt;
        public float From, To, Duration;
        public static MorphTimeline Start(double time, float from, float to, float fullDuration) =>
            new MorphTimeline { StartedAt = time, From = from, To = to, Duration = Mathf.Abs(to - from) * fullDuration };

        public float Sample(double now) => Duration <= 0f ? To :
            Mathf.Lerp(From, To, Mathf.Clamp01((float)((now - StartedAt) / Duration)));
        public bool Done(double now) => now >= StartedAt + Duration;
        public bool Equals(MorphTimeline other) => StartedAt.Equals(other.StartedAt) &&
            From.Equals(other.From) && To.Equals(other.To) && Duration.Equals(other.Duration);

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref StartedAt);
            s.SerializeValue(ref From);
            s.SerializeValue(ref To);
            s.SerializeValue(ref Duration);
        }
    }
}
