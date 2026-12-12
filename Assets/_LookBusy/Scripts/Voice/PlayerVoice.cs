using FishNet.Connection;
using FishNet.Object;
using FishNet.Transporting;
using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Voice
{
    /// <summary>
    /// Proximity voice for one player, using FishNet to carry the packets:
    ///   owner mic -> compressed packet -> ServerRpc to host -> host checks VoiceRouter ->
    ///   TargetRpc to each allowed listener -> listener decodes -> 3D AudioSource on the speaker's head.
    /// Going through the host (instead of everyone sending to everyone) keeps the "who hears whom"
    /// rules in one trusted place, which we need for fired players and phone calls later.
    /// </summary>
    public sealed class PlayerVoice : NetworkBehaviour
    {
        public enum MicMode { Open, PushToTalk }

        /// <summary>Shared settings for the local player (set from the menu).</summary>
        public static MicMode Mode = MicMode.Open;
        public static bool MicTest;   // hear yourself, to check your mic works
        public static bool Muted;

        [SerializeField] private VoicePlayback _playback;
        [Tooltip("How often we read the mic and send (per second).")]
        [SerializeField] private float _sendRate = 20f;

        private static IVoiceBackend _backend;
        private readonly byte[] _micBuffer = new byte[8 * 1024];
        private float[] _decodeBuffer = new float[48000];
        private float _nextSend;

        public bool IsSpeaking => (_playback != null && _playback.IsSpeaking) || (IsOwner && _transmittingUntil > Time.unscaledTime);
        public VoicePlayback Playback => _playback;
        private float _transmittingUntil;

        private static IVoiceBackend Backend => _backend ??= new SteamVoiceBackend();

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner && Backend.IsAvailable) Backend.StartRecording();
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (IsOwner && _backend != null) _backend.StopRecording();
        }

        private void Update()
        {
            if (!IsOwner || !Backend.IsAvailable) return;
            if (Time.unscaledTime < _nextSend) return;
            _nextSend = Time.unscaledTime + 1f / _sendRate;

            int bytes = Backend.ReadCompressed(_micBuffer);
            if (bytes <= 0) return;

            bool talking = !Muted && (Mode == MicMode.Open || PlayerInputReader.PushToTalkHeld);
            if (!talking) return; // Steam keeps recording; we just throw the audio away.

            byte[] packet = new byte[bytes];
            System.Buffer.BlockCopy(_micBuffer, 0, packet, 0, bytes);
            _transmittingUntil = Time.unscaledTime + 0.3f;

            if (MicTest) PlayLocally(packet);
            // Unreliable is right for voice: a late packet is useless. Big packets go reliable so they aren't dropped for size.
            if (bytes <= 1000) ServerSendVoice(packet, Channel.Unreliable);
            else ServerSendVoice(packet, Channel.Reliable);
        }

        [ServerRpc(RequireOwnership = true)]
        private void ServerSendVoice(byte[] packet, Channel channel = Channel.Unreliable)
        {
            if (packet == null || packet.Length == 0 || packet.Length > 4096) return;
            NetworkConnection speaker = Owner;
            foreach (NetworkConnection listener in ServerManager.Clients.Values)
            {
                if (!listener.IsActive || !VoiceRouter.CanHear(speaker, listener)) continue;
                TargetReceiveVoice(listener, packet, channel);
            }
        }

        [TargetRpc]
        private void TargetReceiveVoice(NetworkConnection conn, byte[] packet, Channel channel = Channel.Unreliable)
        {
            PlayLocally(packet);
        }

        private void PlayLocally(byte[] packet)
        {
            if (_playback == null || !Backend.IsAvailable) return;
            int samples = Backend.Decompress(packet, packet.Length, _decodeBuffer);
            if (samples <= 0) return;
            _playback.SetPositional(!IsOwner); // our own mic test plays in 2D
            _playback.Push(_decodeBuffer, samples, Backend.SampleRate);
        }
    }
}
