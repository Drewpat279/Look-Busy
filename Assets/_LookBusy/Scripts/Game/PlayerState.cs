using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>
    /// One player's game state. The host owns all of it (host-authoritative rules); clients ask
    /// through ServerRpcs and the host decides.
    ///
    /// Who can see what:
    ///  - Role, activity, seat, fired: everyone (the boss needs to see what you're doing).
    ///  - Strikes and score: only YOU (ReadPermission.OwnerOnly). That keeps "Fireable" secret.
    ///    The boss gets everyone's strike counts separately (RoundManager sends them).
    /// </summary>
    public sealed class PlayerState : NetworkBehaviour
    {
        public static readonly List<PlayerState> All = new List<PlayerState>();
        public static PlayerState Local { get; private set; }

        private readonly SyncVar<Role> _role = new SyncVar<Role>(Role.Employee);
        private readonly SyncVar<Activity> _activity = new SyncVar<Activity>(Activity.None);
        private readonly SyncVar<int> _seatId = new SyncVar<int>(-1);
        private readonly SyncVar<bool> _fired = new SyncVar<bool>(false);
        private readonly SyncVar<int> _strikes = new SyncVar<int>(0, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
        private readonly SyncVar<int> _score = new SyncVar<int>(0, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _combo = new SyncVar<float>(1f, new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.OwnerOnly));

        public Role Role => _role.Value;
        public bool IsBoss => _role.Value == Role.Boss;
        public Activity Activity => _activity.Value;
        public int SeatId => _seatId.Value;
        public bool IsFired => _fired.Value;
        /// <summary>Owner (and host) only. Other clients always see 0.</summary>
        public int Strikes => _strikes.Value;
        /// <summary>Owner (and host) only: match total.</summary>
        public int Score => _score.Value;
        public float Combo => _combo.Value;
        public bool IsFireable => _strikes.Value >= GameConfig.Instance.StrikesToFireable && !_fired.Value;
        public bool CanUseDesks => !IsBoss && !IsFired;

        public PlayerMotor Motor { get; private set; }
        public PlayerIdentity Identity { get; private set; }
        public string DisplayName => Identity != null ? Identity.DisplayName : name;
        public int ClientId => Owner != null ? Owner.ClientId : -1;

        // ---- host-only bookkeeping ----
        public float RoundPoints { get; private set; }
        public float MatchPoints { get; private set; }
        public int CaughtCount { get; private set; }
        public int CatchesMade { get; private set; }
        public int FiringsMade { get; private set; }
        private int _chain;
        private float _tier1Run;
        private float _fireableEarned;
        private float _lastStamp;
        internal float CatchCooldownUntil;
        internal bool InGrace;

        private void Awake()
        {
            Motor = GetComponent<PlayerMotor>();
            Identity = GetComponent<PlayerIdentity>();
            _seatId.OnChange += OnSeatChanged;
            _strikes.OnChange += OnStrikesChanged;
            _fired.OnChange += OnFiredChanged;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (!All.Contains(this)) All.Add(this);
            if (IsOwner) Local = this;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            All.Remove(this);
            if (Local == this) Local = null;
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (!All.Contains(this)) All.Add(this);
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (RoundManager.Instance != null) RoundManager.Instance.ServerOnPlayerLeft(this);
        }

        // =====================================================================
        // Client -> host requests
        // =====================================================================

        /// <summary>Local player pressed E on an interactable.</summary>
        public void RequestInteract(Interactable target)
        {
            if (target != null) ServerInteract(target.Id);
        }

        [ServerRpc]
        private void ServerInteract(int interactableId)
        {
            Interactable it = Interactable.Get(interactableId);
            if (it == null || !RoundManager.ServerIsPlaying) return;
            if (Vector3.Distance(transform.position, it.transform.position) > it.MaxDistance + 2.5f) return;
            it.ServerInteract(this);
        }

        /// <summary>The boss key: flip between working and solitaire (or pick one).</summary>
        [ServerRpc]
        public void ServerSetDeskActivity(Activity wanted)
        {
            if (_seatId.Value < 0 || !CanUseDesks) return;
            if (wanted != Activity.Working && wanted != Activity.Solitaire) return;
            if (wanted.IsSlacking() && IsFireable) wanted = Activity.Working; // Fireable can't slack
            SetActivity(wanted);
        }

        [ServerRpc]
        public void ServerStandUp()
        {
            ServerClearSeat();
        }

        /// <summary>Stamped a form in the work minigame.</summary>
        [ServerRpc]
        public void ServerStampedForm()
        {
            if (_activity.Value != Activity.Working || !RoundManager.ServerIsPlaying) return;
            if (Time.time - _lastStamp < 0.35f) return; // too fast to be real
            _lastStamp = Time.time;
            RoundManager.Instance.ServerAddWork(1);
        }

        /// <summary>Boss's machine saw someone slacking.</summary>
        [ServerRpc]
        public void ServerReportSpotted(PlayerState target)
        {
            if (!IsBoss || target == null || RoundManager.Instance == null) return;
            RoundManager.Instance.ServerTrySpot(this, target);
        }

        /// <summary>Boss finished holding E on a Fireable employee.</summary>
        [ServerRpc]
        public void ServerRequestFire(PlayerState target)
        {
            if (!IsBoss || target == null || RoundManager.Instance == null) return;
            RoundManager.Instance.ServerTryFire(this, target);
        }

        // =====================================================================
        // Host-side rules
        // =====================================================================

        [Server]
        public void ServerResetForRound(Role role)
        {
            ServerClearSeat();
            _role.Value = role;
            if (Motor != null) Motor.SetBoss(role == Role.Boss);
            _fired.Value = false;
            _strikes.Value = 0;
            _combo.Value = 1f;
            _chain = 0;
            _tier1Run = 0f;
            _fireableEarned = 0f;
            RoundPoints = 0f;
            CaughtCount = 0;
            CatchesMade = 0;
            FiringsMade = 0;
            CatchCooldownUntil = 0f;
            InGrace = false;
        }

        [Server]
        public void ServerResetForMatch()
        {
            MatchPoints = 0f;
            _score.Value = 0;
        }

        [Server]
        public void ServerSit(DeskStation desk)
        {
            _seatId.Value = desk.Id;
            SetActivity(Activity.Working);
        }

        [Server]
        public void ServerClearSeat()
        {
            _seatId.Value = -1;
            if (_activity.Value == Activity.Working || _activity.Value == Activity.Solitaire) SetActivity(Activity.None);
        }

        [Server]
        private void SetActivity(Activity a)
        {
            if (_activity.Value == a) return;
            // Leaving a slack early breaks the current Tier 1 run (but not the combo).
            if (!a.IsSlacking()) _tier1Run = 0f;
            _activity.Value = a;
        }

        /// <summary>Host tick while a round is playing.</summary>
        [Server]
        public void ServerTick(float dt, GameConfig cfg)
        {
            if (IsBoss || _fired.Value) return;

            if (IsFireable)
            {
                float add = ScoreRules.FireableTick(_fireableEarned, cfg.FireablePointsPerSecond, dt, cfg.FireablePointsCap);
                _fireableEarned += add;
                AddPoints(add);
                return;
            }

            if (_activity.Value == Activity.Solitaire)
            {
                AddPoints(cfg.Tier1PointsPerSecond * _combo.Value * dt);
                _tier1Run += dt;
                if (_tier1Run >= cfg.Tier1SecondsPerChain)
                {
                    _tier1Run -= cfg.Tier1SecondsPerChain;
                    CompleteSlack(cfg);
                }
            }
        }

        /// <summary>A slacktivity was completed: bump the combo.</summary>
        [Server]
        public void CompleteSlack(GameConfig cfg)
        {
            _chain++;
            _combo.Value = ScoreRules.ComboMultiplier(_chain, cfg.ComboStep, cfg.ComboMax);
        }

        /// <summary>Tier 2/3 completion payout, multiplied by the combo (part B uses this).</summary>
        [Server]
        public void ServerAwardSlack(int basePoints, GameConfig cfg)
        {
            AddPoints(basePoints * _combo.Value);
            CompleteSlack(cfg);
        }

        [Server]
        public void AddPoints(float points)
        {
            if (points <= 0f) return;
            RoundPoints += points;
            MatchPoints += points;
            int rounded = Mathf.FloorToInt(MatchPoints);
            if (rounded != _score.Value) _score.Value = rounded;
        }

        /// <summary>Caught slacking: strike, combo reset. Returns true if this made them Fireable.</summary>
        [Server]
        public bool ServerTakeStrike(GameConfig cfg)
        {
            CaughtCount++;
            _strikes.Value = Mathf.Min(_strikes.Value + 1, cfg.StrikesToFireable);
            _chain = 0;
            _tier1Run = 0f;
            _combo.Value = 1f;
            bool fireable = _strikes.Value >= cfg.StrikesToFireable;
            if (fireable && _activity.Value.IsSlacking()) SetActivity(_seatId.Value >= 0 ? Activity.Working : Activity.None);
            return fireable;
        }

        [Server]
        public void ServerCreditCatch(float points)
        {
            CatchesMade++;
            AddPoints(points);
        }

        [Server]
        public void ServerCreditFiring(float points)
        {
            FiringsMade++;
            AddPoints(points);
        }

        [Server]
        public void ServerSetFired()
        {
            ServerClearSeat();
            SetActivity(Activity.None);
            _fired.Value = true;
        }

        // =====================================================================
        // Local reactions to synced changes
        // =====================================================================

        private void OnSeatChanged(int prev, int next, bool asServer)
        {
            if (asServer || !IsOwner || Motor == null) return;
            if (next >= 0)
            {
                DeskStation desk = Interactable.Get(next) as DeskStation;
                if (desk != null && desk.Seat != null) Motor.SitAt(desk.Seat);
            }
            else
            {
                DeskStation old = Interactable.Get(prev) as DeskStation;
                Motor.StandUp(old != null ? old.Seat : null);
            }
        }

        private void OnStrikesChanged(int prev, int next, bool asServer)
        {
            if (asServer || !IsOwner) return;
            if (Motor != null) Motor.FireableUnlock = IsFireable;
        }

        private void OnFiredChanged(bool prev, bool next, bool asServer)
        {
            if (asServer || !IsOwner || Motor == null) return;
            Motor.FireableUnlock = !next && IsFireable;
        }

        // =====================================================================
        // Host -> specific client messages
        // =====================================================================

        [TargetRpc]
        public void TargetSpotted(NetworkConnection conn, float graceSeconds)
        {
            GameFeedback.OnLocalSpotted(graceSeconds);
        }

        [TargetRpc]
        public void TargetCaught(NetworkConnection conn, int strikes, bool fireable)
        {
            GameFeedback.OnLocalCaught(strikes, fireable);
        }

        [TargetRpc]
        public void TargetEscaped(NetworkConnection conn)
        {
            GameFeedback.OnLocalEscaped();
        }
    }
}
