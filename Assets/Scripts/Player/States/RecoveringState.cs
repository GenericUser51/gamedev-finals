namespace ProjectAscent.Player
{
    public class RecoveringState : PlayerMovementState
    {
        public override MovementState StateType => MovementState.Recovering;

        public RecoveringState(PlayerMovement player) : base(player) { }

        public override PlayerMovementState Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                return player.AirborneState;
            }

            if (player.RollState.TryGraceRoll())
            {
                return player.RollState.BeginRoll();
            }

            if (player.RecoveryTimer <= 0f)
            {
                bool isLow = player.Controller.height < player.Config.standingHeight - 0.01f;
                if (player.IsCrouchHeld || (isLow && !player.CanStandUp()))
                {
                    return player.CrouchState;
                }
                return player.GroundedState;
            }

            player.SetCapsuleHeight(player.Config.standingHeight);
            player.UpdateGroundMovement(false, true, dt);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            player.ApplyGravityAndMove(true, dt);
            return this;
        }
    }
}
