using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// The UI's shared look (colours, type scale, fonts) and helpers for building uGUI hierarchies from code.
    /// Every screen is built through these so menus, HUD and race UI stay consistent.
    /// </summary>
    public static class UIFactory
    {
        public static readonly Color Accent = new Color(1f, 0.47f, 0.12f, 1f);
        public static readonly Color AccentHover = new Color(1f, 0.6f, 0.3f, 1f);
        public static readonly Color AccentPressed = new Color(0.82f, 0.36f, 0.07f, 1f);
        public static readonly Color AccentDim = new Color(1f, 0.47f, 0.12f, 0.35f);
        public static readonly Color Cyan = new Color(0.43f, 0.8f, 0.95f, 1f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.28f, 1f);
        public static readonly Color Danger = new Color(1f, 0.42f, 0.36f, 1f);

        public static readonly Color PanelColor = new Color(0.07f, 0.065f, 0.062f, 0.97f);
        public static readonly Color ButtonColor = new Color(0.16f, 0.15f, 0.142f, 1f);
        public static readonly Color ButtonHover = new Color(0.25f, 0.225f, 0.205f, 1f);
        public static readonly Color ButtonPressed = new Color(0.11f, 0.1f, 0.095f, 1f);
        public static readonly Color FieldColor = new Color(0.025f, 0.024f, 0.023f, 1f);
        public static readonly Color TrackColor = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color LineColor = new Color(1f, 1f, 1f, 0.07f);

        public static readonly Color TextColor = new Color(0.97f, 0.95f, 0.91f, 1f);
        public static readonly Color MutedText = new Color(0.68f, 0.65f, 0.6f, 1f);
        public static readonly Color FaintText = new Color(1f, 0.97f, 0.92f, 0.55f);
        public static readonly Color OnAccent = new Color(0.09f, 0.05f, 0.02f, 1f);

        public const int SizeDisplay = 132;
        public const int SizeTitle = 54;
        public const int SizeHeading = 30;
        public const int SizeButton = 26;
        public const int SizeBody = 22;
        public const int SizeLabel = 19;
        public const int SizeSmall = 17;

        public const float ButtonHeight = 54f;
        public const float RowHeight = 44f;
        public const float ControlWidth = 300f;

        public const float ReferenceHeight = 1080f;

        static Font bodyFont, displayFont;

        public static Font BodyFont => bodyFont != null ? bodyFont : bodyFont = LoadFont("UIFonts/BarlowCondensed-SemiBold");
        public static Font DisplayFont => displayFont != null ? displayFont : displayFont = LoadFont("UIFonts/BarlowCondensed-ExtraBold");

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include) != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static RectTransform CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        public static RectTransform Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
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
            bool bold = style == FontStyle.Bold || style == FontStyle.BoldAndItalic;
            t.font = bold && size >= 24 ? DisplayFont : BodyFont;
            t.text = value;
            t.fontSize = size;
            t.fontStyle = style == FontStyle.Italic || style == FontStyle.BoldAndItalic ? FontStyle.Italic : FontStyle.Normal;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static Text Wrapped(this Text t)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        public static T Shadowed<T>(this T g, float distance = 2f, float alpha = 0.6f) where T : Graphic
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, alpha);
            s.effectDistance = new Vector2(distance, -distance);
            return g;
        }

        public static LayoutElement Height(this Component c, float height)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            le.flexibleHeight = 0f;
            return le;
        }

        public static LayoutElement Width(this Component c, float width, float flexible = 0f)
        {
            if (!c.TryGetComponent(out LayoutElement le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = width;
            le.flexibleWidth = flexible;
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

        public static HorizontalLayoutGroup HorizontalLayout(GameObject go, float spacing, bool expandWidth = false)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = expandWidth;
            h.childForceExpandHeight = true;
            return h;
        }

        public static void Spacer(Transform parent, float height) => Create("Spacer", parent).Height(height);

        public static Text Label(Transform parent, string text, Color? color = null)
        {
            var t = MakeText(parent, text.ToUpperInvariant(), SizeLabel, color ?? MutedText, TextAnchor.LowerLeft, FontStyle.Bold);
            t.Height(26f);
            return t;
        }

        public static Text StatusText(Transform parent)
        {
            var t = MakeText(parent, "", SizeBody, MutedText, TextAnchor.UpperLeft).Wrapped();
            t.gameObject.AddComponent<LayoutElement>().minHeight = 30f;
            return t;
        }

        public static void SetStatus(Text t, string message, bool error)
        {
            if (t == null) return;
            t.text = message ?? "";
            t.color = error ? Danger : MutedText;
        }

        public static RectTransform MakePanel(Transform parent, string name, float width, string title, string subtitle = null)
        {
            var bg = MakeImage(parent, name, PanelColor, raycast: true);
            var rt = bg.rectTransform;
            rt.sizeDelta = new Vector2(width, 0f);
            VerticalLayout(bg.gameObject, 10f, new RectOffset(44, 44, 40, 40), TextAnchor.UpperLeft);
            bg.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var top = MakeImage(rt, "TopEdge", Accent).rectTransform;
            top.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            top.anchorMin = new Vector2(0f, 1f);
            top.anchorMax = Vector2.one;
            top.pivot = new Vector2(0.5f, 1f);
            top.sizeDelta = new Vector2(0f, 5f);
            top.anchoredPosition = Vector2.zero;

            var t = MakeText(rt, title.ToUpperInvariant(), SizeTitle, TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.Height(60f);
            if (!string.IsNullOrEmpty(subtitle))
                MakeText(rt, subtitle, SizeBody, MutedText, TextAnchor.UpperLeft).Wrapped();
            Spacer(rt, 8f);
            return rt;
        }

        public static Text SectionHeading(Transform parent, string text)
        {
            Spacer(parent, 4f);
            var t = MakeText(parent, text.ToUpperInvariant(), SizeLabel, Accent, TextAnchor.LowerLeft, FontStyle.Bold);
            t.Height(24f);
            return t;
        }

        public static Button MakeButton(Transform parent, string label, UnityAction onClick, bool primary = false, float height = ButtonHeight)
        {
            Image bg = MakeImage(parent, "Button_" + label, Color.white, raycast: true);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            ApplyColors(button, primary);

            if (!primary)
            {
                var strip = MakeImage(bg.transform, "Strip", Accent).rectTransform;
                strip.anchorMin = new Vector2(0f, 0f);
                strip.anchorMax = new Vector2(0f, 1f);
                strip.pivot = new Vector2(0f, 0.5f);
                strip.sizeDelta = new Vector2(4f, 0f);
                strip.anchoredPosition = Vector2.zero;
            }

            Text t = MakeText(bg.transform, label.ToUpperInvariant(), SizeButton,
                primary ? OnAccent : TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.rectTransform.Stretch();
            t.rectTransform.offsetMin = new Vector2(24f, 0f);
            t.rectTransform.offsetMax = new Vector2(-12f, 0f);

            button.onClick.AddListener(Showrunner.Player.GameAudio.UiClick);
            if (onClick != null) button.onClick.AddListener(onClick);
            bg.gameObject.AddComponent<MenuButtonFx>();
            bg.Height(height);
            return button;
        }

        public static void ApplyColors(Selectable s, bool primary)
        {
            var c = s.colors;
            c.normalColor = primary ? Accent : ButtonColor;
            c.highlightedColor = c.selectedColor = primary ? AccentHover : ButtonHover;
            c.pressedColor = primary ? AccentPressed : ButtonPressed;
            c.disabledColor = new Color(ButtonColor.r, ButtonColor.g, ButtonColor.b, 0.45f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.08f;
            s.colors = c;
        }

        public static InputField MakeInputField(Transform parent, string value, string placeholder, InputField.ContentType type)
        {
            Image bg = MakeImage(parent, "InputField", Color.white, raycast: true);
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            var c = field.colors;
            c.normalColor = FieldColor;
            c.highlightedColor = new Color(0.07f, 0.065f, 0.06f, 1f);
            c.selectedColor = new Color(0.09f, 0.08f, 0.075f, 1f);
            c.pressedColor = c.selectedColor;
            c.colorMultiplier = 1f;
            field.colors = c;

            Text text = MakeText(bg.transform, string.Empty, SizeBody, TextColor);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.rectTransform.Stretch();
            text.rectTransform.offsetMin = new Vector2(16f, 2f);
            text.rectTransform.offsetMax = new Vector2(-16f, -2f);

            Text ph = MakeText(bg.transform, placeholder, SizeBody, new Color(MutedText.r, MutedText.g, MutedText.b, 0.6f));
            ph.rectTransform.Stretch();
            ph.rectTransform.offsetMin = new Vector2(16f, 2f);
            ph.rectTransform.offsetMax = new Vector2(-16f, -2f);

            field.textComponent = text;
            field.placeholder = ph;
            field.contentType = type;
            field.caretColor = Accent;
            field.caretWidth = 2;
            field.selectionColor = AccentDim;
            field.text = value;
            bg.Height(48f);
            return field;
        }

        public static Slider MakeSlider(Transform parent, float min, float max, float value, UnityAction<float> onChanged)
        {
            var root = Create("Slider", parent);
            var slider = root.gameObject.AddComponent<Slider>();

            var track = MakeImage(root, "Background", TrackColor, raycast: true).rectTransform;
            track.anchorMin = new Vector2(0f, 0.42f);
            track.anchorMax = new Vector2(1f, 0.58f);
            track.offsetMin = track.offsetMax = Vector2.zero;

            var fillArea = Create("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.42f);
            fillArea.anchorMax = new Vector2(1f, 0.58f);
            fillArea.offsetMin = new Vector2(0f, 0f);
            fillArea.offsetMax = new Vector2(-8f, 0f);
            var fill = MakeImage(fillArea, "Fill", Accent).rectTransform;
            fill.sizeDelta = new Vector2(8f, 0f);

            var handleArea = Create("Handle Slide Area", root).Stretch();
            handleArea.offsetMin = new Vector2(8f, 0f);
            handleArea.offsetMax = new Vector2(-8f, 0f);
            Image handle = MakeImage(handleArea, "Handle", Color.white, raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(16f, -14f);

            slider.fillRect = fill;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            if (onChanged != null) slider.onValueChanged.AddListener(onChanged);

            var colors = slider.colors;
            colors.normalColor = TextColor;
            colors.highlightedColor = colors.selectedColor = Accent;
            colors.pressedColor = AccentHover;
            colors.colorMultiplier = 1f;
            slider.colors = colors;

            root.gameObject.AddComponent<HoverSelect>();
            return slider;
        }

        public static RectTransform SettingRow(Transform parent, string label, out Text labelText)
        {
            var row = Create("Row_" + label, parent);
            HorizontalLayout(row.gameObject, 12f);
            row.Height(RowHeight);
            labelText = MakeText(row, label.ToUpperInvariant(), SizeLabel, TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            labelText.Width(0f, 1f);
            return row;
        }

        public static GameObject FirstSelectable(Transform root)
        {
            if (root == null) return null;
            foreach (var s in root.GetComponentsInChildren<Selectable>(false))
                if (s.IsInteractable() && s.navigation.mode != Navigation.Mode.None && !(s is InputField))
                    return s.gameObject;
            return null;
        }
        public static void KeepSelection(GameObject fallback)
        {
            var es = EventSystem.current;
            if (es == null || fallback == null) return;
            GameObject cur = es.currentSelectedGameObject;
            if (cur != null && cur.activeInHierarchy && cur.TryGetComponent(out Selectable s) && s.IsInteractable()) return;
            if (NavigationPressed()) es.SetSelectedGameObject(fallback);
        }

        public static void ClearSelection()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        static bool NavigationPressed()
        {
            var g = Gamepad.current;
            if (g != null && (g.dpad.ReadValue().sqrMagnitude > 0.25f || g.leftStick.ReadValue().sqrMagnitude > 0.25f ||
                              g.buttonSouth.wasPressedThisFrame))
                return true;
            var k = Keyboard.current;
            return k != null && (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame ||
                                 k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame ||
                                 k.tabKey.wasPressedThisFrame);
        }

        public static bool BackPressed()
        {
            var k = Keyboard.current;
            var g = Gamepad.current;
            return (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
        }
    }
}
