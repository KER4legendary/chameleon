using System;
using Chameleon.Core;
using Unity.Netcode;

namespace Chameleon.Cage
{
    // Stable slots 0..4 are also the five input channels. Bots never consume a channel.
    public struct Prisoners : INetworkSerializeByMemcpy, IEquatable<Prisoners>
    {
        public const int Humans = 5, Bots = 12, Capacity = Humans + Bots;
        private ulong _a, _b, _c, _d, _e, _f, _g, _h, _i, _j, _k, _l, _m, _n, _o, _p, _q;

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
                case 5: encoded = _f; break;
                case 6: encoded = _g; break;
                case 7: encoded = _h; break;
                case 8: encoded = _i; break;
                case 9: encoded = _j; break;
                case 10: encoded = _k; break;
                case 11: encoded = _l; break;
                case 12: encoded = _m; break;
                case 13: encoded = _n; break;
                case 14: encoded = _o; break;
                case 15: encoded = _p; break;
                case 16: encoded = _q; break;
                default: return LobbyState.Nobody;
            }
            return unchecked(encoded - 1UL);
        }

        public int Index(ulong id)
        {
            for (int i = 0; i < Capacity; ++i) if (At(i) == id) return i;
            return -1;
        }

        public bool Admit(ulong id, bool bot)
        {
            if (id == LobbyState.Nobody || Index(id) >= 0) return false;
            for (int i = bot ? Humans : 0; i < (bot ? Capacity : Humans); ++i)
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
                case 5: _f = value; break;
                case 6: _g = value; break;
                case 7: _h = value; break;
                case 8: _i = value; break;
                case 9: _j = value; break;
                case 10: _k = value; break;
                case 11: _l = value; break;
                case 12: _m = value; break;
                case 13: _n = value; break;
                case 14: _o = value; break;
                case 15: _p = value; break;
                case 16: _q = value; break;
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
