using Chameleon.Core;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // All candidate paths originate at the actual entry, never at the far side of the prop.
    internal static class ShelterAccess
    {
        private const int Layers = Physics.AllLayers;
        private const QueryTriggerInteraction Solid = QueryTriggerInteraction.Ignore;

        internal static bool Reach(MaskTarget item, Vector3 center, Transform actor, float distance, out Vector3 point)
        {
            if (item.ContactFrom(center, actor, distance, out point) &&
                !Physics.Linecast(center, point, Physics.IgnoreRaycastLayer, Solid)) return true;
            Vector3 head = center + Vector3.up * .26f;
            return !Physics.Linecast(center, head, Layers, Solid) &&
                item.ContactFrom(head, actor, distance, out point) &&
                !Physics.Linecast(head, point, Physics.IgnoreRaycastLayer, Solid);
        }

        // Keep the entry and the fallback out of the full sweep of moving doors and panels.
        // Hidden characters must never jam a door or be crushed if somebody closes it.
        internal static bool Stable(PlayerCapture actor, Vector3 feet)
        {
            var motor = actor.Motor;
            float diameter = motor.radius * 2;
            var bounds = new Bounds(feet + motor.center, new Vector3(diameter, motor.height, diameter));
            return !actor.Match.Door.Sweeps(feet, motor.radius) && !actor.Match.World.Sweeps(bounds);
        }

        // If a crowd fills every valid spot after entry, the pre-tested exit is still clear
        // of scenery. Ignore only the intersecting controllers until their bounds separate.
        internal sealed class Crowd
        {
            private readonly System.Collections.Generic.List<CharacterController> _pairs = new();

            internal void Separate(CharacterController motor)
            {
                float r = motor.radius;
                var bottom = motor.transform.position + Vector3.up * r;
                var top = motor.transform.position + Vector3.up * (motor.height - r);
                foreach (var col in Physics.OverlapCapsule(bottom, top, r, Layers, Solid))
                {
                    if (col == motor || !(col is CharacterController other) || Physics.GetIgnoreCollision(motor, other)) continue;
                    Physics.IgnoreCollision(motor, other);
                    _pairs.Add(other);
                }
            }

            internal void Restore(CharacterController motor, bool all)
            {
                for (int i = _pairs.Count - 1; i >= 0; --i)
                {
                    var other = _pairs[i];
                    if (other && !all && motor.bounds.Intersects(other.bounds)) continue;
                    if (other && motor) Physics.IgnoreCollision(motor, other, false);
                    _pairs.RemoveAt(i);
                }
            }
        }

        internal static bool FindExit(PlayerCapture actor, DisguiseCharge visit, out Vector3 exit)
        {
            var motor = actor.Motor;
            var config = actor.Mask.Config;
            Vector3 start = visit.Entry;
            if (Candidate(motor, config, start, start, out exit) && Stable(actor, exit)) return true;
            Vector3 away = Vector3.ProjectOnPlane(start - visit.Contact, Vector3.up).normalized;
            if (away == Vector3.zero) away = -actor.transform.forward;
            const int directions = 16;
            for (int ring = 1; ring <= 3; ring++)
            for (int i = 0; i < directions; i++)
            {
                float angle = (i % 2 == 0 ? 1 : -1) * ((i+1)/2) * (360f / directions);
                var offset = Quaternion.Euler(0, angle, 0) * away * (ring * config.ExitSearch / 3);
                var goal = start + offset;
                if (Vector3.Dot(goal - visit.Contact, away) < 0 ||
                    Vector3.Distance(goal + motor.center, visit.Contact) > config.ObjectReach + motor.radius) continue;
                if (Candidate(motor, config, start, goal, out exit) && Stable(actor, exit)) return true;
            }
            return false;
        }

        private static bool Candidate(CharacterController motor, CamouflageConfig config, Vector3 start,
            Vector3 goal, out Vector3 exit)
        {
            exit = default;
            if (Mathf.Max(Mathf.Abs(goal.x), Mathf.Abs(goal.z)) + motor.radius > config.MapLimit) return false;
            float step = config.MaxLevelChange;
            if (!Physics.Raycast(goal + Vector3.up * step, Vector3.down, out var floor, 2 * step, Layers, Solid) ||
                floor.collider is CharacterController || Vector3.Angle(floor.normal, Vector3.up) > motor.slopeLimit ||
                (WaterZone.Submerged(floor.point) && !WaterZone.Submerged(start))) return false;
            float r = motor.radius;
            float lift = motor.skinWidth + r * (1f / floor.normal.y - 1);
            var foot = floor.point + Vector3.up * lift;
            var bottom = foot + Vector3.up * r;
            var top = foot + Vector3.up * (motor.height - r);
            foreach (var col in Physics.OverlapCapsule(bottom, top, r, Layers, QueryTriggerInteraction.Collide))
            {
                if (col == motor || col == floor.collider) continue;
                if (!col.isTrigger || MaskTargetRegistry.TryGet(col, out _)) return false;
            }
            Vector3 travel = foot - start;
            if ((goal - start).sqrMagnitude > .0001f)
            {
                // Sweep the whole capsule. A centre line alone would cross low fences and door jambs.
                var basePoint = start + Vector3.up * (r + motor.skinWidth * 2);
                var head = start + Vector3.up * (motor.height - r);
                foreach (var hit in Physics.CapsuleCastAll(basePoint, head, r, travel, travel.magnitude, Layers, Solid))
                    if (hit.collider != motor && !(hit.collider is CharacterController)) return false;
                if (!Poacher.CaptureQuery.Visible(start + motor.center, foot + motor.center, motor.transform, motor.transform))
                    return false;
            }
            exit = foot;
            return true;
        }
    }
}
