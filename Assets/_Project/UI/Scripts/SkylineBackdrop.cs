using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Animated late-afternoon menu background: warm sky gradient, low sun, drifting clouds and three hazy parallax
    /// layers of procedurally generated pixel-art skyline (lit windows, antennas, water tanks). Each layer is a single
    /// tiling texture scrolled via RawImage.uvRect, so it costs almost nothing to animate.
    /// </summary>
    public class SkylineBackdrop : MonoBehaviour
    {
        const int PixelScale = 2;   // each texture pixel is drawn as 2x2 canvas units
        const int TexWidth = 1280;  // texture width in pixels -> repeats every 2560 canvas units

        struct Layer
        {
            public RawImage image;
            public float speed;   // canvas units per second
            public float offset;
        }

        readonly List<Layer> layers = new List<Layer>();
        readonly List<Texture2D> textures = new List<Texture2D>();

        public static SkylineBackdrop Create(Transform parent, int seed)
        {
            var rt = UIFactory.Create("Backdrop", parent).Stretch();
            var backdrop = rt.gameObject.AddComponent<SkylineBackdrop>();
            backdrop.seed = seed;
            backdrop.Build();
            return backdrop;
        }

        int seed;

        void Build()
        {
            var rnd = new System.Random(seed);
            var self = (RectTransform)transform;

            var sky = AddRaw(self, "Sky", VerticalGradient(new[]
            {
                (0.00f, new Color(1.00f, 0.80f, 0.56f)),
                (0.22f, new Color(0.98f, 0.66f, 0.46f)),
                (0.48f, new Color(0.78f, 0.52f, 0.50f)),
                (0.75f, new Color(0.45f, 0.38f, 0.50f)),
                (1.00f, new Color(0.22f, 0.22f, 0.36f)),
            }));
            sky.rectTransform.Stretch();

            Vector2 sunPos = new Vector2(0f, 420f);
            var glow = AddRaw(self, "SunGlow", SoftDisc(128, 0.15f));
            glow.color = new Color(1f, 0.72f, 0.42f, 0.55f);
            glow.rectTransform.Place(new Vector2(0.72f, 0f), new Vector2(0.5f, 0.5f), sunPos, new Vector2(1400f, 1400f));
            var sun = AddRaw(self, "Sun", SoftDisc(128));
            sun.color = new Color(1f, 0.9f, 0.68f, 1f);
            sun.rectTransform.Place(new Vector2(0.72f, 0f), new Vector2(0.5f, 0.5f), sunPos, new Vector2(300f, 300f));

            AddClouds(self, rnd, 930f, 0.45f, 6f);
            AddClouds(self, rnd, 800f, 0.6f, 11f);

            AddLayer(self, rnd, 300, new Color32(214, 150, 132, 255), 120, 280, 0.06f, new Color32(255, 214, 170, 255), 6f);
            AddLayer(self, rnd, 260, new Color32(140, 92, 98, 255), 70, 230, 0.12f, new Color32(255, 196, 130, 255), 16f);
            AddLayer(self, rnd, 210, new Color32(52, 36, 44, 255), 40, 180, 0.2f, new Color32(255, 186, 104, 255), 34f);

            var haze = AddRaw(self, "Haze", VerticalGradient(new[]
            {
                (0.00f, new Color(1f, 0.78f, 0.55f, 0.35f)),
                (1.00f, new Color(1f, 0.78f, 0.55f, 0f)),
            }));
            haze.rectTransform.anchorMin = Vector2.zero;
            haze.rectTransform.anchorMax = new Vector2(1f, 0f);
            haze.rectTransform.pivot = new Vector2(0.5f, 0f);
            haze.rectTransform.sizeDelta = new Vector2(0f, 420f);
            haze.rectTransform.anchoredPosition = new Vector2(0f, 40f);

            var ledge = UIFactory.MakeImage(self, "Ledge", new Color(0.07f, 0.055f, 0.055f, 1f)).rectTransform;
            ledge.anchorMin = Vector2.zero;
            ledge.anchorMax = new Vector2(1f, 0f);
            ledge.pivot = new Vector2(0.5f, 0f);
            ledge.sizeDelta = new Vector2(0f, 56f);
            var lip = UIFactory.MakeImage(ledge, "Lip", new Color(1f, 0.47f, 0.12f, 0.85f)).rectTransform;
            lip.anchorMin = new Vector2(0f, 1f);
            lip.anchorMax = Vector2.one;
            lip.pivot = new Vector2(0.5f, 1f);
            lip.sizeDelta = new Vector2(0f, 3f);
        }

        void AddClouds(RectTransform parent, System.Random rnd, float y, float alpha, float speed)
        {
            const int w = 640, h = 90;
            var raw = AddRaw(parent, "Clouds", CloudTexture(rnd, w, h));
            raw.color = new Color(1f, 0.88f, 0.78f, alpha);
            var rt = raw.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(0f, h * PixelScale * 2);
            rt.anchoredPosition = new Vector2(0f, y);
            // Cloud texture is half the skyline width drawn at 4x scale, so it also repeats every 2560 units.
            layers.Add(new Layer { image = raw, speed = speed, offset = (float)rnd.NextDouble() * TexWidth * PixelScale });
        }

        void AddLayer(RectTransform parent, System.Random rnd, int texHeight, Color32 body, int minH, int maxH,
            float litChance, Color32 lit, float speed)
        {
            Texture2D tex = SkylineTexture(rnd, TexWidth, texHeight, body, minH, maxH, litChance, lit);
            var raw = AddRaw(parent, "Skyline", tex);
            var rt = raw.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(0f, texHeight * PixelScale);
            rt.anchoredPosition = new Vector2(0f, 40f);
            layers.Add(new Layer { image = raw, speed = speed, offset = (float)rnd.NextDouble() * TexWidth * PixelScale });
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < layers.Count; i++)
            {
                Layer l = layers[i];
                l.offset += l.speed * dt;
                layers[i] = l;

                float width = Mathf.Max(1f, l.image.rectTransform.rect.width);
                float repeat = TexWidth * PixelScale;
                l.image.uvRect = new Rect(l.offset / repeat, 0f, width / repeat, 1f);
            }
        }

        void OnDestroy()
        {
            foreach (var t in textures) if (t != null) Destroy(t);
        }

        // ------------------------------------------------------------------ texture generation

        RawImage AddRaw(Transform parent, string name, Texture2D tex)
        {
            var rt = UIFactory.Create(name, parent);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            return raw;
        }

        Texture2D NewTexture(int w, int h, FilterMode filter, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = filter,
                wrapMode = wrap,
                hideFlags = HideFlags.DontSave,
            };
            textures.Add(tex);
            return tex;
        }

        Texture2D VerticalGradient((float t, Color c)[] stops)
        {
            const int h = 256;
            var tex = NewTexture(1, h, FilterMode.Bilinear, TextureWrapMode.Clamp);
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);
                Color c = stops[stops.Length - 1].c;
                for (int i = 0; i < stops.Length - 1; i++)
                {
                    if (t > stops[i + 1].t) continue;
                    c = Color.Lerp(stops[i].c, stops[i + 1].c, Mathf.InverseLerp(stops[i].t, stops[i + 1].t, t));
                    break;
                }
                tex.SetPixel(0, y, c);
            }
            tex.Apply();
            return tex;
        }

        Texture2D SoftDisc(int size, float hardness = 0.85f)
        {
            var tex = NewTexture(size, size, FilterMode.Bilinear, TextureWrapMode.Clamp);
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = 1f - Mathf.SmoothStep(hardness, 1f, d);
                if (hardness < 0.5f) a = Mathf.Pow(Mathf.Clamp01(1f - d), 2f);
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        Texture2D CloudTexture(System.Random rnd, int w, int h)
        {
            var tex = NewTexture(w, h, FilterMode.Point, TextureWrapMode.Repeat);
            var px = new Color32[w * h];
            const int cloudCount = 5;
            for (int c = 0; c < cloudCount; c++)
            {
                int cx = c * (w / cloudCount) + rnd.Next(0, w / cloudCount / 2);
                int puffs = rnd.Next(3, 6);
                for (int p = 0; p < puffs; p++)
                {
                    int px0 = cx + p * rnd.Next(8, 14);
                    int py0 = rnd.Next(14, 26);
                    int r = rnd.Next(9, 18);
                    for (int y = Mathf.Max(0, py0 - r); y < Mathf.Min(h, py0 + r); y++)
                    for (int x = px0 - r; x < px0 + r; x++)
                    {
                        int dx = x - px0, dy = (y - py0) * 2; // squashed puffs
                        if (dx * dx + dy * dy > r * r || y < 8) continue;
                        byte shade = (byte)(y < 12 ? 225 : 255); // flat, slightly shaded bottom
                        px[y * w + ((x % w) + w) % w] = new Color32(shade, shade, (byte)Mathf.Min(255, shade + 8), 255);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        Texture2D SkylineTexture(System.Random rnd, int w, int h, Color32 body, int minH, int maxH, float litChance, Color32 lit)
        {
            var tex = NewTexture(w, h, FilterMode.Point, TextureWrapMode.Repeat);
            var px = new Color32[w * h];

            void Fill(int x0, int y0, int bw, int bh, Color32 c)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y0 + bh); y++)
                for (int x = x0; x < x0 + bw; x++)
                    px[y * w + ((x % w) + w) % w] = c; // wrap horizontally so the strip tiles seamlessly
            }

            int cursor = 0;
            while (cursor < w)
            {
                int bw = rnd.Next(26, 74);
                int bh = rnd.Next(minH, maxH);
                if (rnd.NextDouble() < 0.12) bh = Mathf.Min(h - 30, bh + rnd.Next(40, 90)); // occasional tower
                Fill(cursor, 0, bw, bh, body);

                // Roof details
                double roll = rnd.NextDouble();
                if (roll < 0.25)
                {
                    int ax = cursor + rnd.Next(3, bw - 3);
                    Fill(ax, bh, 1, rnd.Next(8, 26), body); // antenna
                }
                else if (roll < 0.45)
                {
                    int tx = cursor + rnd.Next(2, Mathf.Max(3, bw - 12));
                    Fill(tx, bh, 9, 7, body);               // water tank
                    Fill(tx + 1, bh + 7, 7, 2, body);
                }
                else if (roll < 0.6)
                {
                    Fill(cursor + 2, bh, bw - 4, 3, body);  // stepped roof
                    Fill(cursor + 6, bh + 3, Mathf.Max(2, bw - 12), 3, body);
                }

                // Windows
                for (int wy = 8; wy + 4 < bh - 4; wy += 7)
                for (int wx = 4; wx + 3 < bw - 3; wx += 6)
                {
                    if (rnd.NextDouble() > litChance) continue;
                    float k = 0.55f + (float)rnd.NextDouble() * 0.45f;
                    var c = new Color32((byte)(lit.r * k), (byte)(lit.g * k), (byte)(lit.b * k), 255);
                    Fill(cursor + wx, wy, 3, 4, c);
                }

                cursor += bw + rnd.Next(0, 7);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
