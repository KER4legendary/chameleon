using Unity.Netcode;
using UnityEngine;

namespace Chameleon.Players
{
    /// Owner-authoritative синхронизация позиции (прототип недели 0).
    /// Владелец пишет позицию в NetworkVariable, остальные плавно догоняют.
    /// Впоследствии заменится на полноценный NetworkTransform/кастом.
    public sealed class OwnerNetTransform : NetworkBehaviour
    {
        [SerializeField] private float _lerpSpeed = 12f;

        private readonly NetworkVariable<Vector3> _netPosition =
            new NetworkVariable<Vector3>(
                default,
                NetworkVariableReadPermission.Everyone,
                NetworkVariableWritePermission.Owner);

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
                _netPosition.Value = transform.position;
        }

        private void Update()
        {
            if (IsOwner)
            {
                if (_netPosition.Value != transform.position)
                    _netPosition.Value = transform.position;
            }
            else
            {
                transform.position = Vector3.Lerp(
                    transform.position,
                    _netPosition.Value,
                    Time.deltaTime * _lerpSpeed);
            }
        }
    }
}
