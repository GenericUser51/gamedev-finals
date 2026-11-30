using StarterAssets;
using UnityEngine;

/// <summary>
/// Camera bob for the Starter Assets FirstPersonController. Put it on PlayerCapsule.
///
/// Moving:   a dip on each footstep plus a gentle side-to-side sway, quicker and stronger the faster you go.
///           Fades out smoothly when you stop, jump, slide, wall run or mantle.
/// Mantling: the camera dips as you catch the ledge, lifts with the pull-up, then settles.
/// Landing:  the camera dips on landing, more for bigger drops, and springs back with a slight bounce.
///
/// Offsets PlayerCameraRoot (the Cinemachine follow target) on top of where other scripts put it
/// (e.g. FirstPersonCrouchSlide lowering it while crouched), so they don't fight.
/// </summary>
[RequireComponent(typeof(FirstPersonController))]
[DefaultExecutionOrder(55)] // after the movement scripts have updated this frame
public class FirstPersonCameraBob : MonoBehaviour
{
    [Header("Footsteps")]
    [Tooltip("How far the camera dips on each step at sprint speed (m).")]
    [SerializeField] float footstepDip = 0.08f;
    [Tooltip("How far the camera sways side to side at sprint speed (m).")]
    [SerializeField] float footstepSway = 0.04f;
    [Tooltip("How strong the bob is at walking speed, as a share of the sprint bob (0-1). Without this it would scale " +
             "with speed alone and be faint when walking.")]
    [Range(0f, 1f)] [SerializeField] float walkBobStrength = 0.75f;    [Tooltip("How much each step's dip and sway randomly differ from the last (0.25 = up to 25% bigger or smaller), " +
             "so the bob doesn't repeat exactly. 0 = every step identical.")]
    [Range(0f, 0.6f)] [SerializeField] float stepVariation = 0.25f;
    [Tooltip("How much each step's timing randomly differs (0.08 = up to 8% quicker or slower).")]
    [Range(0f, 0.3f)] [SerializeField] float stepTimingVariation = 0.08f;
    [Tooltip("A slow, wandering drift of the camera on top of the steps while moving (m), like natural head movement.")]
    [SerializeField] float headDrift = 0.012f;
    [Tooltip("How quickly the head drift wanders (cycles per second, roughly).")]
    [SerializeField] float headDriftSpeed = 0.5f;
    [Tooltip("Steps per second when walking slowly.")]
    [SerializeField] float slowStepRate = 1.8f;
    [Tooltip("Steps per second at sprint speed.")]
    [SerializeField] float sprintStepRate = 2.8f;
    [Tooltip("Below this speed (m/s) there is no bob.")]
    [SerializeField] float minSpeed = 0.5f;
    [Tooltip("How quickly the bob fades in and out when you start/stop moving (sec).")]
    [SerializeField] float fadeTime = 0.15f;

    [Header("Mantle")]
    [Tooltip("How far the camera dips when you catch a ledge (m).")]
    [SerializeField] float mantleGrabDip = 0.15f;
    [Tooltip("How far the camera lifts during the pull-up (m).")]
    [SerializeField] float mantlePullLift = 0.06f;
    [Tooltip("How quickly the camera follows the mantle dip and lift (sec). Lower = snappier.")]
    [SerializeField] float mantleSmoothTime = 0.07f;

    [Header("Landing")]
    [Tooltip("How far the camera jolts down the instant you land (m per m/s of falling speed). It then springs back " +
             "with a bounce. 0 = no landing jolt.")]
    [SerializeField] float landingJolt = 0.011f;
    [Tooltip("Deepest the landing dip can go (m), for big drops.")]
    [SerializeField] float maxLandingDip = 0.15f;
    [Tooltip("Landings slower than this (m/s of falling) don't bounce: steps and tiny hops.")]
    [SerializeField] float minLandingSpeed = 3f;
    [Tooltip("How quickly the camera springs back after the dip (oscillations per second). Higher = a sharper, " +
             "punchier bounce; lower = a softer, floatier one.")]
    [SerializeField] float landingSpringFrequency = 3.4f;
    [Tooltip("How much the bounce is damped: 1 = no overshoot, lower = more bounce. 0.45 gives a small kick back " +
             "up (about a fifth of the dip) before it settles.")]
    [SerializeField] float landingSpringDamping = 0.45f;

    FirstPersonController fpc;
    FirstPersonCrouchSlide crouchSlide; // optional
    FirstPersonWallRun wallRun;         // optional
    FirstPersonMantle mantle;           // optional
    Transform cameraRoot;

    float stepPhase;
    float stepDipScale = 1f, stepSwayScale = 1f, stepRateScale = 1f;   // this step's random variation
    float driftTime;
    float bobWeight, bobWeightVelocity;
    float mantleOffset, mantleVelocity;
    float landingOffset, landingVelocity;   // the landing bounce: a damped spring
    float fallSpeed;                        // how fast we were falling, measured while in the air
    bool wasGrounded = true;

    // What we applied last frame, so we can tell whether another script has moved the root since.
    Vector3 appliedOffset;
    Vector3 appliedPosition;
    bool hasApplied;

    void Awake()
    {
        fpc = GetComponent<FirstPersonController>();
        crouchSlide = GetComponent<FirstPersonCrouchSlide>();
        wallRun = GetComponent<FirstPersonWallRun>();
        mantle = GetComponent<FirstPersonMantle>();
        if (fpc.CinemachineCameraTarget != null) cameraRoot = fpc.CinemachineCameraTarget.transform;
    }

    void OnDisable()
    {
        if (cameraRoot != null && hasApplied) cameraRoot.localPosition = BasePosition();
        hasApplied = false;
        bobWeight = bobWeightVelocity = mantleOffset = mantleVelocity = 0f;
        landingOffset = landingVelocity = fallSpeed = 0f;
        wasGrounded = true;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (cameraRoot == null || dt <= 0f) return;

        bool mantling = mantle != null && mantle.isActiveAndEnabled && mantle.IsMantling;
        bool sliding = crouchSlide != null && crouchSlide.isActiveAndEnabled && crouchSlide.IsSliding;
        bool wallRunning = wallRun != null && wallRun.isActiveAndEnabled && wallRun.IsWallRunning;

        // ---- Footstep bob ----
        Vector3 velocity = fpc.LastMoveVelocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        bool walking = fpc.Grounded && !mantling && !sliding && !wallRunning && speed > minSpeed;

        float speedFactor = fpc.SprintSpeed > 0f ? Mathf.Clamp(speed / fpc.SprintSpeed, 0f, 1.2f) : 0f;
        // Walking gets at least Walk Bob Strength of the full bob (scaling up to it as you reach walking speed).
        float walkFloor = fpc.MoveSpeed > 0f ? walkBobStrength * Mathf.Clamp01(speed / fpc.MoveSpeed) : 0f;
        float bobStrength = Mathf.Max(speedFactor, walkFloor);
        bobWeight = Mathf.SmoothDamp(bobWeight, walking ? bobStrength : 0f, ref bobWeightVelocity, fadeTime);

        if (walking)
        {
            float stepsPerSecond = Mathf.Lerp(slowStepRate, sprintStepRate, Mathf.Clamp01(speedFactor));
            float before = stepPhase;
            stepPhase += Mathf.PI * stepsPerSecond * stepRateScale * dt; // half a sine wave per step
            // Each new step gets its own slightly different size and timing. Both the dip and the sway are at zero
            // between steps, so switching here doesn't cause a jump.
            if (Mathf.Floor(stepPhase / Mathf.PI) != Mathf.Floor(before / Mathf.PI)) NewStep();
            if (stepPhase > Mathf.PI * 2f) stepPhase -= Mathf.PI * 2f;
        }
        driftTime += dt * headDriftSpeed;
        float driftX = (Mathf.PerlinNoise(driftTime, 0.3f) - 0.5f) * 2f * headDrift * bobWeight;
        float driftY = (Mathf.PerlinNoise(0.7f, driftTime + 11f) - 0.5f) * 2f * headDrift * bobWeight;

        // A smooth dip on each step, and a sway that alternates sides each step.
        float stepProgress = Mathf.Repeat(stepPhase, Mathf.PI) / Mathf.PI;   // 0 -> 1 through each step
        float dip = -FootfallCurve(stepProgress) * footstepDip * stepDipScale * bobWeight + driftY;
        float sway = Mathf.Sin(stepPhase) * footstepSway * stepSwayScale * bobWeight + driftX;

        // ---- Mantle dip and lift ----
        float mantleTarget = 0f;
        if (mantling) mantleTarget = mantle.IsGrabbing ? -mantleGrabDip : mantlePullLift;
        mantleOffset = Mathf.SmoothDamp(mantleOffset, mantleTarget, ref mantleVelocity, mantleSmoothTime);

        // ---- Landing bounce ----
        // Remember how fast we were falling while in the air (not on a wall or a ledge: those don't land hard). On
        // touching down the camera snaps straight down in proportion (a jolt, not an eased dip), then a damped spring
        // pulls it back up past level a little and it settles.
        bool grounded = fpc.Grounded;
        if (mantling || wallRunning) fallSpeed = 0f;
        else if (!grounded) fallSpeed = Mathf.Max(0f, -fpc.LastMoveVelocity.y);
        if (grounded && !wasGrounded && fallSpeed >= minLandingSpeed && landingJolt > 0f)
        {
            float jolt = Mathf.Min(fallSpeed * landingJolt, maxLandingDip);
            landingOffset = Mathf.Max(landingOffset - jolt, -maxLandingDip);
            landingVelocity = 0f;
            fallSpeed = 0f;
        }
        wasGrounded = grounded;
        StepSpring(ref landingOffset, ref landingVelocity, dt);

        Vector3 offset = new Vector3(sway, dip + mantleOffset + landingOffset, 0f);
        appliedPosition = BasePosition() + offset;
        cameraRoot.localPosition = appliedPosition;
        appliedOffset = offset;
        hasApplied = true;
    }

    void NewStep()
    {
        stepDipScale = 1f + Random.Range(-stepVariation, stepVariation);
        stepSwayScale = 1f + Random.Range(-stepVariation, stepVariation);
        stepRateScale = 1f + Random.Range(-stepTimingVariation, stepTimingVariation);
    }

    /// <summary>Footstep dip shape over one step (0 -> 1): a smooth wave down and back up, with no sharp corners at
    /// the top or bottom.</summary>
    static float FootfallCurve(float t)
    {
        float s = Mathf.Sin(Mathf.PI * t);
        return s * s;
    }

    /// <summary>A damped spring pulling x back to 0 (semi-implicit Euler, stable at normal frame rates).</summary>
    void StepSpring(ref float x, ref float v, float dt)
    {
        float omega = 2f * Mathf.PI * landingSpringFrequency;
        v += (-omega * omega * x - 2f * landingSpringDamping * omega * v) * dt;
        x += v * dt;
        if (Mathf.Abs(x) < 1e-4f && Mathf.Abs(v) < 1e-3f) x = v = 0f;
    }

    // The camera root's position without our bob. Checked per axis: another script may rewrite just one
    // (crouching only changes the height), so any axis it set this frame is taken as-is, and any axis still
    // at what we applied last frame has our old offset taken back out.
    Vector3 BasePosition()
    {
        Vector3 current = cameraRoot.localPosition;
        if (!hasApplied) return current;
        return new Vector3(
            Untouched(current.x, appliedPosition.x) ? current.x - appliedOffset.x : current.x,
            Untouched(current.y, appliedPosition.y) ? current.y - appliedOffset.y : current.y,
            Untouched(current.z, appliedPosition.z) ? current.z - appliedOffset.z : current.z);
    }

    static bool Untouched(float current, float applied) => Mathf.Abs(current - applied) < 1e-5f;
}
