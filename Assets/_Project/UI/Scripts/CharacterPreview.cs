using Showrunner.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Turntable preview of the player model for the main menu's Customize panel. Renders the model (placed far
    /// below the menu) into a RenderTexture shown on a RawImage. Only renders while the RawImage is visible.
    /// </summary>
    public class CharacterPreview : MonoBehaviour
    {
        const float SpinSpeed = 28f;
        static readonly Vector3 StagePosition = new Vector3(0f, -500f, 0f);

        RawImage image;
        Transform stage, model;
        Camera cam;
        RenderTexture texture;
        PlayerTint tint;

        public bool HasModel => model != null;

        /// <summary>Builds the preview. Returns false if no player model could be found (e.g. no network rig).</summary>
        public static CharacterPreview Create(RawImage target, GameObject networkRigPrefab, int width, int height)
        {
            var preview = target.gameObject.AddComponent<CharacterPreview>();
            preview.image = target;
            preview.Build(networkRigPrefab, width, height);
            return preview;
        }

        /// <summary>Body and secondary colour indices into <see cref="GameSettings.PlayerColors"/> (0 = original).</summary>
        public void SetColors(int body, int accents)
        {
            if (tint == null) return;
            tint.SetColors(GameSettings.ColorAt(body), GameSettings.ColorAt(accents));
        }

        void Build(GameObject rigPrefab, int width, int height)
        {
            GameObject prefab = null;
            RuntimeAnimatorController controller = null;
            if (rigPrefab != null && rigPrefab.TryGetComponent(out NetworkManager nm) && nm.NetworkConfig != null &&
                nm.NetworkConfig.PlayerPrefab != null &&
                nm.NetworkConfig.PlayerPrefab.TryGetComponent(out PlayerBodyAnimator body))
            {
                prefab = body.ModelPrefab;
                controller = body.AnimatorController;
            }
            if (prefab == null) return;

            stage = new GameObject("CharacterPreviewStage").transform;
            stage.position = StagePosition;

            GameObject go = Instantiate(prefab, stage, false);
            go.name = "PreviewModel";
            model = go.transform;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (SkinnedMeshRenderer s in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;
            if (controller != null)
            {
                Animator anim = go.TryGetComponent(out Animator a) ? a : go.AddComponent<Animator>();
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            tint = go.AddComponent<PlayerTint>();

            // Frame the model.
            Bounds bounds = new Bounds(model.position, Vector3.one);
            bool first = true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            float modelHeight = Mathf.Clamp(bounds.size.y, 0.5f, 4f);
            Vector3 focus = new Vector3(StagePosition.x, bounds.center.y, StagePosition.z);

            var camGo = new GameObject("CharacterPreviewCamera");
            camGo.transform.SetParent(stage, false);
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 26f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.075f, 0.085f, 0.11f, 1f);
            cam.cullingMask = ~(1 << 5); // everything but UI
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            float distance = modelHeight * 0.62f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            camGo.transform.position = focus + new Vector3(0f, modelHeight * 0.06f, distance);
            camGo.transform.LookAt(focus);

            var key = new GameObject("KeyLight").AddComponent<Light>();
            key.transform.SetParent(stage, false);
            key.type = LightType.Directional;
            key.intensity = 1.25f;
            key.color = new Color(1f, 0.96f, 0.9f);
            key.transform.rotation = Quaternion.Euler(35f, 150f, 0f);

            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.transform.SetParent(stage, false);
            fill.type = LightType.Point;
            fill.range = 12f;
            fill.intensity = 2.5f;
            fill.color = new Color(0.6f, 0.75f, 1f);
            fill.transform.position = focus + new Vector3(-1.8f, 0.8f, 2.2f);

            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "CharacterPreview" };
            cam.targetTexture = texture;
            image.texture = texture;
            image.color = Color.white;
            model.rotation = Quaternion.Euler(0f, 160f, 0f);
            cam.enabled = isActiveAndEnabled;
        }

        void OnEnable()
        {
            if (cam != null) cam.enabled = true;
        }

        void OnDisable()
        {
            if (cam != null) cam.enabled = false;
        }

        void Update()
        {
            if (model != null) model.Rotate(0f, SpinSpeed * Time.unscaledDeltaTime, 0f, Space.World);
        }

        void OnDestroy()
        {
            if (stage != null) Destroy(stage.gameObject);
            if (texture != null)
            {
                if (cam != null) cam.targetTexture = null;
                texture.Release();
                Destroy(texture);
            }
        }
    }
}
