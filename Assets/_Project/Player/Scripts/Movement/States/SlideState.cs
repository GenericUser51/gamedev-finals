using UnityEngine;

namespace Showrunner.Player
{
    internal sealed class SlideState : MovementState
    {
        const float SteerRateDegrees = 60f;

        float airTime;
        float lastEndTime = float.NegativeInfinity;

        public SlideState(PlayerMovement movement) : base(movement) { }

        public override MovementStateId Id => MovementStateId.Slide;

        public override void Enter(MovementStateId from)
        {
            airTime = 0f;
            m.velocity.y = 0f;
            if (m.SimTime - lastEndTime < P.SlideDuration) return;
            Vector3 h = m.HorizontalVelocity;
            float speed = h.magnitude;
            float boosted = P.SlideStartSpeed;
            if (speed >= boosted) return;
            Vector3 dir = speed > 0.1f ? h / speed : m.Forward;
            speed = Mathf.Min(speed + P.SlideBoost, boosted);
            m.velocity.x = dir.x * speed;
            m.velocity.z = dir.z * speed;
        }

        public override void Exit(MovementStateId to) => lastEndTime = m.SimTime;

        public override void Reset() => lastEndTime = float.NegativeInfinity;

        public override void Tick(float dt)
        {
            if (m.JumpBuffered)
            {
                m.Jump(P.JumpVelocity, JumpKind.Slide);
                m.SetState(MovementStateId.Air);
                return;
            }

            airTime = m.IsGrounded ? 0f : airTime + dt;
            if (airTime > P.inputForgiveness)
            {
                m.SetState(MovementStateId.Air);
                return;
            }

            if (m.IsGrounded)
            {
                Vector3 n = m.GroundNormal;
                m.velocity += MovementUtility.Flat(n * (n.y * P.Gravity)) * dt;
                m.velocity.y = 0f;
                m.ApplyFriction(P.SlideFriction * n.y, dt);
                Steer(dt);
            }
            else
            {
                m.ApplyGravity(dt);
                m.AirAccelerate(dt);
            }
            m.LimitSpeed();

            if (!m.CrouchHeld || m.HorizontalSpeed <= P.CrouchSpeed)
                m.SetState(m.IsGrounded ? MovementStateId.Ground : MovementStateId.Air);
        }

        void Steer(float dt)
        {
            if (m.WishDirection == Vector3.zero) return;
            Vector3 h = m.HorizontalVelocity;
            float speed = h.magnitude;
            if (speed < 0.01f) return;
            Vector3 dir = Vector3.RotateTowards(h / speed, m.WishDirection, SteerRateDegrees * Mathf.Deg2Rad * dt, 0f);
            m.velocity.x = dir.x * speed;
            m.velocity.z = dir.z * speed;
        }
    }
}
