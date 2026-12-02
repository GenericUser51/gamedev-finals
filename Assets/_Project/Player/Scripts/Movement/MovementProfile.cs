using UnityEngine;

namespace Showrunner.Player
{
    [CreateAssetMenu(menuName = "Showrunner/Movement Profile", fileName = "MP_New")]
    public class MovementProfile : ScriptableObject
    {
        [Header("Ground")]
        [Min(0.1f)] public float runSpeed = 9f;
        [Min(0.02f)] public float accelTime = 0.14f;
        [Min(0.1f)] public float stopDistance = 1f;

        [Header("Jump & Air")]
        [Min(0.1f)] public float jumpHeight = 1.35f;
        [Min(0.5f)] public float jumpDistance = 6f;
        [Min(0)] public int airJumps = 1;
        [Range(0f, 1f)] public float airControl = 0.35f;

        [Header("Slide")]
        [Min(0.5f)] public float slideDistance = 7f;
        [Range(1f, 2f)] public float slideSpeedMultiplier = 1.3f;

        [Header("Wall Run")]
        [Range(1f, 1.5f)] public float wallRunSpeedMultiplier = 1.15f;
        [Min(0.2f)] public float wallRunDuration = 1.6f;

        [Header("Traversal")]
        [Min(0.4f)] public float vaultMaxHeight = 1.2f;
        [Min(0.5f)] public float mantleMaxHeight = 2.4f;
        [Min(1f)] public float rollDropHeight = 6f;

        [Header("Feel")]
        [Min(0f)] public float inputForgiveness = 0.12f;

        // Derived speeds
        public float CrouchSpeed => runSpeed * 0.45f;
        public float MaxSpeed => runSpeed * 1.75f;
        public float StopSpeed => runSpeed * 0.25f;

        // Derived ground physics
        public float Friction => (runSpeed - 0.5f * StopSpeed) / stopDistance;
        public float GroundAccelerate => (1f / accelTime) + 0.5f * Friction;
        public float AirAcceleration => (runSpeed / accelTime) * airControl;

        // Derived jump & gravity physics
        public float JumpAirTime => jumpDistance / runSpeed;
        public float JumpTimeToApex => JumpAirTime * 0.5f;
        public float Gravity => 2f * jumpHeight / (JumpTimeToApex * JumpTimeToApex);
        public float JumpVelocity => 2f * jumpHeight / JumpTimeToApex;
        public float TerminalFallSpeed => Gravity * 2f;

        // Derived slide physics
        public float SlideStartSpeed => runSpeed * slideSpeedMultiplier;
        public float SlideBoost => SlideStartSpeed - runSpeed;
        public float SlideFriction => (SlideStartSpeed - CrouchSpeed) / slideDistance;
        public float SlideDuration => SlideFriction > 0.001f ? Mathf.Log(SlideStartSpeed / CrouchSpeed) / SlideFriction : 0f;

        // Derived wall-run arc physics (gentle rise peaking at 35% duration, then gradual sink)
        public float WallRunSpeed => runSpeed * wallRunSpeedMultiplier;
        public float WallRunDistance => WallRunSpeed * wallRunDuration;
        public float WallRunPeakTime => wallRunDuration * 0.35f;
        public float WallRunPeakRise => jumpHeight * 0.25f;
        public float WallRunGravity => 2f * WallRunPeakRise / (WallRunPeakTime * WallRunPeakTime);
        public float WallRunEntryLift => WallRunGravity * WallRunPeakTime;
        public float WallJumpVelocity => Mathf.Sqrt(2f * Gravity * (jumpHeight * 0.9f));

        // Derived traversal speeds & thresholds
        public float VaultMinSpeed => runSpeed * 0.9f;
        public float MantleClimbSpeed => runSpeed * 0.8f;
        public float MantleForwardSpeed => runSpeed * 0.85f;
        public float MantleExitSpeed => runSpeed * 0.75f;
        public float RollMinSpeed => runSpeed * 0.95f;
        public float RollImpactSpeed => Mathf.Sqrt(2f * Gravity * rollDropHeight);
        public float RollWindow => inputForgiveness * 2.5f;

        // Derived level design metrics
        public float SlideJumpDistance => SlideStartSpeed * JumpAirTime;
        public float HeightWithAirJumps => jumpHeight * (1 + airJumps);
        public float HighestLedge => HeightWithAirJumps + mantleMaxHeight;

        void OnValidate()
        {
            mantleMaxHeight = Mathf.Max(mantleMaxHeight, vaultMaxHeight);
        }
    }
}
