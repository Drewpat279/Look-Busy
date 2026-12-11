using LookBusy.Steam;
using Steamworks;

namespace LookBusy.Voice
{
    /// <summary>
    /// Steam's built-in voice API. Free, already in Steamworks, and it does its own silence
    /// detection, so it only produces data while you're actually talking.
    /// It hands us compressed packets; Steam doesn't send them anywhere, we do (over FishNet).
    /// </summary>
    public sealed class SteamVoiceBackend : IVoiceBackend
    {
        private readonly byte[] _pcmBytes = new byte[22050 * 2]; // up to ~1s of 16-bit audio per packet
        private int _sampleRate;
        private bool _recording;

        public bool IsAvailable => SteamBootstrap.Initialized;

        public int SampleRate
        {
            get
            {
                if (_sampleRate == 0 && IsAvailable)
                    _sampleRate = (int)SteamUser.GetVoiceOptimalSampleRate();
                return _sampleRate > 0 ? _sampleRate : 24000;
            }
        }

        public void StartRecording()
        {
            if (!IsAvailable || _recording) return;
            SteamUser.StartVoiceRecording();
            _recording = true;
        }

        public void StopRecording()
        {
            if (!IsAvailable || !_recording) return;
            SteamUser.StopVoiceRecording();
            _recording = false;
        }

        public int ReadCompressed(byte[] buffer)
        {
            if (!IsAvailable || !_recording) return 0;
            EVoiceResult available = SteamUser.GetAvailableVoice(out uint size);
            if (available != EVoiceResult.k_EVoiceResultOK || size == 0) return 0;
            EVoiceResult result = SteamUser.GetVoice(true, buffer, (uint)buffer.Length, out uint written);
            return result == EVoiceResult.k_EVoiceResultOK ? (int)written : 0;
        }

        public int Decompress(byte[] packet, int length, float[] samplesOut)
        {
            if (!IsAvailable || length <= 0) return 0;
            EVoiceResult result = SteamUser.DecompressVoice(packet, (uint)length, _pcmBytes, (uint)_pcmBytes.Length,
                out uint written, (uint)SampleRate);
            if (result != EVoiceResult.k_EVoiceResultOK) return 0;

            // 16-bit little-endian PCM -> floats in [-1, 1]
            int samples = System.Math.Min((int)written / 2, samplesOut.Length);
            for (int i = 0; i < samples; i++)
            {
                short s = (short)(_pcmBytes[i * 2] | (_pcmBytes[i * 2 + 1] << 8));
                samplesOut[i] = s / 32768f;
            }
            return samples;
        }
    }
}
