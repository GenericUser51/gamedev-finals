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
        WallRunning,
        Rolling
    }

    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        const float DiagonalThreshold = 0.70710678f;

        [SerializeField] MovementConfig config;
        [SerializeField] InputActionReference moveAction;
        [SerializeField] InputActionReference sprintAction;
        [SerializeField] InputActionReference jumpAction;
        [SerializeField] InputActionReference walkAction;
        [SerializeField] InputActionReference crouchAction;

        readonly Collider[] headroomHits = new Collider[8];

        CharacterController controller;
        PlayerMovementState activeState;
        bool movedThisFrame;

        internal GroundedState GroundedState { get; private set; }
        internal AirborneState AirborneState { get; private set; }
        internal CrouchState CrouchState { get; private set; }
        internal SlideState SlideState { get; private set; }
        internal RecoveringState RecoveringState { get; private set; }
        internal WallRunState WallRunState { get; private set; }
        internal LedgeHangState LedgeHangState { get; private set; }
        internal MantleState MantleState { get; private set; }
        internal RollState RollState { get; private set; }

        internal MovementConfig Config => config;
        internal CharacterController Controller => controller;

        internal Vector2 MoveInput;
        internal Vector3 MoveDirection;
        internal bool IsSprintHeld;
        internal bool IsWalkHeld;
        internal bool IsCrouchHeld;
        internal bool WasCrouchPressed;
        internal bool IsJumpHeldInput;
        internal bool WasJumpPressed;
        internal bool LandedThisFrame;

        public Vector3 HorizontalVelocity { get; internal set; }
        public float VerticalSpeed { get; internal set; }
        internal float AirSpeedLimit;
        internal float TierSpeed;
        internal float LastGroundY;
        internal float RecoveryTimer;
        internal float CoyoteTimer;
        internal float JumpBufferTimer;
        internal float SlideCooldownTimer;
        internal float LedgeCooldownTimer;
        internal float RollBufferTimer;
        internal float RollGraceTimer;
        internal bool PendingRoll;
        internal Vector3 PreHardLandingVelocity;
        internal bool IsJumpHeld;
        internal bool WasGrounded;
        internal bool SlidOffLedge;

        public event System.Action<float> Landed;
        public event System.Action<float> HardLanded;
        public event System.Action Jumped;
        public event System.Action SlideStarted;
        public event System.Action LedgeGrabbed;
        public event System.Action Mantled;
        public event System.Action WallJumped;
        public event System.Action Rolled;

        public MovementState CurrentState { get; private set; }
        public float Speed => HorizontalVelocity.magnitude;
        public float RunSpeed => config.runSpeed;
        public float SprintSpeed => config.sprintSpeed;
        public bool IsGrounded => controller != null && controller.enabled && controller.isGrounded;
        public bool IsCrouching => CurrentState == MovementState.Crouching;
        public bool IsSliding => CurrentState == MovementState.Sliding;
        public bool IsLedgeHanging => CurrentState == MovementState.LedgeHanging;
        public bool IsMantling => CurrentState == MovementState.Mantling;
        public bool IsWallRunning => CurrentState == MovementState.WallRunning;
        public bool IsRolling => CurrentState == MovementState.Rolling;
        public float RunAboveWalkRatio => Mathf.InverseLerp(config.walkSpeed, config.runSpeed, Speed);
        public float SprintRatio => Mathf.InverseLerp(config.runSpeed, config.sprintSpeed, Speed);
        public float Gravity => config.Gravity;
        public float FallFovMinSpeed => config.SprintJumpLandingSpeed + 0.5f;
        public float FallFovMaxSpeed => config.MaxRollLandingSpeed;

        public int WallRunSide
        {
            get
            {
                if (WallRunState == null)
                {
                    return 0;
                }
                return WallRunState.WallRunSide;
            }
        }

        public float MantleProgress
        {
            get
            {
                if (MantleState == null)
                {
                    return 0f;
                }
                return MantleState.Progress;
            }
        }

        public float RollProgress
        {
            get
            {
                if (RollState == null)
                {
                    return 0f;
                }
                return RollState.Progress;
            }
        }

        public float WalkRatio
        {
            get
            {
                if (config.walkSpeed <= 0f)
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
                if (config.runSpeed <= 0f)
                {
                    return 0f;
                }
                return Mathf.InverseLerp(0f, config.runSpeed, Speed);
            }
        }

        public float HeightRatio
        {
            get
            {
                if (controller == null)
                {
                    return 1f;
                }
                return Mathf.InverseLerp(config.crouchHeight, config.standingHeight, controller.height);
            }
        }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MovementConfig>();
            }

            GroundedState = new GroundedState(this);
            AirborneState = new AirborneState(this);
            CrouchState = new CrouchState(this);
            SlideState = new SlideState(this);
            RecoveringState = new RecoveringState(this);
            WallRunState = new WallRunState(this);
            LedgeHangState = new LedgeHangState(this);
            MantleState = new MantleState(this);
            RollState = new RollState(this);

            LastGroundY = transform.position.y;
            activeState = GroundedState;
            CurrentState = activeState.StateType;
            activeState.Enter();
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

            ReadInputs();

            if (activeState.UsesCharacterController)
            {
                bool isGrounded = controller.isGrounded;
                LandedThisFrame = HandleLanding(isGrounded);
                UpdateTimers(isGrounded, dt);
                WallRunState.UpdateWallTimers(isGrounded, dt);
            }

            movedThisFrame = false;
            PlayerMovementState before = activeState;
            activeState.Tick(dt);

            if (!movedThisFrame && activeState != before && activeState.UsesCharacterController)
            {
                activeState.Tick(dt);
            }
        }

        internal void SwitchState(PlayerMovementState next)
        {
            if (activeState == next)
            {
                return;
            }

            if (activeState != null)
            {
                activeState.Exit();
            }

            activeState = next;
            CurrentState = activeState.StateType;
            activeState.Enter();
        }

        void ReadInputs()
        {
            MoveInput = moveAction.action.ReadValue<Vector2>();
            Vector3 direction = transform.right * MoveInput.x + transform.forward * MoveInput.y;
            if (direction.sqrMagnitude > 1f)
            {
                direction.Normalize();
            }
            MoveDirection = direction;

            IsSprintHeld = sprintAction.action.IsPressed();
            IsWalkHeld = walkAction.action.IsPressed();
            IsCrouchHeld = crouchAction.action.IsPressed();
            WasCrouchPressed = crouchAction.action.WasPressedThisFrame();
            IsJumpHeldInput = jumpAction.action.IsPressed();
            WasJumpPressed = jumpAction.action.WasPressedThisFrame();
        }

        bool HandleLanding(bool isGrounded)
        {
            bool landedThisFrame = isGrounded && !WasGrounded;
            if (landedThisFrame)
            {
                float fallSpeed = -VerticalSpeed;
                Landed?.Invoke(fallSpeed);

                float drop = LastGroundY - transform.position.y;
                if (drop > config.hardLandingDrop)
                {
                    bool withinRollDrop = drop <= config.rollMaxDrop;
                    if (withinRollDrop && (RollBufferTimer > 0f || WasCrouchPressed))
                    {
                        PendingRoll = true;
                    }
                    else
                    {
                        PreHardLandingVelocity = HorizontalVelocity;
                        HorizontalVelocity *= config.hardLandingSpeedKept;
                        RecoveryTimer = config.landingRecoveryTime;
                        if (withinRollDrop)
                        {
                            RollGraceTimer = config.rollGraceTime;
                        }
                        HardLanded?.Invoke(fallSpeed);
                    }
                }
                else if (drop > config.freeDropHeight)
                {
                    float kept = 1f - (drop - config.freeDropHeight) * config.DropSpeedLossPerMeter;
                    HorizontalVelocity *= Mathf.Clamp01(kept);
                }
            }

            if (isGrounded)
            {
                LastGroundY = transform.position.y;
                SlidOffLedge = false;
            }
            WasGrounded = isGrounded;
            return landedThisFrame;
        }

        void UpdateTimers(bool isGrounded, float dt)
        {
            if (RecoveryTimer > 0f)
            {
                RecoveryTimer -= dt;
            }

            if (!IsSliding && SlideCooldownTimer > 0f)
            {
                SlideCooldownTimer -= dt;
            }

            if (LedgeCooldownTimer > 0f)
            {
                LedgeCooldownTimer -= dt;
            }

            if (isGrounded)
            {
                CoyoteTimer = config.coyoteTime;
            }
            else if (CoyoteTimer > 0f)
            {
                CoyoteTimer -= dt;
            }

            if (WasJumpPressed)
            {
                JumpBufferTimer = config.jumpBufferTime;
            }
            else if (JumpBufferTimer > 0f)
            {
                JumpBufferTimer -= dt;
            }

            if (!isGrounded && WasCrouchPressed)
            {
                RollBufferTimer = config.rollBufferTime;
            }
            else if (RollBufferTimer > 0f)
            {
                RollBufferTimer -= dt;
            }

            if (RollGraceTimer > 0f)
            {
                RollGraceTimer -= dt;
            }
        }

        internal void UpdateGroundMovement(bool isCrouching, bool isRecovering, float dt)
        {
            bool isSprinting = !isCrouching && !IsWalkHeld && IsSprintHeld && MoveInput.y >= 0f && MoveInput.sqrMagnitude > 0.01f;

            float forwardness = Mathf.Clamp01(MoveInput.normalized.y / DiagonalThreshold);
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
            else if (IsWalkHeld)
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

            TierSpeed = targetSpeed;
            Vector3 targetVelocity = MoveDirection * targetSpeed;

            if (MoveDirection == Vector3.zero || Vector3.Angle(HorizontalVelocity, targetVelocity) > config.reverseAngle)
            {
                HorizontalVelocity = Vector3.MoveTowards(HorizontalVelocity, Vector3.zero, config.groundDeceleration * dt);
            }
            else if (HorizontalVelocity.sqrMagnitude < 0.01f)
            {
                HorizontalVelocity = Vector3.MoveTowards(HorizontalVelocity, targetVelocity, config.groundAcceleration * dt);
            }
            else
            {
                float speed = HorizontalVelocity.magnitude;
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

                Vector3 before = HorizontalVelocity;
                HorizontalVelocity = Vector3.RotateTowards(HorizontalVelocity, targetVelocity, turnRate * dt, speedRate * dt);

                float newSpeed = HorizontalVelocity.magnitude;
                if (newSpeed > config.runSpeed)
                {
                    float turned = Vector3.Angle(before, HorizontalVelocity);
                    float excessTurn = turned - config.freeTurnRate * dt;
                    if (excessTurn > 0f)
                    {
                        float momentum = (newSpeed - config.runSpeed) * Mathf.Exp(-config.turnMomentumLoss * excessTurn / 90f);
                        HorizontalVelocity = HorizontalVelocity.normalized * (config.runSpeed + momentum);
                    }
                }
            }

            AirSpeedLimit = Mathf.Max(config.runSpeed, HorizontalVelocity.magnitude);
        }

        internal void UpdateAirMovement(float dt)
        {
            if (MoveDirection == Vector3.zero)
            {
                return;
            }

            Vector3 targetVelocity = MoveDirection * AirSpeedLimit;
            HorizontalVelocity = Vector3.MoveTowards(HorizontalVelocity, targetVelocity, config.airAcceleration * dt);
        }

        internal bool TryGroundJump(bool wasSliding)
        {
            if (JumpBufferTimer <= 0f || CoyoteTimer <= 0f || RecoveryTimer > 0f)
            {
                return false;
            }

            SlidOffLedge = false;

            float speed = HorizontalVelocity.magnitude;
            float runUp = Mathf.InverseLerp(config.runSpeed, config.sprintSpeed, speed);
            float height = Mathf.Lerp(config.standingJumpHeight, config.sprintJumpHeight, runUp);
            VerticalSpeed = Mathf.Sqrt(2f * height * -Gravity);

            float finalSpeed = speed;
            if (!LandedThisFrame && !wasSliding && speed > 0.01f)
            {
                float boostCap = TierSpeed * (1f + config.jumpForwardBoost);
                finalSpeed = Mathf.Max(speed, Mathf.Min(speed * (1f + config.jumpForwardBoost), boostCap));
                HorizontalVelocity *= finalSpeed / speed;
            }

            AirSpeedLimit = Mathf.Max(AirSpeedLimit, finalSpeed);
            IsJumpHeld = true;
            JumpBufferTimer = 0f;
            CoyoteTimer = 0f;
            Jumped?.Invoke();
            return true;
        }

        internal void UpdateJumpCut()
        {
            if (IsJumpHeld && (!IsJumpHeldInput || VerticalSpeed <= 0f))
            {
                if (VerticalSpeed > 0f)
                {
                    VerticalSpeed *= config.jumpCutMultiplier;
                }
                IsJumpHeld = false;
            }
        }

        internal void ApplyGravityAndMove(bool isGrounded, float dt)
        {
            float startVerticalSpeed = VerticalSpeed;
            if (!isGrounded || VerticalSpeed > 0f)
            {
                float baseGravity = Gravity;
                float appliedGravity;
                if (VerticalSpeed > 0f)
                {
                    appliedGravity = baseGravity;
                }
                else
                {
                    appliedGravity = baseGravity * config.fallGravityMultiplier;
                }
                VerticalSpeed += appliedGravity * dt;
            }
            float averageVerticalSpeed = (startVerticalSpeed + VerticalSpeed) * 0.5f;

            Vector3 velocity = HorizontalVelocity + Vector3.up * averageVerticalSpeed;
            CollisionFlags flags = controller.Move(velocity * dt);
            movedThisFrame = true;

            if ((flags & CollisionFlags.Above) != 0 && VerticalSpeed > 0f)
            {
                VerticalSpeed = 0f;
            }
        }

        internal void SetCapsuleHeight(float targetHeight)
        {
            if (controller == null)
            {
                return;
            }

            if (targetHeight > controller.height + 0.001f && !CanStandUp())
            {
                targetHeight = config.crouchHeight;
            }

            if (Mathf.Abs(controller.height - targetHeight) > 0.001f)
            {
                controller.height = targetHeight;
                controller.center = new Vector3(0f, targetHeight * 0.5f + controller.skinWidth, 0f);
            }
        }

        internal bool CanStandUp()
        {
            float radius = controller.radius * 0.9f;
            Vector3 bottom = transform.position + Vector3.up * (config.crouchHeight + radius + controller.skinWidth);
            Vector3 top = transform.position + Vector3.up * (config.standingHeight - radius + controller.skinWidth);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, headroomHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (headroomHits[i] != controller)
                {
                    return false;
                }
            }
            return true;
        }

        internal void MarkMoved() { movedThisFrame = true; }
        internal void NotifyJumped() { Jumped?.Invoke(); }
        internal void NotifySlideStarted() { SlideStarted?.Invoke(); }
        internal void NotifyLedgeGrabbed() { LedgeGrabbed?.Invoke(); }
        internal void NotifyMantled() { Mantled?.Invoke(); }
        internal void NotifyWallJumped() { WallJumped?.Invoke(); }
        internal void NotifyRolled() { Rolled?.Invoke(); }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (IsMantling || IsLedgeHanging || IsWallRunning)
            {
                return;
            }

            if (Mathf.Abs(hit.normal.y) >= 0.3f)
            {
                return;
            }

            float speed = HorizontalVelocity.magnitude;
            if (speed < 0.01f)
            {
                return;
            }

            Vector3 hitNormal = new Vector3(hit.normal.x, 0f, hit.normal.z);
            if (hitNormal.sqrMagnitude < 0.01f)
            {
                return;
            }
            hitNormal.Normalize();

            float intoWall = Vector3.Dot(HorizontalVelocity / speed, -hitNormal);
            if (intoWall <= 0f)
            {
                return;
            }

            float grazeLimit = 0.5f;
            if (!controller.isGrounded)
            {
                grazeLimit = 0.65f;
            }

            Vector3 alongWall = Vector3.ProjectOnPlane(HorizontalVelocity, hitNormal);
            if (intoWall < grazeLimit && alongWall.sqrMagnitude > 0.01f)
            {
                HorizontalVelocity = alongWall.normalized * speed;
            }
            else
            {
                HorizontalVelocity = alongWall;
            }
        }
    }
}
