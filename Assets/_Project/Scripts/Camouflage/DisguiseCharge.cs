using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // A single snapshot ties the copied shape and its clock together for late arrivals.
    public struct DisguiseCharge : INetworkSerializeByMemcpy
    {
        public ulong Target;
        public double StartedAt, LastMeal;
        public float Saved, Gained;

        public static DisguiseCharge Full(float seconds) => new DisguiseCharge { Saved = seconds };

        public float Remaining(double now) => Target == 0 ? Saved :
            Mathf.Max(0f, Saved - Mathf.Max(0f, (float)(now - StartedAt)));

        public bool Begin(ulong target, double now)
        {
            if (target == 0 || Target != 0 || Saved <= 0) return false;
            Target = target;
            StartedAt = now;
            return true;
        }

        public void Stop(double now)
        {
            Saved = Remaining(now);
            Target = 0;
            StartedAt = 0;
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
