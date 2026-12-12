using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LookBusy.Player;
using UnityEngine;

namespace LookBusy.Game
{
    /// <summary>One line of the end-of-round scoreboard. Sent to everyone when the round ends.</summary>
    public struct ScoreEntry
    {
        public string Name;
        public byte Role;
        public int RoundPoints;
        public int MatchPoints;
        public int Strikes;
        public bool Fired;
        public int Catches;
        public int Firings;
    }

    /// <summary>
    /// Runs the match on the host: boss rotation, the 8-minute workday, catching, firing and scoring.
    /// Spawned by the host when the server starts (it's a networked prefab, so phase and clock sync
    /// to everyone automatically).
    ///
    /// Match = one round per player, everyone is boss once, in a shuffled order.
    /// </summary>
    public sealed class RoundManager : NetworkBehaviour
    {
        public static RoundManager Instance { get; private set; }
        public static bool ServerIsPlaying => Instance != null && Instance.IsServerInitialized && Instance.Phase == RoundPhase.Playing;

        private readonly SyncVar<RoundPhase> _phase = new SyncVar<RoundPhase>(RoundPhase.Lobby);
        private readonly SyncVar<float> _elapsed = new SyncVar<float>(0f, new SyncTypeSettings(0.5f));
        private readonly SyncVar<int> _roundIndex = new SyncVar<int>(0);
        private readonly SyncVar<int> _roundCount = new SyncVar<int>(0);
        private readonly SyncVar<string> _bossName = new SyncVar<string>("");
        private readonly SyncVar<int> _formsStamped = new SyncVar<int>(0);

        public RoundPhase Phase => _phase.Value;
        public int RoundNumber => _roundIndex.Value + 1;
        public int RoundCount => _roundCount.Value;
        public string BossName => _bossName.Value;
        public int FormsStamped => _formsStamped.Value;

        /// <summary>Seconds into the current phase, smoothed between syncs on clients.</summary>
        public float Elapsed => _localElapsed;
        public float PhaseLength
        {
            get
            {
                GameConfig cfg = GameConfig.Instance;
                return _phase.Value == RoundPhase.Intro ? cfg.RoundIntroSeconds
                     : _phase.Value == RoundPhase.Playing ? cfg.RoundSeconds
                     : _phase.Value == RoundPhase.Scoreboard ? cfg.ScoreboardSeconds : 0f;
            }
        }
        public string OfficeClock => ScoreRules.FormatClock(ScoreRules.OfficeClockMinutes(
            _phase.Value == RoundPhase.Playing ? _localElapsed : 0f, GameConfig.Instance.RoundSeconds));

        /// <summary>Boss's view of everyone's strikes (client id -> strikes). Only filled on the boss's machine.</summary>
        public static readonly Dictionary<int, int> BossStrikeTable = new Dictionary<int, int>();
        /// <summary>Last scoreboard received.</summary>
        public static ScoreEntry[] LastScoreboard;
        public static bool LastScoreboardIsFinal;

        private float _localElapsed;
        private readonly List<int> _bossOrder = new List<int>();
        private float _workPointsCarry;

        private void Awake()
        {
            _elapsed.OnChange += (prev, next, asServer) => { if (!asServer) _localElapsed = next; };
            _phase.OnChange += (prev, next, asServer) => { if (!asServer) _localElapsed = 0f; };
        }

        public override void OnStartNetwork()
        {
            base.OnStartNetwork();
            Instance = this;
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (IsServerInitialized) ServerUpdate();
            else _localElapsed += Time.deltaTime;
        }

        // =====================================================================
        // Match flow (host)
        // =====================================================================

        public bool CanStartMatch => IsServerInitialized && _phase.Value == RoundPhase.Lobby
                                     && PlayerState.All.Count >= GameConfig.Instance.MinPlayersToStart;

        [Server]
        public void ServerStartMatch()
        {
            if (!CanStartMatch) return;
            _bossOrder.Clear();
            foreach (PlayerState p in PlayerState.All)
                if (p != null && p.Owner != null) _bossOrder.Add(p.ClientId);
            Shuffle(_bossOrder);
            foreach (PlayerState p in PlayerState.All) p.ServerResetForMatch();
            _roundCount.Value = _bossOrder.Count;
            _roundIndex.Value = 0;
            StartRound();
        }

        [Server]
        private void StartRound()
        {
            GameConfig cfg = GameConfig.Instance;
            PlayerState boss = PickBoss();
            if (boss == null) { EndMatch(); return; }

            _formsStamped.Value = 0;
            _workPointsCarry = 0f;
            _bossName.Value = boss.DisplayName;

            Transform[] spawns = OfficePoints.EmployeeSpawns();
            int s = 0;
            foreach (PlayerState p in PlayerState.All)
            {
                if (p == null) continue;
                bool isBoss = p == boss;
                p.ServerResetForRound(isBoss ? Role.Boss : Role.Employee);
                Transform at = isBoss ? OfficePoints.BossSpawn() : (spawns.Length > 0 ? spawns[s++ % spawns.Length] : null);
                if (at != null && p.Motor != null) p.Motor.TargetTeleport(p.Owner, at.position, at.eulerAngles.y);
            }
            SendBossStrikeTable();
            SetPhase(RoundPhase.Intro);
        }

        [Server]
        private void ServerUpdate()
        {
            GameConfig cfg = GameConfig.Instance;
            if (_phase.Value == RoundPhase.Lobby) return;

            _localElapsed += Time.deltaTime;
            // Sync the clock twice a second (clients interpolate in between).
            if (Mathf.Abs(_localElapsed - _elapsed.Value) >= 0.5f) _elapsed.Value = _localElapsed;

            switch (_phase.Value)
            {
                case RoundPhase.Intro:
                    if (_localElapsed >= cfg.RoundIntroSeconds) SetPhase(RoundPhase.Playing);
                    break;
                case RoundPhase.Playing:
                    foreach (PlayerState p in PlayerState.All) if (p != null) p.ServerTick(Time.deltaTime, cfg);
                    if (_localElapsed >= cfg.RoundSeconds || CountActiveEmployees() == 0 && HasEmployees()) EndRound();
                    break;
                case RoundPhase.Scoreboard:
                    if (_localElapsed >= cfg.ScoreboardSeconds)
                    {
                        _roundIndex.Value++;
                        if (_roundIndex.Value >= _bossOrder.Count) EndMatch();
                        else StartRound();
                    }
                    break;
            }
        }

        [Server]
        private void EndRound()
        {
            bool final = _roundIndex.Value + 1 >= _bossOrder.Count;
            ObserversScoreboard(BuildScoreboard(), final);
            SetPhase(RoundPhase.Scoreboard);
        }

        /// <summary>Host's "End match" button: back to the lobby right away.</summary>
        [Server]
        public void ServerAbortMatch()
        {
            if (_phase.Value != RoundPhase.Lobby) EndMatch();
        }

        [Server]
        private void EndMatch()
        {
            foreach (PlayerState p in PlayerState.All) if (p != null) p.ServerResetForRound(Role.Employee);
            _bossName.Value = "";
            SetPhase(RoundPhase.Lobby);
        }

        [Server]
        private void SetPhase(RoundPhase phase)
        {
            _phase.Value = phase;
            _localElapsed = 0f;
            _elapsed.Value = 0f;
        }

        [Server]
        public void ServerOnPlayerLeft(PlayerState p)
        {
            PlayerState.All.Remove(p);
            if (_phase.Value == RoundPhase.Lobby) return;
            // If the boss leaves, the round can't continue.
            if (p.IsBoss && _phase.Value != RoundPhase.Scoreboard) EndRound();
        }

        private PlayerState PickBoss()
        {
            while (_roundIndex.Value < _bossOrder.Count)
            {
                int id = _bossOrder[_roundIndex.Value];
                foreach (PlayerState p in PlayerState.All)
                    if (p != null && p.ClientId == id) return p;
                _roundIndex.Value++; // that player left; skip their turn
            }
            return null;
        }

        private int CountActiveEmployees()
        {
            int n = 0;
            foreach (PlayerState p in PlayerState.All) if (p != null && !p.IsBoss && !p.IsFired) n++;
            return n;
        }

        private bool HasEmployees()
        {
            int employees = 0;
            foreach (PlayerState p in PlayerState.All) if (p != null && !p.IsBoss) employees++;
            return employees > 0;
        }

        private int CountEmployees()
        {
            int n = 0;
            foreach (PlayerState p in PlayerState.All) if (p != null && !p.IsBoss) n++;
            return n;
        }

        private ScoreEntry[] BuildScoreboard()
        {
            List<ScoreEntry> list = new List<ScoreEntry>();
            foreach (PlayerState p in PlayerState.All)
            {
                if (p == null) continue;
                list.Add(new ScoreEntry
                {
                    Name = p.DisplayName,
                    Role = (byte)p.Role,
                    RoundPoints = Mathf.FloorToInt(p.RoundPoints),
                    MatchPoints = Mathf.FloorToInt(p.MatchPoints),
                    Strikes = p.Strikes,
                    Fired = p.IsFired,
                    Catches = p.CatchesMade,
                    Firings = p.FiringsMade,
                });
            }
            list.Sort((a, b) => b.MatchPoints.CompareTo(a.MatchPoints));
            return list.ToArray();
        }

        [ObserversRpc]
        private void ObserversScoreboard(ScoreEntry[] entries, bool final)
        {
            LastScoreboard = entries;
            LastScoreboardIsFinal = final;
        }

        // =====================================================================
        // Work output (host)
        // =====================================================================

        [Server]
        public void ServerAddWork(int forms)
        {
            _formsStamped.Value += forms;
            PlayerState boss = CurrentBoss();
            if (boss == null) return;
            GameConfig cfg = GameConfig.Instance;
            boss.AddPoints(forms * cfg.BossPointsPerFormStamped * ScoreRules.BossScale(CountEmployees(), cfg.ReferenceEmployees));
        }

        private PlayerState CurrentBoss()
        {
            foreach (PlayerState p in PlayerState.All) if (p != null && p.IsBoss) return p;
            return null;
        }

        // =====================================================================
        // Catching (host)
        // =====================================================================

        [Server]
        public void ServerTrySpot(PlayerState boss, PlayerState target)
        {
            GameConfig cfg = GameConfig.Instance;
            if (!ServerIsPlaying || !boss.IsBoss || target.IsBoss || target.IsFired || target.IsFireable) return;
            if (!target.Activity.IsSlacking() || target.InGrace || Time.time < target.CatchCooldownUntil) return;
            if (!BossSight.CanSee(boss.Motor, target.Motor, cfg, leniency: 1.15f)) return;
            StartCoroutine(GraceWindow(boss, target, cfg));
        }

        private IEnumerator GraceWindow(PlayerState boss, PlayerState target, GameConfig cfg)
        {
            target.InGrace = true;
            // Remote players get a little extra time to make up for their ping.
            bool remote = target.Owner != null && !target.Owner.IsLocalClient;
            float grace = cfg.GraceSeconds + (remote ? cfg.MaxLatencyGrace : 0f);
            if (target.Owner != null) target.TargetSpotted(target.Owner, grace);
            if (boss.Owner != null) TargetBossSpotted(boss.Owner, target, grace);

            yield return new WaitForSeconds(grace);
            target.InGrace = false;
            if (!ServerIsPlaying || target == null || boss == null) yield break;

            if (target.Activity.IsSlacking() && !target.IsFired)
            {
                // Caught!
                target.CatchCooldownUntil = Time.time + cfg.CatchCooldownSeconds;
                bool nowFireable = target.ServerTakeStrike(cfg);
                boss.ServerCreditCatch(cfg.BossPointsPerCatch * ScoreRules.BossScale(CountEmployees(), cfg.ReferenceEmployees));
                if (target.Owner != null) target.TargetCaught(target.Owner, target.Strikes, nowFireable);
                if (boss.Owner != null) TargetBossCaught(boss.Owner, target.DisplayName, target.Strikes);
                SendBossStrikeTable();
            }
            else
            {
                // Snapped back to work in time. Phew.
                if (target.Owner != null) target.TargetEscaped(target.Owner);
                if (boss.Owner != null) TargetBossMissed(boss.Owner, target.DisplayName);
            }
        }

        [TargetRpc]
        private void TargetBossSpotted(NetworkConnection conn, PlayerState target, float grace)
        {
            GameFeedback.OnBossSpotted(target, grace);
        }

        [TargetRpc]
        private void TargetBossCaught(NetworkConnection conn, string name, int strikes)
        {
            GameFeedback.OnBossCaught(name, strikes);
        }

        [TargetRpc]
        private void TargetBossMissed(NetworkConnection conn, string name)
        {
            GameFeedback.OnBossMissed(name);
        }

        /// <summary>The boss always knows everyone's strike count (nobody else does).</summary>
        [Server]
        private void SendBossStrikeTable()
        {
            PlayerState boss = CurrentBoss();
            if (boss == null || boss.Owner == null) return;
            List<int> ids = new List<int>();
            List<int> strikes = new List<int>();
            foreach (PlayerState p in PlayerState.All)
            {
                if (p == null || p.IsBoss) continue;
                ids.Add(p.ClientId);
                strikes.Add(p.IsFired ? -1 : p.Strikes);
            }
            TargetStrikeTable(boss.Owner, ids.ToArray(), strikes.ToArray());
        }

        [TargetRpc]
        private void TargetStrikeTable(NetworkConnection conn, int[] clientIds, int[] strikes)
        {
            BossStrikeTable.Clear();
            for (int i = 0; i < clientIds.Length && i < strikes.Length; i++) BossStrikeTable[clientIds[i]] = strikes[i];
        }

        // =====================================================================
        // Firing (host)
        // =====================================================================

        [Server]
        public void ServerTryFire(PlayerState boss, PlayerState target)
        {
            GameConfig cfg = GameConfig.Instance;
            if (!ServerIsPlaying || !boss.IsBoss || target.IsBoss || target.IsFired || !target.IsFireable) return;
            if (Vector3.Distance(boss.transform.position, target.transform.position) > cfg.FireRange + 1f) return;

            target.ServerSetFired();
            boss.ServerCreditFiring(cfg.BossPointsPerFiring * ScoreRules.BossScale(CountEmployees(), cfg.ReferenceEmployees));
            SendBossStrikeTable();
            ObserversFired(target, boss);
        }

        [ObserversRpc]
        private void ObserversFired(PlayerState target, PlayerState boss)
        {
            FiringSequence.Play(target, boss);
        }

        private static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    /// <summary>Finds the marker objects the office builder puts in the scene.</summary>
    public static class OfficePoints
    {
        public static Transform BossSpawn() => Find("BossSpawn");
        public static Transform FiredLaunchPoint() => Find("FiredLaunchPoint");
        public static Transform FiredLandingZone() => Find("FiredLandingZone");

        public static Transform[] EmployeeSpawns()
        {
            Transform group = Find("SpawnPoints");
            if (group == null) return new Transform[0];
            Transform[] result = new Transform[group.childCount];
            for (int i = 0; i < result.Length; i++) result[i] = group.GetChild(i);
            return result;
        }

        private static Transform Find(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }
    }
}
