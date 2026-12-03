using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Showrunner.Poster.Editor
{
    public static class PosterExporter
    {
        const string OutputFolder = "PosterExports";

        [MenuItem("Tools/Poster/Export Poster PNG (2400x3600)")]
        public static void ExportDefault()
        {
            ExportPng(2400, 3600, Path.Combine(OutputFolder, "Rooftops_Poster_2400x3600.png"));
        }

        public static string ExportPng(int width, int height, string outputPath)
        {
            Camera cam = FindPosterCamera();
            if (cam == null)
            {
                Debug.LogError("PosterExporter: no PosterCamera / MainCamera found. Run Tools/Poster/Build Poster Scene first.");
                return null;
            }

            foreach (PosterRunnerPose runner in Object.FindObjectsByType<PosterRunnerPose>())
                runner.ApplyNow();

            foreach (PosterSandevistanGhost ghost in Object.FindObjectsByType<PosterSandevistanGhost>())
                ghost.ApplyNow();

            foreach (PosterTitleOverlay overlay in Object.FindObjectsByType<PosterTitleOverlay>())
                if (overlay.transform.childCount == 0) overlay.Rebuild();

            Canvas.ForceUpdateCanvases();

            Camera overlayCam = FindOverlayCamera(cam);
            float aspect = (float)width / height;

            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24)
            {
                sRGB = true,
                msaaSamples = 4,
            };
            var rt = new RenderTexture(desc);
            rt.Create();

            Texture2D sceneTex = null;
            Texture2D blackTex = null;
            Texture2D whiteTex = null;
            try
            {
                cam.targetTexture = rt;
                cam.aspect = aspect;
                cam.Render();
                sceneTex = ReadTexture(rt, width, height);

                if (overlayCam != null)
                {
                    RenderOverlayDualMatte(overlayCam, rt, width, height, aspect, out blackTex, out whiteTex);
                    CompositeOverlay(sceneTex, blackTex, whiteTex);
                }

                string fullPath = Path.GetFullPath(outputPath);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                File.WriteAllBytes(fullPath, sceneTex.EncodeToPNG());
                Debug.Log($"Poster exported ({width}x{height}): {fullPath}");
                return fullPath;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                cam.ResetAspect();
                RenderTexture.active = prevActive;
                rt.Release();
                Object.DestroyImmediate(rt);
                if (sceneTex != null) Object.DestroyImmediate(sceneTex);
                if (blackTex != null) Object.DestroyImmediate(blackTex);
                if (whiteTex != null) Object.DestroyImmediate(whiteTex);
            }
        }

        static Texture2D ReadTexture(RenderTexture rt, int width, int height)
        {
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            tex.Apply();
            return tex;
        }

        static void RenderOverlayDualMatte(Camera overlayCam, RenderTexture rt, int width, int height, float aspect, out Texture2D blackTex, out Texture2D whiteTex)
        {
            UniversalAdditionalCameraData overlayData = overlayCam.GetUniversalAdditionalCameraData();
            CameraRenderType prevType = overlayData.renderType;
            CameraClearFlags prevClear = overlayCam.clearFlags;
            Color prevBg = overlayCam.backgroundColor;
            RenderTexture prevTarget = overlayCam.targetTexture;

            try
            {
                overlayData.renderType = CameraRenderType.Base;
                overlayCam.clearFlags = CameraClearFlags.SolidColor;
                overlayCam.targetTexture = rt;
                overlayCam.aspect = aspect;
                overlayCam.orthographicSize = PosterTitleOverlay.PosterHeight * 0.5f;

                overlayCam.backgroundColor = Color.black;
                overlayCam.Render();
                blackTex = ReadTexture(rt, width, height);

                overlayCam.backgroundColor = Color.white;
                overlayCam.Render();
                whiteTex = ReadTexture(rt, width, height);
            }
            finally
            {
                overlayCam.targetTexture = prevTarget;
                overlayCam.ResetAspect();
                overlayCam.clearFlags = prevClear;
                overlayCam.backgroundColor = prevBg;
                overlayData.renderType = prevType;
            }
        }

        static void CompositeOverlay(Texture2D sceneTex, Texture2D blackTex, Texture2D whiteTex)
        {
            Color32[] s = sceneTex.GetPixels32();
            Color32[] b = blackTex.GetPixels32();
            Color32[] w = whiteTex.GetPixels32();

            for (int i = 0; i < s.Length; i++)
            {
                int dr = w[i].r - b[i].r;
                int dg = w[i].g - b[i].g;
                int db = w[i].b - b[i].b;
                if (dr == 255 && dg == 255 && db == 255) continue;

                int r = b[i].r + (s[i].r * Mathf.Clamp(dr, 0, 255) + 127) / 255;
                int g = b[i].g + (s[i].g * Mathf.Clamp(dg, 0, 255) + 127) / 255;
                int bl = b[i].b + (s[i].b * Mathf.Clamp(db, 0, 255) + 127) / 255;
                s[i] = new Color32((byte)Mathf.Clamp(r, 0, 255), (byte)Mathf.Clamp(g, 0, 255), (byte)Mathf.Clamp(bl, 0, 255), 255);
            }

            sceneTex.SetPixels32(s);
            sceneTex.Apply();
        }

        public static Camera FindPosterCamera()
        {
            GameObject named = GameObject.Find("PosterCamera");
            if (named != null && named.TryGetComponent(out Camera c)) return c;
            return Camera.main;
        }

        static Camera FindOverlayCamera(Camera baseCam)
        {
            UniversalAdditionalCameraData data = baseCam.GetUniversalAdditionalCameraData();
            if (data != null && data.cameraStack != null)
            {
                foreach (Camera stacked in data.cameraStack)
                    if (stacked != null) return stacked;
            }
            return null;
        }
    }

    public class PosterStudioWindow : EditorWindow
    {
        static readonly string[] PresetClips =
        {
            "NinjaJump_Idle_Loop",
            "NinjaJump_Start",
            "Jump_Start",
            "Jump_Loop",
            "Sprint_Loop",
            "Slide_Loop",
            "Roll",
            "ClimbUp_1m_RM",
            "Idle_Loop",
        };

        static readonly (string label, int w, int h)[] Resolutions =
        {
            ("Portrait 2:3  (1600 x 2400)", 1600, 2400),
            ("Portrait 2:3  (2400 x 3600)", 2400, 3600),
            ("Portrait 2:3  (3200 x 4800)", 3200, 4800),
        };

        int resolutionIndex = 1;
        Vector2 scroll;
        Dictionary<string, AnimationClip> clipCache;

        [MenuItem("Tools/Poster/Poster Studio Window")]
        public static void Open()
        {
            PosterStudioWindow w = GetWindow<PosterStudioWindow>("Poster Studio");
            w.minSize = new Vector2(340f, 440f);
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);

            EditorGUILayout.LabelField("ROOFTOPS POSTER STUDIO", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Build / Rebuild Poster Scene", GUILayout.Height(28f)))
            {
                PosterSceneBuilder.BuildPosterScene();
                clipCache = null;
            }
            if (File.Exists(PosterSceneBuilder.ScenePath) && GUILayout.Button("Open Poster Scene", GUILayout.Height(28f)))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(PosterSceneBuilder.ScenePath);
            }
            EditorGUILayout.EndHorizontal();

            PosterRunnerPose[] runners = Object.FindObjectsByType<PosterRunnerPose>();
            if (runners.Length > 0)
            {
                clipCache ??= PosterSceneBuilder.LoadAnimationClips();
                EditorGUILayout.LabelField("Runners", EditorStyles.boldLabel);
                foreach (PosterRunnerPose runner in runners)
                    if (!runner.TryGetComponent<PosterSandevistanGhost>(out _)) DrawRunnerControls(runner);
            }

            PosterTitleOverlay overlay = Object.FindAnyObjectByType<PosterTitleOverlay>();
            if (overlay != null)
            {
                EditorGUILayout.LabelField("Title Overlay", EditorStyles.boldLabel);
                DrawTitleControls(overlay);
            }

            EditorGUILayout.LabelField("Export", EditorStyles.boldLabel);
            string[] labels = new string[Resolutions.Length];
            for (int i = 0; i < Resolutions.Length; i++) labels[i] = Resolutions[i].label;
            resolutionIndex = EditorGUILayout.Popup("Resolution", resolutionIndex, labels);

            if (GUILayout.Button("Export Poster PNG", GUILayout.Height(34f)))
            {
                var res = Resolutions[resolutionIndex];
                string path = Path.Combine("PosterExports", $"Rooftops_Poster_{res.w}x{res.h}.png");
                string saved = PosterExporter.ExportPng(res.w, res.h, path);
                if (!string.IsNullOrEmpty(saved)) EditorUtility.RevealInFinder(saved);
            }

            EditorGUILayout.EndScrollView();
        }

        void DrawRunnerControls(PosterRunnerPose runner)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(runner.gameObject.name, EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            int currentClipIdx = 0;
            string currentName = runner.Clip != null ? runner.Clip.name : "";
            for (int i = 0; i < PresetClips.Length; i++)
            {
                if (currentName.EndsWith(PresetClips[i])) { currentClipIdx = i; break; }
            }
            int nextClipIdx = EditorGUILayout.Popup("Pose Clip", currentClipIdx, PresetClips);
            float time = EditorGUILayout.Slider("Pose Frame", runner.NormalizedTime, 0f, 1f);
            Color body = EditorGUILayout.ColorField("Body Color", runner.BodyColor);
            Color accent = EditorGUILayout.ColorField("Accent Color", runner.AccentColor);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(runner, "Edit Poster Runner");
                if (clipCache != null && clipCache.TryGetValue(PresetClips[nextClipIdx], out AnimationClip clip))
                    runner.Clip = clip;
                runner.NormalizedTime = time;
                runner.OverrideBodyColor = true;
                runner.BodyColor = body;
                runner.OverrideAccentColor = true;
                runner.AccentColor = accent;
                runner.ApplyNow();
                EditorUtility.SetDirty(runner);
                SceneView.RepaintAll();
            }

            EditorGUILayout.EndVertical();
        }

        void DrawTitleControls(PosterTitleOverlay overlay)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUI.BeginChangeCheck();
            string title = EditorGUILayout.TextField("Title", overlay.TitleText);
            string tagline = EditorGUILayout.TextField("Tagline", overlay.TaglineText);
            string footer = EditorGUILayout.TextField("Footer", overlay.FooterText);
            int size = EditorGUILayout.IntSlider("Title Size", overlay.TitleFontSize, 200, 480);
            float tracking = EditorGUILayout.Slider("Title Tracking", overlay.TitleTracking, 0f, 80f);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(overlay, "Edit Poster Title");
                overlay.TitleText = title;
                overlay.TaglineText = tagline;
                overlay.FooterText = footer;
                overlay.TitleFontSize = size;
                overlay.TitleTracking = tracking;
                overlay.Rebuild();
                EditorUtility.SetDirty(overlay);
                SceneView.RepaintAll();
            }

            EditorGUILayout.EndVertical();
        }
    }
}
