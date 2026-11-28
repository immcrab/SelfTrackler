using System.Text.RegularExpressions;

namespace SelfTrackler.Core
{
    /// <summary>Validates and masks Discord webhook URLs. The full URL is never written to logs.</summary>
    public static class WebhookValidator
    {
        // https://discord.com/api/webhooks/<id>/<token>  (also discordapp.com, ptb./canary. and /api/v10/)
        private static readonly Regex Pattern = new Regex(
            @"^https://(?:(?:ptb|canary)\.)?discord(?:app)?\.com/api/(?:v\d{1,2}/)?webhooks/(\d{15,22})/([A-Za-z0-9_\-]{40,100})/?$",
            RegexOptions.CultureInvariant);

        public static string Normalize(string url) => (url ?? "").Trim();

        public static bool IsValid(string url, out string error)
        {
            url = Normalize(url);
            if (url.Length == 0) { error = "Webhook URL is empty."; return false; }
            if (!url.StartsWith("https://")) { error = "URL must start with https://"; return false; }
            if (!Pattern.IsMatch(url)) { error = "Not a Discord webhook URL (discord.com/api/webhooks/<id>/<token>)."; return false; }
            error = null;
            return true;
        }

        public static bool IsValid(string url) => IsValid(url, out _);

        /// <summary>Safe-to-log form: host and webhook id only, token hidden.</summary>
        public static string Mask(string url)
        {
            url = Normalize(url);
            if (url.Length == 0) return "(none)";
            var m = Pattern.Match(url);
            if (!m.Success) return "(invalid url, hidden)";
            string id = m.Groups[1].Value;
            string shortId = id.Length > 4 ? "..." + id.Substring(id.Length - 4) : id;
            return "discord webhook " + shortId + "/****";
        }
    }
}
