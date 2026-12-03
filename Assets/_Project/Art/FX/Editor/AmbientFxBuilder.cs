using System.Collections.Generic;
using System.IO;
using System.Linq;
using Showrunner.FX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Showrunner.Art.Editor
{
    public static class AmbientFxBuilder
    {
        public const string Folder = "Assets/_Project/Art/FX";
        const string RootName = "_AmbientFX";
        const string PlayerPrefab = "Assets/_Project/Player/Prefabs/Player.prefab";
        static readonly string[] SteamSources = { "Flue", "Vent_Mushroom", "Vent_Gooseneck", "Vent_Turbine", "Boiler", "CoolingTower", "SteamCage" };

        [MenuItem("Tools/Art/Build Ambient FX")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Material puff = ParticleMaterial("M_FX_Steam", Texture("T_FX_Puff", Puff), false);
            Material dot = ParticleMaterial("M_FX_Dust", Texture("T_FX_Dot", Dot), true);
            Material streak = ParticleMaterial("M_FX_SpeedLine", Texture("T_FX_Streak", Streak), true);
            Material bird = BirdMaterial();

            var scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject g in scene.GetRootGameObjects())
                if (g.name == RootName) Object.DestroyImmediate(g);
            var root = new GameObject(RootName);

            int steam = AddSteam(root.transform, puff);
            AddDust(root.transform, dot);
            AddBirds(root.transform, bird);
            int flags = AddFlags();
            SetUpSpeedLines(streak);
            SunFlare();

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Ambient FX: {steam} steam vents, {flags} flags, dust, birds, speed lines");
        }

        static int AddSteam(Transform root, Material material)
        {
            var parent = new GameObject("Steam").transform;
            parent.SetParent(root, false);
            int count = 0;
            var scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject g in scene.GetRootGameObjects())
            {
                if (!SteamSources.Any(s => g.name.Contains(s))) continue;
                Renderer[] rs = g.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                float top = rs.Max(r => r.bounds.max.y);
                var tops = rs.Where(r => r.bounds.max.y > top - 0.25f && r.bounds.size.x < 2.5f && r.bounds.size.z < 2.5f).Take(2).ToList();
                if (tops.Count == 0) tops.Add(rs.OrderByDescending(r => r.bounds.max.y).First());
                bool big = g.name.Contains("CoolingTower");
                foreach (Renderer r in tops)
                {
                    var p = new Vector3(r.bounds.center.x, r.bounds.max.y + 0.05f, r.bounds.center.z);
                    Steam(parent, p, material, big);
                    count++;
                }
            }
            return count;
        }

        static void Steam(Transform parent, Vector3 position, Material material, bool big)
        {
            var go = new GameObject("SteamPlume");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSize = big ? new ParticleSystem.MinMaxCurve(1.2f, 2f) : new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.9f, 0.88f, 0.85f, 1f);
            main.maxParticles = big ? 40 : 24;
            var emission = ps.emission;
            emission.rateOverTime = big ? 6f : 3.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = big ? 0.8f : 0.12f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.15f), new GradientAlphaKey(0.12f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.4f;
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            ps.Play();
        }

        static void AddDust(Transform root, Material material)
        {
            var go = new GameObject("SunDust");
            go.transform.SetParent(root, false);
            go.AddComponent<FollowMainCamera>();
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new Color(1f, 0.92f, 0.78f, 1f);
            main.maxParticles = 500;
            var emission = ps.emission;
            emission.rateOverTime = 55f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 10f, 26f);
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.3f), new GradientAlphaKey(0.55f, 0.7f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
        }

        static void AddBirds(Transform root, Material material)
        {
            var spots = new[] { (new Vector3(110f, 62f, 120f), 70f, false, 9), (new Vector3(230f, 78f, 210f), 55f, true, 7), (new Vector3(40f, 55f, 230f), 45f, false, 6) };
            foreach (var (center, radius, clockwise, count) in spots)
            {
                var go = new GameObject("BirdFlock");
                go.transform.SetParent(root, false);
                go.transform.position = center;
                var flock = go.AddComponent<BirdFlock>();
                flock.material = material;
                flock.radius = radius;
                flock.clockwise = clockwise;
                flock.count = count;
            }
        }

        static int AddFlags()
        {
            int count = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name != "Flag" || t.parent == null || !t.parent.name.StartsWith("PolePivot")) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                Transform pole = t.parent.Find("Pole");
                var sway = t.GetComponent<WindSway>();
                if (sway == null) sway = t.gameObject.AddComponent<WindSway>();
                Vector3 polePos = pole != null ? pole.localPosition : Vector3.zero;
                sway.pivot = new Vector3(polePos.x, t.localPosition.y, polePos.z);
                sway.axis = Vector3.up;
                sway.amplitude = 9f;
                sway.frequency = 1.6f;
                sway.flutter = 7f;
                EditorUtility.SetDirty(t.gameObject);
                count++;
            }
            return count;
        }

        static void SetUpSpeedLines(Material material)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            var movement = root.GetComponentInChildren<Showrunner.Player.PlayerMovement>(true);
            if (movement != null)
            {
                var lines = movement.GetComponent<Showrunner.Player.PlayerSpeedLines>();
                if (lines == null) lines = movement.gameObject.AddComponent<Showrunner.Player.PlayerSpeedLines>();
                var so = new SerializedObject(lines);
                so.FindProperty("material").objectReferenceValue = material;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void SunFlare()
        {
            string path = $"{Folder}/LF_Sun.asset";
            var data = AssetDatabase.LoadAssetAtPath<LensFlareDataSRP>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LensFlareDataSRP>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.elements = new[]
            {
                FlareElement(SRPLensFlareType.Circle, 0f, 2.2f, 0.45f, new Color(1f, 0.86f, 0.62f), 1f),
                FlareElement(SRPLensFlareType.Circle, 0f, 0.6f, 0.6f, new Color(1f, 0.95f, 0.85f), 0.6f),
                Ring(),
                FlareElement(SRPLensFlareType.Polygon, 0.45f, 0.18f, 0.06f, new Color(1f, 0.7f, 0.45f), 0.4f, 6),
                FlareElement(SRPLensFlareType.Circle, 0.9f, 0.32f, 0.04f, new Color(0.55f, 0.75f, 1f), 0.6f),
                FlareElement(SRPLensFlareType.Polygon, 1.35f, 0.5f, 0.035f, new Color(1f, 0.6f, 0.35f), 0.5f, 6),
                FlareElement(SRPLensFlareType.Circle, 1.8f, 0.14f, 0.05f, new Color(0.7f, 1f, 0.8f), 0.3f),
            };
            EditorUtility.SetDirty(data);

            Light sun = RenderSettings.sun;
            if (sun == null) return;
            var flare = sun.GetComponent<LensFlareComponentSRP>();
            if (flare == null) flare = sun.gameObject.AddComponent<LensFlareComponentSRP>();
            flare.lensFlareData = data;
            flare.intensity = 1f;
            flare.scale = 1f;
            flare.useOcclusion = true;
            flare.occlusionRadius = 0.6f;
            flare.sampleCount = 24;
            flare.attenuationByLightShape = false;
            flare.allowOffScreen = false;
            EditorUtility.SetDirty(flare);
        }

        static LensFlareDataElementSRP FlareElement(SRPLensFlareType type, float position, float scale, float intensity, Color tint, float fallOff, int sides = 6)
        {
            var e = new LensFlareDataElementSRP
            {
                flareType = type,
                position = position,
                uniformScale = scale,
                sizeXY = Vector2.one,
                tint = tint,
                blendMode = SRPLensFlareBlendMode.Additive,
                modulateByLightColor = true,
                visible = true,
            };
            e.localIntensity = intensity;
            e.fallOff = fallOff;
            e.edgeOffset = 0.1f;
            e.sideCount = sides;
            e.sdfRoundness = 0.2f;
            return e;
        }

        static LensFlareDataElementSRP Ring()
        {
            var e = FlareElement(SRPLensFlareType.Ring, 0f, 1.6f, 0.05f, new Color(1f, 0.82f, 0.6f), 0.5f);
            e.ringThickness = 0.06f;
            return e;
        }

        static Material BirdMaterial()
        {
            string path = $"{Folder}/M_FX_Bird.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.13f, 0.13f, 0.15f));
            mat.SetFloat("_Cull", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material ParticleMaterial(string name, Texture2D texture, bool additive)
        {
            string path = $"{Folder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", texture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_SoftParticlesEnabled", 1f);
            mat.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f, 0f, 0f));
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_SOFTPARTICLES_ON");
            if (additive) mat.EnableKeyword("_BLENDMODE_ADD"); else mat.DisableKeyword("_BLENDMODE_ADD");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        delegate float Shape(float u, float v);

        static Texture2D Texture(string name, Shape shape)
        {
            const int size = 128;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(shape(u, v)) * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string path = $"{Folder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static float Puff(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            float wobble = 0.12f * Mathf.Sin(Mathf.Atan2(v, u) * 5f) * Mathf.Sin(r * 9f);
            float a = 1f - Mathf.Clamp01((r + wobble) / 0.95f);
            return a * a * (3f - 2f * a);
        }

        static float Dot(float u, float v)
        {
            float a = 1f - Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
            return a * a;
        }

        static float Streak(float u, float v)
        {
            float across = 1f - Mathf.Clamp01(Mathf.Abs(u) * 1.1f);
            float along = 1f - Mathf.Clamp01(Mathf.Abs(v));
            return across * across * along;
        }
    }
}
