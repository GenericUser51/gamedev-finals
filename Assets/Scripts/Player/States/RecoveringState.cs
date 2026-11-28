namespace ProjectAscent.Player
{
    public class RecoveringState : PlayerMovementState
    {
        public override MovementState StateType => MovementState.Recovering;

        public RecoveringState(PlayerMovement player) : base(player) { }

        public override void Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                player.SwitchState(player.AirborneState);
                return;
            }

            if (player.RollGraceTimer > 0f && player.WasCrouchPressed)
            {
                player.RollGraceTimer = 0f;
                player.HorizontalVelocity = player.PreHardLandingVelocity;
                player.RollState.BeginRoll();
                return;
            }

            if (player.RecoveryTimer <= 0f)
            {
                bool isLow = player.Controller.height < player.Config.standingHeight - 0.01f;
                if (player.IsCrouchHeld || (isLow && !player.CanStandUp()))
                {
                    player.SwitchState(player.CrouchState);
                }
                else
                {
                    player.SwitchState(player.GroundedState);
                }
                return;
            }

            player.SetCapsuleHeight(player.Config.standingHeight);
            player.UpdateGroundMovement(false, true, dt);

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            player.ApplyGravityAndMove(true, dt);
        }
    }
}
