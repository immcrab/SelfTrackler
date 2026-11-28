using BepInEx.Configuration;
using SelfTrackler.Core;
using UnityEngine;

namespace SelfTrackler
{
    /// <summary>
    /// Persists <see cref="TrackerSettings"/> in BepInEx\config\com.selftrackler.gorillatag.cfg so the
    /// webhook and preferences survive restarts. The webhook URL lives only in this local file.
    /// </summary>
    internal sealed class SettingsStore
    {
        private readonly ConfigFile _cfg;

        private readonly ConfigEntry<string> _webhook;
        private readonly ConfigEntry<bool> _tracking, _launch, _join, _pub, _priv;
        private readonly ConfigEntry<bool> _user, _type, _code, _count, _mode, _time, _platform, _map, _queue, _region, _prev, _names;
        private readonly ConfigEntry<bool> _embeds;
        private readonly ConfigEntry<int> _reconnect;
        public readonly ConfigEntry<KeyCode> MenuKey;

        public SettingsStore(ConfigFile cfg)
        {
            _cfg = cfg;
            _cfg.SaveOnConfigSet = false;
            var d = new TrackerSettings();

            _webhook = cfg.Bind("Webhook", "Url", "", "Discord webhook URL. Set it from the in-game TAB menu. Keep this file private.");
            _tracking = cfg.Bind("General", "TrackingEnabled", d.TrackingEnabled, "Master switch for all notifications.");
            MenuKey = cfg.Bind("General", "MenuKey", KeyCode.Tab, "Key that opens the SelfTrackler menu.");
            _embeds = cfg.Bind("General", "UseEmbeds", d.UseEmbeds, "Send messages as Discord embeds (true) or plain text (false).");
            _reconnect = cfg.Bind("General", "ReconnectWindowSeconds", d.ReconnectWindowSeconds,
                new ConfigDescription("Rejoining the lobby you just left within this many seconds is treated as a reconnect (no message).",
                    new AcceptableValueRange<int>(0, 3600)));

            _launch = cfg.Bind("Notifications", "Launch", d.NotifyLaunch, "Send a message when Gorilla Tag starts.");
            _join = cfg.Bind("Notifications", "LobbyJoin", d.NotifyLobbyJoin, "Send a message when you join a lobby.");
            _pub = cfg.Bind("Notifications", "PublicLobbies", d.NotifyPublicLobbies, "Notify for public lobbies.");
            _priv = cfg.Bind("Notifications", "PrivateLobbies", d.NotifyPrivateLobbies, "Notify for private lobbies.");

            _user = cfg.Bind("Fields", "Username", d.IncludeUsername, "");
            _type = cfg.Bind("Fields", "LobbyType", d.IncludeLobbyType, "");
            _code = cfg.Bind("Fields", "RoomCode", d.IncludeRoomCode, "");
            _count = cfg.Bind("Fields", "PlayerCount", d.IncludePlayerCount, "");
            _mode = cfg.Bind("Fields", "Gamemode", d.IncludeGamemode, "");
            _time = cfg.Bind("Fields", "Time", d.IncludeTime, "");
            _platform = cfg.Bind("Fields", "Platform", d.IncludePlatform, "");
            _map = cfg.Bind("Fields", "Map", d.IncludeMap, "");
            _queue = cfg.Bind("Fields", "Queue", d.IncludeQueue, "");
            _region = cfg.Bind("Fields", "Region", d.IncludeRegion, "");
            _prev = cfg.Bind("Fields", "PreviousLobby", d.IncludePreviousLobby, "");
            _names = cfg.Bind("Fields", "PlayerNames", d.IncludePlayerNames, "List the names of players in the lobby.");
            _cfg.Save();
        }

        public TrackerSettings Load()
        {
            _cfg.Reload();
            return new TrackerSettings
            {
                WebhookUrl = WebhookValidator.Normalize(_webhook.Value),
                TrackingEnabled = _tracking.Value,
                NotifyLaunch = _launch.Value,
                NotifyLobbyJoin = _join.Value,
                NotifyPublicLobbies = _pub.Value,
                NotifyPrivateLobbies = _priv.Value,
                IncludeUsername = _user.Value,
                IncludeLobbyType = _type.Value,
                IncludeRoomCode = _code.Value,
                IncludePlayerCount = _count.Value,
                IncludeGamemode = _mode.Value,
                IncludeTime = _time.Value,
                IncludePlatform = _platform.Value,
                IncludeMap = _map.Value,
                IncludeQueue = _queue.Value,
                IncludeRegion = _region.Value,
                IncludePreviousLobby = _prev.Value,
                IncludePlayerNames = _names.Value,
                UseEmbeds = _embeds.Value,
                ReconnectWindowSeconds = _reconnect.Value
            };
        }

        public void Save(TrackerSettings s)
        {
            _webhook.Value = WebhookValidator.Normalize(s.WebhookUrl);
            _tracking.Value = s.TrackingEnabled;
            _launch.Value = s.NotifyLaunch;
            _join.Value = s.NotifyLobbyJoin;
            _pub.Value = s.NotifyPublicLobbies;
            _priv.Value = s.NotifyPrivateLobbies;
            _user.Value = s.IncludeUsername;
            _type.Value = s.IncludeLobbyType;
            _code.Value = s.IncludeRoomCode;
            _count.Value = s.IncludePlayerCount;
            _mode.Value = s.IncludeGamemode;
            _time.Value = s.IncludeTime;
            _platform.Value = s.IncludePlatform;
            _map.Value = s.IncludeMap;
            _queue.Value = s.IncludeQueue;
            _region.Value = s.IncludeRegion;
            _prev.Value = s.IncludePreviousLobby;
            _names.Value = s.IncludePlayerNames;
            _embeds.Value = s.UseEmbeds;
            _reconnect.Value = s.ReconnectWindowSeconds;
            _cfg.Save();
        }
    }
}
