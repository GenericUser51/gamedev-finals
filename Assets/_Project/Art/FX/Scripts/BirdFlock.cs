using UnityEngine;

namespace Showrunner.FX
{
    public class BirdFlock : MonoBehaviour
    {
        public Material material;
        public int count = 9;
        public float radius = 70f;
        public float speed = 10f;
        public float spread = 6f;
        public float size = 0.7f;
        public bool clockwise;

        Transform[] birds;
        Transform[] leftWings, rightWings;
        Vector3[] offsets;
        float[] phases;

        void Start()
        {
            Mesh body = Body(), wing = Wing();
            birds = new Transform[count];
            leftWings = new Transform[count];
            rightWings = new Transform[count];
            offsets = new Vector3[count];
            phases = new float[count];
            for (int i = 0; i < count; i++)
            {
                var bird = new GameObject("Bird").transform;
                bird.SetParent(transform, false);
                bird.localScale = Vector3.one * size * Random.Range(0.85f, 1.15f);
                Part(bird, body, Vector3.zero, Vector3.one);
                leftWings[i] = Part(bird, wing, new Vector3(-0.05f, 0f, 0.05f), new Vector3(-1f, 1f, 1f));
                rightWings[i] = Part(bird, wing, new Vector3(0.05f, 0f, 0.05f), Vector3.one);
                birds[i] = bird;
                offsets[i] = new Vector3(Random.Range(-spread, spread), Random.Range(-spread, spread) * 0.4f, Random.Range(-spread, spread));
                phases[i] = Random.value * 10f;
            }
        }

        Transform Part(Transform parent, Mesh mesh, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        void Update()
        {
            if (birds == null) return;
            float dir = clockwise ? -1f : 1f;
            float baseAngle = Time.time * speed / radius * dir;
            for (int i = 0; i < birds.Length; i++)
            {
                float a = baseAngle + i * 0.06f * dir;
                float wobble = Mathf.Sin(Time.time * 0.3f + phases[i]) * 8f;
                var p = new Vector3(Mathf.Cos(a) * (radius + wobble), Mathf.Sin(Time.time * 0.5f + phases[i]) * 2f, Mathf.Sin(a) * (radius + wobble)) + offsets[i];
                var tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * dir;
                birds[i].localPosition = p;
                birds[i].localRotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, -12f * dir);
                float cycle = Mathf.Repeat(Time.time * 0.25f + phases[i], 1f);
                float flap = cycle < 0.55f ? Mathf.Sin(Time.time * 9f + phases[i]) * 35f : 8f;
                leftWings[i].localRotation = Quaternion.Euler(0f, 0f, -flap);
                rightWings[i].localRotation = Quaternion.Euler(0f, 0f, flap);
            }
        }

        static Mesh Body()
        {
            var m = new Mesh { name = "BirdBody" };
            m.vertices = new[] { new Vector3(0f, 0f, 0.35f), new Vector3(0.06f, 0f, 0f), new Vector3(0f, 0f, -0.3f), new Vector3(-0.06f, 0f, 0f), new Vector3(0f, 0.05f, 0f) };
            m.triangles = new[] { 0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4, 0, 3, 2, 0, 2, 1 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh Wing()
        {
            var m = new Mesh { name = "BirdWing" };
            m.vertices = new[] { new Vector3(0f, 0f, 0.1f), new Vector3(0f, 0f, -0.12f), new Vector3(0.55f, 0f, -0.05f), new Vector3(0.3f, 0f, 0.06f) };
            m.triangles = new[] { 0, 3, 2, 0, 2, 1 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
