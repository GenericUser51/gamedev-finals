using Showrunner.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.Poster
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class PosterTitleOverlay : MonoBehaviour
    {
        public const float PosterWidth = 2400f;
        public const float PosterHeight = 3600f;

        [SerializeField] Texture2D logoTexture;
        [Range(800f, 2200f)] [SerializeField] float logoWidth = 2020f;
        [SerializeField] string titleText = "ROOFTOPS";
        [SerializeField] string taglineText = "CHASE THE FLOW. OUTRUN THEM ALL.";
        [SerializeField] string footerText = "A GAME BY GROUP 4";

        [Range(200, 480)] [SerializeField] int titleFontSize = 408;
        [Range(0f, 80f)] [SerializeField] float titleTracking = 36f;
        [SerializeField] float topMargin = 250f;
        [SerializeField] bool showPreviewMattes = true;

        [SerializeField] Color titleFaceColor = new Color(0.985f, 0.968f, 0.94f, 1f);
        [SerializeField] Color shadowColor = new Color(0.05f, 0.04f, 0.06f, 0.55f);

        Texture2D topGradient;
        Texture2D bottomGradient;
        bool dirty = true;

        public Texture2D LogoTexture
        {
            get => logoTexture;
            set { logoTexture = value; dirty = true; }
        }

        public float LogoWidth
        {
            get => logoWidth;
            set { logoWidth = Mathf.Clamp(value, 800f, 2200f); dirty = true; }
        }

        public string TitleText
        {
            get => titleText;
            set { titleText = value; dirty = true; }
        }

        public string TaglineText
        {
            get => taglineText;
            set { taglineText = value; dirty = true; }
        }

        public string FooterText
        {
            get => footerText;
            set { footerText = value; dirty = true; }
        }

        public int TitleFontSize
        {
            get => titleFontSize;
            set { titleFontSize = Mathf.Clamp(value, 200, 480); dirty = true; }
        }

        public float TitleTracking
        {
            get => titleTracking;
            set { titleTracking = Mathf.Clamp(value, 0f, 80f); dirty = true; }
        }

        void OnEnable()
        {
            dirty = true;
        }

        void OnValidate()
        {
            dirty = true;
        }

        void OnDisable()
        {
            ReleaseTextures();
        }

        void OnDestroy()
        {
            ReleaseTextures();
        }

        void Update()
        {
            if (!dirty) return;
            Rebuild();
        }

        public void Rebuild()
        {
            dirty = false;
            EnsureCanvas();
            ClearChildren();
            ReleaseTextures();

            RectTransform root = (RectTransform)transform;
            BuildScrims(root);
            BuildTitleLockup(root);
            BuildFooter(root);
            if (showPreviewMattes) BuildPreviewMattes(root);
        }

        void EnsureCanvas()
        {
            gameObject.layer = 5;
            if (!TryGetComponent(out RectTransform rt)) rt = gameObject.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(PosterWidth, PosterHeight);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;

            if (!TryGetComponent(out Canvas canvas)) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
        }

        void ClearChildren()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        void ReleaseTextures()
        {
            DestroyTex(ref topGradient);
            DestroyTex(ref bottomGradient);
        }

        static void DestroyTex(ref Texture2D tex)
        {
            if (tex == null) return;
            if (Application.isPlaying) Destroy(tex);
            else DestroyImmediate(tex);
            tex = null;
        }

        void BuildScrims(RectTransform root)
        {
            topGradient = CreateVerticalGradient(new Color(0.05f, 0.05f, 0.09f, 0.54f), new Color(0.05f, 0.05f, 0.09f, 0f), 1.85f, false);
            RawImage top = MakeRawImage(root, "TopScrim", topGradient);
            PlaceStretchHorizontal(top.rectTransform, 1f, 0f, 1320f);

            bottomGradient = CreateVerticalGradient(new Color(0.05f, 0.04f, 0.045f, 0f), new Color(0.05f, 0.04f, 0.045f, 0.72f), 1.75f, true);
            RawImage bottom = MakeRawImage(root, "BottomScrim", bottomGradient);
            PlaceStretchHorizontal(bottom.rectTransform, 0f, 0f, 680f);
        }

        void BuildTitleLockup(RectTransform root)
        {
            RectTransform group = MakeRect(root, "TitleLockup");
            group.anchorMin = group.anchorMax = new Vector2(0.5f, 1f);
            group.pivot = new Vector2(0.5f, 1f);
            group.anchoredPosition = new Vector2(0f, -topMargin);
            group.sizeDelta = new Vector2(2100f, 680f);
            group.localRotation = Quaternion.identity;

            float taglineY;
            if (logoTexture != null && logoTexture.width > 0)
            {
                float w = logoWidth;
                float h = w * logoTexture.height / logoTexture.width;
                float centerY = -h * 0.5f;

                RawImage softShadow = MakeRawImage(group, "LogoShadowSoft", logoTexture);
                softShadow.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, 0.34f);
                PlaceTopCentered(softShadow.rectTransform, new Vector2(0f, centerY - 16f), new Vector2(w, h));

                RawImage tightShadow = MakeRawImage(group, "LogoShadowTight", logoTexture);
                tightShadow.color = new Color(shadowColor.r, shadowColor.g, shadowColor.b, 0.52f);
                PlaceTopCentered(tightShadow.rectTransform, new Vector2(0f, centerY - 6f), new Vector2(w, h));

                RawImage face = MakeRawImage(group, "LogoFace", logoTexture);
                face.color = Color.white;
                PlaceTopCentered(face.rectTransform, new Vector2(0f, centerY), new Vector2(w, h));

                taglineY = -(h + 52f);
            }
            else
            {
                string upperTitle = string.IsNullOrWhiteSpace(titleText) ? "ROOFTOPS" : titleText.ToUpperInvariant();
                BuildTrackedLine(
                    group,
                    "WordmarkShadowSoft",
                    upperTitle,
                    UIFactory.DisplayFont,
                    titleFontSize,
                    titleTracking,
                    new Color(shadowColor.r, shadowColor.g, shadowColor.b, 0.34f),
                    new Vector2(0f, -200f - 14f),
                    Vector2.zero,
                    Color.clear);

                BuildTrackedLine(
                    group,
                    "WordmarkShadowTight",
                    upperTitle,
                    UIFactory.DisplayFont,
                    titleFontSize,
                    titleTracking,
                    new Color(shadowColor.r, shadowColor.g, shadowColor.b, 0.54f),
                    new Vector2(0f, -200f - 5f),
                    Vector2.zero,
                    Color.clear);

                BuildTrackedLine(
                    group,
                    "WordmarkFace",
                    upperTitle,
                    UIFactory.DisplayFont,
                    titleFontSize,
                    titleTracking,
                    titleFaceColor,
                    new Vector2(0f, -200f),
                    Vector2.zero,
                    Color.clear);

                taglineY = -424f;
            }

            string upperTagline = string.IsNullOrWhiteSpace(taglineText) ? "" : taglineText.ToUpperInvariant();
            if (!string.IsNullOrEmpty(upperTagline))
            {
                BuildTrackedLine(
                    group,
                    "Tagline",
                    upperTagline,
                    UIFactory.BodyFont,
                    50,
                    8.5f,
                    new Color(titleFaceColor.r, titleFaceColor.g, titleFaceColor.b, 0.90f),
                    new Vector2(0f, taglineY),
                    new Vector2(0f, -3f),
                    new Color(0f, 0f, 0f, 0.58f));
            }
        }

        void BuildFooter(RectTransform root)
        {
            string line = string.IsNullOrWhiteSpace(footerText) ? "" : footerText.ToUpperInvariant();
            if (string.IsNullOrEmpty(line)) return;

            RectTransform footerGroup = MakeRect(root, "FooterLockup");
            footerGroup.anchorMin = footerGroup.anchorMax = new Vector2(0.5f, 0f);
            footerGroup.pivot = new Vector2(0.5f, 0f);
            footerGroup.anchoredPosition = new Vector2(0f, 132f);
            footerGroup.sizeDelta = new Vector2(1600f, 80f);

            BuildTrackedLine(
                footerGroup,
                "FooterCredit",
                line,
                UIFactory.DisplayFont,
                46,
                13f,
                new Color(titleFaceColor.r, titleFaceColor.g, titleFaceColor.b, 0.94f),
                new Vector2(0f, -40f),
                new Vector2(0f, -3f),
                new Color(0f, 0f, 0f, 0.65f));
        }

        void BuildPreviewMattes(RectTransform root)
        {
            Color matteColor = new Color(0.04f, 0.04f, 0.05f, 1f);
            Image left = MakeImage(root, "PreviewMatteLeft", matteColor);
            left.rectTransform.anchorMin = new Vector2(0f, 0f);
            left.rectTransform.anchorMax = new Vector2(0f, 1f);
            left.rectTransform.pivot = new Vector2(1f, 0.5f);
            left.rectTransform.anchoredPosition = Vector2.zero;
            left.rectTransform.sizeDelta = new Vector2(4000f, 400f);

            Image right = MakeImage(root, "PreviewMatteRight", matteColor);
            right.rectTransform.anchorMin = new Vector2(1f, 0f);
            right.rectTransform.anchorMax = new Vector2(1f, 1f);
            right.rectTransform.pivot = new Vector2(0f, 0.5f);
            right.rectTransform.anchoredPosition = Vector2.zero;
            right.rectTransform.sizeDelta = new Vector2(4000f, 400f);
        }

        static float BuildTrackedLine(
            RectTransform parent,
            string name,
            string text,
            Font font,
            int fontSize,
            float tracking,
            Color color,
            Vector2 anchoredTopPos,
            Vector2 shadowOffset,
            Color shadowTint)
        {
            if (string.IsNullOrEmpty(text)) return 0f;

            font.RequestCharactersInTexture(text, fontSize, FontStyle.Normal);
            float[] advances = new float[text.Length];
            float totalWidth = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                float adv = font.GetCharacterInfo(ch, out CharacterInfo info, fontSize, FontStyle.Normal)
                    ? info.advance
                    : fontSize * 0.42f;
                if (ch == ' ') adv = Mathf.Max(adv, fontSize * 0.28f);
                advances[i] = adv;
                totalWidth += adv;
                if (i < text.Length - 1) totalWidth += tracking;
            }

            RectTransform holder = MakeRect(parent, name);
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 1f);
            holder.pivot = new Vector2(0.5f, 0.5f);
            holder.anchoredPosition = anchoredTopPos;
            holder.sizeDelta = new Vector2(totalWidth, fontSize * 1.2f);

            float cursor = -totalWidth * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                float adv = advances[i];
                if (text[i] != ' ')
                {
                    RectTransform glyphRt = MakeRect(holder, $"G_{i}");
                    glyphRt.anchorMin = glyphRt.anchorMax = new Vector2(0.5f, 0.5f);
                    glyphRt.pivot = new Vector2(0.5f, 0.5f);
                    glyphRt.anchoredPosition = new Vector2(cursor + adv * 0.5f, 0f);
                    glyphRt.sizeDelta = new Vector2(adv + fontSize * 0.4f, fontSize * 1.25f);

                    Text t = glyphRt.gameObject.AddComponent<Text>();
                    t.font = font;
                    t.text = text[i].ToString();
                    t.fontSize = fontSize;
                    t.fontStyle = FontStyle.Normal;
                    t.color = color;
                    t.alignment = TextAnchor.MiddleCenter;
                    t.raycastTarget = false;
                    t.supportRichText = false;
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.verticalOverflow = VerticalWrapMode.Overflow;

                    if (shadowTint.a > 0f)
                    {
                        Shadow s = glyphRt.gameObject.AddComponent<Shadow>();
                        s.effectColor = shadowTint;
                        s.effectDistance = shadowOffset;
                    }
                }
                cursor += adv + tracking;
            }

            return totalWidth;
        }

        static RectTransform MakeRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static Image MakeImage(Transform parent, string name, Color color)
        {
            RectTransform rt = MakeRect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static RawImage MakeRawImage(Transform parent, string name, Texture texture)
        {
            RectTransform rt = MakeRect(parent, name);
            RawImage raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = texture;
            raw.color = Color.white;
            raw.raycastTarget = false;
            return raw;
        }

        static void PlaceTopCentered(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void PlaceStretchHorizontal(RectTransform rt, float anchorY, float offsetY, float height)
        {
            rt.anchorMin = new Vector2(0f, anchorY);
            rt.anchorMax = new Vector2(1f, anchorY);
            rt.pivot = new Vector2(0.5f, anchorY);
            rt.anchoredPosition = new Vector2(0f, offsetY);
            rt.sizeDelta = new Vector2(0f, height);
        }

        static Texture2D CreateVerticalGradient(Color top, Color bottom, float curve, bool invertCurve)
        {
            const int h = 256;
            var tex = new Texture2D(1, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            for (int y = 0; y < h; y++)
            {
                float u = y / (h - 1f);
                float t = invertCurve ? 1f - Mathf.Pow(1f - u, curve) : Mathf.Pow(u, curve);
                tex.SetPixel(0, y, Color.Lerp(bottom, top, t));
            }
            tex.Apply();
            return tex;
        }
    }
}
