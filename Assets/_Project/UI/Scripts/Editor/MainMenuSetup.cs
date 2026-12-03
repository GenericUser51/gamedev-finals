using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Showrunner.UI.Editor
{
    /// <summary>
    /// Puts MainMenu first and Rooftops second in Build Settings (once per project, automatically),
    /// makes Play in the Editor start from MainMenu whatever scene is open (toggle under Tools > UI),
    /// and adds menu items to redo that or open the menu scene.
    /// </summary>
    [InitializeOnLoad]
    static class MainMenuSetup
    {
        const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        const string GameScenePath = "Assets/_Project/Scenes/Rooftops.unity";
        const string PlayFromMenuItem = "Tools/UI/Play From Main Menu";

        static string DoneKey => "Showrunner.UI.BuildScenesSetup." + Application.dataPath.GetHashCode();
        static string PlayFromMenuKey => "Showrunner.UI.PlayFromMainMenu." + Application.dataPath.GetHashCode();

        static bool PlayFromMenu
        {
            get => EditorPrefs.GetBool(PlayFromMenuKey, true);
            set => EditorPrefs.SetBool(PlayFromMenuKey, value);
        }

        static MainMenuSetup()
        {
            EditorApplication.delayCall += ApplyPlayModeStartScene;
            if (EditorPrefs.GetBool(DoneKey, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (ConfigureBuildScenes()) EditorPrefs.SetBool(DoneKey, true);
            };
        }

        [MenuItem(PlayFromMenuItem)]
        static void TogglePlayFromMenu()
        {
            PlayFromMenu = !PlayFromMenu;
            ApplyPlayModeStartScene();
            Debug.Log(PlayFromMenu ? "Play now starts from the MainMenu scene." : "Play now starts from the open scene.");
        }

        [MenuItem(PlayFromMenuItem, true)]
        static bool TogglePlayFromMenuValidate()
        {
            Menu.SetChecked(PlayFromMenuItem, PlayFromMenu);
            return true;
        }

        /// <summary>Play starts from MainMenu (the open scenes come back when you stop), unless turned off.</summary>
        static void ApplyPlayModeStartScene()
        {
            EditorSceneManager.playModeStartScene = PlayFromMenu ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) : null;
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
