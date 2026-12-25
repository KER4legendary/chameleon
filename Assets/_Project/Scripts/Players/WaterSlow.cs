using UnityEngine;

namespace Chameleon.Players
{
    [DisallowMultipleComponent, RequireComponent(typeof(ChameleonController))]
    public sealed class WaterSlow : MonoBehaviour, ILocomotionModifier
    {
        private ChameleonController _player;
        private void Awake() => _player = GetComponent<ChameleonController>();
        public float SpeedMultiplier => WaterZone.Submerged(transform.position) ? _player.Config.WaterMultiplier : 1f;
    }
}
