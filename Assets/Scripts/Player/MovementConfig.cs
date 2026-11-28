using UnityEngine;

namespace ProjectAscent.Player
{
    [CreateAssetMenu(fileName = "MovementConfig", menuName = "Project Ascent/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        // Speeds
        [Min(0f)] public float walkSpeed = 3.2f;
        [Min(0f)] public float runSpeed = 6.5f;
        [Min(0f)] public float sprintSpeed = 9.8f;
        [Range(0f, 1f)] public float sidewaysSprintMultiplier = 0.75f;

        // Jump & Gravity
        [Min(0.1f)] public float standingJumpHeight = 1.6f;
        [Min(0.1f)] public float sprintJumpHeight = 1.9f;
        [Min(0.05f)] public float jumpApexTime = 0.34f;
        [Min(1f)] public float fallGravityMultiplier = 1.35f;
        [Range(0f, 1f)] public float jumpCutMultiplier = 0.5f;
        [Range(0f, 1f)] public float jumpForwardBoost = 0.15f;
        public float groundedVerticalSpeed = -4f;
        [Min(0f)] public float coyoteTime = 0.1f;
        [Min(0f)] public float jumpBufferTime = 0.1f;

        // Acceleration & Turning
        [Min(0f)] public float groundAcceleration = 24f;
        [Min(0f)] public float groundDeceleration = 30f;
        [Min(0f)] public float sprintBuildAcceleration = 5f;
        [Min(0f)] public float easeOffDeceleration = 5.5f;
        [Min(0f)] public float turnMomentumLoss = 0.25f;
        [Min(0f)] public float freeTurnRate = 90f;
        [Min(0f)] public float airAcceleration = 14f;
        [Min(0f)] public float walkTurnRate = 720f;
        [Min(0f)] public float sprintTurnRate = 360f;
        [Range(90f, 180f)] public float reverseAngle = 120f;

        // Landing
        [Min(0f)] public float hardLandingDrop = 4f;
        [Range(0f, 1f)] public float hardLandingSpeedKept = 0.5f;
        [Min(0f)] public float landingRecoveryTime = 0.25f;
        [Range(0f, 1f)] public float recoverySpeedMultiplier = 0.5f;
        [Range(0f, 1f)] public float landingSpeedLoss = 0f;
        [Range(0f, 1f)] public float dropSpeedLossPerMeter = 0.05f;
        [Min(0f)] public float landingLossMinFallSpeed = 4.5f;

        // Crouch & Slide
        [Min(0f)] public float crouchSpeed = 2.8f;
        [Min(0.5f)] public float standingHeight = 1.8f;
        [Min(0.5f)] public float crouchHeight = 1f;
        [Min(0f)] public float slideMinSpeed = 7f;
        [Min(0f)] public float slideStopSpeed = 4f;
        [Min(0f)] public float slideBoost = 2f;
        [Min(0f)] public float slideFriction = 3f;
        [Min(0f)] public float slideMinDuration = 0.2f;
        [Min(0f)] public float slideCooldown = 0.5f;

        // Mantle & Ledge-Hang
        [Min(0.2f)] public float mantleReach = 1f;
        [Min(0.3f)] public float mantleMinClimbHeight = 0.55f;
        [Min(1f)] public float mantleMaxClimbHeight = 2.1f;
        [Min(1f)] public float quickMantleMinWallHeight = 1.5f;
        [Min(1.8f)] public float hangMinWallHeight = 2.3f;
        [Min(1f)] public float ledgeHangDrop = 1.80f;
        [Min(0.2f)] public float ledgeHangWallOffset = 0.40f;
        [Min(0f)] public float ledgeGrabCooldown = 0.35f;
        [Min(0.1f)] public float quickMantleDuration = 0.22f;
        [Min(0.1f)] public float tallMantleDuration = 0.30f;
        [Min(0f)] public float mantleExitSpeed = 5.5f;
        [Min(0f)] public float mantleForwardOffset = 0.35f;

        // Wall-Run & Wall-Jump
        [Min(1f)] public float minWallRunSpeed = 4.0f;
        [Min(1f)] public float maxWallRunSpeed = 13.2f;
        [Min(0f)] public float wallRunAcceleration = 8.0f;
        [Min(0f)] public float wallRunDrag = 0.8f;
        [Range(0f, 1f)] public float wallMinGravityMultiplier = 0.08f;
        [Range(0f, 1f)] public float wallMaxGravityMultiplier = 0.45f;
        [Min(0f)] public float wallJumpAwaySpeed = 6.0f;
        [Min(0f)] public float wallJumpForwardBoost = 2.0f;
    }
}
