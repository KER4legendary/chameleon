using System;
using Unity.Netcode;
using Chameleon.Core;
using UnityEngine;

namespace Chameleon.Evidence
{
    public enum RecorderState : byte { Packed, Listening, Ready }

    public struct Contribution : INetworkSerializeByMemcpy, IEquatable<Contribution>
    {
        public ulong Owner;
        public int Pocket, Delivered, LastShot;
        public RecorderState Recorder;
        public Vector3 MicPosition;
        public double MicStart, MicReady;
        public byte Food, Key;
        public double CameraReady, SafeReady, FoodReady;
        public bool Equals(Contribution other) => Owner == other.Owner && Pocket == other.Pocket &&
            LastShot == other.LastShot && Recorder == other.Recorder && MicPosition.Equals(other.MicPosition) &&
            MicStart == other.MicStart && MicReady == other.MicReady && Delivered == other.Delivered && Food == other.Food && Key == other.Key &&
            CameraReady == other.CameraReady && SafeReady == other.SafeReady && FoodReady == other.FoodReady;
    }

    public static class CaseLedger
    {
        public static int PhotoValue(float distance, bool carrying, RoundConfig config)
        {
            if (!(distance >= 0 && distance <= config.CameraRange)) return 0;
            return carrying ? config.CarryPhoto : config.Photo;
        }

        // The server resolves visibility and the carrier once, during this shutter command.
        public static bool Photograph(ref Contribution file, int sequence, int value, double now, RoundConfig config)
        {
            if (sequence <= file.LastShot || now < file.CameraReady) return false;
            file.LastShot = sequence;
            file.CameraReady = now + config.PhotoCooldown;
            file.Pocket += value;
            return true;
        }

        public static bool Listen(ref Contribution file, bool audible, double now, RoundConfig config)
        {
            if (file.Recorder != RecorderState.Listening) return false;
            if (!audible) file.MicStart = -1;
            else if (file.MicStart < 0) file.MicStart = now;
            else if (now - file.MicStart >= config.MicSeconds)
            {
                file.Recorder = RecorderState.Ready;
                return true;
            }
            return false;
        }

        public static int Pack(ref Contribution file, double now, RoundConfig config)
        {
            int value = file.Recorder == RecorderState.Ready ? config.Recording : 0;
            file.Recorder = RecorderState.Packed;
            if (value > 0) file.MicReady = now + config.MicCooldown;
            file.Pocket += value;
            return value;
        }

        public static int Confiscate(ref Contribution file, ref RoundState round, double now, RoundConfig config)
        {
            Pack(ref file, now, config);
            int seized = file.Pocket;
            round.Safe += seized;
            file.Pocket = 0;
            file.Food = 0;
            if (file.Key != 0) round.KeyReady = 0;
            file.Key = 0;
            return seized;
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
