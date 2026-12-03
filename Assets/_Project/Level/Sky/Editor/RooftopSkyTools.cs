using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Showrunner.Level.Editor
{
    public static class RooftopSkyTools
    {
        const string Folder = "Assets/_Project/Level/Sky";
        const string MaterialPath = Folder + "/M_RooftopSky.mat";

        [MenuItem("Tools/Level/Apply Rooftop Sky")]
        public static void Apply()
        {
            var shader = Shader.Find("Showrunner/RooftopSky");
            if (shader == null) { Debug.LogError("Showrunner/RooftopSky shader not found."); return; }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_RooftopSky" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else if (mat.shader != shader) mat.shader = shader;

            Light sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in Object.FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            if (sun != null)
            {
                Vector3 towardsSun = -sun.transform.forward;
                mat.SetVector("_SunDirection", new Vector4(towardsSun.x, towardsSun.y, towardsSun.z, 0f));
                RenderSettings.sun = sun;
            }
            EditorUtility.SetDirty(mat);

            RenderSettings.skybox = mat;
            Color far = mat.GetColor("_SkylineFar"), haze = mat.GetColor("_HorizonColor");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(far, haze, 0.35f);
            RenderSettings.fogStartDistance = 160f;
            RenderSettings.fogEndDistance = 650f;
            DynamicGI.UpdateEnvironment();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"Rooftop sky applied to {EditorSceneManager.GetActiveScene().name}" + (sun != null ? $", sun from {sun.name}." : " (no sun light found)."));
        }
    }
}
