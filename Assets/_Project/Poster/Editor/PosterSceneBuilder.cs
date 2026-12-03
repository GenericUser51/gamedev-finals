using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Showrunner.Poster.Editor
{
    public static class PosterSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Poster.unity";
        const string RobotPrefabPath = "Assets/Quad.Vertex/Generated/RobotBody.prefab";
        const string Ual1Path = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";
        const string Ual2Path = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL2_Standard.fbx";
        const string SourceSkyPath = "Assets/_Project/Level/Sky/M_RooftopSky.mat";
        const string PosterSkyPath = "Assets/_Project/Poster/Materials/M_PosterSky.mat";
        const string GhostMatPath = "Assets/_Project/Poster/Materials/M_SandevistanGhost.mat";
        const string LogoTexturePath = "Assets/_Project/Poster/Textures/T_RooftopsLogo.png";
        const string VolumeProfilePath = "Assets/_Project/Settings/Rooftops_Volume.asset";
        const string PosterVolumePath = "Assets/_Project/Poster/Poster_Volume.asset";
        const string BuildingFolder = "Assets/_Project/Level/Kit/Prefabs/";
        const string PropFolder = "Assets/Kit/Props/";

        [MenuItem("Tools/Poster/Build Poster Scene")]
        public static void BuildPosterScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Dictionary<string, AnimationClip> clips = LoadAnimationClips();

            Transform envRoot = new GameObject("Environment").transform;
            Transform propsRoot = new GameObject("Props").transform;
            Transform skylineRoot = new GameObject("Skyline").transform;
            Transform runnersRoot = new GameObject("Runners").transform;
            Transform lightsRoot = new GameObject("Lighting").transform;

            BuildRooftops(envRoot, propsRoot);
            BuildSkyline(skylineRoot);
            BuildRunners(runnersRoot, clips);
            BuildLightingAndAtmosphere(lightsRoot);
            BuildCamerasAndTitle();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("Poster scene built and saved to " + ScenePath);
        }

        public static Dictionary<string, AnimationClip> LoadAnimationClips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (string path in new[] { Ual1Path, Ual2Path })
            {
                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    {
                        string key = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                        clips[key] = clip;
                    }
                }
            }
            return clips;
        }

        static void BuildRooftops(Transform envRoot, Transform propsRoot)
        {
            GameObject launch = PlaceBuilding(envRoot, "BLD_02_LandingRoof.prefab", "LaunchRoof", 0f);
            if (launch != null)
            {
                Bounds b = MeasureBodyBounds(launch);
                Vector3 shift = new Vector3(-1.10f - b.max.x, 0f - b.max.y, 1.6f - b.center.z);
                launch.transform.position += shift;
            }

            GameObject landing = PlaceBuilding(envRoot, "BLD_03A_DropRoof.prefab", "LandingRoof", 180f);
            if (landing != null)
            {
                Bounds b = MeasureBodyBounds(landing);
                Vector3 shift = new Vector3(3.15f - b.min.x, -1.55f - b.max.y, 0.2f - b.center.z);
                landing.transform.position += shift;
            }

            PlaceProp(propsRoot, "PROP_HVAC_CompactRTU.prefab", new Vector3(-5.2f, 0f, 3.8f), 14f, 1f);
            PlaceProp(propsRoot, "PROP_Duct_Straight4m.prefab", new Vector3(-4.8f, 0f, 0.7f), 90f, 1f);
            PlaceProp(propsRoot, "PROP_Light_TwinFlood.prefab", new Vector3(-4.2f, 0f, -0.9f), 45f, 1f);
            PlaceProp(propsRoot, "PROP_Condenser_TwinSideBySide.prefab", new Vector3(-6.2f, 0f, -0.5f), 0f, 1f);

            PlaceProp(propsRoot, "PROP_HVAC_Unit.prefab", new Vector3(6.8f, -1.55f, 4.6f), -12f, 1f);
            PlaceProp(propsRoot, "PROP_Vent_TurbineLarge.prefab", new Vector3(4.6f, -1.55f, -0.6f), 0f, 1f);
            PlaceProp(propsRoot, "PROP_Beacon_SingleMast.prefab", new Vector3(3.75f, -1.55f, -1.4f), 0f, 1f);
            PlaceProp(propsRoot, "PROP_Antenna_TripodMast.prefab", new Vector3(6.6f, -1.55f, 7.2f), 20f, 1.2f);
            PlaceProp(propsRoot, "PROP_WaterTower.prefab", new Vector3(8.8f, -1.55f, 9.5f), -18f, 1.05f);
        }

        static void BuildSkyline(Transform skylineRoot)
        {
            var towers = new (string prefab, Vector3 pos, float yaw, float scale, float roofY)[]
            {
                ("BLD_16_Skyscraper.prefab", new Vector3(-24f, 0f, 32f), 12f, 1.25f, 12f),
                ("BLD_17_OfficeTower.prefab", new Vector3(-20f, 0f, 60f), -8f, 1.45f, 18f),
                ("BLD_23_ClockTower.prefab", new Vector3(-32f, 0f, 84f), 25f, 1.65f, 26f),
                ("BLD_18_AtriumTower.prefab", new Vector3(-16f, 0f, 112f), 0f, 1.7f, 16f),

                ("BLD_20_SkybridgeTowers.prefab", new Vector3(25f, 0f, 36f), -18f, 1.2f, 13f),
                ("BLD_19_GapTower.prefab", new Vector3(21f, 0f, 66f), 10f, 1.45f, 19f),
                ("BLD_16_Skyscraper.prefab", new Vector3(34f, 0f, 90f), -22f, 1.65f, 28f),
                ("BLD_15_FinishTower.prefab", new Vector3(17f, 0f, 120f), 180f, 1.55f, 17f),

                ("BLD_12_Penthouse.prefab", new Vector3(-7f, 0f, 44f), 15f, 0.95f, -7f),
                ("BLD_04_ApartmentBlock.prefab", new Vector3(6f, 0f, 52f), -10f, 1.0f, -6f),
                ("BLD_17_OfficeTower.prefab", new Vector3(-4f, 0f, 135f), 5f, 1.45f, 3f),
                ("BLD_18_AtriumTower.prefab", new Vector3(7f, 0f, 152f), -15f, 1.55f, 5f),
                ("BLD_16_Skyscraper.prefab", new Vector3(-26f, 0f, 148f), 8f, 2.0f, 24f),
                ("BLD_19_GapTower.prefab", new Vector3(28f, 0f, 145f), -12f, 1.95f, 22f),
            };

            for (int i = 0; i < towers.Length; i++)
            {
                var t = towers[i];
                GameObject go = PlaceBuilding(skylineRoot, t.prefab, $"Skyline_{i:00}", t.yaw);
                if (go == null) continue;
                go.transform.localScale = Vector3.one * t.scale;
                Bounds b = MeasureVisualBounds(go);
                go.transform.position = new Vector3(t.pos.x - b.center.x, t.roofY - b.max.y, t.pos.z - b.center.z);
                StripBackdropComponents(go);
            }

            PlaceProp(skylineRoot, "PROP_Antenna_LatticeTower.prefab", new Vector3(15.5f, 2.0f, 32f), -10f, 1.4f);
            PlaceProp(skylineRoot, "PROP_HighRise_Spire10m.prefab", new Vector3(-19.5f, 17.5f, 60f), 0f, 1.2f);
        }

        static void BuildRunners(Transform runnersRoot, Dictionary<string, AnimationClip> clips)
        {
            GameObject robotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotPrefabPath);
            if (robotPrefab == null)
            {
                Debug.LogError("PosterSceneBuilder: missing " + RobotPrefabPath);
                return;
            }

            AnimationClip leapClip = FindClip(clips, "NinjaJump_Idle_Loop", "Jump_Loop", "Jump_Start");
            AnimationClip jumpStartClip = FindClip(clips, "Jump_Start", "NinjaJump_Start", "Jump_Loop");
            AnimationClip sprintClip = FindClip(clips, "Sprint_Loop", "Jog_Fwd_Loop");
            Material ghostTemplate = CreateGhostTemplateMaterial();

            GameObject lead = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab, runnersRoot);
            lead.name = "Runner_Lead";
            lead.transform.position = new Vector3(0.50f, 1.12f, 0.20f);
            lead.transform.rotation = Quaternion.Euler(12f, 118f, -14f);
            PosterRunnerPose leadPose = lead.AddComponent<PosterRunnerPose>();
            leadPose.Configure(
                leapClip,
                0.35f,
                new Color(0.96f, 0.95f, 0.92f, 1f),
                new Color(1f, 0.45f, 0.10f, 1f));

            if (ghostTemplate != null)
            {
                BuildLeadSandevistanTrail(runnersRoot, robotPrefab, ghostTemplate, lead.transform, leapClip, jumpStartClip);
            }

            GameObject chaser = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab, runnersRoot);
            chaser.name = "Runner_Chaser";
            chaser.transform.position = new Vector3(-2.15f, 0.0f, 1.61f);
            chaser.transform.rotation = Quaternion.Euler(7f, 118f, -5f);
            PosterRunnerPose chaserPose = chaser.AddComponent<PosterRunnerPose>();
            chaserPose.Configure(
                sprintClip,
                0.02f,
                new Color(0.12f, 0.12f, 0.13f, 1f),
                new Color(0.96f, 0.22f, 0.18f, 1f));

            if (ghostTemplate != null)
            {
                BuildChaserSandevistanTrail(runnersRoot, robotPrefab, ghostTemplate, chaser.transform, sprintClip);
            }
        }

        static void BuildLeadSandevistanTrail(Transform parent, GameObject robotPrefab, Material template, Transform lead, AnimationClip leapClip, AnimationClip jumpStartClip)
        {
            Transform trailRoot = new GameObject("Runner_Lead_Sandevistan").transform;
            trailRoot.SetParent(parent, false);

            var steps = new (Vector3 offset, Vector3 eulerOffset, AnimationClip clip, float time, Color core, Color rim, float opacity, int order)[]
            {
                (new Vector3(-1.14f, 0.08f, 0.58f), new Vector3(-3f, -6f, 6f), leapClip, 0.14f, new Color(0.42f, 0.34f, 0.68f), new Color(0.78f, 0.62f, 1.15f), 0.18f, 0),
                (new Vector3(-0.74f, 0.04f, 0.38f), new Vector3(-2f, -4f, 4f), leapClip, 0.21f, new Color(0.95f, 0.38f, 0.22f), new Color(1.55f, 0.70f, 0.38f), 0.30f, 1),
                (new Vector3(-0.36f, 0.01f, 0.18f), new Vector3(-1f, -2f, 2f), leapClip, 0.28f, new Color(1.00f, 0.62f, 0.20f), new Color(1.65f, 1.05f, 0.38f), 0.44f, 2),
            };

            for (int i = 0; i < steps.Length; i++)
            {
                var s = steps[i];
                GameObject ghost = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab, trailRoot);
                ghost.name = $"LeadGhost_{i}";
                ghost.transform.position = lead.position + s.offset;
                ghost.transform.rotation = Quaternion.Euler(lead.eulerAngles + s.eulerOffset);
                PosterRunnerPose pose = ghost.AddComponent<PosterRunnerPose>();
                pose.Configure(s.clip, s.time, null, null, false);
                PosterSandevistanGhost fx = ghost.AddComponent<PosterSandevistanGhost>();
                fx.Configure(template, s.core, s.rim, s.opacity, s.order);
            }
        }

        static void BuildChaserSandevistanTrail(Transform parent, GameObject robotPrefab, Material template, Transform chaser, AnimationClip sprintClip)
        {
            Transform trailRoot = new GameObject("Runner_Chaser_Sandevistan").transform;
            trailRoot.SetParent(parent, false);

            var steps = new (Vector3 offset, float time, Color core, Color rim, float opacity, int order)[]
            {
                (new Vector3(-1.38f, 0f, 0.73f), 0.78f, new Color(0.32f, 0.30f, 0.46f), new Color(0.60f, 0.56f, 0.82f), 0.16f, 0),
                (new Vector3(-0.92f, 0f, 0.49f), 0.86f, new Color(0.88f, 0.28f, 0.18f), new Color(1.42f, 0.50f, 0.28f), 0.28f, 1),
                (new Vector3(-0.46f, 0f, 0.25f), 0.94f, new Color(0.92f, 0.16f, 0.16f), new Color(1.55f, 0.32f, 0.28f), 0.42f, 2),
            };

            for (int i = 0; i < steps.Length; i++)
            {
                var s = steps[i];
                GameObject ghost = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab, trailRoot);
                ghost.name = $"ChaserGhost_{i}";
                ghost.transform.position = chaser.position + s.offset;
                ghost.transform.rotation = chaser.rotation;
                PosterRunnerPose pose = ghost.AddComponent<PosterRunnerPose>();
                pose.Configure(sprintClip, s.time, null, null, false);
                PosterSandevistanGhost fx = ghost.AddComponent<PosterSandevistanGhost>();
                fx.Configure(template, s.core, s.rim, s.opacity, s.order);
            }
        }

        static Texture2D LoadLogoTexture()
        {
            if (AssetImporter.GetAtPath(LogoTexturePath) is TextureImporter importer)
            {
                bool dirty = importer.textureType != TextureImporterType.Default
                    || !importer.alphaIsTransparency
                    || importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.Uncompressed
                    || importer.npotScale != TextureImporterNPOTScale.None
                    || importer.wrapMode != TextureWrapMode.Clamp;
                if (dirty)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.filterMode = FilterMode.Bilinear;
                    importer.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(LogoTexturePath);
        }

        static Material CreateGhostTemplateMaterial()
        {
            Shader shader = Shader.Find("Showrunner/SandevistanGhost");
            if (shader == null)
            {
                Debug.LogError("PosterSceneBuilder: Showrunner/SandevistanGhost shader not found.");
                return null;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(GhostMatPath));
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(GhostMatPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "M_SandevistanGhost" };
                AssetDatabase.CreateAsset(mat, GhostMatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void BuildLightingAndAtmosphere(Transform lightsRoot)
        {
            var sunGo = new GameObject("SunLight");
            sunGo.transform.SetParent(lightsRoot, false);
            sunGo.transform.rotation = Quaternion.Euler(14f, 198f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.78f, 0.54f, 1f);
            sun.intensity = 2.9f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;

            var frontKeyGo = new GameObject("HeroFillLight");
            frontKeyGo.transform.SetParent(lightsRoot, false);
            frontKeyGo.transform.rotation = Quaternion.Euler(28f, 32f, 0f);
            Light frontKey = frontKeyGo.AddComponent<Light>();
            frontKey.type = LightType.Directional;
            frontKey.color = new Color(1f, 0.93f, 0.86f, 1f);
            frontKey.intensity = 0.58f;
            frontKey.shadows = LightShadows.None;

            var leadRimGo = new GameObject("LeadRimLight");
            leadRimGo.transform.SetParent(lightsRoot, false);
            leadRimGo.transform.position = new Vector3(1.5f, 3.2f, 1.8f);
            Light leadRim = leadRimGo.AddComponent<Light>();
            leadRim.type = LightType.Point;
            leadRim.color = new Color(1f, 0.68f, 0.34f, 1f);
            leadRim.intensity = 15f;
            leadRim.range = 8f;

            var chaserRimGo = new GameObject("ChaserRimLight");
            chaserRimGo.transform.SetParent(lightsRoot, false);
            chaserRimGo.transform.position = new Vector3(-0.7f, 2.5f, 2.6f);
            Light chaserRim = chaserRimGo.AddComponent<Light>();
            chaserRim.type = LightType.Point;
            chaserRim.color = new Color(1f, 0.78f, 0.52f, 1f);
            chaserRim.intensity = 11f;
            chaserRim.range = 8f;

            Material skyMat = CreatePosterSkyMaterial(sun);
            if (skyMat != null) RenderSettings.skybox = skyMat;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.34f, 0.42f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.70f, 0.56f, 0.46f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.19f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.95f, 0.75f, 0.58f, 1f);
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 195f;
            DynamicGI.UpdateEnvironment();

            VolumeProfile profile = CreatePosterVolumeProfile();
            if (profile != null)
            {
                var volGo = new GameObject("PosterVolume");
                volGo.transform.SetParent(lightsRoot, false);
                Volume vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 10f;
                vol.sharedProfile = profile;
            }
        }

        static VolumeProfile CreatePosterVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PosterVolumePath);
            if (profile == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PosterVolumePath));
                if (!AssetDatabase.CopyAsset(VolumeProfilePath, PosterVolumePath))
                    return AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
                profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PosterVolumePath);
            }
            if (profile == null) return null;

            if (profile.TryGet(out ShadowsMidtonesHighlights smh))
            {
                smh.shadows.Override(new Vector4(1f, 1f, 1f, 0f));
                smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
                smh.highlights.Override(new Vector4(1.06f, 1f, 0.92f, 0f));
                EditorUtility.SetDirty(smh);
            }
            if (profile.TryGet(out ColorAdjustments ca))
            {
                ca.contrast.Override(8f);
                ca.saturation.Override(8f);
                EditorUtility.SetDirty(ca);
            }
            if (profile.TryGet(out WhiteBalance wb))
            {
                wb.temperature.Override(6f);
                wb.tint.Override(1f);
                EditorUtility.SetDirty(wb);
            }
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void BuildCamerasAndTitle()
        {
            var stageGo = new GameObject("PosterTitleStage");
            stageGo.transform.position = new Vector3(0f, -2000f, 0f);

            var overlayCamGo = new GameObject("PosterOverlayCamera");
            overlayCamGo.transform.SetParent(stageGo.transform, false);
            overlayCamGo.transform.localPosition = Vector3.zero;
            overlayCamGo.transform.localRotation = Quaternion.identity;
            Camera overlayCam = overlayCamGo.AddComponent<Camera>();
            overlayCam.orthographic = true;
            overlayCam.orthographicSize = PosterTitleOverlay.PosterHeight * 0.5f;
            overlayCam.nearClipPlane = 0.1f;
            overlayCam.farClipPlane = 20f;
            overlayCam.cullingMask = 1 << 5;
            overlayCam.allowHDR = false;
            overlayCam.allowMSAA = true;
            UniversalAdditionalCameraData overlayData = overlayCam.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            overlayData.renderPostProcessing = false;

            var canvasGo = new GameObject("PosterTitleCanvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(stageGo.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, 5f);
            canvasGo.transform.localRotation = Quaternion.identity;
            PosterTitleOverlay titleOverlay = canvasGo.AddComponent<PosterTitleOverlay>();
            titleOverlay.LogoTexture = LoadLogoTexture();
            titleOverlay.Rebuild();

            var camGo = new GameObject("PosterCamera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(1.95f, 0.50f, -5.05f);
            camGo.transform.LookAt(new Vector3(-0.32f, 2.08f, 0.85f), Vector3.up);
            camGo.transform.Rotate(0f, 0f, -5.0f, Space.Self);

            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1200f;
            cam.cullingMask = ~(1 << 5);
            cam.allowHDR = true;
            cam.allowMSAA = true;

            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            camData.renderType = CameraRenderType.Base;
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.cameraStack.Clear();
            camData.cameraStack.Add(overlayCam);
        }

        static Material CreatePosterSkyMaterial(Light sun)
        {
            Material source = AssetDatabase.LoadAssetAtPath<Material>(SourceSkyPath);
            if (source == null) return null;

            Directory.CreateDirectory(Path.GetDirectoryName(PosterSkyPath));
            Material posterSky = AssetDatabase.LoadAssetAtPath<Material>(PosterSkyPath);
            if (posterSky == null)
            {
                posterSky = new Material(source) { name = "M_PosterSky" };
                AssetDatabase.CreateAsset(posterSky, PosterSkyPath);
            }
            else
            {
                posterSky.CopyPropertiesFromMaterial(source);
            }

            Vector3 toSun = -sun.transform.forward;
            posterSky.SetVector("_SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            posterSky.SetColor("_ZenithColor", new Color(0.11f, 0.19f, 0.39f, 1f));
            posterSky.SetColor("_MidColor", new Color(0.39f, 0.44f, 0.64f, 1f));
            posterSky.SetColor("_HorizonColor", new Color(1f, 0.72f, 0.48f, 1f));
            posterSky.SetColor("_GlowColor", new Color(1f, 0.54f, 0.18f, 1f));
            posterSky.SetColor("_CloudLit", new Color(1f, 0.85f, 0.68f, 1f));
            posterSky.SetColor("_CloudShade", new Color(0.46f, 0.45f, 0.60f, 1f));
            posterSky.SetFloat("_GlowStrength", 0.92f);
            posterSky.SetFloat("_SunSize", 0.045f);
            posterSky.SetFloat("_CloudCover", 0.46f);
            EditorUtility.SetDirty(posterSky);
            return posterSky;
        }

        static GameObject PlaceBuilding(Transform parent, string fileName, string instanceName, float yaw)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingFolder + fileName);
            if (prefab == null) return null;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = instanceName;
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        static void PlaceProp(Transform parent, string fileName, Vector3 basePos, float yaw, float scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropFolder + fileName);
            if (prefab == null) return;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            Bounds b = MeasureVisualBounds(go);
            go.transform.position = new Vector3(basePos.x, basePos.y - b.min.y, basePos.z);
        }

        static Bounds MeasureBodyBounds(GameObject root)
        {
            Transform body = root.transform.Find("Body");
            if (body != null && body.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
            {
                return TransformBounds(mf.sharedMesh.bounds, body.localToWorldMatrix);
            }
            return MeasureVisualBounds(root);
        }

        static Bounds MeasureVisualBounds(GameObject root)
        {
            Bounds bounds = new Bounds(root.transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return bounds;
        }

        static Bounds TransformBounds(Bounds local, Matrix4x4 matrix)
        {
            Vector3 c = matrix.MultiplyPoint3x4(local.center);
            Vector3 e = local.extents;
            Vector3 ax = matrix.MultiplyVector(new Vector3(e.x, 0f, 0f));
            Vector3 ay = matrix.MultiplyVector(new Vector3(0f, e.y, 0f));
            Vector3 az = matrix.MultiplyVector(new Vector3(0f, 0f, e.z));
            Vector3 worldExtents = new Vector3(
                Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x),
                Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y),
                Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, worldExtents * 2f);
        }

        static void StripBackdropComponents(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        static AnimationClip FindClip(Dictionary<string, AnimationClip> clips, params string[] candidates)
        {
            foreach (string name in candidates)
                if (clips.TryGetValue(name, out AnimationClip clip)) return clip;
            return null;
        }
    }
}
