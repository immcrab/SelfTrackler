using System;

namespace SelfTrackler.Core
{
    public enum JoinDecision
    {
        /// <summary>New lobby (first join or a switch): notify.</summary>
        NewLobby,
        /// <summary>Already recorded as being in this lobby (duplicate event / poll): ignore.</summary>
        AlreadyInLobby,
        /// <summary>Rejoined the lobby we just dropped out of within the reconnect window: ignore.</summary>
        Reconnect
    }

    /// <summary>
    /// Pure state machine that decides whether a lobby join deserves a notification. Fed from both
    /// NetworkSystem events and a once-per-second poll, so every call must be idempotent.
    /// </summary>
    public sealed class LobbyTracker
    {
        public string CurrentRoom { get; private set; }
        public string LastRoom { get; private set; }
        public DateTime LastLeftAt { get; private set; } = DateTime.MinValue;
        /// <summary>Last lobby a notification decision of NewLobby was made for (used for "previous lobby").</summary>
        public string LastNotifiedRoom { get; private set; }

        public JoinDecision OnJoined(string roomCode, DateTime now, int reconnectWindowSeconds, out string previousRoom)
        {
            previousRoom = null;
            roomCode = roomCode ?? "";
            if (CurrentRoom != null && string.Equals(CurrentRoom, roomCode, StringComparison.Ordinal))
                return JoinDecision.AlreadyInLobby;

            // Switched directly without a "left" callback being observed.
            if (CurrentRoom != null) OnLeft(now);

            CurrentRoom = roomCode;
            bool reconnect = LastRoom != null &&
                             string.Equals(LastRoom, roomCode, StringComparison.Ordinal) &&
                             (now - LastLeftAt).TotalSeconds <= Math.Max(0, reconnectWindowSeconds);
            if (reconnect) return JoinDecision.Reconnect;

            previousRoom = LastRoom;
            LastNotifiedRoom = roomCode;
            return JoinDecision.NewLobby;
        }

        public void OnLeft(DateTime now)
        {
            if (CurrentRoom == null) return;
            LastRoom = CurrentRoom;
            LastLeftAt = now;
            CurrentRoom = null;
        }
    }
}
