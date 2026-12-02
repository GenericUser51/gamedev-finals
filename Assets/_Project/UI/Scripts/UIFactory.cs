using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Small helpers for building uGUI hierarchies from code (no prefabs or TMP essentials required).
    /// </summary>
    public static class UIFactory
    {
        public static readonly Color Accent = new Color(1f, 0.55f, 0.12f, 1f);
        public static readonly Color AccentDim = new Color(1f, 0.55f, 0.12f, 0.35f);
        public static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.09f, 0.92f);
        public static readonly Color ButtonColor = new Color(0.13f, 0.15f, 0.18f, 1f);
        public static readonly Color FieldColor = new Color(0.03f, 0.035f, 0.045f, 1f);
        public static readonly Color TextColor = new Color(0.93f, 0.95f, 0.97f, 1f);
        public static readonly Color MutedText = new Color(0.62f, 0.66f, 0.72f, 1f);

        static Font font;

        /// <summary>Adds an EventSystem with the Input System UI module if the scene has none (project uses the new Input System only).</summary>
        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include) != null) return;
            var go = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static Font DefaultFont
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image MakeImage(Transform parent, string name, Color color, bool raycast = false)
        {
            var rt = Create(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text MakeText(Transform parent, string value, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Create("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.text = value;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static LayoutElement Height(this Component c, float height)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            return le;
        }

        public static VerticalLayoutGroup VerticalLayout(GameObject go, float spacing, RectOffset padding = null,
            TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset(0, 0, 0, 0);
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HorizontalLayout(GameObject go, float spacing)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return h;
        }

        public static Button MakeButton(Transform parent, string label, UnityAction onClick, bool primary = false, float height = 52f)
        {
            Image bg = MakeImage(parent, "Button_" + label, primary ? Accent : ButtonColor, raycast: true);
            bg.gameObject.name = "Button_" + label;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? new Color(1.15f, 1.15f, 1.15f) : new Color(1.6f, 1.6f, 1.6f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            colors.colorMultiplier = 2f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            // Accent strip on the left edge of secondary buttons.
            if (!primary)
            {
                var strip = MakeImage(bg.transform, "Strip", Accent).rectTransform;
                strip.anchorMin = new Vector2(0f, 0f);
                strip.anchorMax = new Vector2(0f, 1f);
                strip.pivot = new Vector2(0f, 0.5f);
                strip.sizeDelta = new Vector2(4f, 0f);
                strip.anchoredPosition = Vector2.zero;
            }

            Text t = MakeText(bg.transform, label.ToUpperInvariant(), 22,
                primary ? new Color(0.08f, 0.06f, 0.04f) : TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.rectTransform.Stretch();
            t.rectTransform.offsetMin = new Vector2(22f, 0f);

            button.onClick.AddListener(Showrunner.Player.GameAudio.UiClick);
            if (onClick != null) button.onClick.AddListener(onClick);
            bg.Height(height);
            return button;
        }

        public static InputField MakeInputField(Transform parent, string value, string placeholder, InputField.ContentType type)
        {
            Image bg = MakeImage(parent, "InputField", FieldColor, raycast: true);
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;

            Text text = MakeText(bg.transform, string.Empty, 20, TextColor);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.rectTransform.Stretch();
            text.rectTransform.offsetMin = new Vector2(14f, 4f);
            text.rectTransform.offsetMax = new Vector2(-14f, -4f);

            Text ph = MakeText(bg.transform, placeholder, 20, MutedText, TextAnchor.MiddleLeft, FontStyle.Italic);
            ph.rectTransform.Stretch();
            ph.rectTransform.offsetMin = new Vector2(14f, 4f);
            ph.rectTransform.offsetMax = new Vector2(-14f, -4f);

            field.textComponent = text;
            field.placeholder = ph;
            field.contentType = type;
            field.caretColor = Accent;
            field.selectionColor = AccentDim;
            field.text = value;
            bg.Height(46f);
            return field;
        }

        public static Slider MakeSlider(Transform parent, float min, float max, float value, UnityAction<float> onChanged)
        {
            var root = Create("Slider", parent);
            var slider = root.gameObject.AddComponent<Slider>();

            var track = MakeImage(root, "Background", FieldColor).rectTransform;
            track.anchorMin = new Vector2(0f, 0.38f);
            track.anchorMax = new Vector2(1f, 0.62f);
            track.offsetMin = track.offsetMax = Vector2.zero;

            var fillArea = Create("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.38f);
            fillArea.anchorMax = new Vector2(1f, 0.62f);
            fillArea.offsetMin = fillArea.offsetMax = Vector2.zero;
            var fill = MakeImage(fillArea, "Fill", Accent).rectTransform;
            fill.sizeDelta = Vector2.zero;

            var handleArea = Create("Handle Slide Area", root).Stretch();
            handleArea.offsetMin = new Vector2(9f, 0f);
            handleArea.offsetMax = new Vector2(-9f, 0f);
            Image handle = MakeImage(handleArea, "Handle", Color.white, raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(18f, 0f);

            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);

            var colors = slider.colors;
            colors.highlightedColor = Accent;
            colors.pressedColor = Accent;
            colors.selectedColor = Color.white;
            slider.colors = colors;

            root.gameObject.AddComponent<LayoutElement>().preferredHeight = 30f;
            return slider;
        }
    }
}
