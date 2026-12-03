using System.IO;
using UnityEditor;
using UnityEngine;

namespace Showrunner.Player.Editor
{
    /// <summary>
    /// The robot body's colours. The Quad.Vertex robot is coloured by a palette texture of five flat stripes; this
    /// repaints that palette and points the robot body's materials at it. Edit the colours on the asset
    /// (Tools → Player → Robot Colors) and the robot updates straight away.
    ///
    /// Only these colours are ours: the palette, the asset and the robot body itself are made on each computer from
    /// that person's own copy of the Asset Store pack (see RobotBodyBuilder), in Assets/Quad.Vertex/Generated.
    /// </summary>
    public class RobotColors : ScriptableObject
    {
        public const string GeneratedFolder = "Assets/Quad.Vertex/Generated";
        const string AssetPath = GeneratedFolder + "/RobotColors.asset";
        const string PalettePath = GeneratedFolder + "/RobotPalette.png";

        [Tooltip("Main body panels (green on the original).")]
        public Color body = new Color32(0xE6, 0xE2, 0xDA, 0xFF);
        [Tooltip("Accents and lights (gold on the original).")]
        public Color accents = new Color32(0xF2, 0x6A, 0x1B, 0xFF);
        [Tooltip("Trim (light grey on the original).")]
        public Color trim = new Color32(0x8E, 0x94, 0x9A, 0xFF);
        [Tooltip("Joints and inner panels (dark grey on the original).")]
        public Color panels = new Color32(0x45, 0x4A, 0x50, 0xFF);
        [Tooltip("Deepest parts (black on the original).")]
        public Color dark = new Color32(0x1A, 0x1C, 0x1F, 0xFF);
        [Range(0f, 1f)] public float metallic = 0.15f;
        [Range(0f, 1f)] public float smoothness = 0.3f;

        [MenuItem("Tools/Player/Robot Colors")]
        static void Select() => Selection.activeObject = GetOrCreate();

        public static RobotColors GetOrCreate()
        {
            var colors = AssetDatabase.LoadAssetAtPath<RobotColors>(AssetPath);
            if (colors != null) return colors;
            if (!AssetDatabase.IsValidFolder(GeneratedFolder)) return null;   // no robot body built yet
            colors = CreateInstance<RobotColors>();
            AssetDatabase.CreateAsset(colors, AssetPath);
            colors.Apply();
            return colors;
        }

        /// <summary>Applies the saved colours, if there's a robot body to colour (called after it's rebuilt).</summary>
        public static void ApplyIfPresent()
        {
            RobotColors colors = GetOrCreate();
            if (colors != null) colors.Apply();
        }

        void OnValidate()
        {
            // Wait for the inspector change to settle; asset writes aren't allowed during OnValidate.
            EditorApplication.delayCall += () => { if (this != null) Apply(); };
        }

        public void Apply()
        {
            // Same layout as the original 450×375 palette, top to bottom: trim, panels, dark, body, accents.
            const int width = 450, stripe = 75;
            Color[] topToBottom = { trim, panels, dark, body, accents };
            var tex = new Texture2D(width, stripe * 5, TextureFormat.RGB24, false);
            var pixels = new Color[width * stripe * 5];
            for (int s = 0; s < 5; s++)
            {
                int rowStart = (4 - s) * stripe;   // texture rows run bottom to top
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
