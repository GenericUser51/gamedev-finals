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
        Sliding,
        LedgeHanging,
        Mantling,
        WallRunning
    }

    [RequireComponent(typeof(CharacterController))]
    public partial class PlayerMovement : MonoBehaviour
    {
        const float DiagonalThreshold = 0.70710678f;

        [SerializeField] MovementConfig config;
        [SerializeField] InputActionReference moveAction;
        [SerializeField] InputActionReference sprintAction;
        [SerializeField] InputActionReference jumpAction;
        [SerializeField] InputActionReference walkAction;
        [SerializeField] InputActionReference crouchAction;

        CharacterController controller;
        Vector3 horizontalVelocity;
        float verticalSpeed;
        float airSpeedLimit;
        float tierSpeed;
        float lastGroundY;
        float recoveryTimer;
        float coyoteTimer;
        float jumpBufferTimer;
        bool isJumpHeld;
        bool wasGrounded;

        public event System.Action<float> Landed;
        public event System.Action<float> HardLanded;
        public event System.Action Jumped;

        public MovementState CurrentState { get; private set; }
        public float Speed => horizontalVelocity.magnitude;
        public float RunSpeed
        {
            get
            {
                if (config == null)
                {
                    return 6.5f;
                }
                return config.runSpeed;
            }
        }

        public float SprintSpeed
        {
            get
            {
                if (config == null)
                {
                    return 9.8f;
                }
                return config.sprintSpeed;
            }
        }
        public float VerticalSpeed => verticalSpeed;

        public float WalkRatio
        {
            get
            {
                if (config == null || config.walkSpeed <= 0f)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(0f, config.walkSpeed, Speed);
            }
        }

        public float RunRatio
        {
            get
            {
                if (config == null || config.runSpeed <= 0f)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(0f, config.runSpeed, Speed);
            }
        }

        public float RunAboveWalkRatio
        {
            get
            {
                if (config == null)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(config.walkSpeed, config.runSpeed, Speed);
            }
        }

        public float SprintRatio
        {
            get
            {
                if (config == null)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(config.runSpeed, config.sprintSpeed, Speed);
            }
        }

        public bool IsGrounded => controller != null && controller.enabled && controller.isGrounded;
        public Vector3 HorizontalVelocity => horizontalVelocity;

        public float Gravity
        {
            get
            {
                if (config == null)
                {
                    return -27.7f;
                }
                return -2f * config.standingJumpHeight / (config.jumpApexTime * config.jumpApexTime);
            }
        }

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
            crouchAction.action.Enable();
        }

        void OnDisable()
        {
            moveAction.action.Disable();
            sprintAction.action.Disable();
            jumpAction.action.Disable();
            walkAction.action.Disable();
            crouchAction.action.Disable();
            if (controller != null)
            {
                controller.enabled = true;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || config == null)
            {
                return;
            }

            Vector2 input = moveAction.action.ReadValue<Vector2>();
            if (isMantling)
            {
                CurrentState = MovementState.Mantling;
                UpdateMantle(input, dt);
                return;
            }

            if (isLedgeHanging)
            {
                CurrentState = MovementState.LedgeHanging;
                UpdateLedgeHang(input, dt);
                return;
            }

            Vector3 direction = ReadMoveDirection(input);
            bool isGrounded = controller.isGrounded;

            bool landedThisFrame = HandleLanding(isGrounded);
            UpdateTimers(isGrounded, dt);
            UpdateWallTimers(isGrounded, dt);

            bool isRecovering = recoveryTimer > 0f;
            if (isWallRunning && jumpBufferTimer > 0f)
            {
                CurrentState = MovementState.WallRunning;
                UpdateWallRun(input, dt);
                return;
            }

            if (TryDetectLedge(input, isGrounded, isRecovering))
            {
                if (isWallRunning)
                {
                    StopWallRun(false);
                }
                return;
            }

            if (isWallRunning || TryStartWallRun(input, isGrounded, isRecovering))
            {
                CurrentState = MovementState.WallRunning;
                UpdateWallRun(input, dt);
                return;
            }

            UpdateCrouchAndSlide(isGrounded, isRecovering, dt);
            UpdateCapsuleHeight();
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
                verticalSpeed = config.groundedVerticalSpeed;
            }

            if (!TryAirWallJump(isGrounded, isRecovering))
            {
                TryJump(isRecovering, landedThisFrame);
            }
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
                if (drop > config.hardLandingDrop)
                {
                    horizontalVelocity *= config.hardLandingSpeedKept;
                    recoveryTimer = config.landingRecoveryTime;
                    HardLanded?.Invoke(fallSpeed);
                }
                else if (fallSpeed > config.landingLossMinFallSpeed)
                {
                    float kept = 1f - config.landingSpeedLoss - Mathf.Max(0f, drop) * config.dropSpeedLossPerMeter;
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

            if (!isSliding && slideCooldownTimer > 0f)
            {
                slideCooldownTimer -= dt;
            }

            if (ledgeCooldownTimer > 0f)
            {
                ledgeCooldownTimer -= dt;
            }

            if (isGrounded)
            {
                coyoteTimer = config.coyoteTime;
            }
            else if (coyoteTimer > 0f)
            {
                coyoteTimer -= dt;
            }

            if (jumpAction.action.WasPressedThisFrame())
            {
                jumpBufferTimer = config.jumpBufferTime;
            }
            else if (jumpBufferTimer > 0f)
            {
                jumpBufferTimer -= dt;
            }
        }

        void UpdateGroundMovement(Vector2 input, Vector3 direction, bool isRecovering, float dt)
        {
            bool isWalking = walkAction.action.IsPressed();
            bool isSprinting = !isCrouching && !isWalking && sprintAction.action.IsPressed() && input.y >= 0f && input.sqrMagnitude > 0.01f;

            float forwardness = Mathf.Clamp01(input.normalized.y / DiagonalThreshold);
            float sprintTarget = config.sprintSpeed * Mathf.Lerp(config.sidewaysSprintMultiplier, 1f, forwardness);

            float targetSpeed;
            if (isCrouching)
            {
                targetSpeed = config.crouchSpeed;
            }
            else if (isSprinting)
            {
                targetSpeed = sprintTarget;
            }
            else if (isWalking)
            {
                targetSpeed = config.walkSpeed;
            }
            else
            {
                targetSpeed = config.runSpeed;
            }

            if (isRecovering)
            {
                targetSpeed *= config.recoverySpeedMultiplier;
            }

            tierSpeed = targetSpeed;
            Vector3 targetVelocity = direction * targetSpeed;

            if (direction == Vector3.zero || Vector3.Angle(horizontalVelocity, targetVelocity) > config.reverseAngle)
            {
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, Vector3.zero, config.groundDeceleration * dt);
            }
            else if (horizontalVelocity.sqrMagnitude < 0.01f)
            {
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, config.groundAcceleration * dt);
            }
            else
            {
                float speed = horizontalVelocity.magnitude;
                float desiredSpeed = targetVelocity.magnitude;
                float speedRatio = Mathf.InverseLerp(config.walkSpeed, config.sprintSpeed, speed);
                float turnRate = Mathf.Lerp(config.walkTurnRate, config.sprintTurnRate, speedRatio) * Mathf.Deg2Rad;

                float speedRate;
                if (desiredSpeed > speed)
                {
                    if (speed >= config.runSpeed)
                    {
                        speedRate = config.sprintBuildAcceleration;
                    }
                    else
                    {
                        speedRate = config.groundAcceleration;
                    }
                }
                else
                {
                    speedRate = config.easeOffDeceleration;
                }

                Vector3 before = horizontalVelocity;
                horizontalVelocity = Vector3.RotateTowards(horizontalVelocity, targetVelocity, turnRate * dt, speedRate * dt);

                float newSpeed = horizontalVelocity.magnitude;
                if (newSpeed > config.runSpeed)
                {
                    float turned = Vector3.Angle(before, horizontalVelocity);
                    float excessTurn = turned - config.freeTurnRate * dt;
                    if (excessTurn > 0f)
                    {
                        float momentum = (newSpeed - config.runSpeed) * Mathf.Exp(-config.turnMomentumLoss * excessTurn / 90f);
                        horizontalVelocity = horizontalVelocity.normalized * (config.runSpeed + momentum);
                    }
                }
            }

            airSpeedLimit = Mathf.Max(config.runSpeed, horizontalVelocity.magnitude);
        }

        void UpdateAirMovement(Vector3 direction, float dt)
        {
            if (direction == Vector3.zero)
            {
                return;
            }

            Vector3 targetVelocity = direction * airSpeedLimit;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, config.airAcceleration * dt);
        }

        void TryJump(bool isRecovering, bool landedThisFrame)
        {
            if (jumpBufferTimer <= 0f || coyoteTimer <= 0f || isRecovering)
            {
                return;
            }

            bool wasSliding = isSliding || slidOffLedge;
            if (isSliding)
            {
                isSliding = false;
                slideCooldownTimer = config.slideCooldown;
            }
            slidOffLedge = false;
            if (CanStandUp())
            {
                isCrouching = false;
            }

            float speed = horizontalVelocity.magnitude;
            float runUp = Mathf.InverseLerp(config.runSpeed, config.sprintSpeed, speed);
            float height = Mathf.Lerp(config.standingJumpHeight, config.sprintJumpHeight, runUp);
            verticalSpeed = Mathf.Sqrt(2f * height * -Gravity);

            float finalSpeed = speed;
            if (!landedThisFrame && !wasSliding && speed > 0.01f)
            {
                float boostCap = tierSpeed * (1f + config.jumpForwardBoost);
                finalSpeed = Mathf.Max(speed, Mathf.Min(speed * (1f + config.jumpForwardBoost), boostCap));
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
                    verticalSpeed *= config.jumpCutMultiplier;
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
                    appliedGravity = baseGravity * config.fallGravityMultiplier;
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
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (isMantling || isLedgeHanging || isWallRunning)
            {
                return;
            }

            if (Mathf.Abs(hit.normal.y) >= 0.3f)
            {
                return;
            }

            float speed = horizontalVelocity.magnitude;
            if (speed < 0.01f)
            {
                return;
            }

            Vector3 wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (wallNormal.sqrMagnitude < 0.01f)
            {
                return;
            }
            wallNormal.Normalize();

            float intoWall = Vector3.Dot(horizontalVelocity / speed, -wallNormal);
            if (intoWall <= 0f)
            {
                return;
            }

            float grazeLimit = 0.5f;
            if (!controller.isGrounded)
            {
                grazeLimit = 0.65f;
            }

            Vector3 alongWall = Vector3.ProjectOnPlane(horizontalVelocity, wallNormal);
            if (intoWall < grazeLimit && alongWall.sqrMagnitude > 0.01f)
            {
                horizontalVelocity = alongWall.normalized * speed;
            }
            else
            {
                horizontalVelocity = alongWall;
            }
        }
    }
}
