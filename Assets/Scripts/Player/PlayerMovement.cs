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

        [Header("Walking")]
        [Tooltip("Walking speed in meters per second.")]
        [SerializeField, Min(0f)] float walkSpeed = 4f;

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
        }

        void OnDisable()
        {
            moveAction.action.Disable();
        }

        void Update()
        {
            Vector2 input = moveAction.action.ReadValue<Vector2>();

            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            Vector3 horizontalVelocity = direction * walkSpeed;

            if (controller.isGrounded && verticalSpeed < 0f)
            {
                verticalSpeed = groundedVerticalSpeed;
            }
            else
            {
                verticalSpeed += gravity * Time.deltaTime;
            }

            Vector3 velocity = horizontalVelocity + Vector3.up * verticalSpeed;
            controller.Move(velocity * Time.deltaTime);
        }
    }
}
