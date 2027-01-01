using System;
using Chameleon.Camouflage;
using Chameleon.Core;
using Chameleon.Players;
using Chameleon.Poacher;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class PerformanceChecks
    {
        private static int _count;
        private static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Motion check failed: " + label);
            ++_count;
        }

        private static void CheckJump(ChameleonConfig cfg, int fps)
        {
            float dt = 1f / fps, height = 0, peak = 0;
            var jump = new JumpMotion();
            var gait = new CharacterPerformance();
            var input = new MotionInput { Speed = cfg.RunSpeed };
            gait.Step(cfg, input, dt);
            int contacts = gait.Contacts;
            float knee = 0;
            bool descending = false;
            for (int i = 0; i < fps; i++)
            {
                // Press again in the air. Neither the trajectory nor the foot contacts should change.
                height += jump.Displacement(cfg, i == 0, i == 0 || i == fps / 5, dt);
                jump.Resolve(height <= 0 ? CollisionFlags.Below : CollisionFlags.None, cfg);
                if (jump.Phase == VerticalPhase.Grounded) break;
                peak = Mathf.Max(peak, height);
                descending |= jump.Phase == VerticalPhase.Falling;
                input.Vertical = jump.Phase;
                knee = Mathf.Max(knee, gait.Step(cfg, input, dt).KneeL);
            }
            Check(Mathf.Abs(peak - cfg.JumpHeight) < .006f, "jump height " + fps);
            Check(descending && jump.Phase == VerticalPhase.Grounded, "land once " + fps);
            Check(gait.Contacts == contacts && knee > 60, "tucked jump without steps " + fps);
            input.Vertical = VerticalPhase.Grounded;
            gait.Step(cfg, input, dt);
            Check(gait.Landing > 0, "landing response " + fps);
            for (int i = 0; i < fps; i++) gait.Step(cfg, input, dt);
            Check(gait.Landing == 0 && gait.Contacts > contacts, "resume gait " + fps);
            Check(jump.Displacement(cfg, true, true, dt) > 0, "next jump " + fps);
            jump.Resolve(CollisionFlags.Above, cfg);
            Check(jump.Phase == VerticalPhase.Falling && jump.Displacement(cfg, false, true, dt) < 0,
                "ceiling stops ascent " + fps);
            input = new MotionInput { Vertical = VerticalPhase.Falling };
            gait.Step(cfg, input, dt);
            gait.Step(cfg, new MotionInput { Vertical = VerticalPhase.Rope }, dt);
            Check(gait.Landing == 0, "grabbing a rope is not a landing " + fps);
            gait.Step(cfg, input, dt);
            gait.Step(cfg, new MotionInput { Capture = PlayerCaptureState.Caught }, dt);
            Check(gait.Landing == 0, "capture interrupts flight " + fps);
            gait.Step(cfg, input, dt);
            gait.Step(cfg, new MotionInput { Mask = 1 }, dt);
            Check(gait.Landing == 0, "surface cling interrupts flight " + fps);
        }

        [MenuItem("Chameleon/Camp/Check character motion")]
        public static void Validate()
        {
            var cfg = ScriptableObject.CreateInstance<ChameleonConfig>();
            var net = ScriptableObject.CreateInstance<NetSwingConfig>();
            _count = 0;
            try
            {
                foreach (int fps in new[] { 24, 30, 60, 120, 144 })
                {
                    CheckJump(cfg, fps);
                    float dt = 1f / fps;
                    var motion = new CharacterPerformance();
                    var input = new MotionInput { Speed = cfg.RunSpeed };
                    for (int i = 0; i < fps * 2; i++) motion.Step(cfg, input, dt);
                    float cycles = cfg.RunSpeed * 2 / cfg.StrideLength;
                    Check(Mathf.Abs(motion.Phase - Mathf.Repeat(cycles, 1)) < .001f, "phase " + fps);
                    Check(motion.Contacts == Mathf.FloorToInt(cycles * 2 + .5f), "contacts " + fps);
                    input.Speed = 0;
                    motion.Step(cfg, input, dt);
                    Check(motion.Weight > 0 && motion.Weight < 1, "deceleration " + fps);
                    for (int i = 0; i < fps; i++) motion.Step(cfg, input, dt);
                    Check(motion.Weight < .001f, "rest " + fps);
                    input.Mask = 1;
                    JointPose hidden = default;
                    for (int i = 0; i < fps; i++) hidden = motion.Step(cfg, input, dt);
                    Check(hidden.KneeL > 45 && hidden.KneeR > 45, "crouch " + fps);
                    input.Mask = 0;
                    input.Capture = PlayerCaptureState.Caught;
                    input.Speed = cfg.RunSpeed;
                    int count = motion.Contacts;
                    for (int i = 0; i < fps; i++) motion.Step(cfg, input, dt);
                    Check(motion.Contacts == count, "no footsteps during carry " + fps);
                }
                var rising = new LocomotionSnapshot { Vertical = VerticalPhase.Rising };
                Check(!rising.Equals(default) && !rising.Equals(new LocomotionSnapshot { Vertical = VerticalPhase.Falling }),
                    "replicate jump transitions even at rest");
                var gestures = new CharacterPerformance();
                var photo = gestures.Step(cfg, new MotionInput { Camera = 1 }, .016f);
                Check(photo.ArmL.x < -80 && photo.ArmR.x < -80 && photo.ArmL.y > 0 && photo.ArmR.y < 0,
                    "raise camera with both hands");
                var reach = gestures.Step(cfg, new MotionInput { Reach = 1 }, .016f);
                Check(reach.ArmL.x < -45 && reach.ElbowL < -15, "interact");
                var draw = SwingPose.Sample(net.Windup * net.DrawFraction, net);
                var contact = SwingPose.Sample(net.Windup, net);
                var finish = SwingPose.Sample(net.Windup + net.Recovery, net);
                Check(draw.Draw > .999f && draw.Hit < .001f, "anticipation");
                Check(contact.Draw < .001f && contact.Hit > .999f, "impact during catch");
                Check(finish.Draw + finish.Hit + finish.Follow == 0, "recovery");
                foreach (float aspect in new[] { 4f/3, 16f/9, 21f/9, 32f/9 })
                foreach (var phase in new[] { default(SwingPose), draw, contact, finish })
                foreach (int carry in new[] { 0, 1 })
                {
                    var grip = HunterView.Grip(phase, aspect, 0, carry, .06f);
                    var shaft = grip.rotation * Vector3.forward;
                    var opening = grip.rotation * Vector3.up;
                    Vector3 rim = grip.position + shaft * HunterView.RimDistance;
                    if (phase.Hit == 0)
                        Check(shaft.y > .98f && opening.z > .97f && rim.y > 0, "upright, forward-facing net");
                    else
                        Check(rim.z > grip.position.z + .39f && Mathf.Abs(rim.x) < .07f, "stroke towards target");
                }
                var reserve = SprintReserve.Full;
                reserve.Step(cfg, true, .5f);
                Check(Mathf.Approximately(reserve.Level, 1 - .5f * cfg.SprintDrain), "sprint drain");
                reserve.Step(cfg, true, 100);
                Check(reserve.Level == 0 && reserve.Exhausted, "sprint exhausted");
                reserve.Step(cfg, false, cfg.ResumeSprint / (2 * cfg.RestRecovery));
                Check(reserve.Level > 0 && reserve.Exhausted, "no sprint flicker");
                reserve.Step(cfg, false, 100);
                Check(reserve.Level == 1 && !reserve.Exhausted, "sprint restored");
                var pose = new StealthPose().Change(true, false, new Vector2(17, -10), new Vector2(-4, 8));
                var held = pose.Change(true, true, Vector2.zero, Vector2.zero);
                Check(held.Locked && held.Breath && held.Left.x == 17 && held.Right.y == 8, "independent locks");
                Check(held.Change(false, false, default, default).Equals(default), "release locks");
                Debug.Log($"[Camp] {_count} character motion checks passed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cfg);
                UnityEngine.Object.DestroyImmediate(net);
            }
        }
    }
}
