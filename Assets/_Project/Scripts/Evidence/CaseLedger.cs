using System;
using Unity.Netcode;
using Chameleon.Core;

namespace Chameleon.Evidence
{
    public struct Contribution : INetworkSerializeByMemcpy, IEquatable<Contribution>
    {
        public ulong Owner;
        public int Pocket, Delivered;
        public byte Food, Key;
        public double CameraReady, SafeReady, FoodReady;
        public bool Equals(Contribution other) => Owner == other.Owner && Pocket == other.Pocket &&
            Delivered == other.Delivered && Food == other.Food && Key == other.Key &&
            CameraReady == other.CameraReady && SafeReady == other.SafeReady && FoodReady == other.FoodReady;
    }

    public static class CaseLedger
    {
        public static int PhotoValue(float distance, RoundConfig config)
        {
            if (!(distance >= 0 && distance <= config.CameraRange)) return 0;
            return config.Photo + (int)Math.Round(config.DaringBonus * (1 - distance / config.CameraRange));
        }

        public static int Photograph(ref Contribution file, float distance, double now, RoundConfig config)
        {
            int value = PhotoValue(distance, config);
            if (now < file.CameraReady || value == 0) return 0;
            file.CameraReady = now + config.PhotoCooldown;
            file.Pocket += value;
            return value;
        }

        public static void Confiscate(ref Contribution file, ref RoundState round)
        {
            round.Safe += file.Pocket;
            file.Pocket = 0;
            file.Food = 0;
            if (file.Key != 0) round.KeyReady = 0;
            file.Key = 0;
        }

        public static bool Open(ref Contribution file, ref RoundState round, int pin, double now, RoundConfig cfg)
        {
            if (now < file.SafeReady) return false;
            file.SafeReady = now + cfg.Lockout;
            if (pin.ToString("D4") != cfg.Codes[round.Pair]) return false;
            file.Pocket += round.Safe;
            round.Safe = 0;
            if (round.JournalTaken == 0)
            {
                round.JournalTaken = 1;
                file.Pocket += cfg.Journal;
            }
            if (file.Key == 0 && round.KeyReady <= now)
            {
                file.Key = 1;
                round.KeyReady = now + cfg.KeyCooldown;
            }
            return true;
        }

        public static bool Submit(ref Contribution file, ref RoundState round, int goal)
        {
            if (file.Pocket <= 0 || round.Phase != RoundPhase.CaseBuilding) return false;
            file.Delivered += file.Pocket;
            round.Total += file.Pocket;
            file.Pocket = 0;
            if (round.Total >= goal)
            {
                round.WinnerId = file.Owner;
                round.Phase = RoundPhase.Finale;
            }
            return true;
        }
    }
}
