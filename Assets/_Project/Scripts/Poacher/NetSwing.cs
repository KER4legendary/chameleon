using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Poacher
{
    public struct SwingPose
    {
        public float Draw, Hit, Follow;
        public static SwingPose Sample(float elapsed, NetSwingConfig cfg)
        {
            if (elapsed < 0 || elapsed >= cfg.Windup + cfg.Recovery) return default;
            float t = elapsed / cfg.Windup;
            float recovery = Mathf.Clamp01((elapsed - cfg.Windup) / cfg.Recovery);
            float strike = Mathf.SmoothStep(0, 1, (t - cfg.DrawFraction) / (1 - cfg.DrawFraction));
            return new SwingPose
            {
                Draw = Mathf.SmoothStep(0, 1, t / cfg.DrawFraction) * (1 - strike),
                Hit = strike * (1 - Mathf.SmoothStep(0, 1, recovery)),
                Follow = Mathf.Sin(recovery * Mathf.PI) * (1 - recovery)
            };
        }
    }

    [DefaultExecutionOrder(40), DisallowMultipleComponent, RequireComponent(typeof(ChameleonController))]
    public sealed class NetSwing : NetworkBehaviour
    {
        [SerializeField] private NetSwingConfig _config;
        [SerializeField] private Transform _net, _forearm;
        private readonly NetworkVariable<double> _started = new NetworkVariable<double>(double.NegativeInfinity);
        public bool Active => IsSpawned && NetworkManager.ServerTime.Time - _started.Value < _config.Windup + _config.Recovery;
        public SwingPose Pose { get; private set; }
        private Quaternion _netRest, _armRest;
        private bool _cancelled;

        private void Awake()
        {
            _netRest = _net.localRotation;
            _armRest = _forearm.localRotation;
        }

        internal void Begin(double time)
        {
            if (IsServer) _started.Value = time;
        }

        internal void Cancel()
        {
            if (IsServer) _started.Value = double.NegativeInfinity;
        }

        private void LateUpdate()
        {
            if (!IsSpawned || !IsClient) { Restore(); return; }
            float elapsed = (float)(NetworkManager.ServerTime.Time - _started.Value);
            bool cancelled = double.IsNegativeInfinity(_started.Value);
            if (cancelled && (!_cancelled || Pose.Draw + Pose.Hit > 0))
            {
                // A released button eases out from the last displayed pose, without an impact.
                float falloff = Mathf.Exp(-Time.deltaTime * _config.CancelResponse);
                var p = Pose;
                p.Draw *= falloff;
                p.Hit *= falloff;
                p.Follow = 0;
                Pose = p.Draw + p.Hit < .001f ? default : p;
            }
            else Pose = SwingPose.Sample(elapsed, _config);
            _cancelled = cancelled;
            _forearm.localRotation = _armRest * Quaternion.Euler(-38 * Pose.Draw - _config.LiftDegrees * Pose.Hit, 0, 0);
            _net.localRotation = _netRest * Quaternion.Euler(33 * Pose.Draw + _config.SwingDegrees * Pose.Hit +
                _config.FollowDegrees * Pose.Follow, -20 * Pose.Draw + 10 * Pose.Hit, 0);
        }

        private void OnDisable() => Restore();
        private void Restore()
        {
            Pose = default;
            if (_forearm) _forearm.localRotation = _armRest;
            if (_net) _net.localRotation = _netRest;
        }
    }
}
