using UnityEngine;

namespace LookBusy.Voice
{
    /// <summary>
    /// Plays one player's incoming voice from their head position as 3D sound, so you hear
    /// people louder when they're close and from the right direction (proximity chat).
    /// Uses a looping streaming AudioClip whose reader pulls samples out of a ring buffer.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VoicePlayback : MonoBehaviour
    {
        [Tooltip("Full volume inside this distance (meters).")]
        [SerializeField] private float _minDistance = 2f;
        [Tooltip("Silent beyond this distance (meters). Roughly two cubicle rows.")]
        [SerializeField] private float _maxDistance = 18f;
        [Tooltip("Max audio we keep queued, in seconds. Lower = less delay, more risk of choppy audio.")]
        [SerializeField] private float _maxLatency = 0.25f;

        private AudioSource _source;
        private VoiceRingBuffer _buffer;
        private int _sampleRate;
        private float _lastVoiceTime = -10f;

        /// <summary>True for a short moment after audio arrives. Drives the "talking" icon.</summary>
        public bool IsSpeaking => Time.unscaledTime - _lastVoiceTime < 0.3f;
        /// <summary>0..1 multiplier, e.g. to mute someone locally.</summary>
        public float Volume { get => _source != null ? _source.volume : 1f; set { if (_source != null) _source.volume = value; } }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = true;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = _minDistance;
            _source.maxDistance = _maxDistance;
            _source.dopplerLevel = 0f;
        }

        /// <summary>2D (non-positional) for things like hearing your own mic test or a phone call.</summary>
        public void SetPositional(bool positional) => _source.spatialBlend = positional ? 1f : 0f;

        public void Push(float[] samples, int count, int sampleRate)
        {
            if (count <= 0) return;
            EnsureClip(sampleRate);
            _buffer.Write(samples, count);
            _buffer.TrimTo(Mathf.CeilToInt(_sampleRate * _maxLatency));
            _lastVoiceTime = Time.unscaledTime;
            if (!_source.isPlaying) _source.Play();
        }

        private void EnsureClip(int sampleRate)
        {
            if (_buffer != null && sampleRate == _sampleRate) return;
            _sampleRate = sampleRate;
            _buffer = new VoiceRingBuffer(sampleRate * 2);
            _source.Stop();
            _source.clip = AudioClip.Create("voice-" + name, sampleRate, 1, sampleRate, true, OnAudioRead);
        }

        // Runs on Unity's audio thread.
        private void OnAudioRead(float[] data)
        {
            if (_buffer == null) { System.Array.Clear(data, 0, data.Length); return; }
            _buffer.Read(data, data.Length);
        }
    }
}
