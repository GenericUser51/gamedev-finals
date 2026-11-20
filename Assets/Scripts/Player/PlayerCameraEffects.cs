using UnityEngine;

namespace ProjectAscent.Player
{
    [RequireComponent(typeof(Camera))]
    public class PlayerCameraEffects : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The player's movement script, used to read speed.")]
        [SerializeField] PlayerMovement movement;

        [Header("Sprint FOV Kick")]
        [Tooltip("Extra field of view at full sprint, in degrees.")]
        [SerializeField, Min(0f)] float sprintFovKick = 12f;

        [Tooltip("How quickly the field of view follows speed changes. Higher is snappier.")]
        [SerializeField, Min(0f)] float fovSmoothing = 6f;

        [Header("Head Bob")]
        [Tooltip("Overall head bob strength. 0 turns it off.")]
        [SerializeField, Range(0f, 1f)] float bobStrength = 1f;

        [Tooltip("Steps per second at walking speed.")]
        [SerializeField, Min(0f)] float walkStepRate = 2f;

        [Tooltip("Steps per second at full sprint.")]
        [SerializeField, Min(0f)] float sprintStepRate = 3.2f;

        [Tooltip("Up and down bounce at walking speed, in meters.")]
        [SerializeField, Min(0f)] float walkBobHeight = 0.03f;

        [Tooltip("Up and down bounce at full sprint, in meters.")]
        [SerializeField, Min(0f)] float sprintBobHeight = 0.06f;

        [Tooltip("Side to side sway, in meters.")]
        [SerializeField, Min(0f)] float bobSway = 0.02f;

        [Tooltip("How quickly head bob fades in and out when starting, stopping, jumping or landing.")]
        [SerializeField, Min(0f)] float bobBlendSpeed = 10f;

        [Header("Landing Dip")]
        [Tooltip("How strongly landings push the camera down, scaled by falling speed. 0 turns it off.")]
        [SerializeField, Min(0f)] float landingDipStrength = 0.35f;

        [Tooltip("How much forward speed adds to the landing dip, compared to falling speed. 0 ignores forward speed.")]
        [SerializeField, Min(0f)] float landingDipSpeedInfluence = 0.25f;

        [Tooltip("Falling speed in meters per second below which landings don't dip.")]
        [SerializeField, Min(0f)] float landingDipMinSpeed = 3f;

        [Tooltip("How stiff the camera's spring back is. Higher recovers faster.")]
        [SerializeField, Min(0f)] float dipStiffness = 150f;

        [Tooltip("How much the spring's bounce is damped. 1 means no bounce, lower adds a slight bounce.")]
        [SerializeField, Range(0f, 1f)] float dipDamping = 1f;

        [Header("Turn Lean")]
        [Tooltip("Overall lean strength. 0 turns it off.")]
        [SerializeField, Range(0f, 1f)] float leanStrength = 1f;

        [Tooltip("Degrees of lean per meter per second squared of sideways acceleration.")]
        [SerializeField, Min(0f)] float leanPerAcceleration = 0.08f;

        [Tooltip("Maximum lean angle in degrees.")]
        [SerializeField, Min(0f)] float maxLean = 3f;

        [Tooltip("How quickly the lean follows turning. Higher is snappier.")]
        [SerializeField, Min(0f)] float leanSmoothing = 8f;

        Camera cam;
        float baseFov;
        float currentKick;
        Vector3 basePosition;
        float bobPhase;
        float bobWeight;
        float dipOffset;
        float dipVelocity;
        Vector3 lastVelocity;
        float currentLean;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;
            basePosition = transform.localPosition;
        }

        void OnEnable()
        {
            movement.Landed += OnLanded;
        }

        void OnDisable()
        {
            movement.Landed -= OnLanded;
        }

        void OnLanded(float fallSpeed)
        {
            if (fallSpeed < landingDipMinSpeed)
            {
                return;
            }
            float impact = fallSpeed + movement.HorizontalVelocity.magnitude * landingDipSpeedInfluence;
            dipVelocity -= impact * landingDipStrength;
        }

        void LateUpdate()
        {
            float targetKick = movement.SprintRatio * sprintFovKick;
            currentKick = Mathf.Lerp(currentKick, targetKick, 1f - Mathf.Exp(-fovSmoothing * Time.deltaTime));
            cam.fieldOfView = baseFov + currentKick;

            float sprint = movement.SprintRatio;
            float targetWeight = movement.IsGrounded ? movement.WalkRatio : 0f;
            bobWeight = Mathf.Lerp(bobWeight, targetWeight, 1f - Mathf.Exp(-bobBlendSpeed * Time.deltaTime));

            float stepRate = Mathf.Lerp(walkStepRate, sprintStepRate, sprint);
            bobPhase += stepRate * Mathf.PI * Time.deltaTime;
            if (bobPhase > Mathf.PI * 2f)
            {
                bobPhase -= Mathf.PI * 2f;
            }

            float height = Mathf.Lerp(walkBobHeight, sprintBobHeight, sprint);
            float bounce = Mathf.Sin(bobPhase * 2f) * height;
            float sway = Mathf.Sin(bobPhase) * bobSway;
            float springForce = -dipStiffness * dipOffset - 2f * dipDamping * Mathf.Sqrt(dipStiffness) * dipVelocity;
            dipVelocity += springForce * Time.deltaTime;
            dipOffset += dipVelocity * Time.deltaTime;

            Vector3 offset = new Vector3(sway, bounce, 0f) * (bobWeight * bobStrength) + Vector3.up * dipOffset;
            transform.localPosition = basePosition + Quaternion.Inverse(transform.parent.localRotation) * offset;

            Vector3 velocity = movement.HorizontalVelocity;
            float turnRate = 0f;
            if (Time.deltaTime > 0f && velocity.sqrMagnitude > 0.01f && lastVelocity.sqrMagnitude > 0.01f)
            {
                turnRate = Vector3.SignedAngle(lastVelocity, velocity, Vector3.up) * Mathf.Deg2Rad / Time.deltaTime;
            }
            lastVelocity = velocity;

            float sideways = velocity.magnitude * turnRate;
            float targetLean = Mathf.Clamp(-sideways * leanPerAcceleration, -maxLean, maxLean) * leanStrength;
            currentLean = Mathf.Lerp(currentLean, targetLean, 1f - Mathf.Exp(-leanSmoothing * Time.deltaTime));
            transform.localRotation = Quaternion.Euler(0f, 0f, currentLean);
        }
    }
}
