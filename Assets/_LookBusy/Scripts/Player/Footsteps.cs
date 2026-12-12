using UnityEngine;

namespace LookBusy.Player
{
    /// <summary>
    /// Footstep sounds for every player, on every machine. Nothing extra is sent over the network:
    /// each machine measures how fast the (already synced) player is moving and how low their head
    /// is, then picks a step sound and loudness.
    ///
    /// The boss's footsteps are the main way employees track the boss (design doc: "employees should
    /// be able to hear the boss coming"):
    ///   creeping / crouched -> almost silent
    ///   walking             -> dress-shoe clicks you can hear down the hall
    ///   running             -> loud, carries across the office
    /// Employees wear quiet sneakers.
    ///
    /// Sounds are generated in code for now (placeholders). Assign real clips later.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class Footsteps : MonoBehaviour
    {
        private enum Gait { Quiet, Walk, Run }

        [Tooltip("Scales every footstep. Kept low while the sounds are placeholders.")]
        [Range(0f, 1f)] [SerializeField] private float _masterVolume = 0.35f;

        [Header("Speed bands (m/s)")]
        [Tooltip("Below this horizontal speed counts as creeping/crouching (quiet).")]
        [SerializeField] private float _quietBelow = 3.3f;
        [Tooltip("Above this counts as running (loud).")]
        [SerializeField] private float _runAbove = 5.5f;

        [Header("Stride (meters per step)")]
        [SerializeField] private float _quietStride = 0.9f;
        [SerializeField] private float _walkStride = 1.5f;
        [SerializeField] private float _runStride = 2.1f;

        [Header("Boss loudness (volume, hearing range m)")]
        [SerializeField] private Vector2 _bossQuiet = new Vector2(0.05f, 4f);
        [SerializeField] private Vector2 _bossWalk = new Vector2(0.6f, 20f);
        [SerializeField] private Vector2 _bossRun = new Vector2(1.0f, 34f);

        [Header("Employee loudness (volume, hearing range m)")]
        [SerializeField] private Vector2 _employeeQuiet = new Vector2(0.03f, 3f);
        [SerializeField] private Vector2 _employeeWalk = new Vector2(0.2f, 8f);
        [SerializeField] private Vector2 _employeeRun = new Vector2(0.45f, 15f);

        private PlayerMotor _motor;
        private AudioSource _source;
        private Vector3 _lastPos;
        private float _distanceSinceStep;
        private bool _leftFoot;
        private static AudioClip _shoeClick, _sneakerThud;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 1.5f;
            _source.dopplerLevel = 0f;
            _lastPos = transform.position;
        }

        private void Update()
        {
            Vector3 pos = transform.position;
            Vector3 delta = pos - _lastPos;
            _lastPos = pos;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);

            // Ignore teleports and big vertical motion (jumping, falling).
            float vertical = Mathf.Abs(delta.y) / dt;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            if (speed > 15f || vertical > 1.5f || speed < 0.5f) return;

            Gait gait = _motor.CrouchAmount > 0.5f || speed < _quietBelow ? Gait.Quiet
                      : speed > _runAbove ? Gait.Run : Gait.Walk;
            float stride = gait == Gait.Quiet ? _quietStride : gait == Gait.Run ? _runStride : _walkStride;

            _distanceSinceStep += delta.magnitude;
            if (_distanceSinceStep < stride) return;
            _distanceSinceStep = 0f;
            Step(gait);
        }

        private void Step(Gait gait)
        {
            bool boss = _motor.IsBoss;
            Vector2 profile = boss
                ? (gait == Gait.Quiet ? _bossQuiet : gait == Gait.Run ? _bossRun : _bossWalk)
                : (gait == Gait.Quiet ? _employeeQuiet : gait == Gait.Run ? _employeeRun : _employeeWalk);
            if (profile.x <= 0.001f) return;

            _source.maxDistance = profile.y;
            _leftFoot = !_leftFoot;
            _source.pitch = (boss ? 1f : 0.9f) * (_leftFoot ? 1f : 1.06f) * Random.Range(0.96f, 1.04f);
            _source.PlayOneShot(boss ? ShoeClick : SneakerThud, profile.x * _masterVolume);
        }

        /// <summary>Hard dress-shoe heel click: a sharp tick plus a short low knock.</summary>
        private static AudioClip ShoeClick
        {
            get
            {
                if (_shoeClick != null) return _shoeClick;
                const int rate = 44100;
                int n = (int)(rate * 0.12f);
                float[] d = new float[n];
                System.Random rng = new System.Random(7);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float tick = (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 180f);
                    float knock = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t * 45f);
                    d[i] = Mathf.Clamp(tick * 0.7f + knock * 0.6f, -1f, 1f);
                }
                _shoeClick = AudioClip.Create("boss-step", n, 1, rate, false);
                _shoeClick.SetData(d, 0);
                return _shoeClick;
            }
        }

        /// <summary>Soft rubber-sole thud.</summary>
        private static AudioClip SneakerThud
        {
            get
            {
                if (_sneakerThud != null) return _sneakerThud;
                const int rate = 44100;
                int n = (int)(rate * 0.1f);
                float[] d = new float[n];
                System.Random rng = new System.Random(11);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    lp += ((float)(rng.NextDouble() * 2 - 1) - lp) * 0.08f; // heavily muffled noise
                    float thump = Mathf.Sin(2f * Mathf.PI * 90f * t);
                    d[i] = (lp * 2.5f + thump * 0.5f) * Mathf.Exp(-t * 40f);
                }
                _sneakerThud = AudioClip.Create("employee-step", n, 1, rate, false);
                _sneakerThud.SetData(d, 0);
                return _sneakerThud;
            }
        }
    }
}
