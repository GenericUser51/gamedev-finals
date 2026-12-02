using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Showrunner.UI.Editor
{
    static class GameUIMenu
    {
        [MenuItem("Tools/UI/Add Game UI To Open Scene")]
        static void AddGameUI()
        {
            var existing = Object.FindAnyObjectByType<GameUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("GameUI is already in this scene.", existing);
                return;
            }

            var go = new GameObject("GameUI");
            go.AddComponent<GameUI>();
            Undo.RegisterCreatedObjectUndo(go, "Add Game UI");
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log("Added GameUI. Press Play to see the main menu, HUD and pause menu.", go);
        }
    }
}
