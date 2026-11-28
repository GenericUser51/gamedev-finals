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

        [SerializeField] InputActionReference moveAction;
        [SerializeField] InputActionReference sprintAction;
        [SerializeField] InputActionReference jumpAction;
        [SerializeField] InputActionReference walkAction;
        [SerializeField] InputActionReference crouchAction;

        [SerializeField, Min(0f)] float walkSpeed = 3.2f;
        [SerializeField, Min(0f)] float runSpeed = 6.5f;
        [SerializeField, Min(0f)] float sprintSpeed = 9.8f;
        [SerializeField, Range(0f, 1f)] float sidewaysSprintMultiplier = 0.75f;

        [SerializeField, Min(0.1f)] float standingJumpHeight = 1.6f;
        [SerializeField, Min(0.1f)] float sprintJumpHeight = 1.9f;
        [SerializeField, Min(0.05f)] float jumpApexTime = 0.34f;
        [SerializeField, Min(1f)] float fallGravityMultiplier = 1.35f;
        [SerializeField, Range(0f, 1f)] float jumpCutMultiplier = 0.5f;
        [SerializeField, Range(0f, 1f)] float jumpForwardBoost = 0.15f;
        [SerializeField] float groundedVerticalSpeed = -4f;

        [SerializeField, Min(0f)] float groundAcceleration = 24f;
        [SerializeField, Min(0f)] float groundDeceleration = 30f;
        [SerializeField, Min(0f)] float sprintBuildAcceleration = 5f;
        [SerializeField, Min(0f)] float easeOffDeceleration = 5.5f;
        [SerializeField, Min(0f)] float turnMomentumLoss = 0.25f;
        [SerializeField, Min(0f)] float freeTurnRate = 90f;
        [SerializeField, Min(0f)] float airAcceleration = 14f;

        [SerializeField, Min(0f)] float walkTurnRate = 720f;
        [SerializeField, Min(0f)] float sprintTurnRate = 360f;
        [SerializeField, Range(90f, 180f)] float reverseAngle = 120f;

        [SerializeField, Min(0f)] float hardLandingDrop = 4f;
        [SerializeField, Range(0f, 1f)] float hardLandingSpeedKept = 0.5f;
        [SerializeField, Min(0f)] float landingRecoveryTime = 0.25f;
        [SerializeField, Range(0f, 1f)] float recoverySpeedMultiplier = 0.5f;
        [SerializeField, Range(0f, 1f)] float landingSpeedLoss = 0f;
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
        bool isJumpHeld;
        bool wasGrounded;

        public event System.Action<float> Landed;
        public event System.Action<float> HardLanded;
        public event System.Action Jumped;

        public MovementState CurrentState { get; private set; }
        public float Speed => horizontalVelocity.magnitude;
        public float RunSpeed => runSpeed;
        public float SprintSpeed => sprintSpeed;
        public float VerticalSpeed => verticalSpeed;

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
        public bool IsGrounded => controller != null && controller.enabled && controller.isGrounded;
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
            if (dt <= 0f)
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
                verticalSpeed = groundedVerticalSpeed;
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
                    float excessTurn = turned - freeTurnRate * dt;
                    if (excessTurn > 0f)
                    {
                        float momentum = (newSpeed - runSpeed) * Mathf.Exp(-turnMomentumLoss * excessTurn / 90f);
                        horizontalVelocity = horizontalVelocity.normalized * (runSpeed + momentum);
                    }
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

            bool wasSliding = isSliding || slidOffLedge;
            if (isSliding)
            {
                isSliding = false;
                slideCooldownTimer = slideCooldown;
            }
            slidOffLedge = false;
            if (CanStandUp())
            {
                isCrouching = false;
            }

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
