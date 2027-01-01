using System;
using Chameleon.Camouflage;
using Chameleon.Camp;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class DisguiseChecks
    {
        private static void Check(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("Disguise check failed: " + label);
        }

        [MenuItem("Chameleon/Camp/Check disguises")]
        internal static void Validate()
        {
            var config = ScriptableObject.CreateInstance<CamouflageConfig>();
            try
            {
                var color = ScriptableObject.CreateInstance<ColorCamouflageConfig>();
                Check(color.Strength(0, false) == .9f && color.Strength(1, false) == .75f &&
                    color.Strength(2, true) == .5f, "standing, walking and running");
                UnityEngine.Object.DestroyImmediate(color);
                var attachment = new SurfaceAttachment { RestoreColor = true, Version = 1 };
                var cling = new SurfaceCling { Surface = 19, Since = 110, PoseAt = 110, Normal = Vector3.forward };
                attachment.Cling = cling;
                Check(attachment.Cling.Active && attachment.Cling.Weight(900, config) == 1, "persistent contact");
                for (int i = 1; i <= 6; i++)
                {
                    double time = 110 + i;
                    Check(attachment.Cling.Cycle(time, config) && (int)attachment.Cling.Pose == i % 6 &&
                        !attachment.Cling.Cycle(time + .01, config), "pose sequence and debounce");
                    var remoteCling = attachment.Cling;
                    Check((int)remoteCling.Previous == i - 1 && remoteCling.Weight(time, config) == 1 &&
                        Mathf.Abs(remoteCling.Transition(time + config.PoseSeconds * .5, config) - .5f) < .001f &&
                        remoteCling.Transition(time + 1, config) == 1, "late join during pose blend");
                }
                attachment.Cling.Release(118, config);
                Check(!attachment.Cling.Cycle(118, config) && attachment.Cling.Weight(119, config) == 0, "detach");
                var captured = attachment;
                attachment.Stop(true);
                Check(!attachment.Cling.Active && attachment.Mode == CamoState.ColorCamouflage &&
                    attachment.Version == 1, "detach restores previous colour");
                captured.Stop(false);
                Check(!captured.Cling.Active && captured.Mode == CamoState.Normal &&
                    !captured.RestoreColor, "capture clears attachment and colour");
            }
            finally { UnityEngine.Object.DestroyImmediate(config); }
            var slots = new int[8];
            var peer = new int[8];
            for (uint round = 1; round <= 1024; round++)
            {
                uint a = round, b = round;
                int count = PropGroup.Shuffle(ref a, slots);
                Check(PropGroup.Shuffle(ref b, peer) == count && a == b && count >= 7 && count <= 8,
                    "same draw and group size");
                int occupied = 0;
                for (int i = 0; i < slots.Length; ++i)
                {
                    Check(slots[i] == peer[i], "same layout on late join");
                    occupied |= 1 << slots[i];
                }
                Check(occupied == 255, "no duplicate slots");
            }
            Debug.Log("[Camp] Colour, surface poses and layout checks passed.");
        }
    }
}
