using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Camouflage
{
    // Decorative insects follow the same clock on each client. No pickups or gameplay state.
    [DefaultExecutionOrder(260), RequireComponent(typeof(RoundDirector))]
    public sealed class FlyHunt : MonoBehaviour
    {
        [SerializeField] private Vector3[] _spots;
        [SerializeField] private Mesh _body, _wing;
        [SerializeField] private Material _paint;
        private RoundDirector _match;
        private FlyVisual[] _visuals;
        private Camera _camera;
        private bool _visible;

        private void Awake()
        {
            _match = GetComponent<RoundDirector>();
            _visuals = new FlyVisual[_spots.Length];
            _camera = Camera.main;
        }

        private void OnDisable() => HideAll();

        private void HideAll()
        {
            if (!_visible) return;
            _visible = false;
            foreach (var visual in _visuals) visual?.Hide();
        }

        private void LateUpdate()
        {
            if (!_camera || !_match.IsSpawned || !_match.IsClient || _match.Ended || _match.State.Phase == RoundPhase.Lobby)
            {
                HideAll();
                return;
            }
            _visible = true;
            float range = _match.Config.FlyViewDistance;
            float now = (float)_match.Now;
            for (int i = 0; i < _spots.Length; ++i)
            {
                if ((_spots[i] - _camera.transform.position).sqrMagnitude > range * range)
                {
                    _visuals[i]?.Hide();
                    continue;
                }
                var view = _visuals[i] ??= new FlyVisual(transform, _body, _wing, _paint);
                float t = now + i * 2.391f;
                view.Pose(_spots[i] + new Vector3(.25f * Mathf.Cos(t * 1.83f), .12f * Mathf.Sin(t * 3.73f),
                    .21f * Mathf.Sin(t * 2.41f)), t);
            }
        }
    }
}
