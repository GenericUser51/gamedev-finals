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

        Camera cam;
        float baseFov;
        float currentKick;
        Vector3 basePosition;
        float bobPhase;
        float bobWeight;

        void Awake()
        {
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;
            basePosition = transform.localPosition;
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
            transform.localPosition = basePosition + new Vector3(sway, bounce, 0f) * (bobWeight * bobStrength);
        }
    }
}
