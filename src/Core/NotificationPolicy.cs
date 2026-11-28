namespace SelfTrackler.Core
{
    /// <summary>Decides whether a lobby notification may be sent under the current settings.</summary>
    public static class NotificationPolicy
    {
        public static bool ShouldSendLobby(TrackerSettings s, bool isPrivate, out string reason)
        {
            if (!s.TrackingEnabled) { reason = "tracking disabled"; return false; }
            if (!s.NotifyLobbyJoin) { reason = "lobby notifications disabled"; return false; }
            if (isPrivate && !s.NotifyPrivateLobbies) { reason = "private lobby notifications disabled"; return false; }
            if (!isPrivate && !s.NotifyPublicLobbies) { reason = "public lobby notifications disabled"; return false; }
            if (!WebhookValidator.IsValid(s.WebhookUrl)) { reason = "no valid webhook saved"; return false; }
            reason = null;
            return true;
        }
    }
}
