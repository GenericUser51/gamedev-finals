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

        public override PlayerMovementState Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                return player.AirborneState;
            }

            if (player.RecoveryTimer > 0f)
            {
                return player.RecoveringState;
            }

            if (player.SlideState.CanEnter())
            {
                return player.SlideState;
            }

            if (player.IsCrouchHeld)
            {
                return player.CrouchState;
            }

            player.SetCapsuleHeight(player.Config.standingHeight);
            player.UpdateGroundMovement(false, false, dt);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            return player.JumpOrMoveOnGround(this, false, dt);
        }
    }
}
