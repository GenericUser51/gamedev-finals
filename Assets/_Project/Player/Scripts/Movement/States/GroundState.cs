namespace Showrunner.Player
{
    internal sealed class GroundState : MovementState
    {
        public GroundState(PlayerMovement movement) : base(movement) { }

        public override MovementStateId Id => MovementStateId.Ground;

        public override void Enter(MovementStateId from) => m.velocity.y = 0f;

        public override void Tick(float dt)
        {
            if (!m.IsGrounded)
            {
                m.SetState(MovementStateId.Air);
                return;
            }

            if (m.JumpBuffered)
            {
                if (m.TryEnter(MovementStateId.Vault) || m.TryEnter(MovementStateId.Mantle)) return;
                m.Jump(P.JumpVelocity, JumpKind.Ground);
                m.SetState(MovementStateId.Air);
                return;
            }

            if (m.CrouchPressed && m.HorizontalSpeed > P.CrouchSpeed)
            {
                m.SetState(MovementStateId.Slide);
                return;
            }

            m.velocity.y = 0f;
            m.ApplyFriction(P.Friction, dt);
            m.Accelerate(m.WishSpeed, P.GroundAccelerate, dt);
            m.LimitSpeed();
        }
    }
}
