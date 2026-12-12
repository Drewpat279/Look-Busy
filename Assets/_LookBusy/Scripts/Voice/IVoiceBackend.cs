namespace LookBusy.Voice
{
    /// <summary>
    /// The swappable part of voice chat: grabbing the mic and (de)compressing audio.
    /// Today it's Steam's free voice API (<see cref="SteamVoiceBackend"/>). If quality isn't good
    /// enough after playtests, a new backend (e.g. Opus via MetaVoiceChat, or Dissonance) can
    /// replace it without touching networking, routing, or playback.
    /// </summary>
    public interface IVoiceBackend
    {
        /// <summary>True when the backend can record and decode (e.g. Steam is running).</summary>
        bool IsAvailable { get; }
        /// <summary>Sample rate of the PCM produced by <see cref="Decompress"/>.</summary>
        int SampleRate { get; }
        void StartRecording();
        void StopRecording();
        /// <summary>Copies any new compressed mic audio into buffer. Returns bytes written (0 = nothing new / silence).</summary>
        int ReadCompressed(byte[] buffer);
        /// <summary>Decodes one compressed packet into mono float samples. Returns sample count.</summary>
        int Decompress(byte[] packet, int length, float[] samplesOut);
    }
}
