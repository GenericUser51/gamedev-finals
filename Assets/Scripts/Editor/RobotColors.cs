using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The robot body's colours. The Quad.Vertex robot is coloured by a palette texture of five flat stripes; this
/// repaints that palette and points the robot body's materials at it. Edit the colours on the asset
/// (Tools → Player → Robot Colors) and the robot updates straight away.
/// The asset and palette live in Assets/Quad.Vertex/Generated with the rest of the robot body.
/// </summary>
public class RobotColors : ScriptableObject
{
    const string AssetPath = "Assets/Quad.Vertex/Generated/RobotColors.asset";
    const string PalettePath = "Assets/Quad.Vertex/Generated/RobotPalette.png";
    const string GeneratedFolder = "Assets/Quad.Vertex/Generated";

    // Defaults after an orange / black / grey / blue concept: orange shell, dark brown-black frame, worn grey
    // trim, light-blue lights.
    [Tooltip("Main body panels (green on the original).")]
    public Color body = new Color32(0xD4, 0x59, 0x2A, 0xFF);
    [Tooltip("Accents and lights (gold on the original).")]
    public Color accents = new Color32(0x6E, 0xC3, 0xE6, 0xFF);
    [Tooltip("Trim (light grey on the original).")]
    public Color trim = new Color32(0x8E, 0x92, 0x96, 0xFF);
    [Tooltip("Joints and inner panels (dark grey on the original).")]
    public Color panels = new Color32(0x3A, 0x2E, 0x28, 0xFF);
    [Tooltip("Deepest parts (black on the original).")]
    public Color dark = new Color32(0x1E, 0x19, 0x15, 0xFF);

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
        var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);

        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { GeneratedFolder }))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat == null || !mat.HasProperty("_BaseMap")) continue;
            mat.SetTexture("_BaseMap", palette);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }
        AssetDatabase.SaveAssets();
    }
}

/// <summary>Sets the robot's colours up the first time the editor loads after this was added.</summary>
[InitializeOnLoad]
static class RobotColorsAutoSetup
{
    static RobotColorsAutoSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Quad.Vertex/Generated/RobotBody.prefab") == null) return;
            if (AssetDatabase.LoadAssetAtPath<RobotColors>("Assets/Quad.Vertex/Generated/RobotColors.asset") == null)
                RobotColors.GetOrCreate();
        };
    }
}
