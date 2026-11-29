namespace ProjectAscent.Player
{
    public class AirborneState : PlayerMovementState
    {
        public override MovementState StateType => MovementState.Airborne;

        public AirborneState(PlayerMovement player) : base(player) { }

        public override PlayerMovementState Tick(float dt)
        {
            if (player.Controller.isGrounded)
            {
                return ChooseLandingState();
            }

            PlayerMovementState ledgeState = player.MantleState.TryDetectLedge();
            if (ledgeState != null)
            {
                return ledgeState;
            }

            if (player.WallRunState.TryStartWallRun())
            {
                return player.WallRunState;
            }

            player.UpdateAirCrouch();
            player.UpdateAirMovement(dt);

            if (!player.WallRunState.TryAirWallJump())
            {
                player.TryGroundJump(player.SlidOffLedge);
            }

            player.UpdateJumpCut();
            player.ApplyGravityAndMove(false, dt);
            return this;
        }

        PlayerMovementState ChooseLandingState()
        {
            if (player.RollState.ConsumeLandingRoll())
            {
                return player.RollState.BeginRoll();
            }

            if (player.RecoveryTimer > 0f)
            {
                return player.RecoveringState;
            }

            if (player.SlideState.CanEnter())
            {
                return player.SlideState;
            }

            bool isLow = player.Controller.height < player.Config.standingHeight - 0.01f;
            if (player.IsCrouchHeld || (isLow && !player.CanStandUp()))
            {
                return player.CrouchState;
            }

            return player.GroundedState;
        }
    }
}
