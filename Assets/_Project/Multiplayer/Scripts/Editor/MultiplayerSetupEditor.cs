using System.IO;
using Showrunner.Player;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using NetworkPlayer = Showrunner.Multiplayer.NetworkPlayer;

namespace Showrunner.Multiplayer.Editor
{
    public static class MultiplayerSetupEditor
    {
        public const string PrefabFolder = "Assets/_Project/Multiplayer/Prefabs";
        public const string NetworkPlayerPrefabPath = PrefabFolder + "/NetworkPlayer.prefab";
        public const string NetworkManagerPrefabPath = PrefabFolder + "/NetworkManagerRig.prefab";
        public const string DefaultPrefabsListPath = "Assets/DefaultNetworkPrefabs.asset";

        const string PlayerPrefabPath = "Assets/_Project/Player/Prefabs/Player.prefab";
        const string BodyModelPath = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";
        const string BodyControllerPath = "Assets/_Project/Player/Animations/AC_PlayerBody.controller";
        const string PlayerRigPath = "Assets/_Project/Player/Prefabs/PlayerRig.prefab";

        [MenuItem("Tools/Multiplayer/Build Network Prefabs")]
        public static void BuildNetworkPrefabs()
        {
            EnsureFolder(PrefabFolder);

            GameObject playerPrefab = BuildNetworkPlayerPrefab();
            RegisterInDefaultPrefabsList(playerPrefab);
            BuildNetworkManagerPrefab(playerPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Multiplayer: built {NetworkPlayerPrefabPath} and {NetworkManagerPrefabPath}.", playerPrefab);
        }

        [MenuItem("Tools/Multiplayer/Add Multiplayer Rig To Open Scene")]
        public static void AddMultiplayerRigToOpenScene()
        {
            if (!File.Exists(NetworkManagerPrefabPath) || !File.Exists(NetworkPlayerPrefabPath))
                BuildNetworkPrefabs();

            EnsureSceneCameraAndEvents();

            foreach (PlayerMovement offlinePlayer in Object.FindObjectsByType<PlayerMovement>(FindObjectsInactive.Exclude))
            {
                if (offlinePlayer.GetComponent<NetworkObject>() != null) continue;
                Undo.RecordObject(offlinePlayer.gameObject, "Disable Offline Player");
                offlinePlayer.gameObject.SetActive(false);
            }

            if (Object.FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include) == null)
            {
                var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkManagerPrefabPath);
                var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                rig.name = "NetworkManagerRig";
                Undo.RegisterCreatedObjectUndo(rig, "Add NetworkManagerRig");
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log("Multiplayer: added NetworkManagerRig and verified scene camera/UI setup.");
        }

        public static void EnsureSceneCameraAndEvents(Vector3? initialCameraPos = null, Quaternion? initialCameraRot = null)
        {
            bool hasMainCamera = Camera.main != null;
            bool hasVcam = Object.FindAnyObjectByType<CinemachineVirtualCameraBase>(FindObjectsInactive.Exclude) != null;
            bool hasEventSystem = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include) != null;
            if (hasMainCamera && hasVcam && hasEventSystem) return;

            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerRigPath);
            if (rigPrefab == null)
            {
                Debug.LogWarning($"Multiplayer: could not find {PlayerRigPath} to copy MainCamera/Cinemachine rig.");
                return;
            }

            var tempRig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            PrefabUtility.UnpackPrefabInstance(tempRig, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

            Transform cam = tempRig.transform.Find("MainCamera");
            Transform vcam = tempRig.transform.Find("PlayerFollowCamera");
            var eventSystem = tempRig.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true);

            var camGroup = GameObject.Find("SceneCameraRig");
            if (camGroup == null)
            {
                camGroup = new GameObject("SceneCameraRig");
                Undo.RegisterCreatedObjectUndo(camGroup, "Create SceneCameraRig");
            }

            if (!hasMainCamera && cam != null) Place(cam, camGroup.transform, initialCameraPos, initialCameraRot);

            if (!hasVcam && vcam != null)
            {
                Place(vcam, camGroup.transform, initialCameraPos, initialCameraRot);
                if (vcam.TryGetComponent(out CinemachineVirtualCameraBase follow)) follow.Follow = null;
            }

            if (!hasEventSystem && eventSystem != null) eventSystem.transform.SetParent(camGroup.transform, true);

            Object.DestroyImmediate(tempRig);
        }

        static void Place(Transform t, Transform parent, Vector3? position, Quaternion? rotation)
        {
            t.SetParent(parent, true);
            if (position.HasValue) t.position = position.Value;
            if (rotation.HasValue) t.rotation = rotation.Value;
        }

        static GameObject BuildNetworkPlayerPrefab()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (source == null) throw new FileNotFoundException("Missing Player prefab", PlayerPrefabPath);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "NetworkPlayer";

            try
            {
                AddIfMissing<PlayerMovement>(instance);
                AddIfMissing<PlayerLook>(instance);
                AddIfMissing<PlayerCamera>(instance);
                AddIfMissing<PlayerArms>(instance);
                AddIfMissing<PlayerSpeedFov>(instance);
                ConfigureBodyAnimator(AddIfMissing<PlayerBodyAnimator>(instance));

                AddIfMissing<NetworkObject>(instance);
                var netTransform = AddIfMissing<NetworkTransform>(instance);
                netTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
                netTransform.Interpolate = true;

                AddIfMissing<NetworkPlayer>(instance);
                AddIfMissing<NetworkPlayerBodySync>(instance);

                return PrefabUtility.SaveAsPrefabAsset(instance, NetworkPlayerPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static void BuildNetworkManagerPrefab(GameObject playerPrefab)
        {
            var root = new GameObject("NetworkManagerRig");
            try
            {
                var transport = root.AddComponent<UnityTransport>();
                var nm = root.AddComponent<NetworkManager>();
                root.AddComponent<MultiplayerSpawnManager>();

                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    PlayerPrefab = playerPrefab,
                    EnableSceneManagement = true,
                    ForceSamePrefabs = true,
                };

                var prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabsListPath);
                if (prefabsList != null) nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabsList);

                PrefabUtility.SaveAsPrefabAsset(root, NetworkManagerPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void RegisterInDefaultPrefabsList(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabsListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, DefaultPrefabsListPath);
            }

            if (list.Contains(prefab)) return;
            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
        }

        static void ConfigureBodyAnimator(PlayerBodyAnimator body)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BodyModelPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BodyControllerPath);

            var so = new SerializedObject(body);
            if (model != null) so.FindProperty("modelPrefab").objectReferenceValue = model;
            if (controller != null) so.FindProperty("controller").objectReferenceValue = controller;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static T AddIfMissing<T>(GameObject target) where T : Component =>
            target.TryGetComponent(out T existing) ? existing : target.AddComponent<T>();

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
