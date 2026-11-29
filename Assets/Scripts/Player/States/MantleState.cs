using UnityEngine;

namespace ProjectAscent.Player
{
    public class MantleState : PlayerMovementState
    {
        const float TallMantleClimbThreshold = 1.2f;

        Vector3 mantleStart;
        Vector3 mantleEnd;
        Vector3 mantleForward;
        float mantleElapsed;
        float activeDuration;
        float ledgeCooldownTimer;

        public override MovementState StateType => MovementState.Mantling;
        public override bool UsesCharacterController => false;

        public float Progress
        {
            get
            {
                if (player.CurrentState != MovementState.Mantling || activeDuration <= 0f)
                {
                    return 0f;
                }
                return Mathf.Clamp01(mantleElapsed / activeDuration);
            }
        }

        public Vector3 LedgeEdge { get; private set; }
        public Vector3 LedgeIntoWall { get; private set; }

        public MantleState(PlayerMovement player) : base(player) { }

        public void UpdateCooldown(float dt)
        {
            if (ledgeCooldownTimer > 0f)
            {
                ledgeCooldownTimer -= dt;
            }
        }

        public void StartLedgeCooldown()
        {
            ledgeCooldownTimer = player.Config.ledgeGrabCooldown;
        }

        public PlayerMovementState TryDetectLedge()
        {
            bool pushingForward = player.MoveInput.y > 0.1f;
            bool wantsHang = !pushingForward && player.IsJumpHeldInput;
            if (player.RecoveryTimer > 0f || ledgeCooldownTimer > 0f || player.VerticalSpeed > 4.5f)
            {
                return null;
            }
            if (!pushingForward && !wantsHang)
            {
                return null;
            }

            Vector3 position = player.transform.position;
            Vector3 forward = player.transform.forward;
            float reach = player.Config.mantleReach;
            RaycastHit wallHit;
            bool hitWall = player.Raycast(position + Vector3.up * 1.65f, forward, out wallHit, reach)
                || player.Raycast(position + Vector3.up * 1.0f, forward, out wallHit, reach)
                || player.Raycast(position + Vector3.up * 0.25f, forward, out wallHit, reach);
            if (!hitWall || wallHit.normal.y >= 0.3f)
            {
                return null;
            }

            Vector3 intoWall = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (intoWall.sqrMagnitude < 0.01f)
            {
                return null;
            }
            intoWall.Normalize();

            if (Vector3.Dot(forward, intoWall) < 0.5f)
            {
                return null;
            }

            Vector3 downOrigin = new Vector3(wallHit.point.x, position.y + player.Config.mantleMaxClimbHeight + 0.1f, wallHit.point.z) + intoWall * player.Config.mantleForwardOffset;
            float downDistance = player.Config.mantleMaxClimbHeight - player.Config.mantleMinClimbHeight + 0.25f;
            RaycastHit topHit;
            if (!player.Raycast(downOrigin, Vector3.down, out topHit, downDistance))
            {
                return null;
            }
            if (topHit.normal.y <= 0.7f)
            {
                return null;
            }

            float climbHeight = topHit.point.y - position.y;
            if (climbHeight < player.Config.mantleMinClimbHeight || climbHeight > player.Config.mantleMaxClimbHeight)
            {
                return null;
            }

            Vector3 targetPos = new Vector3(downOrigin.x, topHit.point.y, downOrigin.z);
            float checkRadius = player.Controller.radius * 0.9f;
            float skin = player.Controller.skinWidth;
            Vector3 bottomSphere = targetPos + Vector3.up * (checkRadius + skin + 0.05f);
            Vector3 topSphere = targetPos + Vector3.up * (player.Config.crouchHeight - checkRadius + skin);
            if (player.OverlapsEnvironment(bottomSphere, topSphere, checkRadius))
            {
                return null;
            }

            LedgeEdge = new Vector3(wallHit.point.x, topHit.point.y, wallHit.point.z);
            LedgeIntoWall = intoWall;
            bool isTallClimb = climbHeight >= TallMantleClimbThreshold;
            if (wantsHang)
            {
                if (!isTallClimb)
                {
                    return null;
                }

                Vector3 hangPos = new Vector3(wallHit.point.x, topHit.point.y - player.Config.ledgeHangDrop, wallHit.point.z) - intoWall * player.Config.ledgeHangWallOffset;
                if (!HasRoomToHang(hangPos))
                {
                    return null;
                }

                mantleEnd = targetPos;
                mantleForward = intoWall;
                return player.LedgeHangState.BeginHang(hangPos);
            }

            mantleEnd = targetPos;
            mantleForward = intoWall;
            if (isTallClimb)
            {
                return StartClimb(player.Config.tallMantleDuration);
            }
            return StartClimb(player.Config.quickMantleDuration);
        }

        bool HasRoomToHang(Vector3 hangPos)
        {
            float radius = player.Controller.radius * 0.9f;
            float skin = player.Controller.skinWidth;
            Vector3 bottom = hangPos + Vector3.up * (radius + skin + 0.05f);
            Vector3 top = hangPos + Vector3.up * (player.Config.standingHeight - radius + skin - 0.05f);
            return !player.OverlapsEnvironment(bottom, top, radius);
        }

        public PlayerMovementState StartClimb(float duration)
        {
            mantleStart = player.transform.position;
            mantleElapsed = 0f;
            activeDuration = duration;
            player.NotifyMantled();
            return this;
        }

        public override void Enter()
        {
            player.Controller.enabled = false;
            player.IsJumpHeld = false;
            player.WallRunState.ResetWallLock();
            player.VerticalSpeed = 0f;
            player.JumpBufferTimer = 0f;
            player.CoyoteTimer = 0f;
            player.SetCapsuleHeight(player.Config.crouchHeight);
        }

        public override PlayerMovementState Tick(float dt)
        {
            mantleElapsed += dt;
            float u = Mathf.Clamp01(mantleElapsed / activeDuration);

            float upProgress = 1f - (1f - u) * (1f - u);
            float forwardProgress = u * u;
            float x = Mathf.Lerp(mantleStart.x, mantleEnd.x, forwardProgress);
            float z = Mathf.Lerp(mantleStart.z, mantleEnd.z, forwardProgress);
            float y = Mathf.Lerp(mantleStart.y, mantleEnd.y, upProgress);
            player.transform.position = new Vector3(x, y, z);

            if (u >= 0.75f && player.CanStandUp())
            {
                player.SetCapsuleHeight(player.Config.standingHeight);
            }
            else
            {
                player.SetCapsuleHeight(player.Config.crouchHeight);
            }

            if (u >= 1f)
            {
                return FinishClimb();
            }
            return this;
        }

        PlayerMovementState FinishClimb()
        {
            if (player.MoveInput.y > 0.1f)
            {
                float exitSpeed = Mathf.Max(player.HorizontalVelocity.magnitude, player.Config.mantleExitSpeed);
                player.HorizontalVelocity = mantleForward * exitSpeed;
            }
            else
            {
                player.HorizontalVelocity = Vector3.zero;
            }

            player.AirSpeedLimit = Mathf.Max(player.Config.runSpeed, player.HorizontalVelocity.magnitude);
            player.VerticalSpeed = player.Config.groundedVerticalSpeed;

            player.Controller.enabled = true;
            player.Controller.Move(Vector3.down * 0.05f);
            player.MarkMoved();
            player.LastGroundY = player.transform.position.y;
            player.WasGrounded = true;

            if (player.CanStandUp())
            {
                return player.GroundedState;
            }
            return player.CrouchState;
        }

        public override void Exit()
        {
            player.Controller.enabled = true;
        }
    }
}
