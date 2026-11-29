using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectAscent.Player
{
    [DefaultExecutionOrder(-50)]
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] InputActionReference lookAction;
        [SerializeField] Transform cameraTransform;

        [SerializeField, Min(0f)] float sensitivity = 0.1f;
        [SerializeField, Min(0f)] float stickSensitivity = 200f;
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
            if (Time.deltaTime <= 0f || cameraTransform == null || Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            Vector2 input = lookAction.action.ReadValue<Vector2>();
            InputControl control = lookAction.action.activeControl;
            Vector2 delta;
            if (control != null && control.device is Gamepad)
            {
                delta = input * (stickSensitivity * Time.deltaTime);
            }
            else
            {
                delta = input * sensitivity;
            }

            transform.Rotate(0f, delta.x, 0f);

            if (invertY)
            {
                pitch += delta.y;
            }
            else
            {
                pitch -= delta.y;
            }

            pitch = Mathf.Clamp(pitch, -pitchLimit, pitchLimit);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
