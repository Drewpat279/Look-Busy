using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// Placeholder sound effects generated in code, so the prototype has audio feedback before we
    /// pick real sounds. Each clip is built once and cached. Replace with real AudioClips later.
    /// </summary>
    public static class ProceduralAudio
    {
        private const int Rate = 44100;
        private static AudioClip _spotted, _caught, _escaped, _jumpscare, _doorBang, _stamp, _whimper;
        private static AudioSource _ui;

        /// <summary>Two quick rising beeps: "the boss sees you!"</summary>
        public static AudioClip Spotted => _spotted ??= Make("spotted", 0.32f, t =>
            Square(t < 0.14f ? 880f : 1320f, t) * Env(t % 0.16f, 0.005f, 18f) * 0.35f);

        /// <summary>Low buzzer: strike.</summary>
        public static AudioClip Caught => _caught ??= Make("caught", 0.6f, t =>
            (Square(110f, t) * 0.5f + Square(116f, t) * 0.5f) * Env(t, 0.01f, 4f) * 0.45f);

        /// <summary>Little relieved chime.</summary>
        public static AudioClip Escaped => _escaped ??= Make("escaped", 0.35f, t =>
            Mathf.Sin(2f * Mathf.PI * (t < 0.12f ? 660f : 990f) * t) * Env(t % 0.12f, 0.005f, 14f) * 0.3f);

        /// <summary>Harsh dissonant blast + noise for the firing jumpscare.</summary>
        public static AudioClip Jumpscare => _jumpscare ??= Make("jumpscare", 1.1f, t =>
        {
            float chord = Saw(233f, t) + Saw(247f, t) + Saw(349f, t) + Saw(370f, t);
            return Mathf.Clamp((chord * 0.25f + Noise(t) * 0.5f) * Env(t, 0.004f, 3f), -1f, 1f) * 0.9f;
        });

        /// <summary>Front door slamming open.</summary>
        public static AudioClip DoorBang => _doorBang ??= Make("door", 0.5f, t =>
            (Noise(t) * 0.7f + Mathf.Sin(2f * Mathf.PI * 70f * t)) * Env(t, 0.002f, 12f) * 0.8f);

        /// <summary>Rubber stamp thunk.</summary>
        public static AudioClip Stamp => _stamp ??= Make("stamp", 0.15f, t =>
            (Mathf.Sin(2f * Mathf.PI * 140f * t) + Noise(t) * 0.4f) * Env(t, 0.001f, 40f) * 0.6f);

        /// <summary>Tiny scared whimper (hiding spots, part B).</summary>
        public static AudioClip Whimper => _whimper ??= Make("whimper", 0.7f, t =>
        {
            float f = 520f + 180f * Mathf.Sin(t * 9f) - t * 200f;
            return Mathf.Sin(2f * Mathf.PI * f * t) * Env(t, 0.05f, 4f) * 0.35f * (0.7f + 0.3f * Mathf.Sin(t * 60f));
        });

        /// <summary>Plays a clip as 2D UI sound (not positional).</summary>
        public static void PlayUi(AudioClip clip, float volume = 1f)
        {
            if (_ui == null)
            {
                GameObject go = new GameObject("UiAudio");
                Object.DontDestroyOnLoad(go);
                _ui = go.AddComponent<AudioSource>();
                _ui.spatialBlend = 0f;
                _ui.playOnAwake = false;
            }
            _ui.PlayOneShot(clip, volume);
        }

        private static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            int n = (int)(Rate * seconds);
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = f(i / (float)Rate);
            AudioClip c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        private static float Env(float t, float attack, float decay) => Mathf.Min(1f, t / attack) * Mathf.Exp(-t * decay);
        private static float Square(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t) >= 0f ? 1f : -1f;
        private static float Saw(float f, float t) => 2f * (t * f - Mathf.Floor(t * f + 0.5f));
        private static uint _seed = 12345;
        private static float Noise(float t) { _seed = _seed * 1664525u + 1013904223u; return (_seed >> 8) / 8388608f - 1f; }
    }
}
