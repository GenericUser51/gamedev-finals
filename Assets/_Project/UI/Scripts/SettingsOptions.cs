using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Display, graphics and control options (display mode, resolution, quality, VSync, frame cap, invert Y, FPS
    /// counter) as "&lt; value &gt;" rows. Shared by the main menu's Settings panel and the in-game Settings. Every change
    /// is saved and applied straight away; <c>onChanged</c> lets the owner re-apply player settings (invert Y).
    /// </summary>
    public class SettingsOptions : MonoBehaviour
    {
        const float RowHeight = 40f;

        class Row
        {
            public Func<string> value;
            public Func<bool> enabled;
            public Text valueText, labelText;
        }

        readonly List<Row> rows = new List<Row>();
        Action onChanged;

        public static SettingsOptions Create(Transform parent, Action onChanged = null)
        {
            var rt = UIFactory.Create("SettingsOptions", parent);
            UIFactory.VerticalLayout(rt.gameObject, 4f);
            var options = rt.gameObject.AddComponent<SettingsOptions>();
            options.onChanged = onChanged;
            options.Build(rt);
            options.Refresh();
            return options;
        }

        void OnEnable() => Refresh();

        void Build(RectTransform root)
        {
            AddRow(root, "DISPLAY MODE", () => GameSettings.DisplayModes[GameSettings.DisplayModeIndex].name,
                d => GameSettings.DisplayModeIndex = Wrap(GameSettings.DisplayModeIndex + d, GameSettings.DisplayModes.Length),
                () => !Application.isEditor);
            AddRow(root, "RESOLUTION", () => { Vector2Int r = GameSettings.Resolutions[GameSettings.ResolutionIndex]; return $"{r.x} × {r.y}"; },
                d => GameSettings.ResolutionIndex = Wrap(GameSettings.ResolutionIndex + d, GameSettings.Resolutions.Length),
                () => !Application.isEditor);
            AddRow(root, "GRAPHICS QUALITY", () => QualityName(GameSettings.QualityLevel),
                d => GameSettings.QualityLevel = Wrap(GameSettings.QualityLevel + d, QualitySettings.names.Length));
            AddRow(root, "VSYNC", () => GameSettings.VSync ? "ON" : "OFF", d => GameSettings.VSync = !GameSettings.VSync);
            AddRow(root, "FRAME RATE LIMIT", () => GameSettings.VSync ? "VSYNC" : Cap(GameSettings.FpsLimits[GameSettings.FpsLimitIndex]),
                d => GameSettings.FpsLimitIndex = Wrap(GameSettings.FpsLimitIndex + d, GameSettings.FpsLimits.Length),
                () => !GameSettings.VSync);
            AddRow(root, "INVERT MOUSE Y", () => GameSettings.InvertY ? "ON" : "OFF", d => GameSettings.InvertY = !GameSettings.InvertY);
            AddRow(root, "SHOW FPS", () => GameSettings.ShowFps ? "ON" : "OFF", d => GameSettings.ShowFps = !GameSettings.ShowFps);
        }

        /// <summary>The project's quality levels are named after platforms; show them as plain levels.</summary>
        static string QualityName(int level)
        {
            string n = QualitySettings.names[level];
            if (n == "Mobile") return "LOW";
            if (n == "PC") return "HIGH";
            return n.ToUpperInvariant();
        }

        static string Cap(int fps) => fps == 0 ? "UNLIMITED" : fps + " FPS";
        static int Wrap(int i, int n) => n <= 0 ? 0 : ((i % n) + n) % n;

        void AddRow(RectTransform root, string label, Func<string> value, Action<int> step, Func<bool> enabled = null)
        {
            var row = new Row { value = value, enabled = enabled ?? (() => true) };
            var rt = UIFactory.Create("Option_" + label, root);
            UIFactory.HorizontalLayout(rt.gameObject, 6f);
            rt.Height(RowHeight);

            row.labelText = UIFactory.MakeText(rt, label, 17, UIFactory.MutedText, TextAnchor.MiddleLeft, FontStyle.Bold);
            row.labelText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            void Change(int d)
            {
                if (!row.enabled()) return;
                Showrunner.Player.GameAudio.UiToggle();
                step(d);
                GameSettings.Save();
                Refresh();
                onChanged?.Invoke();
            }

            Arrow(rt, "<", () => Change(-1));
            var valueBg = UIFactory.MakeImage(rt, "Value", UIFactory.FieldColor, raycast: true);
            valueBg.gameObject.AddComponent<LayoutElement>().preferredWidth = 180f;
            valueBg.gameObject.AddComponent<Button>().onClick.AddListener(() => Change(1));
            row.valueText = UIFactory.MakeText(valueBg.transform, "", 17, UIFactory.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            row.valueText.rectTransform.Stretch();
            Arrow(rt, ">", () => Change(1));
            rows.Add(row);
        }

        static void Arrow(RectTransform parent, string glyph, UnityEngine.Events.UnityAction onClick)
        {
            var bg = UIFactory.MakeImage(parent, "Arrow" + glyph, UIFactory.ButtonColor, raycast: true);
            bg.gameObject.AddComponent<LayoutElement>().preferredWidth = 40f;
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.6f, 1.6f, 1.6f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.colorMultiplier = 2f;
            b.colors = colors;
            b.onClick.AddListener(onClick);
            var t = UIFactory.MakeText(bg.transform, glyph, 20, UIFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.rectTransform.Stretch();
        }

        /// <summary>Re-reads every value (call after resetting to defaults).</summary>
        public void Refresh()
        {
            foreach (Row r in rows)
            {
                bool on = r.enabled();
                r.valueText.text = r.value();
                r.valueText.color = on ? UIFactory.TextColor : UIFactory.MutedText;
                r.labelText.color = on ? UIFactory.MutedText : new Color(UIFactory.MutedText.r, UIFactory.MutedText.g, UIFactory.MutedText.b, 0.5f);
            }
        }
    }
}
