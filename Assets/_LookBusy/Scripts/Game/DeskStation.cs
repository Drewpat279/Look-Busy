using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// A cubicle desk. Employees sit here to stamp forms (work, safe) or play solitaire (slacking).
    /// Q is the "boss key": it flips between the two instantly, which is how you survive the
    /// half-second when the boss spots you.
    ///
    /// The monitor shows what the seated player is doing so the boss can actually see slacking:
    /// pale blue = forms, bright green with cards = solitaire.
    /// </summary>
    public sealed class DeskStation : Interactable
    {
        [SerializeField] private Transform _seat;
        [SerializeField] private Renderer _monitor;

        private static readonly Color Idle = new Color(0.35f, 0.75f, 0.95f);
        private static readonly Color Work = new Color(0.85f, 0.9f, 0.95f);
        private static readonly Color Solitaire = new Color(0.1f, 0.75f, 0.25f);
        private MaterialPropertyBlock _block;
        private Activity _shown = (Activity)255;

        public Transform Seat => _seat;

        public void Configure(Transform seat, Renderer monitor)
        {
            _seat = seat;
            _monitor = monitor;
        }

        public PlayerState Occupant
        {
            get
            {
                foreach (PlayerState p in PlayerState.All)
                    if (p != null && p.SeatId == Id) return p;
                return null;
            }
        }

        public override string GetPrompt(PlayerState local)
        {
            if (local == null || !local.CanUseDesks || local.SeatId >= 0) return null;
            return Occupant == null ? "E: Sit down" : null;
        }

        public override void ServerInteract(PlayerState who)
        {
            if (Occupant != null || !who.CanUseDesks) return;
            who.ServerSit(this);
        }

        private void Update()
        {
            PlayerState occ = Occupant;
            Activity a = occ != null ? occ.Activity : Activity.None;
            if (a == _shown || _monitor == null) return;
            _shown = a;
            if (_block == null) _block = new MaterialPropertyBlock();
            Color c = a == Activity.Solitaire ? Solitaire : a == Activity.Working ? Work : Idle;
            _monitor.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", c);
            _block.SetColor("_Color", c);
            _block.SetColor("_EmissionColor", c * 0.9f);
            _monitor.SetPropertyBlock(_block);
        }
    }
}
