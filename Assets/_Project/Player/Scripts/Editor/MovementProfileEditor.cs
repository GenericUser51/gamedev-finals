using UnityEditor;
using UnityEngine;

namespace Showrunner.Player.Editor
{
    [CustomEditor(typeof(MovementProfile))]
    public class MovementProfileEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var p = (MovementProfile)target;

            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("Level Metrics", EditorStyles.boldLabel);
            Row("Jump height", p.jumpHeight, "m");
            Row("Height with air jumps", p.HeightWithAirJumps, "m");
            Row("Highest ledge (jumps + mantle)", p.HighestLedge, "m");
            Row("Jump air time", p.JumpAirTime, "s");
            Row("Running jump gap", p.jumpDistance, "m");
            Row("Slide jump gap", p.SlideJumpDistance, "m");
            Row("Wall-run max distance", p.WallRunDistance, "m");
            Row("Stopping distance", p.stopDistance, "m");
            Row("Slide distance (flat)", p.slideDistance, "m");
            Row("Slide duration (flat)", p.SlideDuration, "s");

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Derived Physics", EditorStyles.boldLabel);
            Row("Gravity", p.Gravity, "m/s²");
            Row("Jump velocity", p.JumpVelocity, "m/s");
            Row("Wall-run speed", p.WallRunSpeed, "m/s");
            Row("Wall-run gravity", p.WallRunGravity, "m/s²");
            Row("Wall-jump velocity", p.WallJumpVelocity, "m/s");
            Row("Crouch / Max speed", $"{p.CrouchSpeed:0.##} / {p.MaxSpeed:0.##} m/s");
            Row("Ground friction / accel", $"{p.Friction:0.##} / {p.GroundAccelerate:0.##}");
            Row("Slide friction", p.SlideFriction, "1/s");
            Row("Roll impact speed", p.RollImpactSpeed, "m/s");
        }

        static void Row(string label, float value, string unit) =>
            EditorGUILayout.LabelField(label, $"{value:0.##} {unit}");

        static void Row(string label, string value) =>
            EditorGUILayout.LabelField(label, value);
    }
}
