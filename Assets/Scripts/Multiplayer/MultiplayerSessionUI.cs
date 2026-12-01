using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RisingTide.Multiplayer
{
    /// <summary>
    /// Minimal Host / Join / Server session overlay for testing and building on the multiplayer foundation.
    /// Automatically shows while offline and toggles with F1 (or Escape when connected) during gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public class MultiplayerSessionUI : MonoBehaviour
    {
        public static bool IsMenuOpen { get; private set; }

        [Header("Connection Defaults")]
        [SerializeField] string address = "127.0.0.1";
        [SerializeField] ushort port = 7777;
        [SerializeField] Key toggleKey = Key.F1;

        string portInput;
        bool showMenu = true;
        string statusMessage = string.Empty;
        GUIStyle panelStyle, titleStyle, labelStyle, buttonStyle, fieldStyle;

        void Awake()
        {
            portInput = port.ToString();
            UpdateMenuState(true);
        }

        void OnDestroy()
        {
            IsMenuOpen = false;
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            bool connected = nm != null && nm.IsListening;

            if (!connected)
            {
                if (!showMenu) UpdateMenuState(true);
                return;
            }

            if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
                UpdateMenuState(!showMenu);
        }

        void UpdateMenuState(bool open)
        {
            showMenu = open;
            IsMenuOpen = open;

            if (NetworkPlayer.LocalPlayer != null)
            {
                NetworkPlayer.LocalPlayer.SetInputFocus(!open);
            }
            else if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        void OnGUI()
        {
            var nm = NetworkManager.Singleton;
            bool connected = nm != null && nm.IsListening;

            EnsureStyles();

            if (connected && !showMenu)
            {
                string role = nm.IsHost ? $"Host ({nm.ConnectedClientsIds.Count} players)" :
                              nm.IsServer ? $"Server ({nm.ConnectedClientsIds.Count} players)" :
                              "Client Connected";
                GUI.Label(new Rect(14f, 12f, 360f, 24f), $"{role}  |  [{toggleKey}] Menu", labelStyle);
                return;
            }

            const float w = 300f;
            float h = connected ? 150f : 235f;
            var boxRect = new Rect(16f, 16f, w, h);
            GUI.Box(boxRect, GUIContent.none, panelStyle);

            GUILayout.BeginArea(new Rect(boxRect.x + 14f, boxRect.y + 12f, w - 28f, h - 24f));
            GUILayout.Label("Rising Tide — Multiplayer", titleStyle);
            GUILayout.Space(6f);

            if (nm == null)
            {
                GUILayout.Label("No NetworkManager found in scene.", labelStyle);
                GUILayout.EndArea();
                return;
            }

            if (!connected)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("IP", labelStyle, GUILayout.Width(32f));
                address = GUILayout.TextField(address, fieldStyle);
                GUILayout.Label("Port", labelStyle, GUILayout.Width(34f));
                portInput = GUILayout.TextField(portInput, fieldStyle, GUILayout.Width(60f));
                GUILayout.EndHorizontal();

                GUILayout.Space(8f);

                if (GUILayout.Button("Host (Server + Local Player)", buttonStyle, GUILayout.Height(30f)))
                    StartSession(nm, asHost: true, asServerOnly: false);

                GUILayout.Space(4f);

                if (GUILayout.Button("Join as Client", buttonStyle, GUILayout.Height(30f)))
                    StartSession(nm, asHost: false, asServerOnly: false);

                GUILayout.Space(4f);

                if (GUILayout.Button("Dedicated Server", buttonStyle, GUILayout.Height(26f)))
                    StartSession(nm, asHost: false, asServerOnly: true);

                if (!string.IsNullOrEmpty(statusMessage))
                {
                    GUILayout.Space(4f);
                    GUILayout.Label(statusMessage, labelStyle);
                }
            }
            else
            {
                string role = nm.IsHost
                    ? $"Hosting on {address}:{port} ({nm.ConnectedClientsIds.Count} connected)"
                    : nm.IsServer
                        ? $"Server running ({nm.ConnectedClientsIds.Count} connected)"
                        : $"Connected to {address}:{port}";
                GUILayout.Label(role, labelStyle);
                GUILayout.Space(8f);

                if (GUILayout.Button($"Resume ({toggleKey})", buttonStyle, GUILayout.Height(28f)))
                    UpdateMenuState(false);

                GUILayout.Space(4f);

                if (GUILayout.Button("Disconnect", buttonStyle, GUILayout.Height(28f)))
                {
                    nm.Shutdown();
                    statusMessage = "Disconnected.";
                    UpdateMenuState(true);
                }
            }

            GUILayout.EndArea();
        }

        void StartSession(NetworkManager nm, bool asHost, bool asServerOnly)
        {
            if (ushort.TryParse(portInput, out ushort parsedPort)) port = parsedPort;

            var transport = nm.GetComponent<UnityTransport>();
            if (transport != null)
            {
                if (asHost || asServerOnly) transport.SetConnectionData("0.0.0.0", port);
                else transport.SetConnectionData(string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim(), port);
            }

            bool started = asHost ? nm.StartHost() : asServerOnly ? nm.StartServer() : nm.StartClient();
            if (started)
            {
                statusMessage = string.Empty;
                UpdateMenuState(false);
            }
            else
            {
                statusMessage = "Failed to start network session.";
            }
        }

        void EnsureStyles()
        {
            if (panelStyle != null) return;

            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.1f, 0.13f, 0.88f));
            bg.Apply();

            panelStyle = new GUIStyle(GUI.skin.box) { normal = { background = bg } };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.88f, 0.92f, 0.96f) } };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
            fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 12 };
        }
    }
}
