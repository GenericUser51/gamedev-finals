using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Stand-alone main menu for the MainMenu scene: an animated dusk skyline, a menu column (Play, Multiplayer,
    /// Customize, Settings, Controls, Quit) and side panels, then loads the game scene. The choice is handed to the
    /// game scene's <see cref="GameUI"/> through <see cref="MenuLaunch"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuUI : MonoBehaviour
    {
        enum Panel { None, Multiplayer, Customize, Settings, Controls }

        const float ColumnX = 110f;
        const float ColumnWidth = 460f;
        const float PanelX = 700f;
        const float PanelWidth = 600f;

        [Header("Scenes")]
        [Tooltip("Scene loaded by Play / Host / Join.")]
        [SerializeField] string gameScene = "Rooftops";

        [Header("Branding")]
        [SerializeField] string gameTitle = "ROOFTOPS";
        [SerializeField] string tagline = "Run the skyline. Don't look down.";
        [SerializeField] string footer = "GAMEDEV FINALS";

        [Header("Backdrop")]
        [SerializeField] int skylineSeed = 7;

        [Header("Multiplayer")]
        [Tooltip("Passed to the game scene so Host/Join work even if its GameUI has no rig assigned.")]
        [SerializeField] GameObject networkManagerRigPrefab;

#if UNITY_EDITOR
        void Reset() => AutoAssignRig();
        void OnValidate() => AutoAssignRig();

        void AutoAssignRig()
        {
            if (networkManagerRigPrefab == null)
                networkManagerRigPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Multiplayer/Prefabs/NetworkManagerRig.prefab");
        }
#endif

        RectTransform root;
        CanvasGroup menuGroup;
        RectTransform menuColumn;
        Button playButton;
        readonly Dictionary<Panel, CanvasGroup> panels = new Dictionary<Panel, CanvasGroup>();
        readonly Dictionary<Panel, Button> panelButtons = new Dictionary<Panel, Button>();
        Panel openPanel = Panel.None;

        Text mainStatus;
        MultiplayerView multiplayer;

        CharacterPreview preview;
        Text colorNameText, color2NameText;
        readonly List<Image> swatchFrames = new List<Image>();
        readonly List<Image> swatch2Frames = new List<Image>();

        CanvasGroup loadingGroup;
        RectTransform loadingFill;
        Text loadingLabel;
        bool loading;
        float intro;

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            CleanUpLeftoverNetwork();
            if (networkManagerRigPrefab != null) MenuLaunch.NetworkRigPrefab = networkManagerRigPrefab;
            EnsureCamera();
            UIFactory.EnsureEventSystem();
            AudioListener.volume = GameSettings.Volume;

            Build();

            if (!string.IsNullOrEmpty(MenuLaunch.ReturnMessage))
            {
                SetStatus(MenuLaunch.ReturnMessage, false);
                MenuLaunch.ReturnMessage = null;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            intro = Mathf.MoveTowards(intro, 1f, dt * 1.6f);
            float e = 1f - Mathf.Pow(1f - intro, 3f);
            menuGroup.alpha = e;
            menuColumn.anchoredPosition = new Vector2(ColumnX - 40f * (1f - e), 0f);

            foreach (var pair in panels)
            {
                CanvasGroup g = pair.Value;
                bool open = pair.Key == openPanel;
                g.alpha = Mathf.MoveTowards(g.alpha, open ? 1f : 0f, dt * 6f);
                g.interactable = g.blocksRaycasts = open;
                var rt = (RectTransform)g.transform;
                rt.anchoredPosition = new Vector2(PanelX + 30f * (1f - g.alpha), 0f);
                if (!open && g.alpha <= 0f && g.gameObject.activeSelf) g.gameObject.SetActive(false);
            }

            if (loading) return;
            if (openPanel != Panel.None && UIFactory.BackPressed()) ClosePanel();
            UIFactory.KeepSelection(openPanel != Panel.None ? UIFactory.FirstSelectable(panels[openPanel].transform) : playButton.gameObject);
        }

        void OnPlay() => Launch(LaunchMode.SinglePlayer);

        void TogglePanel(Panel p)
        {
            if (openPanel == p) ClosePanel();
            else OpenPanel(p);
        }

        void OpenPanel(Panel p)
        {
            openPanel = p;
            var g = panels[p];
            g.gameObject.SetActive(true);
            SetStatus(string.Empty, false);

            bool viaPointer = Mouse.current != null && (Mouse.current.leftButton.wasReleasedThisFrame || Mouse.current.leftButton.isPressed);
            if (!viaPointer && EventSystem.current != null)
            {
                g.interactable = true;
                EventSystem.current.SetSelectedGameObject(UIFactory.FirstSelectable(g.transform));
            }
        }

        void ClosePanel()
        {
            Panel was = openPanel;
            openPanel = Panel.None;
            if (EventSystem.current != null && panelButtons.TryGetValue(was, out Button b))
                EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        void Launch(LaunchMode mode)
        {
            if (loading) return;
            if (!SceneLoader.Exists(gameScene))
            {
                SetStatus($"Scene '{gameScene}' wasn't found. Add it to File > Build Profiles (Scene List).", true);
                return;
            }

            if (mode != LaunchMode.SinglePlayer)
            {
                MenuLaunch.Address = GameSettings.Address;
                MenuLaunch.Port = GameSettings.Port;
            }

            MenuLaunch.Mode = mode;
            MenuLaunch.CameFromMenu = true;
            StartCoroutine(LoadGame(mode));
        }

        IEnumerator LoadGame(LaunchMode mode)
        {
            loading = true;
            menuGroup.interactable = false;
            foreach (var g in panels.Values) g.interactable = false;
            UIFactory.ClearSelection();
            loadingGroup.gameObject.SetActive(true);
            loadingLabel.text = mode switch
            {
                LaunchMode.Host => "STARTING HOST",
                LaunchMode.Client => $"JOINING {MenuLaunch.Address}:{MenuLaunch.Port}",
                LaunchMode.Server => "STARTING SERVER",
                _ => "LOADING",
            };

            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                loadingGroup.alpha = t;
                yield return null;
            }
            loadingGroup.alpha = 1f;

            AsyncOperation op = SceneLoader.LoadAsync(gameScene);
            if (op == null)
            {
                MenuLaunch.Mode = LaunchMode.None;
                loading = false;
                menuGroup.interactable = true;
                loadingGroup.alpha = 0f;
                loadingGroup.gameObject.SetActive(false);
                SetStatus($"Couldn't load '{gameScene}'.", true);
                yield break;
            }

            while (!op.isDone)
            {
                loadingFill.anchorMax = new Vector2(Mathf.Clamp01(op.progress / 0.9f), 1f);
                yield return null;
            }
        }

        void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void SetStatus(string message, bool error)
        {
            UIFactory.SetStatus(mainStatus, message, error);
            if (multiplayer != null) multiplayer.SetStatus(message, error);
        }

        static void CleanUpLeftoverNetwork()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;
            if (nm.IsListening) nm.Shutdown();
            Destroy(nm.gameObject);
        }

        static void EnsureCamera()
        {
            if (Camera.main != null) return;
            var go = new GameObject("MenuCamera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.04f, 0.05f);
            cam.cullingMask = 0;
            go.AddComponent<AudioListener>();
        }

        void Build()
        {
            root = UIFactory.CreateCanvas("MainMenu_Canvas", transform, 10);

            var backdropCanvas = UIFactory.Create("BackdropCanvas", root).Stretch();
            backdropCanvas.gameObject.AddComponent<Canvas>();
            SkylineBackdrop.Create(backdropCanvas, skylineSeed);

            var shade = UIFactory.Create("Shade", root);
            var shadeRaw = shade.gameObject.AddComponent<RawImage>();
            shadeRaw.texture = HorizontalFade();
            shadeRaw.color = new Color(0.06f, 0.04f, 0.04f, 1f);
            shadeRaw.raycastTarget = false;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = new Vector2(0f, 1f);
            shade.pivot = new Vector2(0f, 0.5f);
            shade.sizeDelta = new Vector2(1500f, 0f);

            BuildMenuColumn();
            panels[Panel.Multiplayer] = BuildMultiplayerPanel();
            panels[Panel.Customize] = BuildCustomizePanel();
            panels[Panel.Settings] = BuildSettingsPanel();
            panels[Panel.Controls] = BuildControlsPanel();
            foreach (var g in panels.Values)
            {
                g.alpha = 0f;
                g.gameObject.SetActive(false);
            }

            var foot = UIFactory.MakeText(root, $"{footer}   ·   v{Application.version}", UIFactory.SizeSmall,
                UIFactory.FaintText, TextAnchor.LowerRight, FontStyle.Bold);
            foot.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 16f), new Vector2(800f, 24f));

            BuildLoadingOverlay();
        }

        void BuildMenuColumn()
        {
            menuColumn = UIFactory.Create("MenuColumn", root).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(ColumnX, 0f), new Vector2(ColumnWidth, 0f));
            menuColumn.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            menuGroup = menuColumn.gameObject.AddComponent<CanvasGroup>();
            menuGroup.alpha = 0f;
            UIFactory.VerticalLayout(menuColumn.gameObject, 10f);

            UIFactory.MakeText(menuColumn, "A ROOFTOP PARKOUR RACE", UIFactory.SizeLabel, UIFactory.Accent, TextAnchor.LowerLeft, FontStyle.Bold)
                .Shadowed().Height(24f);
            UIFactory.MakeText(menuColumn, gameTitle.ToUpperInvariant(), UIFactory.SizeDisplay, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold)
                .Shadowed(4f, 0.45f).Height(128f);
            UIFactory.MakeText(menuColumn, tagline, UIFactory.SizeHeading, new Color(1f, 0.9f, 0.82f, 0.85f), TextAnchor.UpperLeft)
                .Shadowed().Wrapped();

            var barRow = UIFactory.Create("BarRow", menuColumn);
            barRow.Height(5f);
            UIFactory.MakeImage(barRow, "Bar", UIFactory.Accent).rectTransform
                .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(140f, 5f));
            UIFactory.Spacer(menuColumn, 30f);

            playButton = UIFactory.MakeButton(menuColumn, "Play", OnPlay, primary: true, height: 68f);
            panelButtons[Panel.Multiplayer] = UIFactory.MakeButton(menuColumn, "Multiplayer", () => TogglePanel(Panel.Multiplayer));
            panelButtons[Panel.Customize] = UIFactory.MakeButton(menuColumn, "Customize", () => TogglePanel(Panel.Customize));
            panelButtons[Panel.Settings] = UIFactory.MakeButton(menuColumn, "Settings", () => TogglePanel(Panel.Settings));
            panelButtons[Panel.Controls] = UIFactory.MakeButton(menuColumn, "Controls", () => TogglePanel(Panel.Controls));
            UIFactory.MakeButton(menuColumn, "Quit", OnQuit);

            mainStatus = UIFactory.StatusText(menuColumn);
            mainStatus.Shadowed();
        }

        RectTransform SidePanel(string name, string title, string sub)
        {
            var rt = UIFactory.MakePanel(root, name, PanelWidth, title, sub);
            rt.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(PanelX, 0f), new Vector2(PanelWidth, 0f));
            rt.gameObject.AddComponent<CanvasGroup>();
            return rt;
        }

        static void PanelFooter(Transform panel)
        {
            UIFactory.Spacer(panel, 6f);
            UIFactory.MakeText(panel, "ESC  /  (B)   BACK", UIFactory.SizeSmall, UIFactory.MutedText, TextAnchor.MiddleRight, FontStyle.Bold)
                .Height(22f);
        }

        CanvasGroup BuildMultiplayerPanel()
        {
            var panel = SidePanel("MultiplayerPanel", "Multiplayer", "Host a race, pick a game on your network, or join by IP.");
            multiplayer = MultiplayerView.Create(panel, Launch);
            PanelFooter(panel);
            return panel.GetComponent<CanvasGroup>();
        }

        CanvasGroup BuildCustomizePanel()
        {
            var panel = SidePanel("CustomizePanel", "Customize", "Pick your runner's colours. Everyone sees them in multiplayer.");

            var stage = UIFactory.MakeImage(panel, "Preview", UIFactory.FieldColor);
            stage.Height(330f);
            var raw = UIFactory.Create("Model", stage.transform).Stretch().gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, 0f);
            preview = CharacterPreview.Create(raw, networkManagerRigPrefab != null ? networkManagerRigPrefab : MenuLaunch.NetworkRigPrefab, 512, 330);
            if (!preview.HasModel)
                UIFactory.MakeText(stage.transform, "PREVIEW UNAVAILABLE", UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleCenter, FontStyle.Bold)
                    .rectTransform.Stretch();

            UIFactory.Spacer(panel, 4f);
            colorNameText = UIFactory.Label(panel, "", UIFactory.TextColor);
            SwatchGrid(panel, "Swatches", swatchFrames, GameSettings.OriginalBody, OnPickColor);
            color2NameText = UIFactory.Label(panel, "", UIFactory.TextColor);
            SwatchGrid(panel, "Swatches2", swatch2Frames, GameSettings.OriginalAccent, OnPickColor2);

            RefreshColorPicker();
            PanelFooter(panel);
            return panel.GetComponent<CanvasGroup>();
        }

        static void SwatchGrid(RectTransform panel, string name, List<Image> frames, Color original, System.Action<int> onPick)
        {
            var grid = UIFactory.Create(name, panel);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(78f, 42f);
            layout.spacing = new Vector2(8f, 8f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 6;
            int count = GameSettings.PlayerColors.Length;
            grid.Height(Mathf.Ceil(count / 6f) * 50f - 8f);

            frames.Clear();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var frame = UIFactory.MakeImage(grid, "Swatch_" + GameSettings.PlayerColors[i].name, Color.clear, raycast: true);

                var ring = UIFactory.MakeImage(frame.transform, "Focus", Color.white).rectTransform;
                ring.Stretch();
                var button = frame.gameObject.AddComponent<Button>();
                button.targetGraphic = ring.GetComponent<Image>();
                var c = button.colors;
                c.normalColor = Color.clear;
                c.highlightedColor = c.selectedColor = Color.white;
                c.pressedColor = new Color(1f, 1f, 1f, 0.6f);
                c.colorMultiplier = 1f;
                c.fadeDuration = 0.06f;
                button.colors = c;
                button.onClick.AddListener(() => { Showrunner.Player.GameAudio.UiSelect(); onPick(index); });
                frame.gameObject.AddComponent<HoverSelect>();

                bool isOriginal = i == 0;
                var inner = UIFactory.MakeImage(frame.transform, "Color", isOriginal ? original : GameSettings.PlayerColors[i].color).rectTransform;
                inner.Stretch(4f);
                if (isOriginal)
                    UIFactory.MakeText(inner, "ORIG", UIFactory.SizeSmall, UIFactory.OnAccent, TextAnchor.MiddleCenter, FontStyle.Bold)
                        .rectTransform.Stretch();
                frames.Add(frame);
            }
        }

        void OnPickColor(int index)
        {
            GameSettings.PlayerColorIndex = index;
            GameSettings.Save();
            RefreshColorPicker();
        }

        void OnPickColor2(int index)
        {
            GameSettings.PlayerColor2Index = index;
            GameSettings.Save();
            RefreshColorPicker();
        }

        void RefreshColorPicker()
        {
            int body = GameSettings.PlayerColorIndex, accents = GameSettings.PlayerColor2Index;
            for (int i = 0; i < swatchFrames.Count; i++)
                swatchFrames[i].color = i == body ? UIFactory.Accent : new Color(1f, 1f, 1f, 0.08f);
            for (int i = 0; i < swatch2Frames.Count; i++)
                swatch2Frames[i].color = i == accents ? UIFactory.Accent : new Color(1f, 1f, 1f, 0.08f);
            if (colorNameText != null) colorNameText.text = "BODY   ·   " + GameSettings.PlayerColors[body].name;
            if (color2NameText != null) color2NameText.text = "LIGHTS   ·   " + GameSettings.PlayerColors[accents].name;
            if (preview != null) preview.SetColors(body, accents);
        }

        CanvasGroup BuildSettingsPanel()
        {
            var panel = SidePanel("SettingsPanel", "Settings", "Saved automatically. Also available from the pause menu.");
            SettingsView.Create(panel);
            PanelFooter(panel);
            return panel.GetComponent<CanvasGroup>();
        }

        CanvasGroup BuildControlsPanel()
        {
            var panel = SidePanel("ControlsPanel", "Controls", "Keyboard & mouse, or a gamepad.");
            ControlRow(panel, "", "KEYBOARD", "GAMEPAD", header: true);
            ControlRow(panel, "Move", "W A S D", "LEFT STICK");
            ControlRow(panel, "Look", "MOUSE", "RIGHT STICK");
            ControlRow(panel, "Jump", "SPACE", "A");
            ControlRow(panel, "Crouch / Slide", "CTRL  or  C", "B");
            ControlRow(panel, "Wall Run", "JUMP ALONG A WALL", "");
            ControlRow(panel, "Vault / Mantle", "RUN INTO A LEDGE", "");
            ControlRow(panel, "Last Checkpoint", "R", "");
            ControlRow(panel, "Choose Track", "T,  THEN 1-9", "");
            ControlRow(panel, "Pause", "ESC  or  F1", "START");
            PanelFooter(panel);
            return panel.GetComponent<CanvasGroup>();
        }

        static void ControlRow(Transform parent, string action, string keys, string pad, bool header = false)
        {
            var row = UIFactory.Create(action, parent);
            UIFactory.HorizontalLayout(row.gameObject, 12f);
            row.Height(header ? 28f : UIFactory.RowHeight);
            Color keyColor = header ? UIFactory.Accent : UIFactory.TextColor;
            int keySize = header ? UIFactory.SizeLabel : UIFactory.SizeBody;
            UIFactory.MakeText(row, action.ToUpperInvariant(), UIFactory.SizeLabel, UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold).Width(0f, 1f);
            UIFactory.MakeText(row, keys, keySize, keyColor, TextAnchor.MiddleLeft, FontStyle.Bold).Width(180f);
            UIFactory.MakeText(row, pad, keySize, keyColor, TextAnchor.MiddleLeft, FontStyle.Bold).Width(110f);
            if (header) return;
            var line = UIFactory.MakeImage(row, "Line", UIFactory.LineColor).rectTransform;
            line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, 1f);
        }

        void BuildLoadingOverlay()
        {
            var bg = UIFactory.MakeImage(root, "Loading", new Color(0.05f, 0.04f, 0.04f, 1f), raycast: true);
            bg.rectTransform.Stretch();
            loadingGroup = bg.gameObject.AddComponent<CanvasGroup>();
            loadingGroup.alpha = 0f;

            UIFactory.MakeText(bg.transform, gameTitle.ToUpperInvariant(), UIFactory.SizeTitle, UIFactory.FaintText, TextAnchor.LowerLeft, FontStyle.Bold)
                .rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(ColumnX, 150f), new Vector2(1200f, 60f));
            loadingLabel = UIFactory.MakeText(bg.transform, "LOADING", UIFactory.SizeHeading, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            loadingLabel.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(ColumnX, 110f), new Vector2(1200f, 40f));

            var track = UIFactory.MakeImage(bg.transform, "Track", UIFactory.TrackColor).rectTransform;
            track.Place(Vector2.zero, Vector2.zero, new Vector2(ColumnX, 90f), new Vector2(460f, 5f));
            loadingFill = UIFactory.MakeImage(track, "Fill", UIFactory.Accent).rectTransform;
            loadingFill.anchorMin = Vector2.zero;
            loadingFill.anchorMax = new Vector2(0f, 1f);
            loadingFill.offsetMin = loadingFill.offsetMax = Vector2.zero;

            bg.gameObject.SetActive(false);
        }

        static Texture2D HorizontalFade()
        {
            const int w = 256;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            for (int x = 0; x < w; x++)
            {
                float t = x / (w - 1f);
                float a = t < 0.4f ? 0.82f : Mathf.Lerp(0.82f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.6f));
                tex.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }
    }
}
