using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

namespace LookBusy.Player
{
    /// <summary>
    /// First-person movement. Each player moves their own character locally and the
    /// NetworkTransform (client authoritative) sends the result to everyone else.
    /// That's "owner-driven movement" from the tech-stack decision: zero input lag for you,
    /// and the host never has to simulate your legs. Cheating isn't a concern among friends.
    ///
    /// Yaw (turning left/right) rotates the whole body. Pitch (looking up/down) rotates the
    /// Head child only. The Head has its own NetworkTransform (rotation + height) so the host knows
    /// where the boss is looking (sight-based catching) and everyone sees when you crouch.
    ///
    /// Crouch: hold Left Ctrl or tap C. The owner lowers the head; every machine (owner and remote)
    /// then derives body and collider height from the head height, so crouch needs no extra RPCs.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform _head;
        [SerializeField] private Camera _camera;

        [Header("Movement")]
        [SerializeField] private float _walkSpeed = 4.2f;
        [SerializeField] private float _sprintSpeed = 6.8f;
        [SerializeField] private float _acceleration = 40f;
        [Tooltip("How fast you can steer in the air. Low = jumps keep their momentum.")]
        [SerializeField] private float _airAcceleration = 8f;
        [SerializeField] private float _jumpHeight = 1.0f;
        [SerializeField] private float _gravity = -20f;

        [Header("Stamina")]
        [Tooltip("Seconds of sprinting from full for employees.")]
        [SerializeField] private float _employeeStamina = 8f;
        [Tooltip("Seconds of sprinting from full for the boss (longer than employees).")]
        [SerializeField] private float _bossStamina = 12f;
        [Tooltip("Boss sprint speed multiplier (slightly faster than employees).")]
        [SerializeField] private float _bossSprintBonus = 1.08f;
        [Tooltip("Boss walk speed multiplier (slightly faster than employees).")]
        [SerializeField] private float _bossWalkBonus = 1.06f;
        [SerializeField] private float _staminaRegenPerSecond = 0.8f;
        [Tooltip("Seconds after you stop spending stamina before it starts coming back.")]
        [SerializeField] private float _staminaRegenDelay = 1.0f;
        [Tooltip("Once you run dry, you can't sprint again until stamina refills to this fraction.")]
        [SerializeField] private float _exhaustedRecoverFraction = 0.35f;
        [Tooltip("Walking speed while exhausted (huffing and puffing).")]
        [SerializeField] private float _tiredWalkSpeed = 3.2f;
        [SerializeField] private float _jumpStaminaCost = 0.25f;
        [SerializeField] private float _slideStaminaCost = 1.0f;
        [SerializeField] private float _rollStaminaCost = 0.75f;

        [Header("Boss creep (hold Alt)")]
        [Tooltip("Boss-only slow, near-silent walk. Great for sneaking, bad for covering ground.")]
        [SerializeField] private float _bossCreepSpeed = 2.6f;

        [Header("Crouch")]
        [SerializeField] private Transform _body;
        [SerializeField] private float _standHeight = 1.8f;
        [SerializeField] private float _crouchHeight = 1.1f;
        [SerializeField] private float _standEyeHeight = 1.6f;
        [SerializeField] private float _crouchEyeHeight = 0.95f;
        [SerializeField] private float _crouchSpeed = 2.2f;
        [SerializeField] private float _crouchTransitionSpeed = 8f;
        [Tooltip("How quickly crouching bleeds off run speed. Low = a short slide, so run + crouch-jump keeps momentum.")]
        [SerializeField] private float _crouchSlowdown = 6f;

        [Header("Slide (crouch while running)")]
        [SerializeField] private float _slideMinSpeed = 5.2f;
        [Tooltip("Speed multiplier applied at the start of a slide.")]
        [SerializeField] private float _slideBoost = 1.15f;
        [SerializeField] private float _slideMaxSpeed = 9f;
        [Tooltip("How fast a slide loses speed (m/s per second).")]
        [SerializeField] private float _slideFriction = 5f;
        [SerializeField] private float _slideMaxDuration = 1.0f;
        [SerializeField] private float _slideCooldown = 0.5f;
        [SerializeField] private float _slideEyeHeight = 0.75f;
        [SerializeField] private float _slideCameraRoll = 7f;
        [SerializeField] private float _slideFovKick = 8f;

        [Header("Roll (run, jump, crouch in the air)")]
        [SerializeField] private float _rollMinSpeed = 4.5f;
        [SerializeField] private float _rollDuration = 0.4f;
        [SerializeField] private float _rollEyeHeight = 0.95f; // keep at crouch height so remotes don't read it as a slide

        [Header("Look")]
        [SerializeField] private float _mouseSensitivity = 2.0f;
        [SerializeField] private float _minPitch = -85f;
        [SerializeField] private float _maxPitch = 85f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _pitch;
        private bool _crouchToggled;
        private float _eyeHeight;
        private bool _wasCrouching;
        private float _slideTimer;
        private float _slideCooldownTimer;
        private float _roll;
        private float _baseFov;
        private AudioSource _sfx;
        private bool _slideSoundPlayed;
        private static AudioClip _slideClip;
        private bool _rollQueued;
        private float _rollTimer;
        private float _remoteRollTimer;
        private bool _wasGrounded = true;
        private float _stamina = -1f;
        private float _regenWait;

        /// <summary>External speed multiplier (e.g. boss coffee later). 1 = normal.</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>Set false to freeze movement (minigames, sitting at a desk, ragdoll).</summary>
        public bool MovementEnabled { get; set; } = true;
        public Transform Head => _head;
        public Camera Camera => _camera;
        public float Pitch => _pitch;
        /// <summary>True while this player wants to crouch (owner only).</summary>
        public bool IsCrouching { get; private set; }
        /// <summary>0 = standing, 1 = fully crouched. Valid on every machine.</summary>
        public float CrouchAmount { get; private set; }
        /// <summary>True during a slide (owner only).</summary>
        public bool IsSliding => _slideTimer > 0f;
        /// <summary>0..1 how far into the slide pose. Valid on every machine (read from head height).</summary>
        public float SlideAmount { get; private set; }
        /// <summary>
        /// Slide and landing roll are parkour moves only Fireable employees get (they turn into
        /// parkour stars while running from the boss). Milestone 1's strike system sets this.
        /// Until then, F1 toggles it for testing.
        /// </summary>
        public bool ParkourUnlocked => FireableUnlock || _devParkour;
        /// <summary>Set by PlayerState when this player becomes Fireable (owner only).</summary>
        public bool FireableUnlock { get; set; }
        private bool _devParkour;
        /// <summary>Extra field-of-view offset (negative = zoom in). Used for the boss's "spotted!" zoom.</summary>
        public float FovOffset { get; set; }
        /// <summary>Sitting at a desk (owner drives it; others see the lowered head).</summary>
        public bool IsSeated { get; private set; }
        [SerializeField] private float _seatedEyeHeight = 1.15f;
        /// <summary>Employees can't sprint at all until they're Fireable. The boss can always sprint (stamina permitting).</summary>
        public bool CanSprint => IsBoss || ParkourUnlocked;
        /// <summary>Boss is holding the creep key (owner only).</summary>
        public bool IsCreeping { get; private set; }
        /// <summary>The boss sprints a bit faster and longer. Set by the role system (F2 toggles it for testing).</summary>
        public bool IsBoss => _isBoss.Value;
        private readonly SyncVar<bool> _isBoss = new SyncVar<bool>(false);

        /// <summary>Server only. The round system calls this when roles are assigned.</summary>
        [Server]
        public void SetBoss(bool isBoss) => _isBoss.Value = isBoss;

        [ServerRpc]
        private void ServerDevToggleBoss() => _isBoss.Value = !_isBoss.Value;
        public float MaxStamina => IsBoss ? _bossStamina : _employeeStamina;
        /// <summary>0..1 for the HUD bar (owner only).</summary>
        public float Stamina01 => MaxStamina > 0f ? Mathf.Clamp01(_stamina / MaxStamina) : 1f;
        /// <summary>Ran out of stamina and still recovering: no sprinting, slower walk.</summary>
        public bool IsExhausted { get; private set; }
        public bool IsSprinting { get; private set; }

        /// <summary>True during a landing roll (owner only).</summary>
        public bool IsRolling => _rollTimer > 0f;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _eyeHeight = _standEyeHeight;
            if (_camera != null) _baseFov = _camera.fieldOfView;
            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.spatialBlend = 1f;
            _sfx.rolloffMode = AudioRolloffMode.Linear;
            _sfx.minDistance = 2f;
            _sfx.maxDistance = 20f;
            // Cameras start off; only the local owner's camera turns on.
            if (_camera != null)
            {
                _camera.enabled = false;
                AudioListener listener = _camera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            bool mine = IsOwner;
            if (_camera != null)
            {
                _camera.enabled = mine;
                AudioListener listener = _camera.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = mine;
            }
            if (mine)
            {
                PlayerInputReader.SetCursorLocked(true);
                // Hide our own body from our camera so it doesn't block the view.
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                    if (r.gameObject.layer == 0 && r.GetComponent<TextMesh>() == null)
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }

        private void Update()
        {
            if (!IsOwner) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (PlayerInputReader.Pressed(KeyCode.F1))
            {
                _devParkour = !_devParkour;
                Debug.Log("[LookBusy] Parkour (slide/roll) " + (ParkourUnlocked ? "ON" : "OFF") + " - dev toggle");
            }
            if (PlayerInputReader.Pressed(KeyCode.F2))
            {
                ServerDevToggleBoss();
                Debug.Log("[LookBusy] Boss role toggled (dev). Boss gets sprint, creep (Alt) and loud dress-shoe footsteps.");
            }
#endif
            Look();
            UpdateCrouch();
            Move();
        }

        private void UpdateCrouch()
        {
            if (PlayerInputReader.CrouchTogglePressed) _crouchToggled = !_crouchToggled;
            bool want = MovementEnabled && !IsSeated && (_crouchToggled || PlayerInputReader.CrouchHeld);
            // Don't stand up into a ceiling or a desk.
            if (!want && IsCrouching && !HasHeadroom()) want = true;
            IsCrouching = want;

            // Slide: start crouching while running fast on the ground.
            _slideCooldownTimer -= Time.deltaTime;
            bool crouchStarted = IsCrouching && !_wasCrouching;
            _wasCrouching = IsCrouching;
            // Crouch in the middle of a running jump -> roll when you land.
            if (ParkourUnlocked && crouchStarted && !_controller.isGrounded && _horizontalVelocity.magnitude >= _rollMinSpeed
                && _stamina >= _rollStaminaCost)
                _rollQueued = true;
            if (ParkourUnlocked && crouchStarted && !IsSliding && !IsRolling && _slideCooldownTimer <= 0f && _controller.isGrounded
                && _horizontalVelocity.magnitude >= _slideMinSpeed && TrySpendStamina(_slideStaminaCost))
            {
                float boosted = Mathf.Min(_horizontalVelocity.magnitude * _slideBoost, _slideMaxSpeed);
                _horizontalVelocity = _horizontalVelocity.normalized * boosted;
                _slideTimer = _slideMaxDuration;
            }
            if (IsSliding)
            {
                _slideTimer -= Time.deltaTime;
                bool tooSlow = _horizontalVelocity.magnitude < _crouchSpeed + 0.3f;
                if (!IsCrouching || tooSlow || _slideTimer <= 0f) EndSlide();
            }

            if (IsRolling) _rollTimer -= Time.deltaTime;
            float target = IsSeated ? _seatedEyeHeight : IsRolling ? _rollEyeHeight : IsSliding ? _slideEyeHeight : IsCrouching ? _crouchEyeHeight : _standEyeHeight;
            _eyeHeight = Mathf.MoveTowards(_eyeHeight, target, _crouchTransitionSpeed * Time.deltaTime);
            if (_head != null)
            {
                Vector3 lp = _head.localPosition;
                lp.y = _eyeHeight;
                _head.localPosition = lp;
            }
        }

        private void EndSlide()
        {
            if (_slideTimer <= 0f && _slideCooldownTimer > 0f) return;
            _slideTimer = 0f;
            _slideCooldownTimer = _slideCooldown;
        }

        private bool HasHeadroom()
        {
            float r = _controller.radius * 0.9f;
            Vector3 start = transform.position + Vector3.up * (_crouchHeight - r);
            float distance = _standHeight - _crouchHeight;
            return !Physics.SphereCast(start, r, Vector3.up, out _, distance, ~0, QueryTriggerInteraction.Ignore);
        }

        private void Look()
        {
            Vector2 look = PlayerInputReader.Look(_mouseSensitivity);
            transform.Rotate(0f, look.x, 0f, Space.Self);
            _pitch = Mathf.Clamp(_pitch - look.y, _minPitch, _maxPitch);
            // Lean the camera a little while sliding, and widen the view for a sense of speed.
            _roll = Mathf.MoveTowards(_roll, IsSliding ? _slideCameraRoll : 0f, 60f * Time.deltaTime);
            if (_head != null) _head.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            // The roll spins only the camera (not the networked head), others see it via RpcRoll.
            if (_camera != null)
            {
                float spin = IsRolling ? RollSpin(1f - _rollTimer / _rollDuration) : 0f;
                _camera.transform.localRotation = Quaternion.Euler(spin, 0f, 0f);
            }
            if (_camera != null && _baseFov > 0f)
                _camera.fieldOfView = Mathf.MoveTowards(_camera.fieldOfView, _baseFov + (IsSliding ? _slideFovKick : 0f) + FovOffset, 90f * Time.deltaTime);
        }

        private void Move()
        {
            if (IsSeated) { _horizontalVelocity = Vector3.zero; _verticalVelocity = 0f; return; }
            bool grounded = _controller.isGrounded;
            bool justLanded = grounded && !_wasGrounded;
            _wasGrounded = grounded;
            if (justLanded)
            {
                if (_rollQueued && _horizontalVelocity.magnitude >= _rollMinSpeed)
                {
                    _rollTimer = _rollDuration;
                    TrySpendStamina(_rollStaminaCost);
                    if (IsSliding) EndSlide();
                    ServerRoll();
                }
                _rollQueued = false;
            }
            if (grounded && _verticalVelocity < 0f) _verticalVelocity = -2f; // keeps us snapped to the floor

            Vector2 input = MovementEnabled ? PlayerInputReader.Move : Vector2.zero;
            UpdateStamina(input);
            float sprintSpeed = _sprintSpeed * (IsBoss ? _bossSprintBonus : 1f);
            float walkSpeed = (IsExhausted ? _tiredWalkSpeed : _walkSpeed) * (IsBoss ? _bossWalkBonus : 1f);
            IsCreeping = IsBoss && !IsSprinting && !IsCrouching && PlayerInputReader.CreepHeld;
            float baseSpeed = IsCrouching ? _crouchSpeed : IsSprinting ? sprintSpeed : IsCreeping ? _bossCreepSpeed : walkSpeed;
            float speed = baseSpeed * SpeedMultiplier;
            Vector3 wishDir = transform.right * input.x + transform.forward * input.y;

            if (grounded && IsRolling)
            {
                // Rolling: momentum carries straight through, no steering until you're back up.
            }
            else if (grounded && IsSliding)
            {
                // Sliding: no acceleration from input, just friction bleeding off speed.
                float v = Mathf.Max(0f, _horizontalVelocity.magnitude - _slideFriction * Time.deltaTime);
                _horizontalVelocity = _horizontalVelocity.normalized * v;
            }
            else if (grounded)
            {
                // Crouching from a run slows you gently instead of instantly (a little slide).
                float accel = IsCrouching && _horizontalVelocity.magnitude > speed ? _crouchSlowdown : _acceleration;
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wishDir * speed, accel * Time.deltaTime);
            }
            else if (wishDir.sqrMagnitude > 0.0001f)
            {
                // In the air you keep your run-up speed. Input only steers: you can't slow below the
                // speed you jumped with, and crouching mid-air doesn't cost you speed either.
                float airSpeed = Mathf.Max(_horizontalVelocity.magnitude, speed);
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wishDir * airSpeed, _airAcceleration * Time.deltaTime);
            }
            // No input in the air: momentum carries untouched.

            // Crouch-jumping is allowed: jump while crouched (or crouch mid-air) to tuck over things.
            // Jumping out of a slide keeps the slide speed (slide-jump).
            if (MovementEnabled && grounded && !IsRolling && PlayerInputReader.JumpPressed)
            {
                _verticalVelocity = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
                TrySpendStamina(_jumpStaminaCost, allowPartial: true);
                if (IsSliding) EndSlide();
            }
            _verticalVelocity += _gravity * Time.deltaTime;

            Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
            CollisionFlags hit = _controller.Move(velocity * Time.deltaTime);
            if ((hit & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f; // bonk
        }

        private void UpdateStamina(Vector2 input)
        {
            if (_stamina < 0f) _stamina = MaxStamina;
            _stamina = Mathf.Min(_stamina, MaxStamina);

            bool wantsSprint = CanSprint && PlayerInputReader.SprintHeld && input.sqrMagnitude > 0.01f && !IsCrouching;
            IsSprinting = wantsSprint && !IsExhausted && _stamina > 0f;

            if (IsSprinting)
            {
                _stamina -= Time.deltaTime;
                _regenWait = _staminaRegenDelay;
                if (_stamina <= 0f)
                {
                    _stamina = 0f;
                    IsExhausted = true; // ran dry: you're winded until you recover
                }
            }
            else if (_regenWait > 0f)
            {
                _regenWait -= Time.deltaTime;
            }
            else
            {
                _stamina = Mathf.Min(MaxStamina, _stamina + _staminaRegenPerSecond * Time.deltaTime);
            }

            if (IsExhausted && _stamina >= MaxStamina * _exhaustedRecoverFraction) IsExhausted = false;
        }

        /// <summary>Spends stamina for a move. Returns false (and spends nothing) if you can't afford it.</summary>
        private bool TrySpendStamina(float cost, bool allowPartial = false)
        {
            if (_stamina < 0f) _stamina = MaxStamina;
            if (!allowPartial && _stamina < cost) return false;
            _stamina = Mathf.Max(0f, _stamina - cost);
            _regenWait = _staminaRegenDelay;
            if (_stamina <= 0f) IsExhausted = true;
            return true;
        }

        /// <summary>Eased 0..360 spin: quick through the middle, soft at the start and end, so it reads smooth.</summary>
        private static float RollSpin(float t)
        {
            t = Mathf.Clamp01(t);
            return 360f * (t * t * (3f - 2f * t));
        }

        [ServerRpc]
        private void ServerRoll() => ObserversRoll();

        [ObserversRpc(ExcludeOwner = true)]
        private void ObserversRoll()
        {
            _remoteRollTimer = _rollDuration;
            if (_sfx != null) _sfx.PlayOneShot(SlideClip, 0.5f);
        }

        /// <summary>Owner: sit at a desk seat (position on the chair, facing the desk, body locked).</summary>
        public void SitAt(Transform seat)
        {
            IsSeated = true;
            MovementEnabled = false;
            _controller.enabled = false;
            transform.SetPositionAndRotation(seat.position, Quaternion.Euler(0f, seat.eulerAngles.y, 0f));
            _pitch = 12f; // glance down at the monitor
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        /// <summary>Owner: get up from the desk and step back out of the chair.</summary>
        public void StandUp(Transform seat)
        {
            if (!IsSeated) return;
            IsSeated = false;
            Vector3 back = seat != null ? seat.position - seat.forward * 0.75f : transform.position;
            transform.position = back;
            _controller.enabled = true;
            MovementEnabled = true;
        }

        /// <summary>Owner-side teleport (spawn points, respawn after falling out of the map).</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            IsSeated = false;
            MovementEnabled = true;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = true;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
        }

        /// <summary>Server asks the owner to teleport (owner has authority over its transform).</summary>
        [TargetRpc]
        public void TargetTeleport(FishNet.Connection.NetworkConnection conn, Vector3 position, float yaw)
        {
            Teleport(position, yaw);
        }

        private void LateUpdate()
        {
            ApplyCrouchShape();

            // Fell out of the world? Pop back to the middle of the office.
            if (IsOwner && transform.position.y < -20f)
                Teleport(new Vector3(0f, 2f, 0f), transform.eulerAngles.y);
        }
    
        /// <summary>
        /// Runs on every machine: reads the (networked) head height and sizes the collider and body to match.
        /// Remote players' heads are moved by their NetworkTransform, so they crouch here too.
        /// </summary>
        private void ApplyCrouchShape()
        {
            if (_head == null) return;
            float headY = _head.localPosition.y;
            float t = Mathf.InverseLerp(_standEyeHeight, _crouchEyeHeight, headY);
            CrouchAmount = t;
            // Below crouch height means sliding. Everyone sees the lean-back pose and hears the slide,
            // because the head height is networked.
            SlideAmount = Mathf.InverseLerp(_crouchEyeHeight, _slideEyeHeight, headY);
            if (SlideAmount > 0.5f && !_slideSoundPlayed)
            {
                _slideSoundPlayed = true;
                if (_sfx != null) _sfx.PlayOneShot(SlideClip, 0.8f);
            }
            else if (SlideAmount < 0.1f) _slideSoundPlayed = false;
            float height = Mathf.Lerp(_standHeight, _crouchHeight, t);
            if (Mathf.Abs(_controller.height - height) > 0.001f)
            {
                _controller.height = height;
                _controller.center = new Vector3(0f, height * 0.5f, 0f);
            }
            if (_body != null)
            {
                Vector3 scale = _body.localScale;
                scale.y = height * 0.5f; // Unity's capsule is 2 units tall
                _body.localScale = scale;
                _body.localPosition = new Vector3(0f, height * 0.5f, 0f);
                float spin = 0f;
                if (_remoteRollTimer > 0f)
                {
                    _remoteRollTimer -= Time.deltaTime;
                    spin = RollSpin(1f - Mathf.Max(0f, _remoteRollTimer) / _rollDuration);
                }
                _body.localRotation = Quaternion.Euler(-25f * SlideAmount + spin, 0f, 0f); // lean back / tumble
            }
        }

        /// <summary>
        /// A procedurally generated "shhhk" (filtered noise with a quick fade) so we don't need an
        /// audio file yet. Swap for a real sound later by assigning a clip here.
        /// </summary>
        private static AudioClip SlideClip
        {
            get
            {
                if (_slideClip != null) return _slideClip;
                const int rate = 44100;
                int n = (int)(rate * 0.55f);
                float[] data = new float[n];
                System.Random rng = new System.Random(1234);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float time = i / (float)rate;
                    float env = Mathf.Min(1f, time / 0.03f) * Mathf.Exp(-time * 5f);
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.25f; // soften the hiss into a carpet scrape
                    data[i] = lp * env * 0.9f;
                }
                _slideClip = AudioClip.Create("slide", n, 1, rate, false);
                _slideClip.SetData(data, 0);
                return _slideClip;
            }
        }
    }
}
