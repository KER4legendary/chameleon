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
        private readonly AimHighlight _trainingHighlight = new();
        private static RaycastHit[] _hits = new RaycastHit[16];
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
            if (_camouflage && _camouflage.IsProp)
            {
                if (input.CancelMaskPressed || input.MaskPressed) CancelPressed?.Invoke();
                else
                {
                    if (input.PosePressed) _camouflage.ChangePose();
                    _camouflage.RequestLook(input.HoldEyesHeld);
                }
                return;
            }
            if (!_motor.enabled) return;
            if (input.HoldEyesHeld) _camouflage?.HoldEyes();
            if (!_config) return;
            if (input.CancelMaskPressed) { CancelPressed?.Invoke(); return; }
            if (input.MaskPressed) PrimaryPressed?.Invoke(Pick(Camera.main, transform, _motor.bounds.center, _config,
                _player.Capture && _player.Capture.Match));
        }

        private void OnDisable() => _trainingHighlight.Clear();

        private void LateUpdate()
        {
            // Camp draws the preview together with its interaction prompt in RoundClient.
            if (!_player.IsSpawned || !_player.IsClient || !_player.IsOwner || _player.LocalInput == null ||
                (_player.Capture && _player.Capture.Match) || ChameleonInput.Suspended || !_motor.enabled ||
                !_config || !_camouflage || _camouflage.State != CamoState.Normal || _camouflage.Revealed)
            {
                _trainingHighlight.Clear();
                return;
            }
            _trainingHighlight.Show(Pick(Camera.main, transform, _motor.bounds.center, _config), _config.AimGlow);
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
            // NonAlloc returns an unordered subset if full. Retry before choosing the nearest surface.
            int count;
            while ((count = Physics.RaycastNonAlloc(ray, _hits, length, mask, QueryTriggerInteraction.Collide)) == _hits.Length)
                Array.Resize(ref _hits, _hits.Length * 2);
            first = default;
            target = null;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var h = _hits[i];
                if (found && h.distance >= first.distance) continue;
                if (actor && h.collider.transform.IsChildOf(actor)) continue;
                MaskTarget candidate;
                if (Application.isPlaying) MaskTargetRegistry.TryGet(h.collider, out candidate);
                else candidate = h.collider.GetComponentInParent<MaskTarget>();
                if (!candidate && h.collider.isTrigger) continue;
                first = h;
                target = candidate;
                found = true;
            }
            return found;
        }
    }
}
