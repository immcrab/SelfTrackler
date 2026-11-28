using System;
using System.Collections.Generic;
using System.Globalization;

namespace SelfTrackler.Core
{
    /// <summary>Snapshot of the lobby the local player just joined.</summary>
    public sealed class LobbyInfo
    {
        public string RoomCode = "";
        public bool IsPrivate;
        public int PlayerCount;
        public int MaxPlayers;
        /// <summary>Raw Photon "gameMode" room property: zone;queue;gameType;modId;modFileId</summary>
        public string GameModeProperty = "";
        public string Region = "";
        public string Platform = "";
        public string Username = "";
        public string PreviousRoomCode;
        public List<string> PlayerNames = new List<string>();
        public DateTime JoinedAt = DateTime.Now;

        public string Zone => GameModeParts.Zone(GameModeProperty);
        public string Queue => GameModeParts.Queue(GameModeProperty);
        public string GameType => GameModeParts.GameType(GameModeProperty);
        public bool IsModded => GameModeParts.IsModded(GameModeProperty);
    }

    /// <summary>
    /// Parses Gorilla Tag's room "gameMode" property, built by GorillaGameModes.GameModeString.ToString():
    /// zone + ";" + queue + ";" + gameType + ";" + modId + ";" + modFileId.
    /// </summary>
    public static class GameModeParts
    {
        private static string Part(string prop, int index)
        {
            if (string.IsNullOrEmpty(prop)) return "";
            var parts = prop.Split(';');
            return index < parts.Length ? parts[index].Trim() : "";
        }

        public static string Zone(string prop) => Part(prop, 0);
        public static string Queue(string prop) => Part(prop, 1);
        public static string GameType(string prop) => Part(prop, 2);

        public static bool IsModded(string prop)
        {
            if (string.IsNullOrEmpty(prop)) return false;
            return prop.IndexOf("MODDED", StringComparison.OrdinalIgnoreCase) >= 0 || Part(prop, 3).Length > 0;
        }

        /// <summary>"SUPERINFECT" -> "Super Infect", "forest" -> "Forest", "MODDED_CASUAL" -> "Modded Casual".</summary>
        public static string Pretty(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            switch (raw.ToUpperInvariant())
            {
                case "SUPERINFECT": return "Super Infection";
                case "SUPERCASUAL": return "Super Casual";
                case "HUNTDOWN": return "Hunt Down";
                case "FREEZETAG": return "Freeze Tag";
                case "PROPHUNT": return "Prop Hunt";
                case "INFECTIONCOMPETITIVE": return "Infection Competitive";
                case "MINIGAMES": return "Minigames";
            }
            string s = raw.Replace('_', ' ').ToLowerInvariant();
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s);
        }

        /// <summary>"Steam" / "OculusPC" etc. to a readable label.</summary>
        public static string PrettyPlatform(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string r = raw.ToLowerInvariant();
            if (r.Contains("steam")) return "Steam";
            if (r.Contains("oculus") || r.Contains("meta") || r.Contains("quest")) return "Meta";
            return raw;
        }
    }
}
