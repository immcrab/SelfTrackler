using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SelfTrackler.Core
{
    /// <summary>
    /// Builds Discord webhook payloads (JSON). No emojis. Mentions are disabled so a player name
    /// like "@everyone" can never ping anyone.
    /// </summary>
    public static class MessageBuilder
    {
        public const string BotName = "SelfTrackler";
        public const int EmbedColor = 0x5AC86E; // Gorilla Tag green

        public static string Launch(TrackerSettings s, string username, string platform, DateTime now)
        {
            string who = s.IncludeUsername && !string.IsNullOrEmpty(username) ? username : "Player";
            string title = who + " has started Gorilla Tag";
            var lines = new List<KeyValuePair<string, string>>();
            if (s.IncludePlatform && !string.IsNullOrEmpty(platform)) lines.Add(Kv("Platform", platform));
            if (s.IncludeTime) lines.Add(Kv("Time", FormatTime(now)));
            return Build(s, title, lines, now);
        }

        public static string LobbyJoin(TrackerSettings s, LobbyInfo info)
        {
            string who = s.IncludeUsername && !string.IsNullOrEmpty(info.Username) ? info.Username : "Player";
            string title = s.IncludeLobbyType
                ? who + " joined a " + (info.IsPrivate ? "private" : "public") + " lobby"
                : who + " joined a lobby";

            var lines = new List<KeyValuePair<string, string>>();
            if (s.IncludeRoomCode && !string.IsNullOrEmpty(info.RoomCode)) lines.Add(Kv("Code", info.RoomCode));
            if (s.IncludePlayerCount)
                lines.Add(Kv("Players", info.PlayerCount + "/" + (info.MaxPlayers > 0 ? info.MaxPlayers.ToString(CultureInfo.InvariantCulture) : "?")));
            if (s.IncludeGamemode)
            {
                string gm = GameModeParts.Pretty(info.GameType);
                if (gm.Length > 0)
                {
                    if (info.IsModded && gm.IndexOf("Modded", StringComparison.OrdinalIgnoreCase) < 0) gm += " (Modded)";
                    lines.Add(Kv("Gamemode", gm));
                }
            }
            if (s.IncludeMap && info.Zone.Length > 0) lines.Add(Kv("Map", GameModeParts.Pretty(info.Zone)));
            if (s.IncludeQueue && info.Queue.Length > 0) lines.Add(Kv("Queue", GameModeParts.Pretty(info.Queue)));
            if (s.IncludeRegion && !string.IsNullOrEmpty(info.Region)) lines.Add(Kv("Region", info.Region.ToUpperInvariant()));
            if (s.IncludeTime) lines.Add(Kv("Time", FormatTime(info.JoinedAt)));
            if (s.IncludePlatform && !string.IsNullOrEmpty(info.Platform)) lines.Add(Kv("Platform", info.Platform));
            if (s.IncludePreviousLobby && !string.IsNullOrEmpty(info.PreviousRoomCode))
                lines.Add(Kv("Previous lobby", s.IncludeRoomCode ? info.PreviousRoomCode : "(hidden)"));
            if (s.IncludePlayerNames && info.PlayerNames != null && info.PlayerNames.Count > 0)
                lines.Add(Kv("In lobby", string.Join(", ", info.PlayerNames)));

            return Build(s, title, lines, info.JoinedAt);
        }

        public static string Test(TrackerSettings s, string username, DateTime now)
        {
            string who = s.IncludeUsername && !string.IsNullOrEmpty(username) ? username : "Player";
            var lines = new List<KeyValuePair<string, string>> { Kv("Status", "Webhook connected") };
            if (s.IncludeTime) lines.Add(Kv("Time", FormatTime(now)));
            return Build(s, "SelfTrackler test notification for " + who, lines, now);
        }

        public static string FormatTime(DateTime local)
        {
            TimeSpan off = TimeZoneInfo.Local.GetUtcOffset(local);
            string sign = off < TimeSpan.Zero ? "-" : "+";
            off = off.Duration();
            return local.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                   " (UTC" + sign + off.Hours.ToString("00") + ":" + off.Minutes.ToString("00") + ")";
        }

        private static KeyValuePair<string, string> Kv(string k, string v) => new KeyValuePair<string, string>(k, v);

        private static string Build(TrackerSettings s, string title, List<KeyValuePair<string, string>> lines, DateTime when)
        {
            var root = new JObject
            {
                ["username"] = BotName,
                ["allowed_mentions"] = new JObject { ["parse"] = new JArray() }
            };

            if (s.UseEmbeds)
            {
                var sb = new StringBuilder();
                foreach (var kv in lines)
                    sb.Append("**").Append(kv.Key).Append(":** ").Append(Code(kv.Value)).Append('\n');
                var embed = new JObject
                {
                    ["title"] = Truncate(EscapeMarkdown(title), 256),
                    ["color"] = EmbedColor,
                    ["footer"] = new JObject { ["text"] = "SelfTrackler" },
                    ["timestamp"] = when.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)
                };
                if (sb.Length > 0) embed["description"] = Truncate(sb.ToString().TrimEnd('\n'), 4000);
                root["embeds"] = new JArray { embed };
            }
            else
            {
                var sb = new StringBuilder();
                sb.Append("**").Append(EscapeMarkdown(title)).Append("**");
                foreach (var kv in lines) sb.Append('\n').Append(kv.Key).Append(": ").Append(Code(kv.Value));
                root["content"] = Truncate(sb.ToString(), 2000);
            }
            return root.ToString(Formatting.None);
        }

        /// <summary>Inline code span; backticks inside values are replaced so the span cannot break.</summary>
        private static string Code(string v) => "`" + (v ?? "").Replace('`', '\'').Replace("\n", " ") + "`";

        public static string EscapeMarkdown(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                if (c == '*' || c == '_' || c == '~' || c == '`' || c == '|' || c == '>' || c == '\\') sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s.Substring(0, max - 3) + "...";
    }
}
