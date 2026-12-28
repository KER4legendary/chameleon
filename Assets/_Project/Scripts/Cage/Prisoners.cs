using System;
using Chameleon.Core;
using Unity.Netcode;

namespace Chameleon.Cage
{
    // Stable seats for the five players.
    public struct Prisoners : INetworkSerializeByMemcpy, IEquatable<Prisoners>
    {
        public const int Capacity = 5;
        private ulong _a, _b, _c, _d, _e;

        // Zero-filled NGO storage represents an empty seat, including on the host (ID 0).
        public ulong At(int index)
        {
            ulong encoded;
            switch (index)
            {
                case 0: encoded = _a; break;
                case 1: encoded = _b; break;
                case 2: encoded = _c; break;
                case 3: encoded = _d; break;
                case 4: encoded = _e; break;
                default: return LobbyState.Nobody;
            }
            return unchecked(encoded - 1UL);
        }

        public int Index(ulong id)
        {
            for (int i = 0; i < Capacity; ++i) if (At(i) == id) return i;
            return -1;
        }

        public bool Admit(ulong id)
        {
            if (id == LobbyState.Nobody || Index(id) >= 0) return false;
            for (int i = 0; i < Capacity; ++i)
            {
                if (At(i) != LobbyState.Nobody) continue;
                Set(i, id + 1);
                return true;
            }
            return false;
        }

        public void Remove(ulong id) => Set(Index(id), 0);

        private void Set(int i, ulong value)
        {
            switch (i)
            {
                case 0: _a = value; break;
                case 1: _b = value; break;
                case 2: _c = value; break;
                case 3: _d = value; break;
                case 4: _e = value; break;
            }
        }

        public bool Equals(Prisoners other)
        {
            for (int i = 0; i < Capacity; ++i) if (At(i) != other.At(i)) return false;
            return true;
        }
    }

    // Visit each candidate at most once in random order. Never fall back to a blocked point.
    public static class ReturnSites
    {
        public static int Pick(int[] order, Predicate<int> safe)
        {
            for (int i = 0; i < order.Length; ++i) order[i] = i;
            for (int n = order.Length; n > 0; --n)
            {
                int i = UnityEngine.Random.Range(0, n);
                int site = order[i];
                if (safe(site)) return site;
                order[i] = order[n - 1];
            }
            return -1;
        }
    }
}
