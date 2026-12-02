using UnityEngine;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(MovementOrder.Look)]
    public class PlayerLook : MonoBehaviour
    {
        [Min(0f)] [SerializeField] float mouseSensitivity = 1f;
        [Min(0f)] [SerializeField] float stickSensitivity = 1f;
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
            float scale = input.LookIsMouseDelta ? mouseSensitivity : stickSensitivity * Time.deltaTime;

            transform.Rotate(Vector3.up, look.x * scale, Space.World);
            float pitch = Pitch + look.y * scale * (invertY ? -1f : 1f);
            Pitch = Mathf.Clamp(pitch, -maxLookUp, maxLookDown);
        }
    }
}
