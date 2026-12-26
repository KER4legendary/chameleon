using Chameleon.Camouflage;
using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Players
{
    // One instance per server-owned non-player avatar. Clients consume the regular
    // locomotion, disguise, capture, and release snapshots, never AI decisions.
    internal sealed class WildChameleon
    {
        private readonly PlayerCapture _actor;
        private readonly NetworkLocomotion _motion;
        private readonly Collider[] _nearby = new Collider[16];
        private Vector3 _direction;
        private double _nextThink, _nextMove, _nextMask, _escapeAt;
        private float _fall;
        private bool _fleeing;
        private RoundConfig Config => _actor.Match.Config;

        internal WildChameleon(PlayerCapture actor, NetworkLocomotion motion)
        {
            _actor = actor;
            _motion = motion;
        }

        public void Tick(double now)
        {
            var match = _actor.Match;
            if (!match || match.Ended || match.State.Phase == RoundPhase.Lobby || !match.Actors.Hunter) return;
            if (!_actor.IsFree)
            {
                _fall = 0;
                _nextThink = 0;
                if (_actor.State != PlayerCaptureState.Caged) return;
                if (_escapeAt == 0) _escapeAt = now + Config.BotCageSeconds;
                if (now >= _escapeAt)
                {
                    _escapeAt = now + Config.BotThink;
                    match.Actors.Cell.Rescue(_actor.ActorId);
                }
                return;
            }
            _escapeAt = 0;
            if (now < _nextMove) return;
            float dt = 1f / Config.BotTickRate;
            _nextMove = System.Math.Max(now + dt * .5, _nextMove + dt);
            var t = _actor.transform;
            var motor = _actor.Motor;
            var movement = _actor.Movement.Config;
            if (now >= _nextThink)
            {
                _nextThink = now + Config.BotThink;
                Think(now, match.Actors.Hunter.transform.position);
            }
            float speed = _actor.Mask.IsProp ? 0 : _fleeing ? Config.BotRun : Config.BotWalk;
            if (WaterZone.Submerged(t.position)) speed *= movement.WaterMultiplier;
            if (speed > 0 && _direction.sqrMagnitude > 0)
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(_direction), movement.TurnSpeed * dt);
            _fall = motor.isGrounded ? -movement.GroundStickSpeed : _fall - movement.Gravity * dt;
            Vector3 start = t.position;
            CollisionFlags flags = motor.Move((_direction * speed + Vector3.up * _fall) * dt);
            Vector3 delta = t.position - start;
            delta.y = 0;
            float actual = delta.magnitude / dt;
            if ((flags & CollisionFlags.Sides) != 0 && actual < speed * .5f)
            {
                _direction = Quaternion.Euler(0, Random.Range(95f, 265f), 0) * _direction;
                _nextThink = now + Config.BotThink;
            }
            _motion.Publish(actual, _fleeing && speed > 0);
        }

        private void Think(double now, Vector3 hunter)
        {
            var p = _actor.transform.position;
            Vector3 away = p - hunter;
            away.y = 0;
            _fleeing = away.sqrMagnitude < Config.BotAlert * Config.BotAlert;
            if (_actor.Mask.IsProp) return;
            if (now >= _nextMask && !_actor.BlocksMask)
            {
                _nextMask = now + Config.BotMaskSearch;
                if (_fleeing || Random.value < Config.BotHideChance)
                {
                    int n = Physics.OverlapSphereNonAlloc(_actor.Center, _actor.Mask.Config.AimDistance,
                        _nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < n; ++i)
                    {
                        if (!MaskTargetRegistry.TryGet(_nearby[i], out var target)) continue;
                        _actor.Mask.HideBot(target);
                        if (!_actor.Mask.IsProp) continue;
                        _nextMask = now + Config.BotHideCooldown;
                        return;
                    }
                }
            }

            Vector3 heading = _fleeing ? away.normalized : _direction;
            if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > Config.BotBoundary)
                heading = new Vector3(-p.x, 0, -p.z).normalized;
            if (heading.sqrMagnitude == 0) heading = _actor.transform.forward;
            heading = Quaternion.Euler(0, Random.Range(-Config.BotTurn, Config.BotTurn), 0) * heading;
            // Try alternating sides when facing a trunk, a cliff, or water.
            for (int i = 0; i < 7; ++i)
            {
                Vector3 d = Quaternion.Euler(0, (i % 2 == 0 ? 1 : -1) * ((i+1)/2) * 55, 0) * heading;
                if (Physics.SphereCast(_actor.Center, _actor.Motor.radius, d, out _, Config.BotLookAhead,
                    ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p + d * Config.BotLookAhead + Vector3.up, Vector3.down, out var hit,
                    2f, ~0, QueryTriggerInteraction.Ignore) || WaterZone.Submerged(hit.point) ||
                    Vector3.Angle(hit.normal, Vector3.up) > _actor.Motor.slopeLimit) continue;
                _direction = d;
                return;
            }
            _direction = Vector3.zero;
        }
    }
}
