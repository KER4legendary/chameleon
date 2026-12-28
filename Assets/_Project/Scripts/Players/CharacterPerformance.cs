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
        public float Speed, Yaw, Mask, Time, Reach, Camera, Lean;
        public bool Hunter, Carry, HeldBreath;
        public VerticalPhase Vertical;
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
        public float Airborne { get; private set; }
        public float Landing { get; private set; }

        private float _yaw, _speed, _drive, _breath, _caught, _caged, _carry, _place, _inspect;
        private float _tuck, _landingTime;
        private bool _inAir;
        private bool _ready;

        private static float Blend(float a, bool enabled, float t) => Mathf.Lerp(a, enabled ? 1f : 0f, t);

        public JointPose Step(ChameleonConfig cfg, MotionInput input, float dt)
        {
            dt = Mathf.Max(dt, 0);
            bool free = input.Capture == PlayerCaptureState.Free && input.Vertical != VerticalPhase.Rope;
            float speed = free ? input.Speed : 0;
            float ratio = Mathf.Clamp01(speed / Mathf.Max(cfg.RunSpeed, .01f));
            float follow = 1 - Mathf.Exp(-dt * cfg.PoseResponse);
            float ease = _ready ? follow : 1f;
            float rate = _ready && dt > 0 ? Mathf.DeltaAngle(_yaw, input.Yaw) / dt : 0;
            Turn = Mathf.Lerp(Turn, Mathf.Clamp(rate / Mathf.Max(cfg.TurnSpeed, 1), -1, 1), ease);
            float accel = _ready && dt > 0 ? (speed - _speed) / dt : 0;
            _drive = Mathf.Lerp(_drive, Mathf.Clamp(accel / Mathf.Max(1, cfg.Acceleration), -1, 1), ease);
            _ready = true;
            _yaw = input.Yaw;
            _speed = speed;
            bool jumping = free && input.Vertical != VerticalPhase.Grounded;
            if (!free || jumping || input.Mask >= 1) _landingTime = 0;
            else if (_inAir) _landingTime = cfg.LandingSeconds;
            _inAir = jumping;
            _landingTime = Mathf.Max(0, _landingTime - dt);
            Landing = Mathf.Sin(Mathf.PI * _landingTime / cfg.LandingSeconds);
            Airborne = Blend(Airborne, jumping, ease);
            _tuck = Blend(_tuck, jumping && input.Vertical == VerticalPhase.Rising, ease);
            Weight = Mathf.Lerp(Weight, jumping ? 0 : Mathf.Sqrt(ratio), ease);
            Hidden = Mathf.Lerp(Hidden, input.Mask, ease);
            _breath = Blend(_breath, !input.HeldBreath, ease);
            _caught = Blend(_caught, input.Capture == PlayerCaptureState.Caught, ease);
            _caged = Blend(_caged, input.Capture == PlayerCaptureState.Caged, ease);
            _carry = Blend(_carry, input.Carry, ease);
            _place = Blend(_place, input.Action == CaptureAction.Place, ease);
            _inspect = Blend(_inspect, input.Action == CaptureAction.Inspect, ease);
            float reach = input.Reach;

            // Each foot lands at the forward extreme. Sound uses these same crossings.
            float advance = jumping ? 0 : dt * speed / Mathf.Max(cfg.StrideLength, .01f);
            float start = Mathf.Repeat(Phase + .25f, .5f);
            Contacts += Mathf.FloorToInt((start + advance) * 2f);
            Phase = Mathf.Repeat(Phase + advance, 1f);
            Travel = ratio;
            float cycle = Phase * 2 * Mathf.PI;
            float sweep = Mathf.Sin(cycle);
            float swing = Mathf.Cos(cycle);
            float idle = Mathf.Sin(input.Time * cfg.BreathHz * 2 * Mathf.PI) * _breath;
            float wave = Mathf.Sin(input.Time * 13f);
            float effort = Mathf.Sin(input.Time * 19f);
            float quiet = 1f - .74f * Hidden;
            float shift = Weight * quiet;
            float hip = cfg.LegSwing * sweep * shift;
            float arm = cfg.ArmSwing * Mathf.Sin(cycle - .21f) * shift;
            float low = cfg.HideBend * Hidden + 52 * _caged + 40 * _caught + 20 * _place + 10 * _inspect;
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
                    20 * _place + 25 * _inspect + 10 * reach, twist + _caught * wave * 16 + 9 * reach,
                    roll + _carry * 6 + _caught * effort * 7 + 11 * input.Lean),
                Head = new Vector3(-lean * .68f - Hidden * 11 - 2 * air + 6 * _caged + _inspect * 12 + _place * 14,
                    -twist + Turn * 15 + _inspect * 14 * Mathf.Sin(input.Time * 5), -roll * .65f - 5 * _carry),
                ArmL = new Vector3(arm + 2 * air - 53 * reach - 30 * _place - 20 * _inspect - _caught * (58 + 28 * wave),
                    10 * reach, -13 * _carry - 21 * _caught),
                ArmR = new Vector3(-arm - 2 * air - 15 * reach - 25 * _place - _caught * (58 - 28 * wave)
                    + 24 * _carry, -8 * reach, 20 * _caught),
                ElbowL = -20 * ratio - 25 * Hidden - 21 * reach - 28 * _inspect - 17 * _caged,
                ElbowR = -20 * ratio - 25 * Hidden - 16 * reach - 17 * _caged
            };
            // Pull the leading knee up, reach for the ground on descent, then absorb the landing.
            if (Airborne > .001f || Landing > 0)
            {
                float bend = 44 * Landing;
                p.HipL = Mathf.Lerp(p.HipL, -23 - 44 * _tuck, Airborne) - .55f * bend;
                p.HipR = Mathf.Lerp(p.HipR, 8 - 19 * _tuck, Airborne) - .55f * bend;
                p.KneeL = Mathf.Lerp(p.KneeL, 28 + 56 * _tuck, Airborne) + bend;
                p.KneeR = Mathf.Lerp(p.KneeR, 24 + 44 * _tuck, Airborne) + bend;
                p.ToeL = Mathf.Lerp(p.ToeL, 12 * _tuck, Airborne);
                p.ToeR = Mathf.Lerp(p.ToeR, 26 + 17 * _tuck, Airborne);
                p.Chest.x += 14 * Landing - 9 * _tuck;
                p.Head.x -= 8 * Landing + 6 * _tuck;
                float spread = Airborne * (1 - Mathf.Max(reach, _carry));
                p.ArmL += new Vector3(-42, 0, -38) * spread;
                p.ArmR += new Vector3(15, 0, 38) * spread;
            }
            if (input.Camera > 0)
            {
                p.ArmL = Vector3.Lerp(p.ArmL, new Vector3(-84, 15, 0), input.Camera);
                p.ArmR = Vector3.Lerp(p.ArmR, new Vector3(-84, -15, 0), input.Camera);
                p.ElbowL = Mathf.Lerp(p.ElbowL, -12, input.Camera);
                p.ElbowR = Mathf.Lerp(p.ElbowR, -12, input.Camera);
                p.Head = Vector3.Lerp(p.Head, new Vector3(6, 0, -4), input.Camera);
                p.Chest *= 1 - .85f * input.Camera;
            }
            if (input.Lean != 0)
            {
                p.ArmL.x -= 36 * input.Lean;
                p.ArmR.x += 36 * input.Lean;
                p.KneeL += 18 * input.Lean;
                p.KneeR -= 18 * input.Lean;
                p.Head.z -= 20 * input.Lean;
            }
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
