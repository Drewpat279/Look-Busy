using Steamworks;
using UnityEngine;

namespace LookBusy.Steam
{
    /// <summary>
    /// Starts the Steam API once, pumps its callbacks every frame, and shuts it down on quit.
    /// Everything Steam-related (lobbies, P2P transport, voice) checks <see cref="Initialized"/> first,
    /// so the game still runs without Steam (LAN test mode).
    ///
    /// Dev uses App ID 480 (Valve's "Spacewar" test app) from steam_appid.txt in the project root.
    /// When the real App ID exists, change that file and the build copy.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SteamBootstrap : MonoBehaviour
    {
        public static bool Initialized { get; private set; }
        /// <summary>Raised right before SteamAPI.Shutdown so networking can close its Steam sockets first.</summary>
        public static event System.Action BeforeShutdown;
        public static string InitError { get; private set; } = "";
        private static SteamBootstrap _instance;

        public static CSteamID LocalId => Initialized ? SteamUser.GetSteamID() : CSteamID.Nil;
        public static string LocalName => Initialized ? SteamFriends.GetPersonaName() : "";

        private void Awake()
        {
            if (_instance != null)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            TryInit();
        }

        private static void TryInit()
        {
            if (Initialized) return;
            if (!Packsize.Test())
            {
                InitError = "Steamworks.NET packsize test failed (wrong platform build?)";
                Debug.LogError("[Steam] " + InitError);
                return;
            }
            if (!DllCheck.Test())
            {
                InitError = "Steamworks.NET DLL check failed";
                Debug.LogError("[Steam] " + InitError);
                return;
            }

            try
            {
                Initialized = SteamAPI.Init();
            }
            catch (System.DllNotFoundException e)
            {
                InitError = "steam_api DLL not found: " + e.Message;
                Debug.LogError("[Steam] " + InitError);
                return;
            }

            if (!Initialized)
            {
                InitError = "Steam is not running (or you're not logged in). LAN test mode only.";
                Debug.LogWarning("[Steam] " + InitError);
                return;
            }

            Debug.Log($"[Steam] Ready. Logged in as {SteamFriends.GetPersonaName()} ({SteamUser.GetSteamID()})");
        }

        private void Update()
        {
            if (Initialized)
                SteamAPI.RunCallbacks();
        }

        private void OnApplicationQuit()
        {
            if (!Initialized) return;
            try { BeforeShutdown?.Invoke(); }
            catch (System.Exception e) { Debug.LogException(e); }
            Initialized = false;
            SteamAPI.Shutdown();
        }
    }
}
