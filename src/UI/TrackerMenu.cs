using SelfTrackler.Core;
using UnityEngine;

namespace SelfTrackler.UI
{
    // tab menu
    internal sealed class TrackerMenu : MonoBehaviour
    {
        private TrackerManager _mgr;
        private TrackerSettings _draft;
        private bool _visible;
        private Rect _rect;
        private Vector2 _scroll;
        private CursorLockMode _prevLock;
        private bool _prevCursor;

        public bool Visible
        {
            get => _visible;
            set
            {
                if (value == _visible) return;
                _visible = value;
                enabled = value;
                if (value)
                {
                    _draft = _mgr.Settings.Clone();
                    _prevLock = Cursor.lockState;
                    _prevCursor = Cursor.visible;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                else
                {
                    Cursor.lockState = _prevLock;
                    Cursor.visible = _prevCursor;
                }
            }
        }

        public void Init(TrackerManager mgr)
        {
            _mgr = mgr;
            _rect = new Rect(Screen.width - 260, 10, 250, 520);
            enabled = false;
        }

        private void OnGUI()
        {
            if (!_visible) return;
            _rect = GUI.Window(4521, _rect, Draw, "SelfTrackler");
        }

        private void Draw(int id)
        {
            _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUIStyle.none, GUI.skin.verticalScrollbar);
            GUILayout.BeginVertical(GUILayout.Width(210));

            GUILayout.Label("Webhook:");
            _draft.WebhookUrl = GUILayout.PasswordField(_draft.WebhookUrl ?? "", '*', 300, GUILayout.Width(210));
            if (GUILayout.Button("Paste")) _draft.WebhookUrl = (GUIUtility.systemCopyBuffer ?? "").Trim();
            if (GUILayout.Button("Save")) { _mgr.Save(_draft.Clone(), out _); _draft = _mgr.Settings.Clone(); }
            if (GUILayout.Button("Test Webhook")) _mgr.SendTest(_draft.WebhookUrl);

            GUILayout.Label("");
            _draft.TrackingEnabled = Btn("Tracking", _draft.TrackingEnabled);
            _draft.NotifyLaunch = Btn("Launch Msg", _draft.NotifyLaunch);
            _draft.NotifyLobbyJoin = Btn("Join Msg", _draft.NotifyLobbyJoin);
            _draft.NotifyPublicLobbies = Btn("Publics", _draft.NotifyPublicLobbies);
            _draft.NotifyPrivateLobbies = Btn("Privates", _draft.NotifyPrivateLobbies);

            GUILayout.Label("Show in message:");
            _draft.IncludeUsername = Btn("Name", _draft.IncludeUsername);
            _draft.IncludeLobbyType = Btn("Public/Private", _draft.IncludeLobbyType);
            _draft.IncludeRoomCode = Btn("Code", _draft.IncludeRoomCode);
            _draft.IncludePlayerCount = Btn("Players", _draft.IncludePlayerCount);
            _draft.IncludeGamemode = Btn("Gamemode", _draft.IncludeGamemode);
            _draft.IncludeTime = Btn("Time", _draft.IncludeTime);
            _draft.IncludePlatform = Btn("Platform", _draft.IncludePlatform);
            _draft.IncludeMap = Btn("Map", _draft.IncludeMap);
            _draft.IncludeQueue = Btn("Queue", _draft.IncludeQueue);
            _draft.IncludeRegion = Btn("Region", _draft.IncludeRegion);
            _draft.IncludePreviousLobby = Btn("Last Code", _draft.IncludePreviousLobby);
            _draft.IncludePlayerNames = Btn("Player Names", _draft.IncludePlayerNames);
            _draft.UseEmbeds = Btn("Embeds", _draft.UseEmbeds);

            GUILayout.EndVertical();
            GUILayout.EndScrollView();
            GUI.DragWindow();
        }

        private static bool Btn(string name, bool on)
        {
            if (GUILayout.Button(name + ": " + (on ? "ON" : "OFF"))) return !on;
            return on;
        }
    }
}
