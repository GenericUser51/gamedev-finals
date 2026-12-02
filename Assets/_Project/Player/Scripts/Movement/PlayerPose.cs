using UnityEngine;

namespace Showrunner.Player
{
    public struct PlayerPose
    {
        public MovementStateId State;
        public bool Grounded;
        public bool Crouched;
        public sbyte WallSide;
        public Vector3 Velocity;
        public float Progress;
        public Vector3 Anchor;
        public Vector3 AnchorNormal;
        public float LookPitch;

        public float HorizontalSpeed => new Vector2(Velocity.x, Velocity.z).magnitude;
    }
}
