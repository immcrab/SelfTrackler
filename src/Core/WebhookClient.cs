using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SelfTrackler.Core
{
    public sealed class WebhookResult
    {
        public bool Success;
        public int StatusCode;
        public string Message;
        public string Tag;
    }

    /// <summary>
    /// Sends webhook requests on a background worker, one at a time and in order, so the game
    /// thread never blocks. Never throws to the caller; failures come back as WebhookResult.
    /// Handles Discord rate limits (429 + retry_after) and transient 5xx errors.
    /// </summary>
    public sealed class WebhookClient : IDisposable
    {
        private readonly HttpClient _http;
        private readonly Queue<Func<Task>> _jobs = new Queue<Func<Task>>();
        private readonly object _lock = new object();
        private bool _running;
        private bool _disposed;
        private string _lastPayload;
        private DateTime _lastPayloadAt = DateTime.MinValue;

        public Action<string> LogWarning = _ => { };
        public Action<string> LogInfo = _ => { };

        /// <summary>Identical payloads within this window are dropped (guards against double events).</summary>
        public TimeSpan DuplicateWindow = TimeSpan.FromSeconds(5);
        public int MaxRetries = 3;

        public WebhookClient(HttpMessageHandler handler = null)
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            _http = handler != null ? new HttpClient(handler) : new HttpClient();
            _http.Timeout = TimeSpan.FromSeconds(15);
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "SelfTrackler (Gorilla Tag mod, 1.0)");
        }

        /// <summary>Queues a POST. Returns false if dropped as a duplicate or the URL is invalid.</summary>
        public bool Post(string url, string json, string tag, Action<WebhookResult> done)
        {
            if (!WebhookValidator.IsValid(url, out string err))
            {
                done?.Invoke(new WebhookResult { Success = false, Message = err, Tag = tag });
                return false;
            }
            lock (_lock)
            {
                if (json == _lastPayload && DateTime.UtcNow - _lastPayloadAt < DuplicateWindow)
                {
                    LogInfo("Dropped duplicate " + tag + " notification.");
                    return false;
                }
                _lastPayload = json;
                _lastPayloadAt = DateTime.UtcNow;
            }
            Enqueue(async () => done?.Invoke(await SendPost(WebhookValidator.Normalize(url), json, tag).ConfigureAwait(false)));
            return true;
        }

        /// <summary>Queues a GET on the webhook (verifies it exists without posting a message).</summary>
        public void Check(string url, Action<WebhookResult> done)
        {
            if (!WebhookValidator.IsValid(url, out string err))
            {
                done?.Invoke(new WebhookResult { Success = false, Message = err, Tag = "check" });
                return;
            }
            Enqueue(async () => done?.Invoke(await SendGet(WebhookValidator.Normalize(url)).ConfigureAwait(false)));
        }

        private void Enqueue(Func<Task> job)
        {
            lock (_lock)
            {
                if (_disposed) return;
                _jobs.Enqueue(job);
                if (_running) return;
                _running = true;
            }
            Task.Run(Worker);
        }

        private async Task Worker()
        {
            while (true)
            {
                Func<Task> job;
                lock (_lock)
                {
                    if (_jobs.Count == 0 || _disposed) { _running = false; return; }
                    job = _jobs.Dequeue();
                }
                try { await job().ConfigureAwait(false); }
                catch (Exception e) { LogWarning("Webhook job failed: " + e.GetType().Name + ": " + e.Message); }
            }
        }

        private async Task<WebhookResult> SendPost(string url, string json, string tag)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    using (var req = new HttpRequestMessage(HttpMethod.Post, url + (url.Contains("?") ? "&" : "?") + "wait=false"))
                    {
                        req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                        using (var resp = await _http.SendAsync(req).ConfigureAwait(false))
                        {
                            int code = (int)resp.StatusCode;
                            string body = resp.Content != null ? await resp.Content.ReadAsStringAsync().ConfigureAwait(false) : "";
                            if (resp.IsSuccessStatusCode)
                                return new WebhookResult { Success = true, StatusCode = code, Message = "Sent", Tag = tag };

                            if (code == 429 && attempt < MaxRetries)
                            {
                                double wait = RetryAfterSeconds(resp, body);
                                LogInfo("Discord rate limited; retrying in " + wait.ToString("0.0", CultureInfo.InvariantCulture) + "s.");
                                await Task.Delay(TimeSpan.FromSeconds(wait)).ConfigureAwait(false);
                                continue;
                            }
                            if (code >= 500 && attempt < 1)
                            {
                                await Task.Delay(2000).ConfigureAwait(false);
                                continue;
                            }
                            return new WebhookResult { Success = false, StatusCode = code, Message = Describe(code, body), Tag = tag };
                        }
                    }
                }
                catch (Exception e) when (attempt < 1 && !(e is ArgumentException))
                {
                    await Task.Delay(2000).ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    return new WebhookResult { Success = false, Message = NetworkError(e, url), Tag = tag };
                }
            }
        }

        private async Task<WebhookResult> SendGet(string url)
        {
            try
            {
                using (var resp = await _http.GetAsync(url).ConfigureAwait(false))
                {
                    int code = (int)resp.StatusCode;
                    string body = resp.Content != null ? await resp.Content.ReadAsStringAsync().ConfigureAwait(false) : "";
                    if (!resp.IsSuccessStatusCode)
                        return new WebhookResult { Success = false, StatusCode = code, Message = Describe(code, body), Tag = "check" };
                    string name = null;
                    try { name = (string)JObject.Parse(body)["name"]; } catch { }
                    return new WebhookResult
                    {
                        Success = true, StatusCode = code, Tag = "check",
                        Message = string.IsNullOrEmpty(name) ? "Connected" : "Connected to \"" + name + "\""
                    };
                }
            }
            catch (Exception e)
            {
                return new WebhookResult { Success = false, Message = NetworkError(e, url), Tag = "check" };
            }
        }

        private static double RetryAfterSeconds(HttpResponseMessage resp, string body)
        {
            double s = 0;
            try
            {
                var j = JObject.Parse(body);
                if (j["retry_after"] != null) s = (double)j["retry_after"];
            }
            catch { }
            if (s <= 0 && resp.Headers.TryGetValues("Retry-After", out var vals))
                foreach (var v in vals)
                    if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double h)) s = h;
            if (s <= 0) s = 1;
            return Math.Min(s, 30);
        }

        private static string Describe(int code, string body)
        {
            string detail = null;
            try { detail = (string)JObject.Parse(body)["message"]; } catch { }
            switch (code)
            {
                case 401:
                case 403: return "Webhook rejected (HTTP " + code + "). Check the token.";
                case 404: return "Webhook not found (HTTP 404). It may have been deleted.";
                case 429: return "Rate limited by Discord (HTTP 429).";
                default: return "HTTP " + code + (string.IsNullOrEmpty(detail) ? "" : ": " + detail);
            }
        }

        private static string NetworkError(Exception e, string url)
        {
            if (e is TaskCanceledException) return "Request timed out.";
            var inner = e;
            while (inner.InnerException != null) inner = inner.InnerException;
            string msg = inner.Message ?? "";
            // Never let the webhook token leak into the status line or log.
            int i = msg.IndexOf("/api/", StringComparison.OrdinalIgnoreCase);
            if (i >= 0 || (!string.IsNullOrEmpty(url) && msg.Contains(url))) msg = inner.GetType().Name;
            return "Network error: " + msg;
        }

        public void Dispose()
        {
            lock (_lock) { _disposed = true; _jobs.Clear(); }
            try { _http.Dispose(); } catch { }
        }
    }
}
