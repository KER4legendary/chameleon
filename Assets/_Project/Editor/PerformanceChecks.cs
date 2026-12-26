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
                var travel = new CharacterPerformance();
                var sample = new MotionInput { Speed = cfg.RunSpeed, GroundTravel = 40 };
                for (int i = 0; i < 120; ++i) travel.Step(cfg, sample, 1f/60);
                Check(travel.Contacts == 0, "wall or repeated snapshot");
                sample.GroundTravel += cfg.StrideLength;
                travel.Step(cfg, sample, .03f);
                Check(travel.Contacts == 2, "one stride");
                sample.Airborne = true;
                for (int i = 0; i < 30; ++i) travel.Step(cfg, sample, 1f/60);
                Check(travel.Contacts == 2, "silent in air");
                sample.Airborne = false;
                for (int i = 0; i < 30; ++i) travel.Step(cfg, sample, 1f/60);
                Check(travel.Contacts == 3, "one landing");
                var draw = SwingPose.Sample(net.Windup * net.DrawFraction, net);
                var contact = SwingPose.Sample(net.Windup, net);
                var finish = SwingPose.Sample(net.Windup + net.Recovery, net);
                Check(draw.Draw > .999f && draw.Hit < .001f, "anticipation");
                Check(contact.Draw < .001f && contact.Hit > .999f, "impact during catch");
                Check(finish.Draw + finish.Hit + finish.Follow == 0, "recovery");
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
