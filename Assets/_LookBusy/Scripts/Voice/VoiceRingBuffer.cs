namespace LookBusy.Voice
{
    /// <summary>
    /// Thread-safe float ring buffer. The network thread (main thread) writes decoded voice,
    /// the audio thread reads it inside the AudioClip callback. Pure C#, no Unity, so it's unit-testable.
    /// </summary>
    public sealed class VoiceRingBuffer
    {
        private readonly float[] _data;
        private readonly object _lock = new object();
        private int _read;
        private int _count;

        public VoiceRingBuffer(int capacity) { _data = new float[capacity]; }

        public int Capacity => _data.Length;
        public int Count { get { lock (_lock) return _count; } }

        /// <summary>Adds samples. If full, the oldest audio is dropped so latency can't grow forever.</summary>
        public void Write(float[] src, int length)
        {
            lock (_lock)
            {
                for (int i = 0; i < length; i++)
                {
                    int write = (_read + _count) % _data.Length;
                    _data[write] = src[i];
                    if (_count < _data.Length) _count++;
                    else _read = (_read + 1) % _data.Length; // overwrite oldest
                }
            }
        }

        /// <summary>Fills dst with buffered audio, padding with silence when we run dry. Returns real samples read.</summary>
        public int Read(float[] dst, int length)
        {
            lock (_lock)
            {
                int n = length < _count ? length : _count;
                for (int i = 0; i < n; i++)
                {
                    dst[i] = _data[_read];
                    _read = (_read + 1) % _data.Length;
                }
                _count -= n;
                for (int i = n; i < length; i++) dst[i] = 0f;
                return n;
            }
        }

        /// <summary>Drops the oldest samples so at most maxSamples remain (keeps voice from lagging behind).</summary>
        public void TrimTo(int maxSamples)
        {
            lock (_lock)
            {
                if (_count <= maxSamples) return;
                int drop = _count - maxSamples;
                _read = (_read + drop) % _data.Length;
                _count = maxSamples;
            }
        }

        public void Clear() { lock (_lock) { _read = 0; _count = 0; } }
    }
}
