using FishNet.Managing;
using FishNet.Object;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using LookBusy.Steam;
using UnityEngine;

namespace LookBusy.Net
{
    /// <summary>
    /// Starts and stops networking. Two ways to play:
    ///  - Steam: real P2P through Steam relays (FishySteamworks). Friends join by Steam invite.
    ///  - LAN test: plain UDP (Tugboat) to an IP address. Use it to test two copies of the game
    ///    on one PC, since Steam only allows one copy per account.
    /// Both transports sit under a Multipass so we can pick at runtime.
    /// </summary>
    public sealed class NetworkLauncher : MonoBehaviour
    {
        public enum Mode { None, Steam, Lan }

        [SerializeField] private NetworkManager _networkManager;
        [SerializeField] private Multipass _multipass;
        [SerializeField] private Tugboat _tugboat;
        [SerializeField] private FishySteamworks.FishySteamworks _steam;
        [SerializeField] private ushort _lanPort = 7770;
        [Tooltip("Networked prefab holding the RoundManager. The host spawns one when it starts.")]
        [SerializeField] private NetworkObject _gameManagerPrefab;

        public static NetworkLauncher Instance { get; private set; }
        public NetworkManager NetworkManager => _networkManager;
        public Mode CurrentMode { get; private set; }
        public bool IsRunning => _networkManager != null && (_networkManager.IsServerStarted || _networkManager.IsClientStarted);
        public bool IsHost => _networkManager != null && _networkManager.IsServerStarted;
        public string Status { get; private set; } = "Not connected";

        private void Awake()
        {
            Instance = this;
            SteamBootstrap.BeforeShutdown += ShutdownSteamTransport;
        }

        private void OnDestroy()
        {
            SteamBootstrap.BeforeShutdown -= ShutdownSteamTransport;
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            if (_networkManager == null) return;
            _networkManager.ClientManager.OnClientConnectionState += OnClientState;
            _networkManager.ServerManager.OnServerConnectionState += OnServerState;
        }

        private void OnDisable()
        {
            if (_networkManager == null) return;
            _networkManager.ClientManager.OnClientConnectionState -= OnClientState;
            _networkManager.ServerManager.OnServerConnectionState -= OnServerState;
        }

        // ---------------- Steam ----------------

        /// <summary>Starts a Steam host (server + our own client). Called by SteamLobby once the lobby exists.</summary>
        public bool StartSteamHost()
        {
            if (!SteamBootstrap.Initialized) { Status = "Steam isn't running"; return false; }
            int index = TransportIndex(_steam);
            if (!_multipass.StartConnection(true, index)) { Status = "Steam server failed to start"; return false; }
            _multipass.SetClientTransport(_steam);
            _networkManager.ClientManager.StartConnection();
            CurrentMode = Mode.Steam;
            Status = "Hosting on Steam";
            return true;
        }

        /// <summary>Joins a Steam host by their SteamID64 (read from the lobby data).</summary>
        public bool JoinSteam(string hostSteamId)
        {
            if (!SteamBootstrap.Initialized) { Status = "Steam isn't running"; return false; }
            _multipass.SetClientTransport(_steam);
            _steam.SetClientAddress(hostSteamId);
            _networkManager.ClientManager.StartConnection();
            CurrentMode = Mode.Steam;
            Status = "Joining host on Steam...";
            return true;
        }

        // ---------------- LAN test ----------------

        public bool StartLanHost()
        {
            int index = TransportIndex(_tugboat);
            _tugboat.SetPort(_lanPort);
            if (!_multipass.StartConnection(true, index)) { Status = "LAN server failed to start"; return false; }
            _multipass.SetClientTransport(_tugboat);
            _tugboat.SetClientAddress("localhost");
            _networkManager.ClientManager.StartConnection();
            CurrentMode = Mode.Lan;
            Status = $"Hosting LAN test on port {_lanPort}";
            return true;
        }

        public bool JoinLan(string address)
        {
            _multipass.SetClientTransport(_tugboat);
            _tugboat.SetPort(_lanPort);
            _tugboat.SetClientAddress(string.IsNullOrWhiteSpace(address) ? "localhost" : address.Trim());
            _networkManager.ClientManager.StartConnection();
            CurrentMode = Mode.Lan;
            Status = $"Joining {address}...";
            return true;
        }

        // ---------------- Stop ----------------

        public void Leave()
        {
            if (_networkManager == null) return;
            if (_networkManager.IsClientStarted) _networkManager.ClientManager.StopConnection();
            if (_networkManager.IsServerStarted) _networkManager.ServerManager.StopConnection(true);
            CurrentMode = Mode.None;
            Status = "Not connected";
        }

        private void ShutdownSteamTransport()
        {
            Leave();
            if (_steam != null) _steam.Shutdown();
        }

        private int TransportIndex(Transport t)
        {
            for (int i = 0; i < _multipass.Transports.Count; i++)
                if (_multipass.Transports[i] == t) return i;
            Debug.LogError($"[Net] {t} is not in the Multipass transport list. Re-run Look Busy > Build Spike Scene.");
            return 0;
        }

        /// <summary>The host owns the match, so it spawns the RoundManager once the server is up.</summary>
        private void SpawnGameManager()
        {
            if (_gameManagerPrefab == null) { Debug.LogError("[Net] No GameManager prefab. Re-run Look Busy > Set Up Everything."); return; }
            if (Game.RoundManager.Instance != null) return;
            NetworkObject nob = Instantiate(_gameManagerPrefab);
            _networkManager.ServerManager.Spawn(nob);
        }

        private void OnClientState(ClientConnectionStateArgs args)
        {
            switch (args.ConnectionState)
            {
                case LocalConnectionState.Started:
                    Status = IsHost ? Status : "Connected";
                    break;
                case LocalConnectionState.Stopped:
                    if (!IsHost)
                    {
                        Status = "Disconnected";
                        CurrentMode = Mode.None;
                        if (SteamLobby.Instance != null) SteamLobby.Instance.LeaveLobby();
                    }
                    break;
            }
        }

        private void OnServerState(ServerConnectionStateArgs args)
        {
            if (args.ConnectionState == LocalConnectionState.Started) SpawnGameManager();
            if (args.ConnectionState == LocalConnectionState.Stopped && SteamLobby.Instance != null)
                SteamLobby.Instance.LeaveLobby();
        }
    }
}
