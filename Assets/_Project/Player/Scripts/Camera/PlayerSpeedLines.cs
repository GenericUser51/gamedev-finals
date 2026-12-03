using UnityEngine;

namespace Showrunner.Player
{
    [RequireComponent(typeof(PlayerMovement))]
    public class PlayerSpeedLines : MonoBehaviour
    {
        [SerializeField] Material material;
        [SerializeField] float maxRate = 80f;
        [SerializeField] float innerRadius = 1.4f;
        [SerializeField] float outerRadius = 3.2f;
        [SerializeField] float distance = 12f;
        [SerializeField, Range(0f, 1f)] float maxAlpha = 0.28f;

        PlayerMovement movement;
        ParticleSystem lines;
        Transform attachedTo;
        float pending;

        void Awake() => movement = GetComponent<PlayerMovement>();

        void OnDisable()
        {
            if (lines != null) lines.Clear();
            pending = 0f;
        }

        void LateUpdate()
        {
            if (material == null || !Attach()) return;
            MovementProfile profile = movement.Profile;
            float startSpeed = profile != null ? profile.runSpeed : 9f;
            float fullSpeed = profile != null ? profile.MaxSpeed : 15.75f;
            PlayerPose pose = movement.Pose;
            float t = Mathf.InverseLerp(startSpeed, fullSpeed, pose.HorizontalSpeed);
            t = Mathf.Max(t, Mathf.InverseLerp(14f, 30f, pose.Velocity.magnitude));
            t = MovementUtility.SmootherStep(t);
            if (t <= 0f) { pending = 0f; return; }

            pending += maxRate * t * Time.deltaTime;
            float speed = Mathf.Max(pose.Velocity.magnitude, startSpeed) * 2.5f;
            var emit = new ParticleSystem.EmitParams();
            while (pending >= 1f)
            {
                pending -= 1f;
                float a = Random.value * Mathf.PI * 2f;
                float r = Mathf.Lerp(innerRadius, outerRadius, Mathf.Sqrt(Random.value));
                emit.position = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.7f, distance * Random.Range(0.7f, 1f));
                emit.velocity = new Vector3(0f, 0f, -speed);
                emit.startLifetime = distance / speed;
                emit.startSize = Random.Range(0.012f, 0.025f);
                emit.startColor = new Color(1f, 1f, 1f, maxAlpha * t * Random.Range(0.5f, 1f));
                lines.Emit(emit, 1);
            }
        }

        bool Attach()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            if (lines != null && attachedTo == cam.transform) return true;
            if (lines == null)
            {
                var go = new GameObject("SpeedLines");
                lines = go.AddComponent<ParticleSystem>();
                lines.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = lines.main;
                main.loop = false;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.maxParticles = 300;
                var emission = lines.emission;
                emission.enabled = false;
                var shape = lines.shape;
                shape.enabled = false;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 2f;
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                lines.Play();
            }
            attachedTo = cam.transform;
            lines.transform.SetParent(attachedTo, false);
            lines.transform.localPosition = Vector3.zero;
            lines.transform.localRotation = Quaternion.identity;
            return true;
        }
    }
}
