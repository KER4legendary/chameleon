using System;
using Unity.Netcode;
using Chameleon.Core;

namespace Chameleon.Evidence
{
    public struct Contribution : INetworkSerializeByMemcpy, IEquatable<Contribution>
    {
        public ulong Owner;
        public int Pocket, LastShot;
        public byte Key;
        public double CameraReady, SafeReady;
        public bool Equals(Contribution other) => Owner == other.Owner && Pocket == other.Pocket &&
            LastShot == other.LastShot && Key == other.Key &&
            CameraReady == other.CameraReady && SafeReady == other.SafeReady;
    }

    public static class CaseLedger
    {
        public static int PhotoValue(float distance, bool carrying, RoundConfig config)
        {
            if (!(distance >= 0 && distance <= config.CameraRange)) return 0;
            return carrying ? config.CarryPhoto : config.Photo;
        }

        // The server resolves visibility and the carrier once, during this shutter command.
        public static bool Photograph(ref Contribution file, ref RoundState round, int sequence, int value, double now, RoundConfig config)
        {
            if (round.Phase != RoundPhase.CaseBuilding || sequence <= file.LastShot || now < file.CameraReady) return false;
            file.LastShot = sequence;
            file.CameraReady = now + config.PhotoCooldown;
            file.Pocket += value;
            round.Total += value;
            return true;
        }

        public static int Confiscate(ref Contribution file, ref RoundState round)
        {
            int seized = file.Pocket;
            round.Safe += seized;
            round.Total -= seized;
            file.Pocket = 0;
            if (file.Key != 0) round.KeyReady = 0;
            file.Key = 0;
            return seized;
        }

        public static bool Open(ref Contribution file, ref RoundState round, int pin, double now, RoundConfig cfg)
        {
            if (now < file.SafeReady) return false;
            file.SafeReady = now + cfg.Lockout;
            if (pin.ToString("D4") != cfg.Codes[round.Pair]) return false;
            int collected = round.Safe;
            round.Safe = 0;
            if (round.JournalTaken == 0)
            {
                round.JournalTaken = 1;
                collected += cfg.Journal;
            }
            file.Pocket += collected;
            round.Total += collected;
            if (file.Key == 0 && round.KeyReady <= now)
            {
                file.Key = 1;
                round.KeyReady = now + cfg.KeyCooldown;
            }
            return true;
        }
    }
}
