using UnityEngine;

namespace TidyUp.Player
{
    /// <summary>
    /// Simple, cozy first-person controller built on CharacterController:
    /// walk / sprint / crouch / optional jump, mouse and gamepad look, cursor lock.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    [DisallowMultipleComponent]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Child transform that holds the camera. Rotated for pitch (look up/down).")]
        [SerializeField] private Transform cameraRoot;

        [Header("Movement")]
        [SerializeField, Min(0f)] private float walkSpeed = 3.2f;
        [SerializeField, Min(0f)] private float sprintSpeed = 5.0f;
        [SerializeField, Min(0f)] private float crouchSpeed = 1.6f;
        [Tooltip("How fast the player reaches target speed (m/s^2). Lower = floatier.")]
        [SerializeField, Min(0.1f)] private float acceleration = 25f;
        [SerializeField] private float gravity = -20f;

        [Header("Jump")]
        [SerializeField] private bool jumpEnabled = true;
        [SerializeField, Min(0f)] private float jumpHeight = 0.9f;

        [Header("Crouch")]
        [SerializeField] private bool crouchEnabled = true;
        [SerializeField, Min(0.5f)] private float standingHeight = 1.8f;
        [SerializeField, Min(0.5f)] private float crouchingHeight = 1.1f;
        [SerializeField] private float standingCameraHeight = 1.65f;
        [SerializeField] private float crouchingCameraHeight = 0.95f;
        [SerializeField, Min(0.1f)] private float crouchTransitionSpeed = 8f;

        [Header("Camera")]
        [Tooltip("Field of view in degrees. Smaller = less fisheye, things look closer.")]
        [SerializeField, Range(40f, 100f)] private float fieldOfView = 60f;

        [Header("Look")]
        [Tooltip("Degrees per mouse pixel.")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
        [Tooltip("Degrees per second at full stick deflection.")]
        [SerializeField, Min(0f)] private float stickSensitivity = 140f;
        [SerializeField] private bool invertY;
        [SerializeField, Range(10f, 89f)] private float maxPitch = 85f;

        [Tooltip("Camera pitch at start, degrees. Positive = look down (e.g. at the letter table).")]
        [SerializeField, Range(-60f, 60f)] private float startPitch;

        [Header("Cursor")]
        [SerializeField] private bool lockCursorOnStart = true;

        [Header("Safety")]
        [Tooltip("If the player falls below this height, they are returned to the spawn point.")]
        [SerializeField] private float respawnBelowY = -20f;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _pitch;
        private float _currentHeight;
        private bool _isCrouching;
        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation;

        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public bool IsCrouching => _isCrouching;
        public Transform CameraRoot => cameraRoot;

        /// <summary>Set to false to freeze movement and look (e.g. while a menu is open).</summary>
        public bool InputEnabled { get; set; } = true;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();

            if (cameraRoot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraRoot = cam.transform;
            }

            if (cameraRoot != null)
            {
                var cam = cameraRoot.GetComponentInChildren<Camera>();
                if (cam != null) cam.fieldOfView = fieldOfView;
            }

            _currentHeight = standingHeight;
            ApplyHeight(_currentHeight);
            _spawnPosition = transform.position;
            _spawnRotation = transform.rotation;
        }

        private void Start()
        {
            SetPitch(startPitch);
            if (lockCursorOnStart) SetCursorLocked(true);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void Update()
        {
            HandleCursor();

            bool canControl = InputEnabled && Cursor.lockState == CursorLockMode.Locked;

            if (canControl) HandleLook();
            HandleCrouch(canControl && crouchEnabled && _input.CrouchHeld);
            HandleMovement(canControl);

            if (transform.position.y < respawnBelowY) Respawn();
        }

        private void HandleCursor()
        {
            // While a menu / letter is open it owns Esc and clicks.
            if (!InputEnabled) return;
            if (_input.UnlockCursorPressed) SetCursorLocked(false);
            else if (_input.LockCursorPressed && Cursor.lockState != CursorLockMode.Locked) SetCursorLocked(true);
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleLook()
        {
            Vector2 look = _input.LookDelta * mouseSensitivity
                           + _input.LookStick * (stickSensitivity * Time.deltaTime);

            float yInvert = invertY ? 1f : -1f;
            _pitch = Mathf.Clamp(_pitch + look.y * yInvert, -maxPitch, maxPitch);

            transform.Rotate(0f, look.x, 0f, Space.Self);
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void HandleCrouch(bool wantsCrouch)
        {
            // Stay crouched if there is no room to stand up.
            if (!wantsCrouch && _isCrouching && !HasHeadroom(standingHeight)) wantsCrouch = true;
            _isCrouching = wantsCrouch;

            float targetHeight = _isCrouching ? crouchingHeight : standingHeight;
            if (!Mathf.Approximately(_currentHeight, targetHeight))
            {
                _currentHeight = Mathf.MoveTowards(_currentHeight, targetHeight,
                    crouchTransitionSpeed * Time.deltaTime);
                ApplyHeight(_currentHeight);
            }
        }

        private void ApplyHeight(float height)
        {
            _controller.height = height;
            _controller.center = new Vector3(0f, height * 0.5f, 0f);

            if (cameraRoot != null)
            {
                float t = Mathf.InverseLerp(crouchingHeight, standingHeight, height);
                float camY = Mathf.Lerp(crouchingCameraHeight, standingCameraHeight, t);
                Vector3 p = cameraRoot.localPosition;
                cameraRoot.localPosition = new Vector3(p.x, camY, p.z);
            }
        }

        private bool HasHeadroom(float height)
        {
            float radius = _controller.radius * 0.95f;
            Vector3 origin = transform.position + Vector3.up * (_currentHeight - radius);
            float distance = height - _currentHeight;
            if (distance <= 0f) return true;
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void HandleMovement(bool canControl)
        {
            Vector2 move = canControl ? _input.Move : Vector2.zero;

            float speed = _isCrouching ? crouchSpeed
                : (canControl && _input.SprintHeld ? sprintSpeed : walkSpeed);

            Vector3 wishDir = transform.right * move.x + transform.forward * move.y;
            Vector3 targetVelocity = Vector3.ClampMagnitude(wishDir, 1f) * speed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity,
                acceleration * Time.deltaTime);

            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2f; // keep snapped to the ground
                if (canControl && jumpEnabled && !_isCrouching && _input.JumpPressed)
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = _horizontalVelocity + Vector3.up * _verticalVelocity;
            CollisionFlags flags = _controller.Move(velocity * Time.deltaTime);

            // Bonk head on ceiling: stop going up.
            if ((flags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f;
        }

        /// <summary>Sets the camera's up/down angle in degrees (positive = look down).</summary>
        public void SetPitch(float pitch)
        {
            _pitch = Mathf.Clamp(pitch, -maxPitch, maxPitch);
            if (cameraRoot != null) cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        /// <summary>Teleports the player back to where they started the scene.</summary>
        public void Respawn()
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            _controller.enabled = true;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            SetPitch(startPitch);
        }
    }
}
