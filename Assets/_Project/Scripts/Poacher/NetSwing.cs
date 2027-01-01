using Chameleon.Players;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Poacher
{
    public struct SwingPose
    {
        public float Draw, Hit, Follow;
        private float _strikeAngle, _followAngle;
        // Lift the shaft to vertical, then turn the opening 180° around it.
        // Both views use this exact frame. The forward stroke brings the rim onto the reticle.
        internal Quaternion GripRotation(float carry, float use) =>
            Quaternion.Euler(-90 - 5 * Draw + _strikeAngle * Hit + _followAngle * Follow + 8 * carry + 12 * use,
                6 * Draw - 26 * Hit, 0) * Quaternion.AngleAxis(180, Vector3.forward);

        public static SwingPose Sample(float elapsed, NetSwingConfig cfg)
        {
            if (elapsed < 0 || elapsed >= cfg.Windup + cfg.Recovery) return default;
            float t = elapsed / cfg.Windup;
            float recovery = Mathf.Clamp01((elapsed - cfg.Windup) / cfg.Recovery);
            float strike = Mathf.SmoothStep(0, 1, (t - cfg.DrawFraction) / (1 - cfg.DrawFraction));
            return new SwingPose
            {
                _strikeAngle = cfg.SwingDegrees,
                _followAngle = cfg.FollowDegrees,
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
        private Quaternion _netRest, _armRest, _handRest;
        private bool _cancelled;

        private void Awake()
        {
            _netRest = _net.localRotation;
            _armRest = _forearm.localRotation;
            _handRest = _net.parent.localRotation;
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
        }

        // FBX bind axes converted from art-src/poacher/poacher.py. The shaft and rim share
        // a rigid bone parented to the gripping hand. Apply after the stride has posed the arm.
        private static readonly Quaternion Bind = Quaternion.LookRotation(new Vector3(.449f, .829f, .337f), Vector3.forward);
        private readonly Collider[] _obstacles = new Collider[16];
        private float _size = 1;

        internal void Align(PoacherController hunter, float use)
        {
            float pitch = Mathf.Clamp(hunter.Movement.Motion.Pitch, -55, 55);
            Quaternion grip = transform.rotation * Quaternion.Euler(pitch, 0, 0) *
                Pose.GripRotation(hunter.Carrying ? 1 : 0, use);
            _net.parent.rotation = grip * Quaternion.Inverse(Bind);
            _net.localRotation = _netRest;
            float scale = 1;
            while (scale > .08f)
            {
                // In the authored net the bag hangs behind the hoop. Bound its full sweep.
                int count = Physics.OverlapBoxNonAlloc(_net.position + grip * new Vector3(0, -.09f, .36f) * scale,
                    new Vector3(.18f, .27f, .64f) * scale, _obstacles, grip,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore);
                bool clear = count < _obstacles.Length;
                for (int j = 0; j < count && clear; j++) clear = _obstacles[j].transform.IsChildOf(transform);
                if (clear) break;
                scale *= .73f;
            }
            if (scale <= .08f) scale = .001f;
            _size = Mathf.Min(scale, Mathf.Lerp(_size, scale, 1 - Mathf.Exp(-Time.deltaTime * hunter.Config.PoseResponse)));
            _net.localScale = Vector3.one * _size;
        }

        private void OnDisable() => Restore();
        private void Restore()
        {
            Pose = default;
            if (_forearm) _forearm.localRotation = _armRest;
            if (_net)
            {
                _net.parent.localRotation = _handRest;
                _net.localRotation = _netRest;
                _net.localScale = Vector3.one;
            }
        }
    }
}
