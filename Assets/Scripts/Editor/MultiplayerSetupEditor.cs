using System;
using System.IO;
using StarterAssets;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using NetworkPlayer = RisingTide.Multiplayer.NetworkPlayer;

namespace RisingTide.Multiplayer.Editor
{
    /// <summary>
    /// Builds the Netcode for GameObjects prefabs (<c>NetworkPlayer.prefab</c> and <c>NetworkManagerRig.prefab</c>),
    /// registers them in <c>Assets/DefaultNetworkPrefabs.asset</c>, and provides menu helpers to wire any scene
    /// for Host/Client multiplayer testing.
    /// </summary>
    public static class MultiplayerSetupEditor
    {
        public const string PrefabFolder = "Assets/Prefabs/Multiplayer";
        public const string NetworkPlayerPrefabPath = PrefabFolder + "/NetworkPlayer.prefab";
        public const string NetworkManagerPrefabPath = PrefabFolder + "/NetworkManagerRig.prefab";
        public const string DefaultPrefabsListPath = "Assets/DefaultNetworkPrefabs.asset";

        const string PlayerCapsulePrefabPath = "Assets/Starter Assets/Runtime/FirstPersonController/Prefabs/PlayerCapsule.prefab";
        const string BodyModelPath = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";
        const string BodyControllerPath = "Assets/Animations/Player/PlayerBody.controller";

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

            // Disable any offline single-player capsule so NetworkManager owns player spawning.
            foreach (FirstPersonController offlinePlayer in Object.FindObjectsByType<FirstPersonController>(FindObjectsInactive.Exclude))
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

            if (!hasMainCamera || !hasVcam || !hasEventSystem)
            {
                string rigPath = KowloonSpawn.FindPlayerRigPath();
                if (rigPath == null)
                {
                    Debug.LogWarning("Multiplayer: could not find NestedParent_Unpack prefab to copy MainCamera/Cinemachine rig.");
                    return;
                }

                var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(rigPath);
                var tempRig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
                PrefabUtility.UnpackPrefabInstance(tempRig, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

                Transform cam = tempRig.transform.Find("MainCamera");
                Transform vcam = tempRig.transform.Find("PlayerFollowCamera");
                Transform events = tempRig.transform.Find("UI_EventSystem")
                                ?? tempRig.GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true)?.transform;

                var camGroup = GameObject.Find("SceneCameraRig") ?? new GameObject("SceneCameraRig");
                Undo.RegisterCreatedObjectUndo(camGroup, "Create SceneCameraRig");

                if (!hasMainCamera && cam != null)
                {
                    cam.SetParent(camGroup.transform, true);
                    if (initialCameraPos.HasValue) cam.position = initialCameraPos.Value;
                    if (initialCameraRot.HasValue) cam.rotation = initialCameraRot.Value;
                }

                if (!hasVcam && vcam != null)
                {
                    vcam.SetParent(camGroup.transform, true);
                    if (initialCameraPos.HasValue) vcam.position = initialCameraPos.Value;
                    if (initialCameraRot.HasValue) vcam.rotation = initialCameraRot.Value;
#pragma warning disable CS0618
                    var legacyVcam = vcam.GetComponent<CinemachineVirtualCamera>();
                    if (legacyVcam != null)
                    {
                        legacyVcam.Follow = null;
                        legacyVcam.m_Lens.FieldOfView = 80f;
                    }
#pragma warning restore CS0618
                }

                if (!hasEventSystem && events != null)
                    events.SetParent(camGroup.transform, true);

                Object.DestroyImmediate(tempRig);
            }
        }

        static GameObject BuildNetworkPlayerPrefab()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerCapsulePrefabPath);
            if (source == null)
                throw new FileNotFoundException("Missing Starter Assets PlayerCapsule prefab", PlayerCapsulePrefabPath);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "NetworkPlayer";

            try
            {
                // Match the parkour movement & add-on stack used in KitTest.
                var fpc = instance.GetComponent<FirstPersonController>();
                if (fpc != null)
                {
                    fpc.MoveSpeed = 6f;
                    fpc.SprintSpeed = 11f;
                    fpc.JumpHeight = 1.2f;
                    fpc.Gravity = -16.5f;
                    fpc.FallGravityMultiplier = 2f;
                    fpc.ApexGravityBlend = 2f;
                    fpc.TopClamp = 89f;
                    fpc.BottomClamp = -89f;
                }

                AddIfMissing<FirstPersonCrouchSlide>(instance);
                AddIfMissing<FirstPersonMomentum>(instance);
                AddIfMissing<FirstPersonMantle>(instance);
                AddIfMissing<FirstPersonWallRun>(instance);
                AddIfMissing<FirstPersonCameraTilt>(instance);
                var sprintFov = AddIfMissing<FirstPersonSprintFov>(instance);
                ConfigureSprintFov(sprintFov);
                AddIfMissing<FirstPersonCameraBob>(instance);
                AddIfMissing<FirstPersonGrab>(instance);

                var bodyAnimator = AddIfMissing<PlayerBodyAnimator>(instance);
                ConfigureBodyAnimator(bodyAnimator);

                // Netcode components (client-authoritative parkour transform + synced body animation).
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
                root.AddComponent<MultiplayerSessionUI>();

                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    PlayerPrefab = playerPrefab,
                    EnableSceneManagement = true,
                    ForceSamePrefabs = true,
                };

                var prefabsList = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(DefaultPrefabsListPath);
                if (prefabsList != null)
                    nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabsList);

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

            if (!list.Contains(prefab))
            {
                list.Add(new NetworkPrefab { Prefab = prefab });
                EditorUtility.SetDirty(list);
            }
        }

        static void ConfigureSprintFov(FirstPersonSprintFov fov)
        {
            if (fov == null) return;
            var so = new SerializedObject(fov);
            so.FindProperty("normalFov").floatValue = 80f;
            so.FindProperty("sprintFov").floatValue = 70f;
            so.FindProperty("maxFov").floatValue = 100f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureBodyAnimator(PlayerBodyAnimator body)
        {
            if (body == null) return;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BodyModelPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BodyControllerPath);

            var so = new SerializedObject(body);
            if (model != null) so.FindProperty("modelPrefab").objectReferenceValue = model;
            if (controller != null) so.FindProperty("controller").objectReferenceValue = controller;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static T AddIfMissing<T>(GameObject target) where T : Component
        {
            return target.GetComponent<T>() ?? target.AddComponent<T>();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
