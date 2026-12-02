using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Showrunner.UI
{
    public enum LaunchMode { None, SinglePlayer, Host, Client, Server }

    /// <summary>
    /// Hand-off between the MainMenu scene and the game scene: what the player chose in the menu,
    /// and a status message to show when coming back (e.g. "Disconnected").
    /// </summary>
    public static class MenuLaunch
    {
        public static LaunchMode Mode { get; set; }
        public static string Address { get; set; } = "127.0.0.1";
        public static ushort Port { get; set; } = 7777;
        public static string ReturnMessage { get; set; }

        /// <summary>NetworkManagerRig prefab handed over by the menu, used if the game scene's GameUI has none assigned.</summary>
        public static GameObject NetworkRigPrefab { get; set; }

        /// <summary>True once the game was started from the MainMenu scene (so "Main Menu" should go back there).</summary>
        public static bool CameFromMenu { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Mode = LaunchMode.None;
            ReturnMessage = null;
            CameFromMenu = false;
        }

        public static LaunchMode Consume()
        {
            LaunchMode m = Mode;
            Mode = LaunchMode.None;
            return m;
        }
    }

    /// <summary>Loads scenes by name. In the Editor it also works for scenes that aren't in Build Settings yet.</summary>
    public static class SceneLoader
    {
        public static bool InBuildSettings(string sceneName)
        {
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
                if (Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i)) == sceneName)
                    return true;
            return false;
        }

        public static bool Exists(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            if (InBuildSettings(sceneName)) return true;
#if UNITY_EDITOR
            return FindEditorScenePath(sceneName) != null;
#else
            return false;
#endif
        }

        public static AsyncOperation LoadAsync(string sceneName)
        {
            if (InBuildSettings(sceneName)) return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            string path = FindEditorScenePath(sceneName);
            if (path != null)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            Debug.LogError($"SceneLoader: scene '{sceneName}' is not in Build Settings.");
            return null;
        }

#if UNITY_EDITOR
        static string FindEditorScenePath(string sceneName)
        {
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:Scene " + sceneName))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == sceneName && path.StartsWith("Assets/")) return path;
            }
            return null;
        }
#endif
    }
}
