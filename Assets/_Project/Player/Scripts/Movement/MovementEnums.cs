namespace Showrunner.Player
{
    public enum MovementStateId : byte { Ground, Air, Slide, WallRun, Mantle, Vault, Roll }

    public enum JumpKind : byte { Ground, Coyote, Slide, Wall, Double }

    public enum LandingKind : byte { Normal, Hard, Roll }
}
