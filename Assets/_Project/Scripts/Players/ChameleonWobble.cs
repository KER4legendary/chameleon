using UnityEngine;

namespace Chameleon.Players
{
    [DefaultExecutionOrder(80), DisallowMultipleComponent, RequireComponent(typeof(ChameleonController))]
    public sealed class ChameleonWobble : MonoBehaviour
    {
        private ChameleonController _player;
        [SerializeField] private Transform _spine;
        private Transform _torso;
        private Quaternion _restRotation;
        private Vector3 _restScale;
        private float _phase;

        private void Awake() => CaptureRestPose();

        public void CaptureRestPose()
        {
            if (_torso) return;
            _player = GetComponent<ChameleonController>();
            var rig = GetComponent<ChameleonRig>();
            if (!_spine && (!rig || !rig.IsValid()))
            {
                Debug.LogError("Wobble requires a visual torso and a complete chameleon rig.", this);
                return;
            }
            _torso = _spine ? _spine : rig.Torso;
            _restRotation = _torso.localRotation;
            _restScale = _torso.localScale;
        }

        private void LateUpdate()
        {
            if (!_player || !_player.IsSpawned) { Restore(); return; }
            if (_player.Stride)
            {
                var gait = _player.Stride.Motion;
                float weight = gait.Weight * gait.Weight * (1f - .8f * gait.Hidden);
                Apply(gait.Phase, weight);
            }
            else Advance(_player.Motion, Time.deltaTime);
        }

        public void Advance(LocomotionSnapshot motion, float dt)
        {
            if (!_torso) return;
            var config = _player.Config;
            if ((!_spine && !motion.IsRunning) || motion.PlanarSpeed <= config.StopSpeedEpsilon)
            {
                Restore();
                return;
            }

            // Длина шага задаёт цикл по пройденному пути, а не по частоте кадров.
            _phase = Mathf.Repeat(_phase + motion.PlanarSpeed * dt / config.StrideLength, 1f);
            var weight = Mathf.Clamp01(motion.PlanarSpeed / Mathf.Max(config.RunSpeed, Mathf.Epsilon));
            Apply(_phase, weight);
        }

        private void Apply(float phase, float weight)
        {
            if (!_torso) return;
            var config = _player.Config;
            var angle = phase * (2f * Mathf.PI);
            var roll = Mathf.Sin(angle) * config.BodyRollDegrees * weight;
            // Два касания земли за цикл. Объём визуала остаётся постоянным.
            var height = 1f + Mathf.Sin(2f * angle) * config.SquashStretchAmount * weight;
            var width = 1f / Mathf.Sqrt(height);
            _torso.localRotation = _restRotation * Quaternion.AngleAxis(roll, Vector3.forward);
            _torso.localScale = Vector3.Scale(_restScale, new Vector3(width, height, width));
        }

        private void Restore()
        {
            _phase = 0f;
            if (!_torso) return;
            _torso.localRotation = _restRotation;
            _torso.localScale = _restScale;
        }

        private void OnDisable() => Restore();
    }
}
