using System;
using Chameleon.Camouflage;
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
            var charge = DisguiseCharge.Full(5);
            Check(!charge.Eat(9, 1, 5), "no waste when full");
            Check(!charge.Begin(0, 9) && charge.Begin(300001, 10), "target required");
            Check(!charge.Begin(300002, 11) && charge.Target == 300001, "switch cannot reset clock");
            Check(!charge.Eat(11, 1, 5), "cannot extend active camouflage");
            Check(charge.Remaining(9) == 5 && charge.Remaining(11.25) == 3.75f, "clock");
            charge.Stop(11.25);
            Check(charge.Target == 0 && charge.Remaining(100) == 3.75f, "partial charge saved");
            Check(charge.Begin(300002, 100), "second target");
            Check(charge.Remaining(103.74) > 0 && charge.Remaining(103.75) == 0, "deadline");
            charge.Stop(105);
            Check(charge.Saved == 0 && !charge.Begin(1, 110), "no passive recharge");
            for (int i = 1; i <= 5; ++i)
                Check(charge.Eat(110 + i, 1, 5) && charge.Gained == 1 && charge.Saved == i, "one second per fly");
            charge.Begin(1, 120);
            charge.Stop(120.25);
            Check(charge.Eat(121, 1, 5) && charge.Gained == .25f && charge.Saved == 5, "cap");
            Debug.Log("[Camp] Disguise timing and fly recharge checks passed.");
        }
    }
}
