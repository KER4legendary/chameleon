using System;
using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Camouflage
{
    [DisallowMultipleComponent]
    public sealed class DebugThreatDummy : MonoBehaviour, IThreatSource
    {
        [SerializeField] private CalmnessConfig _config;
        [SerializeField] private Transform _aimPoint;
        [SerializeField] private bool _isSuspicious;
        private Vector3 _center;
        public Vector3 Position => _aimPoint ? _aimPoint.position : transform.position;
        public bool IsSuspicious => _isSuspicious;
        public CalmnessConfig Config => _config;

        private void Awake() => _center = transform.position;
        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (!_config) { Debug.LogError("Debug threat needs a CalmnessConfig.", this); enabled = false; return; }
            LocalThreats.Register(this);
        }
        private void OnDisable() => LocalThreats.Unregister(this);
        private void Update()
        {
            var manager = NetworkManager.Singleton;
            double seconds = manager && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
            transform.position = PositionAt(_center, seconds, _config);
        }
        public static Vector3 PositionAt(Vector3 center, double seconds, CalmnessConfig config)
        {
            double period = Math.Max(.01d, config.DebugPeriod);
            return center + Vector3.right * (float)(config.DebugAmplitude * Math.Sin((seconds % period) / period * (Math.PI * 2d)));
        }
    }
}
