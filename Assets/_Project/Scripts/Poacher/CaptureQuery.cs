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
                if (!player || player.Motor != candidate || !player.CanBeCaught) continue;
                Vector3 delta = player.transform.position - actor.position;
                float distance = delta.magnitude;
                if (distance > limit || !InCone(actor.forward, delta, config.ConeDegrees) ||
                    !Visible(origin, (player.Mask ? player.Mask.InspectPoint : player.Center), actor, player.transform)) continue;
                limit = distance;
                best = player;
            }
        }

        internal static MaskTarget Inspect(Transform actor, Vector3 origin, PoacherConfig config,
            CaptureEvents actors, out PlayerCapture disguised)
        {
            // A copy has only the player's capsule. Inspect it at its current position
            // even if the original object is now far away.
            disguised = null;
            float closest = config.InspectReach;
            foreach (var player in actors.Players.Values)
            {
                if (!player || !player.IsSpawned || !player.Mask || !player.Mask.IsProp) continue;
                Vector3 point = player.Mask.InspectPoint;
                float distance = Mathf.Max(0, Vector3.Distance(origin, point) - player.Motor.radius);
                if (distance > closest || !InCone(actor.forward, point - origin, config.ConeDegrees) ||
                    !Visible(origin, (player.Mask ? player.Mask.InspectPoint : player.Center), actor, player.transform)) continue;
                closest = distance;
                disguised = player;
            }
            if (disguised && MaskTargetRegistry.TryResolve(disguised.Mask.TargetId, out var original)) return original;
            disguised = null;
            MaskTarget best = null;
            float limit = config.InspectReach;
            foreach (var col in Physics.OverlapSphere(origin, limit, Layers, Ignore))
            {
                if (!MaskTargetRegistry.TryGet(col, out var item)) continue;
                Vector3 point = item.ClosestTo(origin);
                float distance = Vector3.Distance(origin, point);
                if (distance > limit || !InCone(actor.forward, point - origin, config.ConeDegrees) ||
                    !Visible(origin, point, actor, item.transform)) continue;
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
