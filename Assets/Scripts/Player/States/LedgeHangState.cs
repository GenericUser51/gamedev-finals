using UnityEngine;

namespace ProjectAscent.Player
{
    public class LedgeHangState : PlayerMovementState
    {
        Vector3 hangPosition;

        public override MovementState StateType => MovementState.LedgeHanging;
        public override bool UsesCharacterController => false;

        public LedgeHangState(PlayerMovement player) : base(player) { }

        public void BeginHang(Vector3 position)
        {
            hangPosition = position;
            player.SwitchState(this);
            player.NotifyLedgeGrabbed();
        }

        public override void Enter()
        {
            player.Controller.enabled = false;
            player.IsJumpHeld = false;
            player.WallRunState.ResetWallLock();
            player.VerticalSpeed = 0f;
            player.JumpBufferTimer = 0f;
            player.CoyoteTimer = 0f;
            player.HorizontalVelocity = Vector3.zero;
            player.SetCapsuleHeight(player.Config.standingHeight);
        }

        public override void Tick(float dt)
        {
            player.transform.position = Vector3.Lerp(player.transform.position, hangPosition, 1f - Mathf.Exp(-18f * dt));

            bool dropPressed = player.MoveInput.y < -0.5f || player.WasCrouchPressed;
            if (dropPressed)
            {
                player.LedgeCooldownTimer = player.Config.ledgeGrabCooldown;
                player.VerticalSpeed = -1f;
                player.WasGrounded = false;
                player.LastGroundY = player.transform.position.y;
                player.SwitchState(player.AirborneState);
                return;
            }

            if (player.MoveInput.y > 0.1f || player.WasJumpPressed)
            {
                player.MantleState.StartClimb(player.Config.tallMantleDuration);
            }
        }

        public override void Exit()
        {
            player.Controller.enabled = true;
        }
    }
}
