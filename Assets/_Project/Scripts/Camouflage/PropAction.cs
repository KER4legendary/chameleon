using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // One transition per use, reaction or cancellation. Direction and clock are sampled by the host.
    public struct PropAction : INetworkSerializeByMemcpy
    {
        public ulong Target;
        public double Started, Until, Ready, ReactionAt;
        public Vector3 Heading, Origin;
        public Trick Active;
        public bool LightOn;
        public bool ActiveAt(ulong id, double now) => id != 0 && id == Target && now >= Started && now < Until;
    }

    internal sealed class PropMotion
    {
        private Vector3 _rolling;
        private double _started;
        private bool _jump;

        internal void Reset()
        {
            _started = 0;
            _rolling = default;
            _jump = false;
        }

        // Called only by the motor owner, including the host for wild chameleons.
        internal void Drive(ChameleonCamouflage mask, Vector3 input, float dt, ref Vector3 horizontal, ref float vertical)
        {
            if (!mask || !mask.IsProp)
            {
                if (_jump && vertical > 0) vertical = 0;
                if (_rolling.sqrMagnitude > 0) horizontal = Vector3.zero;
                Reset();
                return;
            }
            var use = mask.Action;
            if (!use.ActiveAt(mask.TargetId, mask.Now))
            {
                if (_rolling.sqrMagnitude > 0) horizontal = Vector3.zero;
                _rolling = default;
                return;
            }
            var config = mask.Rule;
            switch (use.Active)
            {
                case Trick.Hop:
                    if (_started != use.Started)
                    {
                        _started = use.Started;
                        _jump = true;
                        vertical = config.Power;
                    }
                    break;
                case Trick.Float:
                    if (Players.WaterZone.Pond(mask.transform.position, out float level))
                    {
                        horizontal = input * config.Power;
                        vertical = Mathf.Clamp((level - mask.transform.position.y) / dt, -1, 1);
                    }
                    break;
                case Trick.Wheel:
                case Trick.Roll:
                    if (_started != use.Started)
                    {
                        _started = use.Started;
                        _rolling = use.Heading * config.Power;
                    }
                    float left = (float)(use.Until - mask.Now);
                    Vector3 gravity = Vector3.ProjectOnPlane(Vector3.down, mask.GroundNormal);
                    gravity.y = 0;
                    _rolling += (input * mask.Book.Control * config.Power + gravity * mask.Book.SlopeGain) * dt;
                    horizontal = _rolling = Vector3.ClampMagnitude(_rolling,
                        Mathf.Min(config.Power, left * mask.Book.RollBrake));
                    break;
            }
        }
    }
}
