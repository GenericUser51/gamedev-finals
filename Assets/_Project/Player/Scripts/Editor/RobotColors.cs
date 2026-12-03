using System.IO;
using UnityEditor;
using UnityEngine;

namespace Showrunner.Player.Editor
{
    public class RobotColors : ScriptableObject
    {
        public const string GeneratedFolder = "Assets/Quad.Vertex/Generated";
        const string AssetPath = GeneratedFolder + "/RobotColors.asset";
        const string PalettePath = GeneratedFolder + "/RobotPalette.png";

        public Color body = new Color32(0xE6, 0xE2, 0xDA, 0xFF);
        public Color accents = new Color32(0xF2, 0x6A, 0x1B, 0xFF);
        public Color trim = new Color32(0x8E, 0x94, 0x9A, 0xFF);
        public Color panels = new Color32(0x45, 0x4A, 0x50, 0xFF);
        public Color dark = new Color32(0x1A, 0x1C, 0x1F, 0xFF);
        [Range(0f, 1f)] public float metallic = 0.15f;
        [Range(0f, 1f)] public float smoothness = 0.3f;

        [MenuItem("Tools/Player/Robot Colors")]
        static void Select() => Selection.activeObject = GetOrCreate();

        public static RobotColors GetOrCreate()
        {
            var colors = AssetDatabase.LoadAssetAtPath<RobotColors>(AssetPath);
            if (colors != null) return colors;
            if (!AssetDatabase.IsValidFolder(GeneratedFolder)) return null;
            colors = CreateInstance<RobotColors>();
            AssetDatabase.CreateAsset(colors, AssetPath);
            colors.Apply();
            return colors;
        }

        public static void ApplyIfPresent()
        {
            RobotColors colors = GetOrCreate();
            if (colors != null) colors.Apply();
        }

        void OnValidate()
        {
            EditorApplication.delayCall += () => { if (this != null) Apply(); };
        }

        public void Apply()
        {
            const int width = 450, stripe = 75;
            Color[] topToBottom = { trim, panels, dark, body, accents };
            var tex = new Texture2D(width, stripe * 5, TextureFormat.RGB24, false);
            var pixels = new Color[width * stripe * 5];
            for (int s = 0; s < 5; s++)
            {
                int rowStart = (4 - s) * stripe;
                for (int y = rowStart; y < rowStart + stripe; y++)
                    for (int x = 0; x < width; x++)
                        pixels[y * width + x] = topToBottom[s];
            }
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(PalettePath, tex.EncodeToPNG());
            DestroyImmediate(tex);
            AssetDatabase.ImportAsset(PalettePath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(PalettePath) is TextureImporter importer)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);

            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { GeneratedFolder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || !mat.HasProperty("_BaseMap")) continue;
                mat.SetTexture("_BaseMap", palette);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                mat.SetFloat("_EnvironmentReflections", 1f);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
