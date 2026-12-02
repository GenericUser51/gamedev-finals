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

        public const float DefaultSensitivity = 1f;
        public const float DefaultFov = 90f;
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
            Save();
        }
    }
}
