using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// Local, on-screen and audio reactions to what the host decides (spotted, caught, escaped...).
    /// GameHud reads the public state here to draw banners.
    /// </summary>
    public static class GameFeedback
    {
        public static string Banner { get; private set; } = "";
        public static Color BannerColor { get; private set; } = Color.white;
        public static float BannerUntil { get; private set; }

        /// <summary>Local employee: red flash while the boss has you in the grace window.</summary>
        public static float SpottedUntil { get; private set; }
        public static float SpottedDuration { get; private set; }

        public static void ShowBanner(string text, Color color, float seconds = 2.5f)
        {
            Banner = text;
            BannerColor = color;
            BannerUntil = Time.unscaledTime + seconds;
        }

        // ---- employee side ----
        public static void OnLocalSpotted(float grace)
        {
            SpottedDuration = grace;
            SpottedUntil = Time.unscaledTime + grace;
            ProceduralAudio.PlayUi(ProceduralAudio.Spotted, 0.9f);
        }

        public static void OnLocalCaught(int strikes, bool fireable)
        {
            SpottedUntil = 0f;
            ProceduralAudio.PlayUi(ProceduralAudio.Caught);
            if (fireable)
                ShowBanner("STRIKE 3. You're FIREABLE.\nNo more slacking. Your points tick up while you stay hidden.\nOnly you know. Run!", new Color(1f, 0.35f, 0.3f), 6f);
            else
                ShowBanner($"CAUGHT! Strike {strikes}", new Color(1f, 0.45f, 0.35f), 3f);
        }

        public static void OnLocalEscaped()
        {
            SpottedUntil = 0f;
            ProceduralAudio.PlayUi(ProceduralAudio.Escaped, 0.8f);
            ShowBanner("Phew. Looked busy just in time.", new Color(0.6f, 1f, 0.6f), 2f);
        }

        // ---- boss side ----
        public static PlayerState BossTarget { get; private set; }
        public static float BossZoomUntil { get; private set; }

        public static void OnBossSpotted(PlayerState target, float grace)
        {
            BossTarget = target;
            BossZoomUntil = Time.unscaledTime + grace;
            ProceduralAudio.PlayUi(ProceduralAudio.Spotted, 0.7f);
        }

        public static void OnBossCaught(string name, int strikes)
        {
            ProceduralAudio.PlayUi(ProceduralAudio.Caught, 0.6f);
            ShowBanner($"Caught {name}! ({strikes} strike{(strikes == 1 ? "" : "s")})", new Color(1f, 0.85f, 0.3f), 2.5f);
        }

        public static void OnBossMissed(string name)
        {
            ShowBanner($"{name} looked busy just in time...", new Color(0.8f, 0.8f, 0.8f), 2f);
        }
    }
}
