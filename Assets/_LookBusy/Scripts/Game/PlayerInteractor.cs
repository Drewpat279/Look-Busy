using System.Collections.Generic;
using FishNet.Object;
using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// The local player's hands and eyes: looking at things and pressing E, the desk controls
    /// (Q boss key, stamping forms), and for the boss, spotting slackers and firing.
    /// Only runs on the machine that owns this player. The host re-checks every request.
    /// </summary>
    public sealed class PlayerInteractor : NetworkBehaviour
    {
        [SerializeField] private float _reach = 2.6f;

        /// <summary>What to show in the middle of the screen (empty = nothing).</summary>
        public static string Prompt = "";
        /// <summary>0..1 progress of the boss's "hold E to fire".</summary>
        public static float FireHold;
        /// <summary>Work minigame state for the HUD.</summary>
        public static float StampMarker, StampZoneCenter, StampZoneWidth;
        public static int FormsThisRound;
        public static float StampFlashUntil, SmudgeUntil;

        private PlayerState _state;
        private PlayerMotor _motor;
        private float _nextSpotScan;
        private readonly Dictionary<PlayerState, float> _lastReported = new Dictionary<PlayerState, float>();
        private float _stampLockout;
        private float _markerTime;
        private PlayerState _fireTarget;

        private void Awake()
        {
            _state = GetComponent<PlayerState>();
            _motor = GetComponent<PlayerMotor>();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner) NewForm();
        }

        private void Update()
        {
            if (!IsOwner || _state == null) return;
            Prompt = "";
            RoundManager rm = RoundManager.Instance;
            bool playing = rm != null && rm.Phase == RoundPhase.Playing;
            if (rm != null && rm.Phase == RoundPhase.Intro) FormsThisRound = 0;

            if (_state.IsBoss)
            {
                _motor.FovOffset = Time.unscaledTime < GameFeedback.BossZoomUntil ? -20f : 0f;
                if (playing)
                {
                    ScanForSlackers();
                    UpdateFiring();
                }
                return;
            }
            _motor.FovOffset = 0f;
            FireHold = 0f;
            if (!playing || _state.IsFired) return;

            if (_state.SeatId >= 0) UpdateSeated();
            else UpdateLookAt();
        }

        // ---------------------------------------------------------------- employees

        private void UpdateLookAt()
        {
            Camera cam = _motor.Camera;
            if (cam == null) return;
            if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, _reach, ~0, QueryTriggerInteraction.Collide)) return;
            Interactable it = hit.collider.GetComponentInParent<Interactable>();
            if (it == null) return;
            string prompt = it.GetPrompt(_state);
            if (string.IsNullOrEmpty(prompt)) return;
            Prompt = prompt;
            if (PlayerInputReader.InteractPressed) _state.RequestInteract(it);
        }

        private void UpdateSeated()
        {
            bool working = _state.Activity == Activity.Working;
            bool fireable = _state.IsFireable;
            Prompt = fireable
                ? "LMB: stamp   E: stand up   (Fireable: no slacking!)"
                : working ? "LMB: stamp form   Q: solitaire   E: stand up" : "Q: BOSS KEY (back to work!)   E: stand up";

            if (PlayerInputReader.Pressed(KeyCode.Q) && !fireable)
                _state.ServerSetDeskActivity(working ? Activity.Solitaire : Activity.Working);
            if (PlayerInputReader.InteractPressed)
            {
                _state.ServerStandUp();
                return;
            }
            if (working) UpdateStamping();
        }

        /// <summary>
        /// Stamping forms: a marker sweeps back and forth; click while it's inside the green zone.
        /// Boring on purpose. It's cover, and it feeds the boss's work-output points.
        /// </summary>
        private void UpdateStamping()
        {
            GameConfig cfg = GameConfig.Instance;
            _markerTime += Time.deltaTime * cfg.StampMarkerSpeed;
            StampMarker = Mathf.PingPong(_markerTime, 1f);
            StampZoneWidth = cfg.StampZoneWidth;

            if (Time.time < _stampLockout || !PlayerInputReader.MousePressed(0)) return;
            if (Mathf.Abs(StampMarker - StampZoneCenter) <= StampZoneWidth * 0.5f)
            {
                FormsThisRound++;
                StampFlashUntil = Time.unscaledTime + 0.25f;
                ProceduralAudio.PlayUi(ProceduralAudio.Stamp, 0.8f);
                _state.ServerStampedForm();
                NewForm();
                _stampLockout = Time.time + 0.4f;
            }
            else
            {
                SmudgeUntil = Time.unscaledTime + 0.4f;
                _stampLockout = Time.time + 0.6f; // smudged it, grab a new pen
            }
        }

        private void NewForm()
        {
            StampZoneCenter = Random.Range(0.15f, 0.85f);
        }

        // ---------------------------------------------------------------- boss

        private void ScanForSlackers()
        {
            if (Time.time < _nextSpotScan) return;
            _nextSpotScan = Time.time + 0.1f;
            GameConfig cfg = GameConfig.Instance;
            foreach (PlayerState p in PlayerState.All)
            {
                if (p == null || p == _state || p.IsBoss || p.IsFired || !p.Activity.IsSlacking()) continue;
                if (_lastReported.TryGetValue(p, out float last) && Time.time - last < 0.5f) continue;
                if (!BossSight.CanSee(_motor, p.Motor, cfg)) continue;
                _lastReported[p] = Time.time;
                _state.ServerReportSpotted(p);
            }
        }

        private void UpdateFiring()
        {
            GameConfig cfg = GameConfig.Instance;
            PlayerState target = LookedAtFireable(cfg);
            if (target == null || target != _fireTarget)
            {
                _fireTarget = target;
                FireHold = 0f;
            }
            if (target == null) return;

            Prompt = $"Hold E: FIRE {target.DisplayName}";
            if (PlayerInputReader.Held(KeyCode.E))
            {
                FireHold += Time.deltaTime / Mathf.Max(0.05f, cfg.FireHoldSeconds);
                if (FireHold >= 1f)
                {
                    _state.ServerRequestFire(target);
                    FireHold = 0f;
                    _fireTarget = null;
                }
            }
            else FireHold = Mathf.Max(0f, FireHold - Time.deltaTime * 2f);
        }

        private PlayerState LookedAtFireable(GameConfig cfg)
        {
            Camera cam = _motor.Camera;
            if (cam == null) return null;
            RaycastHit[] hits = Physics.RaycastAll(cam.transform.position, cam.transform.forward, cfg.FireRange, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                PlayerState p = h.collider.GetComponentInParent<PlayerState>();
                if (p == null) return null; // a wall is in the way
                if (p.IsBoss || p.IsFired) return null;
                return RoundManager.BossStrikeTable.TryGetValue(p.ClientId, out int strikes)
                       && strikes >= cfg.StrikesToFireable ? p : null;
            }
            return null;
        }
    }
}
