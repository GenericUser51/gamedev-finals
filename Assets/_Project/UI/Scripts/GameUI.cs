using System.Collections.Generic;
using Showrunner.Gameplay;
using Showrunner.Multiplayer;
using Showrunner.Player;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Drop-in game UI: main menu (single-player + multiplayer), HUD, pause menu, settings, crosshair and respawn fade.
    /// Builds its own Canvas at runtime. If the scene has no NetworkManager, the Multiplayer menu spawns
    /// <see cref="networkManagerRigPrefab"/> on demand and swaps the offline player for a networked one.
    /// Replaces the legacy OnGUI <see cref="MultiplayerSessionUI"/> box if one is in the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameUI : MonoBehaviour
    {
        enum View { MainMenu, Multiplayer, Playing, Paused, Settings }

        const string DefaultRigPath = "Assets/_Project/Multiplayer/Prefabs/NetworkManagerRig.prefab";

        [Header("Branding")]
        [SerializeField] string gameTitle = "ROOFTOPS";
        [SerializeField] string subtitle = "Run the skyline. Don't look down.";

        [Header("Multiplayer")]
        [Tooltip("Spawned when Host/Join is pressed and the scene has no NetworkManager. Auto-filled from " + DefaultRigPath)]
        [SerializeField] GameObject networkManagerRigPrefab;
        [SerializeField] string address = "127.0.0.1";
        [SerializeField] ushort port = 7777;

        [Header("Main Menu Scene")]
        [Tooltip("Separate menu scene. If it exists, 'Main Menu' / 'Disconnect' return there instead of the in-game menu overlay.")]
        [SerializeField] string mainMenuScene = "MainMenu";

        [Header("Controls")]
        [SerializeField] Key pauseKey = Key.Escape;
        [Tooltip("Second pause key. Escape also releases the cursor in the Editor, so F1 is handy while testing.")]
        [SerializeField] Key altPauseKey = Key.F1;

        [Header("HUD")]
        [Tooltip("Speed (m/s) at which the speed bar is full. Roughly MovementProfile.MaxSpeed.")]
        [SerializeField] float speedBarMax = 16f;
        [SerializeField] float respawnFadeTime = 0.6f;
        [SerializeField] float toastDuration = 2.2f;

        const string PrefSensitivity = GameSettings.PrefSensitivity;
        const string PrefFov = GameSettings.PrefFov;
        const string PrefVolume = GameSettings.PrefVolume;
        const string PrefAddress = GameSettings.PrefAddress;
        const string PrefPort = GameSettings.PrefPort;

        static bool skipMenuOnNextLoad;
        bool returningToMenu;

        bool HasMenuScene => SceneLoader.Exists(mainMenuScene) && SceneManager.GetActiveScene().name != mainMenuScene;

        View view = View.MainMenu;
        View settingsReturnView = View.MainMenu;
        bool wasConnected;

        // Widgets
        RectTransform root;
        GameObject mainMenuPanel, mainColumn, multiplayerColumn, pausePanel, settingsPanel, hudRoot, crosshair, pauseDim;
        GameObject pauseRestartButton, pauseOnlineNote;
        Text mainStatusText, mpStatusText, speedText, stateText, timerText, checkpointText, networkText, toastText;

        // Race placement (multiplayer)
        GameObject placeRoot;
        Text placeText, placeOfText, standingsText;
        RaceCourse raceCourse;
        float nextRacePublish;
        Text pauseLeaveLabel;
        Text sensValue, fovValue, volValue;
        Slider sensSlider, fovSlider, volSlider;
        RectTransform speedFill;
        Image fadeImage;
        CanvasGroup toastGroup;
        InputField addressField, portField, nameField;

        // State
        PlayerMovement player;
        float nextPlayerSearch;
        bool runArmed;   // true once the player is in control; the stopwatch starts on the first frame with a player
        static RunStopwatch Stopwatch => RunStopwatch.Current;
        readonly HashSet<Checkpoint> reachedCheckpoints = new HashSet<Checkpoint>();
        int totalCheckpoints;
        float toastTimer;
        float fadeAlpha;

        // Offline (non-networked) players in the scene, hidden while a network session runs.
        readonly List<GameObject> offlinePlayers = new List<GameObject>();
        CinemachineVirtualCameraBase sceneVcam;
        Transform sceneVcamFollow;

        float sensitivity = 1f, fov = 90f, volume = 1f;
        bool hasSavedLook;

        static bool Online
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }

        bool HasOfflineMode => offlinePlayers.Count > 0;
        GameObject RigPrefab => networkManagerRigPrefab != null ? networkManagerRigPrefab : MenuLaunch.NetworkRigPrefab;
        bool HasMultiplayer => RigPrefab != null || NetworkManager.Singleton != null;

        // When a scene is started from the MainMenu scene and has no GameUI of its own, add one automatically.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void RegisterAutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BootstrapFirstScene() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            if (FindAnyObjectByType<MainMenuUI>(FindObjectsInactive.Include) != null) return;
            if (FindAnyObjectByType<GameUI>(FindObjectsInactive.Include) != null) return;

            // Add the UI to any playable level (has a player or checkpoints), even if the scene file doesn't
            // contain a GameUI. Needed for Multiplayer Play Mode virtual players, which load the saved scene.
            bool playable = MenuLaunch.CameFromMenu
                || FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include) != null
                || FindAnyObjectByType<Checkpoint>(FindObjectsInactive.Include) != null;
            if (!playable) return;

            new GameObject("GameUI (auto)").AddComponent<GameUI>();
        }

        // ------------------------------------------------------------------ lifecycle

#if UNITY_EDITOR
        void Reset() => AutoAssignRig();
        void OnValidate() => AutoAssignRig();
        void Awake() => AutoAssignRig(); // runtime-added GameUI (auto) gets the rig too

        void AutoAssignRig()
        {
            if (networkManagerRigPrefab == null)
                networkManagerRigPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(DefaultRigPath);
        }
#endif

        void OnEnable()
        {
            Checkpoint.Reached += OnCheckpointReached;
            KillZone.Respawned += OnRespawned;
        }

        void OnDisable()
        {
            Checkpoint.Reached -= OnCheckpointReached;
            KillZone.Respawned -= OnRespawned;
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            if (raceCourse != null) raceCourse.LocalFinished -= OnLocalFinished;
        }

        void Start()
        {
            DisableLegacySessionUI();
            EnsureEventSystem();
            LoadSettings();
            CollectOfflinePlayers();
            totalCheckpoints = CountCheckpoints();

            BuildCanvas();

            raceCourse = RaceCourse.Current;
            raceCourse.LocalFinished += OnLocalFinished;

            LaunchMode launch = MenuLaunch.Consume();

            if (Online)
            {
                // e.g. the scene was reloaded by Netcode scene sync while connected.
                SetOfflinePlayersActive(false);
                ResetRun();
                ShowView(View.Playing);
            }
            else if (launch == LaunchMode.SinglePlayer || skipMenuOnNextLoad)
            {
                // Started from the MainMenu scene's Play button (or Restart): go straight into the run.
                skipMenuOnNextLoad = false;
                ResetRun();
                ShowView(View.Playing);
            }
            else if (launch == LaunchMode.Host || launch == LaunchMode.Client || launch == LaunchMode.Server)
            {
                // Started from the MainMenu scene's Multiplayer panel.
                address = MenuLaunch.Address;
                port = MenuLaunch.Port;
                addressField.text = address;
                portField.text = port.ToString();
                StartSession(asHost: launch == LaunchMode.Host, serverOnly: launch == LaunchMode.Server);
            }
            else
            {
                // Scene opened directly (e.g. pressing Play on Rooftops in the Editor): show the in-game menu.
                ShowView(View.MainMenu);
            }
        }

        void ReturnToMenuScene(string message)
        {
            if (returningToMenu) return;
            returningToMenu = true;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MenuLaunch.ReturnMessage = message;
            if (SceneLoader.LoadAsync(mainMenuScene) == null)
            {
                returningToMenu = false;
                ShowView(View.MainMenu);
                SetStatus(message, false);
            }
        }

        void Update()
        {
            bool connected = Online;
            if (wasConnected && !connected) OnDisconnected("Disconnected from session.");
            wasConnected = connected;

            HandlePauseKeys();
            ResolvePlayer();
            UpdateHud();
            UpdateToast();
            UpdateFade();
        }

        // ------------------------------------------------------------------ view state

        void ShowView(View next)
        {
            view = next;
            bool playing = view == View.Playing;
            bool inMenu = view == View.MainMenu || view == View.Multiplayer;
            bool overWorld = settingsReturnView == View.Playing || settingsReturnView == View.Paused;

            mainMenuPanel.SetActive(inMenu);
            mainColumn.SetActive(view == View.MainMenu);
            multiplayerColumn.SetActive(view == View.Multiplayer);
            pausePanel.SetActive(view == View.Paused);
            settingsPanel.SetActive(view == View.Settings);
            hudRoot.SetActive(!inMenu && !(view == View.Settings && !overWorld));
            pauseDim.SetActive(view == View.Paused || (view == View.Settings && overWorld));
            crosshair.SetActive(playing);

            if (view == View.Paused) RefreshPauseButtons();

            // Single-player pause freezes time; in multiplayer the world keeps running.
            bool freeze = !Online && (view == View.Paused || (view == View.Settings && settingsReturnView == View.Paused));
            Time.timeScale = freeze ? 0f : 1f;

            if (playing)
            {
                runArmed = true;
                if (Stopwatch.HasStarted) Stopwatch.Resume();
            }
            SetGameplayFocus(playing);

            if (!playing && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void HandlePauseKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool pressed = (pauseKey != Key.None && kb[pauseKey].wasPressedThisFrame) ||
                           (altPauseKey != Key.None && kb[altPauseKey].wasPressedThisFrame);
            if (!pressed) return;

            switch (view)
            {
                case View.Playing: ShowView(View.Paused); break;
                case View.Paused: ShowView(View.Playing); break;
                case View.Settings: ShowView(settingsReturnView); break;
                case View.Multiplayer: ShowView(View.MainMenu); break;
            }
        }

        void SetGameplayFocus(bool active)
        {
            MultiplayerSessionUI.IsMenuOpen = !active;

            if (NetworkPlayer.LocalPlayer != null)
            {
                NetworkPlayer.LocalPlayer.SetInputFocus(active);
                return;
            }

            if (player != null && player.TryGetComponent(out PlayerInputState input))
            {
                input.cursorLocked = active;
                input.cursorInputForLook = active;
                input.GameplayInputEnabled = active;
            }

            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }

        void RefreshPauseButtons()
        {
            bool online = Online;
            pauseRestartButton.SetActive(!online);
            pauseOnlineNote.SetActive(online);
            pauseLeaveLabel.text = online ? "DISCONNECT" : "MAIN MENU";
        }

        // ------------------------------------------------------------------ actions

        void OnPlaySinglePlayer()
        {
            SetOfflinePlayersActive(true);
            ResetRun();
            ShowView(View.Playing);
        }

        void OnOpenMultiplayer()
        {
            SetStatus(string.Empty, false);
            ShowView(View.Multiplayer);
        }

        void OnHost() => StartSession(asHost: true, serverOnly: false);
        void OnJoin() => StartSession(asHost: false, serverOnly: false);
        void OnDedicatedServer() => StartSession(asHost: false, serverOnly: true);

        void StartSession(bool asHost, bool serverOnly)
        {
            NetworkManager nm = EnsureNetworkManager();
            if (nm == null)
            {
                SetStatus("Multiplayer isn't set up. Run Tools > Multiplayer > Build Network Prefabs, " +
                          "then assign NetworkManagerRig on the GameUI component.", true);
                return;
            }

            address = string.IsNullOrWhiteSpace(addressField.text) ? "127.0.0.1" : addressField.text.Trim();
            if (ushort.TryParse(portField.text, out ushort parsed)) port = parsed;
            PlayerPrefs.SetString(PrefAddress, address);
            PlayerPrefs.SetInt(PrefPort, port);
            GameSettings.PlayerName = NetworkPlayer.SanitizeName(nameField.text);
            NetworkPlayer.LocalName = GameSettings.PlayerName;
            NetworkPlayer.LocalColor = GameSettings.PlayerColor32;
            NetworkPlayer.LocalAccentColor = GameSettings.PlayerColor2_32;
            LanDiscovery.ServerName = serverOnly ? "DEDICATED SERVER"
                : (string.IsNullOrEmpty(GameSettings.PlayerName) ? "HOST" : GameSettings.PlayerName) + "'S GAME";

            var transport = nm.GetComponent<UnityTransport>();
            if (transport != null)
            {
                if (asHost || serverOnly) transport.SetConnectionData("0.0.0.0", port);
                else transport.SetConnectionData(address, port);
            }

            // Hide the offline player so it doesn't clash with the networked one, and remember the camera target.
            CaptureSceneCamera();
            SetOfflinePlayersActive(false);
            player = null;

            // Close the menu first so the spawned NetworkPlayer grabs input focus.
            ResetRun();
            ShowView(View.Playing);

            bool started = asHost ? nm.StartHost() : serverOnly ? nm.StartServer() : nm.StartClient();
            if (!started)
            {
                if (MenuLaunch.CameFromMenu && HasMenuScene)
                {
                    ReturnToMenuScene("Failed to start network session. Is the port already in use?");
                    return;
                }
                RestoreOfflineMode();
                ShowView(View.Multiplayer);
                SetStatus("Failed to start network session. Is the port already in use?", true);
                return;
            }

            SetStatus(string.Empty, false);
            if (asHost) ShowToast($"HOSTING ON PORT {port}", UIFactory.Accent);
            else if (serverOnly) ShowToast($"SERVER RUNNING ON PORT {port}", UIFactory.Accent);
            else ShowToast($"CONNECTING TO {address}:{port}", UIFactory.TextColor);
        }

        NetworkManager EnsureNetworkManager()
        {
            if (NetworkManager.Singleton != null) return NetworkManager.Singleton;

            var existing = FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                existing.gameObject.SetActive(true);
                return existing;
            }

            if (RigPrefab == null) return null;
            GameObject rig = Instantiate(RigPrefab);
            rig.name = "NetworkManagerRig";
            DisableLegacySessionUI();
            return rig.GetComponent<NetworkManager>();
        }

        void OnResume() => ShowView(View.Playing);

        void OnOpenSettings()
        {
            settingsReturnView = view;
            ShowView(View.Settings);
        }

        void OnSettingsBack() => ShowView(settingsReturnView);

        void OnLeave()
        {
            if (HasMenuScene)
            {
                bool wasOnline = Online;
                wasConnected = false;
                if (wasOnline) NetworkManager.Singleton.Shutdown();
                ReturnToMenuScene(wasOnline ? "Left the session." : null);
                return;
            }

            if (Online)
            {
                NetworkManager.Singleton.Shutdown();
                OnDisconnected("Left the session.");
            }
            else
            {
                ResetRun();
                ShowView(View.MainMenu);
                SetStatus(string.Empty, false);
            }
        }

        void OnRestart()
        {
            Time.timeScale = 1f;
            skipMenuOnNextLoad = true;
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            // Works in Play Mode even if the scene isn't in Build Settings.
            if (scene.buildIndex < 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                    scene.path, new LoadSceneParameters(LoadSceneMode.Single));
                return;
            }
#endif
            SceneManager.LoadScene(scene.buildIndex);
        }

        void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnDisconnected(string reason)
        {
            wasConnected = false;
            if (MenuLaunch.CameFromMenu && HasMenuScene)
            {
                ReturnToMenuScene(reason);
                return;
            }
            RestoreOfflineMode();
            Stopwatch.Pause();
            ShowView(View.MainMenu);
            SetStatus(reason, false);
        }

        void ResetRun()
        {
            runArmed = false;
            Stopwatch.ResetTimer();
            reachedCheckpoints.Clear();
            if (raceCourse != null) raceCourse.ResetProgress();
            totalCheckpoints = CountCheckpoints();
        }

        // ------------------------------------------------------------------ offline <-> online swap

        void CollectOfflinePlayers()
        {
            offlinePlayers.Clear();
            foreach (var pm in FindObjectsByType<PlayerMovement>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (pm.GetComponent<NetworkObject>() == null) offlinePlayers.Add(pm.gameObject);
        }

        void SetOfflinePlayersActive(bool active)
        {
            foreach (var go in offlinePlayers)
                if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        void CaptureSceneCamera()
        {
            if (sceneVcam != null) return;
            sceneVcam = FindAnyObjectByType<CinemachineVirtualCameraBase>(FindObjectsInactive.Exclude);
            sceneVcamFollow = sceneVcam != null ? sceneVcam.Follow : null;
        }

        void RestoreOfflineMode()
        {
            player = null;
            SetOfflinePlayersActive(true);
            if (sceneVcam != null && sceneVcamFollow != null)
            {
                sceneVcam.Follow = sceneVcamFollow;
                sceneVcam.OnTargetObjectWarped(sceneVcamFollow, sceneVcamFollow.position - sceneVcam.transform.position);
            }
        }

        // ------------------------------------------------------------------ gameplay hooks

        void OnCheckpointReached(Checkpoint cp)
        {
            if (cp == null || !reachedCheckpoints.Add(cp)) return;
            totalCheckpoints = Mathf.Max(totalCheckpoints, CountCheckpoints());
            ShowToast($"CHECKPOINT  {reachedCheckpoints.Count}/{totalCheckpoints}", UIFactory.Accent);
        }

        void OnRespawned()
        {
            fadeAlpha = 1f;
            ShowToast("RESPAWNED", UIFactory.TextColor);
        }

        void ResolvePlayer()
        {
            if (player != null && player.isActiveAndEnabled) return;
            if (Time.unscaledTime < nextPlayerSearch) return;
            nextPlayerSearch = Time.unscaledTime + 0.5f;

            PlayerMovement found = null;
            if (NetworkPlayer.LocalPlayer != null) found = NetworkPlayer.LocalPlayer.GetComponent<PlayerMovement>();
            else if (!Online) found = FindAnyObjectByType<PlayerMovement>();

            if (found == null || found == player) return;
            player = found;
            OnPlayerFound();
        }

        void OnPlayerFound()
        {
            if (!hasSavedLook)
            {
                if (player.TryGetComponent(out PlayerLook look)) sensitivity = look.MouseSensitivity;
                if (player.TryGetComponent(out PlayerSpeedFov speedFov)) fov = speedFov.HorizontalFov;
                RefreshSettingsWidgets();
            }

            ApplySettings();
            SetGameplayFocus(view == View.Playing);

            // Offline player: use the colour picked in the main menu (networked players sync theirs via NetworkPlayer).
            if (!player.TryGetComponent(out NetworkPlayer _))
            {
                if (!player.TryGetComponent(out PlayerTint tint)) tint = player.gameObject.AddComponent<PlayerTint>();
                tint.SetColors(GameSettings.ColorAt(GameSettings.PlayerColorIndex),
                               GameSettings.ColorAt(GameSettings.PlayerColor2Index));
            }
        }

        // ------------------------------------------------------------------ settings

        void LoadSettings()
        {
            hasSavedLook = PlayerPrefs.HasKey(PrefSensitivity);
            sensitivity = PlayerPrefs.GetFloat(PrefSensitivity, 1f);
            fov = PlayerPrefs.GetFloat(PrefFov, 90f);
            volume = PlayerPrefs.GetFloat(PrefVolume, 1f);
            address = PlayerPrefs.GetString(PrefAddress, address);
            port = (ushort)Mathf.Clamp(PlayerPrefs.GetInt(PrefPort, port), 1, ushort.MaxValue);
            AudioListener.volume = volume;
        }

        void SaveSettings()
        {
            hasSavedLook = true;
            PlayerPrefs.SetFloat(PrefSensitivity, sensitivity);
            PlayerPrefs.SetFloat(PrefFov, fov);
            PlayerPrefs.SetFloat(PrefVolume, volume);
            PlayerPrefs.Save();
        }

        void ApplySettings()
        {
            AudioListener.volume = volume;
            if (player == null) return;
            if (player.TryGetComponent(out PlayerLook look))
            {
                look.MouseSensitivity = sensitivity;
                look.InvertY = GameSettings.InvertY;
            }
            if (player.TryGetComponent(out PlayerSpeedFov speedFov)) speedFov.HorizontalFov = fov;
        }

        void RefreshSettingsWidgets()
        {
            if (sensSlider == null) return;
            sensSlider.SetValueWithoutNotify(sensitivity);
            fovSlider.SetValueWithoutNotify(fov);
            volSlider.SetValueWithoutNotify(volume);
            sensValue.text = sensitivity.ToString("0.00");
            fovValue.text = Mathf.RoundToInt(fov) + "°";
            volValue.text = Mathf.RoundToInt(volume * 100f) + "%";
        }

        void OnSensitivityChanged(float v) { sensitivity = v; SettingChanged(); }
        void OnFovChanged(float v) { fov = Mathf.Round(v); SettingChanged(); }
        void OnVolumeChanged(float v) { volume = v; SettingChanged(); }

        void SettingChanged()
        {
            RefreshSettingsWidgets();
            ApplySettings();
            SaveSettings();
        }

        // ------------------------------------------------------------------ per-frame HUD

        void UpdateHud()
        {
            if (!hudRoot.activeSelf) return;

            // Stopwatch starts the moment the player is in control of a character.
            var sw = Stopwatch;
            if (runArmed && view == View.Playing && player != null && !sw.HasStarted) sw.StartTimer();
            timerText.text = RunStopwatch.Format(sw.Elapsed);
            timerText.color = sw.IsFinished ? UIFactory.Accent : UIFactory.TextColor;

            var nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;

            if (player != null)
            {
                PlayerPose pose = player.Pose;
                float speed = pose.HorizontalSpeed;
                float t = Mathf.Clamp01(speed / Mathf.Max(0.01f, speedBarMax));
                speedText.text = speed.ToString("0.0");
                speedText.color = Color.Lerp(UIFactory.TextColor, UIFactory.Accent, t * t);
                speedFill.anchorMax = new Vector2(t, 1f);
                stateText.text = StateLabel(pose, speed);
            }
            else
            {
                speedText.text = "--";
                stateText.text = online ? (nm.IsServer && !nm.IsHost ? "DEDICATED SERVER" : "WAITING FOR PLAYER") : "NO PLAYER";
                speedFill.anchorMax = new Vector2(0f, 1f);
            }

            checkpointText.gameObject.SetActive(totalCheckpoints > 0);
            if (totalCheckpoints > 0) checkpointText.text = $"CHECKPOINTS  {reachedCheckpoints.Count}/{totalCheckpoints}";

            if (online)
            {
                networkText.gameObject.SetActive(true);
                int count = nm.ConnectedClientsIds.Count;
                networkText.text = nm.IsServer
                    ? $"{(nm.IsHost ? "HOST" : "SERVER")}  ·  PORT {port}  ·  {count} PLAYER{(count == 1 ? "" : "S")}"
                    : nm.IsConnectedClient ? $"CONNECTED  ·  {address}:{port}" : $"CONNECTING  ·  {address}:{port}";
            }
            else networkText.gameObject.SetActive(false);

            UpdateRace(online);
        }

        // ------------------------------------------------------------------ race placement

        void UpdateRace(bool online)
        {
            var local = NetworkPlayer.LocalPlayer;

            // Share our progress with everyone a few times per second.
            if (online && local != null && raceCourse != null && Time.unscaledTime >= nextRacePublish)
            {
                nextRacePublish = Time.unscaledTime + 0.2f;
                local.PublishRaceProgress(raceCourse.ReachedIndex,
                    raceCourse.DistanceToNext(local.transform.position),
                    raceCourse.Finished ? raceCourse.FinishTime : -1f);
            }

            var standings = online ? RaceStandings.Compute() : null;
            bool show = standings != null && standings.Count >= 2;
            placeRoot.SetActive(show);
            standingsText.gameObject.SetActive(show);
            if (!show) return;

            int place = 0;
            var sb = new System.Text.StringBuilder();
            int total = raceCourse != null ? raceCourse.CheckpointCount : 0;
            for (int i = 0; i < standings.Count && i < 8; i++)
            {
                var p = standings[i];
                bool me = p == local;
                if (me) place = i + 1;
                string progress = p.RaceFinished ? RunStopwatch.Format(p.RaceFinishTime)
                    : $"CP {Mathf.Max(0, p.RaceCheckpoint + 1)}/{total}";
                string line = $"{i + 1}.  {p.DisplayName}{(me ? "  (YOU)" : "")}   {progress}";
                sb.AppendLine(me ? $"<color=#FF8C1F>{line}</color>" : line);
            }
            if (place == 0 && local != null) place = RaceStandings.PlaceOf(local);

            standingsText.text = sb.ToString();
            placeText.text = place > 0 ? RaceStandings.Ordinal(place) : "--";
            placeText.color = place == 1 ? new Color(1f, 0.82f, 0.25f) : UIFactory.TextColor;
            placeOfText.text = $"/ {standings.Count}";
        }

        void OnLocalFinished(float time)
        {
            string message = $"FINISHED  ·  {RunStopwatch.Format(time)}";
            var local = NetworkPlayer.LocalPlayer;
            if (Online && local != null)
            {
                local.PublishRaceProgress(raceCourse.ReachedIndex, 0f, time);
                int place = RaceStandings.PlaceOf(local);
                if (place > 0) message = $"FINISHED {RaceStandings.Ordinal(place)}  ·  {RunStopwatch.Format(time)}";
            }
            ShowToast(message, new Color(1f, 0.82f, 0.25f));
        }

        static string StateLabel(PlayerPose pose, float speed)
        {
            switch (pose.State)
            {
                case MovementStateId.Ground:
                    if (pose.Crouched) return "CROUCH";
                    return speed > 0.5f ? "RUN" : "IDLE";
                case MovementStateId.Air: return "AIRBORNE";
                case MovementStateId.Slide: return "SLIDE";
                case MovementStateId.WallRun: return "WALL RUN";
                case MovementStateId.Mantle: return "MANTLE";
                case MovementStateId.Vault: return "VAULT";
                case MovementStateId.Roll: return "ROLL";
                default: return pose.State.ToString().ToUpperInvariant();
            }
        }

        void ShowToast(string message, Color color)
        {
            toastText.text = message;
            toastText.color = color;
            toastTimer = toastDuration;
        }

        void UpdateToast()
        {
            toastTimer = Mathf.Max(0f, toastTimer - Time.unscaledDeltaTime);
            float shown = toastDuration - toastTimer;
            toastGroup.alpha = Mathf.Min(Mathf.Clamp01(shown / 0.15f), Mathf.Clamp01(toastTimer / 0.5f));
        }

        void UpdateFade()
        {
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, respawnFadeTime));
            fadeImage.color = new Color(0f, 0f, 0f, fadeAlpha * fadeAlpha);
            fadeImage.enabled = fadeAlpha > 0.001f;
        }

        void SetStatus(string message, bool error)
        {
            Color c = error ? new Color(1f, 0.42f, 0.38f) : UIFactory.MutedText;
            foreach (var t in new[] { mainStatusText, mpStatusText })
            {
                if (t == null) continue;
                t.text = message;
                t.color = c;
            }
        }

        // ------------------------------------------------------------------ scene helpers

        static int CountCheckpoints() =>
            FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;

        static void DisableLegacySessionUI()
        {
            foreach (var legacy in FindObjectsByType<MultiplayerSessionUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                legacy.enabled = false;
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
        }

        // ------------------------------------------------------------------ construction

        void BuildCanvas()
        {
            var canvasGo = new GameObject("GameUI_Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            root = (RectTransform)canvasGo.transform;

            BuildHud();
            BuildCrosshair();
            pauseDim = UIFactory.MakeImage(root, "PauseDim", new Color(0f, 0f, 0f, 0.55f), raycast: true).gameObject;
            pauseDim.GetComponent<RectTransform>().Stretch();
            BuildMainMenu();
            BuildPauseMenu();
            BuildSettings();
            BuildFade();
            RefreshSettingsWidgets();
        }

        void BuildHud()
        {
            hudRoot = UIFactory.Create("HUD", root).Stretch().gameObject;
            var hud = hudRoot.transform;

            // --- Arrows + names above other players (first child, so the rest of the HUD draws on top)
            PlayerNameplates.Create(hud);

            // --- Bottom-left: speedometer
            var speedBox = UIFactory.Create("Speed", hud).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(48f, 44f), new Vector2(360f, 130f));

            stateText = UIFactory.MakeText(speedBox, "IDLE", 22, UIFactory.Accent, TextAnchor.LowerLeft, FontStyle.Bold);
            stateText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(360f, 28f));

            speedText = UIFactory.MakeText(speedBox, "0.0", 72, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            speedText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 14f), new Vector2(200f, 80f));
            var unit = UIFactory.MakeText(speedBox, "M/S", 20, UIFactory.MutedText, TextAnchor.LowerLeft, FontStyle.Bold);
            unit.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 26f), new Vector2(80f, 30f));

            var barBg = UIFactory.MakeImage(speedBox, "SpeedBar", new Color(1f, 1f, 1f, 0.15f)).rectTransform;
            barBg.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(300f, 6f));
            speedFill = UIFactory.MakeImage(barBg, "Fill", UIFactory.Accent).rectTransform;
            speedFill.anchorMin = Vector2.zero;
            speedFill.anchorMax = new Vector2(0f, 1f);
            speedFill.offsetMin = speedFill.offsetMax = Vector2.zero;

            // --- Top-right: timer, checkpoints, network
            var info = UIFactory.Create("Info", hud).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -36f), new Vector2(520f, 160f));
            UIFactory.VerticalLayout(info.gameObject, 4f, null, TextAnchor.UpperRight);

            timerText = UIFactory.MakeText(info, "00:00.00", 46, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold);
            timerText.Height(52f);
            checkpointText = UIFactory.MakeText(info, "CHECKPOINTS  0/0", 20, UIFactory.Accent, TextAnchor.UpperRight, FontStyle.Bold);
            checkpointText.Height(26f);
            networkText = UIFactory.MakeText(info, "", 18, UIFactory.MutedText, TextAnchor.UpperRight, FontStyle.Bold);
            networkText.Height(24f);

            // --- Top-left: pause hint
            var hint = UIFactory.MakeText(hud, $"[{KeyLabel(pauseKey)}] PAUSE", 16, new Color(1f, 1f, 1f, 0.45f), TextAnchor.UpperLeft, FontStyle.Bold);
            hint.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -36f), new Vector2(300f, 24f));

            // --- Top-center: race placement (multiplayer only)
            var placeRt = UIFactory.Create("Placement", hud).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(360f, 110f));
            placeRoot = placeRt.gameObject;
            placeText = UIFactory.MakeText(placeRt, "1ST", 84, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold);
            placeText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(1f, 1f), new Vector2(40f, 0f), new Vector2(220f, 100f));
            var placeShadow = placeText.gameObject.AddComponent<Shadow>();
            placeShadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            placeShadow.effectDistance = new Vector2(3f, -3f);
            placeOfText = UIFactory.MakeText(placeRt, "/ 2", 30, UIFactory.MutedText, TextAnchor.UpperLeft, FontStyle.Bold);
            placeOfText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(50f, -14f), new Vector2(120f, 40f));
            placeRoot.SetActive(false);

            // --- Top-left (under the pause hint): live standings
            standingsText = UIFactory.MakeText(hud, "", 18, UIFactory.TextColor, TextAnchor.UpperLeft, FontStyle.Bold);
            standingsText.supportRichText = true;
            standingsText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -72f), new Vector2(480f, 220f));
            var standingsShadow = standingsText.gameObject.AddComponent<Shadow>();
            standingsShadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            standingsShadow.effectDistance = new Vector2(2f, -2f);
            standingsText.gameObject.SetActive(false);

            // --- Center-upper: toast
            var toastRt = UIFactory.Create("Toast", hud).Place(new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 60f));
            toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastText = UIFactory.MakeText(toastRt, "", 40, UIFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastText.rectTransform.Stretch();
            var shadow = toastText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        void BuildCrosshair()
        {
            crosshair = UIFactory.Create("Crosshair", root).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f)).gameObject;
            var outline = UIFactory.MakeImage(crosshair.transform, "Outline", new Color(0f, 0f, 0f, 0.5f)).rectTransform;
            outline.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
            var dot = UIFactory.MakeImage(crosshair.transform, "Dot", Color.white).rectTransform;
            dot.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
        }

        void BuildMainMenu()
        {
            var panel = UIFactory.Create("MainMenu", root).Stretch();
            mainMenuPanel = panel.gameObject;

            // Darken the left side so text reads over the city.
            var shade = UIFactory.MakeImage(panel, "Shade", new Color(0.02f, 0.025f, 0.035f, 0.82f), raycast: true).rectTransform;
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = new Vector2(0f, 1f);
            shade.pivot = new Vector2(0f, 0.5f);
            shade.sizeDelta = new Vector2(680f, 0f);
            var edge = UIFactory.MakeImage(shade, "Edge", UIFactory.Accent).rectTransform;
            edge.anchorMin = new Vector2(1f, 0f);
            edge.anchorMax = Vector2.one;
            edge.pivot = new Vector2(0f, 0.5f);
            edge.sizeDelta = new Vector2(4f, 0f);

            // ---- Main column: Play / Multiplayer / Settings / Quit
            var col = MenuColumn(panel, "MainColumn");
            mainColumn = col.gameObject;
            MenuHeader(col, gameTitle, 96, subtitle);

            if (HasOfflineMode)
                UIFactory.MakeButton(col, "Play", OnPlaySinglePlayer, primary: true, height: 64f);

            if (HasMultiplayer)
                UIFactory.MakeButton(col, "Multiplayer", OnOpenMultiplayer, primary: !HasOfflineMode, height: HasOfflineMode ? 52f : 64f);

            UIFactory.MakeButton(col, "Settings", OnOpenSettings);
            UIFactory.MakeButton(col, "Quit", OnQuit);

            mainStatusText = StatusText(col);

            // ---- Multiplayer column: address + Host / Join / Server / Back
            var mp = MenuColumn(panel, "MultiplayerColumn");
            multiplayerColumn = mp.gameObject;
            MenuHeader(mp, "MULTIPLAYER", 64, "Host a race, pick a game on your network, or join by IP.");

            Label(mp, "YOUR NAME");
            nameField = UIFactory.MakeInputField(mp, GameSettings.PlayerName, "PLAYER", InputField.ContentType.Standard);
            nameField.characterLimit = NetworkPlayer.MaxNameLength;
            UIFactory.MakeButton(mp, "Host Game", OnHost, primary: true, height: 56f);

            ServerBrowserView.Create(mp, OnJoinListed, maxRows: 3);

            Label(mp, "OR JOIN BY IP  ·  PORT");
            var row = UIFactory.Create("AddressRow", mp);
            UIFactory.HorizontalLayout(row.gameObject, 10f);
            row.Height(46f);
            addressField = UIFactory.MakeInputField(row, address, "127.0.0.1", InputField.ContentType.Standard);
            addressField.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            portField = UIFactory.MakeInputField(row, port.ToString(), "7777", InputField.ContentType.IntegerNumber);
            portField.characterLimit = 5;
            portField.gameObject.AddComponent<LayoutElement>().preferredWidth = 120f;

            var joinRow = UIFactory.Create("JoinRow", mp);
            UIFactory.HorizontalLayout(joinRow.gameObject, 10f).childForceExpandWidth = true;
            joinRow.Height(48f);
            UIFactory.MakeButton(joinRow, "Join by IP", OnJoin, height: 48f);
            UIFactory.MakeButton(joinRow, "Server", OnDedicatedServer, height: 48f);
            UIFactory.MakeButton(joinRow, "Back", () => ShowView(View.MainMenu), height: 48f);

            mpStatusText = StatusText(mp);

            var controls = UIFactory.MakeText(panel,
                "WASD  MOVE     SPACE  JUMP     CTRL / C  CROUCH · SLIDE     MOUSE  LOOK     " + KeyLabel(pauseKey) + "  PAUSE",
                16, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerLeft, FontStyle.Bold);
            controls.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(96f, 40f), new Vector2(1400f, 24f));
        }

        void OnJoinListed(LanServer server)
        {
            addressField.text = server.Address;
            portField.text = server.Port.ToString();
            OnJoin();
        }

        static RectTransform MenuColumn(Transform panel, string name)
        {
            var col = UIFactory.Create(name, panel).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(500f, 1000f));
            UIFactory.VerticalLayout(col.gameObject, 12f, null, TextAnchor.MiddleLeft);
            return col;
        }

        static void MenuHeader(Transform col, string title, int titleSize, string sub)
        {
            var t = UIFactory.MakeText(col, title, titleSize, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold);
            t.Height(titleSize + 14f);
            var s = UIFactory.MakeText(col, sub, 22, UIFactory.MutedText, TextAnchor.UpperLeft);
            s.horizontalOverflow = HorizontalWrapMode.Wrap;
            s.Height(34f);
            var barRow = UIFactory.Create("BarRow", col);
            barRow.Height(4f);
            UIFactory.MakeImage(barRow, "Bar", UIFactory.Accent).rectTransform
                .Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(120f, 4f));
            Spacer(col, 22f);
        }

        static Text StatusText(Transform col)
        {
            var t = UIFactory.MakeText(col, "", 18, UIFactory.MutedText, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.Height(48f);
            return t;
        }

        void BuildPauseMenu()
        {
            var panel = CenteredPanel("PauseMenu", new Vector2(460f, 0f));
            pausePanel = panel.gameObject;

            var title = UIFactory.MakeText(panel, "PAUSED", 48, UIFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.Height(64f);
            var note = UIFactory.MakeText(panel, "The match keeps running while you're paused.", 16, UIFactory.MutedText);
            note.Height(22f);
            pauseOnlineNote = note.gameObject;
            Spacer(panel, 10f);

            UIFactory.MakeButton(panel, "Resume", OnResume, primary: true, height: 58f);
            pauseRestartButton = UIFactory.MakeButton(panel, "Restart", OnRestart).gameObject;
            UIFactory.MakeButton(panel, "Settings", OnOpenSettings);
            var leave = UIFactory.MakeButton(panel, "Main Menu", OnLeave);
            pauseLeaveLabel = leave.GetComponentInChildren<Text>();
            UIFactory.MakeButton(panel, "Quit Game", OnQuit);
        }

        void BuildSettings()
        {
            var panel = CenteredPanel("Settings", new Vector2(560f, 0f));
            settingsPanel = panel.gameObject;

            var title = UIFactory.MakeText(panel, "SETTINGS", 48, UIFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.Height(64f);
            Spacer(panel, 6f);

            sensSlider = SliderRow(panel, "MOUSE SENSITIVITY", 0.05f, 3f, OnSensitivityChanged, out sensValue);
            fovSlider = SliderRow(panel, "FIELD OF VIEW", 60f, 120f, OnFovChanged, out fovValue);
            fovSlider.wholeNumbers = true;
            volSlider = SliderRow(panel, "MASTER VOLUME", 0f, 1f, OnVolumeChanged, out volValue);
            SettingsOptions.Create(panel, ApplySettings);

            Spacer(panel, 12f);
            UIFactory.MakeButton(panel, "Back", OnSettingsBack, primary: true, height: 56f);
        }

        void BuildFade()
        {
            fadeImage = UIFactory.MakeImage(root, "RespawnFade", new Color(0f, 0f, 0f, 0f));
            fadeImage.rectTransform.Stretch();
            fadeImage.enabled = false;
        }

        // Panel centered on screen that sizes its height to its content.
        RectTransform CenteredPanel(string name, Vector2 size)
        {
            var bg = UIFactory.MakeImage(root, name, UIFactory.PanelColor, raycast: true);
            var rt = bg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            UIFactory.VerticalLayout(bg.gameObject, 10f, new RectOffset(36, 36, 30, 36), TextAnchor.UpperLeft);
            var fitter = bg.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var top = UIFactory.MakeImage(bg.transform, "TopEdge", UIFactory.Accent).rectTransform;
            top.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = Vector2.one;
            top.pivot = new Vector2(0.5f, 1f);
            top.sizeDelta = new Vector2(0f, 4f);
            top.anchoredPosition = Vector2.zero;
            return rt;
        }

        Slider SliderRow(Transform parent, string label, float min, float max, UnityEngine.Events.UnityAction<float> onChanged, out Text valueText)
        {
            var header = UIFactory.Create(label, parent);
            header.Height(26f);
            var l = UIFactory.MakeText(header, label, 18, UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold);
            l.rectTransform.Stretch();
            valueText = UIFactory.MakeText(header, "", 20, UIFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            valueText.rectTransform.Stretch();

            var slider = UIFactory.MakeSlider(parent, min, max, min, onChanged);
            Spacer(parent, 8f);
            return slider;
        }

        static void Label(Transform parent, string text)
        {
            var t = UIFactory.MakeText(parent, text, 16, UIFactory.MutedText, TextAnchor.LowerLeft, FontStyle.Bold);
            t.Height(22f);
        }

        static void Spacer(Transform parent, float height) => UIFactory.Create("Spacer", parent).Height(height);

        static string KeyLabel(Key key) => key == Key.Escape ? "ESC" : key.ToString().ToUpperInvariant();
    }
}
