using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Showrunner.Art.Editor
{
    public static class SurfaceDetailBuilder
    {
        public const string Folder = "Assets/_Project/Art/Surface";
        const string ShaderName = "Showrunner/KitSurface";
        const int Size = 512;
        const string BuildingMaterial = "Assets/_Project/Level/Kit/Materials/M_Building.mat";
        const float DetailAmount = 0.4f;
        const float BumpAmount = 0.15f;
        const float MacroAmount = 0.7f;

        delegate void Sampler(float u, float v, out float albedo, out float height, out float smooth);

        struct Setup
        {
            public string Top, Side;
            public float TopTile, SideTile, Strength, Bump, Macro;
            public Setup(string top, string side, float topTile, float sideTile, float strength = 1f, float bump = 1f, float macro = 0.35f)
            {
                Top = top; Side = side; TopTile = topTile; SideTile = sideTile; Strength = strength; Bump = bump; Macro = macro;
            }
        }

        static readonly Dictionary<string, Setup> Materials = new Dictionary<string, Setup>
        {
            { "Assets/_Project/Level/City/KIT_Greybox.mat", new Setup("Roof", "Concrete", 6f, 4f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Roof.mat", new Setup("Roof", "Concrete", 6f, 4f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Facade.mat", new Setup("Roof", "Concrete", 6f, 4f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Raised.mat", new Setup("Concrete", "Concrete", 4f, 4f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Ledge.mat", new Setup("Concrete", "Concrete", 3f, 3f, 0.8f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Ground.mat", new Setup("Asphalt", "Concrete", 5f, 4f, 1f, 1f, 0.45f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Post.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Pipe.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Scaffold.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Storage.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Billboard.mat", new Setup("Metal", "Metal", 2f, 2f, 0.7f) },
            { "Assets/_Project/Level/Kit/Materials/M_Kit_Plank.mat", new Setup("Wood", "Wood", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_Concrete.mat", new Setup("Concrete", "Concrete", 3f, 3f) },
            { "Assets/Kit/Props/Materials/PROP_Brick.mat", new Setup("Concrete", "Concrete", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_SteelDark.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_MetalMid.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_MetalLight.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_SafetyOrange.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_SafetyYellow.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_DrumBlue.mat", new Setup("Metal", "Metal", 1.5f, 1.5f) },
            { "Assets/Kit/Props/Materials/PROP_GeneratorGreen.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_MeshPanel.mat", new Setup("Metal", "Metal", 2f, 2f) },
            { "Assets/Kit/Props/Materials/PROP_SolarBlue.mat", new Setup("Metal", "Metal", 2f, 2f, 0.5f) },
            { "Assets/Kit/Props/Materials/PROP_BeaconRed.mat", new Setup("Metal", "Metal", 1f, 1f, 0.5f) },
            { "Assets/Kit/Props/Materials/PROP_TankWood.mat", new Setup("Wood", "Wood", 3.5f, 3.5f, 0.8f) },
            { "Assets/Kit/Props/Materials/PROP_CushionFabric.mat", new Setup("Concrete", "Concrete", 1f, 1f, 0.5f, 0.4f, 0f) },
        };

        [MenuItem("Tools/Art/Build Surface Detail")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            var textures = new Dictionary<string, Texture2D>
            {
                { "Concrete", Write("Concrete", Concrete, 5f) },
                { "Roof", Write("Roof", Roof, 4f) },
                { "Asphalt", Write("Asphalt", Asphalt, 5f) },
                { "Metal", Write("Metal", Metal, 3f) },
                { "Wood", Write("Wood", Wood, 6f) },
            };

            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new System.Exception(ShaderName + " not found");
            int converted = 0;
            foreach (var kv in Materials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(kv.Key);
                if (mat == null) continue;
                Color color = mat.GetColor("_BaseColor");
                float smooth = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.1f;
                float metal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                if (mat.shader != shader) mat.shader = shader;
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", smooth);
                mat.SetFloat("_Metallic", metal);
                Setup s = kv.Value;
                mat.SetTexture("_TopDetail", textures[s.Top]);
                mat.SetTexture("_SideDetail", textures[s.Side]);
                mat.SetFloat("_TopTile", s.TopTile);
                mat.SetFloat("_SideTile", s.SideTile);
                mat.SetFloat("_DetailStrength", s.Strength * DetailAmount);
                mat.SetFloat("_BumpStrength", s.Bump * BumpAmount);
                mat.SetFloat("_MacroStrength", s.Macro * MacroAmount);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                converted++;
            }
            var building = AssetDatabase.LoadAssetAtPath<Material>(BuildingMaterial);
            if (building != null && building.HasProperty("_RoofDetail"))
            {
                building.SetTexture("_RoofDetail", textures["Roof"]);
                building.SetFloat("_RoofDetailStrength", DetailAmount);
                building.SetFloat("_RoofBumpStrength", 0.4f * BumpAmount);
                building.SetFloat("_RoofMacroStrength", 0.4f * MacroAmount);
                EditorUtility.SetDirty(building);
                converted++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Surface detail: {textures.Count} textures, {converted} materials");
        }

        static Texture2D Write(string name, Sampler sampler, float bumpScale)
        {
            var height = new float[Size * Size];
            var albedo = new float[Size * Size];
            var smooth = new float[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    sampler((x + 0.5f) / Size, (y + 0.5f) / Size, out float a, out float h, out float s);
                    int i = y * Size + x;
                    albedo[i] = a; height[i] = h; smooth[i] = s;
                }

            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float dx = height[y * Size + (x + 1) % Size] - height[y * Size + (x + Size - 1) % Size];
                    float dy = height[((y + 1) % Size) * Size + x] - height[((y + Size - 1) % Size) * Size + x];
                    Vector3 n = new Vector3(-dx * bumpScale, -dy * bumpScale, 1f).normalized;
                    int i = y * Size + x;
                    pixels[i] = new Color32(Byte(albedo[i]), Byte(n.x * 0.5f + 0.5f), Byte(n.y * 0.5f + 0.5f), Byte(smooth[i]));
                }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            tex.SetPixels32(pixels);
            tex.Apply();
            string path = $"{Folder}/T_Detail_{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static byte Byte(float v) => (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f);

        static void Concrete(float u, float v, out float albedo, out float height, out float smooth)
        {
            float f = Fbm(u, v, 4, 4, 6, 1);
            float fine = Noise(u, v, 128, 128, 13);
            float stain = Smooth(0.56f, 0.74f, Fbm(u, v, 2, 2, 4, 7));
            float pore = Noise(u, v, 256, 256, 11) > 0.9f ? 1f : 0f;
            albedo = 0.5f + (f - 0.5f) * 0.32f + (fine - 0.5f) * 0.08f - stain * 0.1f - pore * 0.12f;
            height = f * 0.5f + fine * 0.25f - pore * 0.5f;
            smooth = 0.5f - stain * 0.08f - pore * 0.1f;
        }

        static void Roof(float u, float v, out float albedo, out float height, out float smooth)
        {
            float g = Noise(u, v, 192, 192, 21);
            float g2 = Noise(u, v, 96, 96, 23);
            float speck = g > 0.8f ? (g - 0.8f) * 5f : 0f;
            float pit = g < 0.18f ? (0.18f - g) * 5f : 0f;
            float patch = Smooth(0.62f, 0.7f, Fbm(u, v, 3, 3, 3, 25));
            float sv = Mathf.Repeat(v * 2f, 1f);
            float seam = 1f - Smooth(0f, 0.012f, Mathf.Min(sv, 1f - sv));
            float tone = Fbm(u, v, 6, 6, 4, 27);
            albedo = 0.5f + (tone - 0.5f) * 0.22f + speck * 0.16f - pit * 0.16f + (g2 - 0.5f) * 0.08f - patch * 0.08f - seam * 0.04f;
            height = g * 0.35f + g2 * 0.2f + seam * 0.25f;
            smooth = 0.5f - speck * 0.08f + patch * 0.06f;
        }

        static void Asphalt(float u, float v, out float albedo, out float height, out float smooth)
        {
            float g = Noise(u, v, 256, 256, 61);
            float g2 = Noise(u, v, 128, 128, 63);
            float speck = g > 0.84f ? (g - 0.84f) * 6f : 0f;
            float tone = Fbm(u, v, 4, 4, 5, 65);
            float wear = Smooth(0.58f, 0.75f, Fbm(u, v, 2, 2, 4, 67));
            albedo = 0.5f + (tone - 0.5f) * 0.25f + speck * 0.18f + (g2 - 0.5f) * 0.06f + wear * 0.06f;
            height = g * 0.3f + g2 * 0.2f;
            smooth = 0.5f + wear * 0.08f - speck * 0.06f;
        }

        static void Metal(float u, float v, out float albedo, out float height, out float smooth)
        {
            float m = Fbm(u, v, 3, 3, 4, 41);
            float grime = Smooth(0.6f, 0.8f, Fbm(u, v, 4, 4, 5, 43));
            float scratch = Mathf.Pow(Noise(u, v, 3, 160, 47), 14f) * 1.4f;
            float dent = Fbm(u, v, 8, 8, 3, 49);
            albedo = 0.5f + (m - 0.5f) * 0.1f - grime * 0.12f + scratch * 0.18f;
            height = dent * 0.12f - scratch * 0.3f;
            smooth = 0.5f + scratch * 0.15f - grime * 0.18f;
        }

        static void Wood(float u, float v, out float albedo, out float height, out float smooth)
        {
            const int Boards = 8;
            int board = Mathf.FloorToInt(v * Boards);
            float bv = Mathf.Repeat(v * Boards, 1f);
            float gap = 1f - Smooth(0f, 0.05f, Mathf.Min(bv, 1f - bv));
            float grain = Noise(u, v, 2, 96, 51 + board * 7);
            float fine = Noise(u, v, 8, 256, 59 + board * 7);
            float tone = (Hash(board, 0, 53) - 0.5f) * 0.16f;
            albedo = 0.5f + tone + (grain - 0.5f) * 0.2f + (fine - 0.5f) * 0.06f - gap * 0.35f;
            height = grain * 0.25f + fine * 0.1f - gap * 0.8f;
            smooth = 0.5f - gap * 0.2f;
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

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

        static float Noise(float u, float v, int px, int py, int seed)
        {
            float x = u * px, y = v * py;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int ax = Mod(x0, px), bx = Mod(x0 + 1, px), ay = Mod(y0, py), by = Mod(y0 + 1, py);
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int px, int py, int octaves, int seed)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, px, py, seed + i * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                px *= 2;
                py *= 2;
            }
            return sum / norm;
        }
    }
}
