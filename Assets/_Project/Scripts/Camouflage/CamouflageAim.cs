using System;
using Chameleon.Players;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent, RequireComponent(typeof(ChameleonController))]
    public sealed class CamouflageAim : MonoBehaviour
    {
        [SerializeField] private CamouflageConfig _config;
        private ChameleonController _player;
        private CharacterController _motor;
        private ChameleonCamouflage _camouflage;
        public CamouflageConfig Config => _config;
        public event Action<MaskTarget> PrimaryPressed;
        public event Action CancelPressed;

        private void Awake()
        {
            _player = GetComponent<ChameleonController>();
            _motor = GetComponent<CharacterController>();
            _camouflage = GetComponent<ChameleonCamouflage>();
        }

        private void Update()
        {
            var input = _player.LocalInput;
            if (!_player.IsSpawned || !_player.IsClient || !_player.IsOwner || input == null) return;
            if (_camouflage && _camouflage.IsClinging)
            {
                if (input.CancelMaskPressed || input.ClingPressed) CancelPressed?.Invoke();
                else if (input.PosePressed) _camouflage.ChangePose();
                else if (input.MaskPressed) _camouflage.AimSurface(Camera.main, true);
                return;
            }
            if (_camouflage && _camouflage.IsProp)
            {
                if (input.CancelMaskPressed || input.MaskPressed) CancelPressed?.Invoke();
                else
                {
                    _camouflage.RequestLook(input.HoldEyesHeld);
                }
                return;
            }
            if (!_motor.enabled) return;
            if (input.HoldEyesHeld) _camouflage?.HoldEyes();
            if (!_config) return;
            if (input.CancelMaskPressed) { CancelPressed?.Invoke(); return; }
            if (input.ClingPressed && _player.Capture && _player.Capture.Match)
            {
                _camouflage.AimSurface(Camera.main, false);
                return;
            }
            if (input.MaskPressed) PrimaryPressed?.Invoke(Pick(Camera.main, transform, _motor.bounds.center, _config,
                _player.Capture && _player.Capture.Match));
        }

        public static MaskTarget Pick(Camera camera, Transform actor, Vector3 actorCenter, CamouflageConfig config, bool camp = false)
        {
            if (!camera || !config) return null;
            var ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var length = Vector3.Distance(ray.origin, actorCenter) +
                (camp ? Mathf.Max(config.ObjectReach, config.AimDistance) : config.AimDistance);
            if (!FirstHit(ray, length, config.AimMask, actor, out var hit, out var target) || !target ||
                !target.isActiveAndEnabled || !target.IsConfigured) return null;
            if (Application.isPlaying && (!MaskTargetRegistry.TryResolve(target.TargetId, out var resolved) || resolved != target))
                return null;
            if (camp) return ShelterAccess.Reach(target, actorCenter, actor, config.ObjectReach, out _) ? target : null;
            var delta = hit.point - actorCenter;
            var range = delta.magnitude;
            if (range > config.AimDistance) return null;
            // Камера может заглянуть за угол, но рука игрока не проходит сквозь стену.
            if (range > 0f && FirstHit(new Ray(actorCenter, delta / range), range, config.AimMask, actor,
                    out _, out var visible) && visible != target &&
                (!target.Surface || !target.Surface.isTrigger || !target.ContactFrom(actorCenter, actor, config.AimDistance, out _)))
                return null;
            return target;
        }

        private static bool FirstHit(Ray ray, float length, LayerMask mask, Transform actor,
            out RaycastHit first, out MaskTarget target)
        {
            var hits = Physics.RaycastAll(ray, length, mask, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                if (actor && h.collider.transform.IsChildOf(actor)) continue;
                MaskTarget candidate;
                if (Application.isPlaying) MaskTargetRegistry.TryGet(h.collider, out candidate);
                else candidate = h.collider.GetComponentInParent<MaskTarget>();
                if (!candidate && h.collider.isTrigger) continue;
                first = h; target = candidate; return true;
            }
            first = default; target = null; return false;
        }
    }
}
