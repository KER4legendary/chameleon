using System;
using System.Collections.Generic;
using Chameleon.Poacher;
using UnityEngine;

namespace Chameleon.Core
{
    public enum PlayerRole : byte { Poacher, Chameleon }
    public enum PlayerCaptureState : byte { Free, Caught, Caged }
    public enum PoacherState : byte { Idle, Swinging, Carrying, Placing }
    public enum CaptureAction : byte { None, Swing, Place, Escape }

    public struct CaptureStatus
    {
        public PlayerRole Role;
        public PlayerCaptureState State;
        public CaptureAction Action;
        public ulong Occupant;
        public string OccupantName;
        public int Prisoners;
        public bool Carrying, InRange;
        public float CageDistance;
        public float Remaining, Duration, SwingCooldown;
    }

    [CreateAssetMenu(menuName = "Chameleon/Capture Events")]
    public sealed class CaptureEvents : ScriptableObject
    {
        public event Action<ulong> OnCaught, OnCaged, OnFreed;
        public event Action<CaptureStatus> OnStatus;
        public event Action OnClosed;

        // Only spawned actors belong to this session. The solo dummy also has owner 0.
        internal readonly Dictionary<ulong, PlayerCapture> Players = new Dictionary<ulong, PlayerCapture>();
        internal RoundDirector Round { get; set; }
        internal PoacherController Hunter { get; set; }
        internal Chameleon.Cage.Cage Cell { get; set; }

        internal void Publish(ulong id, PlayerCaptureState state)
        {
            switch (state)
            {
                case PlayerCaptureState.Caught: OnCaught?.Invoke(id); break;
                case PlayerCaptureState.Caged: OnCaged?.Invoke(id); break;
                case PlayerCaptureState.Free: OnFreed?.Invoke(id); break;
            }
        }

        internal void Show(CaptureStatus status)
        {
            status.Occupant = LobbyState.Nobody;
            if (status.Role == PlayerRole.Poacher && Cell)
            {
                status.Prisoners = Cell.Count;
                status.Occupant = Cell.OccupantClientId;
                if (status.Occupant != LobbyState.Nobody && Round) status.OccupantName = Round.NameOf(status.Occupant);
            }
            OnStatus?.Invoke(status);
        }

        internal void Close() => OnClosed?.Invoke();
    }
}
