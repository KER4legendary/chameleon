using Chameleon.Camouflage;
using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Poacher
{
    // Both originals and moving copies compete for the same horizontal aim.
    // Use surface distance for reach and the centre for alignment.
    public struct InspectionFocus
    {
        private readonly Vector3 _forward;
        private readonly float _range;
        private float _alignment, _distance;

        public InspectionFocus(Vector3 forward, float coneDegrees, float range)
        {
            forward.y = 0;
            _forward = forward.normalized;
            _alignment = Mathf.Cos(coneDegrees * .5f * Mathf.Deg2Rad);
            _range = range;
            _distance = float.PositiveInfinity;
        }

        public bool Prefer(Vector3 offset, float distance)
        {
            if (distance > _range) return false;
            offset.y = 0;
            float alignment = offset.sqrMagnitude < Mathf.Epsilon ? 1f : Vector3.Dot(_forward, offset.normalized);
            if (alignment < _alignment || (alignment == _alignment && distance >= _distance)) return false;
            _alignment = alignment;
            _distance = distance;
            return true;
        }
    }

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
                    !Visible(origin, player.Center, actor, player.transform)) continue;
                limit = distance;
                best = player;
            }
        }

        internal static MaskTarget Inspect(Transform actor, Vector3 origin, PoacherConfig config,
            CaptureEvents actors, out PlayerCapture disguised, Vector3? previewDirection = null)
        {
            disguised = null;
            MaskTarget best = null;
            var focus = new InspectionFocus(previewDirection ?? actor.forward, config.ConeDegrees, config.InspectReach);
            foreach (var col in Physics.OverlapSphere(origin, config.InspectReach, Layers, Ignore))
            {
                if (!MaskTargetRegistry.TryGet(col, out var item)) continue;
                Vector3 point = item.ClosestTo(origin);
                float distance = Vector3.Distance(origin, point);
                if (Visible(origin, point, actor, item.transform) && focus.Prefer(col.bounds.center - origin, distance))
                    best = item;
            }
            // The original can be far away. Only the player's current position
            // matters for inspecting a copy.
            foreach (var player in actors.Players.Values)
            {
                if (!player || !player.IsSpawned || !player.Mask || !player.Mask.IsProp ||
                    !MaskTargetRegistry.TryResolve(player.Mask.TargetId, out var original)) continue;
                Vector3 center = player.Center;
                float distance = Mathf.Max(0, Vector3.Distance(origin, center) - player.Motor.radius);
                if (distance > config.InspectReach || !Visible(origin, center, actor, player.transform) ||
                    !focus.Prefer(center - origin, distance)) continue;
                best = original;
                disguised = player;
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
