using System.Collections.Generic;

namespace Chameleon.Camouflage
{
    // Owned by one RoundDirector on the server. Host player 0 is a valid occupant.
    public sealed class ObjectReservations
    {
        private readonly Dictionary<ulong, (ulong actor, DisguiseCharge visit)> _visits = new();
        private uint _serial;

        internal uint NextVersion() => ++_serial;

        public bool TryEnter(ulong actor, ref DisguiseCharge visit)
        {
            if (visit.Target == 0 || visit.Mode != CamoState.EnteringObject || _visits.ContainsKey(visit.Target))
                return false;
            visit.Version = NextVersion();
            _visits.Add(visit.Target, (actor, visit));
            return true;
        }

        public bool Occupied(ulong target) => _visits.ContainsKey(target);

        public bool Owns(ulong actor, ulong target, uint version) =>
            _visits.TryGetValue(target, out var current) && current.actor == actor && current.visit.Version == version;

        public void Update(ulong actor, DisguiseCharge visit)
        {
            if (Owns(actor, visit.Target, visit.Version)) _visits[visit.Target] = (actor, visit);
        }

        public void Release(ulong actor, DisguiseCharge visit)
        {
            if (Owns(actor, visit.Target, visit.Version)) _visits.Remove(visit.Target);
        }

        public void Clear() => _visits.Clear();
    }
}
