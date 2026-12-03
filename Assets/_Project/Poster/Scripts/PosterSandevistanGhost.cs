using UnityEngine;
using UnityEngine.Rendering;

namespace Showrunner.Poster
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class PosterSandevistanGhost : MonoBehaviour
    {
        static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        static readonly int CoreAlphaId = Shader.PropertyToID("_CoreAlpha");
        static readonly int RimAlphaId = Shader.PropertyToID("_RimAlpha");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        [SerializeField] Material ghostTemplate;
        [SerializeField] Color coreColor = new Color(0.15f, 0.85f, 1f, 1f);
        [SerializeField] Color rimColor = new Color(0.4f, 1.8f, 2.4f, 1f);
        [Range(0.5f, 6f)] [SerializeField] float rimPower = 2.5f;
        [Range(0f, 1f)] [SerializeField] float coreAlpha = 0.11f;
        [Range(0f, 1f)] [SerializeField] float rimAlpha = 0.82f;
        [Range(0f, 1f)] [SerializeField] float opacity = 0.40f;
        [SerializeField] int queueOffset;

        Material runtimeMaterial;
        bool dirty = true;

        public void Configure(Material template, Color core, Color rim, float ghostOpacity, int sortOrder)
        {
            ghostTemplate = template;
            coreColor = core;
            rimColor = rim;
            opacity = Mathf.Clamp01(ghostOpacity);
            queueOffset = sortOrder;
            dirty = true;
            ApplyNow();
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
            ReleaseMaterial();
        }

        void OnDestroy()
        {
            ReleaseMaterial();
        }

        void Update()
        {
            if (!dirty) return;
            ApplyNow();
        }

        public void ApplyNow()
        {
            dirty = false;
            if (ghostTemplate == null) return;

            if (runtimeMaterial == null || runtimeMaterial.shader != ghostTemplate.shader)
            {
                ReleaseMaterial();
                runtimeMaterial = new Material(ghostTemplate)
                {
                    name = gameObject.name + "_Mat",
                    hideFlags = HideFlags.DontSave,
                };
            }

            runtimeMaterial.SetColor(CoreColorId, coreColor);
            runtimeMaterial.SetColor(RimColorId, rimColor);
            runtimeMaterial.SetFloat(RimPowerId, rimPower);
            runtimeMaterial.SetFloat(CoreAlphaId, coreAlpha);
            runtimeMaterial.SetFloat(RimAlphaId, rimAlpha);
            runtimeMaterial.SetFloat(OpacityId, opacity);
            runtimeMaterial.renderQueue = 3000 + queueOffset * 2;

            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                int count = Mathf.Max(1, r.sharedMaterials.Length);
                var mats = new Material[count];
                for (int i = 0; i < count; i++) mats[i] = runtimeMaterial;
                r.sharedMaterials = mats;
            }
        }

        void ReleaseMaterial()
        {
            if (runtimeMaterial == null) return;
            if (Application.isPlaying) Destroy(runtimeMaterial);
            else DestroyImmediate(runtimeMaterial);
            runtimeMaterial = null;
        }
    }
}
