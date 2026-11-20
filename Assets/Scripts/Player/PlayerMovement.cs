using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectAscent.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The Move action from InputSystem_Actions (Player/Move).")]
        [SerializeField] InputActionReference moveAction;

        [Tooltip("The Sprint action from InputSystem_Actions (Player/Sprint).")]
        [SerializeField] InputActionReference sprintAction;

        [Tooltip("The Jump action from InputSystem_Actions (Player/Jump).")]
        [SerializeField] InputActionReference jumpAction;

        [Header("Walking")]
        [Tooltip("Walking speed in meters per second.")]
        [SerializeField, Min(0f)] float walkSpeed = 4f;

        [Tooltip("Sprinting speed in meters per second. Only applies while moving forward.")]
        [SerializeField, Min(0f)] float sprintSpeed = 7f;

        [Header("Jumping")]
        [Tooltip("How high a jump reaches, in meters.")]
        [SerializeField, Min(0f)] float jumpHeight = 1.2f;

        [Header("Gravity")]
        [Tooltip("Downward acceleration in meters per second squared. Real-world gravity is -9.81.")]
        [SerializeField] float gravity = -20f;

        [Tooltip("Small downward speed applied while grounded, so the player stays on the ground.")]
        [SerializeField] float groundedVerticalSpeed = -2f;

        CharacterController controller;
        float verticalSpeed;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
        }

        void OnEnable()
        {
            moveAction.action.Enable();
            sprintAction.action.Enable();
            jumpAction.action.Enable();
        }

        void OnDisable()
        {
            moveAction.action.Disable();
            sprintAction.action.Disable();
            jumpAction.action.Disable();
        }

        void Update()
        {
            Vector2 input = moveAction.action.ReadValue<Vector2>();

            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            bool isSprinting = sprintAction.action.IsPressed() && input.y > 0f;
            float speed = isSprinting ? sprintSpeed : walkSpeed;
            Vector3 horizontalVelocity = direction * speed;

            bool isGrounded = controller.isGrounded;

            if (isGrounded && verticalSpeed < 0f)
            {
                verticalSpeed = groundedVerticalSpeed;
            }

            if (isGrounded && jumpAction.action.WasPressedThisFrame())
            {
                verticalSpeed = Mathf.Sqrt(2f * jumpHeight * -gravity);
            }

            float startVerticalSpeed = verticalSpeed;
            if (!isGrounded || verticalSpeed > 0f)
            {
                verticalSpeed += gravity * Time.deltaTime;
            }
            float averageVerticalSpeed = (startVerticalSpeed + verticalSpeed) * 0.5f;

            Vector3 velocity = horizontalVelocity + Vector3.up * averageVerticalSpeed;
            CollisionFlags flags = controller.Move(velocity * Time.deltaTime);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            {
                verticalSpeed = 0f;
            }
        }
    }
}
