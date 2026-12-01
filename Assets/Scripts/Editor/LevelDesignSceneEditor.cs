using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using RisingTide.Multiplayer.Editor;

namespace RisingTide.LevelDesign.Editor
{
    /// <summary>
    /// Creates a clean starter level-design scene (<c>Assets/Scenes/LevelDesign.unity</c>) modelled after
    /// <c>KitTest.unity</c>: lighting, ground plane, <c>PlayerStart</c>, <c>Checkpoints</c>, <c>KillZone</c>,
    /// a starter rooftop cluster using the <c>Assets/Kit/Buildings</c> prefabs, and the multiplayer camera/network rig.
    /// </summary>
    public static class LevelDesignSceneEditor
    {
        public const string ScenePath = "Assets/Scenes/LevelDesign.unity";
        const string BuildingFolder = "Assets/Kit/Buildings";
        const string MaterialFolder = "Assets/Kit/Materials";

        [MenuItem("Tools/Level Design/Create Starter Level Scene")]
        public static void CreateStarterLevelScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            MultiplayerSetupEditor.BuildNetworkPrefabs();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Match KitTest's clean daylight readability.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.46f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.24f, 0.23f);

            var sunGo = new GameObject("Directional Light");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
            if (profile != null)
            {
                var volumeGo = new GameObject("Global Volume");
                var volume = volumeGo.AddComponent<Volume>();
                volume.sharedProfile = profile;
            }

            // Ground plane.
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.5f, 60f);
            ground.transform.localScale = new Vector3(240f, 1f, 240f);
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/KIT_Ground.mat");
            if (groundMat != null) ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Organized level design hierarchy.
            var levelRoot = new GameObject("Level");
            var buildingsGroup = new GameObject("Buildings").transform;
            buildingsGroup.SetParent(levelRoot.transform, false);
            var planksGroup = new GameObject("Planks_And_Bridges").transform;
            planksGroup.SetParent(levelRoot.transform, false);
            var structuresGroup = new GameObject("WallRun_Structures").transform;
            structuresGroup.SetParent(levelRoot.transform, false);

            // Starter rooftop cluster: two buildings connected by a jump/plank to expand from.
            PlaceKitBuilding(buildingsGroup, "BLD_01_StorageRoof", new Vector3(-11f, 0f, 0f));
            PlaceKitBuilding(buildingsGroup, "BLD_02_LandingRoof", new Vector3(-9f, 0f, 24.5f));
            PlaceKitBuilding(buildingsGroup, "BLD_07_ScaffoldTower", new Vector3(-9f, 0f, 47f));

            // Starter plank connecting BLD_01's storage roof edge to BLD_02.
            CreatePlank(planksGroup, "Starter_Plank_01_to_02", new Vector3(0f, 14f, 19.5f), new Vector3(0f, 13.5f, 25f), 1.4f);

            // Player spawn on BLD_01's west deck (roof Y = 12 m), facing north toward BLD_02.
            var spawn = new GameObject("PlayerStart").transform;
            spawn.position = new Vector3(-5f, 12f, 10f);
            spawn.rotation = Quaternion.Euler(0f, 15f, 0f);

            // Checkpoints.
            var checkpoints = new GameObject("Checkpoints").transform;
            CreateCheckpoint(checkpoints, "CP_Start", spawn.position, 15f, new Vector3(4f, 3f, 4f));
            CreateCheckpoint(checkpoints, "CP_Roof_02", new Vector3(0f, 13.5f, 30f), 0f, new Vector3(5f, 3f, 5f));

            // KillZone at street level.
            var killZone = new GameObject("KillZone");
            killZone.transform.position = new Vector3(0f, 2f, 60f);
            var kzBox = killZone.AddComponent<BoxCollider>();
            kzBox.isTrigger = true;
            kzBox.size = new Vector3(240f, 4f, 240f);
            killZone.AddComponent<KillZone>().SetDefaultSpawn(spawn);

            // Camera rig + NetworkManagerRig so pressing Play immediately supports Host / Client.
            MultiplayerSetupEditor.EnsureSceneCameraAndEvents(
                spawn.position + new Vector3(0f, 1.5f, 0f),
                spawn.rotation);
            MultiplayerSetupEditor.AddMultiplayerRigToOpenScene();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);

            Selection.activeGameObject = levelRoot;
            Debug.Log($"Level Design: created starter scene at {ScenePath} and added it to Build Settings.");
        }

        static void PlaceKitBuilding(Transform parent, string prefabName, Vector3 position)
        {
            string path = $"{BuildingFolder}/{prefabName}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogWarning($"Level Design: kit building not found at {path}");
                return;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.position = position;
        }

        static void CreatePlank(Transform parent, string name, Vector3 from, Vector3 to, float width)
        {
            Vector3 span = to - from;
            float length = span.magnitude;
            if (length < 0.05f) return;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);

            Quaternion rot = Quaternion.LookRotation(span.normalized, Vector3.up);
            Vector3 normal = rot * Vector3.up;
            const float thickness = 0.15f;
            go.transform.position = (from + to) * 0.5f - normal * (thickness * 0.5f);
            go.transform.rotation = rot;
            go.transform.localScale = new Vector3(width, thickness, length);

            Material plankMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/KIT_Plank.mat");
            if (plankMat != null) go.GetComponent<Renderer>().sharedMaterial = plankMat;
        }

        static void CreateCheckpoint(Transform parent, string name, Vector3 feetPos, float yaw, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(feetPos, Quaternion.Euler(0f, yaw, 0f));
            var trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, size.y * 0.5f, 0f);
            trigger.size = size;
            go.AddComponent<Checkpoint>();
        }

        static void AddSceneToBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == scenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }
    }
}
