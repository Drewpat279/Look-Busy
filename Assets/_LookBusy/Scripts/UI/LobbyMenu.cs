using LookBusy.Game;
using LookBusy.Net;
using LookBusy.Player;
using LookBusy.Steam;
using LookBusy.Voice;
using UnityEngine;

namespace LookBusy.UI
{
    /// <summary>
    /// Bare-bones menu drawn with Unity's immediate-mode GUI (OnGUI). Ugly but needs no prefabs,
    /// fonts or canvases, which is perfect for a spike. A real UI comes later.
    /// Esc opens/closes the menu while playing. Hold Tab for the player list.
    /// </summary>
    public sealed class LobbyMenu : MonoBehaviour
    {
        [SerializeField] private NetworkLauncher _launcher;

        private bool _menuOpen = true;
        /// <summary>True while the Esc menu is showing (the game HUD hides behind it).</summary>
        public static bool IsOpen { get; private set; } = true;
        private string _lanAddress = "localhost";
        private GUIStyle _title;
        private GUIStyle _box;
        private PlayerIdentity _lastLocal;

        private void Update()
        {
            bool running = _launcher != null && _launcher.IsRunning;
            if (!running && !_menuOpen) SetMenu(true);
            // Our player just spawned: close the menu and drop into the game.
            if (PlayerIdentity.Local != _lastLocal)
            {
                _lastLocal = PlayerIdentity.Local;
                if (_lastLocal != null) SetMenu(false);
            }
            if (running && PlayerInputReader.MenuPressed) SetMenu(!_menuOpen);
            // Click back into the game to re-lock the mouse.
            if (running && !_menuOpen && Cursor.lockState != CursorLockMode.Locked && PlayerInputReader.MousePressed(0))
                PlayerInputReader.SetCursorLocked(true);
        }

        private void SetMenu(bool open)
        {
            _menuOpen = open;
            IsOpen = open;
            bool inGame = _launcher != null && _launcher.IsRunning && PlayerIdentity.Local != null;
            PlayerInputReader.SetCursorLocked(!open && inGame);
        }

        private void OnGUI()
        {
            EnsureStyles();
            float scale = Mathf.Max(1f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;

            DrawHud(w, h);
            if (PlayerInputReader.ScoreboardHeld || _menuOpen) DrawPlayerList(w);
            if (_menuOpen) DrawMenu(w, h);
        }

        private void DrawMenu(float w, float h)
        {
            Rect r = new Rect(w / 2 - 210, h / 2 - 230, 420, 460);
            GUILayout.BeginArea(r, _box);
            GUILayout.Label("LOOK BUSY  (stack spike)", _title);

            string steam = SteamBootstrap.Initialized
                ? $"Steam: {SteamBootstrap.LocalName}"
                : $"Steam: offline. {SteamBootstrap.InitError}";
            GUILayout.Label(steam);
            GUILayout.Label("Network: " + (_launcher != null ? _launcher.Status : "missing launcher"));
            if (SteamLobby.Instance != null && !string.IsNullOrEmpty(SteamLobby.Instance.Status))
                GUILayout.Label("Lobby: " + SteamLobby.Instance.Status);
            GUILayout.Space(8);

            bool running = _launcher != null && _launcher.IsRunning;
            if (!running)
            {
                GUI.enabled = SteamBootstrap.Initialized;
                if (GUILayout.Button("Host on Steam", GUILayout.Height(36)))
                    SteamLobby.Instance.HostLobby();
                GUI.enabled = true;
                GUILayout.Label("Friends join with Shift+Tab > Friends > right-click you > Join Game, or from your invite.");
                GUILayout.Space(10);

                GUILayout.Label("LAN test (two copies on one PC, or same network):");
                if (GUILayout.Button("Host LAN test")) _launcher.StartLanHost();
                GUILayout.BeginHorizontal();
                _lanAddress = GUILayout.TextField(_lanAddress, GUILayout.Width(220));
                if (GUILayout.Button("Join LAN")) _launcher.JoinLan(_lanAddress);
                GUILayout.EndHorizontal();
            }
            else
            {
                if (_launcher.CurrentMode == NetworkLauncher.Mode.Steam && SteamLobby.Instance != null && SteamLobby.Instance.InLobby)
                {
                    if (GUILayout.Button("Invite friends (Steam overlay)", GUILayout.Height(32)))
                        SteamLobby.Instance.OpenInviteOverlay();
                }
                DrawMatchControls();
                if (GUILayout.Button("Back to game (Esc)", GUILayout.Height(32))) SetMenu(false);
                if (GUILayout.Button(_launcher.IsHost ? "Stop hosting" : "Leave")) { _launcher.Leave(); SteamLobby.Instance?.LeaveLobby(); }
            }

            GUILayout.Space(10);
            GUILayout.Label("Voice");
            if (!SteamBootstrap.Initialized) GUILayout.Label("(needs Steam)");
            PlayerVoice.Mode = GUILayout.Toggle(PlayerVoice.Mode == PlayerVoice.MicMode.PushToTalk, " Push-to-talk (hold V)")
                ? PlayerVoice.MicMode.PushToTalk : PlayerVoice.MicMode.Open;
            PlayerVoice.Muted = GUILayout.Toggle(PlayerVoice.Muted, " Mute my mic");
            PlayerVoice.MicTest = GUILayout.Toggle(PlayerVoice.MicTest, " Mic test (hear myself)");

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Quit")) Application.Quit();
            GUILayout.EndArea();
        }

        /// <summary>Host-only: start the match from the lobby, or cut it short.</summary>
        private void DrawMatchControls()
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null || !_launcher.IsHost) return;
            if (rm.Phase == RoundPhase.Lobby)
            {
                GUI.enabled = rm.CanStartMatch;
                if (GUILayout.Button($"Start match ({PlayerState.All.Count} players)", GUILayout.Height(36)))
                {
                    rm.ServerStartMatch();
                    SetMenu(false);
                }
                GUI.enabled = true;
                if (!rm.CanStartMatch)
                    GUILayout.Label($"Need at least {GameConfig.Instance.MinPlayersToStart} players to start.");
            }
            else if (GUILayout.Button("End match (back to lobby)"))
            {
                rm.ServerAbortMatch();
            }
        }

        private void DrawPlayerList(float w)
        {
            if (PlayerIdentity.All.Count == 0) return;
            Rect r = new Rect(w - 250, 10, 240, 30 + PlayerIdentity.All.Count * 24);
            GUILayout.BeginArea(r, _box);
            GUILayout.Label($"Players ({PlayerIdentity.All.Count}/{SteamLobby.MaxPlayers})");
            foreach (PlayerIdentity p in PlayerIdentity.All)
            {
                if (p == null) continue;
                PlayerVoice v = p.GetComponent<PlayerVoice>();
                string talk = v != null && v.IsSpeaking ? "  [talking]" : "";
                Color old = GUI.color;
                GUI.color = p.Color;
                GUILayout.Label(p.DisplayName + (p == PlayerIdentity.Local ? " (you)" : "") + talk);
                GUI.color = old;
            }
            GUILayout.EndArea();
        }

        private void DrawHud(float w, float h)
        {
            if (_launcher == null || !_launcher.IsRunning || _menuOpen) return;
            // Crosshair
            GUI.Label(new Rect(w / 2 - 5, h / 2 - 11, 20, 22), "+");
            // Talking indicator for yourself
            PlayerIdentity me = PlayerIdentity.Local;
            if (me != null)
            {
                PlayerVoice v = me.GetComponent<PlayerVoice>();
                if (v != null && v.IsSpeaking) GUI.Label(new Rect(16, h - 40, 200, 24), "● Talking");
                else if (PlayerVoice.Muted) GUI.Label(new Rect(16, h - 40, 200, 24), "Mic muted");
            }
            GUI.Label(new Rect(16, 10, 600, 24), "Esc: menu   Tab: players   Ctrl/C: crouch   Alt: creep (boss)   V: push-to-talk   F1/F2: dev toggles");
            if (me != null)
            {
                Player.PlayerMotor motor = me.GetComponent<Player.PlayerMotor>();
                if (motor != null)
                {
                    string dev = (motor.ParkourUnlocked ? "PARKOUR (F1)  " : "") + (motor.IsBoss ? "BOSS (F2)" : "");
                    if (dev.Length > 0) GUI.Label(new Rect(16, 32, 600, 24), dev);
                    DrawStaminaBar(w, h, motor);
                }
            }
        }

        private static void DrawStaminaBar(float w, float h, Player.PlayerMotor motor)
        {
            float fill = motor.Stamina01;
            // Only players who can sprint (boss, Fireable) have stamina to show.
            if (!motor.CanSprint) return;
            Rect back = new Rect(w / 2 - 100, h - 40, 200, 10);
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = motor.IsExhausted ? new Color(0.9f, 0.3f, 0.25f) : new Color(0.95f, 0.85f, 0.3f);
            GUI.DrawTexture(new Rect(back.x, back.y, back.width * fill, back.height), Texture2D.whiteTexture);
            GUI.color = old;
            if (motor.IsExhausted) GUI.Label(new Rect(w / 2 - 40, h - 62, 200, 22), "out of breath...");
        }

        private void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 12, 12) };
        }
    }
}
