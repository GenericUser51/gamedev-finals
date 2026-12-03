using UnityEngine;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(MovementOrder.Camera)]
    public class PlayerCamera : MonoBehaviour
    {
        const float ImpulseToPeak = 1.74f;
        const float MaxSpringStep = 1f / 120f;

        [SerializeField] Transform cameraRoot;

        [SerializeField] float footstepDip = 0.04f;
        [SerializeField] float footstepSway = 0.02f;
        [Range(0f, 1f)] [SerializeField] float walkBobStrength = 0.5f;
        [Range(0f, 0.6f)] [SerializeField] float stepVariation = 0.25f;
        [SerializeField] float walkStepRate = 1.8f;
        [SerializeField] float sprintStepRate = 2.8f;
        [SerializeField] float headDrift = 0.012f;
        [SerializeField] float bobFadeTime = 0.15f;

        [SerializeField] float walkStrafeLean = 0.75f;
        [SerializeField] float sprintStrafeLean = 3f;
        [SerializeField] float sprintTurnLean = 1f;
        [SerializeField] float maxTurnLean = 3f;
        [SerializeField] float slideLean = 6f;
        [SerializeField] float slideSteerLean = 3f;
        [SerializeField] float wallRunLean = 12f;
        [SerializeField] float leanSmoothTime = 0.12f;

        [SerializeField] float landingDip = 0.011f;
        [SerializeField] float maxLandingDip = 0.15f;
        [SerializeField] float minLandingSpeed = 3f;
        [SerializeField] float landingPitch = 0.22f;
        [SerializeField] float maxLandingPitch = 3f;
        [SerializeField] float jumpPitch = 1.5f;
        [SerializeField] float vaultDip = 0.06f;
        [SerializeField] float vaultPitch = 9f;
        [SerializeField] float mantleGrabDip = 0.1f;
        [SerializeField] float springFrequency = 3.4f;
        [Range(0.1f, 1f)] [SerializeField] float springDamping = 0.45f;

        [SerializeField] float mantleLift = 0.06f;
        [SerializeField] bool rollFlip = true;

        [Tooltip("How fast the eye catches up after stepping up/down a curb or stair (1/s). 0 disables step smoothing.")]
        [Min(0f)] [SerializeField] float stepSmoothRate = 14f;
        [Tooltip("Largest height jump treated as a step; anything bigger (teleport, respawn) snaps.")]
        [Min(0f)] [SerializeField] float maxStepSmooth = 0.6f;
        [Tooltip("Steepest ground slope (rise per metre) followed directly instead of smoothed.")]
        [Min(0f)] [SerializeField] float slopeAllowance = 1.2f;

        public Transform CameraRoot => cameraRoot;
        public float StandingEyeHeight => standingEyeHeight;
        public float StepPhase => stepPhase;

        struct Spring
        {
            public float Value, Velocity;

            public void Step(float frequency, float damping, float dt)
            {
                float omega = 2f * Mathf.PI * frequency;
                Velocity += (-omega * omega * Value - 2f * damping * omega * Velocity) * dt;
                Value += Velocity * dt;
                if (Mathf.Abs(Value) < 1e-4f && Mathf.Abs(Velocity) < 1e-3f) Value = Velocity = 0f;
            }
        }

        PlayerMovement movement;
        PlayerLook look;
        PlayerInputState input;
        CharacterController body;

        float standingEyeHeight, standingHeight;
        float stepPhase, driftTime;
        float stepDipScale = 1f, stepSwayScale = 1f;
        float bobWeight, bobWeightVelocity;
        float lean, leanVelocity, turnRate, lastYaw;
        Spring dip, pitchKick;
        float stepSmooth, lastBaseY;
        bool stepTracking;

        void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            look = GetComponent<PlayerLook>();
            input = GetComponent<PlayerInputState>();
            body = GetComponent<CharacterController>();
            standingHeight = body.height;
            standingEyeHeight = cameraRoot != null ? cameraRoot.localPosition.y : standingHeight * 0.9f;
            lastYaw = transform.eulerAngles.y;
        }

        void OnEnable()
        {
            movement.Jumped += OnJumped;
            movement.Landed += OnLanded;
            movement.StateChanged += OnStateChanged;
        }

        void OnDisable()
        {
            movement.Jumped -= OnJumped;
            movement.Landed -= OnLanded;
            movement.StateChanged -= OnStateChanged;
            dip = pitchKick = default;
            bobWeight = bobWeightVelocity = lean = leanVelocity = 0f;
            stepSmooth = 0f;
            stepTracking = false;
            if (cameraRoot == null) return;
            cameraRoot.localPosition = Vector3.up * standingEyeHeight;
            cameraRoot.localRotation = Quaternion.identity;
        }

        void OnJumped(JumpKind kind) => KickPitch(-jumpPitch);

        void OnLanded(float impact, LandingKind kind)
        {
            if (kind != LandingKind.Roll && impact >= minLandingSpeed)
            {
                Dip(Mathf.Min(impact * landingDip, maxLandingDip));
                KickPitch(Mathf.Min((impact - minLandingSpeed) * landingPitch, maxLandingPitch));
            }
        }

        void OnStateChanged(MovementStateId from, MovementStateId to)
        {
            if (to == MovementStateId.Vault)
            {
                Dip(vaultDip);
                KickPitch(vaultPitch);
            }
            else if (to == MovementStateId.Mantle)
            {
                Dip(mantleGrabDip);
            }
        }

        void Dip(float amount) => dip.Value -= amount;

        void KickPitch(float degrees) =>
            pitchKick.Velocity += degrees * 2f * Mathf.PI * springFrequency * ImpulseToPeak;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (cameraRoot == null || dt <= 0f) return;

            PlayerPose pose = movement.Pose;
            float runSpeed = movement.Profile != null ? movement.Profile.runSpeed : 9f;
            float speed = pose.HorizontalSpeed;
            Vector2 move = input != null ? input.move : Vector2.zero;

            bool stepping = pose.Grounded && pose.State == MovementStateId.Ground && speed > 0.5f;
            float speedFactor = Mathf.Clamp(speed / runSpeed, 0f, 1.2f);
            float strength = Mathf.Max(speedFactor, walkBobStrength * Mathf.Clamp01(speed / (runSpeed * 0.5f)));
            bobWeight = Mathf.SmoothDamp(bobWeight, stepping ? strength : 0f, ref bobWeightVelocity, bobFadeTime);
            if (stepping) AdvanceSteps(Mathf.Lerp(walkStepRate, sprintStepRate, Mathf.Clamp01(speedFactor)), dt);

            driftTime += dt * 0.5f;
            float driftX = (Mathf.PerlinNoise(driftTime, 0.3f) - 0.5f) * 2f * headDrift * bobWeight;
            float driftY = (Mathf.PerlinNoise(0.7f, driftTime + 11f) - 0.5f) * 2f * headDrift * bobWeight;
            float footfall = Squared(Mathf.Sin(Mathf.Repeat(stepPhase, Mathf.PI)));
            float stepY = -footfall * footstepDip * stepDipScale * bobWeight + driftY;
            float stepX = Mathf.Sin(stepPhase) * footstepSway * stepSwayScale * bobWeight + driftX;

            float yaw = transform.eulerAngles.y;
            turnRate = Mathf.Lerp(turnRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, 1f - Mathf.Exp(-10f * dt));
            lastYaw = yaw;
            lean = Mathf.SmoothDamp(lean, TargetLean(pose, move.x, speed, runSpeed), ref leanVelocity, leanSmoothTime);

            float mantleY = pose.State == MovementStateId.Mantle ? mantleLift * Mathf.Sin(Mathf.PI * pose.Progress) : 0f;
            float roll = rollFlip && pose.State == MovementStateId.Roll ? 360f * MovementUtility.SmootherStep(pose.Progress) : 0f;

            // Sub-step the springs so a frame hitch can't push the explicit integrator unstable.
            int springSteps = Mathf.CeilToInt(dt / MaxSpringStep);
            float springDt = dt / springSteps;
            for (int i = 0; i < springSteps; i++)
            {
                dip.Step(springFrequency, springDamping, springDt);
                pitchKick.Step(springFrequency, springDamping, springDt);
            }

            UpdateStepSmoothing(pose, speed, dt);

            float eyeHeight = standingEyeHeight - (standingHeight - body.height);
            cameraRoot.localPosition = new Vector3(stepX, eyeHeight + stepY + mantleY + dip.Value + stepSmooth, 0f);
            float pitch = (look != null ? look.Pitch : 0f) + pitchKick.Value + roll;
            cameraRoot.localRotation = Quaternion.Euler(pitch, 0f, lean);
        }

        // The CharacterController pops up curbs/stairs (stepOffset) and snaps down to the ground
        // in a single tick. Absorb the part of each grounded height change that a walkable slope
        // can't explain, then let the eye ease back so steps read as a smooth glide, not a jolt.
        void UpdateStepSmoothing(in PlayerPose pose, float speed, float dt)
        {
            Transform parent = cameraRoot.parent;
            float baseY = parent != null ? parent.position.y : transform.position.y;
            bool grounded = pose.Grounded &&
                            (pose.State == MovementStateId.Ground || pose.State == MovementStateId.Slide);

            if (stepSmoothRate <= 0f)
            {
                stepSmooth = 0f;
            }
            else if (grounded && stepTracking)
            {
                float rise = baseY - lastBaseY;
                if (Mathf.Abs(rise) > maxStepSmooth)
                {
                    stepSmooth = 0f;
                }
                else
                {
                    float excess = Mathf.Abs(rise) - (speed * dt * slopeAllowance + 0.002f);
                    if (excess > 0f) stepSmooth -= Mathf.Sign(rise) * excess;
                }
            }

            stepSmooth = Mathf.Clamp(stepSmooth, -maxStepSmooth, maxStepSmooth);
            stepSmooth *= Mathf.Exp(-stepSmoothRate * dt);
            lastBaseY = baseY;
            stepTracking = grounded;
        }

        void AdvanceSteps(float stepsPerSecond, float dt)
        {
            float before = stepPhase;
            stepPhase += Mathf.PI * stepsPerSecond * dt;
            if (Mathf.Floor(stepPhase / Mathf.PI) != Mathf.Floor(before / Mathf.PI))
            {
                stepDipScale = 1f + Random.Range(-stepVariation, stepVariation);
                stepSwayScale = 1f + Random.Range(-stepVariation, stepVariation);
            }
            stepPhase = Mathf.Repeat(stepPhase, 2f * Mathf.PI);
        }

        float TargetLean(in PlayerPose pose, float strafe, float speed, float runSpeed)
        {
            strafe = Mathf.Clamp(strafe, -1f, 1f);
            switch (pose.State)
            {
                case MovementStateId.WallRun:
                    return pose.WallSide * wallRunLean;
                case MovementStateId.Slide:
                    float slideFull = runSpeed * 0.7f;
                    float slideWeight = slideFull > 0f ? Mathf.Clamp01(speed / slideFull) : 1f;
                    return (-slideLean - strafe * slideSteerLean) * slideWeight;
                case MovementStateId.Ground:
                    if (speed < runSpeed * 0.75f) return -strafe * walkStrafeLean;
                    float turnLean = Mathf.Clamp(turnRate * sprintTurnLean / 100f, -maxTurnLean, maxTurnLean);
                    return -strafe * sprintStrafeLean - turnLean;
                case MovementStateId.Air:
                    return -strafe * walkStrafeLean;
                default:
                    return 0f;
            }
        }

        static float Squared(float x) => x * x;
    }
}
