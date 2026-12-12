using LookBusy.Net;
using Steamworks;
using UnityEngine;

namespace LookBusy.Steam
{
    /// <summary>
    /// Steam lobby flow:
    ///  1. Host clicks "Host" -> we create a friends-only Steam lobby (max 6).
    ///  2. When it's created, we write our SteamID into the lobby data and start the FishNet host.
    ///  3. Friends get invited through the Steam overlay (Shift+Tab) or "Join game" in the friends list.
    ///  4. Steam tells the friend's game to join the lobby; once inside, we read the host's SteamID
    ///     from the lobby data and connect FishNet to it over Steam P2P.
    /// The lobby is only a meeting point. All gameplay traffic goes through FishNet.
    /// </summary>
    public sealed class SteamLobby : MonoBehaviour
    {
        public const int MaxPlayers = 6;
        private const string HostAddressKey = "HostAddress";
        private const string GameKey = "game";
        private const string GameValue = "look-busy";

        public static SteamLobby Instance { get; private set; }

        public CSteamID CurrentLobby { get; private set; } = CSteamID.Nil;
        public bool InLobby => CurrentLobby != CSteamID.Nil;
        public string Status { get; private set; } = "";

        private Callback<LobbyCreated_t> _lobbyCreated;
        private Callback<GameLobbyJoinRequested_t> _joinRequested;
        private Callback<LobbyEnter_t> _lobbyEntered;
        private bool _creating;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (!SteamBootstrap.Initialized) return;
            _lobbyCreated = Callback<LobbyCreated_t>.Create(OnLobbyCreated);
            _joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
            _lobbyEntered = Callback<LobbyEnter_t>.Create(OnLobbyEntered);

            // If the game was launched by accepting an invite while it was closed,
            // Steam passes "+connect_lobby <id>" on the command line.
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong id))
                {
                    JoinLobby(new CSteamID(id));
                    break;
                }
            }
        }

        private void OnDestroy()
        {
            _lobbyCreated?.Dispose();
            _joinRequested?.Dispose();
            _lobbyEntered?.Dispose();
            if (Instance == this) Instance = null;
        }

        public void HostLobby()
        {
            if (!SteamBootstrap.Initialized || _creating || InLobby) return;
            _creating = true;
            Status = "Creating Steam lobby...";
            SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxPlayers);
        }

        public void JoinLobby(CSteamID lobby)
        {
            if (!SteamBootstrap.Initialized) return;
            Status = "Joining lobby...";
            SteamMatchmaking.JoinLobby(lobby);
        }

        public void OpenInviteOverlay()
        {
            if (!SteamBootstrap.Initialized || !InLobby) return;
            SteamFriends.ActivateGameOverlayInviteDialog(CurrentLobby);
        }

        public void LeaveLobby()
        {
            if (!InLobby) return;
            SteamMatchmaking.LeaveLobby(CurrentLobby);
            CurrentLobby = CSteamID.Nil;
            Status = "";
        }

        private void OnLobbyCreated(LobbyCreated_t result)
        {
            _creating = false;
            if (result.m_eResult != EResult.k_EResultOK)
            {
                Status = "Couldn't create lobby: " + result.m_eResult;
                return;
            }

            CurrentLobby = new CSteamID(result.m_ulSteamIDLobby);
            SteamMatchmaking.SetLobbyData(CurrentLobby, HostAddressKey, SteamUser.GetSteamID().ToString());
            SteamMatchmaking.SetLobbyData(CurrentLobby, GameKey, GameValue);
            SteamMatchmaking.SetLobbyData(CurrentLobby, "name", SteamFriends.GetPersonaName() + "'s office");
            Status = "Lobby ready. Invite friends!";

            if (NetworkLauncher.Instance == null || !NetworkLauncher.Instance.StartSteamHost())
            {
                Status = "Lobby made, but the host failed to start";
                LeaveLobby();
            }
        }

        private void OnJoinRequested(GameLobbyJoinRequested_t request)
        {
            // A friend invited us (or we clicked "Join game"). Drop whatever we were doing first.
            if (NetworkLauncher.Instance != null && NetworkLauncher.Instance.IsRunning)
                NetworkLauncher.Instance.Leave();
            LeaveLobby();
            JoinLobby(request.m_steamIDLobby);
        }

        private void OnLobbyEntered(LobbyEnter_t entered)
        {
            CurrentLobby = new CSteamID(entered.m_ulSteamIDLobby);

            // The host also gets this callback for its own lobby; it's already running.
            if (NetworkLauncher.Instance != null && NetworkLauncher.Instance.IsHost)
                return;

            if (entered.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Status = "Couldn't join lobby (full or closed?)";
                CurrentLobby = CSteamID.Nil;
                return;
            }

            string hostAddress = SteamMatchmaking.GetLobbyData(CurrentLobby, HostAddressKey);
            if (string.IsNullOrEmpty(hostAddress))
            {
                Status = "Lobby has no host address";
                LeaveLobby();
                return;
            }

            Status = "Connecting to host...";
            NetworkLauncher.Instance?.JoinSteam(hostAddress);
        }
    }
}
