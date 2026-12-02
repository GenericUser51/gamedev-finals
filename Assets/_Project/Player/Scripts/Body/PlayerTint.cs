using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Player
{
    /// <summary>
    /// Recolours the player's body (and first-person arms) without touching shared materials, using
    /// MaterialPropertyBlocks. Two colours, each optional:
    ///  - primary: the main body panels (orange on the robot);
    ///  - secondary: the accents and lights (light blue on the robot).
    /// Palette-textured models (the robot) get a copy of their palette with just those stripes repainted. Other models
    /// are tinted through _BaseColor / _Color with the primary colour (light parts take it, dark parts stay dark).
    /// Re-applies every half second, so models spawned later (e.g. after a network role change) are covered too.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerTint : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        Color? primary, secondary;
        float nextApply;
        MaterialPropertyBlock block;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Material> materials = new List<Material>();

        public bool HasColor => primary.HasValue || secondary.HasValue;
        public Color Color => primary ?? Color.white;

        /// <summary>Body colour only (the secondary colour is left as it is).</summary>
        public void SetColor(Color color) => SetColors(color, secondary);

        /// <summary>Body and accent colours; null keeps the model's own colour for that part.</summary>
        public void SetColors(Color? body, Color? accents)
        {
            if (body.HasValue) { Color c = body.Value; c.a = 1f; body = c; }
            if (accents.HasValue) { Color c = accents.Value; c.a = 1f; accents = c; }
            primary = body;
            secondary = accents;
            if (!HasColor) { ClearBlocks(); return; }
            nextApply = 0f;
            Apply();
        }

        /// <summary>Back to the model's own colours.</summary>
        public void ClearColor() => SetColors(null, null);

        void ClearBlocks()
        {
            GetComponentsInChildren(true, renderers);
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                r.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++) r.SetPropertyBlock(null, i);
            }
        }

        void LateUpdate()
        {
            if (!HasColor || Time.unscaledTime < nextApply) return;
            Apply();
        }

        void Apply()
        {
            nextApply = Time.unscaledTime + 0.5f;
            block ??= new MaterialPropertyBlock();
            GetComponentsInChildren(true, renderers);
            foreach (Renderer r in renderers)
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                r.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                {
                    Material m = materials[i];
                    if (m == null) continue;
                    block.Clear();
                    Texture palette = m.HasProperty(BaseMapId) ? m.GetTexture(BaseMapId) : null;
                    if (IsPalette(palette))
                    {
                        // Palette-coloured model (the robot): repaint only the chosen stripes.
                        block.SetTexture(BaseMapId, Recoloured(palette, primary, secondary));
                        r.SetPropertyBlock(block, i);
                        continue;
                    }
                    if (!primary.HasValue)
                    {
                        r.SetPropertyBlock(null, i);
                        continue;
                    }
                    Color tint = primary.Value;
                    Color original = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId)
                        : m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
                    float shade = Mathf.Clamp01(original.grayscale * 1.1f);
                    var c = new Color(tint.r * shade, tint.g * shade, tint.b * shade, original.a);
                    block.SetColor(BaseColorId, c);
                    block.SetColor(ColorId, c);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        // ---- Palette models. The robot is coloured by a texture of five flat stripes, top to bottom:
        // trim, panels, dark, body, accents (see RobotColors).
        const int Stripes = 5, BodyStripeFromTop = 3, AccentStripeFromTop = 4;
        static readonly Dictionary<(Texture, Color32, Color32), Texture2D> recoloured = new Dictionary<(Texture, Color32, Color32), Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => recoloured.Clear();

        static bool IsPalette(Texture t) =>
            t != null && t.name.IndexOf("Palette", System.StringComparison.OrdinalIgnoreCase) >= 0;

        static Texture2D Recoloured(Texture source, Color? body, Color? accents)
        {
            // Alpha 0 in the key = "keep the original stripe".
            Color32 bodyKey = body.HasValue ? (Color32)body.Value : new Color32(0, 0, 0, 0);
            Color32 accentKey = accents.HasValue ? (Color32)accents.Value : new Color32(0, 0, 0, 0);
            if (recoloured.TryGetValue((source, bodyKey, accentKey), out Texture2D cached) && cached != null) return cached;

            // The palette isn't CPU-readable, so copy it through the GPU first.
            int w = source.width, h = source.height;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = $"{source.name}_{ColorUtility.ToHtmlStringRGBA(bodyKey)}_{ColorUtility.ToHtmlStringRGBA(accentKey)}",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = source.filterMode,
            };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            Color32[] pixels = tex.GetPixels32();
            for (int y = 0; y < h; y++)
            {
                // Rows run bottom to top; which stripe this row's centre falls in, counted from the top.
                int stripe = Mathf.Clamp((int)((1f - (y + 0.5f) / h) * Stripes), 0, Stripes - 1);
                Color32 paint;
                if (stripe == BodyStripeFromTop && bodyKey.a > 0) paint = bodyKey;
                else if (stripe == AccentStripeFromTop && accentKey.a > 0) paint = accentKey;
                else continue;
                paint.a = 255;
                for (int x = 0; x < w; x++) pixels[y * w + x] = paint;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            recoloured[(source, bodyKey, accentKey)] = tex;
            return tex;
        }
    }
}
