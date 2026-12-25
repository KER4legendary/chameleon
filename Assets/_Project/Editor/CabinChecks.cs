using System;
using Chameleon.Camp;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class CabinChecks
    {
        [MenuItem("Chameleon/Camp/Check cabin")]
        internal static void Validate()
        {
            var motion = new DoorMotion { Since = 10, Goal = 1 };
            float mid = motion.At(10.36, .72f);
            if (motion.At(9, .72f) != 0 || Mathf.Abs(DoorMotion.Angle(mid) - 45f) > .001f ||
                motion.At(11, .72f) != 1)
                throw new InvalidOperationException("Unexpected door timing.");

            motion.Held = 1;
            motion.From = mid;
            if (motion.At(50, .72f) != mid)
                throw new InvalidOperationException("Door moved while blocked.");
            motion.Held = 0;
            motion.Since = 50;
            motion.Goal = 0;
            if (motion.At(51, .72f) != 0)
                throw new InvalidOperationException("Door failed to close.");

            const float width = 1.82f;
            foreach (float radius in new[] { .187f, .39f })
            {
                float padding = radius + .102f + .08f;
                if (!DoorMotion.Intersects(.91f, .85f, padding, width, 0, 1)
                    || !DoorMotion.Intersects(.91f, .85f, padding, width, 1, 0)
                    || !DoorMotion.Intersects(width, 0, padding, width, 0, 1)
                    || DoorMotion.Intersects(.91f, 0, padding, width, 1, 1)
                    || DoorMotion.Intersects(.91f, 2.3f, padding, width, 1, 0)
                    || DoorMotion.Intersects(.91f, -.7f, padding, width, 0, 1))
                    throw new InvalidOperationException("Door sweep does not match the entryway.");
            }
            Debug.Log("[Camp] Door timing, pause and clearance checks passed.");
        }
    }
}
