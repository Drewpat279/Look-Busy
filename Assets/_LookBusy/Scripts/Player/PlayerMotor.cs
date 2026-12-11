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
    /// Head child only. The Head has its own rotation-only NetworkTransform so the host knows
    /// where the boss is looking (we need that for sight-based catching).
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
        [SerializeField] private float _jumpHeight = 1.0f;
        [SerializeField] private float _gravity = -20f;

        [Header("Look")]
        [SerializeField] private float _mouseSensitivity = 2.0f;
        [SerializeField] private float _minPitch = -85f;
        [SerializeField] private float _maxPitch = 85f;

        private CharacterController _controller;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _pitch;

        /// <summary>External speed multiplier (e.g. boss coffee later). 1 = normal.</summary>
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>Set false to freeze movement (minigames, sitting at a desk, ragdoll).</summary>
        public bool MovementEnabled { get; set; } = true;
        public Transform Head => _head;
        public Camera Camera => _camera;
        public float Pitch => _pitch;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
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
            Move();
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
            float speed = (PlayerInputReader.SprintHeld ? _sprintSpeed : _walkSpeed) * SpeedMultiplier;
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * speed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wish, _acceleration * Time.deltaTime);

            if (MovementEnabled && grounded && PlayerInputReader.JumpPressed)
                _verticalVelocity = Mathf.Sqrt(_jumpHeight * -2f * _gravity);
            _verticalVelocity += _gravity * Time.deltaTime;

            Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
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
            // Fell out of the world? Pop back to the middle of the office.
            if (IsOwner && transform.position.y < -20f)
                Teleport(new Vector3(0f, 2f, 0f), transform.eulerAngles.y);
        }
    }
}
