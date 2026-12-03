using UnityEngine;

namespace Showrunner.FX
{
    public class WindSway : MonoBehaviour
    {
        public Vector3 pivot;
        public Vector3 axis = Vector3.up;
        public float amplitude = 8f;
        public float frequency = 1.2f;
        public float flutter = 5f;

        Vector3 basePosition;
        Quaternion baseRotation;
        float phase;

        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            phase = Random.value * 50f;
        }

        void Update()
        {
            float t = Time.time * frequency + phase;
            float angle = amplitude * Mathf.Sin(t) + flutter * (Mathf.PerlinNoise(t * 2.3f, phase) - 0.5f) * 2f;
            Quaternion q = Quaternion.AngleAxis(angle, axis);
            transform.localRotation = q * baseRotation;
            transform.localPosition = pivot + q * (basePosition - pivot);
        }
    }
}
