using UnityEngine;

namespace ProjectAscent.Player
{
    public class MantleState : PlayerMovementState
    {
        Vector3 mantleStart;
        Vector3 mantleEnd;
        Vector3 mantleForward;
        float mantleElapsed;
        float activeDuration;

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

        public MantleState(PlayerMovement player) : base(player) { }

        public bool TryDetectLedge()
        {
            if (player.RecoveryTimer > 0f || player.LedgeCooldownTimer > 0f || player.VerticalSpeed > 4.5f || !player.IsJumpHeldInput)
            {
                return false;
            }

            Vector3 headOrigin = player.transform.position + Vector3.up * 1.65f;
            Vector3 chestOrigin = player.transform.position + Vector3.up * 1.0f;
            Vector3 lowOrigin = player.transform.position + Vector3.up * 0.25f;
            RaycastHit wallHit;
            bool hitWall = Physics.Raycast(headOrigin, player.transform.forward, out wallHit, player.Config.mantleReach, ~0, QueryTriggerInteraction.Ignore);
            if (!hitWall)
            {
                hitWall = Physics.Raycast(chestOrigin, player.transform.forward, out wallHit, player.Config.mantleReach, ~0, QueryTriggerInteraction.Ignore);
            }
            if (!hitWall)
            {
                hitWall = Physics.Raycast(lowOrigin, player.transform.forward, out wallHit, player.Config.mantleReach, ~0, QueryTriggerInteraction.Ignore);
            }
            if (!hitWall || wallHit.normal.y >= 0.3f)
            {
                return false;
            }

            Vector3 intoWall = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (intoWall.sqrMagnitude < 0.01f)
            {
                return false;
            }
            intoWall.Normalize();

            if (Vector3.Dot(player.transform.forward, intoWall) < 0.5f)
            {
                return false;
            }

            Vector3 downOrigin = new Vector3(wallHit.point.x, player.transform.position.y + player.Config.mantleMaxClimbHeight + 0.1f, wallHit.point.z) + intoWall * player.Config.mantleForwardOffset;
            float downDistance = player.Config.mantleMaxClimbHeight - player.Config.mantleMinClimbHeight + 0.25f;
            RaycastHit topHit;
            if (!Physics.Raycast(downOrigin, Vector3.down, out topHit, downDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }
            if (topHit.normal.y <= 0.7f)
            {
                return false;
            }

            float climbHeight = topHit.point.y - player.transform.position.y;
            if (climbHeight < player.Config.mantleMinClimbHeight || climbHeight > player.Config.mantleMaxClimbHeight)
            {
                return false;
            }

            Vector3 targetPos = new Vector3(downOrigin.x, topHit.point.y, downOrigin.z);
            float checkRadius = player.Controller.radius * 0.9f;
            Vector3 bottomSphere = targetPos + Vector3.up * (checkRadius + player.Controller.skinWidth + 0.05f);
            Vector3 topSphere = targetPos + Vector3.up * (player.Config.crouchHeight - checkRadius + player.Controller.skinWidth);
            if (Physics.CheckCapsule(bottomSphere, topSphere, checkRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            float wallHeight = MeasureWallHeight(topHit.point.y);
            if (wallHeight < player.Config.QuickMantleMinWallHeight)
            {
                return false;
            }

            bool pushingForward = player.MoveInput.y > 0.1f;
            if (wallHeight < player.Config.HangMinWallHeight && !pushingForward)
            {
                return false;
            }

            mantleEnd = targetPos;
            mantleForward = intoWall;

            if (wallHeight >= player.Config.HangMinWallHeight && !pushingForward)
            {
                Vector3 hangPos = new Vector3(wallHit.point.x, topHit.point.y - player.Config.ledgeHangDrop, wallHit.point.z) - intoWall * player.Config.ledgeHangWallOffset;
                player.LedgeHangState.BeginHang(hangPos);
            }
            else if (wallHeight >= player.Config.HangMinWallHeight)
            {
                StartClimb(player.Config.tallMantleDuration);
            }
            else
            {
                StartClimb(player.Config.quickMantleDuration);
            }

            return true;
        }

        public void StartClimb(float duration)
        {
            mantleStart = player.transform.position;
            mantleElapsed = 0f;
            activeDuration = duration;
            player.SwitchState(this);
            player.NotifyMantled();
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

        public override void Tick(float dt)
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
                if (player.CanStandUp())
                {
                    player.SwitchState(player.GroundedState);
                }
                else
                {
                    player.SwitchState(player.CrouchState);
                }

                player.Controller.Move(Vector3.down * 0.05f);
                player.LastGroundY = player.transform.position.y;
                player.WasGrounded = true;
                player.VerticalSpeed = player.Config.groundedVerticalSpeed;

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
            }
        }

        public override void Exit()
        {
            player.Controller.enabled = true;
        }

        float MeasureWallHeight(float ledgeY)
        {
            RaycastHit floorHit;
            Vector3 probeOrigin = player.transform.position + Vector3.up * 0.2f;
            if (Physics.Raycast(probeOrigin, Vector3.down, out floorHit, 5f, ~0, QueryTriggerInteraction.Ignore))
            {
                return ledgeY - floorHit.point.y;
            }
            return player.Config.HangMinWallHeight + 1f;
        }
    }
}
