using System;

namespace LookBusy.Game
{
    /// <summary>
    /// Pure scoring math, no Unity or networking, so it can be unit tested.
    /// The host's RoundManager and PlayerState call these.
    /// </summary>
    public static class ScoreRules
    {
        /// <summary>Combo multiplier after this many slacks chained without being caught.</summary>
        public static float ComboMultiplier(int chained, float step, float max)
        {
            if (chained <= 0) return 1f;
            return Math.Min(max, 1f + chained * step);
        }

        /// <summary>Boss points scale so a 2-employee round can still swing the match.</summary>
        public static float BossScale(int employees, int referenceEmployees)
        {
            if (employees <= 0) return 1f;
            float s = referenceEmployees / (float)employees;
            return Math.Max(0.67f, Math.Min(2f, s));
        }

        /// <summary>Points a Fireable employee earns this tick, respecting the cap.</summary>
        public static float FireableTick(float earnedSoFar, float perSecond, float dt, float cap)
        {
            if (earnedSoFar >= cap) return 0f;
            return Math.Min(perSecond * dt, cap - earnedSoFar);
        }

        /// <summary>Real seconds elapsed -> office clock minutes since midnight (9:00 to 17:00).</summary>
        public static int OfficeClockMinutes(float elapsed, float roundSeconds)
        {
            if (roundSeconds <= 0f) return 9 * 60;
            float t = Math.Max(0f, Math.Min(1f, elapsed / roundSeconds));
            return 9 * 60 + (int)(t * 8 * 60);
        }

        public static string FormatClock(int minutes)
        {
            int h24 = minutes / 60, m = minutes % 60;
            int h12 = h24 % 12 == 0 ? 12 : h24 % 12;
            return $"{h12}:{m:00} {(h24 < 12 ? "AM" : "PM")}";
        }
    }
}
