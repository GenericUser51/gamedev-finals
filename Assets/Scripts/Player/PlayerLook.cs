using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectAscent.Player
{
    public class PlayerLook : MonoBehaviour
    {
        [SerializeField] InputActionReference lookAction;
        [SerializeField] Transform cameraTransform;

        [SerializeField, Min(0f)] float sensitivity = 0.1f;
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

            Vector2 delta = lookAction.action.ReadValue<Vector2>() * sensitivity;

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
