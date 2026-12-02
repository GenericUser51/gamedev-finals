using UnityEngine;

namespace Showrunner.Player
{
    internal sealed class VaultState : MovementState
    {
        const float ProbeStep = 0.1f;
        const float ProbeRadius = 0.2f;
        const float Clearance = 0.12f;
        const float MaxApproachAngle = 45f;
        const float MinFacing = 0.7f;
        const float MinTopNormalY = 0.7f;
        const float BlockedTolerance = 0.15f;

        struct Plan
        {
            public Vector3 Direction, LedgePoint, LedgeNormal;
            public float Speed, Height, Approach, Travel, OverY;
        }

        Plan pending, plan;
        Vector3 start;
        float riseTime, riseDistance, duration, time;

        public VaultState(PlayerMovement movement) : base(movement) { }

        public override MovementStateId Id => MovementStateId.Vault;
        public override bool UsesPhysicsMove => false;

        public override bool CanEnter()
        {
            if (!m.JumpBuffered || m.MoveInput.y < 0.3f || m.IsCrouched) return false;

            CharacterController cc = m.Controller;
            LayerMask layers = m.CollisionLayers;
            Vector3 feet = m.Feet;
            Vector3 forward = m.Forward;
            Vector3 h = m.HorizontalVelocity;
            Vector3 dir = h.magnitude > 1f ? h.normalized : forward;
            if (Vector3.Angle(dir, forward) > MaxApproachAngle) return false;

            float minHeight = cc.stepOffset + 0.05f;
            float reach = cc.radius * 1.2f;
            Vector3 knee = feet + Vector3.up * Mathf.Max(cc.stepOffset + 0.05f, ProbeRadius);
            float castDistance = cc.radius - ProbeRadius + reach;
            if (!MovementUtility.SphereCast(cc, knee, ProbeRadius, dir, castDistance, layers, out RaycastHit face)) return false;
            if (Mathf.Abs(face.normal.y) > 0.3f) return false;
            Vector3 normal = MovementUtility.Flat(face.normal).normalized;
            if (Vector3.Dot(-normal, dir) < MinFacing) return false;

            Vector3 faceTop = face.point + dir * 0.05f;
            Vector3 downFrom = new Vector3(faceTop.x, feet.y + P.vaultMaxHeight + 0.1f, faceTop.z);
            if (Physics.CheckSphere(downFrom, 0.05f, layers, QueryTriggerInteraction.Ignore)) return false;
            float span = P.vaultMaxHeight - minHeight + 0.1f;
            if (!MovementUtility.Raycast(cc, downFrom, Vector3.down, span, layers, out RaycastHit top)) return false;
            if (top.normal.y < MinTopNormalY) return false;
            float height = top.point.y - feet.y;
            if (height < minHeight || height > P.vaultMaxHeight) return false;

            if (!FindFarEdge(faceTop, dir, top.point.y, out float depth)) return false;

            float overY = top.point.y + Clearance;
            float approach = Vector3.Dot(MovementUtility.Flat(face.point - feet), dir);
            float travel = approach + depth + cc.radius + 0.05f;
            if (!PathClear(feet, dir, overY, 0f) || !PathClear(feet, dir, overY, approach + depth * 0.5f) ||
                !PathClear(feet, dir, overY, travel))
                return false;

            float entrySpeed = Mathf.Max(Vector3.Dot(h, dir), m.RecentHorizontalSpeed * Mathf.Max(0f, Vector3.Dot(forward, dir)));
            pending = new Plan
            {
                Direction = dir,
                LedgePoint = new Vector3(face.point.x, top.point.y, face.point.z),
                LedgeNormal = normal,
                Speed = Mathf.Clamp(Mathf.Max(entrySpeed, P.VaultMinSpeed), P.VaultMinSpeed, P.MaxSpeed),
                Height = height,
                Approach = approach,
                Travel = travel,
                OverY = overY,
            };
            return true;
        }

        bool FindFarEdge(Vector3 faceTop, Vector3 dir, float topY, out float depth)
        {
            CharacterController cc = m.Controller;
            float maxDepth = P.vaultMaxHeight;
            for (depth = ProbeStep; depth <= maxDepth + 0.001f; depth += ProbeStep)
            {
                Vector3 p = faceTop + dir * depth;
                p.y = topY + 0.1f;
                if (!MovementUtility.Raycast(cc, p, Vector3.down, 0.25f, m.CollisionLayers, out _)) return true;
            }
            return false;
        }

        bool PathClear(Vector3 feet, Vector3 dir, float overY, float distance)
        {
            Vector3 at = feet + dir * distance;
            at.y = overY;
            return MovementUtility.IsCapsuleClear(m.Controller, at, m.Controller.height, 0.02f, m.CollisionLayers);
        }

        public override void Enter(MovementStateId from)
        {
            plan = pending;
            start = m.Feet;
            time = 0f;
            m.Anchor = plan.LedgePoint;
            m.AnchorNormal = plan.LedgeNormal;
            m.velocity = Vector3.zero;
            m.ClearJumpBuffer();

            riseDistance = Mathf.Max(0f, plan.Approach - m.Controller.radius - 0.02f);
            riseTime = Mathf.Clamp(Mathf.Max(plan.Height / plan.Speed, riseDistance / plan.Speed), 0.08f, 0.18f);
            duration = riseTime + (plan.Travel - riseDistance) / plan.Speed;
        }

        public override void Exit(MovementStateId to)
        {
            if (to == MovementStateId.Air) m.MarkSupported();
        }

        public override void Tick(float dt)
        {
            time = Mathf.Min(time + dt, duration);
            m.Progress = time / duration;

            float along = time < riseTime
                ? riseDistance * (time / riseTime)
                : riseDistance + plan.Speed * (time - riseTime);
            Vector3 wanted = start + plan.Direction * along;
            wanted.y = Mathf.Lerp(start.y, plan.OverY, MovementUtility.SmootherStep(time / riseTime));

            m.MoveFeetTo(wanted);
            bool blocked = (m.Feet - wanted).sqrMagnitude > BlockedTolerance * BlockedTolerance;

            if (blocked || time >= duration)
            {
                m.velocity = blocked ? Vector3.zero : plan.Direction * plan.Speed;
                m.SetState(MovementStateId.Air);
            }
        }
    }
}
