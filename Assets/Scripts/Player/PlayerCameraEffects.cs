using UnityEngine;

namespace ProjectAscent.Player
{
    [RequireComponent(typeof(Camera))]
    public class PlayerCameraEffects : MonoBehaviour
    {
        const float MaxSpringStep = 1f / 60f;

        [SerializeField] PlayerMovement movement;

        [SerializeField, Min(0f)] float sprintFovKick = 10f;
        [SerializeField, Min(0f)] float fovSmoothing = 6f;

        [SerializeField, Range(0f, 1f)] float bobStrength = 1f;
        [SerializeField, Min(0f)] float walkStepRate = 2f;
        [SerializeField, Min(0f)] float sprintStepRate = 3f;
        [SerializeField, Min(0f)] float walkBobHeight = 0.025f;
        [SerializeField, Min(0f)] float sprintBobHeight = 0.05f;
        [SerializeField, Min(0f)] float bobSway = 0.018f;
        [SerializeField, Min(0f)] float bobBlendSpeed = 10f;

        [SerializeField, Min(0f)] float landingDipStrength = 0.35f;
        [SerializeField, Min(0f)] float landingDipSpeedInfluence = 0.25f;
        [SerializeField, Min(0f)] float landingDipMinSpeed = 3f;
        [SerializeField, Min(0f)] float dipStiffness = 150f;
        [SerializeField, Range(0f, 1f)] float dipDamping = 1f;

        [SerializeField, Range(0f, 1f)] float leanStrength = 1f;
        [SerializeField, Min(0f)] float leanPerAcceleration = 0.08f;
        [SerializeField, Min(0f)] float maxLean = 3f;
        [SerializeField, Min(0f)] float leanSmoothing = 8f;

        Camera cam;
        float baseFov;
        Vector3 basePosition;

        float currentFovKick;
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
            if (movement != null)
            {
                movement.Landed += OnLanded;
            }
        }

        void OnDisable()
        {
            if (movement != null)
            {
                movement.Landed -= OnLanded;
            }
        }

        void OnLanded(float fallSpeed)
        {
            if (landingDipStrength <= 0f || fallSpeed < landingDipMinSpeed)
            {
                return;
            }

            float impact = fallSpeed + movement.Speed * landingDipSpeedInfluence;
            dipVelocity -= impact * landingDipStrength;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || movement == null)
            {
                return;
            }

            float fovOffset = UpdateSprintFov(dt);
            Vector3 bobOffset = UpdateHeadBob(dt);
            float dip = UpdateLandingDip(dt);
            float lean = UpdateTurnLean(dt);

            cam.fieldOfView = baseFov + fovOffset;

            Vector3 totalPosition = bobOffset + Vector3.up * dip;
            Vector3 localOffset = totalPosition;
            if (transform.parent != null)
            {
                localOffset = Quaternion.Inverse(transform.parent.localRotation) * totalPosition;
            }
            transform.localPosition = basePosition + localOffset;
            transform.localRotation = Quaternion.Euler(0f, 0f, lean);
        }

        float UpdateSprintFov(float dt)
        {
            float target = movement.SprintRatio * sprintFovKick;
            currentFovKick = Mathf.Lerp(currentFovKick, target, 1f - Mathf.Exp(-fovSmoothing * dt));
            return currentFovKick;
        }

        Vector3 UpdateHeadBob(float dt)
        {
            if (bobStrength <= 0f)
            {
                return Vector3.zero;
            }

            float sprint = movement.SprintRatio;
            float targetWeight = 0f;
            if (movement.IsGrounded)
            {
                targetWeight = movement.WalkRatio;
            }
            bobWeight = Mathf.Lerp(bobWeight, targetWeight, 1f - Mathf.Exp(-bobBlendSpeed * dt));

            if (movement.IsGrounded && movement.Speed > 0.05f)
            {
                float stepRate = Mathf.Lerp(walkStepRate, sprintStepRate, sprint);
                bobPhase = (bobPhase + stepRate * Mathf.PI * dt) % (Mathf.PI * 2f);
            }

            float height = Mathf.Lerp(walkBobHeight, sprintBobHeight, sprint);
            float bounce = Mathf.Sin(bobPhase * 2f) * height;
            float sway = Mathf.Sin(bobPhase) * bobSway;
            return new Vector3(sway, bounce, 0f) * (bobWeight * bobStrength);
        }

        float UpdateLandingDip(float dt)
        {
            float remaining = Mathf.Min(dt, 0.1f);
            float dampingCoeff = 2f * dipDamping * Mathf.Sqrt(dipStiffness);

            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, MaxSpringStep);
                float accel = -dipStiffness * dipOffset - dampingCoeff * dipVelocity;
                dipVelocity += accel * step;
                dipOffset += dipVelocity * step;
                remaining -= step;
            }

            return dipOffset;
        }

        float UpdateTurnLean(float dt)
        {
            Vector3 velocity = movement.HorizontalVelocity;
            float turnRate = 0f;
            if (velocity.sqrMagnitude > 0.01f && lastVelocity.sqrMagnitude > 0.01f)
            {
                turnRate = Vector3.SignedAngle(lastVelocity, velocity, Vector3.up) * Mathf.Deg2Rad / dt;
            }
            lastVelocity = velocity;

            float sidewaysAccel = velocity.magnitude * turnRate;
            float target = Mathf.Clamp(-sidewaysAccel * leanPerAcceleration, -maxLean, maxLean) * leanStrength;
            currentLean = Mathf.Lerp(currentLean, target, 1f - Mathf.Exp(-leanSmoothing * dt));
            return currentLean;
        }
    }
}
