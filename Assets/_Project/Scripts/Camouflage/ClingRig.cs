using UnityEngine;

namespace Chameleon.Camouflage
{
    // Targets in metres relative to the belly on the Player prefab. +Y follows the spine.
    internal static class ClingRig
    {
        private readonly struct Shape
        {
            internal readonly Vector2 Hands, Feet;
            internal readonly float Roll, Twist, Curl;
            internal Shape(float x, float y, float u, float v, float roll = 0, float twist = 0, float curl = 0)
            {
                Hands = new Vector2(x, y);
                Feet = new Vector2(u, v);
                Roll = roll;
                Twist = twist;
                Curl = curl;
            }
        }

        private static readonly Shape[] Poses =
        {
            new(.25f, .20f, .19f, -.22f),
            new(.13f, .31f, .08f, -.27f),
            new(.22f, .14f, .105f, -.13f, curl: .34f),
            new(.27f, .115f, .19f, -.14f, 9, -23),
            new(.11f, .31f, .085f, -.27f, -45),
            new(.105f, .035f, .075f, -.052f, 24, 16, 1)
        };

        // The finger plane is tilted in the authored hand (art-src/chameleon/chameleon.py).
        // Map the wrist-to-finger axis and palm normal into the surface tangent frame.
        private static Quaternion HandBind(int side)
        {
            var fingers = new Vector3(.010f * side, -.063f, .042f);
            var across = new Vector3(.78f * side, 0, -.62f);
            return Quaternion.Inverse(Quaternion.LookRotation(fingers, -side * Vector3.Cross(fingers, across)));
        }
        private static readonly Quaternion LeftPalm = HandBind(-1), RightPalm = HandBind(1);

        // Reject narrow edges or positions where the body would intersect the ground or a neighbour.
        internal static bool Supported(Collider support, SurfaceCling cling, Transform self)
        {
            var frame = Quaternion.LookRotation(-cling.Normal, Vector3.up);
            foreach (var other in Physics.OverlapBox(cling.Center + cling.Normal * .045f,
                new Vector3(.145f, .32f, .13f), frame, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (other != support && !other.transform.IsChildOf(self)) return false;
            for (int side = -1; side <= 1; side += 2)
            {
                if (!Probe(support, cling, frame * Vector3.up * (.23f * side), out _) ||
                    !Probe(support, cling, frame * Vector3.right * (.12f * side), out _)) return false;
            }
            return true;
        }

        private static bool Probe(Collider support, SurfaceCling cling, Vector3 offset, out RaycastHit hit)
        {
            var ray = new Ray(cling.Point + offset + cling.Normal * .22f, -cling.Normal);
            return support.Raycast(ray, out hit, .42f) && Vector3.Dot(hit.normal, cling.Normal) > .25f;
        }

        internal static void Apply(ChameleonCamouflage mask, Transform pelvis, Transform chest, Transform head,
            Transform leftHand, Transform rightHand, Transform leftFoot, Transform rightFoot)
        {
            var cling = mask.Cling;
            var frame = mask.Visual;
            var visit = mask.Attachment;
            var now = mask.Now;
            float weight = cling.Weight(now, mask.Config);
            float blend = cling.Transition(now, mask.Config);
            var from = Poses[(int)cling.Previous];
            var to = Poses[(int)cling.Pose];
            float curl = Mathf.Lerp(from.Curl, to.Curl, blend);
            float twist = Mathf.Lerp(from.Twist, to.Twist, blend);
            var face = Quaternion.LookRotation(-cling.Normal, Vector3.up);
            var rotation = face * Quaternion.Euler(0, 0, Mathf.Lerp(from.Roll, to.Roll, blend));
            var anchor = cling.Center - rotation * Vector3.up * .37f;
            var facing = frame.rotation;
            var scale = new Vector3(1, 1 - .25f * curl, .64f);
            // Solve at the destination, then interpolate the model. During approach the wrists
            // are still several body lengths away, which would otherwise invert the elbow pole.
            frame.SetPositionAndRotation(anchor, rotation);
            frame.localScale = scale;
            pelvis.localPosition = Vector3.Lerp(pelvis.localPosition, new Vector3(0, .258f + .06f*curl, 0), weight);
            chest.localRotation = Quaternion.Slerp(chest.localRotation, Quaternion.Euler(-9, twist, -12 * curl), weight);
            head.localRotation = Quaternion.Slerp(head.localRotation,
                Quaternion.Euler(6 + 43*curl, -62 + twist * .5f, 4), weight);

            var hands = Vector2.Lerp(from.Hands, to.Hands, blend);
            var feet = Vector2.Lerp(from.Feet, to.Feet, blend);
            var support = mask.Support;
            Plant(leftHand, hands, -1, true);
            Plant(rightHand, hands, 1, true);
            Plant(leftFoot, feet, -1, false);
            Plant(rightFoot, feet, 1, false);
            frame.SetPositionAndRotation(Vector3.Lerp(cling.Releasing ? visit.Exit : visit.Entry, anchor, weight),
                Quaternion.Slerp(facing, rotation, weight));
            frame.localScale = Vector3.Lerp(Vector3.one, scale, weight);

            void Plant(Transform tip, Vector2 target, int side, bool hand)
            {
                if (!tip || !support) return;
                Vector3 root = frame.InverseTransformPoint(tip.parent.parent.position);
                float reach = tip.parent.localPosition.magnitude + tip.localPosition.magnitude - .001f;
                Vector3 offset = rotation * new Vector3(side * target.x, target.y, 0);
                // Keep a fallback towards the belly when the shoulder overhangs a narrow trunk.
                Vector3 basePoint = .55f * Vector3.ProjectOnPlane(tip.parent.parent.position - cling.Point, cling.Normal);
                // Find the furthest reachable contact, including the depth of a curved trunk.
                float lo = 0, hi = 1;
                Vector3 goal = default, outward = default;
                for (int i = 0; i < 7; ++i)
                {
                    float t = i == 0 ? 1 : i == 1 ? 0 : (lo + hi) * .5f;
                    if (Probe(support, cling, Vector3.Lerp(basePoint, offset, t), out var hit))
                    {
                        // Transform the plane normal by the transpose of the flattened body frame.
                        // A sole is 42 mm below its ankle, a palm about 14 mm from the wrist plane.
                        var normal = Vector3.Scale(scale, Quaternion.Inverse(rotation) * hit.normal);
                        float thickness = normal.magnitude * (hand ? .014f : .042f);
                        Vector3 local = frame.InverseTransformPoint(hit.point + hit.normal * thickness);
                        if ((local - root).sqrMagnitude <= reach * reach)
                        {
                            goal = local;
                            outward = normal.normalized;
                            lo = t;
                            if (t == 1) break;
                            continue;
                        }
                    }
                    hi = t;
                }
                if (outward == Vector3.zero) return;
                var pole = new Vector3(side, hand ? -.48f : .42f, -.8f);
                Vector3 fingers = new Vector3(side, hand ? target.y * 5 : -.8f, 0);
                var pad = Quaternion.LookRotation(Vector3.ProjectOnPlane(fingers, outward), outward);
                if (hand) pad *= side < 0 ? LeftPalm : RightPalm;
                Solve(frame, tip, goal, pole, pad, weight);
            }
        }

        // Two-bone law of cosines in unscaled model space. Preserve bind lengths and blend
        // local rotations, so that entry, pose transitions and an interrupted exit are continuous.
        private static void Solve(Transform frame, Transform tip, Vector3 goal, Vector3 pole, Quaternion pad, float weight)
        {
            var mid = tip.parent;
            var root = mid.parent;
            var upper = root.localRotation;
            var lower = mid.localRotation;
            var end = tip.localRotation;
            Vector3 delta = goal - frame.InverseTransformPoint(root.position);
            float a = mid.localPosition.magnitude, b = tip.localPosition.magnitude;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a-b) + .001f, a+b - .001f);
            float along = (a*a - b*b + distance*distance) / (2 * distance);
            var axis = delta.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
            var joint = axis * along + bend * Mathf.Sqrt(Mathf.Max(0, a*a - along*along));
            root.rotation = Quaternion.FromToRotation(root.rotation * mid.localPosition, frame.rotation * joint) * root.rotation;
            mid.rotation = Quaternion.FromToRotation(mid.rotation * tip.localPosition,
                frame.rotation * (axis * distance - joint)) * mid.rotation;
            tip.rotation = frame.rotation * pad;
            tip.localRotation = Quaternion.Slerp(end, tip.localRotation, weight);
            mid.localRotation = Quaternion.Slerp(lower, mid.localRotation, weight);
            root.localRotation = Quaternion.Slerp(upper, root.localRotation, weight);
        }
    }
}
