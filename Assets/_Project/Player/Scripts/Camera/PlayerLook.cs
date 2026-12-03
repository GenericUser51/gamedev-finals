using UnityEngine;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(MovementOrder.Look)]
    public class PlayerLook : MonoBehaviour
    {
        [Min(0f)] [SerializeField] float mouseSensitivity = 1f;
        [Min(0f)] [SerializeField] float stickSensitivity = 1f;
        [Tooltip("Stick response curve: 1 = linear; higher gives finer control near centre while keeping full speed at full tilt.")]
        [Range(1f, 3f)] [SerializeField] float stickResponseExponent = 1.6f;
        [Tooltip("Look value at full stick tilt (matches the ScaleVector2 processor on the Look binding).")]
        [Min(0f)] [SerializeField] float stickFullTilt = 300f;
        [SerializeField] bool invertY;
        [Range(0f, 90f)] [SerializeField] float maxLookUp = 89f;
        [Range(0f, 90f)] [SerializeField] float maxLookDown = 89f;

        public float Pitch { get; private set; }

        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Max(0f, value);
        }

        /// <summary>Mouse/stick up looks down (set from Settings).</summary>
        public bool InvertY
        {
            get => invertY;
            set => invertY = value;
        }

        PlayerInputState input;

        void Awake() => input = GetComponent<PlayerInputState>();

        void Update()
        {
            if (input == null) return;
            Vector2 look = input.look;
            bool mouse = input.LookIsMouseDelta;
            if (!mouse) look = ApplyStickCurve(look, stickResponseExponent, stickFullTilt);
            float scale = mouse ? mouseSensitivity : stickSensitivity * Time.deltaTime;

            transform.Rotate(Vector3.up, look.x * scale, Space.World);
            float pitch = Pitch + look.y * scale * (invertY ? -1f : 1f);
            Pitch = Mathf.Clamp(pitch, -maxLookUp, maxLookDown);
        }

        // Radial curve so diagonals keep their direction; full tilt is unchanged.
        static Vector2 ApplyStickCurve(Vector2 v, float exponent, float fullTilt)
        {
            float magnitude = v.magnitude;
            if (magnitude < 1e-5f || fullTilt <= 0f || Mathf.Approximately(exponent, 1f)) return v;
            float t = magnitude / fullTilt;
            if (t >= 1f) return v;
            return v * Mathf.Pow(t, exponent - 1f);
        }
    }
}
