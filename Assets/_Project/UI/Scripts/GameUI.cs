using System.Collections.Generic;
using Showrunner.Gameplay;
using Showrunner.Multiplayer;
using Showrunner.Player;
using RaceManager = Showrunner.Race.RaceManager;
using RacePhase = Showrunner.Race.RacePhase;
using Unity.Cinemachine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// In-level UI: HUD (speed, timer, checkpoints, race placement, race HUD), pause menu, settings, host/join,
    /// crosshair and respawn fade. Builds its own Canvas at runtime and is added automatically to playable levels.
    /// Opening a level directly drops straight into play; the MainMenu scene is the only main menu.
    /// If the scene has no NetworkManager, Host/Join spawns <see cref="networkManagerRigPrefab"/> on demand and swaps
    /// the offline player for a networked one.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameUI : MonoBehaviour
    {
        enum View { Playing, Paused, Settings, Multiplayer }

        const string DefaultRigPath = "Assets/_Project/Multiplayer/Prefabs/NetworkManagerRig.prefab";

        [Header("Multiplayer")]
        [Tooltip("Spawned when Host/Join is pressed and the scene has no NetworkManager. Auto-filled from " + DefaultRigPath)]
        [SerializeField] GameObject networkManagerRigPrefab;

        [Header("Main Menu Scene")]
        [Tooltip("'Main Menu' / 'Disconnect' return to this scene.")]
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

        bool returningToMenu;

        bool HasMenuScene => SceneLoader.Exists(mainMenuScene) && SceneManager.GetActiveScene().name != mainMenuScene;

        View view = View.Playing;
        View settingsReturnView = View.Paused;
        bool wasConnected;

        RectTransform root;
        GameObject pausePanel, settingsPanel, multiplayerPanel, hudRoot, crosshair, pauseDim;
        GameObject pauseRestartButton, pauseMultiplayerButton, pauseLeaveButton, pauseOnlineNote;
        Text pauseLeaveLabel, hintText;
        Text speedText, stateText, timerText, progressText, networkText, toastText;
        RectTransform speedFill;
        Image fadeImage;
        CanvasGroup toastGroup;
        MultiplayerView multiplayer;

        GameObject placeRoot;
        Text placeText, placeOfText, standingsText;
        RaceCourse raceCourse;
        float nextRacePublish;

        PlayerMovement player;
        float nextPlayerSearch;
        bool runArmed;
        static RunStopwatch Stopwatch => RunStopwatch.Current;
        readonly HashSet<Checkpoint> reachedCheckpoints = new HashSet<Checkpoint>();
        int totalCheckpoints;
        float toastTimer;
        float fadeAlpha;

        readonly List<GameObject> offlinePlayers = new List<GameObject>();
        CinemachineVirtualCameraBase sceneVcam;
        Transform sceneVcamFollow;

        static bool Online
        {
            get
            {
                var nm = NetworkManager.Singleton;
                return nm != null && nm.IsListening;
            }
        }

        static RaceManager ActiveRace
        {
            get
            {
                RaceManager race = RaceManager.Instance;
                return race != null && race.HasTrack ? race : null;
            }
        }

        GameObject RigPrefab => networkManagerRigPrefab != null ? networkManagerRigPrefab : MenuLaunch.NetworkRigPrefab;
        bool HasMultiplayer => RigPrefab != null || NetworkManager.Singleton != null;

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

            bool playable = MenuLaunch.CameFromMenu
                || FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include) != null
                || FindAnyObjectByType<Checkpoint>(FindObjectsInactive.Include) != null;
            if (!playable) return;

            new GameObject("GameUI (auto)").AddComponent<GameUI>();
        }

#if UNITY_EDITOR
        void Reset() => AutoAssignRig();
        void OnValidate() => AutoAssignRig();
        void Awake() => AutoAssignRig();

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
            UIFactory.EnsureEventSystem();
            AudioListener.volume = GameSettings.Volume;
            CollectOfflinePlayers();
            totalCheckpoints = CountCheckpoints();

            BuildCanvas();

            raceCourse = RaceCourse.Current;
            raceCourse.LocalFinished += OnLocalFinished;

            LaunchMode launch = MenuLaunch.Consume();

            if (Online)
            {
                SetOfflinePlayersActive(false);
                ResetRun();
                ShowView(View.Playing);
            }
            else if (launch == LaunchMode.Host || launch == LaunchMode.Client || launch == LaunchMode.Server)
            {
                StartSession(launch);
            }
            else
            {
                ResetRun();
                ShowView(View.Playing);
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
                ShowView(View.Paused);
                ShowToast(message, UIFactory.TextColor);
            }
        }

        void Update()
        {
            bool connected = Online;
            if (wasConnected && !connected) OnDisconnected("Disconnected from session.");
            wasConnected = connected;

            HandleMenuKeys();
            ResolvePlayer();
            UpdateHud();
            UpdateToast();
            UpdateFade();

            if (view != View.Playing) UIFactory.KeepSelection(UIFactory.FirstSelectable(ActivePanel()));
        }

        Transform ActivePanel() => view switch
        {
            View.Paused => pausePanel.transform,
            View.Settings => settingsPanel.transform,
            View.Multiplayer => multiplayerPanel.transform,
            _ => null,
        };

        void ShowView(View next)
        {
            view = next;
            bool playing = view == View.Playing;

            pausePanel.SetActive(view == View.Paused);
            settingsPanel.SetActive(view == View.Settings);
            multiplayerPanel.SetActive(view == View.Multiplayer);
            pauseDim.SetActive(!playing);
            hudRoot.SetActive(playing);
            crosshair.SetActive(playing);

            if (view == View.Paused) RefreshPauseButtons();

            Time.timeScale = !Online && !playing ? 0f : 1f;

            if (playing)
            {
                runArmed = true;
                if (Stopwatch.HasStarted) Stopwatch.Resume();
            }
            SetGameplayFocus(playing);

            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(playing ? null : UIFactory.FirstSelectable(ActivePanel()));
        }

        void HandleMenuKeys()
        {
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool pause = (kb != null && ((pauseKey != Key.None && kb[pauseKey].wasPressedThisFrame) ||
                                         (altPauseKey != Key.None && kb[altPauseKey].wasPressedThisFrame))) ||
                         (pad != null && pad.startButton.wasPressedThisFrame);
            bool back = pad != null && pad.buttonEast.wasPressedThisFrame;

            switch (view)
            {
                case View.Playing:
                    if (pause) ShowView(View.Paused);
                    break;
                case View.Paused:
                    if (pause || back) ShowView(View.Playing);
                    break;
                case View.Settings:
                    if (pause || back) ShowView(settingsReturnView);
                    break;
                case View.Multiplayer:
                    if (pause || back) ShowView(View.Paused);
                    break;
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
            pauseMultiplayerButton.SetActive(!online && HasMultiplayer);
            pauseOnlineNote.SetActive(online);
            pauseLeaveButton.SetActive(online || HasMenuScene);
            pauseLeaveLabel.text = online ? "DISCONNECT" : "MAIN MENU";
        }

        void StartSession(LaunchMode mode)
        {
            bool asHost = mode == LaunchMode.Host, serverOnly = mode == LaunchMode.Server;
            NetworkManager nm = EnsureNetworkManager();
            if (nm == null)
            {
                FailSession("Multiplayer isn't set up. Run Tools > Multiplayer > Build Network Prefabs, " +
                            "then assign NetworkManagerRig on the GameUI component.");
                return;
            }

            string address = GameSettings.Address;
            ushort port = GameSettings.Port;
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

            CaptureSceneCamera();
            SetOfflinePlayersActive(false);
            player = null;

            ResetRun();
            ShowView(View.Playing);

            bool started = asHost ? nm.StartHost() : serverOnly ? nm.StartServer() : nm.StartClient();
            if (!started)
            {
                FailSession("Failed to start network session. Is the port already in use?");
                return;
            }

            if (asHost) ShowToast($"HOSTING ON PORT {port}", UIFactory.Accent);
            else if (serverOnly) ShowToast($"SERVER RUNNING ON PORT {port}", UIFactory.Accent);
            else ShowToast($"CONNECTING TO {address}:{port}", UIFactory.TextColor);
        }

        void FailSession(string message)
        {
            if (MenuLaunch.CameFromMenu && HasMenuScene)
            {
                ReturnToMenuScene(message);
                return;
            }
            RestoreOfflineMode();
            ShowView(View.Multiplayer);
            multiplayer.SetStatus(message, true);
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

        void OnOpenSettings()
        {
            settingsReturnView = view;
            ShowView(View.Settings);
        }

        void OnOpenMultiplayer()
        {
            multiplayer.SetStatus("", false);
            ShowView(View.Multiplayer);
        }

        void OnLeave()
        {
            bool wasOnline = Online;
            if (HasMenuScene)
            {
                wasConnected = false;
                if (wasOnline) NetworkManager.Singleton.Shutdown();
                ReturnToMenuScene(wasOnline ? "Left the session." : null);
                return;
            }

            if (wasOnline)
            {
                NetworkManager.Singleton.Shutdown();
                OnDisconnected("Left the session.");
            }
        }

        void OnRestart()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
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
            ResetRun();
            ShowView(View.Paused);
            ShowToast(reason.ToUpperInvariant(), UIFactory.TextColor);
        }

        void ResetRun()
        {
            runArmed = false;
            Stopwatch.ResetTimer();
            reachedCheckpoints.Clear();
            if (raceCourse != null) raceCourse.ResetProgress();
            totalCheckpoints = CountCheckpoints();
        }

        void CollectOfflinePlayers()
        {
            offlinePlayers.Clear();
            foreach (var pm in FindObjectsByType<PlayerMovement>(FindObjectsInactive.Exclude))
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
            ApplySettings();
            SetGameplayFocus(view == View.Playing);

            if (!player.TryGetComponent(out NetworkPlayer _))
            {
                if (!player.TryGetComponent(out PlayerTint tint)) tint = player.gameObject.AddComponent<PlayerTint>();
                tint.SetColors(GameSettings.ColorAt(GameSettings.PlayerColorIndex),
                               GameSettings.ColorAt(GameSettings.PlayerColor2Index));
            }
        }

        void ApplySettings()
        {
            AudioListener.volume = GameSettings.Volume;
            if (player == null) return;
            if (player.TryGetComponent(out PlayerLook look))
            {
                look.MouseSensitivity = GameSettings.Sensitivity;
                look.InvertY = GameSettings.InvertY;
            }
            if (player.TryGetComponent(out PlayerSpeedFov speedFov)) speedFov.HorizontalFov = GameSettings.Fov;
        }

        void UpdateHud()
        {
            var nm = NetworkManager.Singleton;
            bool online = nm != null && nm.IsListening;
            RaceManager race = ActiveRace;

            if (race != null)
            {
                timerText.text = RunStopwatch.Format(race.Elapsed);
                timerText.color = race.LocalFinished ? UIFactory.Gold : UIFactory.TextColor;
                string name = race.Track.trackName.ToUpperInvariant();
                progressText.text = race.Phase == RacePhase.Racing
                    ? $"{name}   ·   {race.NextCheckpoint}/{race.CheckpointCount}"
                    : name;
                progressText.gameObject.SetActive(true);
            }
            else
            {
                var sw = Stopwatch;
                if (runArmed && view == View.Playing && player != null && !sw.HasStarted) sw.StartTimer();
                timerText.text = RunStopwatch.Format(sw.Elapsed);
                timerText.color = sw.IsFinished ? UIFactory.Gold : UIFactory.TextColor;
                progressText.gameObject.SetActive(totalCheckpoints > 0);
                if (totalCheckpoints > 0) progressText.text = $"CHECKPOINTS   {reachedCheckpoints.Count}/{totalCheckpoints}";
            }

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

            if (online)
            {
                networkText.gameObject.SetActive(true);
                int count = nm.ConnectedClientsIds.Count;
                ushort port = GameSettings.Port;
                networkText.text = nm.IsServer
                    ? $"{(nm.IsHost ? "HOST" : "SERVER")}  ·  PORT {port}  ·  {count} PLAYER{(count == 1 ? "" : "S")}"
                    : nm.IsConnectedClient ? $"CONNECTED  ·  {GameSettings.Address}:{port}" : $"CONNECTING  ·  {GameSettings.Address}:{port}";
            }
            else networkText.gameObject.SetActive(false);

            string pauseLabel = KeyLabel(pauseKey);
            hintText.text = race == null ? $"{pauseLabel}  PAUSE"
                : race.CanChooseTrack ? $"R  LAST CHECKPOINT      T  CHOOSE TRACK      {pauseLabel}  PAUSE"
                : $"R  LAST CHECKPOINT      {pauseLabel}  PAUSE";

            UpdateRace(online, race);
        }

        void UpdateRace(bool online, RaceManager race)
        {
            var local = NetworkPlayer.LocalPlayer;

            if (online && local != null && Time.unscaledTime >= nextRacePublish)
            {
                nextRacePublish = Time.unscaledTime + 0.2f;
                if (race != null)
                    local.PublishRaceProgress(race.NextCheckpoint - 1, Mathf.Max(0f, race.DistanceToNext),
                        race.LocalFinished ? race.Elapsed : -1f);
                else if (raceCourse != null)
                    local.PublishRaceProgress(raceCourse.ReachedIndex,
                        raceCourse.DistanceToNext(local.transform.position),
                        raceCourse.Finished ? raceCourse.FinishTime : -1f);
            }

            bool racing = race == null || race.Phase == RacePhase.Racing || race.Phase == RacePhase.Finished;
            var standings = online && racing ? RaceStandings.Compute() : null;
            bool show = standings != null && standings.Count >= 2;
            placeRoot.SetActive(show);
            standingsText.gameObject.SetActive(show);
            if (!show) return;

            int place = 0;
            var sb = new System.Text.StringBuilder();
            int total = race != null ? race.CheckpointCount : raceCourse != null ? raceCourse.CheckpointCount : 0;
            for (int i = 0; i < standings.Count && i < 8; i++)
            {
                var p = standings[i];
                bool me = p == local;
                if (me) place = i + 1;
                string progress = p.RaceFinished ? RunStopwatch.Format(p.RaceFinishTime)
                    : $"{Mathf.Max(0, p.RaceCheckpoint + 1)}/{total}";
                string line = $"{i + 1}   {p.DisplayName}{(me ? "  (YOU)" : "")}    {progress}";
                sb.AppendLine(me ? $"<color=#FF781F>{line}</color>" : line);
            }
            if (place == 0 && local != null) place = RaceStandings.PlaceOf(local);

            standingsText.text = sb.ToString();
            placeText.text = place > 0 ? RaceStandings.Ordinal(place) : "--";
            placeText.color = place == 1 ? UIFactory.Gold : UIFactory.TextColor;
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
            ShowToast(message, UIFactory.Gold);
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
            if (string.IsNullOrEmpty(message)) return;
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

        static int CountCheckpoints() =>
            FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude).Length;

        static void DisableLegacySessionUI()
        {
            foreach (var legacy in FindObjectsByType<MultiplayerSessionUI>(FindObjectsInactive.Include))
                legacy.enabled = false;
        }

        void BuildCanvas()
        {
            root = UIFactory.CreateCanvas("GameUI_Canvas", transform, 100);

            BuildHud();
            BuildCrosshair();
            pauseDim = UIFactory.MakeImage(root, "PauseDim", new Color(0.03f, 0.02f, 0.02f, 0.75f), raycast: true).gameObject;
            pauseDim.GetComponent<RectTransform>().Stretch();
            BuildPauseMenu();
            BuildSettings();
            BuildMultiplayer();
            BuildFade();
        }

        void BuildHud()
        {
            hudRoot = UIFactory.Create("HUD", root).Stretch().gameObject;
            var hud = hudRoot.transform;

            PlayerNameplates.Create(hud);
            RaceHudView.Create(hud, () => view == View.Playing, ShowToast);

            var speedBox = UIFactory.Create("Speed", hud).Place(Vector2.zero, Vector2.zero, new Vector2(56f, 52f), new Vector2(360f, 140f));
            stateText = UIFactory.MakeText(speedBox, "IDLE", UIFactory.SizeHeading, UIFactory.Accent, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed();
            stateText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(360f, 34f));
            speedText = UIFactory.MakeText(speedBox, "0.0", 84, UIFactory.TextColor, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed(3f);
            speedText.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0f, 12f), new Vector2(170f, 92f));
            UIFactory.MakeText(speedBox, "M/S", UIFactory.SizeBody, UIFactory.FaintText, TextAnchor.LowerLeft, FontStyle.Bold).Shadowed()
                .rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(150f, 26f), new Vector2(80f, 30f));
            var barBg = UIFactory.MakeImage(speedBox, "SpeedBar", new Color(0f, 0f, 0f, 0.35f)).rectTransform;
            barBg.Place(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(300f, 6f));
            speedFill = UIFactory.MakeImage(barBg, "Fill", UIFactory.Accent).rectTransform;
            speedFill.anchorMin = Vector2.zero;
            speedFill.anchorMax = new Vector2(0f, 1f);
            speedFill.offsetMin = speedFill.offsetMax = Vector2.zero;

            var info = UIFactory.Create("Info", hud).Place(Vector2.one, Vector2.one, new Vector2(-56f, -40f), new Vector2(640f, 160f));
            UIFactory.VerticalLayout(info.gameObject, 2f, null, TextAnchor.UpperRight);
            timerText = UIFactory.MakeText(info, "00:00.00", 60, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold).Shadowed(3f);
            timerText.Height(64f);
            progressText = UIFactory.MakeText(info, "", UIFactory.SizeHeading, UIFactory.Accent, TextAnchor.UpperRight, FontStyle.Bold).Shadowed();
            progressText.Height(34f);
            networkText = UIFactory.MakeText(info, "", UIFactory.SizeLabel, UIFactory.TextColor, TextAnchor.UpperRight, FontStyle.Bold).Shadowed();
            networkText.Height(26f);

            hintText = UIFactory.MakeText(hud, "", UIFactory.SizeSmall, UIFactory.FaintText, TextAnchor.LowerCenter, FontStyle.Bold).Shadowed(1.5f);
            hintText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(1000f, 24f));

            var placeRt = UIFactory.Create("Placement", hud).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -30f), new Vector2(360f, 100f));
            placeRoot = placeRt.gameObject;
            placeText = UIFactory.MakeText(placeRt, "1ST", 92, UIFactory.TextColor, TextAnchor.UpperLeft, FontStyle.Bold).Shadowed(3f);
            placeText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(200f, 100f));
            placeOfText = UIFactory.MakeText(placeRt, "/ 2", UIFactory.SizeHeading, UIFactory.FaintText, TextAnchor.UpperLeft, FontStyle.Bold).Shadowed();
            placeOfText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -18f), new Vector2(120f, 40f));
            placeRoot.SetActive(false);

            standingsText = UIFactory.MakeText(hud, "", UIFactory.SizeBody, UIFactory.TextColor, TextAnchor.UpperLeft, FontStyle.Bold).Shadowed();
            standingsText.supportRichText = true;
            standingsText.lineSpacing = 1.1f;
            standingsText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -136f), new Vector2(520f, 260f));
            standingsText.gameObject.SetActive(false);

            var toastRt = UIFactory.Create("Toast", hud).Place(new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 64f));
            toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;
            toastText = UIFactory.MakeText(toastRt, "", 46, UIFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold).Shadowed(2.5f);
            toastText.rectTransform.Stretch();
        }

        void BuildCrosshair()
        {
            crosshair = UIFactory.Create("Crosshair", root).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f)).gameObject;
            UIFactory.MakeImage(crosshair.transform, "Outline", new Color(0f, 0f, 0f, 0.5f)).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
            UIFactory.MakeImage(crosshair.transform, "Dot", Color.white).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
        }

        RectTransform CenteredPanel(string name, float width, string title, string subtitle = null)
        {
            var rt = UIFactory.MakePanel(root, name, width, title, subtitle);
            rt.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            return rt;
        }

        void BuildPauseMenu()
        {
            var panel = CenteredPanel("PauseMenu", 480f, "Paused");
            pausePanel = panel.gameObject;
            pauseOnlineNote = UIFactory.MakeText(panel, "The match keeps running while you're paused.", UIFactory.SizeBody, UIFactory.MutedText)
                .Wrapped().gameObject;

            UIFactory.MakeButton(panel, "Resume", () => ShowView(View.Playing), primary: true, height: 62f);
            pauseRestartButton = UIFactory.MakeButton(panel, "Restart", OnRestart).gameObject;
            pauseMultiplayerButton = UIFactory.MakeButton(panel, "Host / Join", OnOpenMultiplayer).gameObject;
            UIFactory.MakeButton(panel, "Settings", OnOpenSettings);
            var leave = UIFactory.MakeButton(panel, "Main Menu", OnLeave);
            pauseLeaveButton = leave.gameObject;
            pauseLeaveLabel = leave.GetComponentInChildren<Text>();
            UIFactory.MakeButton(panel, "Quit Game", OnQuit);
            pausePanel.SetActive(false);
        }

        void BuildSettings()
        {
            var panel = CenteredPanel("Settings", 640f, "Settings");
            settingsPanel = panel.gameObject;
            SettingsView.Create(panel, ApplySettings);
            UIFactory.Spacer(panel, 4f);
            UIFactory.MakeButton(panel, "Back", () => ShowView(settingsReturnView), primary: true, height: 56f);
            settingsPanel.SetActive(false);
        }

        void BuildMultiplayer()
        {
            var panel = CenteredPanel("Multiplayer", 620f, "Host / Join", "Host a race, pick a game on your network, or join by IP.");
            multiplayerPanel = panel.gameObject;
            multiplayer = MultiplayerView.Create(panel, StartSession);
            UIFactory.MakeButton(panel, "Back", () => ShowView(View.Paused), height: 52f);
            multiplayerPanel.SetActive(false);
        }

        void BuildFade()
        {
            fadeImage = UIFactory.MakeImage(root, "RespawnFade", new Color(0f, 0f, 0f, 0f));
            fadeImage.rectTransform.Stretch();
            fadeImage.enabled = false;
        }

        static string KeyLabel(Key key) => key == Key.Escape ? "ESC" : key.ToString().ToUpperInvariant();
    }
}
