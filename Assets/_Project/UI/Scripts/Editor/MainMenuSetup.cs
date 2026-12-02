using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Showrunner.UI.Editor
{
    /// <summary>
    /// Puts MainMenu first and Rooftops second in Build Settings (once per project, automatically),
    /// and adds menu items to redo that or open the menu scene.
    /// </summary>
    [InitializeOnLoad]
    static class MainMenuSetup
    {
        const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string GameScenePath = "Assets/_Project/Scenes/Rooftops.unity";

        static string DoneKey => "Showrunner.UI.BuildScenesSetup." + Application.dataPath.GetHashCode();

        static MainMenuSetup()
        {
            if (EditorPrefs.GetBool(DoneKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (ConfigureBuildScenes()) EditorPrefs.SetBool(DoneKey, true);
            };
        }

        [MenuItem("Tools/UI/Add Main Menu + Rooftops To Build Settings")]
        static void ConfigureBuildScenesMenu()
        {
            if (ConfigureBuildScenes())
                Debug.Log("Build Settings: MainMenu is scene 0, Rooftops is scene 1.");
        }

        [MenuItem("Tools/UI/Open Main Menu Scene")]
        static void OpenMenuScene()
        {
            if (!File.Exists(MenuScenePath))
            {
                Debug.LogError($"Missing {MenuScenePath}.");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(MenuScenePath);
        }

        static bool ConfigureBuildScenes()
        {
            if (!File.Exists(MenuScenePath)) return false;

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == MenuScenePath || s.path == GameScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));
            if (File.Exists(GameScenePath)) scenes.Insert(1, new EditorBuildSettingsScene(GameScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            return true;
        }
    }
}
