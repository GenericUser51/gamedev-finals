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
    /// Stand-alone main menu for the MainMenu scene. Builds an animated skyline backdrop and a menu with
    /// Play, Multiplayer (Host / Join / Dedicated Server), Settings, Controls and Quit, then loads the game scene.
    /// The choice is handed to the game scene's <see cref="GameUI"/> through <see cref="MenuLaunch"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuUI : MonoBehaviour
    {
        enum Panel { None, Multiplayer, Customize, Settings, Controls }

        [Header("Scenes")]
        [Tooltip("Scene loaded by Play / Host / Join.")]
        [SerializeField] string gameScene = "Rooftops";

        [Header("Branding")]
        [SerializeField] string gameTitle = "ROOFTOPS";
        [SerializeField] string tagline = "Run the skyline. Don't look down.";
        [SerializeField] string footer = "GAMEDEV FINALS";

        [Header("Backdrop")]
        [SerializeField] int skylineSeed = 7;
        [Tooltip("Default look of the menu background. Players can switch it in Settings (saved).")]
        [SerializeField] MenuTheme defaultTheme = MenuTheme.Morning;

        const string PrefTheme = "Showrunner.UI.MenuTheme";
        SkylineBackdrop backdrop;
        Text themeButtonLabel;

        MenuTheme CurrentTheme
        {
            get => (MenuTheme)PlayerPrefs.GetInt(PrefTheme, (int)defaultTheme);
            set { PlayerPrefs.SetInt(PrefTheme, (int)value); PlayerPrefs.Save(); }
        }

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
        readonly Dictionary<Panel, CanvasGroup> panels = new Dictionary<Panel, CanvasGroup>();
        Panel openPanel = Panel.None;

        InputField addressField, portField, nameField;
        Text mainStatus, mpStatus;
        Slider sensSlider, fovSlider, volSlider;
        Text sensValue, fovValue, volValue;
        SettingsOptions settingsOptions;

        CharacterPreview preview;
        Text colorNameText, color2NameText;
        readonly List<Image> swatchFrames = new List<Image>();
        readonly List<Image> swatch2Frames = new List<Image>();

        CanvasGroup loadingGroup;
        RectTransform loadingFill;
        Text loadingLabel;
        bool loading;
        float intro;

        // ------------------------------------------------------------------ lifecycle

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
            RefreshSettingsWidgets();

            if (!string.IsNullOrEmpty(MenuLaunch.ReturnMessage))
            {
                SetStatus(MenuLaunch.ReturnMessage, false);
                MenuLaunch.ReturnMessage = null;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Intro: fade + slide the menu column in.
            intro = Mathf.MoveTowards(intro, 1f, dt * 1.6f);
            float e = 1f - Mathf.Pow(1f - intro, 3f);
            menuGroup.alpha = e;
            menuColumn.anchoredPosition = new Vector2(96f - 40f * (1f - e), 0f);

            // Side panels fade/slide toward their target.
            foreach (var pair in panels)
            {
                CanvasGroup g = pair.Value;
                bool open = pair.Key == openPanel;
                g.alpha = Mathf.MoveTowards(g.alpha, open ? 1f : 0f, dt * 6f);
                g.interactable = g.blocksRaycasts = open;
                var rt = (RectTransform)g.transform;
                rt.anchoredPosition = new Vector2(700f + 30f * (1f - g.alpha), 0f);
                if (!open && g.alpha <= 0f && g.gameObject.activeSelf) g.gameObject.SetActive(false);
            }

            var kb = Keyboard.current;
            if (!loading && kb != null && kb.escapeKey.wasPressedThisFrame && openPanel != Panel.None)
                OpenPanel(Panel.None);
        }

        // ------------------------------------------------------------------ actions

        void OnPlay() => Launch(LaunchMode.SinglePlayer);
        void OnHost() => Launch(LaunchMode.Host);
        void OnJoin() => Launch(LaunchMode.Client);
        void OnServer() => Launch(LaunchMode.Server);

        void TogglePanel(Panel p) => OpenPanel(openPanel == p ? Panel.None : p);

        void OpenPanel(Panel p)
        {
            openPanel = p;
            if (p != Panel.None) panels[p].gameObject.SetActive(true);
            SetStatus(string.Empty, false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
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
                string address = string.IsNullOrWhiteSpace(addressField.text) ? "127.0.0.1" : addressField.text.Trim();
                if (!ushort.TryParse(portField.text, out ushort port) || port == 0)
                {
                    SetStatus("Enter a valid port (1-65535).", true);
                    return;
                }
                GameSettings.Address = address;
                GameSettings.Port = port;
                GameSettings.PlayerName = Showrunner.Multiplayer.NetworkPlayer.SanitizeName(nameField.text);
                GameSettings.Save();
                MenuLaunch.Address = address;
                MenuLaunch.Port = port;
            }

            MenuLaunch.Mode = mode;
            MenuLaunch.CameFromMenu = true;
            StartCoroutine(LoadGame(mode));
        }

        IEnumerator LoadGame(LaunchMode mode)
        {
            loading = true;
            menuGroup.interactable = false;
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
            Color c = error ? new Color(1f, 0.42f, 0.38f) : UIFactory.MutedText;
            foreach (var t in new[] { mainStatus, mpStatus })
            {
                if (t == null) continue;
                t.text = message;
                t.color = c;
            }
        }

        // ------------------------------------------------------------------ settings

        void RefreshSettingsWidgets()
        {
            float s = GameSettings.Sensitivity, f = GameSettings.Fov, v = GameSettings.Volume;
            sensSlider.SetValueWithoutNotify(s);
            fovSlider.SetValueWithoutNotify(f);
            volSlider.SetValueWithoutNotify(v);
            sensValue.text = s.ToString("0.00");
            fovValue.text = Mathf.RoundToInt(f) + "°";
            volValue.text = Mathf.RoundToInt(v * 100f) + "%";
        }

        void OnSensitivity(float v) { GameSettings.Sensitivity = v; GameSettings.Save(); RefreshSettingsWidgets(); }
        void OnFov(float v) { GameSettings.Fov = Mathf.Round(v); GameSettings.Save(); RefreshSettingsWidgets(); }
        void OnVolume(float v) { GameSettings.Volume = v; GameSettings.Save(); RefreshSettingsWidgets(); }
        void OnResetSettings()
        {
            GameSettings.ResetToDefaults();
            RefreshSettingsWidgets();
            if (settingsOptions != null) settingsOptions.Refresh();
        }

        void OnToggleTheme()
        {
            CurrentTheme = CurrentTheme == MenuTheme.Morning ? MenuTheme.Night : MenuTheme.Morning;
            backdrop.SetTheme(CurrentTheme);
            RefreshThemeLabel();
        }

        void RefreshThemeLabel()
        {
            if (themeButtonLabel != null)
                themeButtonLabel.text = "THEME:  " + (CurrentTheme == MenuTheme.Morning ? "MORNING" : "NIGHT");
        }

        // ------------------------------------------------------------------ scene helpers

        static void CleanUpLeftoverNetwork()
        {
            // NetworkManager survives scene loads (DontDestroyOnLoad). Coming back to the menu, remove it so the
            // game scene can create a fresh one.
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
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.08f);
            cam.cullingMask = 0;
            go.AddComponent<AudioListener>();
        }

        // ------------------------------------------------------------------ construction

        void Build()
        {
            var canvasGo = new GameObject("MainMenu_Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)canvasGo.transform;

            // Backdrop on its own nested canvas so its animation never forces the menu to re-batch.
            var backdropCanvas = UIFactory.Create("BackdropCanvas", root).Stretch();
            backdropCanvas.gameObject.AddComponent<Canvas>();
            backdrop = SkylineBackdrop.Create(backdropCanvas, skylineSeed, CurrentTheme);

            // Left-side shade so the menu reads over the skyline.
            var shade = UIFactory.Create("Shade", root);
            var shadeRaw = shade.gameObject.AddComponent<RawImage>();
            shadeRaw.texture = HorizontalFade();
            shadeRaw.color = new Color(0.02f, 0.02f, 0.04f, 1f);
            shadeRaw.raycastTarget = false;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = new Vector2(0f, 1f);
            shade.pivot = new Vector2(0f, 0.5f);
            shade.sizeDelta = new Vector2(1250f, 0f);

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

            var foot = UIFactory.MakeText(root, $"{footer}   ·   v{Application.version}", 15,
                new Color(1f, 1f, 1f, 0.45f), TextAnchor.LowerRight, FontStyle.Bold);
            foot.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 18f), new Vector2(800f, 22f));

            BuildLoadingOverlay();
        }

        void BuildMenuColumn()
        {
            menuColumn = UIFactory.Create("MenuColumn", root).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(96f, 0f), new Vector2(520f, 940f));
            menuGroup = menuColumn.gameObject.AddComponent<CanvasGroup>();
            menuGroup.alpha = 0f;
            UIFactory.VerticalLayout(menuColumn.gameObject, 12f, null, TextAnchor.MiddleLeft);

            var kicker = UIFactory.MakeText(menuColumn, "A PARKOUR GAME", 18, UIFactory.Accent, TextAnchor.LowerLeft, FontStyle.Bold);
            kicker.Height(24f);

            var title = UIFactory.MakeText(menuColumn, gameTitle, 132, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            title.Height(146f);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(4f, -4f);

            var sub = UIFactory.MakeText(menuColumn, tagline, 24, UIFactory.MutedText, TextAnchor.UpperLeft);
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            sub.Height(36f);

            var barRow = UIFactory.Create("BarRow", menuColumn);
            barRow.Height(4f);
            UIFactory.MakeImage(barRow, "Bar", UIFactory.Accent).rectTransform
                .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(140f, 4f));
            Spacer(menuColumn, 34f);

            MenuButton(menuColumn, "Play", OnPlay, primary: true, height: 66f);
            MenuButton(menuColumn, "Multiplayer", () => TogglePanel(Panel.Multiplayer));
            MenuButton(menuColumn, "Customize", () => TogglePanel(Panel.Customize));
            MenuButton(menuColumn, "Settings", () => TogglePanel(Panel.Settings));
            MenuButton(menuColumn, "Controls", () => TogglePanel(Panel.Controls));
            MenuButton(menuColumn, "Quit", OnQuit);

            mainStatus = UIFactory.MakeText(menuColumn, "", 18, UIFactory.MutedText, TextAnchor.UpperLeft);
            mainStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            mainStatus.Height(52f);
        }

        CanvasGroup BuildMultiplayerPanel()
        {
            var panel = SidePanel("MultiplayerPanel", "MULTIPLAYER", "Host a race, pick a game on your network, or join by IP.");

            Label(panel, "YOUR NAME");
            nameField = UIFactory.MakeInputField(panel, GameSettings.PlayerName, "PLAYER",
                InputField.ContentType.Standard);
            nameField.characterLimit = Showrunner.Multiplayer.NetworkPlayer.MaxNameLength;
            MenuButton(panel, "Host Game", OnHost, primary: true, height: 58f);
            Spacer(panel, 4f);

            ServerBrowserView.Create(panel, OnJoinListed, maxRows: 4);
            Spacer(panel, 4f);

            Label(panel, "OR JOIN BY IP  ·  PORT");
            var row = UIFactory.Create("AddressRow", panel);
            UIFactory.HorizontalLayout(row.gameObject, 10f);
            row.Height(46f);
            addressField = UIFactory.MakeInputField(row, GameSettings.Address, "127.0.0.1", InputField.ContentType.Standard);
            addressField.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            portField = UIFactory.MakeInputField(row, GameSettings.Port.ToString(), "7777", InputField.ContentType.IntegerNumber);
            portField.characterLimit = 5;
            portField.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;

            var buttons = UIFactory.Create("JoinRow", panel);
            UIFactory.HorizontalLayout(buttons.gameObject, 10f).childForceExpandWidth = true;
            buttons.Height(50f);
            // Half-width buttons: a smaller label so "DEDICATED SERVER" fits inside its button, hover slide included.
            foreach (var b in new[] { MenuButton(buttons, "Join by IP", OnJoin, height: 50f),
                                      MenuButton(buttons, "Dedicated Server", OnServer, height: 50f) })
                b.GetComponentInChildren<Text>().fontSize = 18;

            mpStatus = UIFactory.MakeText(panel, "", 17, UIFactory.MutedText, TextAnchor.UpperLeft);
            mpStatus.horizontalOverflow = HorizontalWrapMode.Wrap;
            mpStatus.Height(40f);
            return panel.GetComponent<CanvasGroup>();
        }

        void OnJoinListed(Showrunner.Multiplayer.LanServer server)
        {
            addressField.text = server.Address;
            portField.text = server.Port.ToString();
            OnJoin();
        }

        CanvasGroup BuildCustomizePanel()
        {
            var panel = SidePanel("CustomizePanel", "CUSTOMIZE", "Pick your runner's colours. Everyone sees them in multiplayer.");

            var stage = UIFactory.MakeImage(panel, "Preview", UIFactory.FieldColor);
            stage.Height(330f);
            var raw = UIFactory.Create("Model", stage.transform).Stretch().gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.color = new Color(1f, 1f, 1f, 0f);
            preview = CharacterPreview.Create(raw, networkManagerRigPrefab != null ? networkManagerRigPrefab : MenuLaunch.NetworkRigPrefab, 480, 330);
            if (!preview.HasModel)
            {
                var none = UIFactory.MakeText(stage.transform, "PREVIEW UNAVAILABLE", 18, UIFactory.MutedText, TextAnchor.MiddleCenter, FontStyle.Bold);
                none.rectTransform.Stretch();
            }

            colorNameText = UIFactory.MakeText(panel, "", 18, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            colorNameText.Height(26f);
            SwatchGrid(panel, "Swatches", swatchFrames, GameSettings.OriginalBody, OnPickColor);

            color2NameText = UIFactory.MakeText(panel, "", 18, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            color2NameText.Height(26f);
            SwatchGrid(panel, "Swatches2", swatch2Frames, GameSettings.OriginalAccent, OnPickColor2);

            RefreshColorPicker();
            return panel.GetComponent<CanvasGroup>();
        }

        /// <summary>One row of colour swatches; the first is the robot's own colour for that part.</summary>
        static void SwatchGrid(RectTransform panel, string name, List<Image> frames, Color original, System.Action<int> onPick)
        {
            var grid = UIFactory.Create(name, panel);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(72f, 40f);
            layout.spacing = new Vector2(8f, 6f);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 6;
            int count = GameSettings.PlayerColors.Length;
            grid.Height(Mathf.Ceil(count / 6f) * 46f);

            frames.Clear();
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var frame = UIFactory.MakeImage(grid, "Swatch_" + GameSettings.PlayerColors[i].name, Color.clear, raycast: true);
                var button = frame.gameObject.AddComponent<Button>();
                button.targetGraphic = frame;
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => { Showrunner.Player.GameAudio.UiSelect(); onPick(index); });

                bool isOriginal = i == 0;
                var inner = UIFactory.MakeImage(frame.transform, "Color", isOriginal ? original : GameSettings.PlayerColors[i].color).rectTransform;
                inner.Stretch(4f);
                if (isOriginal)
                {
                    var t = UIFactory.MakeText(inner, "ORIG", 14, new Color(0.08f, 0.08f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold);
                    t.rectTransform.Stretch();
                }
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
            if (colorNameText != null) colorNameText.text = "BODY:  " + GameSettings.PlayerColors[body].name;
            if (color2NameText != null) color2NameText.text = "SECONDARY (LIGHTS):  " + GameSettings.PlayerColors[accents].name;
            if (preview != null) preview.SetColors(body, accents);
        }

        CanvasGroup BuildSettingsPanel()
        {
            var panel = SidePanel("SettingsPanel", "SETTINGS", "Saved automatically. Also available from the pause menu.");
            sensSlider = SliderRow(panel, "MOUSE SENSITIVITY", 0.05f, 3f, OnSensitivity, out sensValue);
            fovSlider = SliderRow(panel, "FIELD OF VIEW", 60f, 120f, OnFov, out fovValue);
            fovSlider.wholeNumbers = true;
            volSlider = SliderRow(panel, "MASTER VOLUME", 0f, 1f, OnVolume, out volValue);
            settingsOptions = SettingsOptions.Create(panel);
            Spacer(panel, 6f);

            // Theme and reset share a row to keep the panel on screen.
            var buttons = UIFactory.Create("SettingsButtons", panel);
            UIFactory.HorizontalLayout(buttons.gameObject, 10f).childForceExpandWidth = true;
            buttons.Height(46f);
            var themeButton = MenuButton(buttons, "Menu Theme", OnToggleTheme, height: 46f);
            themeButtonLabel = themeButton.GetComponentInChildren<Text>();
            themeButtonLabel.fontSize = 17;
            RefreshThemeLabel();
            MenuButton(buttons, "Reset to Defaults", OnResetSettings, height: 46f).GetComponentInChildren<Text>().fontSize = 17;
            return panel.GetComponent<CanvasGroup>();
        }

        CanvasGroup BuildControlsPanel()
        {
            var panel = SidePanel("ControlsPanel", "CONTROLS", "Keyboard & mouse. Gamepad is supported too.");
            ControlRow(panel, "MOVE", "W  A  S  D");
            ControlRow(panel, "LOOK", "MOUSE");
            ControlRow(panel, "JUMP", "SPACE");
            ControlRow(panel, "CROUCH / SLIDE", "CTRL  or  C");
            ControlRow(panel, "WALL RUN", "JUMP ALONG A WALL");
            ControlRow(panel, "VAULT / MANTLE", "RUN INTO A LEDGE");
            ControlRow(panel, "PAUSE", "ESC  or  F1");
            return panel.GetComponent<CanvasGroup>();
        }

        void BuildLoadingOverlay()
        {
            var bg = UIFactory.MakeImage(root, "Loading", new Color(0.01f, 0.01f, 0.02f, 1f), raycast: true);
            bg.rectTransform.Stretch();
            loadingGroup = bg.gameObject.AddComponent<CanvasGroup>();
            loadingGroup.alpha = 0f;

            loadingLabel = UIFactory.MakeText(bg.transform, "LOADING", 28, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            loadingLabel.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(96f, 110f), new Vector2(1200f, 40f));

            var track = UIFactory.MakeImage(bg.transform, "Track", new Color(1f, 1f, 1f, 0.12f)).rectTransform;
            track.Place(Vector2.zero, Vector2.zero, new Vector2(96f, 90f), new Vector2(420f, 4f));
            loadingFill = UIFactory.MakeImage(track, "Fill", UIFactory.Accent).rectTransform;
            loadingFill.anchorMin = Vector2.zero;
            loadingFill.anchorMax = new Vector2(0f, 1f);
            loadingFill.offsetMin = loadingFill.offsetMax = Vector2.zero;

            bg.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ small builders

        static Button MenuButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick, bool primary = false, float height = 54f)
        {
            var b = UIFactory.MakeButton(parent, label, onClick, primary, height);
            b.gameObject.AddComponent<MenuButtonFx>();
            return b;
        }

        RectTransform SidePanel(string name, string title, string sub)
        {
            var bg = UIFactory.MakeImage(root, name, new Color(0.05f, 0.055f, 0.075f, 0.94f), raycast: true);
            var rt = bg.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(700f, 0f), new Vector2(560f, 0f));
            UIFactory.VerticalLayout(bg.gameObject, 10f, new RectOffset(40, 40, 34, 38), TextAnchor.UpperLeft);
            bg.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            bg.gameObject.AddComponent<CanvasGroup>();

            var edge = UIFactory.MakeImage(bg.transform, "Edge", UIFactory.Accent).rectTransform;
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            edge.anchorMin = Vector2.zero;
            edge.anchorMax = new Vector2(0f, 1f);
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(4f, 0f);
            edge.anchoredPosition = Vector2.zero;

            var t = UIFactory.MakeText(bg.transform, title, 44, UIFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.Height(56f);
            var s = UIFactory.MakeText(bg.transform, sub, 17, UIFactory.MutedText, TextAnchor.UpperLeft);
            s.horizontalOverflow = HorizontalWrapMode.Wrap;
            s.Height(28f);
            Spacer(bg.transform, 10f);
            return rt;
        }

        Slider SliderRow(Transform parent, string label, float min, float max, UnityEngine.Events.UnityAction<float> onChanged, out Text valueText)
        {
            var header = UIFactory.Create(label, parent);
            header.Height(26f);
            var l = UIFactory.MakeText(header, label, 17, UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold);
            l.rectTransform.Stretch();
            valueText = UIFactory.MakeText(header, "", 20, UIFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            valueText.rectTransform.Stretch();
            var slider = UIFactory.MakeSlider(parent, min, max, min, onChanged);
            Spacer(parent, 8f);
            return slider;
        }

        static void ControlRow(Transform parent, string action, string keys)
        {
            var row = UIFactory.Create(action, parent);
            row.Height(40f);
            var line = UIFactory.MakeImage(row, "Line", new Color(1f, 1f, 1f, 0.06f)).rectTransform;
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(1f, 0f);
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, 1f);
            var a = UIFactory.MakeText(row, action, 17, UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold);
            a.rectTransform.Stretch();
            var k = UIFactory.MakeText(row, keys, 19, UIFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            k.rectTransform.Stretch();
        }

        static void Label(Transform parent, string text)
        {
            var t = UIFactory.MakeText(parent, text, 16, UIFactory.MutedText, TextAnchor.LowerLeft, FontStyle.Bold);
            t.Height(22f);
        }

        static void Spacer(Transform parent, float height) => UIFactory.Create("Spacer", parent).Height(height);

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
                float a = t < 0.45f ? 0.9f : Mathf.Lerp(0.9f, 0f, Mathf.SmoothStep(0f, 1f, (t - 0.45f) / 0.55f));
                tex.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }
    }
}
