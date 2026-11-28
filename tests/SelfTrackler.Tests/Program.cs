using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Configuration;
using Newtonsoft.Json.Linq;
using SelfTrackler;
using SelfTrackler.Core;

internal static class Program
{
    private const string GoodUrl = "https://discord.com/api/webhooks/123456789012345678/abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-_abcd";
    private static int _pass, _fail;

    private static void Check(bool cond, string name)
    {
        if (cond) { _pass++; Console.WriteLine("  PASS " + name); }
        else { _fail++; Console.WriteLine("  FAIL " + name); }
    }

    private static int Main()
    {
        Validator();
        Tracker();
        Policy();
        Messages();
        Client().GetAwaiter().GetResult();
        Persistence();
        Console.WriteLine();
        Console.WriteLine(_pass + " passed, " + _fail + " failed");
        return _fail == 0 ? 0 : 1;
    }

    private static void Validator()
    {
        Console.WriteLine("WebhookValidator");
        Check(WebhookValidator.IsValid(GoodUrl), "accepts discord.com webhook");
        Check(WebhookValidator.IsValid(GoodUrl.Replace("discord.com", "discordapp.com")), "accepts discordapp.com");
        Check(WebhookValidator.IsValid(GoodUrl.Replace("discord.com", "canary.discord.com")), "accepts canary");
        Check(WebhookValidator.IsValid(GoodUrl.Replace("/api/", "/api/v10/")), "accepts /api/v10/");
        Check(WebhookValidator.IsValid("  " + GoodUrl + "  "), "trims whitespace");
        Check(!WebhookValidator.IsValid(""), "rejects empty");
        Check(!WebhookValidator.IsValid(GoodUrl.Replace("https", "http")), "rejects http");
        Check(!WebhookValidator.IsValid("https://evil.com/api/webhooks/123456789012345678/abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOP"), "rejects other host");
        Check(!WebhookValidator.IsValid("https://discord.com.evil.com/api/webhooks/123456789012345678/abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOP"), "rejects lookalike host");
        Check(!WebhookValidator.IsValid("https://discord.com/api/webhooks/123/abc"), "rejects short id/token");
        Check(!WebhookValidator.IsValid("not a url"), "rejects garbage");
        string masked = WebhookValidator.Mask(GoodUrl);
        Check(!masked.Contains("abcdefghij") && !masked.Contains("123456789012345678"), "mask hides token and full id (" + masked + ")");
    }

    private static void Tracker()
    {
        Console.WriteLine("LobbyTracker");
        var t = new LobbyTracker();
        var now = new DateTime(2026, 1, 1, 12, 0, 0);
        Check(t.OnJoined("AAAA", now, 120, out var prev) == JoinDecision.NewLobby && prev == null, "first join notifies");
        Check(t.OnJoined("AAAA", now.AddSeconds(1), 120, out _) == JoinDecision.AlreadyInLobby, "duplicate event ignored");
        t.OnLeft(now.AddSeconds(10));
        Check(t.OnJoined("AAAA", now.AddSeconds(30), 120, out _) == JoinDecision.Reconnect, "rejoin same lobby within window = reconnect");
        Check(t.OnJoined("BBBB", now.AddSeconds(40), 120, out prev) == JoinDecision.NewLobby && prev == "AAAA", "switch without leave notifies, previous=AAAA");
        t.OnLeft(now.AddSeconds(50));
        Check(t.OnJoined("CCCC", now.AddSeconds(55), 120, out prev) == JoinDecision.NewLobby && prev == "BBBB", "switch after leave notifies, previous=BBBB");
        t.OnLeft(now.AddSeconds(60));
        Check(t.OnJoined("CCCC", now.AddSeconds(500), 120, out _) == JoinDecision.NewLobby, "rejoin same lobby after window notifies");
        t.OnLeft(now.AddSeconds(510));
        Check(t.OnJoined("CCCC", now.AddSeconds(511), 0, out _) == JoinDecision.NewLobby, "window 0 disables reconnect suppression");
        t.OnLeft(now.AddSeconds(600));
        t.OnLeft(now.AddSeconds(601));
        Check(t.CurrentRoom == null && t.LastRoom == "CCCC", "double leave is harmless");
    }

    private static void Policy()
    {
        Console.WriteLine("NotificationPolicy");
        var s = new TrackerSettings { WebhookUrl = GoodUrl };
        Check(NotificationPolicy.ShouldSendLobby(s, false, out _) && NotificationPolicy.ShouldSendLobby(s, true, out _), "defaults send public and private");
        s.NotifyPrivateLobbies = false;
        Check(!NotificationPolicy.ShouldSendLobby(s, true, out _) && NotificationPolicy.ShouldSendLobby(s, false, out _), "private disabled blocks private only");
        s.NotifyPrivateLobbies = true; s.NotifyPublicLobbies = false;
        Check(!NotificationPolicy.ShouldSendLobby(s, false, out _) && NotificationPolicy.ShouldSendLobby(s, true, out _), "public disabled blocks public only");
        s.NotifyPublicLobbies = true; s.NotifyLobbyJoin = false;
        Check(!NotificationPolicy.ShouldSendLobby(s, false, out _), "lobby join disabled blocks all");
        s.NotifyLobbyJoin = true; s.TrackingEnabled = false;
        Check(!NotificationPolicy.ShouldSendLobby(s, true, out _), "tracking disabled blocks all");
        s.TrackingEnabled = true; s.WebhookUrl = "";
        Check(!NotificationPolicy.ShouldSendLobby(s, false, out _), "no webhook blocks");
    }

    private static LobbyInfo SampleLobby() => new LobbyInfo
    {
        RoomCode = "XK4P", IsPrivate = false, PlayerCount = 7, MaxPlayers = 10,
        GameModeProperty = "forest;DEFAULT;INFECTION;;", Region = "us", Platform = "Steam",
        Username = "MONKE", PreviousRoomCode = "AB12", PlayerNames = new List<string> { "A", "B" },
        JoinedAt = new DateTime(2026, 11, 28, 15, 4, 5)
    };

    private static string Text(string json)
    {
        var j = JObject.Parse(json);
        if (j["embeds"] != null) return (string)j["embeds"][0]["title"] + "\n" + (string)j["embeds"][0]["description"];
        return (string)j["content"];
    }

    private static void Messages()
    {
        Console.WriteLine("MessageBuilder");
        var s = new TrackerSettings();
        string launch = Text(MessageBuilder.Launch(s, "MONKE", "Steam", DateTime.Now));
        Check(launch.StartsWith("MONKE has started Gorilla Tag"), "launch text");

        var info = SampleLobby();
        string json = MessageBuilder.LobbyJoin(s, info);
        string msg = Text(json);
        Console.WriteLine("    ---\n    " + msg.Replace("\n", "\n    ") + "\n    ---");
        Check(msg.StartsWith("MONKE joined a public lobby"), "public title");
        Check(msg.Contains("**Code:** `XK4P`"), "room code");
        Check(msg.Contains("**Players:** `7/10`"), "player count");
        Check(msg.Contains("**Gamemode:** `Infection`"), "gamemode");
        Check(msg.Contains("**Map:** `Forest`") && msg.Contains("**Queue:** `Default`") && msg.Contains("**Region:** `US`"), "map/queue/region");
        Check(msg.Contains("**Time:** `2026-11-28 15:04:05"), "time");
        Check(msg.Contains("**Platform:** `Steam`"), "platform");
        Check(msg.Contains("**Previous lobby:** `AB12`"), "previous lobby");
        Check(!msg.Contains("In lobby"), "player names off by default");
        var j = JObject.Parse(json);
        Check(j["allowed_mentions"]["parse"].Count() == 0, "mentions disabled");
        Check(!json.Any(c => char.IsSurrogate(c) || (c >= 0x2600 && c <= 0x27BF)), "no emojis");

        info.IsPrivate = true;
        Check(Text(MessageBuilder.LobbyJoin(s, info)).StartsWith("MONKE joined a private lobby"), "private title");

        var off = new TrackerSettings
        {
            IncludeUsername = false, IncludeLobbyType = false, IncludeRoomCode = false, IncludePlayerCount = false,
            IncludeGamemode = false, IncludeTime = false, IncludePlatform = false, IncludeMap = false,
            IncludeQueue = false, IncludeRegion = false, IncludePreviousLobby = false, IncludePlayerNames = false
        };
        string bare = Text(MessageBuilder.LobbyJoin(off, info));
        Check(bare.Trim() == "Player joined a lobby", "all fields off leaves bare title (\"" + bare.Trim() + "\")");
        Check(!bare.Contains("XK4P") && !bare.Contains("MONKE") && !bare.Contains("7/10") && !bare.Contains("private"), "disabled fields absent");

        off.IncludeRoomCode = true;
        string onlyCode = Text(MessageBuilder.LobbyJoin(off, info));
        Check(onlyCode.Contains("XK4P") && !onlyCode.Contains("Players"), "single field toggled on");

        var plain = new TrackerSettings { UseEmbeds = false, IncludePlayerNames = true };
        var pj = JObject.Parse(MessageBuilder.LobbyJoin(plain, info));
        Check(pj["embeds"] == null && ((string)pj["content"]).Contains("Code: `XK4P`") && ((string)pj["content"]).Contains("In lobby: `A, B`"), "plain text mode + player names");

        info.Username = "@everyone `x` **y**";
        string esc = MessageBuilder.LobbyJoin(s, info);
        Check(Text(esc).Contains("\\`x\\`") && Text(esc).Contains("\\*\\*y\\*\\*"), "markdown in username escaped");

        info.GameModeProperty = "canyon;MINIGAMES;MODDED_SUPERINFECT;mod123;f1";
        info.IsPrivate = false;
        Check(Text(MessageBuilder.LobbyJoin(s, info)).Contains("Gamemode:** `Modded Superinfect`"), "modded gamemode labelled");
        Check(GameModeParts.Pretty("SUPERINFECT") == "Super Infection" && GameModeParts.PrettyPlatform("OculusPC") == "Meta", "pretty names");
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> Responses = new Queue<Func<HttpRequestMessage, HttpResponseMessage>>();
        public readonly List<string> Bodies = new List<string>();
        public readonly List<HttpMethod> Methods = new List<HttpMethod>();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Methods.Add(request.Method);
            Bodies.Add(request.Content != null ? await request.Content.ReadAsStringAsync() : null);
            var f = Responses.Count > 0 ? Responses.Dequeue() : (_ => new HttpResponseMessage(HttpStatusCode.NoContent));
            return f(request);
        }
    }

    private static Task<WebhookResult> PostAsync(WebhookClient c, string url, string json, string tag, out bool queued)
    {
        var tcs = new TaskCompletionSource<WebhookResult>();
        queued = c.Post(url, json, tag, r => tcs.TrySetResult(r));
        if (!queued) tcs.TrySetResult(null);
        return tcs.Task;
    }

    private static async Task Client()
    {
        Console.WriteLine("WebhookClient");
        var h = new FakeHandler();
        using (var c = new WebhookClient(h))
        {
            var mainThread = Thread.CurrentThread.ManagedThreadId;
            var r = await PostAsync(c, GoodUrl, "{\"content\":\"a\"}", "lobby", out bool q);
            Check(q && r.Success && h.Bodies.Last() == "{\"content\":\"a\"}", "204 = success, body posted");

            var r2 = await PostAsync(c, GoodUrl, "{\"content\":\"a\"}", "lobby", out bool q2);
            Check(!q2 && h.Bodies.Count == 1, "identical payload within window dropped");

            h.Responses.Enqueue(_ => new HttpResponseMessage((HttpStatusCode)429) { Content = new StringContent("{\"retry_after\":0.2}") });
            r = await PostAsync(c, GoodUrl, "{\"content\":\"b\"}", "lobby", out _);
            Check(r.Success && h.Bodies.Count == 3, "429 retried after retry_after");

            h.Responses.Enqueue(_ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("{\"message\":\"Unknown Webhook\"}") });
            r = await PostAsync(c, GoodUrl, "{\"content\":\"c\"}", "lobby", out _);
            Check(!r.Success && r.StatusCode == 404, "404 reported as failure, no throw (" + r.Message + ")");

            h.Responses.Enqueue(_ => throw new HttpRequestException("No such host is known " + GoodUrl));
            h.Responses.Enqueue(_ => throw new HttpRequestException("No such host is known " + GoodUrl));
            r = await PostAsync(c, GoodUrl, "{\"content\":\"d\"}", "lobby", out _);
            Check(!r.Success && !r.Message.Contains("abcdefghij"), "network error handled, token not leaked (" + r.Message + ")");

            r = await PostAsync(c, "https://example.com/hook", "{}", "lobby", out q);
            Check(!q && !r.Success, "invalid url refused without request");

            // Ordering: several queued sends complete in order and Post returns immediately.
            var order = new List<string>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var tasks = new List<Task<WebhookResult>>();
            for (int i = 0; i < 5; i++)
            {
                h.Responses.Enqueue(req => { Thread.Sleep(50); return new HttpResponseMessage(HttpStatusCode.NoContent); });
                int n = i;
                var tcs = new TaskCompletionSource<WebhookResult>();
                c.Post(GoodUrl, "{\"n\":" + n + "}", "t" + n, res => { lock (order) order.Add(res.Tag); tcs.SetResult(res); });
                tasks.Add(tcs.Task);
            }
            long queueMs = sw.ElapsedMilliseconds;
            await Task.WhenAll(tasks);
            Check(queueMs < 50, "Post is non-blocking (" + queueMs + " ms for 5 queued)");
            Check(string.Join(",", order) == "t0,t1,t2,t3,t4", "sent in order");

            h.Responses.Enqueue(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"name\":\"Tracker\"}") });
            var tc = new TaskCompletionSource<WebhookResult>();
            c.Check(GoodUrl, res => tc.SetResult(res));
            r = await tc.Task;
            Check(r.Success && r.Message.Contains("Tracker") && h.Methods.Last() == HttpMethod.Get, "check uses GET, reports webhook name");
        }

        // Real request to Discord with a fake webhook: must fail cleanly (401/404) or report a network error.
        using (var real = new WebhookClient())
        {
            var tcs = new TaskCompletionSource<WebhookResult>();
            real.Check(GoodUrl, res => tcs.SetResult(res));
            var done = await Task.WhenAny(tcs.Task, Task.Delay(20000));
            var r = done == tcs.Task ? tcs.Task.Result : null;
            Check(r != null && !r.Success, "real Discord call with bogus webhook fails gracefully (" + (r == null ? "timeout" : r.StatusCode + " " + r.Message) + ")");
        }
    }

    private static void Persistence()
    {
        Console.WriteLine("SettingsStore persistence");
        string path = Path.Combine(Path.GetTempPath(), "selftrackler_test_" + Guid.NewGuid().ToString("N") + ".cfg");
        try
        {
            var store = new SettingsStore(new ConfigFile(path, true));
            var s = store.Load();
            Check(s.WebhookUrl == "" && s.TrackingEnabled && s.NotifyPrivateLobbies, "fresh defaults");
            s.WebhookUrl = GoodUrl; s.NotifyPrivateLobbies = false; s.IncludeRoomCode = false; s.ReconnectWindowSeconds = 300; s.UseEmbeds = false;
            store.Save(s);

            var reopened = new SettingsStore(new ConfigFile(path, true)).Load(); // simulates a game restart
            Check(reopened.SameAs(s), "all settings survive a restart");
            Check(File.ReadAllText(path).Contains("Url = https://discord.com/api/webhooks/"), "webhook stored in local cfg");
        }
        finally { try { File.Delete(path); } catch { } }
    }
}
