using UnityEngine;

namespace ProjectAscent.Player
{
    public class RollState : PlayerMovementState
    {
        float rollElapsed;
        Vector3 rollDirection;
        float rollSpeed;

        public override MovementState StateType => MovementState.Rolling;

        public float Progress
        {
            get
            {
                if (player.CurrentState != MovementState.Rolling || player.Config.rollDuration <= 0f)
                {
                    return 0f;
                }
                return Mathf.Clamp01(rollElapsed / player.Config.rollDuration);
            }
        }

        public RollState(PlayerMovement player) : base(player) { }

        public void BeginRoll()
        {
            float currentSpeed = player.HorizontalVelocity.magnitude;
            rollSpeed = Mathf.Max(currentSpeed * player.Config.rollSpeedKept, player.Config.RollMinSpeed);

            if (currentSpeed > 0.5f)
            {
                rollDirection = player.HorizontalVelocity / currentSpeed;
            }
            else
            {
                rollDirection = new Vector3(player.transform.forward.x, 0f, player.transform.forward.z).normalized;
            }

            player.HorizontalVelocity = rollDirection * rollSpeed;
            player.AirSpeedLimit = Mathf.Max(player.Config.runSpeed, rollSpeed);
            player.SwitchState(this);
            player.NotifyRolled();
        }

        public override void Enter()
        {
            rollElapsed = 0f;
            player.RollBufferTimer = 0f;
            player.RecoveryTimer = 0f;
            player.IsJumpHeld = false;
            player.SetCapsuleHeight(player.Config.crouchHeight);
        }

        public override void Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                player.SwitchState(player.AirborneState);
                return;
            }

            rollElapsed += dt;
            if (rollElapsed >= player.Config.rollDuration)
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

            player.SetCapsuleHeight(player.Config.crouchHeight);
            player.HorizontalVelocity = rollDirection * rollSpeed;
            player.TierSpeed = player.Config.sprintSpeed;

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            player.ApplyGravityAndMove(true, dt);
        }
    }
}
