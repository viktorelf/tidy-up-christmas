using UnityEngine;
#if TIDY_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TidyUp.Player
{
    /// <summary>
    /// Reads player input and exposes it as simple values.
    /// Uses the new Input System when the package is installed and enabled
    /// (Project Settings > Player > Active Input Handling), otherwise falls back
    /// to the legacy Input Manager so the prototype works in both setups.
    /// Gameplay code should read input only through this component.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)] // read input before other scripts use it in the same frame
    public class PlayerInputReader : MonoBehaviour
    {
        /// <summary>WASD / left stick, each axis in [-1, 1].</summary>
        public Vector2 Move { get; private set; }

        /// <summary>Mouse movement this frame, in pixels.</summary>
        public Vector2 LookDelta { get; private set; }

        /// <summary>Right stick, each axis in [-1, 1] (rate based, multiply by deltaTime).</summary>
        public Vector2 LookStick { get; private set; }

        public bool JumpPressed { get; private set; }
        public bool CrouchHeld { get; private set; }
        public bool SprintHeld { get; private set; }
        public bool InteractPressed { get; private set; }

        /// <summary>Mouse wheel this frame: &gt; 0 up, &lt; 0 down (0 if not scrolled).</summary>
        public float ScrollDelta { get; private set; }

        /// <summary>Number key 1-9 pressed this frame as index 0-8, or -1.</summary>
        public int SelectSlotPressed { get; private set; } = -1;

        /// <summary>Q / right mouse: drop the carried item.</summary>
        public bool DropPressed { get; private set; }

        /// <summary>Escape: release the mouse cursor.</summary>
        public bool UnlockCursorPressed { get; private set; }

        /// <summary>Left mouse click: capture the mouse cursor again.</summary>
        public bool LockCursorPressed { get; private set; }

#if TIDY_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        private InputAction _move;
        private InputAction _look;
        private InputAction _lookStick;
        private InputAction _jump;
        private InputAction _crouch;
        private InputAction _sprint;
        private InputAction _interact;
        private InputAction _drop;
        private InputAction _scroll;
        private InputAction _prevItem;
        private InputAction _nextItem;
        private InputAction _unlockCursor;
        private InputAction _lockCursor;

        private void Awake()
        {
            // Actions are defined in code so the prototype does not depend on the
            // template's InputSystem_Actions asset (its Interact action uses Hold).
            // Later this can be moved to a dedicated .inputactions asset for rebinding.
            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");

            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            _lookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

            _jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _jump.AddBinding("<Gamepad>/buttonSouth");

            _crouch = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            _crouch.AddBinding("<Keyboard>/c");
            _crouch.AddBinding("<Gamepad>/buttonEast");

            _sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            _sprint.AddBinding("<Gamepad>/leftStickPress");

            _interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _interact.AddBinding("<Gamepad>/buttonWest");

            _drop = new InputAction("Drop", InputActionType.Button, "<Keyboard>/q");
            _drop.AddBinding("<Mouse>/rightButton");
            _drop.AddBinding("<Gamepad>/buttonNorth");

            _scroll = new InputAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
            _prevItem = new InputAction("PrevItem", InputActionType.Button, "<Gamepad>/leftShoulder");
            _nextItem = new InputAction("NextItem", InputActionType.Button, "<Gamepad>/rightShoulder");

            _unlockCursor = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
            _lockCursor = new InputAction("LockCursor", InputActionType.Button, "<Mouse>/leftButton");
        }

        private void OnEnable()
        {
            _move.Enable();
            _look.Enable();
            _lookStick.Enable();
            _jump.Enable();
            _crouch.Enable();
            _sprint.Enable();
            _interact.Enable();
            _drop.Enable();
            _scroll.Enable();
            _prevItem.Enable();
            _nextItem.Enable();
            _unlockCursor.Enable();
            _lockCursor.Enable();
        }

        private void OnDisable()
        {
            _move.Disable();
            _look.Disable();
            _lookStick.Disable();
            _jump.Disable();
            _crouch.Disable();
            _sprint.Disable();
            _interact.Disable();
            _drop.Disable();
            _scroll.Disable();
            _prevItem.Disable();
            _nextItem.Disable();
            _unlockCursor.Disable();
            _lockCursor.Disable();
        }

        private void OnDestroy()
        {
            _move.Dispose();
            _look.Dispose();
            _lookStick.Dispose();
            _jump.Dispose();
            _crouch.Dispose();
            _sprint.Dispose();
            _interact.Dispose();
            _drop.Dispose();
            _scroll.Dispose();
            _prevItem.Dispose();
            _nextItem.Dispose();
            _unlockCursor.Dispose();
            _lockCursor.Dispose();
        }

        private void Update()
        {
            Move = Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
            LookDelta = _look.ReadValue<Vector2>();
            LookStick = _lookStick.ReadValue<Vector2>();
            JumpPressed = _jump.WasPressedThisFrame();
            CrouchHeld = _crouch.IsPressed();
            SprintHeld = _sprint.IsPressed();
            InteractPressed = _interact.WasPressedThisFrame();
            DropPressed = _drop.WasPressedThisFrame();
            float scroll = _scroll.ReadValue<float>();
            if (_prevItem.WasPressedThisFrame()) scroll = 1f;
            if (_nextItem.WasPressedThisFrame()) scroll = -1f;
            ScrollDelta = scroll;
            SelectSlotPressed = -1;
            if (Keyboard.current != null)
            {
                for (int i = 0; i < 9; i++)
                {
                    if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame)
                    {
                        SelectSlotPressed = i;
                        break;
                    }
                }
            }
            UnlockCursorPressed = _unlockCursor.WasPressedThisFrame();
            LockCursorPressed = _lockCursor.WasPressedThisFrame();
        }

#elif ENABLE_LEGACY_INPUT_MANAGER
        // Legacy Input Manager reports mouse axes as delta * 0.1, so scale back to pixels.
        private const float LegacyMouseToPixels = 10f;

        private void Update()
        {
            Move = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
            LookDelta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * LegacyMouseToPixels;
            LookStick = Vector2.zero;
            JumpPressed = Input.GetKeyDown(KeyCode.Space);
            CrouchHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
            SprintHeld = Input.GetKey(KeyCode.LeftShift);
            InteractPressed = Input.GetKeyDown(KeyCode.E);
            DropPressed = Input.GetKeyDown(KeyCode.Q) || Input.GetMouseButtonDown(1);
            ScrollDelta = Input.mouseScrollDelta.y;
            SelectSlotPressed = -1;
            for (int i = 0; i < 9; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    SelectSlotPressed = i;
                    break;
                }
            }
            UnlockCursorPressed = Input.GetKeyDown(KeyCode.Escape);
            LockCursorPressed = Input.GetMouseButtonDown(0);
        }

#else
        private void Awake()
        {
            Debug.LogWarning(
                "[PlayerInputReader] No input backend available. Install the Input System package " +
                "(Window > Package Manager) and enable it in Project Settings > Player > Active Input Handling.", this);
        }
#endif
    }
}
