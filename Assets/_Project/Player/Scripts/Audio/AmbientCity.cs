using UnityEngine;

namespace Showrunner.Player
{
    public class AmbientCity : MonoBehaviour
    {
        const int Rate = 22050;
        const float Seconds = 16f, Fade = 2f;

        static AmbientCity instance;
        AudioSource source;
        float baseVolume;

        public static void Ensure(float volume)
        {
            if (instance != null) return;
            var go = new GameObject("AmbientCity");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AmbientCity>();
            instance.baseVolume = volume;
            instance.source = go.AddComponent<AudioSource>();
            instance.source.clip = Generate();
            instance.source.loop = true;
            instance.source.spatialBlend = 0f;
            instance.source.volume = volume;
            instance.source.Play();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Update()
        {
            Camera cam = Camera.main;
            float height = cam != null ? cam.transform.position.y : 20f;
            float target = baseVolume * Mathf.Lerp(0.75f, 1.25f, Mathf.InverseLerp(5f, 60f, height));
            source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * 0.2f);
        }

        static AudioClip Generate()
        {
            int length = (int)(Rate * Seconds), fade = (int)(Rate * Fade), total = length + fade;
            var raw = new float[total];
            var rng = new System.Random(7);
            float brown = 0f, wind = 0f, wind2 = 0f, rumble = 0f, rumble2 = 0f;
            for (int i = 0; i < total; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = brown * 0.995f + white * 0.05f;
                wind += (white - wind) * 0.06f;
                wind2 += (wind - wind2) * 0.12f;
                rumble += (brown - rumble) * 0.01f;
                rumble2 += (rumble - rumble2) * 0.02f;

                float t = (float)i / Rate;
                float gust = 0.55f + 0.25f * Mathf.Sin(2f * Mathf.PI * t * 1f / Seconds)
                                   + 0.15f * Mathf.Sin(2f * Mathf.PI * t * 3f / Seconds + 1.3f)
                                   + 0.08f * Mathf.Sin(2f * Mathf.PI * t * 7f / Seconds + 0.4f);
                raw[i] = wind2 * 1.6f * gust + rumble2 * 2.2f + brown * 0.08f;
            }
            var data = new float[length];
            float peak = 0f;
            for (int i = 0; i < length; i++)
            {
                float v = raw[i];
                if (i < fade)
                {
                    float w = (float)i / fade;
                    v = raw[i] * Mathf.Sqrt(w) + raw[i + length] * Mathf.Sqrt(1f - w);
                }
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            float gain = peak > 0f ? 0.6f / peak : 1f;
            for (int i = 0; i < length; i++) data[i] *= gain;

            AudioClip clip = AudioClip.Create("AmbientCity", length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
