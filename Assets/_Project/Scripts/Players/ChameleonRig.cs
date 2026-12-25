using System.Collections.Generic;
using UnityEngine;

namespace Chameleon.Players
{
    [DisallowMultipleComponent]
    public sealed class ChameleonRig : MonoBehaviour
    {
        public const int TailSegments = 6;
        [SerializeField] private Transform _torso;
        [SerializeField] private Transform _eyeL, _eyeR;
        [SerializeField] private Transform _tongue;
        public Transform Tongue => _tongue;
        [SerializeField] private Transform[] _tail = new Transform[TailSegments];

        public Transform Torso => _torso;
        public Transform EyeL => _eyeL;
        public Transform EyeR => _eyeR;
        public IReadOnlyList<Transform> Tail => _tail;

        public bool IsValid()
        {
            bool BelowRoot(Transform t) => t && t != transform && t.IsChildOf(transform);
            if (!BelowRoot(_torso) || !BelowRoot(_eyeL) || !BelowRoot(_eyeR) ||
                _tail == null || _tail.Length != TailSegments) return false;
            foreach (var t in _tail) if (!BelowRoot(t)) return false;
            return true;
        }
    }
}
