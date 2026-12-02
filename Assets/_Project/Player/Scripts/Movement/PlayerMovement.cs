using System;
using UnityEngine;

namespace Showrunner.Player
{
    public enum MovementStateId : byte { Ground, Air, Slide, WallRun, Mantle, Vault, Roll }

    public enum JumpKind : byte { Ground, Coyote, Slide, Wall, Double }

    public enum LandingKind : byte { Normal, Hard, Roll }

    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputState))]
    [DefaultExecutionOrder(MovementOrder.Movement)]
    public class PlayerMovement : MonoBehaviour
    {
        public const float TickRate = 60f;
        const float TickDelta = 1f / TickRate;
        const int MaxTicksPerFrame = 6;
        const float JumpGroundIgnoreTime = 0.1f;
        const float SnapDistance = 0.5f;
        const float CrouchHeightRatio = 0.55f;
        const float CrouchTransitionTime = 0.12f;

        [SerializeField] MovementProfile profile;
        [SerializeField] Transform viewRoot;
        [SerializeField] LayerMask collisionLayers = ~0;

        public PlayerPose Pose => new PlayerPose
        {
            State = State,
            Grounded = IsGrounded,
            Crouched = IsCrouched,
            WallSide = (sbyte)WallSide,
            Velocity = velocity,
            Progress = Progress,
            Anchor = Anchor,
            AnchorNormal = AnchorNormal,
        };

        public Transform ViewRoot => viewRoot;

        public event Action<MovementStateId, MovementStateId> StateChanged;
        public event Action<JumpKind> Jumped;
        public event Action<float, LandingKind> Landed;
        public event Action Teleported;

        internal MovementProfile Profile => profile;
        internal MovementStateId State => current.Id;
        internal float TimeInState { get; private set; }
        internal Vector3 HorizontalVelocity => MovementUtility.Flat(velocity);
        internal float HorizontalSpeed => HorizontalVelocity.magnitude;
        internal bool IsGrounded { get; private set; }
        internal Vector3 GroundNormal { get; private set; } = Vector3.up;
        internal bool IsCrouched { get; private set; }
        internal bool IsTraversing => State == MovementStateId.Mantle || State == MovementStateId.Vault;
        internal LayerMask CollisionLayers => collisionLayers;

        internal int WallSide { get; set; }
        internal float Progress { get; set; }
        internal Vector3 Anchor { get; set; }
        internal Vector3 AnchorNormal { get; set; }

        internal Vector3 velocity;
        internal CharacterController Controller { get; private set; }
        internal Vector2 MoveInput { get; private set; }
        internal Vector3 WishDirection { get; private set; }
        internal bool CrouchHeld { get; private set; }
        internal bool CrouchPressed { get; private set; }
        internal bool JumpBuffered => jumpBufferTimer > 0f;
        internal bool CanCoyoteJump => SimTime - lastSupportedTime <= profile.inputForgiveness;
        internal int AirJumpsLeft { get; set; }
        internal float SimTime { get; private set; }
        internal float LastCrouchPressTime { get; private set; } = float.NegativeInfinity;
        internal Vector3 Forward => MovementUtility.Flat(transform.forward).normalized;
        internal Vector3 Feet => MovementUtility.Feet(Controller);
        internal float RecentHorizontalSpeed =>
            SimTime - recentSpeedTime <= Mathf.Max(profile.inputForgiveness, 0.12f)
                ? Mathf.Max(HorizontalSpeed, recentSpeed)
                : HorizontalSpeed;

        internal float WishSpeed
        {
            get
            {
                if (WishDirection == Vector3.zero) return 0f;
                float top = IsCrouched && IsGrounded ? profile.CrouchSpeed : profile.runSpeed;
                return input.analogMovement ? top * Mathf.Clamp01(MoveInput.magnitude) : top;
            }
        }

        PlayerInputState input;
        MovementState[] states;
        MovementState current;

        float accumulator;
        float jumpBufferTimer;
        float groundIgnoreTimer;
        float lastSupportedTime = float.NegativeInfinity;
        float recentSpeed;
        float recentSpeedTime = float.NegativeInfinity;
        bool crouchPressLatched;

        float standingHeight;
        float feetOffset;
        float minWalkableNormalY;

        Vector3 prevTickPosition, lastTickPosition;

        void Awake()
        {
            Controller = GetComponent<CharacterController>();
            input = GetComponent<PlayerInputState>();
            if (profile == null) profile = ScriptableObject.CreateInstance<MovementProfile>();

            standingHeight = Controller.height;
            feetOffset = MovementUtility.FeetOffset(Controller);
            minWalkableNormalY = Mathf.Cos(Controller.slopeLimit * Mathf.Deg2Rad);

            states = new MovementState[]
            {
                new GroundState(this), new AirState(this), new SlideState(this), new WallRunState(this),
                new MantleState(this), new VaultState(this), new RollState(this),
            };
            current = states[(int)MovementStateId.Air];
            AirJumpsLeft = profile.airJumps;
            prevTickPosition = lastTickPosition = transform.position;
        }

        void OnEnable() => prevTickPosition = lastTickPosition = transform.position;

        void OnDisable()
        {
            if (viewRoot != null) viewRoot.localPosition = Vector3.zero;
            accumulator = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (input.ConsumeJumpPress()) jumpBufferTimer = Mathf.Max(profile.inputForgiveness, TickDelta);
            if (input.ConsumeCrouchPress()) crouchPressLatched = true;

            accumulator += dt;
            int ticks = 0;
            while (accumulator >= TickDelta && ticks < MaxTicksPerFrame)
            {
                Tick(TickDelta);
                accumulator -= TickDelta;
                ticks++;
            }
            if (ticks == MaxTicksPerFrame) accumulator = Mathf.Min(accumulator, TickDelta);

            InterpolateView();
        }

        void Tick(float dt)
        {
            prevTickPosition = transform.position;
            SimTime += dt;
            TimeInState += dt;
            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - dt);
            groundIgnoreTimer = Mathf.Max(0f, groundIgnoreTimer - dt);

            ReadInput();
            ProbeGround();
            UpdateStance(dt);
            if (IsGrounded && IsSupportedState(State)) lastSupportedTime = SimTime;

            float speed = HorizontalSpeed;
            float memoryWindow = Mathf.Max(profile.inputForgiveness, 0.12f);
            if (speed >= recentSpeed || SimTime - recentSpeedTime > memoryWindow)
            {
                recentSpeed = speed;
                recentSpeedTime = SimTime;
            }

            current.Tick(dt);
            if (current.UsesPhysicsMove) Move(dt);

            lastTickPosition = transform.position;
        }

        void ReadInput()
        {
            MoveInput = input.move;
            WishDirection = MovementUtility.WishDirection(transform, MoveInput);
            CrouchHeld = input.crouch;
            CrouchPressed = crouchPressLatched;
            crouchPressLatched = false;
            if (CrouchPressed) LastCrouchPressTime = SimTime;
        }

        void ProbeGround()
        {
            bool found = CastDown(Controller.skinWidth + 0.08f, out RaycastHit hit);
            IsGrounded = found && groundIgnoreTimer <= 0f && velocity.y <= 0.01f;
            GroundNormal = IsGrounded ? hit.normal : Vector3.up;
        }

        bool CastDown(float distance, out RaycastHit hit)
        {
            CharacterController cc = Controller;
            float castRadius = cc.radius * 0.9f;
            Vector3 origin = Feet + Vector3.up * cc.radius;
            bool found = MovementUtility.SphereCast(cc, origin, castRadius, Vector3.down, cc.radius - castRadius + distance,
                                                    collisionLayers, out hit) && hit.normal.y >= minWalkableNormalY;
            if (found) hit.distance -= cc.radius - castRadius;
            return found;
        }

        void Move(float dt)
        {
            bool onGround = IsGrounded && velocity.y <= 0f;
            Vector3 motion = onGround ? AlongGround(HorizontalVelocity) : velocity;
            Controller.Move(motion * dt);
            if (onGround && CastDown(SnapDistance, out RaycastHit hit) && hit.distance > 0.001f)
                Controller.Move(Vector3.down * hit.distance);
        }

        Vector3 AlongGround(Vector3 horizontal) =>
            horizontal - Vector3.up * (Vector3.Dot(horizontal, GroundNormal) / GroundNormal.y);

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Vector3 n = hit.normal;
            if (n.y >= minWalkableNormalY) return;
            bool wall = n.y > -0.7f;
            if (wall && hit.point.y <= Feet.y + Controller.stepOffset + 0.01f) return;
            float into = Vector3.Dot(velocity, n);
            if (into < 0f) velocity -= n * into;
        }

        static bool IsSupportedState(MovementStateId id) =>
            id == MovementStateId.Ground || id == MovementStateId.Slide || id == MovementStateId.Roll;

        internal void ApplyFriction(float friction, float dt)
        {
            float speed = HorizontalSpeed;
            if (speed < 0.001f) return;
            float drop = Mathf.Max(speed, profile.StopSpeed) * friction * dt;
            float scale = Mathf.Max(speed - drop, 0f) / speed;
            velocity.x *= scale;
            velocity.z *= scale;
        }

        internal void Accelerate(float wishSpeed, float accelerate, float dt)
        {
            if (WishDirection == Vector3.zero) return;
            float add = wishSpeed - Vector3.Dot(HorizontalVelocity, WishDirection);
            if (add <= 0f) return;
            velocity += WishDirection * Mathf.Min(accelerate * wishSpeed * dt, add);
        }

        internal void AirAccelerate(float dt)
        {
            Vector3 wish = WishDirection;
            if (wish == Vector3.zero) return;

            Vector3 horizontal = HorizontalVelocity;
            float prevSpeed = horizontal.magnitude;
            float wishSpeed = WishSpeed;
            float add = wishSpeed - Vector3.Dot(horizontal, wish);
            if (add <= 0f) return;

            Vector3 next = horizontal + wish * Mathf.Min(profile.AirAcceleration * dt, add);
            float cap = Mathf.Max(prevSpeed, wishSpeed);
            float nextSpeed = next.magnitude;
            if (nextSpeed > cap && nextSpeed > 0.001f) next *= cap / nextSpeed;

            velocity.x = next.x;
            velocity.z = next.z;
        }

        internal void LimitSpeed()
        {
            float speed = HorizontalSpeed;
            if (speed <= profile.MaxSpeed) return;
            float scale = profile.MaxSpeed / speed;
            velocity.x *= scale;
            velocity.z *= scale;
        }

        internal void ApplyGravity(float dt) =>
            velocity.y = Mathf.Max(velocity.y - profile.Gravity * dt, -profile.TerminalFallSpeed);

        internal void Jump(float upSpeed, JumpKind kind)
        {
            velocity.y = upSpeed;
            jumpBufferTimer = 0f;
            lastSupportedTime = float.NegativeInfinity;
            groundIgnoreTimer = JumpGroundIgnoreTime;
            IsGrounded = false;
            Jumped?.Invoke(kind);
        }

        internal void ClearJumpBuffer() => jumpBufferTimer = 0f;

        internal void MarkSupported() => lastSupportedTime = SimTime;

        internal void MoveFeetTo(Vector3 feet) => Controller.Move(feet - Feet);

        internal bool FindWall(Vector3 direction, float reach, out RaycastHit hit)
        {
            Vector3 chest = Feet + Vector3.up * (Controller.height * 0.6f);
            float probe = Controller.radius * 0.5f;
            return MovementUtility.SphereCast(Controller, chest, probe, direction, Controller.radius - probe + reach,
                                              collisionLayers, out hit) &&
                   Mathf.Abs(hit.normal.y) <= 0.26f &&
                   !NoWallRun.On(hit.collider);
        }

        internal bool GroundWithin(float distance) => CastDown(distance, out _);

        internal MovementState GetState(MovementStateId id) => states[(int)id];

        internal bool TryEnter(MovementStateId id)
        {
            if (!states[(int)id].CanEnter()) return false;
            SetState(id);
            return true;
        }

        internal void SetState(MovementStateId id)
        {
            MovementState next = states[(int)id];
            if (next == current) return;
            MovementStateId from = current.Id;
            current.Exit(id);
            current = next;
            TimeInState = 0f;
            WallSide = 0;
            Progress = 0f;
            Anchor = AnchorNormal = Vector3.zero;
            if (id != MovementStateId.Air) AirJumpsLeft = profile.airJumps;
            next.Enter(from);
            StateChanged?.Invoke(from, id);
        }

        internal void RaiseLanded(float impactSpeed, LandingKind kind) => Landed?.Invoke(impactSpeed, kind);

        void UpdateStance(float dt)
        {
            bool want = State == MovementStateId.Slide || State == MovementStateId.Roll ||
                        (CrouchHeld && State != MovementStateId.WallRun && !IsTraversing);
            float crouchHeight = Mathf.Clamp(standingHeight * CrouchHeightRatio, Controller.radius * 2f + 0.01f, standingHeight);
            if (!want && Controller.height < standingHeight - 0.001f && !CanStandUp()) want = true;
            IsCrouched = want;

            float target = want ? crouchHeight : standingHeight;
            if (Mathf.Approximately(Controller.height, target)) return;
            float rate = (standingHeight - crouchHeight) / CrouchTransitionTime;
            SetHeight(Mathf.MoveTowards(Controller.height, target, rate * dt));
        }

        void SetHeight(float height)
        {
            Controller.height = height;
            Vector3 center = Controller.center;
            center.y = feetOffset + height * 0.5f;
            Controller.center = center;
        }

        bool CanStandUp() =>
            MovementUtility.IsCapsuleClear(Controller, Feet, standingHeight, 0.1f, collisionLayers);

        void InterpolateView()
        {
            if (viewRoot == null) return;
            float alpha = Mathf.Clamp01(accumulator / TickDelta);
            Vector3 sinceTick = transform.position - lastTickPosition;
            Vector3 view = Vector3.Lerp(prevTickPosition, lastTickPosition, alpha) + sinceTick;
            viewRoot.localPosition = transform.InverseTransformVector(view - transform.position);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = Controller.enabled;
            Controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            Controller.enabled = wasEnabled;
            Physics.SyncTransforms();

            SetState(MovementStateId.Air);
            velocity = Vector3.zero;
            IsGrounded = false;
            jumpBufferTimer = 0f;
            lastSupportedTime = float.NegativeInfinity;
            recentSpeed = 0f;
            recentSpeedTime = float.NegativeInfinity;
            AirJumpsLeft = profile.airJumps;
            foreach (MovementState state in states) state.Reset();
            accumulator = 0f;
            prevTickPosition = lastTickPosition = position;
            if (viewRoot != null) viewRoot.localPosition = Vector3.zero;
            Teleported?.Invoke();
        }
    }
}
