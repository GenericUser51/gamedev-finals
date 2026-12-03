using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Showrunner.Art.Editor
{
    public static class DecalBuilder
    {
        public const string Folder = "Assets/_Project/Art/Decals";
        const string RootName = "_RoofDecals";
        const int Size = 512;
        static readonly string[] Renderers = { "Assets/_Project/Settings/PC_Renderer.asset", "Assets/_Project/Settings/Mobile_Renderer.asset" };

        enum Kind { Stain, Ring, Streak, Patch, Cracks, Puddle }

        struct Entry
        {
            public string Name; public Kind Kind; public int Seed; public float Weight, MinSize, MaxSize;
            public Entry(string name, Kind kind, int seed, float weight, float min, float max)
            {
                Name = name; Kind = kind; Seed = seed; Weight = weight; MinSize = min; MaxSize = max;
            }
        }

        static readonly Entry[] Entries =
        {
            new Entry("StainA", Kind.Stain, 3, 3f, 2f, 5f),
            new Entry("StainB", Kind.Stain, 17, 3f, 1.5f, 4f),
            new Entry("Ring", Kind.Ring, 29, 2f, 1.5f, 3.5f),
            new Entry("Streak", Kind.Streak, 41, 1.5f, 2f, 5f),
            new Entry("Patch", Kind.Patch, 53, 1.2f, 1.5f, 3f),
            new Entry("Cracks", Kind.Cracks, 67, 1.5f, 1.5f, 3.5f),
            new Entry("Puddle", Kind.Puddle, 79, 1f, 1.2f, 2.5f),
        };

        [MenuItem("Tools/Art/Build Decals")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Shader shader = Shader.Find("Shader Graphs/Decal");
            if (shader == null) throw new System.Exception("Shader Graphs/Decal not found");
            foreach (Entry e in Entries)
            {
                Texture2D tex = WriteTexture(e);
                string path = $"{Folder}/M_Decal_{e.Name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                mat.SetTexture("Base_Map", tex);
                mat.SetFloat("Normal_Blend", 0f);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
            foreach (string r in Renderers) EnsureFeature(r);
            AssetDatabase.SaveAssets();
            Debug.Log($"Decals: {Entries.Length} materials");
        }

        [MenuItem("Tools/Art/Scatter Roof Decals")]
        public static void Scatter()
        {
            Build();
            var scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject g in scene.GetRootGameObjects())
                if (g.name == RootName) Object.DestroyImmediate(g);
            var root = new GameObject(RootName);
            root.isStatic = true;

            var mats = new Material[Entries.Length];
            float total = 0f;
            for (int i = 0; i < Entries.Length; i++)
            {
                mats[i] = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/M_Decal_{Entries[i].Name}.mat");
                total += Entries[i].Weight;
            }

            Bounds area = SceneBounds();
            var rnd = new System.Random(1234);
            const float Step = 6f;
            int placed = 0;
            for (float x = area.min.x; x < area.max.x; x += Step)
                for (float z = area.min.z; z < area.max.z; z += Step)
                {
                    if (rnd.NextDouble() > 0.42) continue;
                    var p = new Vector3(x + (float)rnd.NextDouble() * Step, area.max.y + 50f, z + (float)rnd.NextDouble() * Step);
                    if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, area.size.y + 100f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < 0.95f || hit.point.y < 4f) continue;
                    if (!RoofSurface(hit.collider)) continue;

                    float pick = (float)rnd.NextDouble() * total;
                    int k = 0;
                    while (k < Entries.Length - 1 && pick > Entries[k].Weight) { pick -= Entries[k].Weight; k++; }
                    Entry e = Entries[k];
                    float size = Mathf.Lerp(e.MinSize, e.MaxSize, (float)rnd.NextDouble());
                    if (!Flat(hit.point, size * 0.45f)) continue;

                    var go = new GameObject($"Decal_{e.Name}");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = hit.point;
                    float yaw = (float)rnd.NextDouble() * 360f;
                    go.transform.rotation = Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
                    go.isStatic = true;
                    var d = go.AddComponent<DecalProjector>();
                    d.material = mats[k];
                    float stretch = e.Kind == Kind.Streak ? 0.45f : 1f;
                    d.size = new Vector3(size, size * stretch, 2f);
                    d.pivot = Vector3.zero;
                    d.drawDistance = 90f;
                    d.fadeScale = 0.85f;
                    d.fadeFactor = Mathf.Lerp(0.6f, 1f, (float)rnd.NextDouble());
                    placed++;
                }

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"Decals: placed {placed} on roofs in {scene.name}");
        }

        static bool RoofSurface(Collider c)
        {
            Renderer r = c.GetComponent<Renderer>();
            if (r == null) r = c.GetComponentInParent<Renderer>();
            if (r == null || r.sharedMaterial == null) return true;
            string n = r.sharedMaterial.name;
            return !(n.StartsWith("PROP_") || n.Contains("Glass") || n.Contains("Plank") || n.Contains("Scaffold") || n.Contains("Ledge"));
        }

        static bool Flat(Vector3 at, float r)
        {
            Vector3[] offsets = { new Vector3(r, 0, r), new Vector3(-r, 0, r), new Vector3(r, 0, -r), new Vector3(-r, 0, -r) };
            foreach (Vector3 o in offsets)
            {
                if (!Physics.Raycast(at + o + Vector3.up * 3f, Vector3.down, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore)) return false;
                if (Mathf.Abs(h.point.y - at.y) > 0.25f) return false;
            }
            return true;
        }

        static Bounds SceneBounds()
        {
            bool any = false;
            var b = new Bounds();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (r.bounds.size.x > 400f || r.bounds.size.z > 400f) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static void EnsureFeature(string path)
        {
            var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
            if (data == null) return;
            DecalRendererFeature feature = null;
            foreach (ScriptableRendererFeature f in data.rendererFeatures)
                if (f is DecalRendererFeature d) feature = d;
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<DecalRendererFeature>();
                feature.name = "Decal";
                AssetDatabase.AddObjectToAsset(feature, data);
                var so = new SerializedObject(data);
                SerializedProperty list = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var fso = new SerializedObject(feature);
            SerializedProperty settings = fso.FindProperty("m_Settings");
            SerializedProperty technique = settings.FindPropertyRelative("technique");
            int screenSpace = System.Array.FindIndex(technique.enumNames, n => n.Replace(" ", "") == "ScreenSpace");
            if (screenSpace >= 0) technique.enumValueIndex = screenSpace;
            settings.FindPropertyRelative("maxDrawDistance").floatValue = 120f;
            SerializedProperty screen = settings.FindPropertyRelative("screenSpaceSettings");
            SerializedProperty blend = screen?.FindPropertyRelative("normalBlend");
            if (blend != null) blend.enumValueIndex = 0;
            fso.ApplyModifiedPropertiesWithoutUndo();
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
        }

        static Texture2D WriteTexture(Entry e)
        {
            var px = new Color32[Size * Size];
            float[] alpha = new float[Size * Size];
            float[] tone = new float[Size * Size];
            if (e.Kind == Kind.Cracks) Cracks(alpha, e.Seed);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size * 2f - 1f, v = (y + 0.5f) / Size * 2f - 1f;
                    int i = y * Size + x;
                    float a = alpha[i], t = 0f;
                    switch (e.Kind)
                    {
                        case Kind.Stain: a = Blob(u, v, e.Seed, 0.75f) * 0.55f; t = 0.15f; break;
                        case Kind.Ring:
                        {
                            float b = Blob(u, v, e.Seed, 0.8f);
                            float edge = Mathf.Clamp01(1f - Mathf.Abs(b - 0.15f) * 6f);
                            a = b * 0.22f + edge * 0.45f; t = 0.2f; break;
                        }
                        case Kind.Streak: a = Blob(u * 0.6f, v * 1.6f, e.Seed, 0.85f) * (0.35f + 0.2f * Noise(u * 2f, v * 18f, e.Seed + 5)) ; t = 0.1f; break;
                        case Kind.Patch:
                        {
                            float box = Mathf.Max(Mathf.Abs(u + 0.03f * Noise(v * 6f, 0, e.Seed)), Mathf.Abs(v + 0.03f * Noise(u * 6f, 1, e.Seed)));
                            float inside = 1f - Smooth(0.6f, 0.63f, box);
                            float rim = Mathf.Clamp01(1f - Mathf.Abs(box - 0.6f) * 40f);
                            a = inside * (0.35f + 0.1f * Noise(u * 8f, v * 8f, e.Seed + 3)) + rim * 0.4f; t = 0.05f; break;
                        }
                        case Kind.Cracks: a = Mathf.Clamp01(a) * 0.8f * (1f - Smooth(0.75f, 1f, Mathf.Sqrt(u * u + v * v))); t = 0f; break;
                        case Kind.Puddle:
                        {
                            float b = Blob(u, v, e.Seed, 0.7f);
                            a = Smooth(0.05f, 0.35f, b) * 0.6f; t = 0.25f; break;
                        }
                    }
                    alpha[i] = Mathf.Clamp01(a);
                    tone[i] = t;
                }
            for (int i = 0; i < px.Length; i++)
            {
                float t = tone[i];
                var c = new Color(0.1f + t * 0.1f, 0.09f + t * 0.1f, 0.08f + t * 0.12f, Mathf.Clamp01(alpha[i] * 1.35f));
                px[i] = c;
            }
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string path = $"{Folder}/T_Decal_{e.Name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Blob(float u, float v, int seed, float radius)
        {
            float warpU = u + (Noise(u * 2f, v * 2f, seed) - 0.5f) * 0.5f;
            float warpV = v + (Noise(u * 2f, v * 2f, seed + 1) - 0.5f) * 0.5f;
            float r = Mathf.Sqrt(warpU * warpU + warpV * warpV) / radius;
            float detail = Noise(u * 6f, v * 6f, seed + 2) * 0.5f + Noise(u * 14f, v * 14f, seed + 3) * 0.5f;
            return Mathf.Clamp01((1f - r) * 1.6f - (1f - detail) * 0.5f) * (1f - Smooth(0.85f, 1f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))));
        }

        static void Cracks(float[] alpha, int seed)
        {
            var rnd = new System.Random(seed);
            var walkers = new List<(Vector2 p, float angle, int life, float width)>();
            for (int i = 0; i < 3; i++)
                walkers.Add((new Vector2(Size * 0.5f, Size * 0.5f), (float)rnd.NextDouble() * Mathf.PI * 2f, 140 + rnd.Next(80), 2.2f));
            while (walkers.Count > 0)
            {
                var (p, angle, life, width) = walkers[walkers.Count - 1];
                walkers.RemoveAt(walkers.Count - 1);
                for (int s = 0; s < life; s++)
                {
                    angle += ((float)rnd.NextDouble() - 0.5f) * 0.5f;
                    p += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 1.5f;
                    float w = width * (1f - s / (float)life * 0.7f);
                    Stamp(alpha, p, w);
                    if (rnd.NextDouble() < 0.02 && width > 1.2f)
                        walkers.Add((p, angle + (rnd.NextDouble() < 0.5 ? 0.8f : -0.8f), life / 2, width * 0.6f));
                }
            }
        }

        static void Stamp(float[] alpha, Vector2 p, float r)
        {
            int x0 = Mathf.FloorToInt(p.x - r - 1), x1 = Mathf.CeilToInt(p.x + r + 1);
            int y0 = Mathf.FloorToInt(p.y - r - 1), y1 = Mathf.CeilToInt(p.y + r + 1);
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(Size - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(Size - 1, x1); x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), p);
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    int i = y * Size + x;
                    alpha[i] = Mathf.Max(alpha[i], a);
                }
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Noise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
