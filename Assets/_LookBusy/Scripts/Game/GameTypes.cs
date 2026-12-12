namespace LookBusy.Game
{
    public enum Role : byte { Employee = 0, Boss = 1 }

    /// <summary>What a player is doing right now. Everyone can see it (it drives the visuals the boss looks for).</summary>
    public enum Activity : byte
    {
        None = 0,
        Working = 1,      // stamping forms: safe
        Solitaire = 10,   // Tier 1 slack at a desk
        WaterCooler = 20, // Tier 2 (part B)
        ChairRacing = 21, // Tier 2 (part B)
        Hiding = 30,      // in a hiding spot (part B)
    }

    public enum RoundPhase : byte { Lobby = 0, Intro = 1, Playing = 2, Scoreboard = 3 }

    public static class ActivityExt
    {
        public static bool IsSlacking(this Activity a) => a == Activity.Solitaire || a == Activity.WaterCooler || a == Activity.ChairRacing;
    }
}
