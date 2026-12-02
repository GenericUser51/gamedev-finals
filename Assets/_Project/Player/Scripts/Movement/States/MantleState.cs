using UnityEngine;

namespace Showrunner.Player
{
    internal sealed class MantleState : MovementState
    {
        const float MinDuration = 0.18f;
        const float ForwardStart = 0.35f;
        const float RiseEnd = 0.75f;

        Ledge pending, ledge;
        Vector3 climbStart;
        float duration, time, exitSpeed;

        public MantleState(PlayerMovement movement) : base(movement) { }

        public override MovementStateId Id => MovementStateId.Mantle;
        public override bool UsesPhysicsMove => false;

        public override bool CanEnter()
        {
            if (!m.JumpBuffered || m.MoveInput.y < 0.3f) return false;
            Vector3 feet = m.Feet;
            float minHeight = m.Controller.stepOffset + 0.1f;
            float reach = m.Controller.radius * 1.2f;
            if (!LedgeProbe.TryFind(m, feet, m.Forward, minHeight, P.mantleMaxHeight, reach, out Ledge found) ||
                !found.CanStand)
                return false;
            Vector3 raised = new Vector3(feet.x, found.StandFeet.y, feet.z);
            if (!MovementUtility.IsCapsuleClear(m.Controller, raised, m.Controller.height, 0.05f, m.CollisionLayers)) return false;
            pending = found;
            return true;
        }

        public override void Enter(MovementStateId from)
        {
            ledge = pending;
            m.Anchor = ledge.Point;
            m.AnchorNormal = ledge.Normal;
            climbStart = m.Feet;
            time = 0f;
            exitSpeed = Mathf.Clamp(Mathf.Max(m.RecentHorizontalSpeed, P.MantleExitSpeed),
                                    P.MantleExitSpeed, P.runSpeed * 1.15f);
            m.velocity = Vector3.zero;
            m.ClearJumpBuffer();

            float rise = Mathf.Max(0f, ledge.StandFeet.y - climbStart.y);
            float across = MovementUtility.Flat(ledge.StandFeet - climbStart).magnitude;
            float forwardSpeed = Mathf.Max(P.MantleForwardSpeed, exitSpeed);
            duration = Mathf.Max(MinDuration, rise / P.MantleClimbSpeed + across / forwardSpeed);
        }

        public override void Tick(float dt)
        {
            time += dt;
            float t = Mathf.Clamp01(time / duration);
            m.Progress = t;

            Vector3 target = ledge.StandFeet;
            float up = MovementUtility.SmootherStep(t / RiseEnd);
            float forward = MovementUtility.SmootherStep((t - ForwardStart) / (1f - ForwardStart));
            m.MoveFeetTo(new Vector3(
                Mathf.Lerp(climbStart.x, target.x, forward),
                Mathf.Lerp(climbStart.y, target.y, up),
                Mathf.Lerp(climbStart.z, target.z, forward)));

            if (t < 1f) return;
            m.Controller.Move(Vector3.down * 0.02f);
            m.velocity = -ledge.Normal * exitSpeed;
            m.SetState(MovementStateId.Ground);
        }
    }
}
