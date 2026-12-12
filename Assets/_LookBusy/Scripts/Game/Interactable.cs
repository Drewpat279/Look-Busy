using System.Collections.Generic;
using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// Something in the office you can look at and press E on (desk, water cooler, hiding spot...).
    /// These live in the scene, not as networked objects. Every machine builds the same scene from the
    /// same code, so we give each one a stable number (sorted by its path in the hierarchy) and send
    /// that number to the host. The host decides what happens.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        private static readonly List<Interactable> _all = new List<Interactable>();
        private static bool _sorted;

        /// <summary>Stable id, identical on every machine.</summary>
        public int Id { get; private set; } = -1;
        public virtual float MaxDistance => 2.4f;

        /// <summary>Text for the local player's prompt, or null if they can't use it right now.</summary>
        public abstract string GetPrompt(PlayerState local);

        /// <summary>Host only: the player asked to use this (already distance-checked).</summary>
        public abstract void ServerInteract(PlayerState who);

        protected virtual void Awake()
        {
            _all.Add(this);
            _sorted = false;
        }

        protected virtual void OnDestroy()
        {
            _all.Remove(this);
            _sorted = false;
        }

        public static Interactable Get(int id)
        {
            EnsureSorted();
            return id >= 0 && id < _all.Count ? _all[id] : null;
        }

        public static IReadOnlyList<Interactable> All
        {
            get { EnsureSorted(); return _all; }
        }

        private static void EnsureSorted()
        {
            if (_sorted) return;
            _all.RemoveAll(i => i == null);
            _all.Sort((a, b) => string.CompareOrdinal(Path(a.transform), Path(b.transform)));
            for (int i = 0; i < _all.Count; i++) _all[i].Id = i;
            _sorted = true;
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
