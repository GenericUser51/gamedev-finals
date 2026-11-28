namespace ProjectAscent.Player
{
    public class GroundedState : PlayerMovementState
    {
        public override MovementState StateType => MovementState.Grounded;

        public GroundedState(PlayerMovement player) : base(player) { }

        public override void Enter()
        {
            player.SetCapsuleHeight(player.Config.standingHeight);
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

            if (player.SlideState.CanEnter())
            {
                player.SwitchState(player.SlideState);
                return;
            }

            if (player.IsCrouchHeld)
            {
                player.SwitchState(player.CrouchState);
                return;
            }

            player.SetCapsuleHeight(player.Config.standingHeight);
            player.UpdateGroundMovement(false, false, dt);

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
