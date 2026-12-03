using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class SettingsView : MonoBehaviour
    {
        class Option
        {
            public Func<string> value;
            public Func<bool> enabled;
            public Text valueText, labelText;
            public OptionSelector selector;
        }

        readonly List<Option> options = new List<Option>();
        Slider sensSlider, fovSlider, volSlider;
        Text sensValue, fovValue, volValue;
        Action onChanged;

        public static SettingsView Create(Transform parent, Action onChanged = null)
        {
            var rt = UIFactory.Create("SettingsView", parent);
            UIFactory.VerticalLayout(rt.gameObject, 4f);
            var view = rt.gameObject.AddComponent<SettingsView>();
            view.onChanged = onChanged;
            view.Build(rt);
            view.Refresh();
            return view;
        }

        void OnEnable() => Refresh();

        void Build(RectTransform root)
        {
            UIFactory.SectionHeading(root, "Mouse & Camera");
            sensSlider = SliderRow(root, "Mouse Sensitivity", 0.05f, 3f, false,
                v => { GameSettings.Sensitivity = v; Changed(); }, out sensValue);
            AddOption(root, "Invert Mouse Y", () => GameSettings.InvertY ? "ON" : "OFF", d => GameSettings.InvertY = !GameSettings.InvertY);
            fovSlider = SliderRow(root, "Field of View", 60f, 120f, true,
                v => { GameSettings.Fov = v; Changed(); }, out fovValue);

            UIFactory.SectionHeading(root, "Audio");
            volSlider = SliderRow(root, "Master Volume", 0f, 1f, false,
                v => { GameSettings.Volume = v; Changed(); }, out volValue);

            UIFactory.SectionHeading(root, "Display");
            AddOption(root, "Display Mode", () => GameSettings.DisplayModes[GameSettings.DisplayModeIndex].name,
                d => GameSettings.DisplayModeIndex = Wrap(GameSettings.DisplayModeIndex + d, GameSettings.DisplayModes.Length),
                () => !Application.isEditor);
            AddOption(root, "Resolution", () => { Vector2Int r = GameSettings.Resolutions[GameSettings.ResolutionIndex]; return $"{r.x} × {r.y}"; },
                d => GameSettings.ResolutionIndex = Wrap(GameSettings.ResolutionIndex + d, GameSettings.Resolutions.Length),
                () => !Application.isEditor);
            AddOption(root, "Graphics Quality", () => QualityName(GameSettings.QualityLevel),
                d => GameSettings.QualityLevel = Wrap(GameSettings.QualityLevel + d, QualitySettings.names.Length));
            AddOption(root, "VSync", () => GameSettings.VSync ? "ON" : "OFF", d => GameSettings.VSync = !GameSettings.VSync);
            AddOption(root, "Frame Rate Limit", () => GameSettings.VSync ? "VSYNC" : Cap(GameSettings.FpsLimits[GameSettings.FpsLimitIndex]),
                d => GameSettings.FpsLimitIndex = Wrap(GameSettings.FpsLimitIndex + d, GameSettings.FpsLimits.Length),
                () => !GameSettings.VSync);
            AddOption(root, "Show FPS", () => GameSettings.ShowFps ? "ON" : "OFF", d => GameSettings.ShowFps = !GameSettings.ShowFps);

            UIFactory.Spacer(root, 10f);
            UIFactory.MakeButton(root, "Reset to Defaults", ResetToDefaults, height: 46f);
        }

        public void ResetToDefaults()
        {
            GameSettings.ResetToDefaults();
            Refresh();
            onChanged?.Invoke();
        }

        void Changed()
        {
            GameSettings.Save();
            Refresh();
            onChanged?.Invoke();
        }

        static string QualityName(int level)
        {
            string n = QualitySettings.names[level];
            if (n == "Mobile") return "LOW";
            if (n == "PC") return "HIGH";
            return n.ToUpperInvariant();
        }

        static string Cap(int fps) => fps == 0 ? "UNLIMITED" : fps + " FPS";
        static int Wrap(int i, int n) => n <= 0 ? 0 : ((i % n) + n) % n;

        Slider SliderRow(Transform parent, string label, float min, float max, bool whole, Action<float> onChanged, out Text valueText)
        {
            var row = UIFactory.SettingRow(parent, label, out _);
            var control = UIFactory.Create("Control", row);
            control.Width(UIFactory.ControlWidth);
            UIFactory.HorizontalLayout(control.gameObject, 12f);

            var slider = UIFactory.MakeSlider(control, min, max, min, v => onChanged(v));
            slider.wholeNumbers = whole;
            slider.Width(0f, 1f);
            valueText = UIFactory.MakeText(control, "", UIFactory.SizeBody, UIFactory.TextColor, TextAnchor.MiddleRight, FontStyle.Bold);
            valueText.Width(64f);
            return slider;
        }

        void AddOption(Transform parent, string label, Func<string> value, Action<int> step, Func<bool> enabled = null)
        {
            var option = new Option { value = value, enabled = enabled ?? (() => true) };
            var row = UIFactory.SettingRow(parent, label, out option.labelText);

            var control = UIFactory.Create("Control", row);
            control.Width(UIFactory.ControlWidth);
            UIFactory.HorizontalLayout(control.gameObject, 4f);

            void Change(int d)
            {
                if (!option.enabled()) return;
                Showrunner.Player.GameAudio.UiToggle();
                step(d);
                Changed();
            }

            Arrow(control, "<", () => Change(-1));
            var valueBg = UIFactory.MakeImage(control, "Value", Color.white, raycast: true);
            valueBg.Width(0f, 1f);
            var selector = valueBg.gameObject.AddComponent<OptionSelector>();
            selector.targetGraphic = valueBg;
            var c = selector.colors;
            c.normalColor = UIFactory.FieldColor;
            c.highlightedColor = c.selectedColor = UIFactory.ButtonHover;
            c.pressedColor = UIFactory.ButtonPressed;
            c.disabledColor = new Color(UIFactory.FieldColor.r, UIFactory.FieldColor.g, UIFactory.FieldColor.b, 0.6f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.08f;
            selector.colors = c;
            selector.onStep = Change;
            option.selector = selector;
            option.valueText = UIFactory.MakeText(valueBg.transform, "", UIFactory.SizeBody, UIFactory.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            option.valueText.rectTransform.Stretch();
            Arrow(control, ">", () => Change(1));
            options.Add(option);
        }

        static void Arrow(Transform parent, string glyph, UnityEngine.Events.UnityAction onClick)
        {
            var bg = UIFactory.MakeImage(parent, "Arrow" + glyph, Color.white, raycast: true);
            bg.Width(40f);
            var b = bg.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            UIFactory.ApplyColors(b, false);
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(onClick);
            UIFactory.MakeText(bg.transform, glyph, UIFactory.SizeBody, UIFactory.Accent, TextAnchor.MiddleCenter, FontStyle.Bold)
                .rectTransform.Stretch();
        }

        public void Refresh()
        {
            if (sensSlider == null) return;
            float s = GameSettings.Sensitivity, f = GameSettings.Fov, v = GameSettings.Volume;
            sensSlider.SetValueWithoutNotify(s);
            fovSlider.SetValueWithoutNotify(f);
            volSlider.SetValueWithoutNotify(v);
            sensValue.text = s.ToString("0.00");
            fovValue.text = Mathf.RoundToInt(f) + "°";
            volValue.text = Mathf.RoundToInt(v * 100f) + "%";

            foreach (Option o in options)
            {
                bool on = o.enabled();
                o.valueText.text = o.value();
                o.valueText.color = on ? UIFactory.TextColor : UIFactory.MutedText;
                o.labelText.color = on ? UIFactory.TextColor : UIFactory.MutedText;
                o.selector.interactable = on;
            }
        }
    }
}
