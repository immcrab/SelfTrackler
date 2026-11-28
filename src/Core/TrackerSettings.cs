namespace SelfTrackler.Core
{
    /// <summary>
    /// Plain settings snapshot. The menu edits a copy (draft) and the Save button commits it to the
    /// BepInEx config file. Kept free of Unity/BepInEx types so the logic can be unit tested.
    /// </summary>
    public sealed class TrackerSettings
    {
        public string WebhookUrl = "";
        public bool TrackingEnabled = true;

        // Notification types
        public bool NotifyLaunch = true;
        public bool NotifyLobbyJoin = true;
        public bool NotifyPublicLobbies = true;
        public bool NotifyPrivateLobbies = true;

        // Message fields
        public bool IncludeUsername = true;
        public bool IncludeLobbyType = true;
        public bool IncludeRoomCode = true;
        public bool IncludePlayerCount = true;
        public bool IncludeGamemode = true;
        public bool IncludeTime = true;
        public bool IncludePlatform = true;
        public bool IncludeMap = true;
        public bool IncludeQueue = true;
        public bool IncludeRegion = true;
        public bool IncludePreviousLobby = true;
        public bool IncludePlayerNames = false;

        // Behaviour
        public bool UseEmbeds = true;
        /// <summary>Rejoining the lobby you just left within this many seconds counts as a reconnect (no message).</summary>
        public int ReconnectWindowSeconds = 120;

        public TrackerSettings Clone() => (TrackerSettings)MemberwiseClone();

        public bool SameAs(TrackerSettings o)
        {
            if (o == null) return false;
            return WebhookUrl == o.WebhookUrl && TrackingEnabled == o.TrackingEnabled &&
                   NotifyLaunch == o.NotifyLaunch && NotifyLobbyJoin == o.NotifyLobbyJoin &&
                   NotifyPublicLobbies == o.NotifyPublicLobbies && NotifyPrivateLobbies == o.NotifyPrivateLobbies &&
                   IncludeUsername == o.IncludeUsername && IncludeLobbyType == o.IncludeLobbyType &&
                   IncludeRoomCode == o.IncludeRoomCode && IncludePlayerCount == o.IncludePlayerCount &&
                   IncludeGamemode == o.IncludeGamemode && IncludeTime == o.IncludeTime &&
                   IncludePlatform == o.IncludePlatform && IncludeMap == o.IncludeMap &&
                   IncludeQueue == o.IncludeQueue && IncludeRegion == o.IncludeRegion &&
                   IncludePreviousLobby == o.IncludePreviousLobby && IncludePlayerNames == o.IncludePlayerNames &&
                   UseEmbeds == o.UseEmbeds && ReconnectWindowSeconds == o.ReconnectWindowSeconds;
        }
    }
}
