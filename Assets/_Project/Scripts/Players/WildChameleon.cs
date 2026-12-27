using Chameleon.Camouflage;
using Chameleon.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Chameleon.Players
{
    // Host-only steering, using the same motor, mask checks and capture state as a guest.
    internal sealed class WildChameleon
    {
        private enum Temper { Cautious, Explorer, Bold }
        private readonly Temper _temper;
        private readonly PlayerCapture _actor;
        private readonly NetworkLocomotion _motion;
        private readonly Collider[] _nearby = new Collider[48];
        private readonly Vector3[] _corners = new Vector3[64];
        private readonly NavMeshPath _path = new NavMeshPath();
        private Vector3 _direction, _progress;
        private double _nextThink, _nextMove, _nextMask, _escapeAt, _visit, _repath, _stuck, _observe;
        private float _fall;
        private int _site, _count, _corner;
        private bool _fleeing;
        private RoundConfig Config => _actor.Match.Config;

        internal WildChameleon(PlayerCapture actor, NetworkLocomotion motion)
        {
            _actor = actor;
            _motion = motion;
            _temper = (Temper)(actor.ActorId % 3);
            _site = (int)(actor.ActorId % 8);
        }

        public void Tick(double now)
        {
            var match = _actor.Match;
            if (!match || match.Ended || match.State.Phase == RoundPhase.Lobby || !match.Actors.Hunter) return;
            if (!_actor.IsFree)
            {
                _fall = 0;
                _nextThink = _repath = _observe = _stuck = 0;
                _count = 0;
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
            var mask = _actor.Mask;
            if (mask.IsProp)
            {
                _fall = 0;
                if (now >= _nextThink)
                {
                    _nextThink = now + Config.BotThink;
                    Observe(now);
                }
                return;
            }
            if (now >= _nextThink)
            {
                _nextThink = now + Config.BotThink;
                Think(now, match.Actors.Hunter.transform.position);
            }
            if (mask.IsProp) return;
            float speed = _fleeing ? Config.BotRun : Config.BotWalk;
            if (WaterZone.Submerged(t.position)) speed *= movement.WaterMultiplier;
            if (_direction.sqrMagnitude > 0)
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(_direction), movement.TurnSpeed * dt);
            _fall = motor.isGrounded && _fall <= 0 ? -movement.GroundStickSpeed : _fall - movement.Gravity * dt;
            Vector3 start = t.position;
            Vector3 velocity = _direction * speed;
            CollisionFlags flags = motor.Move((velocity + Vector3.up * _fall) * dt);
            Vector3 delta = t.position - start;
            delta.y = 0;
            float actual = delta.magnitude / dt;
            if ((flags & CollisionFlags.Sides) != 0 && actual < speed * .5f && _direction != Vector3.zero)
            {
                _direction = Quaternion.Euler(0, Random.Range(95f, 265f), 0) * _direction;
                _nextThink = now + Config.BotThink;
            }
            _motion.Publish(actual, _fleeing && speed > 0);
        }

        private Vector3 Explore(Vector3 p, double now)
        {
            var world = _actor.Match.World;
            var sites = world.Sites;
            if (_visit == 0) _visit = now + Config.BotVisit;
            var goal = sites[_site].position;
            if (now >= _visit || (goal - p).sqrMagnitude < 3)
            {
                _site = (_site + Random.Range(1, sites.Length)) % sites.Length;
                goal = sites[_site].position;
                _visit = now + Config.BotVisit * (_temper == Temper.Explorer ? .63f : 1f);
                _repath = 0;
            }
            if (now >= _repath)
            {
                _repath = now + Config.BotRepath + Random.value;
                _count = world.Routes.Path(p, goal, _path) ? _path.GetCornersNonAlloc(_corners) : 0;
                _corner = 1;
            }
            while (_corner < _count && (_corners[_corner]-p).sqrMagnitude < .24f) _corner++;
            Vector3 heading = (_corner < _count ? _corners[_corner] : goal) - p;
            heading.y = 0;
            return heading.normalized;
        }

        private void ChooseMask(double now)
        {
            var mask = _actor.Mask;
            _nextMask = now + Config.BotMaskSearch;
            if (!_fleeing && Random.value > Config.BotHideChance) return;
            int n = Physics.OverlapSphereNonAlloc(_actor.Center, mask.Config.ObjectReach,
                _nearby, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float best = float.NegativeInfinity;
            MaskTarget chosen = null;
            for (int i = 0; i < n; ++i)
            {
                if (!MaskTargetRegistry.TryGet(_nearby[i], out var target) ||
                    _actor.Match.Reservations.Occupied(target.TargetId)) continue;
                float score = Random.value - .29f*Vector3.Distance(target.ClosestTo(_actor.Center), _actor.Center);
                if (score <= best || !ShelterAccess.Reach(target, _actor.Center, _actor.transform, mask.Config.ObjectReach, out _)) continue;
                best = score;
                chosen = target;
            }
            if (!chosen) return;
            if (!mask.Enter(chosen)) return;
            _nextMask = now + Config.BotHideCooldown;
            _observe = now + (_temper == Temper.Cautious ? 3 : 1) * Config.BotThink;
            _stuck = _repath = 0;
        }

        private void Observe(double now)
        {
            var mask = _actor.Mask;
            var hunter = _actor.Match.Actors.Hunter;
            if (mask.State == CamoState.ObjectHidden)
            {
                // A close footstep or swing can prompt a look. No bearing or pursuit through cover.
                bool noise = (hunter.Movement.Motion.PlanarSpeed > .1f || hunter.Action == CaptureAction.Swing) &&
                    (hunter.Position - mask.Charge.Contact).sqrMagnitude < Config.BotAlert * Config.BotAlert;
                float chance = Config.BotPeekChance * (_temper == Temper.Cautious ? .4f : _temper == Temper.Bold ? 1.5f : 1);
                if (now >= _observe && (noise || Random.value < chance))
                {
                    mask.SetLook(true);
                    _observe = now + mask.Config.BotPeekSeconds;
                }
            }
            else if (mask.State == CamoState.ObjectPeeking)
            {
                if (now >= _observe)
                {
                    mask.SetLook(false);
                    _observe = now + Config.BotThink * 3;
                    if (_temper == Temper.Explorer && Random.value < Config.BotHideChance) mask.Leave();
                    return;
                }
                Vector3 point = mask.Charge.View.Center;
                if (mask.Eyes < .8f || !Poacher.CaptureQuery.Visible(point, hunter.Position, _actor.transform, hunter.transform)) return;
                var angle = Quaternion.LookRotation(hunter.Position - point).eulerAngles;
                mask.AimEyes(new Vector2(angle.y, Mathf.DeltaAngle(0, angle.x)));
                if (_temper == Temper.Cautious) mask.SetLook(false);
            }
        }

        private void Think(double now, Vector3 hunter)
        {
            var p = _actor.transform.position;
            Vector3 away = p - hunter;
            away.y = 0;
            float alert = Config.BotAlert * (_temper == Temper.Cautious ? 1.22f : 1);
            _fleeing = away.sqrMagnitude < alert * alert;
            var mask = _actor.Mask;
            mask.SetColor(_fleeing || _temper == Temper.Cautious || mask.SecondsLeft <= 0);
            if (!mask.IsProp && mask.SecondsLeft > 0 && now >= _nextMask && !_actor.BlocksMask) ChooseMask(now);
            if (mask.IsProp) return;

            var heading = _fleeing ? away.normalized : Explore(p, now);
            if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > Config.BotBoundary)
                heading = new Vector3(-p.x, 0, -p.z).normalized;
            if (_stuck == 0 || (p - _progress).sqrMagnitude > .32f)
            {
                _progress = p;
                _stuck = now + Config.BotStuck;
            }
            else if (now > _stuck)
            {
                heading = Quaternion.Euler(0, Random.Range(117f,243f),0) * _actor.transform.forward;
                _visit = _repath = _stuck = 0;
                _count = 0;
            }
            if (_fleeing) heading = Quaternion.Euler(0, Random.Range(-Config.BotTurn, Config.BotTurn), 0) * heading;
            if (heading.sqrMagnitude < .01f) heading = _actor.transform.forward;
            float best = float.NegativeInfinity;
            _direction = Vector3.zero;
            for (int i = 0; i < 9; ++i)
            {
                float angle = (i%2 == 0 ? 1 : -1) * ((i+1)/2) * 45;
                Vector3 d = Quaternion.Euler(0, angle, 0) * heading;
                float reach = Config.BotLookAhead * (i > 4 ? .58f : 1);
                Vector3 probe = p + d * reach;
                if (!Physics.Raycast(probe + Vector3.up, Vector3.down, out var hit, 2f, ~0,
                    QueryTriggerInteraction.Ignore) || hit.collider is CharacterController ||
                    Mathf.Abs(hit.point.y - p.y) > reach*.84f || Vector3.Angle(hit.normal, Vector3.up) > _actor.Motor.slopeLimit) continue;
                bool wet = WaterZone.Submerged(hit.point);
                if (wet && !WaterZone.Submerged(p) && hit.point.y < -.49f && _temper != Temper.Bold) continue;
                Vector3 destination = hit.point + _actor.Motor.center;
                if (Physics.SphereCast(_actor.Center, _actor.Motor.radius, destination - _actor.Center,
                    out _, reach, ~0, QueryTriggerInteraction.Ignore)) continue;
                float score = Vector3.Dot(d, heading) - (wet ? .29f : 0);
                if (_fleeing && Physics.Linecast(hunter + Vector3.up, destination, out var cover,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !(cover.collider is CharacterController))
                    score += .76f;
                if (score > best) { best = score; _direction = d; }
                if (!_fleeing && i == 0 && !wet) break;
            }
        }
    }
}
