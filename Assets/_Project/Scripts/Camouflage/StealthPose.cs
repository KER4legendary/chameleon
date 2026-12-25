using System;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // One snapshot on a change of state. Late joiners get the exact frozen directions.
    public struct StealthPose : INetworkSerializeByMemcpy, IEquatable<StealthPose>
    {
        private short _lx, _ly, _rx, _ry;
        private byte _flags;
        public bool Locked => (_flags & 1) != 0;
        public bool Breath => (_flags & 2) != 0;
        public Vector2 Left => new Vector2(_lx * .01f, _ly * .01f);
        public Vector2 Right => new Vector2(_rx * .01f, _ry * .01f);

        public StealthPose Change(bool hold, bool breath, Vector2 left, Vector2 right)
        {
            StealthPose next = hold ? this : default;
            if (hold && !Locked)
            {
                next._lx = (short)Mathf.RoundToInt(left.x * 100);
                next._ly = (short)Mathf.RoundToInt(left.y * 100);
                next._rx = (short)Mathf.RoundToInt(right.x * 100);
                next._ry = (short)Mathf.RoundToInt(right.y * 100);
            }
            next._flags = (byte)((hold ? 1 : 0) | (breath ? 2 : 0));
            return next;
        }

        public bool Equals(StealthPose p) => _flags == p._flags && _lx == p._lx &&
            _ly == p._ly && _rx == p._rx && _ry == p._ry;
    }
}
