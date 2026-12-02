using UnityEditor;
using UnityEngine;

namespace Showrunner.Player.Editor
{
    public static class PlayerPrefabBuilder
    {
        public const string PlayerPrefabPath = "Assets/_Project/Player/Prefabs/Player.prefab";
        public const string RunnerProfilePath = "Assets/_Project/Player/Profiles/MP_Runner.asset";
        const string ArmMaterialPath = "Assets/_Project/Player/Materials/M_Player_Capsule.mat";
        const string ViewName = "View";
        const string CameraRootName = "PlayerCameraRoot";
        const float DefaultEyeHeight = 1.6f;

        [MenuItem("Tools/Player/Rebuild Player Prefab")]
        public static void Rebuild()
        {
            MovementProfile profile = EnsureProfile(RunnerProfilePath);
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                int removed = 0;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

                Ensure<PlayerInputState>(root);
                var movement = Ensure<PlayerMovement>(root);
                Ensure<PlayerLook>(root);
                var camera = Ensure<PlayerCamera>(root);
                Ensure<PlayerSpeedFov>(root);
                var arms = Ensure<PlayerArms>(root);

                var armsSo = new SerializedObject(arms);
                armsSo.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(ArmMaterialPath);
                armsSo.ApplyModifiedPropertiesWithoutUndo();

                Transform view = root.transform.Find(ViewName);
                if (view == null)
                {
                    view = new GameObject(ViewName).transform;
                    view.SetParent(root.transform, false);
                }
                view.localPosition = Vector3.zero;
                view.localRotation = Quaternion.identity;

                Transform cameraRoot = FindDeep(root.transform, CameraRootName);
                if (cameraRoot == null)
                {
                    cameraRoot = new GameObject(CameraRootName).transform;
                    cameraRoot.localPosition = Vector3.up * DefaultEyeHeight;
                }
                cameraRoot.SetParent(view, false);

                var so = new SerializedObject(movement);
                so.FindProperty("profile").objectReferenceValue = profile;
                so.FindProperty("viewRoot").objectReferenceValue = view;
                so.ApplyModifiedPropertiesWithoutUndo();

                var cameraSo = new SerializedObject(camera);
                cameraSo.FindProperty("cameraRoot").objectReferenceValue = cameraRoot;
                cameraSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log($"Player: rebuilt {PlayerPrefabPath} (removed {removed} missing script(s)), profile {RunnerProfilePath}.",
                          AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        static MovementProfile EnsureProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<MovementProfile>(path);
            if (profile != null) return profile;
            string folder = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'), System.IO.Path.GetFileName(folder));
            profile = ScriptableObject.CreateInstance<MovementProfile>();
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Ensure<T>(GameObject go) where T : Component =>
            go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();

        static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
