using UnityEngine;

namespace ProjectAscent.Player
{
    [CreateAssetMenu(fileName = "MovementConfig", menuName = "Project Ascent/Movement Config")]
    public class MovementConfig : ScriptableObject
    {
        public LayerMask environmentMask = Physics.DefaultRaycastLayers;

        // Speeds
        [Min(0f)] public float walkSpeed = 3.2f;
        [Min(0f)] public float runSpeed = 6.5f;
        [Min(0f)] public float sprintSpeed = 9.8f;
        [Range(0f, 1f)] public float sidewaysSprintMultiplier = 0.75f;

        // Jump & Gravity
        [Min(0.1f)] public float standingJumpHeight = 1.7f;
        [Min(0.1f)] public float sprintJumpHeight = 2.0f;
        [Min(0.05f)] public float jumpApexTime = 0.34f;
        [Min(1f)] public float fallGravityMultiplier = 1.35f;
        [Range(0f, 1f)] public float jumpCutMultiplier = 0.5f;
        [Range(0f, 1f)] public float jumpForwardBoost = 0.15f;
        public float groundedVerticalSpeed = -4f;
        [Min(0f)] public float groundSnapDistance = 0.35f;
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
        [Min(0f)] public float airBuildAcceleration = 14f;
        [Min(0f)] public float walkTurnRate = 720f;
        [Min(0f)] public float sprintTurnRate = 360f;
        [Range(90f, 180f)] public float reverseAngle = 120f;

        // Landing & Roll
        [Min(0f)] public float freeDropHeight = 0.5f;
        [Min(0f)] public float hardLandingDrop = 5.5f;
        [Range(0f, 1f)] public float hardLandingSpeedKept = 0.5f;
        [Min(0f)] public float landingRecoveryTime = 0.25f;
        [Range(0f, 1f)] public float recoverySpeedMultiplier = 0.5f;
        [Min(0f)] public float rollMaxDrop = 12f;
        [Min(0.1f)] public float rollDuration = 0.45f;
        [Range(0f, 1f)] public float rollSpeedKept = 0.85f;
        [Min(0f)] public float rollBufferTime = 0.35f;
        [Min(0f)] public float rollGraceTime = 0.12f;

        // Crouch & Slide
        [Min(0f)] public float crouchSpeed = 2.8f;
        [Min(0.5f)] public float standingHeight = 1.8f;
        [Min(0.5f)] public float crouchHeight = 1f;
        [Min(0f)] public float slideMinSpeed = 7f;
        [Min(0f)] public float slideStopSpeed = 4f;
        [Min(0f)] public float slideBoost = 2.6f;
        [Min(0f)] public float slideFriction = 3.5f;
        [Min(0f)] public float slideMinDuration = 0.2f;
        [Min(0f)] public float slideCooldown = 0.5f;

        // Mantle & Ledge-Hang
        [Min(0.2f)] public float mantleReach = 1f;
        [Min(0.2f)] public float mantleMinClimbHeight = 0.25f;
        [Min(1f)] public float mantleMaxClimbHeight = 2.4f;
        [Min(1f)] public float ledgeHangDrop = 1.80f;
        [Min(0.2f)] public float ledgeHangWallOffset = 0.40f;
        [Min(0f)] public float ledgeGrabCooldown = 0.35f;
        [Min(0.1f)] public float quickMantleDuration = 0.22f;
        [Min(0.1f)] public float tallMantleDuration = 0.30f;
        [Min(0f)] public float mantleExitSpeed = 5.5f;
        [Min(0f)] public float mantleForwardOffset = 0.35f;

        // Wall-Run & Wall-Jump
        [Min(1f)] public float minWallRunSpeed = 4.0f;
        [Min(1f)] public float maxWallRunSpeed = 13.8f;
        [Min(0f)] public float wallRunAcceleration = 8.0f;
        [Min(0f)] public float wallRunDrag = 0.8f;
        [Range(0f, 1f)] public float wallMinGravityMultiplier = 0.08f;
        [Range(0f, 1f)] public float wallMaxGravityMultiplier = 0.45f;
        [Min(0f)] public float wallJumpForwardBoost = 2.2f;

        // Derived Physics
        public float Gravity => -2f * standingJumpHeight / (jumpApexTime * jumpApexTime);
        public float FallGravity => Gravity * fallGravityMultiplier;
        public float RollMinSpeed => runSpeed * rollSpeedKept;
        public float WallJumpAwaySpeed => runSpeed;
        public float WallRunMaxFallSpeed => Mathf.Sqrt(2f * -FallGravity * (sprintJumpHeight + 1.2f));
        public float SprintJumpLandingSpeed => Mathf.Sqrt(2f * -FallGravity * sprintJumpHeight);
        public float MaxRollLandingSpeed => Mathf.Sqrt(2f * -FallGravity * rollMaxDrop);

        public float DropSpeedLossPerMeter
        {
            get
            {
                float span = hardLandingDrop - freeDropHeight;
                if (span <= 0f)
                {
                    return 0f;
                }
                return (1f - rollSpeedKept) / span;
            }
        }
    }
}
