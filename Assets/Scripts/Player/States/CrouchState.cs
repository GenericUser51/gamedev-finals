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

            if (!player.IsCrouchHeld && player.CanStandUp())
            {
                return player.GroundedState;
            }

            player.SetCapsuleHeight(player.Config.crouchHeight);
            player.UpdateGroundMovement(true, false, dt);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            return player.JumpOrMoveOnGround(this, false, dt);
        }
    }
}
