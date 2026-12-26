using System;
using Chameleon.Camouflage;
using Chameleon.Poacher;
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
            Check(FlyHunt.OnTarget(new Vector3(.25f, 0, 1), Vector3.forward, .26f), "aim tolerance");
            Check(!FlyHunt.OnTarget(new Vector3(.28f, 0, 1), Vector3.forward, .26f), "aim miss");
            Check(!FlyHunt.OnTarget(Vector3.back, Vector3.forward, .26f), "behind");
            Check(!FlyHunt.OnTarget(Vector3.forward, Vector3.zero, .26f), "invalid direction");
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
            var profile = ScriptableObject.CreateInstance<CamouflageConfig>();
            try
            {
                Check(!profile.BreaksDisguise(false, 1f, 1f), "walk in disguise");
                Check(!profile.BreaksDisguise(false, 2f, .5f), "settle while slowing down");
                Check(profile.BreaksDisguise(true, 1.15f, 0f), "sprint in water");
                Check(profile.BreaksDisguise(true, .69f, 1f), "sprint holding breath");
                Check(profile.BreaksDisguise(false, 2f, 1f), "too fast after settling");
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }

            var focus = new InspectionFocus(Vector3.forward, 90, 1.2f);
            Check(focus.Prefer(Vector3.forward, 1f), "look at original");
            Check(!focus.Prefer(new Vector3(.65f, -.54f, .76f), .95f), "ignore closer copy to the side");
            Check(focus.Prefer(Vector3.forward, .8f), "closer copy on axis");
            Check(!focus.Prefer(Vector3.forward, 1.3f), "reach");
            focus = new InspectionFocus(Vector3.forward, 90, 1.2f);
            Check(!focus.Prefer(Vector3.right, .1f), "outside inspection cone");
            Check(focus.Prefer(new Vector3(.65f, 0, .76f), .95f) &&
                focus.Prefer(Vector3.forward, 1f), "independent of candidate order");
            Debug.Log("[Camp] Disguise timing and fly recharge checks passed.");
        }
    }
}
