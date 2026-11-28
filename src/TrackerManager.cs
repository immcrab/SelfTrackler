using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using GorillaNetworking;
using Photon.Pun;
using Photon.Realtime;
using SelfTrackler.Core;
using UnityEngine;

namespace SelfTrackler
{
    public enum ConnectionState { NotSet, Unchecked, Checking, Connected, Failed }

    /// <summary>
    /// Watches Gorilla Tag's NetworkSystem for lobby joins/leaves (plus a 1 s poll as a safety net),
    /// decides what to send via <see cref="LobbyTracker"/>, and sends webhook messages through the
    /// background <see cref="WebhookClient"/>. Everything here is client-side only; nothing is
    /// networked to other players.
    /// </summary>
    internal sealed class TrackerManager : MonoBehaviour
    {
        public static TrackerManager Instance { get; private set; }

        public TrackerSettings Settings { get; private set; }
        public ConnectionState Connection { get; private set; } = ConnectionState.NotSet;
        public string StatusText { get; private set; } = "";
        public bool StatusIsError { get; private set; }
        public DateTime StatusAt { get; private set; }
        public string CurrentRoomDisplay => _tracker.CurrentRoom;
        public int SentCount { get; private set; }

        private SettingsStore _store;
        private WebhookClient _client;
        private readonly LobbyTracker _tracker = new LobbyTracker();
        private readonly ConcurrentQueue<Action> _mainThread = new ConcurrentQueue<Action>();
        private bool _subscribed;
        private bool _launchHandled;
        private bool _gameReady;
        private float _nextPoll;
        private float _readySince = -1f;
        private Action _onJoined, _onLeft;

        public void Init(SettingsStore store)
        {
            Instance = this;
            _store = store;
            Settings = store.Load();
            _client = new WebhookClient
            {
                LogInfo = s => Plugin.Log.LogInfo(s),
                LogWarning = s => Plugin.Log.LogWarning(s)
            };
            Connection = WebhookValidator.IsValid(Settings.WebhookUrl) ? ConnectionState.Unchecked : ConnectionState.NotSet;
            Plugin.Log.LogInfo("Webhook: " + WebhookValidator.Mask(Settings.WebhookUrl));
            if (Connection == ConnectionState.Unchecked) CheckConnection(Settings.WebhookUrl, silent: true);
        }

        private void Update()
        {
            while (_mainThread.TryDequeue(out var a))
            {
                try { a(); } catch (Exception e) { Plugin.Log.LogError("SelfTrackler callback error: " + e); }
            }

            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 1f;

            try
            {
                if (!_gameReady) { _gameReady = GameReady(); if (!_gameReady) return; _readySince = Time.unscaledTime; }
                if (!_subscribed) Subscribe();
                // Give PlayFab login a moment so the saved nickname is loaded before the launch message.
                if (!_launchHandled && Time.unscaledTime - _readySince >= 3f) TrySendLaunch();
                PollRoom();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("SelfTrackler poll error: " + e.Message);
            }
        }

        private static bool GameReady()
        {
            try { return NetworkSystem.Instance != null && GorillaComputer.instance != null; }
            catch { return false; }
        }

        private void Subscribe()
        {
            var ns = NetworkSystem.Instance;
            if (ns == null) return;
            _onJoined = () => _mainThread.Enqueue(HandleJoinedFromEvent);
            _onLeft = () => _mainThread.Enqueue(HandleLeft);
            ns.OnJoinedRoomEvent += _onJoined;
            ns.OnReturnedToSinglePlayer += _onLeft;
            _subscribed = true;
            Plugin.Log.LogInfo("Subscribed to NetworkSystem room events.");
        }

        private void OnDestroy()
        {
            try
            {
                var ns = NetworkSystem.Instance;
                if (_subscribed && ns != null)
                {
                    ns.OnJoinedRoomEvent -= _onJoined;
                    ns.OnReturnedToSinglePlayer -= _onLeft;
                }
            }
            catch { }
            _client?.Dispose();
        }

        // ---------------------------------------------------------------- room tracking

        private void PollRoom()
        {
            bool inRoom = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null;
            if (inRoom)
            {
                string name = PhotonNetwork.CurrentRoom.Name ?? "";
                if (name.Length > 0 && name != _tracker.CurrentRoom) HandleJoined();
            }
            else if (_tracker.CurrentRoom != null)
            {
                HandleLeft();
            }
        }

        private void HandleJoinedFromEvent() => HandleJoined();

        private void HandleJoined()
        {
            Room room = PhotonNetwork.CurrentRoom;
            if (!PhotonNetwork.InRoom || room == null || string.IsNullOrEmpty(room.Name)) return;

            var decision = _tracker.OnJoined(room.Name, DateTime.Now, Settings.ReconnectWindowSeconds, out string previous);
            if (decision == JoinDecision.AlreadyInLobby) return;
            if (decision == JoinDecision.Reconnect)
            {
                Plugin.Log.LogInfo("Reconnected to the same lobby; no notification.");
                return;
            }

            var info = Snapshot(room, previous);
            Plugin.Log.LogInfo("Joined " + (info.IsPrivate ? "private" : "public") + " lobby (" + info.PlayerCount + "/" + info.MaxPlayers + ").");

            if (!NotificationPolicy.ShouldSendLobby(Settings, info.IsPrivate, out string reason))
            {
                Plugin.Log.LogInfo("Lobby notification skipped: " + reason);
                return;
            }
            Send(MessageBuilder.LobbyJoin(Settings, info), "lobby");
        }

        private void HandleLeft()
        {
            if (_tracker.CurrentRoom == null) return;
            // OnReturnedToSinglePlayer can arrive while Photon still reports the old room for a frame.
            if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.Name == _tracker.CurrentRoom
                && NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom) return;
            _tracker.OnLeft(DateTime.Now);
            Plugin.Log.LogInfo("Left lobby.");
        }

        private LobbyInfo Snapshot(Room room, string previous)
        {
            var info = new LobbyInfo
            {
                RoomCode = room.Name,
                IsPrivate = !room.IsVisible,
                PlayerCount = room.PlayerCount,
                MaxPlayers = room.MaxPlayers,
                Region = (PhotonNetwork.CloudRegion ?? "").Replace("/*", ""),
                Username = GetUsername(),
                Platform = GetPlatform(),
                PreviousRoomCode = previous,
                JoinedAt = DateTime.Now
            };
            try
            {
                if (room.CustomProperties != null && room.CustomProperties.TryGetValue("gameMode", out object gm) && gm != null)
                    info.GameModeProperty = gm.ToString();
            }
            catch { }
            try
            {
                var others = PhotonNetwork.PlayerListOthers;
                if (others != null)
                    foreach (var p in others)
                        if (p != null && !string.IsNullOrEmpty(p.NickName)) info.PlayerNames.Add(p.NickName);
            }
            catch { }
            return info;
        }

        // ---------------------------------------------------------------- launch

        private void TrySendLaunch()
        {
            var s = Settings;
            if (!s.TrackingEnabled || !s.NotifyLaunch) { _launchHandled = true; Plugin.Log.LogInfo("Launch notification disabled."); return; }
            // No webhook yet: stay pending so saving one later this session still sends the launch message once.
            if (!WebhookValidator.IsValid(s.WebhookUrl)) return;
            _launchHandled = true;
            Send(MessageBuilder.Launch(s, GetUsername(), GetPlatform(), DateTime.Now), "launch");
        }

        // ---------------------------------------------------------------- game info

        public static string GetUsername()
        {
            try
            {
                string n = PhotonNetwork.LocalPlayer?.NickName;
                if (!string.IsNullOrEmpty(n)) return n;
            }
            catch { }
            try
            {
                var gc = GorillaComputer.instance;
                if (gc != null && !string.IsNullOrEmpty(gc.savedName)) return gc.savedName;
            }
            catch { }
            try { return PlayerPrefs.GetString("playerName", "gorilla"); } catch { return "gorilla"; }
        }

        public static string GetPlatform()
        {
            try { return GameModeParts.PrettyPlatform(NetworkSystem.Instance?.GetMyPlatform() ?? ""); }
            catch { return ""; }
        }

        // ---------------------------------------------------------------- sending / UI actions

        private void Send(string json, string tag)
        {
            bool queued = _client.Post(Settings.WebhookUrl, json, tag, r => _mainThread.Enqueue(() => OnResult(r)));
            if (queued) SetStatus("Sending " + tag + " notification...", false);
        }

        private void OnResult(WebhookResult r)
        {
            if (r.Success)
            {
                SentCount++;
                if (r.Tag != "check") Connection = ConnectionState.Connected;
                SetStatus(Capitalize(r.Tag) + " notification sent.", false);
                Plugin.Log.LogInfo(Capitalize(r.Tag) + " notification sent.");
            }
            else
            {
                if (r.StatusCode == 401 || r.StatusCode == 403 || r.StatusCode == 404) Connection = ConnectionState.Failed;
                SetStatus(Capitalize(r.Tag) + " failed: " + r.Message, true);
                Plugin.Log.LogWarning(Capitalize(r.Tag) + " notification failed: " + r.Message);
            }
        }

        public void SendTest(string url)
        {
            if (!WebhookValidator.IsValid(url, out string err)) { SetStatus(err, true); return; }
            SetStatus("Sending test notification...", false);
            Connection = ConnectionState.Checking;
            _client.DuplicateWindow = TimeSpan.Zero; // a test press should always go through
            string json = MessageBuilder.Test(Settings, GetUsername(), DateTime.Now);
            _client.Post(url, json, "test", r => _mainThread.Enqueue(() =>
            {
                _client.DuplicateWindow = TimeSpan.FromSeconds(5);
                Connection = r.Success ? ConnectionState.Connected : ConnectionState.Failed;
                SetStatus(r.Success ? "Test notification sent. Check your Discord channel." : "Test failed: " + r.Message, !r.Success);
                Plugin.Log.LogInfo("Test notification " + (r.Success ? "sent" : "failed: " + r.Message) + " (" + WebhookValidator.Mask(url) + ")");
            }));
        }

        public void CheckConnection(string url, bool silent = false)
        {
            if (!WebhookValidator.IsValid(url, out string err)) { Connection = ConnectionState.NotSet; if (!silent) SetStatus(err, true); return; }
            Connection = ConnectionState.Checking;
            if (!silent) SetStatus("Checking webhook...", false);
            _client.Check(url, r => _mainThread.Enqueue(() =>
            {
                Connection = r.Success ? ConnectionState.Connected : ConnectionState.Failed;
                SetStatus(r.Message, !r.Success);
                Plugin.Log.LogInfo("Webhook check: " + (r.Success ? "connected" : r.Message) + " (" + WebhookValidator.Mask(url) + ")");
            }));
        }

        /// <summary>Validates and persists settings. Returns false (and nothing is saved) if the webhook is invalid.</summary>
        public bool Save(TrackerSettings draft, out string error)
        {
            draft.WebhookUrl = WebhookValidator.Normalize(draft.WebhookUrl);
            if (draft.WebhookUrl.Length > 0 && !WebhookValidator.IsValid(draft.WebhookUrl, out error))
            {
                SetStatus("Not saved: " + error, true);
                Plugin.Log.LogWarning("Settings not saved: " + error);
                return false;
            }
            bool webhookChanged = draft.WebhookUrl != Settings.WebhookUrl;
            _store.Save(draft);
            Settings = draft.Clone();
            error = null;
            Plugin.Log.LogInfo("Settings saved. Webhook: " + WebhookValidator.Mask(Settings.WebhookUrl));
            SetStatus("Settings saved.", false);
            if (Settings.WebhookUrl.Length == 0) Connection = ConnectionState.NotSet;
            else if (webhookChanged || Connection == ConnectionState.NotSet) CheckConnection(Settings.WebhookUrl, silent: true);
            return true;
        }

        private void SetStatus(string text, bool error)
        {
            StatusText = text;
            StatusIsError = error;
            StatusAt = DateTime.Now;
        }

        private static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
