using UnityEngine;
using UnityEngine.InputSystem;

namespace Showrunner.Player
{
    [DefaultExecutionOrder(MovementOrder.Input)]
    public class PlayerInputState : MonoBehaviour
    {
        public Vector2 move;
        public Vector2 look;
        public bool jump;
        public bool crouch;

        public bool analogMovement;

        public bool cursorLocked = true;
        public bool cursorInputForLook = true;

        public bool GameplayInputEnabled { get; set; } = true;
        public bool LookIsMouseDelta => playerInput == null || playerInput.currentControlScheme == "KeyboardMouse";

        PlayerInput playerInput;
        InputAction moveAction, lookAction, jumpAction, crouchAction;
        bool jumpPressed, crouchPressed;

        void Awake() => playerInput = GetComponent<PlayerInput>();

        void OnEnable() => Clear();

        void Start()
        {
            InputActionAsset actions = playerInput != null ? playerInput.actions : null;
            if (actions == null)
            {
                Debug.LogWarning("PlayerInputState: no PlayerInput actions; the player won't respond to input.", this);
                return;
            }
            moveAction = actions.FindAction("Move", false);
            lookAction = actions.FindAction("Look", false);
            jumpAction = actions.FindAction("Jump", false);
            crouchAction = actions.FindAction("Crouch", false);
        }

        void Update()
        {
            if (!GameplayInputEnabled)
            {
                Clear();
                return;
            }

            move = moveAction != null ? moveAction.ReadValue<Vector2>() : Vector2.zero;
            look = cursorInputForLook && lookAction != null ? lookAction.ReadValue<Vector2>() : Vector2.zero;
            jump = jumpAction != null && jumpAction.IsPressed();
            crouch = crouchAction != null && crouchAction.IsPressed();
            if (jumpAction != null && jumpAction.WasPressedThisFrame()) jumpPressed = true;
            if (crouchAction != null && crouchAction.WasPressedThisFrame()) crouchPressed = true;
        }

        public bool ConsumeJumpPress()
        {
            bool pressed = jumpPressed;
            jumpPressed = false;
            return pressed;
        }

        public bool ConsumeCrouchPress()
        {
            bool pressed = crouchPressed;
            crouchPressed = false;
            return pressed;
        }

        void Clear()
        {
            move = look = Vector2.zero;
            jump = crouch = false;
            jumpPressed = crouchPressed = false;
        }

        void OnApplicationFocus(bool hasFocus) => SetCursorState(cursorLocked);

        static void SetCursorState(bool locked) =>
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
    }
}
