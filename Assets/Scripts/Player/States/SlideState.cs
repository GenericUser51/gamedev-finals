using UnityEngine;

namespace ProjectAscent.Player
{
    public class SlideState : PlayerMovementState
    {
        float slideTimer;
        float cooldownTimer;

        public override MovementState StateType => MovementState.Sliding;

        public SlideState(PlayerMovement player) : base(player) { }

        public void UpdateCooldown(float dt)
        {
            if (!player.IsSliding && cooldownTimer > 0f)
            {
                cooldownTimer -= dt;
            }
        }

        public bool CanEnter()
        {
            return player.IsCrouchHeld
                && cooldownTimer <= 0f
                && player.HorizontalVelocity.magnitude >= player.Config.slideMinSpeed;
        }

        public override void Enter()
        {
            slideTimer = 0f;
            player.SetCapsuleHeight(player.Config.crouchHeight);

            float speed = player.HorizontalVelocity.magnitude;
            float sprintFactor = Mathf.InverseLerp(player.Config.runSpeed, player.Config.sprintSpeed, speed);
            float maxSlideSpeed = player.Config.sprintSpeed + player.Config.slideBoost;
            float boosted = Mathf.Max(speed, Mathf.Min(speed + player.Config.slideBoost * sprintFactor, maxSlideSpeed));
            if (speed > 0.01f)
            {
                player.HorizontalVelocity *= boosted / speed;
            }

            player.NotifySlideStarted();
        }

        public override PlayerMovementState Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                player.SlidOffLedge = true;
                return player.AirborneState;
            }

            if (player.RecoveryTimer > 0f)
            {
                return player.RecoveringState;
            }

            slideTimer += dt;
            bool canRelease = !player.IsCrouchHeld && slideTimer >= player.Config.slideMinDuration;
            if (canRelease || player.HorizontalVelocity.magnitude <= player.Config.slideStopSpeed)
            {
                if (player.IsCrouchHeld || !player.CanStandUp())
                {
                    return player.CrouchState;
                }
                return player.GroundedState;
            }

            player.HorizontalVelocity = Vector3.MoveTowards(player.HorizontalVelocity, Vector3.zero, player.Config.slideFriction * dt);
            player.TierSpeed = player.Config.sprintSpeed;
            player.AirSpeedLimit = Mathf.Max(player.Config.runSpeed, player.HorizontalVelocity.magnitude);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            return player.JumpOrMoveOnGround(this, true, dt);
        }

        public override void Exit()
        {
            cooldownTimer = player.Config.slideCooldown;
        }
    }
}
