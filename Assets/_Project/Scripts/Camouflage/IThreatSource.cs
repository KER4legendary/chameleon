using UnityEngine;

namespace Chameleon.Camouflage
{
    /// <summary>Local view of a threat; its provider owns its lifetime and registers it with LocalThreats.</summary>
    public interface IThreatSource
    {
        Vector3 Position { get; }
        bool IsSuspicious { get; }
    }
}
