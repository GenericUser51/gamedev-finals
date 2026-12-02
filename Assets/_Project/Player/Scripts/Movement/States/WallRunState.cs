using UnityEngine;

namespace Showrunner.Player
{
    internal sealed class WallRunState : MovementState
    {
        const float MinGroundClearance = 0.3f;
        const float EntryBlendTime = 0.06f;
        const float StayReachBonus = 0.25f;
        const float SameWallAngle = 20f;
        const float SameWallCooldown = 0.45f;
        const float MinEntrySpeedRatio = 0.45f;
        const float MinLookIntoWall = 0.17f;
        const float MaxLookIntoWall = 0.94f;
        const float MinEntryTangent = 0.34f;
        const float MinStayAlong = 0.25f;
        const float MaxStayLookAway = 0.34f;
        const float WallHugRate = 6f;
        const float WallJumpSpeedMultiplier = 1.1f;
        const float WallJumpAlongWeight = 0.75f;
        const float WallJumpOutWeight = 0.66f;
        const float WallJumpLookBlend = 0.35f;

        RaycastHit pendingHit;
        int pendingSide;

        Vector3 wallNormal, along;
        float speed;
        bool jumped;

        Vector3 lastWallNormal, lastAlong;
        float lastWallTime = float.NegativeInfinity;
        float coyoteUntil = float.NegativeInfinity;

        float WallReach => m.Controller.radius * 0.8f;

        public WallRunState(PlayerMovement movement) : base(movement) { }

        public override MovementStateId Id => MovementStateId.WallRun;

        public override bool CanEnter()
        {
            if (m.IsGrounded || m.IsCrouched || m.MoveInput.y < 0.5f) return false;
            if (m.GroundWithin(MinGroundClearance)) return false;

            Vector3 horizontal = m.HorizontalVelocity;
            float hSpeed = horizontal.magnitude;
            if (hSpeed < P.runSpeed * MinEntrySpeedRatio) return false;

            Vector3 moveDir = horizontal / hSpeed;
            Vector3 forward = m.Forward;
            Vector3 right = MovementUtility.Flat(m.transform.right).normalized;
            float reach = WallReach;

            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 sideDir = right * side;
                if (TryCandidate((forward + sideDir).normalized, forward, moveDir, reach) ||
                    TryCandidate(sideDir, forward, moveDir, reach))
                    return true;
            }
            return false;
        }

        bool TryCandidate(Vector3 probeDir, Vector3 forward, Vector3 moveDir, float reach)
        {
            if (!m.FindWall(probeDir, reach, out RaycastHit hit)) return false;
            Vector3 normal = MovementUtility.Flat(hit.normal).normalized;
            if (normal.sqrMagnitude < 0.01f) return false;

            float lookInto = Vector3.Dot(forward, -normal);
            if (lookInto < MinLookIntoWall || lookInto > MaxLookIntoWall) return false;

            Vector3 tangent = AlongWall(normal, forward);
            if (Vector3.Dot(forward, tangent) < MinEntryTangent) return false;
            if (Vector3.Dot(moveDir, tangent) < MinEntryTangent) return false;

            bool sameWall = lastWallNormal.sqrMagnitude > 0.01f &&
                            Vector3.Angle(normal, lastWallNormal) < SameWallAngle;
            if (sameWall && m.SimTime - lastWallTime < SameWallCooldown) return false;

            pendingHit = hit;
            pendingSide = ComputeWallSide(normal);
            return true;
        }

        public override void Enter(MovementStateId from)
        {
            jumped = false;
            coyoteUntil = float.NegativeInfinity;
            wallNormal = MovementUtility.Flat(pendingHit.normal).normalized;
            along = AlongWall(wallNormal, m.Forward);
            speed = Mathf.Clamp(Mathf.Max(m.HorizontalSpeed, m.RecentHorizontalSpeed),
                                P.runSpeed * MinEntrySpeedRatio, P.MaxSpeed);

            float lift = P.WallRunEntryLift;
            m.velocity.y = m.velocity.y >= 0f
                ? Mathf.Clamp(m.velocity.y, lift, lift * 1.5f)
                : Mathf.Max(m.velocity.y * 0.25f, -lift) + lift;

            m.ClearJumpBuffer();
            Publish(pendingHit.point, pendingSide);
        }

        public override void Exit(MovementStateId to)
        {
            lastWallNormal = wallNormal;
            lastAlong = along;
            lastWallTime = m.SimTime;
            bool fellOff = !jumped && to == MovementStateId.Air;
            coyoteUntil = fellOff ? m.SimTime + P.inputForgiveness : float.NegativeInfinity;
        }

        public override void Reset()
        {
            lastWallNormal = lastAlong = Vector3.zero;
            lastWallTime = coyoteUntil = float.NegativeInfinity;
        }

        public override void Tick(float dt)
        {
            if (m.JumpBuffered)
            {
                if (m.TryEnter(MovementStateId.Mantle)) return;
                jumped = true;
                WallJump(along, wallNormal);
                m.SetState(MovementStateId.Air);
                return;
            }

            if (m.IsGrounded || m.CrouchHeld || m.TimeInState >= P.wallRunDuration ||
                m.MoveInput.y < 0.1f ||
                Vector3.Dot(m.Forward, along) < MinStayAlong ||
                Vector3.Dot(m.Forward, wallNormal) > MaxStayLookAway ||
                !m.FindWall(-wallNormal, WallReach + StayReachBonus, out RaycastHit hit))
            {
                m.SetState(MovementStateId.Air);
                return;
            }

            wallNormal = MovementUtility.Flat(hit.normal).normalized;
            along = AlongWall(wallNormal, along);
            Publish(hit.point, ComputeWallSide(wallNormal));

            float accel = (P.runSpeed / P.accelTime) * 0.5f;
            float targetSpeed = Mathf.Max(speed, P.WallRunSpeed);
            speed = Mathf.Min(Mathf.MoveTowards(speed, targetSpeed, accel * dt), P.MaxSpeed);

            Vector3 h = Vector3.Lerp(m.HorizontalVelocity, along * speed, 1f - Mathf.Exp(-dt / EntryBlendTime));
            float vertical = Mathf.Max(m.velocity.y - P.WallRunGravity * dt, -P.TerminalFallSpeed);
            m.velocity = h + Vector3.up * vertical;
            m.LimitSpeed();

            float gap = Vector3.Dot(m.Feet - hit.point, wallNormal) - m.Controller.radius - m.Controller.skinWidth;
            if (gap > 0.02f)
                m.Controller.Move(-wallNormal * Mathf.Min(gap, WallHugRate * dt));

            m.Progress = Mathf.Clamp01(m.TimeInState / P.wallRunDuration);
        }

        internal bool TryCoyoteJump()
        {
            if (m.SimTime > coyoteUntil) return false;
            coyoteUntil = float.NegativeInfinity;
            WallJump(lastAlong, lastWallNormal);
            return true;
        }

        int ComputeWallSide(Vector3 normal) => Vector3.Dot(normal, m.transform.right) < 0f ? 1 : -1;

        void Publish(Vector3 contact, int side)
        {
            m.Anchor = contact;
            m.AnchorNormal = wallNormal;
            m.WallSide = side;
        }

        void WallJump(Vector3 direction, Vector3 normal)
        {
            Vector3 launchDir = (direction * WallJumpAlongWeight + normal * WallJumpOutWeight).normalized;
            Vector3 forward = m.Forward;
            if (Vector3.Dot(forward, normal) > 0.1f)
                launchDir = Vector3.Slerp(launchDir, forward, WallJumpLookBlend).normalized;

            float launchSpeed = Mathf.Min(Mathf.Max(speed, P.WallRunSpeed) * WallJumpSpeedMultiplier, P.MaxSpeed);
            m.velocity = launchDir * launchSpeed;
            m.Jump(P.WallJumpVelocity, JumpKind.Wall);
        }

        static Vector3 AlongWall(Vector3 normal, Vector3 heading)
        {
            Vector3 result = Vector3.Cross(normal, Vector3.up).normalized;
            return Vector3.Dot(result, heading) < 0f ? -result : result;
        }
    }
}
