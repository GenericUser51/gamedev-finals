using UnityEngine;

namespace ProjectAscent.Player
{
    public partial class PlayerMovement
    {
        [SerializeField, Min(0.2f)] float wallCheckDistance = 0.62f;
        [SerializeField, Min(0.2f)] float wallJumpCheckDistance = 0.72f;
        [SerializeField, Min(1f)] float minWallRunSpeed = 4.0f;
        [SerializeField, Min(1f)] float maxWallRunSpeed = 11.8f;
        [SerializeField, Min(0f)] float wallRunAcceleration = 8.0f;
        [SerializeField, Min(0f)] float wallRunDrag = 0.8f;
        [SerializeField, Min(0f)] float wallVerticalDamping = 10f;
        [SerializeField, Range(0f, 1f)] float wallMinGravityMultiplier = 0.08f;
        [SerializeField, Range(0f, 1f)] float wallMaxGravityMultiplier = 0.45f;
        [SerializeField, Min(0f)] float wallStickForce = 0.4f;
        [SerializeField, Min(0.2f)] float wallJumpHeight = 1.6f;
        [SerializeField, Min(0f)] float wallJumpAwaySpeed = 6.0f;
        [SerializeField, Min(0f)] float wallJumpForwardBoost = 1.0f;
        [SerializeField, Min(0f)] float wallCoyoteTime = 0.12f;

        bool isWallRunning;
        int wallRunSide;
        Vector3 wallNormal;
        Vector3 wallForward;
        float wallRunSpeed;

        bool hasLastWall;
        Vector3 lastWallNormal;
        Vector3 lastWallForward;
        float lastWallSpeed;
        float wallCoyoteTimer;

        public bool IsWallRunning => isWallRunning;
        public int WallRunSide => wallRunSide;

        void UpdateWallTimers(bool isGrounded, float dt)
        {
            if (isGrounded)
            {
                hasLastWall = false;
                wallCoyoteTimer = 0f;
                if (isWallRunning)
                {
                    StopWallRun(false);
                }
                return;
            }

            if (wallCoyoteTimer > 0f)
            {
                wallCoyoteTimer -= dt;
            }
        }

        bool TryStartWallRun(Vector2 input, bool isGrounded, bool isRecovering)
        {
            if (isWallRunning || isGrounded || isRecovering || isSliding)
            {
                return false;
            }

            if (input.y <= 0.1f || verticalSpeed < -10f)
            {
                return false;
            }

            float horizSpeed = horizontalVelocity.magnitude;
            if (horizSpeed < minWallRunSpeed)
            {
                return false;
            }

            RaycastHit hit;
            int side = DetectWallRunSide(input, out hit);
            if (side == 0 || IsClimbableLedgeInFront(hit))
            {
                return false;
            }

            Vector3 forwardAlongWall = ComputeWallForward(hit.normal);
            float speedAlongWall = Vector3.Dot(horizontalVelocity, forwardAlongWall);
            if (speedAlongWall < minWallRunSpeed * 0.7f || Vector3.Dot(transform.forward, forwardAlongWall) < 0.65f)
            {
                return false;
            }

            if (isCrouching && CanStandUp())
            {
                isCrouching = false;
                UpdateCapsuleHeight();
            }

            isWallRunning = true;
            wallRunSide = side;
            wallNormal = hit.normal;
            wallForward = forwardAlongWall;
            wallRunSpeed = Mathf.Clamp(Mathf.Max(speedAlongWall, horizSpeed * 0.9f), minWallRunSpeed, maxWallRunSpeed);

            isJumpHeld = false;
            coyoteTimer = 0f;
            wallCoyoteTimer = 0f;
            lastGroundY = transform.position.y;
            CurrentState = MovementState.WallRunning;
            return true;
        }

        int DetectWallRunSide(Vector2 input, out RaycastHit bestHit)
        {
            bestHit = new RaycastHit();
            Vector3 origin = transform.position + Vector3.up * 1.0f;

            // Check 90 deg side and 45 deg forward-side rays so diagonal approaches catch cleanly
            if (input.x >= -0.25f)
            {
                Vector3 right90 = transform.right;
                Vector3 right45 = (transform.right + transform.forward).normalized;
                if (CastValidWall(origin, right90, wallCheckDistance, out bestHit) ||
                    CastValidWall(origin, right45, wallCheckDistance + 0.10f, out bestHit))
                {
                    return 1;
                }
            }

            if (input.x <= 0.25f)
            {
                Vector3 left90 = -transform.right;
                Vector3 left45 = (-transform.right + transform.forward).normalized;
                if (CastValidWall(origin, left90, wallCheckDistance, out bestHit) ||
                    CastValidWall(origin, left45, wallCheckDistance + 0.10f, out bestHit))
                {
                    return -1;
                }
            }

            return 0;
        }

        bool CastValidWall(Vector3 origin, Vector3 dir, float dist, out RaycastHit hit)
        {
            if (Physics.Raycast(origin, dir, out hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                return IsValidWall(hit);
            }
            return false;
        }

        void UpdateWallRun(Vector2 input, float dt)
        {
            if (jumpBufferTimer > 0f)
            {
                PerformAimedWallJump(wallNormal, wallForward, wallRunSpeed);
                return;
            }

            bool steeringAway = (wallRunSide > 0 && input.x < -0.25f) || (wallRunSide < 0 && input.x > 0.25f);
            if (input.y <= 0.1f || steeringAway || crouchAction.action.IsPressed())
            {
                StopWallRun(true);
                return;
            }

            Vector3 origin = transform.position + Vector3.up * 1.0f;
            RaycastHit hit;
            if (!Physics.Raycast(origin, -wallNormal, out hit, wallCheckDistance + 0.20f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) >= 0.25f)
            {
                StopWallRun(true);
                return;
            }

            wallNormal = hit.normal;
            Vector3 projectedForward = Vector3.ProjectOnPlane(wallForward, wallNormal);
            projectedForward.y = 0f;
            if (projectedForward.sqrMagnitude > 0.001f)
            {
                wallForward = projectedForward.normalized;
            }

            // Allow free-look up to ~80 deg away from the wall so you can aim across canyons before jumping
            if (Vector3.Dot(transform.forward, wallForward) < -0.15f)
            {
                StopWallRun(true);
                return;
            }

            // Wall-running is a sprint-tier move: drives toward sprintSpeed automatically, bleeds excess momentum gently
            float targetWallSpeed = sprintSpeed;

            if (wallRunSpeed < targetWallSpeed)
            {
                wallRunSpeed = Mathf.MoveTowards(wallRunSpeed, targetWallSpeed, wallRunAcceleration * dt);
            }
            else if (wallRunSpeed > targetWallSpeed)
            {
                wallRunSpeed = Mathf.MoveTowards(wallRunSpeed, targetWallSpeed, wallRunDrag * dt);
            }

            if (wallRunSpeed < minWallRunSpeed)
            {
                StopWallRun(true);
                return;
            }

            horizontalVelocity = wallForward * wallRunSpeed;

            // Only damp downward fall velocity so upward jumps still reach natural height onto the wall
            if (verticalSpeed < 0f)
            {
                float dampFactor = 1f - Mathf.Exp(-wallVerticalDamping * dt);
                verticalSpeed = Mathf.Lerp(verticalSpeed, 0f, dampFactor);
            }

            float grip = Mathf.InverseLerp(minWallRunSpeed, sprintSpeed, wallRunSpeed);
            float gravScale = Mathf.Lerp(wallMaxGravityMultiplier, wallMinGravityMultiplier, grip);
            if (verticalSpeed > 0f)
            {
                gravScale = 0.75f;
            }
            verticalSpeed += Gravity * gravScale * dt;

            Vector3 motion = horizontalVelocity - wallNormal * wallStickForce + Vector3.up * verticalSpeed;
            controller.Move(motion * dt);
            lastGroundY = transform.position.y;

            if (controller.isGrounded)
            {
                StopWallRun(false);
            }
        }

        bool TryAirWallJump(bool isGrounded, bool isRecovering)
        {
            if (isGrounded || isRecovering || isWallRunning || jumpBufferTimer <= 0f)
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

            // Mantle / Ledge-Hang always wins when facing a climbable ledge lip
            if (IsClimbableLedgeInFront(hit))
            {
                return false;
            }

            Vector3 normal = hit.normal;
            normal.y = 0f;
            normal.Normalize();

            Vector3 tangentVel = Vector3.ProjectOnPlane(horizontalVelocity, normal);
            tangentVel.y = 0f;

            // Decoupled wall-kick: pushes cleanly away along wallNormal while keeping tangent flow
            horizontalVelocity = tangentVel + normal * wallJumpAwaySpeed;
            if (horizontalVelocity.magnitude > maxWallRunSpeed)
            {
                horizontalVelocity = horizontalVelocity.normalized * maxWallRunSpeed;
            }

            airSpeedLimit = Mathf.Max(horizontalVelocity.magnitude, runSpeed);
            verticalSpeed = Mathf.Sqrt(-2f * Gravity * wallJumpHeight);
            lastGroundY = transform.position.y;
            isJumpHeld = true;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            wallCoyoteTimer = 0f;

            hasLastWall = true;
            lastWallNormal = normal;
            lastWallForward = ComputeWallForward(normal);
            lastWallSpeed = horizontalVelocity.magnitude;

            CurrentState = MovementState.Airborne;
            Jumped?.Invoke();
            return true;
        }

        void PerformAimedWallJump(Vector3 normal, Vector3 forward, float carrySpeed)
        {
            Vector3 flatNormal = new Vector3(normal.x, 0f, normal.z).normalized;
            Vector3 aimDir = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (aimDir.sqrMagnitude < 0.001f)
            {
                aimDir = forward;
            }
            else
            {
                aimDir.Normalize();
            }

            // Ensure at least ~27 deg outward clearance off the wall without double-counting speed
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
                // sin(27 deg) ~ 0.45, cos(27 deg) ~ 0.89
                launchDir = (tangent * 0.89f + flatNormal * 0.45f).normalized;
            }

            float launchSpeed = Mathf.Clamp(carrySpeed + wallJumpForwardBoost, runSpeed, maxWallRunSpeed);
            horizontalVelocity = launchDir * launchSpeed;
            airSpeedLimit = launchSpeed;
            verticalSpeed = Mathf.Sqrt(-2f * Gravity * wallJumpHeight);
            lastGroundY = transform.position.y;
            isJumpHeld = true;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            wallCoyoteTimer = 0f;

            hasLastWall = true;
            lastWallNormal = flatNormal;
            lastWallForward = forward;
            lastWallSpeed = carrySpeed;

            isWallRunning = false;
            wallRunSide = 0;
            CurrentState = MovementState.Airborne;
            Jumped?.Invoke();
        }

        bool FindNearbyWall(out RaycastHit bestHit)
        {
            bestHit = new RaycastHit();
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            Vector3[] dirs = { transform.forward, transform.right, -transform.right, -transform.forward };

            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < dirs.Length; i++)
            {
                RaycastHit hit;
                if (Physics.Raycast(origin, dirs[i], out hit, wallJumpCheckDistance, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (IsValidWall(hit) && hit.distance < bestDist)
                    {
                        bestDist = hit.distance;
                        bestHit = hit;
                        found = true;
                    }
                }
            }
            return found;
        }

        void StopWallRun(bool allowCoyote)
        {
            if (allowCoyote)
            {
                hasLastWall = true;
                lastWallNormal = wallNormal;
                lastWallForward = wallForward;
                lastWallSpeed = wallRunSpeed;
                wallCoyoteTimer = wallCoyoteTime;
            }

            isWallRunning = false;
            wallRunSide = 0;
            airSpeedLimit = Mathf.Max(horizontalVelocity.magnitude, runSpeed);
        }

        bool IsClimbableLedgeInFront(RaycastHit wallHit)
        {
            Vector3 intoWall = new Vector3(-wallHit.normal.x, 0f, -wallHit.normal.z);
            if (intoWall.sqrMagnitude < 0.01f)
            {
                return false;
            }
            intoWall.Normalize();

            if (Vector3.Dot(transform.forward, intoWall) < 0.35f)
            {
                return false;
            }

            float maxLedgeHeight = 3.6f;
            Vector3 downOrigin = new Vector3(wallHit.point.x, transform.position.y + maxLedgeHeight, wallHit.point.z) + intoWall * mantleForwardOffset;
            RaycastHit topHit;
            if (!Physics.Raycast(downOrigin, Vector3.down, out topHit, maxLedgeHeight, ~0, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            if (topHit.normal.y <= 0.7f)
            {
                return false;
            }

            float climbHeight = topHit.point.y - transform.position.y;
            return climbHeight >= 0.4f && climbHeight <= maxLedgeHeight;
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
                return transform.forward;
            }
            tangent.Normalize();
            if (Vector3.Dot(tangent, transform.forward) < 0f)
            {
                tangent = -tangent;
            }
            return tangent;
        }
    }
}
