using Chameleon.Camouflage;
using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Poacher
{
    internal static class CaptureQuery
    {
        private const int Layers = Physics.DefaultRaycastLayers;
        private const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;

        private static readonly RaycastHit[] Obstacles = new RaycastHit[32];

        internal static bool Visible(Vector3 from, Vector3 to, Transform actor, Transform target)
        {
            Vector3 delta = to - from;
            int count = Physics.RaycastNonAlloc(from, delta, Obstacles, delta.magnitude, Layers, Ignore);
            if (count == Obstacles.Length) return false;
            for (int i = 0; i < count; ++i)
            {
                var hit = Obstacles[i];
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

        internal static PlayerCapture Catch(Transform actor, Vector3 origin, PoacherConfig config, CaptureEvents events, Vector3 aim = default)
        {
            Physics.SyncTransforms();
            PlayerCapture best = null;
            float limit = config.Reach;
            // Always test from the eye as well as the hand. A chest-height ray alone can
            // catch a player through the bottom of a window the camera cannot see through.
            foreach (var player in events.Players.Values)
            {
                if (!player || !player.CanBeCaught || !player.Mask) continue;
                float distance;
                if (player.Mask.IsProp)
                {
                    if (!MaskTargetRegistry.TryResolve(player.Mask.TargetId, out var item) ||
                        !InReach(item, actor, origin, limit, config, aim, out distance)) continue;
                }
                else
                {
                    distance = player.Mask.IsClinging ? Vector3.Distance(player.Center, origin) :
                        Vector3.Distance(player.transform.position, actor.position);
                    var forward = Facing(actor, aim);
                    var delta = player.Center - origin;
                    var closest = origin + forward * Mathf.Clamp(Vector3.Dot(delta, forward), 0, limit);
                    var motor = player.Motor;
                    float half = Mathf.Max(0, .5f * motor.height - motor.radius);
                    var axis = player.Center + Vector3.up * Mathf.Clamp(closest.y - player.Center.y, -half, half);
                    if (distance > limit || !InCone(forward, delta, config.ConeDegrees) ||
                        Vector3.Distance(closest, axis) > config.CastRadius + motor.radius ||
                        !Visible(origin, player.Center, actor, player.transform) ||
                        !InView(actor, player.Center, player.transform, config, aim)) continue;
                }
                limit = distance;
                best = player;
            }
            return best;
        }

        private static Vector3 Facing(Transform actor, Vector3 aim) =>
            aim == Vector3.zero ? actor.forward : Vector3.ProjectOnPlane(aim, Vector3.up).normalized;

        private static bool InView(Transform actor, Vector3 point, Transform target, PoacherConfig config, Vector3 aim)
        {
            if (aim == Vector3.zero) return true;
            Vector3 eye = actor.position + Vector3.up * config.PivotHeight;
            return Vector3.Dot(aim, (point - eye).normalized) >= Mathf.Cos(.5f * config.ConeDegrees * Mathf.Deg2Rad)
                && Visible(eye, point, actor, target);
        }

        private static bool InReach(MaskTarget item, Transform actor, Vector3 origin, float limit,
            PoacherConfig config, Vector3 aim, out float distance)
        {
            distance = 0;
            if (!item.ContactFrom(origin, actor, limit, out var point)) return false;
            distance = Vector3.Distance(origin, point);
            return InCone(Facing(actor, aim), point - origin, config.ConeDegrees) && InView(actor, point, item.transform, config, aim);
        }

        internal static MaskTarget Inspect(Transform actor, Vector3 origin, PoacherConfig config, Vector3 aim)
        {
            // Select the very same surface whether occupied or empty. Resolve the occupant only on completion.
            MaskTarget best = null;
            float limit = config.InspectReach;
            foreach (var col in Physics.OverlapSphere(origin, limit, Layers, QueryTriggerInteraction.Collide))
            {
                if (!MaskTargetRegistry.TryGet(col, out var item) ||
                    !InReach(item, actor, origin, limit, config, aim, out float distance)) continue;
                limit = distance;
                best = item;
            }
            return best;
        }
    }
}
