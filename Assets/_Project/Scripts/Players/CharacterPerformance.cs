using UnityEngine;
using Chameleon.Core;
using Chameleon.Poacher;

namespace Chameleon.Players
{
    // Character-space joint angles. No dependency on an Animator, physics or network delivery order.
    public struct JointPose
    {
        public Vector3 Chest, Head, ArmL, ArmR;
        public float ElbowL, ElbowR, HipL, HipR, KneeL, KneeR, ToeL, ToeR;
        public float Sway, Lift;
    }

    public struct MotionInput
    {
        public float Speed, Yaw, Mask, Time;
        public bool Hunter, Carry, HeldBreath, Airborne;
        public float? GroundTravel;
        public PlayerCaptureState Capture;
        public CaptureAction Action;
        public SwingPose Swing;
    }

    public struct CharacterPerformance
    {
        public float Phase { get; private set; }
        public float Turn { get; private set; }
        public float Travel { get; private set; }
        public float Weight { get; private set; }
        public float Hidden { get; private set; }
        public int Contacts { get; private set; }

        private float _yaw, _speed, _drive, _breath, _caught, _caged, _carry, _place, _inspect, _cut;
        private bool _ready, _trackingTravel;
        private float _travel, _airTime, _jump;

        private static float Blend(float a, bool enabled, float t) => Mathf.Lerp(a, enabled ? 1f : 0f, t);

        public JointPose Step(ChameleonConfig cfg, MotionInput input, float dt)
        {
            dt = Mathf.Max(dt, 0);
            float speed = input.Capture == PlayerCaptureState.Free ? input.Speed : 0;
            float ratio = Mathf.Clamp01(speed / Mathf.Max(cfg.RunSpeed, .01f));
            float follow = 1 - Mathf.Exp(-dt * cfg.PoseResponse);
            float ease = _ready ? follow : 1f;
            float rate = _ready && dt > 0 ? Mathf.DeltaAngle(_yaw, input.Yaw) / dt : 0;
            Turn = Mathf.Lerp(Turn, Mathf.Clamp(rate / Mathf.Max(cfg.TurnSpeed, 1), -1, 1), ease);
            float accel = _ready && dt > 0 ? (speed - _speed) / dt : 0;
            _drive = Mathf.Lerp(_drive, Mathf.Clamp(accel / Mathf.Max(1, cfg.Acceleration), -1, 1), ease);
            if (!_trackingTravel && input.GroundTravel.HasValue) _travel = input.GroundTravel.Value;
            _ready = true;
            _yaw = input.Yaw;
            _speed = speed;
            Weight = Mathf.Lerp(Weight, Mathf.Sqrt(ratio), ease);
            Hidden = Mathf.Lerp(Hidden, input.Mask, ease);
            _breath = Blend(_breath, !input.HeldBreath, ease);
            _caught = Blend(_caught, input.Capture == PlayerCaptureState.Caught, ease);
            _caged = Blend(_caged, input.Capture == PlayerCaptureState.Caged, ease);
            _carry = Blend(_carry, input.Carry, ease);
            _place = Blend(_place, input.Action == CaptureAction.Place, ease);
            _inspect = Blend(_inspect, input.Action == CaptureAction.Inspect, ease);
            _cut = Blend(_cut, input.Action == CaptureAction.Cut, ease);

            // Each foot lands at the forward extreme. Sound uses these same crossings.
            bool free = input.Capture == PlayerCaptureState.Free;
            bool inAir = free && input.Airborne;
            _jump = Blend(_jump, inAir, ease);
            bool landing = free && !inAir && _airTime >= cfg.LandingThreshold;
            _airTime = inAir ? _airTime + dt : 0;
            float metres = input.GroundTravel.HasValue ? Mathf.Max(0, input.GroundTravel.Value - _travel) : dt * speed;
            _travel = input.GroundTravel ?? 0;
            _trackingTravel = free;
            float advance = free && !inAir ? metres / Mathf.Max(cfg.StrideLength, .01f) : 0;
            float start = Mathf.Repeat(Phase + .25f, .5f);
            if (landing)
            {
                Contacts++;
                Phase = 0;
            }
            else
            {
                Contacts += Mathf.FloorToInt((start + advance) * 2f);
                Phase = Mathf.Repeat(Phase + advance, 1f);
            }
            Travel = ratio;
            float cycle = Phase * 2 * Mathf.PI;
            float sweep = Mathf.Sin(cycle);
            float swing = Mathf.Cos(cycle);
            float idle = Mathf.Sin(input.Time * cfg.BreathHz * 2 * Mathf.PI) * _breath;
            float wave = Mathf.Sin(input.Time * 13f);
            float effort = Mathf.Sin(input.Time * 19f);
            float quiet = 1f - .74f * Hidden;
            float shift = Weight * quiet * (1f - _jump);
            float hip = cfg.LegSwing * sweep * shift;
            float arm = cfg.ArmSwing * Mathf.Sin(cycle - .21f) * shift;
            float low = cfg.KneeBend * _jump + cfg.HideBend * Hidden + 52 * _caged + 40 * _caught + 20 * _place + 10 * _inspect;
            float kneeL = low + cfg.KneeBend * Mathf.Max(0, swing) * shift + _caught * (16 + 16 * wave);
            float kneeR = low + cfg.KneeBend * Mathf.Max(0, -swing) * shift + _caught * (16 - 16 * wave);
            float action = input.Swing.Draw + input.Swing.Hit;
            float neutral = 1 - Mathf.Clamp01(action);
            float balance = shift * (1 - .5f * _carry);
            float lean = cfg.ForwardLean * (ratio + .45f * _drive) * quiet;
            float twist = -7 * sweep * balance;
            float roll = -cfg.TurnLean * Turn * shift;
            float air = idle * quiet * (1 - ratio);
            var p = new JointPose
            {
                HipL = -hip - kneeL * .5f + 18 * wave * _caught,
                HipR = hip - kneeR * .5f - 18 * wave * _caught,
                KneeL = kneeL, KneeR = kneeR,
                ToeL = Mathf.Max(0, swing) * (8 - 19 * sweep) * shift,
                ToeR = Mathf.Max(0, -swing) * (8 + 19 * sweep) * shift,
                Sway = cfg.HipShift * (-swing * balance + _caught * wave),
                Lift = cfg.HipShift * _caught * effort,
                Chest = new Vector3(lean + 1.65f * air + Hidden * 15 + 14 * _caged - 12 * _caught + 6 * _carry +
                    20 * _place + 25 * _inspect + 12 * _cut, twist + _caught * wave * 16 + 9 * _cut * effort,
                    roll + _carry * 6 + _caught * effort * 7),
                Head = new Vector3(-lean * .68f - Hidden * 11 - 2 * air + 6 * _caged + _inspect * 12 + _place * 14,
                    -twist + Turn * 15 + _inspect * 14 * Mathf.Sin(input.Time * 5), -roll * .65f - 5 * _carry),
                ArmL = new Vector3(arm + 2 * air - 35 * _cut - 30 * _place - 20 * _inspect - _caught * (58 + 28 * wave),
                    12 * _cut, -13 * _carry - 21 * _caught),
                ArmR = new Vector3(-arm - 2 * air - _cut * (32 + 18 * effort) - 25 * _place - _caught * (58 - 28 * wave)
                    + 24 * _carry, -12 * _cut, 20 * _caught),
                ElbowL = -20 * ratio - 25 * Hidden - 34 * _cut - 28 * _inspect - 17 * _caged,
                ElbowR = -20 * ratio - 25 * Hidden - (30 + 18 * wave) * _cut - 17 * _caged
            };
            if (input.Hunter)
            {
                var s = input.Swing;
                p.Chest = p.Chest * neutral + new Vector3(-9, 26, 0) * s.Draw + new Vector3(22, -22, 0) * s.Hit;
                p.Head = p.Head * neutral + new Vector3(16, -24, 0) * s.Draw + new Vector3(-13, 18, 0) * s.Hit;
                p.ArmR = p.ArmR * neutral + new Vector3(-38, 7, 10) * s.Draw + new Vector3(-66, -10, -5) * s.Hit;
                p.ArmL = p.ArmL * neutral + new Vector3(-39, 12, 0) * s.Draw + new Vector3(33, 0, -22) * s.Hit;
                p.KneeL += 26 * s.Hit;
                p.HipL -= 21 * s.Hit;
                p.KneeR += 24 * s.Draw;
                p.HipR -= 10 * s.Draw;
            }
            return p;
        }
    }
}
