namespace ProjectAscent.Player
{
    public class AirborneState : PlayerMovementState
    {
        public override MovementState StateType => MovementState.Airborne;

        public AirborneState(PlayerMovement player) : base(player) { }

        public override void Enter()
        {
            player.SetCapsuleHeight(player.Config.standingHeight);
        }

        public override void Tick(float dt)
        {
            if (player.Controller.isGrounded)
            {
                bool isLow = player.Controller.height < player.Config.standingHeight - 0.01f;
                if (player.PendingRoll)
                {
                    player.PendingRoll = false;
                    player.RollState.BeginRoll();
                }
                else if (player.RecoveryTimer > 0f)
                {
                    player.SwitchState(player.RecoveringState);
                }
                else if (player.SlideState.CanEnter())
                {
                    player.SwitchState(player.SlideState);
                }
                else if (player.IsCrouchHeld || (isLow && !player.CanStandUp()))
                {
                    player.SwitchState(player.CrouchState);
                }
                else
                {
                    player.SwitchState(player.GroundedState);
                }
                return;
            }

            if (player.MantleState.TryDetectLedge())
            {
                return;
            }

            if (player.WallRunState.TryStartWallRun())
            {
                return;
            }

            player.SetCapsuleHeight(player.Config.standingHeight);
            player.UpdateAirMovement(dt);

            if (!player.WallRunState.TryAirWallJump())
            {
                player.TryGroundJump(player.SlidOffLedge);
            }

            player.UpdateJumpCut();
            player.ApplyGravityAndMove(false, dt);
        }
    }
}
