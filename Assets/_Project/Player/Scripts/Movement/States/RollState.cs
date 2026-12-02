using UnityEngine;

namespace Showrunner.Player
{
    internal sealed class RollState : MovementState
    {
        const float Duration = 0.45f;
        const float JumpCancelShare = 0.5f;

        Vector3 direction;
        float speed;

        public RollState(PlayerMovement movement) : base(movement) { }

        public override MovementStateId Id => MovementStateId.Roll;

        public override void Enter(MovementStateId from)
        {
            Vector3 h = m.HorizontalVelocity;
            direction = h.magnitude > 1f ? h.normalized : m.Forward;
            speed = Mathf.Clamp(Mathf.Max(m.RecentHorizontalSpeed, P.RollMinSpeed), P.RollMinSpeed, P.MaxSpeed);
            m.velocity = direction * speed;
            m.ClearJumpBuffer();
        }

        public override void Tick(float dt)
        {
            if (!m.IsGrounded)
            {
                m.SetState(MovementStateId.Air);
                return;
            }

            if (m.JumpBuffered && m.TimeInState >= Duration * JumpCancelShare)
            {
                m.Jump(P.JumpVelocity, JumpKind.Ground);
                m.SetState(MovementStateId.Air);
                return;
            }

            m.velocity = direction * speed;
            m.LimitSpeed();
            m.Progress = Mathf.Clamp01(m.TimeInState / Duration);

            if (m.TimeInState < Duration) return;
            bool slide = m.CrouchHeld && m.HorizontalSpeed > P.CrouchSpeed;
            m.SetState(slide ? MovementStateId.Slide : MovementStateId.Ground);
        }
    }
}
