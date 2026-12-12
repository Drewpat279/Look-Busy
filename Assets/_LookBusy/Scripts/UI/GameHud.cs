using LookBusy.Game;
using LookBusy.Player;
using UnityEngine;

namespace LookBusy.UI
{
    /// <summary>
    /// In-round HUD, drawn with OnGUI like the menu (greybox UI, replaced later):
    /// office clock, your role and strikes, prompts, the stamping minigame, the solitaire screen,
    /// the boss's strike list, spotted/caught warnings, the firing jumpscare and the scoreboard.
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        private GUIStyle _big, _mid, _small, _center, _box;
        private float _scale = 1f;

        private void OnGUI()
        {
            EnsureStyles();
            _scale = Mathf.Max(1f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;

            RoundManager rm = RoundManager.Instance;
            PlayerState me = PlayerState.Local;
            if (rm == null || me == null || LobbyMenu.IsOpen) return;

            // The jumpscare covers everything.
            if (Time.unscaledTime < FiringSequence.JumpscareUntil) { DrawJumpscare(w, h); return; }

            switch (rm.Phase)
            {
                case RoundPhase.Lobby: DrawLobby(w, rm); break;
                case RoundPhase.Intro: DrawIntro(w, h, rm, me); break;
                case RoundPhase.Playing: DrawPlaying(w, h, rm, me); break;
                case RoundPhase.Scoreboard: DrawScoreboard(w, h, rm); break;
            }
            if (rm.Phase == RoundPhase.Lobby && RoundManager.LastScoreboard != null && RoundManager.LastScoreboardIsFinal
                && PlayerInputReader.ScoreboardHeld)
                DrawScoreboard(w, h, rm);
            DrawBanner(w, h);
        }

        // ------------------------------------------------------------------ phases

        private void DrawLobby(float w, RoundManager rm)
        {
            string text = $"Lobby: {PlayerState.All.Count} in the office. ";
            text += rm.IsServerInitialized ? "Press Esc > Start match when everyone's here." : "Waiting for the host to start the match.";
            Shadow(new Rect(w / 2 - 300, 12, 600, 26), text, _center);
        }

        private void DrawIntro(float w, float h, RoundManager rm, PlayerState me)
        {
            Shadow(new Rect(0, h * 0.28f, w, 50), $"Round {rm.RoundNumber} of {rm.RoundCount}", _big);
            string role = me.IsBoss
                ? "YOU are the BOSS.\nCatch slackers in the act. Fire anyone with 3 strikes (hold E). Keep the forms moving."
                : $"{rm.BossName} is the boss.\nSit at a desk (E). Q flips between solitaire and work. Don't get caught!";
            Shadow(new Rect(w / 2 - 400, h * 0.28f + 60, 800, 80), role, _mid);
            Shadow(new Rect(0, h * 0.28f + 150, w, 30), $"Clocking in... {Mathf.CeilToInt(rm.PhaseLength - rm.Elapsed)}", _center);
        }

        private void DrawPlaying(float w, float h, RoundManager rm, PlayerState me)
        {
            // Clock
            Shadow(new Rect(w / 2 - 150, 8, 300, 40), rm.OfficeClock, _big);
            Shadow(new Rect(w / 2 - 150, 46, 300, 22), $"Round {rm.RoundNumber}/{rm.RoundCount}   {(me.IsBoss ? "BOSS" : "Employee")}", _center);

            if (me.IsBoss) DrawBossPanel(w, rm, me);
            else DrawEmployeePanel(w, h, me);

            DrawPrompt(w, h);
            if (!me.IsBoss && me.SeatId >= 0)
            {
                if (me.Activity == Activity.Working) DrawStamping(w, h);
                else if (me.Activity == Activity.Solitaire) DrawSolitaire(w, h);
            }
            if (Time.unscaledTime < GameFeedback.SpottedUntil) DrawSpotted(w, h);
            if (me.IsFired)
                Shadow(new Rect(0, h - 90, w, 26), "You're fired. Enjoy the lawn until next round.", _center);
        }

        private void DrawEmployeePanel(float w, float h, PlayerState me)
        {
            GameConfig cfg = GameConfig.Instance;
            Rect r = new Rect(16, h - 150, 280, 96);
            GUILayout.BeginArea(r, _box);
            string pips = "";
            for (int i = 0; i < cfg.StrikesToFireable; i++) pips += i < me.Strikes ? "X " : "o ";
            GUILayout.Label($"Strikes: {pips}", _small);
            GUILayout.Label($"Score: {me.Score}    Combo x{me.Combo:0.00}", _small);
            if (me.IsFireable)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 0.45f, 0.4f);
                GUILayout.Label("FIREABLE (secret): hide, points ticking", _small);
                GUI.color = old;
            }
            GUILayout.EndArea();
        }

        private void DrawBossPanel(float w, RoundManager rm, PlayerState me)
        {
            int rows = Mathf.Max(1, RoundManager.BossStrikeTable.Count);
            Rect r = new Rect(16, 80, 260, 60 + rows * 22);
            GUILayout.BeginArea(r, _box);
            GUILayout.Label($"Score: {me.Score}    Forms: {rm.FormsStamped}", _small);
            GUILayout.Label("Strikes (only you see these):", _small);
            foreach (PlayerState p in PlayerState.All)
            {
                if (p == null || p.IsBoss) continue;
                RoundManager.BossStrikeTable.TryGetValue(p.ClientId, out int s);
                string status = s < 0 || p.IsFired ? "FIRED" : s >= GameConfig.Instance.StrikesToFireable ? "FIREABLE!" : new string('X', s);
                GUILayout.Label($"  {p.DisplayName}: {status}", _small);
            }
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ widgets

        private void DrawPrompt(float w, float h)
        {
            if (string.IsNullOrEmpty(PlayerInteractor.Prompt)) return;
            Shadow(new Rect(w / 2 - 300, h / 2 + 30, 600, 26), PlayerInteractor.Prompt, _center);
            if (PlayerInteractor.FireHold > 0f)
            {
                Rect bar = new Rect(w / 2 - 80, h / 2 + 60, 160, 10);
                Fill(bar, new Color(0f, 0f, 0f, 0.6f));
                Fill(new Rect(bar.x, bar.y, bar.width * PlayerInteractor.FireHold, bar.height), new Color(1f, 0.3f, 0.25f));
            }
        }

        private void DrawStamping(float w, float h)
        {
            Rect paper = new Rect(w / 2 - 170, h - 210, 340, 120);
            Fill(paper, new Color(0.96f, 0.95f, 0.9f, 0.95f));
            GUI.color = Color.black;
            GUI.Label(new Rect(paper.x + 10, paper.y + 6, 320, 22), $"FORM 27-B/6    stamped today: {PlayerInteractor.FormsThisRound}", _small);
            GUI.color = Color.white;
            Rect bar = new Rect(paper.x + 20, paper.y + 50, 300, 22);
            Fill(bar, new Color(0.8f, 0.8f, 0.8f));
            float zoneW = bar.width * PlayerInteractor.StampZoneWidth;
            Fill(new Rect(bar.x + bar.width * PlayerInteractor.StampZoneCenter - zoneW / 2, bar.y, zoneW, bar.height), new Color(0.3f, 0.8f, 0.35f));
            Fill(new Rect(bar.x + bar.width * PlayerInteractor.StampMarker - 3, bar.y - 6, 6, bar.height + 12), new Color(0.75f, 0.1f, 0.1f));
            if (Time.unscaledTime < PlayerInteractor.StampFlashUntil)
            {
                GUI.color = new Color(0.8f, 0.1f, 0.1f);
                GUI.Label(new Rect(paper.x, paper.y + 80, paper.width, 30), "APPROVED", _mid);
                GUI.color = Color.white;
            }
            else if (Time.unscaledTime < PlayerInteractor.SmudgeUntil)
            {
                GUI.color = new Color(0.3f, 0.3f, 0.3f);
                GUI.Label(new Rect(paper.x, paper.y + 80, paper.width, 30), "*smudge*", _mid);
                GUI.color = Color.white;
            }
        }

        private void DrawSolitaire(float w, float h)
        {
            Rect table = new Rect(w / 2 - 190, h - 230, 380, 140);
            Fill(table, new Color(0.1f, 0.5f, 0.2f, 0.95f));
            float t = Time.time;
            for (int i = 0; i < 7; i++)
            {
                float x = table.x + 14 + i * 52;
                for (int j = 0; j <= i % 4; j++)
                {
                    Rect card = new Rect(x, table.y + 14 + j * 14, 40, 56);
                    Fill(card, j == i % 4 ? Color.white : new Color(0.2f, 0.3f, 0.7f));
                }
            }
            // A card "flying" to the foundation so it looks like you're playing.
            float p = (t * 0.6f) % 1f;
            Fill(new Rect(Mathf.Lerp(table.x + 20, table.xMax - 60, p), table.y + 90 - Mathf.Sin(p * Mathf.PI) * 60, 40, 56), Color.white);
            GUI.Label(new Rect(table.x, table.yMax - 22, table.width, 20), "Solitaire: points trickling in. Q = boss key!", _center);
        }

        private void DrawSpotted(float w, float h)
        {
            float left = GameFeedback.SpottedUntil - Time.unscaledTime;
            float pulse = 0.35f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 25f));
            Color c = new Color(1f, 0.1f, 0.05f, pulse);
            float b = 28f;
            Fill(new Rect(0, 0, w, b), c);
            Fill(new Rect(0, h - b, w, b), c);
            Fill(new Rect(0, 0, b, h), c);
            Fill(new Rect(w - b, 0, b, h), c);
            Shadow(new Rect(0, h * 0.35f, w, 50), $"THE BOSS SEES YOU!  Q!  ({left:0.0}s)", _big);
        }

        private void DrawBanner(float w, float h)
        {
            if (Time.unscaledTime > GameFeedback.BannerUntil || string.IsNullOrEmpty(GameFeedback.Banner)) return;
            Color old = GUI.color;
            GUI.color = GameFeedback.BannerColor;
            Shadow(new Rect(w / 2 - 400, h * 0.18f, 800, 100), GameFeedback.Banner, _mid);
            GUI.color = old;
        }

        private void DrawJumpscare(float w, float h)
        {
            float shake = 12f;
            Vector2 o = new Vector2(Random.Range(-shake, shake), Random.Range(-shake, shake));
            Fill(new Rect(0, 0, w, h), new Color(0.05f, 0f, 0f));
            Rect face = new Rect(w * 0.15f + o.x, h * 0.05f + o.y, w * 0.7f, h * 0.9f);
            Fill(face, FiringSequence.JumpscareColor);
            Fill(new Rect(face.x + face.width * 0.18f, face.y + face.height * 0.25f, face.width * 0.2f, face.height * 0.14f), Color.black);
            Fill(new Rect(face.x + face.width * 0.62f, face.y + face.height * 0.25f, face.width * 0.2f, face.height * 0.14f), Color.black);
            Fill(new Rect(face.x + face.width * 0.2f, face.y + face.height * 0.6f, face.width * 0.6f, face.height * 0.22f), new Color(0.25f, 0f, 0f));
            Shadow(new Rect(0, h * 0.84f, w, 60), "YOU'RE FIRED!", _big);
        }

        private void DrawScoreboard(float w, float h, RoundManager rm)
        {
            ScoreEntry[] rows = RoundManager.LastScoreboard;
            if (rows == null) return;
            Rect r = new Rect(w / 2 - 330, 80, 660, 90 + rows.Length * 28);
            GUILayout.BeginArea(r, _box);
            GUILayout.Label(RoundManager.LastScoreboardIsFinal ? "FINAL RESULTS" : $"End of round {rm.RoundNumber}: 5:00 PM", _mid);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", _small, GUILayout.Width(170));
            GUILayout.Label("Role", _small, GUILayout.Width(80));
            GUILayout.Label("This round", _small, GUILayout.Width(90));
            GUILayout.Label("Total", _small, GUILayout.Width(70));
            GUILayout.Label("Notes", _small);
            GUILayout.EndHorizontal();
            for (int i = 0; i < rows.Length; i++)
            {
                ScoreEntry e = rows[i];
                bool boss = e.Role == (byte)Role.Boss;
                string notes = boss ? $"{e.Catches} catches, {e.Firings} fired" : e.Fired ? "FIRED" : $"{e.Strikes} strike{(e.Strikes == 1 ? "" : "s")}";
                GUILayout.BeginHorizontal();
                GUILayout.Label((i == 0 ? "1st  " : $"{i + 1}.  ") + e.Name, _small, GUILayout.Width(170));
                GUILayout.Label(boss ? "Boss" : "Employee", _small, GUILayout.Width(80));
                GUILayout.Label(e.RoundPoints.ToString(), _small, GUILayout.Width(90));
                GUILayout.Label(e.MatchPoints.ToString(), _small, GUILayout.Width(70));
                GUILayout.Label(notes, _small);
                GUILayout.EndHorizontal();
            }
            if (!RoundManager.LastScoreboardIsFinal && rm.Phase == RoundPhase.Scoreboard)
                GUILayout.Label($"Next round in {Mathf.CeilToInt(rm.PhaseLength - rm.Elapsed)}...", _small);
            GUILayout.EndArea();
        }

        // ------------------------------------------------------------------ helpers

        private void Shadow(Rect r, string text, GUIStyle style)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f * old.a);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, style);
            GUI.color = old;
            GUI.Label(r, text, style);
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void EnsureStyles()
        {
            if (_big != null) return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _mid = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            _center = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
        }
    }
}
