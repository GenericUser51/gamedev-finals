using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectAscent.Player
{
    public enum MovementState
    {
        Grounded,
        Airborne,
        Recovering,
        Crouching,
        Sliding
    }

    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        const float DiagonalThreshold = 0.70710678f;

        [SerializeField] InputActionReference moveAction;
        [SerializeField] InputActionReference sprintAction;
        [SerializeField] InputActionReference jumpAction;
        [SerializeField] InputActionReference walkAction;
        [SerializeField] InputActionReference crouchAction;

        [SerializeField, Min(0f)] float walkSpeed = 3f;
        [SerializeField, Min(0f)] float runSpeed = 6f;
        [SerializeField, Min(0f)] float sprintSpeed = 9f;
        [SerializeField, Range(0f, 1f)] float sidewaysSprintMultiplier = 0.75f;
        [SerializeField, Min(0f)] float crouchSpeed = 2.8f;

        [SerializeField, Min(0.5f)] float standingHeight = 1.8f;
        [SerializeField, Min(0.5f)] float crouchHeight = 1f;
        [SerializeField, Min(1f)] float heightTransitionSpeed = 12f;

        [SerializeField, Min(0f)] float slideMinSpeed = 6.5f;
        [SerializeField, Min(0f)] float slideStopSpeed = 3.5f;
        [SerializeField, Min(0f)] float slideBoost = 2f;
        [SerializeField, Min(0f)] float slideFriction = 5.5f;
        [SerializeField, Min(0f)] float slideCooldown = 0.35f;

        [SerializeField, Min(0.1f)] float standingJumpHeight = 1.4f;
        [SerializeField, Min(0.1f)] float sprintJumpHeight = 1.6f;
        [SerializeField, Min(0.05f)] float jumpApexTime = 0.30f;
        [SerializeField, Min(1f)] float fallGravityMultiplier = 1.5f;
        [SerializeField, Range(0f, 1f)] float jumpCutMultiplier = 0.5f;
        [SerializeField, Range(0f, 1f)] float jumpForwardBoost = 0.15f;
        [SerializeField] float groundedVerticalSpeed = -4f;

        [SerializeField, Min(0f)] float groundAcceleration = 24f;
        [SerializeField, Min(0f)] float groundDeceleration = 30f;
        [SerializeField, Min(0f)] float sprintBuildAcceleration = 3.5f;
        [SerializeField, Min(0f)] float easeOffDeceleration = 10f;
        [SerializeField, Min(0f)] float turnMomentumLoss = 0.35f;
        [SerializeField, Min(0f)] float airAcceleration = 10f;

        [SerializeField, Min(0f)] float walkTurnRate = 720f;
        [SerializeField, Min(0f)] float sprintTurnRate = 360f;
        [SerializeField, Range(90f, 180f)] float reverseAngle = 120f;

        [SerializeField, Min(0f)] float hardLandingDrop = 2.6f;
        [SerializeField, Range(0f, 1f)] float hardLandingSpeedKept = 0.5f;
        [SerializeField, Min(0f)] float landingRecoveryTime = 0.25f;
        [SerializeField, Range(0f, 1f)] float recoverySpeedMultiplier = 0.5f;
        [SerializeField, Range(0f, 1f)] float landingSpeedLoss = 0.05f;
        [SerializeField, Range(0f, 1f)] float dropSpeedLossPerMeter = 0.05f;
        [SerializeField, Min(0f)] float landingLossMinFallSpeed = 4.5f;

        [SerializeField, Min(0f)] float coyoteTime = 0.1f;
        [SerializeField, Min(0f)] float jumpBufferTime = 0.1f;

        CharacterController controller;
        Vector3 horizontalVelocity;
        float verticalSpeed;
        float airSpeedLimit;
        float tierSpeed;
        float lastGroundY;
        float recoveryTimer;
        float coyoteTimer;
        float jumpBufferTimer;
        float slideCooldownTimer;
        bool isJumpHeld;
        bool wasGrounded;
        bool isCrouching;
        bool isSliding;

        public event System.Action<float> Landed;
        public event System.Action<float> HardLanded;
        public event System.Action Jumped;

        public MovementState CurrentState { get; private set; }
        public float Speed => horizontalVelocity.magnitude;
        public float RunSpeed => runSpeed;
        public float VerticalSpeed => verticalSpeed;
        public bool IsCrouching => isCrouching;
        public bool IsSliding => isSliding;

        public float HeightRatio
        {
            get
            {
                if (controller == null)
                {
                    return 1f;
                }
                return Mathf.InverseLerp(crouchHeight, standingHeight, controller.height);
            }
        }

        public float WalkRatio
        {
            get
            {
                if (walkSpeed <= 0f)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(0f, walkSpeed, Speed);
            }
        }

        public float RunRatio
        {
            get
            {
                if (runSpeed <= 0f)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(0f, runSpeed, Speed);
            }
        }

        public float RunAboveWalkRatio => Mathf.InverseLerp(walkSpeed, runSpeed, Speed);
        public float SprintRatio => Mathf.InverseLerp(runSpeed, sprintSpeed, Speed);
        public bool IsGrounded => controller != null && controller.isGrounded;
        public Vector3 HorizontalVelocity => horizontalVelocity;
        public float Gravity => -2f * standingJumpHeight / (jumpApexTime * jumpApexTime);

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
            if (crouchAction != null)
            {
                crouchAction.action.Enable();
            }
        }

        void OnDisable()
        {
            moveAction.action.Disable();
            sprintAction.action.Disable();
            jumpAction.action.Disable();
            walkAction.action.Disable();
            if (crouchAction != null)
            {
                crouchAction.action.Disable();
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector2 input = moveAction.action.ReadValue<Vector2>();
            Vector3 direction = ReadMoveDirection(input);
            bool isGrounded = controller.isGrounded;

            bool landedThisFrame = HandleLanding(isGrounded);
            UpdateTimers(isGrounded, dt);

            bool isRecovering = recoveryTimer > 0f;
            UpdateCrouchAndSlide(isGrounded, isRecovering, dt);
            UpdateCapsuleHeight(dt);
            UpdateCurrentState(isGrounded, isRecovering);

            if (isGrounded)
            {
                if (isSliding)
                {
                    UpdateSlideMovement(dt);
                }
                else
                {
                    UpdateGroundMovement(input, direction, isRecovering, dt);
                }
            }
            else
            {
                UpdateAirMovement(direction, dt);
            }

            if (isGrounded && verticalSpeed < 0f)
            {
                verticalSpeed = groundedVerticalSpeed;
            }

            TryJump(isRecovering, landedThisFrame);
            UpdateJumpCut();
            ApplyGravityAndMove(isGrounded, dt);
        }

        void UpdateCurrentState(bool isGrounded, bool isRecovering)
        {
            if (!isGrounded)
            {
                CurrentState = MovementState.Airborne;
            }
            else if (isRecovering)
            {
                CurrentState = MovementState.Recovering;
            }
            else if (isSliding)
            {
                CurrentState = MovementState.Sliding;
            }
            else if (isCrouching)
            {
                CurrentState = MovementState.Crouching;
            }
            else
            {
                CurrentState = MovementState.Grounded;
            }
        }

        Vector3 ReadMoveDirection(Vector2 input)
        {
            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }
            return direction;
        }

        bool HandleLanding(bool isGrounded)
        {
            bool landedThisFrame = isGrounded && !wasGrounded;
            if (landedThisFrame)
            {
                float fallSpeed = -verticalSpeed;
                Landed?.Invoke(fallSpeed);

                float drop = lastGroundY - transform.position.y;
                if (drop > hardLandingDrop)
                {
                    horizontalVelocity *= hardLandingSpeedKept;
                    recoveryTimer = landingRecoveryTime;
                    HardLanded?.Invoke(fallSpeed);
                }
                else if (fallSpeed > landingLossMinFallSpeed)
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
            return landedThisFrame;
        }

        void UpdateTimers(bool isGrounded, float dt)
        {
            if (recoveryTimer > 0f)
            {
                recoveryTimer -= dt;
            }

            if (slideCooldownTimer > 0f)
            {
                slideCooldownTimer -= dt;
            }

            if (isGrounded)
            {
                coyoteTimer = coyoteTime;
            }
            else if (coyoteTimer > 0f)
            {
                coyoteTimer -= dt;
            }

            if (jumpAction.action.WasPressedThisFrame())
            {
                jumpBufferTimer = jumpBufferTime;
            }
            else if (jumpBufferTimer > 0f)
            {
                jumpBufferTimer -= dt;
            }
        }

        void UpdateCrouchAndSlide(bool isGrounded, bool isRecovering, float dt)
        {
            bool crouchPressed = false;
            if (crouchAction != null)
            {
                crouchPressed = crouchAction.action.IsPressed();
            }

            if (isSliding)
            {
                if (!isGrounded || isRecovering || !crouchPressed || horizontalVelocity.magnitude <= slideStopSpeed)
                {
                    isSliding = false;
                    slideCooldownTimer = slideCooldown;
                    if (isGrounded && (crouchPressed || !CanStandUp()))
                    {
                        isCrouching = true;
                    }
                    else if (CanStandUp())
                    {
                        isCrouching = false;
                    }
                }
                return;
            }

            if (isGrounded && !isRecovering && !isCrouching && crouchPressed && slideCooldownTimer <= 0f && horizontalVelocity.magnitude >= slideMinSpeed)
            {
                isSliding = true;
                isCrouching = true;

                float speed = horizontalVelocity.magnitude;
                float maxSlideSpeed = sprintSpeed + slideBoost;
                float boosted = Mathf.Min(speed + slideBoost, maxSlideSpeed);
                if (speed > 0.01f)
                {
                    horizontalVelocity *= boosted / speed;
                }
                return;
            }

            if (crouchPressed && isGrounded)
            {
                isCrouching = true;
            }
            else if (isCrouching && CanStandUp())
            {
                isCrouching = false;
            }
        }

        void UpdateCapsuleHeight(float dt)
        {
            float targetHeight = standingHeight;
            if (isCrouching || isSliding)
            {
                targetHeight = crouchHeight;
            }

            controller.height = Mathf.Lerp(controller.height, targetHeight, 1f - Mathf.Exp(-heightTransitionSpeed * dt));
            controller.center = new Vector3(0f, controller.height * 0.5f + controller.skinWidth, 0f);
        }

        bool CanStandUp()
        {
            float needed = standingHeight - controller.height;
            if (needed <= 0.01f)
            {
                return true;
            }

            float radius = controller.radius * 0.95f;
            Vector3 origin = transform.position + Vector3.up * (controller.height - radius + controller.skinWidth);
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, needed, ~0, QueryTriggerInteraction.Ignore);
        }

        void UpdateSlideMovement(float dt)
        {
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, slideFriction * dt);
            tierSpeed = sprintSpeed;
            airSpeedLimit = Mathf.Max(runSpeed, horizontalVelocity.magnitude);
        }

        void UpdateGroundMovement(Vector2 input, Vector3 direction, bool isRecovering, float dt)
        {
            bool isWalking = walkAction.action.IsPressed();
            bool isSprinting = !isCrouching && !isWalking && sprintAction.action.IsPressed() && input.y >= 0f && input.sqrMagnitude > 0.01f;

            float forwardness = Mathf.Clamp01(input.normalized.y / DiagonalThreshold);
            float sprintTarget = sprintSpeed * Mathf.Lerp(sidewaysSprintMultiplier, 1f, forwardness);

            float targetSpeed;
            if (isCrouching)
            {
                targetSpeed = crouchSpeed;
            }
            else if (isSprinting)
            {
                targetSpeed = sprintTarget;
            }
            else if (isWalking)
            {
                targetSpeed = walkSpeed;
            }
            else
            {
                targetSpeed = runSpeed;
            }

            if (isRecovering)
            {
                targetSpeed *= recoverySpeedMultiplier;
            }

            tierSpeed = targetSpeed;
            Vector3 targetVelocity = direction * targetSpeed;

            if (direction == Vector3.zero || Vector3.Angle(horizontalVelocity, targetVelocity) > reverseAngle)
            {
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, groundDeceleration * dt);
            }
            else if (horizontalVelocity.sqrMagnitude < 0.01f)
            {
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, groundAcceleration * dt);
            }
            else
            {
                float speed = horizontalVelocity.magnitude;
                float desiredSpeed = targetVelocity.magnitude;
                float speedRatio = Mathf.InverseLerp(walkSpeed, sprintSpeed, speed);
                float turnRate = Mathf.Lerp(walkTurnRate, sprintTurnRate, speedRatio) * Mathf.Deg2Rad;

                float speedRate;
                if (desiredSpeed > speed)
                {
                    if (speed >= runSpeed)
                    {
                        speedRate = sprintBuildAcceleration;
                    }
                    else
                    {
                        speedRate = groundAcceleration;
                    }
                }
                else
                {
                    speedRate = easeOffDeceleration;
                }

                Vector3 before = horizontalVelocity;
                horizontalVelocity = Vector3.RotateTowards(horizontalVelocity, targetVelocity, turnRate * dt, speedRate * dt);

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

        void UpdateAirMovement(Vector3 direction, float dt)
        {
            if (direction == Vector3.zero)
            {
                return;
            }

            Vector3 targetVelocity = direction * airSpeedLimit;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, airAcceleration * dt);
        }

        void TryJump(bool isRecovering, bool landedThisFrame)
        {
            if (jumpBufferTimer <= 0f || coyoteTimer <= 0f || isRecovering)
            {
                return;
            }

            if (isCrouching && !CanStandUp())
            {
                return;
            }

            bool wasSliding = isSliding;
            if (isSliding)
            {
                isSliding = false;
                slideCooldownTimer = slideCooldown;
            }
            isCrouching = false;

            float speed = horizontalVelocity.magnitude;
            float runUp = Mathf.InverseLerp(runSpeed, sprintSpeed, speed);
            float height = Mathf.Lerp(standingJumpHeight, sprintJumpHeight, runUp);
            verticalSpeed = Mathf.Sqrt(2f * height * -Gravity);

            float finalSpeed = speed;
            if (!landedThisFrame && !wasSliding && speed > 0.01f)
            {
                float boostCap = tierSpeed * (1f + jumpForwardBoost);
                finalSpeed = Mathf.Max(speed, Mathf.Min(speed * (1f + jumpForwardBoost), boostCap));
                horizontalVelocity *= finalSpeed / speed;
            }

            airSpeedLimit = Mathf.Max(airSpeedLimit, finalSpeed);
            isJumpHeld = true;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            Jumped?.Invoke();
        }

        void UpdateJumpCut()
        {
            if (isJumpHeld && (!jumpAction.action.IsPressed() || verticalSpeed <= 0f))
            {
                if (verticalSpeed > 0f)
                {
                    verticalSpeed *= jumpCutMultiplier;
                }
                isJumpHeld = false;
            }
        }

        void ApplyGravityAndMove(bool isGrounded, float dt)
        {
            float startVerticalSpeed = verticalSpeed;
            if (!isGrounded || verticalSpeed > 0f)
            {
                float baseGravity = Gravity;
                float appliedGravity;
                if (verticalSpeed > 0f)
                {
                    appliedGravity = baseGravity;
                }
                else
                {
                    appliedGravity = baseGravity * fallGravityMultiplier;
                }
                verticalSpeed += appliedGravity * dt;
            }
            float averageVerticalSpeed = (startVerticalSpeed + verticalSpeed) * 0.5f;

            Vector3 velocity = horizontalVelocity + Vector3.up * averageVerticalSpeed;
            CollisionFlags flags = controller.Move(velocity * dt);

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
