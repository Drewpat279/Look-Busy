using FishNet.Connection;

namespace LookBusy.Voice
{
    /// <summary>
    /// Host-side rules for who can hear whom. The host forwards every voice packet, so this one
    /// function is where proximity "rooms" live. Distance falloff itself happens on the listener's
    /// side through the 3D AudioSource (it's cheaper and sounds right).
    ///
    /// Spike: everyone hears everyone except themselves.
    /// Milestone 2 plan (from the tech-stack doc):
    ///  - Office room: living employees + boss, positional.
    ///  - Fired room: fired players hear everyone but only other fired players hear them.
    ///  - Phone: a fired player prank-calling the boss is heard by the boss only, non-positional.
    /// </summary>
    public static class VoiceRouter
    {
        public static bool CanHear(NetworkConnection speaker, NetworkConnection listener)
        {
            if (speaker == null || listener == null) return false;
            if (speaker.ClientId == listener.ClientId) return false;
            return true;
        }
    }
}
