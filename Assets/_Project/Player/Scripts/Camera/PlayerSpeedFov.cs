using Unity.Cinemachine;
using UnityEngine;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    [DefaultExecutionOrder(MovementOrder.CameraFov)]
    public class PlayerSpeedFov : MonoBehaviour
    {
        [SerializeField] CinemachineVirtualCameraBase followCamera;

        [SerializeField, Range(60f, 120f)] float horizontalFov = 90f;
        [SerializeField, Range(0f, 30f)] float speedKick = 12f;
        [SerializeField, Min(0f)] float smoothTime = 0.25f;

        public float HorizontalFov
        {
            get => horizontalFov;
            set => horizontalFov = Mathf.Clamp(value, 60f, 120f);
        }

        PlayerMovement movement;
        float kick, kickVelocity;

        void Awake() => movement = GetComponent<PlayerMovement>();

        void OnDisable() => kick = kickVelocity = 0f;

        void LateUpdate()
        {
            if (!CameraUtility.TryResolve(ref followCamera)) return;

            MovementProfile profile = movement.Profile;
            float startSpeed = profile != null ? profile.runSpeed * 0.85f : 7.65f;
            float fullSpeed = profile != null ? profile.MaxSpeed : 15.75f;
            float t = Mathf.InverseLerp(startSpeed, fullSpeed, movement.Pose.HorizontalSpeed);
            kick = Mathf.SmoothDamp(kick, speedKick * MovementUtility.SmootherStep(t), ref kickVelocity, smoothTime);

            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            CameraUtility.SetVerticalFov(followCamera, CameraUtility.HorizontalToVertical(horizontalFov + kick, aspect));
        }
    }
}
