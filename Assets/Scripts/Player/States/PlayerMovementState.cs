namespace ProjectAscent.Player
{
    public abstract class PlayerMovementState
    {
        protected readonly PlayerMovement player;

        public abstract MovementState StateType { get; }
        public virtual bool UsesCharacterController => true;

        protected PlayerMovementState(PlayerMovement player)
        {
            this.player = player;
        }

        public virtual void Enter() { }

        public abstract PlayerMovementState Tick(float dt);

        public virtual void Exit() { }
    }
}
