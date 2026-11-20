using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectAscent.Player
{
    public class PlayerLook : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The Look action from InputSystem_Actions (Player/Look).")]
        [SerializeField] InputActionReference lookAction;

        [Tooltip("The camera (child of the player) that tilts up and down.")]
        [SerializeField] Transform cameraTransform;

        [Header("Settings")]
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        [SerializeField, Min(0f)] float sensitivity = 0.1f;

        [Tooltip("How far up or down you can look, in degrees.")]
        [SerializeField, Range(0f, 90f)] float pitchLimit = 85f;

        [SerializeField] bool invertY = false;

        float pitch;

        void OnEnable()
        {
            lookAction.action.Enable();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        void OnDisable()
        {
            lookAction.action.Disable();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            Vector2 delta = lookAction.action.ReadValue<Vector2>() * sensitivity;

            transform.Rotate(0f, delta.x, 0f);

            pitch += invertY ? delta.y : -delta.y;
            pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
