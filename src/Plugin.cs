using System;
using BepInEx;
using BepInEx.Logging;
using SelfTrackler.UI;
using UnityEngine;

namespace SelfTrackler
{
    /// <summary>
    /// BepInEx entry point. Creates SelfTrackler's own persistent host object (independent of the
    /// BepInEx manager object) carrying the tracker, the TAB menu and the key listener.
    /// No Harmony patches are needed: everything uses Gorilla Tag's public NetworkSystem events
    /// and Photon's room state, so the mod works in vanilla and modded lobbies alike.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInProcess("Gorilla Tag.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.selftrackler.gorillatag";
        public const string Name = "SelfTrackler";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static SettingsStore Store;

        private void Awake()
        {
            Log = Logger;
            try
            {
                Store = new SettingsStore(Config);
                var host = new GameObject("SelfTrackler");
                DontDestroyOnLoad(host);
                host.hideFlags = HideFlags.HideAndDontSave;
                var mgr = host.AddComponent<TrackerManager>();
                mgr.Init(Store);
                var menu = host.AddComponent<TrackerMenu>();
                menu.Init(mgr);
                host.AddComponent<MenuKeyListener>().Init(menu);
                Logger.LogInfo(Name + " " + Version + " loaded. Press " + Store.MenuKey.Value + " to open the menu.");
            }
            catch (Exception e)
            {
                Logger.LogError("SelfTrackler failed to initialise: " + e);
            }
        }
    }

    /// <summary>
    /// Toggles the menu. Gorilla Tag ships Unity's Input System package; the legacy Input API is
    /// tried first and the Input System keyboard is used as a fallback.
    /// </summary>
    internal sealed class MenuKeyListener : MonoBehaviour
    {
        private TrackerMenu _menu;
        private bool _legacyBroken;

        public void Init(TrackerMenu menu) => _menu = menu;

        private void Update()
        {
            if (_menu == null) return;
            if (WasPressed(Plugin.Store.MenuKey.Value)) _menu.Visible = !_menu.Visible;
        }

        private bool WasPressed(KeyCode key)
        {
            if (!_legacyBroken)
            {
                try { return Input.GetKeyDown(key); }
                catch (InvalidOperationException) { _legacyBroken = true; }
                catch { _legacyBroken = true; }
            }
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb == null) return false;
                if (Enum.TryParse(key.ToString(), out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None)
                    return kb[k].wasPressedThisFrame;
            }
            catch { }
            return false;
        }
    }
}
