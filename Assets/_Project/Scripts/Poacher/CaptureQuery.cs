using Chameleon.Camouflage;
using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Poacher
{
    internal static class CaptureQuery
    {
        private const int Layers = Physics.DefaultRaycastLayers;
        private const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;

        internal static bool Visible(Vector3 from, Vector3 to, Transform actor, Transform target)
        {
            Vector3 delta = to - from;
            foreach (var hit in Physics.RaycastAll(from, delta, delta.magnitude, Layers, Ignore))
            {
                if (hit.transform.IsChildOf(actor) || hit.transform.IsChildOf(target)) continue;
                return false;
            }
            return true;
        }

        public static bool InCone(Vector3 forward, Vector3 delta, float coneDegrees)
        {
            delta.y = 0;
            return delta.sqrMagnitude < Mathf.Epsilon ||
                Vector3.Dot(forward, delta.normalized) >= Mathf.Cos(coneDegrees * .5f * Mathf.Deg2Rad);
        }

        internal static PlayerCapture Catch(Transform actor, Vector3 origin, PoacherConfig config, CaptureEvents events)
        {
            Physics.SyncTransforms();
            PlayerCapture best = null;
            float limit = config.Reach;
            // A hidden actor has no capsule. Use the original collider (including tiny triggers)
            // throughout entry, observation and exit. Large props are reachable from their near face.
            foreach (var player in events.Players.Values)
            {
                if (!player || !player.CanBeCaught || !player.Mask.IsProp ||
                    !MaskTargetRegistry.TryResolve(player.Mask.TargetId, out var item)) continue;
                if (!InReach(item, actor, origin, limit, config.ConeDegrees, out float distance)) continue;
                limit = distance;
                best = player;
            }
            // SphereCast misses colliders already inside the starting sphere.
            foreach (var col in Physics.OverlapSphere(origin, config.CastRadius, Layers, Ignore))
                Consider(col, actor, origin, config, events, ref best, ref limit);
            foreach (var hit in Physics.SphereCastAll(origin, config.CastRadius, actor.forward, config.Reach, Layers, Ignore))
                Consider(hit.collider, actor, origin, config, events, ref best, ref limit);
            return best;
        }

        private static void Consider(Collider candidate, Transform actor, Vector3 origin, PoacherConfig config,
                                     CaptureEvents events, ref PlayerCapture best, ref float limit)
        {
            if (!(candidate is CharacterController)) return;
            foreach (var player in events.Players.Values)
            {
                if (!player || player.Mask.IsProp || player.Motor != candidate || !player.CanBeCaught) continue;
                Vector3 delta = player.transform.position - actor.position;
                float distance = delta.magnitude;
                if (distance > limit || !InCone(actor.forward, delta, config.ConeDegrees) ||
                    !Visible(origin, player.Center, actor, player.transform)) continue;
                limit = distance;
                best = player;
            }
        }

        private static bool InReach(MaskTarget item, Transform actor, Vector3 origin, float limit,
            float cone, out float distance)
        {
            distance = 0;
            if (!item.ContactFrom(origin, actor, limit, out var point)) return false;
            distance = Vector3.Distance(origin, point);
            return InCone(actor.forward, point - origin, cone);
        }

        internal static MaskTarget Inspect(Transform actor, Vector3 origin, PoacherConfig config)
        {
            // Select the very same surface whether occupied or empty. Resolve the occupant only on completion.
            MaskTarget best = null;
            float limit = config.InspectReach;
            foreach (var col in Physics.OverlapSphere(origin, limit, Layers, QueryTriggerInteraction.Collide))
            {
                if (!MaskTargetRegistry.TryGet(col, out var item) ||
                    !InReach(item, actor, origin, limit, config.ConeDegrees, out float distance)) continue;
                limit = distance;
                best = item;
            }
            return best;
        }

        // Prefer a clear spot behind the carrier. Never teleport across a wall or onto a roof.
        internal static bool FindDrop(Transform actor, Vector3 origin, CharacterController victim, float distance, out Vector3 position)
        {
            const int directions = 16;
            float clearance = victim.skinWidth * 2;
            float rise = origin.y - actor.position.y;
            for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < directions; i++)
            {
                Vector3 heading = Quaternion.Euler(0, i * (360f / directions), 0) * -actor.forward;
                Vector3 start = origin + heading * (distance * (ring == 0 ? 1f : .65f));
                if (!Physics.Raycast(start, Vector3.down, out var ground, rise + distance, Layers, Ignore) ||
                    ground.collider is CharacterController || Vector3.Angle(ground.normal, Vector3.up) > victim.slopeLimit ||
                    ground.point.y - actor.position.y > victim.stepOffset) continue;
                Vector3 foot = ground.point + Vector3.up * (clearance + victim.radius * (1f / ground.normal.y - 1f));
                if (!Visible(origin, foot + victim.center, actor, victim.transform) ||
                    Physics.CheckCapsule(foot + Vector3.up * victim.radius, foot + Vector3.up * (victim.height - victim.radius),
                                         victim.radius, Layers, Ignore)) continue;
                position = foot;
                return true;
            }
            position = default;
            return false;
        }
    }
}
