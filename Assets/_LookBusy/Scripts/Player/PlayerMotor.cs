using FishNet.Object;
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

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _eyeHeight = _standEyeHeight;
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
            Look();
            UpdateCrouch();
            Move();
        }

        private void UpdateCrouch()
        {
            if (PlayerInputReader.CrouchTogglePressed) _crouchToggled = !_crouchToggled;
            bool want = MovementEnabled && (_crouchToggled || PlayerInputReader.CrouchHeld);
            // Don't stand up into a ceiling or a desk.
            if (!want && IsCrouching && !HasHeadroom()) want = true;
            IsCrouching = want;

            float target = IsCrouching ? _crouchEyeHeight : _standEyeHeight;
            _eyeHeight = Mathf.MoveTowards(_eyeHeight, target, _crouchTransitionSpeed * Time.deltaTime);
            if (_head != null)
            {
                Vector3 lp = _head.localPosition;
                lp.y = _eyeHeight;
                _head.localPosition = lp;
            }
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
            if (_head != null) _head.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void Move()
        {
            bool grounded = _controller.isGrounded;
            if (grounded && _verticalVelocity < 0f) _verticalVelocity = -2f; // keeps us snapped to the floor

            Vector2 input = MovementEnabled ? PlayerInputReader.Move : Vector2.zero;
            float baseSpeed = IsCrouching ? _crouchSpeed : (PlayerInputReader.SprintHeld ? _sprintSpeed : _walkSpeed);
            float speed = baseSpeed * SpeedMultiplier;
            Vector3 wishDir = transform.right * input.x + transform.forward * input.y;

            if (grounded)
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
            if (MovementEnabled && grounded && PlayerInputReader.JumpPressed)
                _verticalVelocity = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
            _verticalVelocity += _gravity * Time.deltaTime;

            Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
            CollisionFlags hit = _controller.Move(velocity * Time.deltaTime);
            if ((hit & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f; // bonk
        }

        /// <summary>Owner-side teleport (spawn points, respawn after falling out of the map).</summary>
        public void Teleport(Vector3 position, float yaw)
        {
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
            float t = Mathf.InverseLerp(_standEyeHeight, _crouchEyeHeight, _head.localPosition.y);
            CrouchAmount = t;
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
            }
        }
    }
}
