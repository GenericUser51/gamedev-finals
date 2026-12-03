using UnityEngine;

namespace Showrunner.UI
{
    /// <summary>Player settings shared by the main menu scene and the in-game UI (stored in PlayerPrefs).</summary>
    public static class GameSettings
    {
        public const string PrefSensitivity = "Showrunner.UI.Sensitivity";
        public const string PrefFov = "Showrunner.UI.Fov";
        public const string PrefVolume = "Showrunner.UI.Volume";
        public const string PrefAddress = "Showrunner.UI.Address";
        public const string PrefPort = "Showrunner.UI.Port";
        public const string PrefPlayerName = "Showrunner.UI.PlayerName";

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(PrefPlayerName, "");
            set => PlayerPrefs.SetString(PrefPlayerName, value ?? "");
        }

        public const string PrefPlayerColor = "Showrunner.UI.PlayerColor";

        /// <summary>Body colours offered in the main menu. Index 0 keeps the model's own colours.</summary>
        public static readonly (string name, Color color)[] PlayerColors =
        {
            ("ORIGINAL", Color.white),
            ("ORANGE", new Color(1f, 0.50f, 0.10f)),
            ("RED", new Color(0.95f, 0.18f, 0.16f)),
            ("PINK", new Color(1f, 0.38f, 0.72f)),
            ("PURPLE", new Color(0.58f, 0.36f, 1f)),
            ("BLUE", new Color(0.20f, 0.45f, 1f)),
            ("CYAN", new Color(0.15f, 0.85f, 0.95f)),
            ("GREEN", new Color(0.30f, 0.90f, 0.30f)),
            ("YELLOW", new Color(1f, 0.86f, 0.18f)),
            ("WHITE", new Color(0.97f, 0.97f, 0.97f)),
            ("BLACK", new Color(0.16f, 0.16f, 0.18f)),
        };

        public static int PlayerColorIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefPlayerColor, 0), 0, PlayerColors.Length - 1);
            set => PlayerPrefs.SetInt(PrefPlayerColor, Mathf.Clamp(value, 0, PlayerColors.Length - 1));
        }

        /// <summary>The chosen body colour for networking (alpha 0 = keep the model's own colours).</summary>
        public static Color32 PlayerColor32
        {
            get
            {
                int i = PlayerColorIndex;
                if (i == 0) return new Color32(0, 0, 0, 0);
                Color32 c = PlayerColors[i].color;
                c.a = 255;
                return c;
            }
        }

        public const string PrefPlayerColor2 = "Showrunner.UI.PlayerColor2";

        /// <summary>The robot's own colours, shown on the ORIGINAL swatches.</summary>
        public static readonly Color OriginalBody = new Color32(0xE6, 0xE2, 0xDA, 0xFF);
        public static readonly Color OriginalAccent = new Color32(0xF2, 0x6A, 0x1B, 0xFF);

        /// <summary>Secondary colour (the robot's light-blue accents and lights), from the same list. 0 = original.</summary>
        public static int PlayerColor2Index
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefPlayerColor2, 0), 0, PlayerColors.Length - 1);
            set => PlayerPrefs.SetInt(PrefPlayerColor2, Mathf.Clamp(value, 0, PlayerColors.Length - 1));
        }

        /// <summary>A colour index as an optional colour (null = keep the model's own).</summary>
        public static Color? ColorAt(int index) => index <= 0 ? (Color?)null : PlayerColors[index].color;

        /// <summary>The chosen secondary colour for networking (alpha 0 = keep the model's own).</summary>
        public static Color32 PlayerColor2_32
        {
            get
            {
                int i = PlayerColor2Index;
                if (i == 0) return new Color32(0, 0, 0, 0);
                Color32 c = PlayerColors[i].color;
                c.a = 255;
                return c;
            }
        }

        public const float DefaultSensitivity = 1f;
        public const float DefaultFov = 95f;
        public const float DefaultVolume = 1f;

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat(PrefSensitivity, DefaultSensitivity);
            set => PlayerPrefs.SetFloat(PrefSensitivity, Mathf.Max(0.01f, value));
        }

        public static float Fov
        {
            get => PlayerPrefs.GetFloat(PrefFov, DefaultFov);
            set => PlayerPrefs.SetFloat(PrefFov, Mathf.Clamp(value, 60f, 120f));
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(PrefVolume, DefaultVolume);
            set
            {
                PlayerPrefs.SetFloat(PrefVolume, Mathf.Clamp01(value));
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        public static string Address
        {
            get => PlayerPrefs.GetString(PrefAddress, "127.0.0.1");
            set => PlayerPrefs.SetString(PrefAddress, value);
        }

        public static ushort Port
        {
            get => (ushort)Mathf.Clamp(PlayerPrefs.GetInt(PrefPort, 7777), 1, ushort.MaxValue);
            set => PlayerPrefs.SetInt(PrefPort, value);
        }

        public static void Save() => PlayerPrefs.Save();

        public static void ResetToDefaults()
        {
            Sensitivity = DefaultSensitivity;
            Fov = DefaultFov;
            Volume = DefaultVolume;
            InvertY = false;
            ShowFps = false;
            VSync = true;
            FpsLimitIndex = DefaultFpsLimitIndex;
            QualityLevel = DefaultQuality;
            DisplayModeIndex = 0;
            PlayerPrefs.DeleteKey(PrefResolution);
            ApplyDisplay();
            ApplyGraphics();
            Save();
        }

        // ------------------------------------------------------------------ display, graphics and controls

        public const string PrefInvertY = "Showrunner.UI.InvertY";
        public const string PrefShowFps = "Showrunner.UI.ShowFps";
        public const string PrefVSync = "Showrunner.UI.VSync";
        public const string PrefFpsLimit = "Showrunner.UI.FpsLimit";
        public const string PrefQuality = "Showrunner.UI.Quality";
        public const string PrefDisplayMode = "Showrunner.UI.DisplayMode";
        public const string PrefResolution = "Showrunner.UI.Resolution";

        public static readonly (string name, FullScreenMode mode)[] DisplayModes =
        {
            ("BORDERLESS", FullScreenMode.FullScreenWindow),
            ("WINDOWED", FullScreenMode.Windowed),
            ("FULLSCREEN", FullScreenMode.ExclusiveFullScreen),
        };

        /// <summary>Frame-rate caps; 0 = unlimited. Only used while VSync is off.</summary>
        public static readonly int[] FpsLimits = { 30, 60, 120, 144, 240, 0 };
        const int DefaultFpsLimitIndex = 5;
        static int DefaultQuality => QualitySettings.names.Length - 1;

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt(PrefInvertY, 0) == 1;
            set => PlayerPrefs.SetInt(PrefInvertY, value ? 1 : 0);
        }

        public static bool ShowFps
        {
            get => PlayerPrefs.GetInt(PrefShowFps, 0) == 1;
            set { PlayerPrefs.SetInt(PrefShowFps, value ? 1 : 0); FpsCounter.SetVisible(value); }
        }

        public static bool VSync
        {
            get => PlayerPrefs.GetInt(PrefVSync, 1) == 1;
            set { PlayerPrefs.SetInt(PrefVSync, value ? 1 : 0); ApplyGraphics(); }
        }

        public static int FpsLimitIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefFpsLimit, DefaultFpsLimitIndex), 0, FpsLimits.Length - 1);
            set { PlayerPrefs.SetInt(PrefFpsLimit, Mathf.Clamp(value, 0, FpsLimits.Length - 1)); ApplyGraphics(); }
        }

        public static int QualityLevel
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefQuality, DefaultQuality), 0, QualitySettings.names.Length - 1);
            set { PlayerPrefs.SetInt(PrefQuality, Mathf.Clamp(value, 0, QualitySettings.names.Length - 1)); ApplyGraphics(); }
        }

        public static int DisplayModeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(PrefDisplayMode, 0), 0, DisplayModes.Length - 1);
            set { PlayerPrefs.SetInt(PrefDisplayMode, Mathf.Clamp(value, 0, DisplayModes.Length - 1)); ApplyDisplay(); }
        }

        /// <summary>The monitor's resolutions, largest last, without refresh-rate duplicates.</summary>
        public static Vector2Int[] Resolutions
        {
            get
            {
                var list = new System.Collections.Generic.List<Vector2Int>();
                foreach (Resolution r in Screen.resolutions)
                {
                    var v = new Vector2Int(r.width, r.height);
                    if (!list.Contains(v)) list.Add(v);
                }
                if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
                list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
                return list.ToArray();
            }
        }

        /// <summary>Index into <see cref="Resolutions"/>; defaults to the largest (the desktop's).</summary>
        public static int ResolutionIndex
        {
            get
            {
                Vector2Int[] all = Resolutions;
                string saved = PlayerPrefs.GetString(PrefResolution, "");
                for (int i = 0; i < all.Length; i++)
                    if ($"{all[i].x}x{all[i].y}" == saved) return i;
                return all.Length - 1;
            }
            set
            {
                Vector2Int[] all = Resolutions;
                Vector2Int r = all[Mathf.Clamp(value, 0, all.Length - 1)];
                PlayerPrefs.SetString(PrefResolution, $"{r.x}x{r.y}");
                ApplyDisplay();
            }
        }

        public static void ApplyDisplay()
        {
            if (Application.isEditor) return;   // the editor's Game view sizes itself
            Vector2Int r = Resolutions[ResolutionIndex];
            Screen.SetResolution(r.x, r.y, DisplayModes[DisplayModeIndex].mode);
        }

        public static void ApplyGraphics()
        {
            if (QualitySettings.GetQualityLevel() != QualityLevel) QualitySettings.SetQualityLevel(QualityLevel, true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            int cap = FpsLimits[FpsLimitIndex];
            Application.targetFrameRate = VSync || cap == 0 ? -1 : cap;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnStart()
        {
            ApplyGraphics();
            if (PlayerPrefs.HasKey(PrefDisplayMode) || PlayerPrefs.HasKey(PrefResolution)) ApplyDisplay();
            AudioListener.volume = Volume;
            FpsCounter.SetVisible(ShowFps);
        }
    }
}
