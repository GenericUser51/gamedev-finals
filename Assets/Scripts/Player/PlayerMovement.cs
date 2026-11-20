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

        [Tooltip("The Walk action from InputSystem_Actions (Player/Walk).")]
        [SerializeField] InputActionReference walkAction;

        [Header("Speed")]
        [Tooltip("Careful walking speed while holding Walk, in meters per second.")]
        [SerializeField, Min(0f)] float walkSpeed = 4.35f;

        [Tooltip("Default running speed in meters per second.")]
        [SerializeField, Min(0f)] float runSpeed = 7f;

        [Tooltip("Sprinting speed in meters per second. Not available while moving backward.")]
        [SerializeField, Min(0f)] float sprintSpeed = 12.4f;

        [Tooltip("Sprint speed multiplier when moving straight sideways. Forward and diagonal get full sprint.")]
        [SerializeField, Range(0f, 1f)] float sidewaysSprintMultiplier = 0.75f;

        [Header("Jumping")]
        [Tooltip("How high a jump reaches when standing or walking, in meters.")]
        [SerializeField, Min(0f)] float standingJumpHeight = 1.4f;

        [Tooltip("How high a jump reaches at full sprint speed, in meters.")]
        [SerializeField, Min(0f)] float sprintJumpHeight = 1.6f;

        [Tooltip("Upward speed is multiplied by this when Jump is released early. Lower makes short hops shorter.")]
        [SerializeField, Range(0f, 1f)] float jumpCutMultiplier = 0.5f;

        [Tooltip("Extra forward speed added when jumping, as a fraction of your speed tier. Never boosts past your tier's speed plus this fraction.")]
        [SerializeField, Range(0f, 1f)] float jumpForwardBoost = 0.2f;

        [Header("Acceleration")]
        [Tooltip("How quickly you reach walking or sprinting speed on the ground, in meters per second squared.")]
        [SerializeField, Min(0f)] float groundAcceleration = 12.4f;

        [Tooltip("How quickly you stop on the ground when no movement key is held, in meters per second squared.")]
        [SerializeField, Min(0f)] float groundDeceleration = 30f;

        [Tooltip("How quickly sprint momentum builds above running speed, in meters per second squared. Lower takes longer to reach full sprint.")]
        [SerializeField, Min(0f)] float sprintBuildAcceleration = 1.8f;

        [Tooltip("How quickly you slow to a lower speed while still moving, such as releasing Sprint, in meters per second squared.")]
        [SerializeField, Min(0f)] float easeOffDeceleration = 9f;

        [Tooltip("How much sprint momentum turning costs. At 0.7, a 90 degree turn keeps about half the speed above running.")]
        [SerializeField, Min(0f)] float turnMomentumLoss = 0.7f;

        [Tooltip("How much you can steer in the air, in meters per second squared. Lower keeps more momentum.")]
        [SerializeField, Min(0f)] float airAcceleration = 8f;

        [Header("Turning")]
        [Tooltip("How fast your movement direction follows your steering at walking speed, in degrees per second.")]
        [SerializeField, Min(0f)] float walkTurnRate = 720f;

        [Tooltip("How fast your movement direction follows your steering at full sprint, in degrees per second. Lower makes wider arcs.")]
        [SerializeField, Min(0f)] float sprintTurnRate = 270f;

        [Tooltip("Steering further than this from your current direction, in degrees, brakes to a stop before moving the new way.")]
        [SerializeField, Range(90f, 180f)] float reverseAngle = 120f;

        [Header("Landing")]
        [Tooltip("Landing this far below where you left the ground counts as a hard landing, in meters.")]
        [SerializeField, Min(0f)] float hardLandingDrop = 2.4f;

        [Tooltip("Fraction of horizontal speed kept after a hard landing.")]
        [SerializeField, Range(0f, 1f)] float hardLandingSpeedKept = 0.5f;

        [Tooltip("Seconds after a hard landing during which you move slower and cannot jump.")]
        [SerializeField, Min(0f)] float landingRecoveryTime = 0.3f;

        [Tooltip("Movement speed multiplier during landing recovery.")]
        [SerializeField, Range(0f, 1f)] float recoverySpeedMultiplier = 0.5f;

        [Tooltip("Fraction of horizontal speed lost on every landing, even on flat ground.")]
        [SerializeField, Range(0f, 1f)] float landingSpeedLoss = 0.1f;

        [Tooltip("Extra fraction of horizontal speed lost per meter dropped below where you left the ground.")]
        [SerializeField, Range(0f, 1f)] float dropSpeedLossPerMeter = 0.05f;

        [Tooltip("Falling speed in meters per second below which landings cost no speed, so small step-downs are free.")]
        [SerializeField, Min(0f)] float landingLossMinFallSpeed = 4f;

        [Header("Assists")]
        [Tooltip("Seconds after leaving the ground during which you can still jump.")]
        [SerializeField, Min(0f)] float coyoteTime = 0.1f;

        [Tooltip("Seconds before landing during which a jump press is remembered.")]
        [SerializeField, Min(0f)] float jumpBufferTime = 0.1f;

        [Header("Gravity")]
        [Tooltip("Downward acceleration in meters per second squared. Real-world gravity is -9.81.")]
        [SerializeField] float gravity = -28f;

        [Tooltip("Gravity is multiplied by this while falling. Higher makes falls quicker and jumps less floaty.")]
        [SerializeField, Min(1f)] float fallGravityMultiplier = 1.5f;

        [Tooltip("Small downward speed applied while grounded, so the player stays on the ground.")]
        [SerializeField] float groundedVerticalSpeed = -2f;

        CharacterController controller;
        float verticalSpeed;
        Vector3 horizontalVelocity;
        float airSpeedLimit;
        bool isJumpHeld;
        bool wasGrounded;
        float recoveryTimer;
        float coyoteTimer;
        float jumpBufferTimer;
        float lastGroundY;
        float tierSpeed;

        public event System.Action<float> Landed;

        public float SprintRatio => Mathf.InverseLerp(walkSpeed, sprintSpeed, horizontalVelocity.magnitude);
        public float WalkRatio => Mathf.InverseLerp(0f, walkSpeed, horizontalVelocity.magnitude);
        public bool IsGrounded => controller.isGrounded;
        public Vector3 HorizontalVelocity => horizontalVelocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            lastGroundY = transform.position.y;
        }

        void OnEnable()
        {
            moveAction.action.Enable();
            sprintAction.action.Enable();
            jumpAction.action.Enable();
            walkAction.action.Enable();
        }

        void OnDisable()
        {
            moveAction.action.Disable();
            sprintAction.action.Disable();
            jumpAction.action.Disable();
            walkAction.action.Disable();
        }

        void Update()
        {
            Vector2 input = moveAction.action.ReadValue<Vector2>();

            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }

            bool isGrounded = controller.isGrounded;

            if (isGrounded && !wasGrounded)
            {
                Landed?.Invoke(-verticalSpeed);
                float drop = lastGroundY - transform.position.y;
                if (drop > hardLandingDrop)
                {
                    horizontalVelocity *= hardLandingSpeedKept;
                    recoveryTimer = landingRecoveryTime;
                }
                else if (-verticalSpeed > landingLossMinFallSpeed)
                {
                    float kept = 1f - landingSpeedLoss - Mathf.Max(0f, drop) * dropSpeedLossPerMeter;
                    horizontalVelocity *= Mathf.Clamp01(kept);
                }
            }
            if (isGrounded)
            {
                lastGroundY = transform.position.y;
            }
            wasGrounded = isGrounded;

            if (recoveryTimer > 0f)
            {
                recoveryTimer -= Time.deltaTime;
            }
            bool isRecovering = recoveryTimer > 0f;

            if (isGrounded)
            {
                bool isWalking = walkAction.action.IsPressed();
                bool isSprinting = !isWalking && sprintAction.action.IsPressed() && input.y >= 0f && input.sqrMagnitude > 0.01f;
                float forwardness = Mathf.Clamp01(input.normalized.y / 0.707f);
                float sprintTarget = sprintSpeed * Mathf.Lerp(sidewaysSprintMultiplier, 1f, forwardness);
                float targetSpeed = isSprinting ? sprintTarget : isWalking ? walkSpeed : runSpeed;
                if (isRecovering)
                {
                    targetSpeed *= recoverySpeedMultiplier;
                }
                tierSpeed = targetSpeed;
                Vector3 targetVelocity = direction * targetSpeed;
                if (direction == Vector3.zero || Vector3.Angle(horizontalVelocity, targetVelocity) > reverseAngle)
                {
                    horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, groundDeceleration * Time.deltaTime);
                }
                else if (horizontalVelocity.sqrMagnitude < 0.01f)
                {
                    horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, groundAcceleration * Time.deltaTime);
                }
                else
                {
                    float speed = horizontalVelocity.magnitude;
                    float speedRatio = Mathf.InverseLerp(walkSpeed, sprintSpeed, speed);
                    float turnRate = Mathf.Lerp(walkTurnRate, sprintTurnRate, speedRatio) * Mathf.Deg2Rad;

                    float speedRate;
                    if (targetSpeed > speed)
                    {
                        speedRate = speed >= runSpeed ? sprintBuildAcceleration : groundAcceleration;
                    }
                    else
                    {
                        speedRate = easeOffDeceleration;
                    }

                    Vector3 before = horizontalVelocity;
                    horizontalVelocity = Vector3.RotateTowards(horizontalVelocity, targetVelocity, turnRate * Time.deltaTime, speedRate * Time.deltaTime);

                    float newSpeed = horizontalVelocity.magnitude;
                    if (newSpeed > runSpeed)
                    {
                        float turned = Vector3.Angle(before, horizontalVelocity);
                        float momentum = (newSpeed - runSpeed) * Mathf.Exp(-turnMomentumLoss * turned / 90f);
                        horizontalVelocity = horizontalVelocity.normalized * (runSpeed + momentum);
                    }
                }
                airSpeedLimit = Mathf.Max(runSpeed, horizontalVelocity.magnitude);
            }
            else if (direction != Vector3.zero)
            {
                Vector3 targetVelocity = direction * airSpeedLimit;
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, airAcceleration * Time.deltaTime);
            }

            if (isGrounded && verticalSpeed < 0f)
            {
                verticalSpeed = groundedVerticalSpeed;
            }

            if (isGrounded)
            {
                coyoteTimer = coyoteTime;
            }
            else if (coyoteTimer > 0f)
            {
                coyoteTimer -= Time.deltaTime;
            }

            if (jumpAction.action.WasPressedThisFrame())
            {
                jumpBufferTimer = jumpBufferTime;
            }
            else if (jumpBufferTimer > 0f)
            {
                jumpBufferTimer -= Time.deltaTime;
            }

            if (jumpBufferTimer > 0f && coyoteTimer > 0f && !isRecovering)
            {
                float runUp = Mathf.InverseLerp(walkSpeed, sprintSpeed, horizontalVelocity.magnitude);
                float height = Mathf.Lerp(standingJumpHeight, sprintJumpHeight, runUp);
                verticalSpeed = Mathf.Sqrt(2f * height * -gravity);
                float speed = horizontalVelocity.magnitude;
                float boostCap = tierSpeed * (1f + jumpForwardBoost);
                float boostedSpeed = Mathf.Max(speed, Mathf.Min(speed * (1f + jumpForwardBoost), boostCap));
                if (speed > 0.01f)
                {
                    horizontalVelocity *= boostedSpeed / speed;
                }
                airSpeedLimit = Mathf.Max(airSpeedLimit, boostedSpeed);
                isJumpHeld = true;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
            }

            if (isJumpHeld && (!jumpAction.action.IsPressed() || verticalSpeed <= 0f))
            {
                if (verticalSpeed > 0f)
                {
                    verticalSpeed *= jumpCutMultiplier;
                }
                isJumpHeld = false;
            }

            float startVerticalSpeed = verticalSpeed;
            if (!isGrounded || verticalSpeed > 0f)
            {
                float appliedGravity = verticalSpeed > 0f ? gravity : gravity * fallGravityMultiplier;
                verticalSpeed += appliedGravity * Time.deltaTime;
            }
            float averageVerticalSpeed = (startVerticalSpeed + verticalSpeed) * 0.5f;

            Vector3 velocity = horizontalVelocity + Vector3.up * averageVerticalSpeed;
            CollisionFlags flags = controller.Move(velocity * Time.deltaTime);
            if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
            {
                verticalSpeed = 0f;
            }
            if ((flags & CollisionFlags.Sides) != 0)
            {
                Vector3 actual = controller.velocity;
                horizontalVelocity = new Vector3(actual.x, 0f, actual.z);
            }
        }
    }
}
