namespace ProjectAscent.Player
{
    public class CrouchState : PlayerMovementState
    {
        public override MovementState StateType => MovementState.Crouching;

        public CrouchState(PlayerMovement player) : base(player) { }

        public override void Enter()
        {
            player.SetCapsuleHeight(player.Config.crouchHeight);
        }

        public override void Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                player.SwitchState(player.AirborneState);
                return;
            }

            if (player.RecoveryTimer > 0f)
            {
                player.SwitchState(player.RecoveringState);
                return;
            }

            if (!player.IsCrouchHeld && player.CanStandUp())
            {
                player.SwitchState(player.GroundedState);
                return;
            }

            player.SetCapsuleHeight(player.Config.crouchHeight);
            player.UpdateGroundMovement(true, false, dt);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            if (player.TryGroundJump(false))
            {
                player.SwitchState(player.AirborneState);
            }

            player.UpdateJumpCut();
            player.ApplyGravityAndMove(player.Controller.isGrounded && player.CurrentState != MovementState.Airborne, dt);
        }
    }
}
