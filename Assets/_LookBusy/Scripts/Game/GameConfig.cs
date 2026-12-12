using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// Every gameplay number in one place, as the design doc asks. Edit the asset at
    /// Assets/_LookBusy/Resources/GameConfig.asset (made by the Look Busy menu). The host's values
    /// are the ones that count, since the host runs the rules.
    /// </summary>
    [CreateAssetMenu(menuName = "Look Busy/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("Round")]
        [Tooltip("Real seconds per round (the 9-to-5 workday). Design: 8 min, may drop to 5-6.")]
        public float RoundSeconds = 480f;
        public float RoundIntroSeconds = 4f;
        public float ScoreboardSeconds = 12f;
        [Tooltip("Lowest player count that can start a match. Design is 4-6; 2 lets you test.")]
        public int MinPlayersToStart = 2;

        [Header("Employee scoring")]
        [Tooltip("Tier 1 (solitaire etc.): points per second while active.")]
        public float Tier1PointsPerSecond = 1f;
        [Tooltip("Seconds of uninterrupted Tier 1 slacking that count as one 'completed' slack for the combo.")]
        public float Tier1SecondsPerChain = 15f;
        public int Tier2Points = 50;
        public int Tier3Points = 250;
        [Tooltip("Combo multiplier gained per completed slacktivity.")]
        public float ComboStep = 0.25f;
        public float ComboMax = 3f;

        [Header("Boss scoring")]
        public int BossPointsPerCatch = 100;
        public int BossPointsPerFiring = 300;
        [Tooltip("Boss points per form stamped anywhere in the office.")]
        public float BossPointsPerFormStamped = 4f;
        [Tooltip("Boss points are scaled by ReferenceEmployees / actual employees, so small lobbies still give big boss rounds.")]
        public int ReferenceEmployees = 4;

        [Header("Catching")]
        [Tooltip("How far the boss can spot slacking (m).")]
        public float SightRange = 22f;
        [Tooltip("Half-angle of the boss's view cone (degrees).")]
        public float SightHalfAngle = 40f;
        [Tooltip("The close-call window: time an employee has to snap back to work after being spotted.")]
        public float GraceSeconds = 0.5f;
        [Tooltip("Extra grace added for the employee's ping, capped (seconds).")]
        public float MaxLatencyGrace = 0.15f;
        [Tooltip("After a catch, that employee can't be caught again for this long.")]
        public float CatchCooldownSeconds = 4f;
        public int StrikesToFireable = 3;

        [Header("Fireable")]
        [Tooltip("Points per second a Fireable employee earns just by staying un-fired.")]
        public float FireablePointsPerSecond = 3f;
        [Tooltip("Most points a Fireable employee can earn before being fired. Keeps them from winning from behind.")]
        public int FireablePointsCap = 250;
        [Tooltip("How close the boss must be to fire someone (m).")]
        public float FireRange = 2.2f;
        [Tooltip("Seconds the boss holds E to fire.")]
        public float FireHoldSeconds = 1f;

        [Header("Work")]
        [Tooltip("Speed of the stamp marker (cycles per second).")]
        public float StampMarkerSpeed = 0.9f;
        [Tooltip("Width of the 'stamp now' zone, 0..1 of the bar.")]
        public float StampZoneWidth = 0.22f;

        private static GameConfig _instance;
        public static GameConfig Instance
        {
            get
            {
                if (_instance != null) return _instance;
                _instance = Resources.Load<GameConfig>("GameConfig");
                if (_instance == null)
                {
                    Debug.LogWarning("[LookBusy] No Resources/GameConfig asset; using defaults. Run Look Busy > Rebuild Office Scene.");
                    _instance = CreateInstance<GameConfig>();
                }
                return _instance;
            }
        }
    }
}
