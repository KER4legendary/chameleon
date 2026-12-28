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
                var charge = DisguiseCharge.Full(config.CapacitySeconds);
                Check(!charge.Eat(9, 1, 10) && charge.Saved == 10, "no waste when full");
                charge.Mode = CamoState.ColorCamouflage;
                Check(charge.Remaining(10000) == 10, "colour is free");
                Check(!charge.Begin(0, 9) && charge.Begin(300001, 10), "target required");
                var interrupted = charge;
                float scale = interrupted.Body(10.08, config);
                Check(scale > 0 && scale < 1 && interrupted.Leave(10.08, config) &&
                    Mathf.Abs(scale - interrupted.Body(10.08, config)) < .0001f &&
                    interrupted.Body(10.4, config) == 1, "continuous reversal during entrance");
                var book = new ObjectReservations();
                var guest = charge;
                Check(book.TryEnter(0, ref charge) && !book.TryEnter(1, ref guest), "one occupant, host ID zero");
                Check(!charge.Begin(300002, 11) && charge.Target == 300001, "switch cannot reset clock");
                Check(!charge.Eat(11, 1, 10), "cannot extend active camouflage");
                Check(!charge.Look(true, 10, config) && charge.Eyes(10, config)==0, "blind during entry");
                Check(Observation.Aperture(.4f, true)==0 && Observation.Aperture(1,true)==1 &&
                    Observation.Aperture(.7f,false)==0, "eyes precede view on opening and outlast it on closing");
                charge.Mode = CamoState.ObjectHidden;
                Check(!charge.Cling.Active && !charge.Cling.Cycle(10.3, config), "shelter never clings");
                Check(charge.Look(true, 11, config) && charge.Eyes(11.25, config)==1, "manual peek");
                Check(charge.Look(false, 11.25, config) && charge.Eyes(11.41, config)==0, "close eyes");
                Check(!charge.Look(true, 11.46, config) && charge.Look(true, 11.51, config), "reopen delay");
                Check(charge.Remaining(9)==10 && charge.Remaining(12.5)==7.5f, "uniform clock");
                var late = charge;
                Check(late.Target == charge.Target && late.Remaining(13.45) == charge.Remaining(13.45) &&
                    late.Eyes(13.45, config) == 1, "late snapshot reproduces charge and gaze");
                late.Stop(13.45);
                Check(!late.RestoreColor && late.Mode == CamoState.Normal && late.Eyes(14, config) == 0,
                    "capture clears eyes and colour");
                Check(book.Occupied(charge.Target), "occupied during observation");
                Check(charge.Leave(12.5, config) && charge.Remaining(13)==7.5f, "stop once");
                Check(charge.Body(12.55, config) == 0 && charge.Eyes(12.55, config) > 0 &&
                    charge.Body(12.8, config) == 1, "retract eyes before displaying the body");
                var stale = charge;
                book.Release(0, charge);
                charge.Stop(13, true);
                Check(charge.Mode==CamoState.ColorCamouflage && charge.Remaining(100)==7.5f, "restore colour");
                Check(charge.Begin(300001, 100) && book.TryEnter(0, ref charge), "reuse after exit");
                book.Release(0, stale);
                Check(book.Owns(0, charge.Target, charge.Version), "stale exit cannot evict current owner");
                book.Clear();
                Check(!book.Occupied(charge.Target) && DisguiseCharge.Full(config.CapacitySeconds).Saved == 10,
                    "new round resets visits and budget");
                Check(book.TryEnter(1, ref guest), "guest after reset");
                Check(charge.Remaining(107.49)>0 && charge.Remaining(107.5)==0, "deadline");
                charge.Stop(109);
                Check(charge.Mode==CamoState.Normal && charge.Saved==0 && !charge.Begin(1,110), "forced clear");
                var cling = new SurfaceCling { Surface = 19, Since = 110, PoseAt = 110, Normal = Vector3.forward };
                charge.Cling = cling;
                Check(charge.Locked && !charge.Begin(1, 110) && !charge.Eat(110, 1, 10) &&
                    charge.Remaining(999) == 0, "can cling without a charge and cannot enter a prop");
                for (int i = 1; i <= 6; i++)
                {
                    double time = 110 + i;
                    Check(charge.Cling.Cycle(time, config) && (int)charge.Cling.Pose == i % 6 &&
                        !charge.Cling.Cycle(time + .01, config), "pose sequence and debounce");
                    var remoteCling = charge.Cling;
                    Check((int)remoteCling.Previous == i - 1 && remoteCling.Weight(time, config) == 1 &&
                        Mathf.Abs(remoteCling.Transition(time + config.PoseSeconds * .5, config) - .5f) < .001f &&
                        remoteCling.Transition(time + 1, config) == 1, "late join during pose blend");
                }
                charge.Cling.Release(118, config);
                Check(!charge.Cling.Cycle(118, config) && charge.Cling.Weight(119, config) == 0, "detach");
                charge.Stop(119);
                Check(!charge.Locked && charge.Remaining(200) == 0, "no free charge after detach");
                var partial = DisguiseCharge.Full(4.5f);
                partial.Cling = cling;
                partial.Stop(999);
                Check(partial.Saved == 4.5f && !partial.Locked, "cling never spends shelter seconds");
                for (int i = 1; i <= 10; ++i)
                    Check(charge.Eat(110+i,1,10) && charge.Gained==1 && charge.Saved==i, "one second per fly");
                charge.Begin(1,120);
                charge.Stop(120.25);
                Check(charge.Eat(121,1,10) && charge.Gained==.25f && charge.Saved==10, "cap");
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
            Debug.Log("[Camp] Disguise timing and fly recharge checks passed.");
        }
    }
}
