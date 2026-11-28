using UnityEngine;

namespace ProjectAscent.Player
{
    [CreateAssetMenu(fileName = "CameraEffectsConfig", menuName = "Project Ascent/Camera Effects Config")]
    public class CameraEffectsConfig : ScriptableObject
    {
        // FOV & Head Drop
        [Min(0f)] public float sprintFovKick = 10f;
        [Min(0f)] public float fovSmoothing = 6f;
        [Min(0f)] public float sprintHeadDrop = 0.08f;
        [Min(0f)] public float sprintDropSmoothing = 8f;
        [Min(0f)] public float maxFallFovKick = 4f;
        [Min(0f)] public float fallFovSmoothing = 5f;

        // Crouch & Slide
        [Min(0f)] public float crouchCameraDrop = 0.75f;
        [Min(0f)] public float crouchDropSmoothing = 14f;
        [Min(0f)] public float slideFovKick = 7f;
        [Min(0f)] public float slideTiltAngle = 6f;
        [Min(0f)] public float slideTiltSmoothing = 10f;
        [Min(0f)] public float slideEntryDip = 3.2f;
        [Min(0f)] public float slidePitchAngle = 3f;
        [Min(0f)] public float slideRumbleIntensity = 0.006f;

        // Head Bob
        [Range(0f, 1f)] public float bobStrength = 1f;
        [Min(0f)] public float walkStepRate = 2f;
        [Min(0f)] public float sprintStepRate = 3f;
        [Min(0f)] public float walkBobHeight = 0.015f;
        [Min(0f)] public float sprintBobHeight = 0.03f;
        [Min(0f)] public float bobSway = 0.01f;
        [Min(0f)] public float bobRollAngle = 0.5f;
        [Min(0f)] public float bobBlendSpeed = 10f;

        // Landing & Hard Landing
        [Min(0f)] public float landingDipStrength = 0.25f;
        [Min(0f)] public float landingDipSpeedInfluence = 0.15f;
        [Min(0f)] public float landingDipMinSpeed = 3f;
        [Min(0f)] public float dipStiffness = 180f;
        [Range(0f, 1f)] public float dipDamping = 1f;
        [Min(0f)] public float landingPitchPerMeter = 25f;
        [Min(0f)] public float hardLandingShakeIntensity = 0.03f;
        [Min(0f)] public float hardLandingShakeDuration = 0.16f;
        [Min(0f)] public float rollCameraDrop = 0.65f;
        [Min(0f)] public float rollPitchAngle = 360f;
        [Min(0f)] public float rollBankAngle = 12f;

        // Jump & Mantle
        [Min(0f)] public float jumpPitchKick = 2.5f;
        [Min(0f)] public float jumpKickRecovery = 10f;
        [Min(0f)] public float ledgeGrabDip = 3.5f;
        [Min(0f)] public float mantleStartDip = 1.5f;
        [Min(0f)] public float mantlePullPitch = 7f;
        [Min(0f)] public float mantleLiftPitch = 2.5f;
        [Min(0f)] public float mantleRollAngle = 3f;
        [Min(0f)] public float mantleSmoothing = 14f;

        // Lean, Strafe & Wall-Run
        [Range(0f, 1f)] public float leanStrength = 1f;
        [Min(0f)] public float leanPerAcceleration = 0.05f;
        [Min(0f)] public float maxLean = 2f;
        [Min(0f)] public float leanSmoothing = 10f;
        [Min(0f)] public float strafeTiltAngle = 1.2f;
        [Min(0f)] public float strafeTiltSmoothing = 10f;
        [Min(0f)] public float wallRunTiltAngle = 16f;
        [Min(0f)] public float wallRunTiltSmoothing = 14f;
        [Min(0f)] public float wallRunFovKick = 7f;
        [Min(0f)] public float wallRunFovSmoothing = 10f;

        // Post-Processing Vignette
        [Range(0f, 1f)] public float sprintVignetteIntensity = 0.25f;
        [Range(0.01f, 1f)] public float vignetteSmoothness = 0.45f;
    }
}
