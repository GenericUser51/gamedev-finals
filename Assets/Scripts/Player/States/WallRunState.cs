using UnityEngine;

namespace ProjectAscent.Player
{
    public class WallRunState : PlayerMovementState
    {
        const float WallCheckDistance = 0.62f;
        const float WallJumpCheckDistance = 0.72f;
        const float WallVerticalDamping = 10f;
        const float WallStickForce = 0.4f;
        const float CornerCheckExtra = 0.3f;

        int wallRunSide;
        Vector3 wallNormal;
        Vector3 wallForward;
        float wallRunSpeed;

        bool hasLastWall;
        Vector3 lastWallNormal;
        Vector3 lastWallForward;
        float lastWallSpeed;
        float wallCoyoteTimer;

        public override MovementState StateType => MovementState.WallRunning;
        public int WallRunSide => wallRunSide;

        public WallRunState(PlayerMovement player) : base(player) { }

        public void ResetWallLock()
        {
            hasLastWall = false;
            wallCoyoteTimer = 0f;
        }

        public void UpdateWallTimers(bool isGrounded, float dt)
        {
            if (isGrounded)
            {
                hasLastWall = false;
                wallCoyoteTimer = 0f;
                return;
            }

            if (wallCoyoteTimer > 0f)
            {
                wallCoyoteTimer -= dt;
            }
        }

        public bool TryStartWallRun()
        {
            if (player.RecoveryTimer > 0f || player.IsCrouchHeld || player.MoveInput.y <= 0.1f || player.VerticalSpeed < -player.Config.WallRunMaxFallSpeed)
            {
                return false;
            }

            float horizSpeed = player.HorizontalVelocity.magnitude;
            if (horizSpeed < player.Config.minWallRunSpeed)
            {
                return false;
            }

            RaycastHit hit;
            int side = DetectWallRunSide(out hit);
            if (side == 0 || IsClimbableLedgeInFront(hit))
            {
                return false;
            }

            Vector3 forwardAlongWall = ComputeWallForward(hit.normal);
            float speedAlongWall = Vector3.Dot(player.HorizontalVelocity, forwardAlongWall);
            if (speedAlongWall < player.Config.minWallRunSpeed * 0.7f || Vector3.Dot(player.transform.forward, forwardAlongWall) < 0.65f)
            {
                return false;
            }

            wallRunSide = side;
            wallNormal = hit.normal;
            wallForward = forwardAlongWall;
            wallRunSpeed = Mathf.Clamp(Mathf.Max(speedAlongWall, horizSpeed * 0.9f), player.Config.minWallRunSpeed, player.Config.maxWallRunSpeed);
            return true;
        }

        public override void Enter()
        {
            player.SetCapsuleHeight(player.Config.standingHeight);
            player.IsJumpHeld = false;
            player.CoyoteTimer = 0f;
            wallCoyoteTimer = 0f;
            player.LastGroundY = player.transform.position.y;
        }

        public override PlayerMovementState Tick(float dt)
        {
            if (player.JumpBufferTimer > 0f)
            {
                return PerformAimedWallJump(wallNormal, wallForward, wallRunSpeed);
            }

            PlayerMovementState ledgeState = player.MantleState.TryDetectLedge();
            if (ledgeState != null)
            {
                return ledgeState;
            }

            bool steeringAway = (wallRunSide > 0 && player.MoveInput.x < -0.25f) || (wallRunSide < 0 && player.MoveInput.x > 0.25f);
            if (player.MoveInput.y <= 0.1f || steeringAway || player.IsCrouchHeld)
            {
                return DetachToAirborne();
            }

            Vector3 origin = player.transform.position + Vector3.up * 1.0f;
            RaycastHit hit;
            if (!player.Raycast(origin, -wallNormal, out hit, WallCheckDistance + 0.20f) || Mathf.Abs(hit.normal.y) >= 0.25f)
            {
                return DetachToAirborne();
            }

            wallNormal = hit.normal;
            Vector3 projectedForward = Vector3.ProjectOnPlane(wallForward, wallNormal);
            projectedForward.y = 0f;
            if (projectedForward.sqrMagnitude > 0.001f)
            {
                wallForward = projectedForward.normalized;
            }

            if (Vector3.Dot(player.transform.forward, wallForward) < -0.15f)
            {
                return DetachToAirborne();
            }

            if (IsBlockedAhead(origin))
            {
                return DetachToAirborne();
            }

            float targetWallSpeed = player.Config.sprintSpeed;
            if (wallRunSpeed < targetWallSpeed)
            {
                wallRunSpeed = Mathf.MoveTowards(wallRunSpeed, targetWallSpeed, player.Config.wallRunAcceleration * dt);
            }
            else if (wallRunSpeed > targetWallSpeed)
            {
                wallRunSpeed = Mathf.MoveTowards(wallRunSpeed, targetWallSpeed, player.Config.wallRunDrag * dt);
            }

            if (wallRunSpeed < player.Config.minWallRunSpeed)
            {
                return DetachToAirborne();
            }

            player.HorizontalVelocity = wallForward * wallRunSpeed;

            if (player.VerticalSpeed < 0f)
            {
                float dampFactor = 1f - Mathf.Exp(-WallVerticalDamping * dt);
                player.VerticalSpeed = Mathf.Lerp(player.VerticalSpeed, 0f, dampFactor);
            }

            float grip = Mathf.InverseLerp(player.Config.minWallRunSpeed, player.Config.sprintSpeed, wallRunSpeed);
            float gravScale = Mathf.Lerp(player.Config.wallMaxGravityMultiplier, player.Config.wallMinGravityMultiplier, grip);
            if (player.VerticalSpeed > 0f)
            {
                gravScale = 0.75f;
            }
            player.VerticalSpeed += player.Gravity * gravScale * dt;

            Vector3 motion = player.HorizontalVelocity - wallNormal * WallStickForce + Vector3.up * player.VerticalSpeed;
            player.Controller.Move(motion * dt);
            player.MarkMoved();
            player.LastGroundY = player.transform.position.y;

            if (player.Controller.isGrounded)
            {
                return player.GroundedState;
            }
            return this;
        }

        bool IsBlockedAhead(Vector3 origin)
        {
            float distance = player.Controller.radius + CornerCheckExtra;
            RaycastHit hit;
            if (!player.Raycast(origin, wallForward, out hit, distance))
            {
                return false;
            }
            return Mathf.Abs(hit.normal.y) < 0.25f && Vector3.Dot(hit.normal, wallForward) < -0.5f;
        }

        public override void Exit()
        {
            wallRunSide = 0;
            player.AirSpeedLimit = Mathf.Max(player.HorizontalVelocity.magnitude, player.Config.runSpeed);
        }

        public bool TryAirWallJump()
        {
            if (player.RecoveryTimer > 0f || player.JumpBufferTimer <= 0f)
            {
                return false;
            }

            if (wallCoyoteTimer > 0f && hasLastWall)
            {
                PerformAimedWallJump(lastWallNormal, lastWallForward, lastWallSpeed);
                return true;
            }

            RaycastHit hit;
            if (!FindNearbyWall(out hit))
            {
                return false;
            }

            if (IsClimbableLedgeInFront(hit))
            {
                return false;
            }

            Vector3 normal = hit.normal;
            normal.y = 0f;
            normal.Normalize();

            Vector3 tangentVel = Vector3.ProjectOnPlane(player.HorizontalVelocity, normal);
            tangentVel.y = 0f;

            Vector3 launchVel = tangentVel + normal * player.Config.WallJumpAwaySpeed;
            if (launchVel.magnitude > player.Config.maxWallRunSpeed)
            {
                launchVel = launchVel.normalized * player.Config.maxWallRunSpeed;
            }

            LaunchWallJump(launchVel, normal, ComputeWallForward(normal), launchVel.magnitude);
            return true;
        }

        PlayerMovementState PerformAimedWallJump(Vector3 normal, Vector3 forward, float carrySpeed)
        {
            Vector3 flatNormal = new Vector3(normal.x, 0f, normal.z).normalized;
            Vector3 aimDir = new Vector3(player.transform.forward.x, 0f, player.transform.forward.z);
            if (aimDir.sqrMagnitude < 0.001f)
            {
                aimDir = forward;
            }
            else
            {
                aimDir.Normalize();
            }

            float awayDot = Vector3.Dot(aimDir, flatNormal);
            Vector3 launchDir = aimDir;
            if (awayDot < 0.45f)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(aimDir, flatNormal);
                if (tangent.sqrMagnitude < 0.001f)
                {
                    tangent = forward;
                }
                else
                {
                    tangent.Normalize();
                }
                launchDir = (tangent * 0.89f + flatNormal * 0.45f).normalized;
            }

            float launchSpeed = Mathf.Clamp(carrySpeed + player.Config.wallJumpForwardBoost, player.Config.runSpeed, player.Config.maxWallRunSpeed);
            LaunchWallJump(launchDir * launchSpeed, flatNormal, forward, carrySpeed);
            return player.AirborneState;
        }

        void LaunchWallJump(Vector3 launchVelocity, Vector3 normal, Vector3 forward, float carrySpeed)
        {
            player.HorizontalVelocity = launchVelocity;
            player.AirSpeedLimit = Mathf.Max(launchVelocity.magnitude, player.Config.runSpeed);
            player.VerticalSpeed = Mathf.Sqrt(-2f * player.Gravity * player.Config.standingJumpHeight);
            player.LastGroundY = player.transform.position.y;
            player.IsJumpHeld = true;
            player.JumpBufferTimer = 0f;
            player.CoyoteTimer = 0f;
            wallCoyoteTimer = 0f;

            hasLastWall = true;
            lastWallNormal = normal;
            lastWallForward = forward;
            lastWallSpeed = carrySpeed;

            player.NotifyJumped();
            player.NotifyWallJumped();
        }

        PlayerMovementState DetachToAirborne()
        {
            hasLastWall = true;
            lastWallNormal = wallNormal;
            lastWallForward = wallForward;
            lastWallSpeed = wallRunSpeed;
            wallCoyoteTimer = player.Config.coyoteTime;
            return player.AirborneState;
        }

        int DetectWallRunSide(out RaycastHit bestHit)
        {
            bestHit = new RaycastHit();
            Vector3 origin = player.transform.position + Vector3.up * 1.0f;

            if (player.MoveInput.x >= -0.25f)
            {
                Vector3 right90 = player.transform.right;
                Vector3 right45 = (player.transform.right + player.transform.forward).normalized;
                if (CastValidWall(origin, right90, WallCheckDistance, out bestHit) ||
                    CastValidWall(origin, right45, WallCheckDistance + 0.10f, out bestHit))
                {
                    return 1;
                }
            }

            if (player.MoveInput.x <= 0.25f)
            {
                Vector3 left90 = -player.transform.right;
                Vector3 left45 = (-player.transform.right + player.transform.forward).normalized;
                if (CastValidWall(origin, left90, WallCheckDistance, out bestHit) ||
                    CastValidWall(origin, left45, WallCheckDistance + 0.10f, out bestHit))
                {
                    return -1;
                }
            }

            return 0;
        }

        bool CastValidWall(Vector3 origin, Vector3 dir, float dist, out RaycastHit hit)
        {
            if (player.Raycast(origin, dir, out hit, dist))
            {
                return IsValidWall(hit);
            }
            return false;
        }

        bool FindNearbyWall(out RaycastHit bestHit)
        {
            bestHit = new RaycastHit();
            Vector3 origin = player.transform.position + Vector3.up * 1.0f;
            Vector3 right = player.transform.right;

            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < 2; i++)
            {
                Vector3 dir = i == 0 ? right : -right;
                RaycastHit hit;
                if (player.Raycast(origin, dir, out hit, WallJumpCheckDistance) && IsValidWall(hit) && hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        bool IsClimbableLedgeInFront(RaycastHit wallHit)
        {
            Vector3 intoWall = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (intoWall.sqrMagnitude < 0.01f)
            {
                return false;
            }
            intoWall.Normalize();

            if (Vector3.Dot(player.transform.forward, intoWall) < 0.35f)
            {
                return false;
            }

            float maxLedgeHeight = player.Config.mantleMaxClimbHeight;
            Vector3 downOrigin = new Vector3(wallHit.point.x, player.transform.position.y + maxLedgeHeight + 0.1f, wallHit.point.z) + intoWall * player.Config.mantleForwardOffset;
            RaycastHit topHit;
            if (!player.Raycast(downOrigin, Vector3.down, out topHit, maxLedgeHeight + 0.1f))
            {
                return false;
            }

            if (topHit.normal.y <= 0.7f)
            {
                return false;
            }

            float climbHeight = topHit.point.y - player.transform.position.y;
            return climbHeight >= player.Config.mantleMinClimbHeight && climbHeight <= maxLedgeHeight;
        }

        bool IsValidWall(RaycastHit hit)
        {
            if (Mathf.Abs(hit.normal.y) >= 0.25f)
            {
                return false;
            }

            if (hasLastWall && Vector3.Dot(hit.normal, lastWallNormal) > 0.85f)
            {
                return false;
            }

            return true;
        }

        Vector3 ComputeWallForward(Vector3 normal)
        {
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < 0.001f)
            {
                return player.transform.forward;
            }
            tangent.Normalize();
            if (Vector3.Dot(tangent, player.transform.forward) < 0f)
            {
                tangent = -tangent;
            }
            return tangent;
        }
    }
}
