using UnityEngine;

namespace ProjectAscent.Player
{
    public class SlideState : PlayerMovementState
    {
        float slideTimer;

        public override MovementState StateType => MovementState.Sliding;

        public SlideState(PlayerMovement player) : base(player) { }

        public bool CanEnter()
        {
            return player.IsCrouchHeld
                && player.SlideCooldownTimer <= 0f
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

        public override void Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                player.SlidOffLedge = true;
                player.SwitchState(player.AirborneState);
                return;
            }

            if (player.RecoveryTimer > 0f)
            {
                player.SwitchState(player.RecoveringState);
                return;
            }

            slideTimer += dt;
            bool canRelease = !player.IsCrouchHeld && slideTimer >= player.Config.slideMinDuration;
            if (canRelease || player.HorizontalVelocity.magnitude <= player.Config.slideStopSpeed)
            {
                if (player.IsCrouchHeld || !player.CanStandUp())
                {
                    player.SwitchState(player.CrouchState);
                }
                else
                {
                    player.SwitchState(player.GroundedState);
                }
                return;
            }

            player.HorizontalVelocity = Vector3.MoveTowards(player.HorizontalVelocity, Vector3.zero, player.Config.slideFriction * dt);
            player.TierSpeed = player.Config.sprintSpeed;
            player.AirSpeedLimit = Mathf.Max(player.Config.runSpeed, player.HorizontalVelocity.magnitude);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            if (player.TryGroundJump(true))
            {
                player.SwitchState(player.AirborneState);
            }

            player.UpdateJumpCut();
            player.ApplyGravityAndMove(player.Controller.isGrounded && player.CurrentState != MovementState.Airborne, dt);
        }

        public override void Exit()
        {
            player.SlideCooldownTimer = player.Config.slideCooldown;
        }
    }
}
