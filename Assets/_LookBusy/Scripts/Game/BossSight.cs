using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// "The boss can only catch what they actually see": view cone + range + line of sight.
    /// The boss's machine runs this to spot people, and the host runs it again (a bit more
    /// leniently, because positions are a few milliseconds old) before anything counts.
    /// </summary>
    public static class BossSight
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        public static bool CanSee(PlayerMotor boss, PlayerMotor target, GameConfig cfg, float leniency = 1f)
        {
            if (boss == null || target == null || boss.Head == null) return false;
            Vector3 eye = boss.Head.position;
            Vector3 forward = boss.Head.forward;
            float range = cfg.SightRange * leniency;
            float halfAngle = cfg.SightHalfAngle + (leniency > 1f ? 10f : 0f);

            // Check the head and the chest: seeing either one is enough.
            Vector3 feet = target.transform.position;
            float headY = target.Head != null ? target.Head.localPosition.y : 1.6f;
            Vector3[] points = { feet + Vector3.up * headY, feet + Vector3.up * (headY * 0.6f) };
            foreach (Vector3 p in points)
            {
                Vector3 to = p - eye;
                float dist = to.magnitude;
                if (dist > range || dist < 0.01f) continue;
                if (Vector3.Angle(forward, to) > halfAngle) continue;
                if (Clear(eye, to / dist, dist, boss.transform, target.transform)) return true;
            }
            return false;
        }

        /// <summary>True if nothing but the boss and target themselves is in the way.</summary>
        private static bool Clear(Vector3 from, Vector3 dir, float dist, Transform boss, Transform target)
        {
            int n = Physics.RaycastNonAlloc(from, dir, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Transform t = Hits[i].collider.transform;
                if (t.IsChildOf(boss) || t.IsChildOf(target)) continue;
                return false;
            }
            return true;
        }
    }
}
