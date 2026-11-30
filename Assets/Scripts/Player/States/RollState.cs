using UnityEngine;

namespace ProjectAscent.Player
{
    public class RollState : PlayerMovementState
    {
        float rollElapsed;
        Vector3 rollDirection;
        float rollSpeed;

        float bufferTimer;
        float graceTimer;
        bool landingRollQueued;
        Vector3 preLandingVelocity;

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

        public bool WantsRollOnLanding => bufferTimer > 0f || player.WasCrouchPressed;

        public RollState(PlayerMovement player) : base(player) { }

        public void UpdateTimers(bool isGrounded, float dt)
        {
            if (!isGrounded && player.WasCrouchPressed)
            {
                bufferTimer = player.Config.rollBufferTime;
            }
            else if (bufferTimer > 0f)
            {
                bufferTimer -= dt;
            }

            if (graceTimer > 0f)
            {
                graceTimer -= dt;
            }
        }

        public void QueueLandingRoll()
        {
            landingRollQueued = true;
        }

        public bool ConsumeLandingRoll()
        {
            bool queued = landingRollQueued;
            landingRollQueued = false;
            return queued;
        }

        public void OpenGraceWindow(Vector3 velocityBeforeLanding, bool allowRoll)
        {
            preLandingVelocity = velocityBeforeLanding;
            if (allowRoll)
            {
                graceTimer = player.Config.rollGraceTime;
            }
        }

        public bool TryGraceRoll()
        {
            if (graceTimer <= 0f || !player.WasCrouchPressed)
            {
                return false;
            }

            graceTimer = 0f;
            player.HorizontalVelocity = preLandingVelocity;
            return true;
        }

        public PlayerMovementState BeginRoll()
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
            player.NotifyRolled();
            return this;
        }

        public override void Enter()
        {
            rollElapsed = 0f;
            bufferTimer = 0f;
            landingRollQueued = false;
            player.RecoveryTimer = 0f;
            player.IsJumpHeld = false;
            player.SetCapsuleHeight(player.Config.crouchHeight);
        }

        public override PlayerMovementState Tick(float dt)
        {
            if (!player.Controller.isGrounded)
            {
                return player.AirborneState;
            }

            rollElapsed += dt;
            if (rollElapsed >= player.Config.rollDuration)
            {
                if (player.IsCrouchHeld || !player.CanStandUp())
                {
                    return player.CrouchState;
                }
                return player.GroundedState;
            }

            player.SetCapsuleHeight(player.Config.crouchHeight);
            player.HorizontalVelocity = rollDirection * rollSpeed;
            player.TierSpeed = player.Config.sprintSpeed;

            if (player.VerticalSpeed < 0f)
            {
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;
            }

            player.ApplyGravityAndMove(true, dt);
            return this;
        }
    }
}
