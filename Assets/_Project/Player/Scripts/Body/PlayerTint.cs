using System.Collections.Generic;
using UnityEngine;

namespace Showrunner.Player
{
    /// <summary>
    /// Recolours the player's body (and first-person arms) without touching shared materials, using
    /// MaterialPropertyBlocks on _BaseColor (URP) / _Color. Light parts take the colour, dark parts stay dark.
    /// Re-applies every half second, so models spawned later (e.g. after a network role change) are covered too.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerTint : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        Color tint = Color.white;
        bool active;
        float nextApply;
        MaterialPropertyBlock block;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Material> materials = new List<Material>();

        public bool HasColor => active;
        public Color Color => tint;

        public void SetColor(Color color)
        {
            color.a = 1f;
            tint = color;
            active = true;
            nextApply = 0f;
            Apply();
        }

        /// <summary>Back to the model's own colours.</summary>
        public void ClearColor()
        {
            if (!active) return;
            active = false;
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
            if (!active || Time.unscaledTime < nextApply) return;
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
                    Color original = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId)
                        : m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white;
                    float shade = Mathf.Clamp01(original.grayscale * 1.1f);
                    var c = new Color(tint.r * shade, tint.g * shade, tint.b * shade, original.a);
                    block.Clear();
                    block.SetColor(BaseColorId, c);
                    block.SetColor(ColorId, c);
                    r.SetPropertyBlock(block, i);
                }
            }
        }
    }
}
