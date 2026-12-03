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
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RaceManager = Showrunner.Race.RaceManager;
using RacePhase = Showrunner.Race.RacePhase;

namespace Showrunner.UI
{
    [DisallowMultipleComponent]
    public class GameUI : MonoBehaviour
    {
        enum View { Playing, Paused, Settings, Multiplayer }

        const string DefaultRigPath = "Assets/_Project/Multiplayer/Prefabs/NetworkManagerRig.prefab";
        const float RespawnFadeTime = 0.6f;
        const float RaceProgressInterval = 0.2f;

        [SerializeField] GameObject networkManagerRigPrefab;
        [SerializeField] string mainMenuScene = "MainMenu";
        [SerializeField] Key pauseKey = Key.Escape;
        [SerializeField] Key altPauseKey = Key.F1;

        View view = View.Playing;
        View settingsReturnView = View.Paused;
        bool wasConnected;
        bool returningToMenu;

        RectTransform root;
        GameHudView hud;
        GameObject pausePanel, settingsPanel, multiplayerPanel, pauseDim;
        GameObject pauseRestartButton, pauseMultiplayerButton, pauseLeaveButton, pauseOnlineNote;
        Text pauseLeaveLabel;
        Image fadeImage;
        float fadeAlpha;
        MultiplayerView multiplayer;

        RaceCourse raceCourse;
        float nextRacePublish;

        PlayerMovement player;
        float nextPlayerSearch;
        bool runArmed;
        readonly HashSet<Checkpoint> reachedCheckpoints = new HashSet<Checkpoint>();
        int totalCheckpoints;

        readonly List<GameObject> offlinePlayers = new List<GameObject>();
        CinemachineVirtualCameraBase sceneVcam;
        Transform sceneVcamFollow;

        static RunStopwatch Stopwatch => RunStopwatch.Current;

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

        bool HasMenuScene => SceneLoader.Exists(mainMenuScene) && SceneManager.GetActiveScene().name != mainMenuScene;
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
            if (playable) new GameObject("GameUI (auto)").AddComponent<GameUI>();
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
            UIFactory.EnsureEventSystem();
            AudioListener.volume = GameSettings.Volume;
            CollectOfflinePlayers();
            totalCheckpoints = CountCheckpoints();

            BuildCanvas();

            raceCourse = RaceCourse.Current;
            raceCourse.LocalFinished += OnLocalFinished;

            LaunchMode launch = MenuLaunch.Consume();
            bool networkLaunch = launch == LaunchMode.Host || launch == LaunchMode.Client || launch == LaunchMode.Server;

            if (!Online && networkLaunch)
            {
                StartSession(launch);
                return;
            }
            if (Online) SetOfflinePlayersActive(false);
            ResetRun();
            ShowView(View.Playing);
        }

        void Update()
        {
            bool connected = Online;
            if (wasConnected && !connected) OnDisconnected("Disconnected from session.");
            wasConnected = connected;

            HandleMenuKeys();
            ResolvePlayer();
            UpdateRun();
            UpdateHud();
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
            hud.gameObject.SetActive(playing);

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
            bool pause = (kb != null && (KeyPressed(kb, pauseKey) || KeyPressed(kb, altPauseKey)))
                         || (pad != null && pad.startButton.wasPressedThisFrame);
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

        static bool KeyPressed(Keyboard kb, Key key) => key != Key.None && kb[key].wasPressedThisFrame;

        void SetGameplayFocus(bool active)
        {
            NetworkPlayer.IsMenuOpen = !active;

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

            if (nm.TryGetComponent(out UnityTransport transport))
                transport.SetConnectionData(asHost || serverOnly ? "0.0.0.0" : address, port);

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

            if (asHost) hud.ShowToast($"HOSTING ON PORT {port}", UIFactory.Accent);
            else if (serverOnly) hud.ShowToast($"SERVER RUNNING ON PORT {port}", UIFactory.Accent);
            else hud.ShowToast($"CONNECTING TO {address}:{port}", UIFactory.TextColor);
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
            return rig.GetComponent<NetworkManager>();
        }

        void ReturnToMenuScene(string message)
        {
            if (returningToMenu) return;
            returningToMenu = true;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            MenuLaunch.ReturnMessage = message;
            if (SceneLoader.LoadAsync(mainMenuScene) != null) return;

            returningToMenu = false;
            ShowView(View.Paused);
            hud.ShowToast(message, UIFactory.TextColor);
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
            hud.ShowToast(reason.ToUpperInvariant(), UIFactory.TextColor);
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
            if (sceneVcam == null || sceneVcamFollow == null) return;
            sceneVcam.Follow = sceneVcamFollow;
            sceneVcam.OnTargetObjectWarped(sceneVcamFollow, sceneVcamFollow.position - sceneVcam.transform.position);
        }

        void OnCheckpointReached(Checkpoint cp)
        {
            if (cp == null || !reachedCheckpoints.Add(cp)) return;
            totalCheckpoints = Mathf.Max(totalCheckpoints, CountCheckpoints());
            hud.ShowToast($"CHECKPOINT  {reachedCheckpoints.Count}/{totalCheckpoints}", UIFactory.Accent);
        }

        void OnRespawned()
        {
            fadeAlpha = 1f;
            hud.ShowToast("RESPAWNED", UIFactory.TextColor);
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
            hud.ShowToast(message, UIFactory.Gold);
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

            if (player.TryGetComponent(out NetworkPlayer _)) return;
            if (!player.TryGetComponent(out PlayerTint tint)) tint = player.gameObject.AddComponent<PlayerTint>();
            tint.SetColors(GameSettings.ColorAt(GameSettings.PlayerColorIndex),
                           GameSettings.ColorAt(GameSettings.PlayerColor2Index));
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

        void UpdateRun()
        {
            if (ActiveRace == null && runArmed && view == View.Playing && player != null && !Stopwatch.HasStarted)
                Stopwatch.StartTimer();
            PublishRaceProgress();
        }

        void PublishRaceProgress()
        {
            var local = NetworkPlayer.LocalPlayer;
            if (!Online || local == null || Time.unscaledTime < nextRacePublish) return;
            nextRacePublish = Time.unscaledTime + RaceProgressInterval;

            RaceManager race = ActiveRace;
            if (race != null)
                local.PublishRaceProgress(race.NextCheckpoint - 1, Mathf.Max(0f, race.DistanceToNext),
                    race.LocalFinished ? race.Elapsed : -1f);
            else if (raceCourse != null)
                local.PublishRaceProgress(raceCourse.ReachedIndex, raceCourse.DistanceToNext(local.transform.position),
                    raceCourse.Finished ? raceCourse.FinishTime : -1f);
        }

        void UpdateHud()
        {
            NetworkManager nm = NetworkManager.Singleton;
            RaceManager race = ActiveRace;

            if (race != null) hud.ShowRaceTimer(race);
            else hud.ShowRunTimer(Stopwatch, reachedCheckpoints.Count, totalCheckpoints);
            hud.ShowPlayer(player, nm);
            hud.ShowNetwork(nm);
            hud.ShowHints(race, KeyLabel(pauseKey));

            bool racing = race == null || race.Phase == RacePhase.Racing || race.Phase == RacePhase.Finished;
            int checkpointCount = race != null ? race.CheckpointCount : raceCourse != null ? raceCourse.CheckpointCount : 0;
            hud.ShowStandings(Online && racing ? RaceStandings.Compute() : null, checkpointCount);
        }

        void UpdateFade()
        {
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, Time.unscaledDeltaTime / RespawnFadeTime);
            fadeImage.color = new Color(0f, 0f, 0f, fadeAlpha * fadeAlpha);
            fadeImage.enabled = fadeAlpha > 0.001f;
        }

        static int CountCheckpoints() => FindObjectsByType<Checkpoint>(FindObjectsInactive.Exclude).Length;

        static string KeyLabel(Key key) => key == Key.Escape ? "ESC" : key.ToString().ToUpperInvariant();

        void BuildCanvas()
        {
            root = UIFactory.CreateCanvas("GameUI_Canvas", transform, 100);
            hud = GameHudView.Create(root, () => view == View.Playing);
            pauseDim = UIFactory.MakeImage(root, "PauseDim", new Color(0.03f, 0.02f, 0.02f, 0.75f), raycast: true).gameObject;
            pauseDim.GetComponent<RectTransform>().Stretch();
            BuildPauseMenu();
            BuildSettings();
            BuildMultiplayer();
            BuildFade();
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
    }
}
