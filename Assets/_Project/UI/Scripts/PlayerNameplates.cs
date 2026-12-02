using System.Collections.Generic;
using Showrunner.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Draws a name, distance and a downward arrow above every OTHER networked player.
    /// Lives on the HUD (screen space), positioned over each player's head right before the canvas renders,
    /// so it never lags behind the camera. Each player gets a colour based on their client id.
    /// </summary>
    public class PlayerNameplates : MonoBehaviour
    {
        class Plate
        {
            public RectTransform root;
            public CanvasGroup group;
            public Text name, distance;
            public RawImage arrow;
            public Transform headBone;
            public float nextHeadSearch;
        }

        /// <summary>Distance from the head bone (base of the skull) to the top of the head, in metres.</summary>
        const float HeadTop = 0.2f;

        static readonly Color[] Palette =
        {
            new Color(1f, 0.55f, 0.12f),   // orange
            new Color(0.30f, 0.85f, 1f),   // cyan
            new Color(0.55f, 1f, 0.35f),   // lime
            new Color(1f, 0.42f, 0.78f),   // pink
            new Color(1f, 0.90f, 0.30f),   // yellow
            new Color(0.72f, 0.56f, 1f),   // violet
            new Color(1f, 0.36f, 0.32f),   // red
            new Color(0.92f, 0.95f, 1f),   // white
        };

        /// <summary>Metres above the top of the player's head where the arrow tip sits. Lower = closer to the head.</summary>
        public static float HeightOffset = 0.03f;

        public static Color ColorFor(ulong clientId) => Palette[(int)(clientId % (ulong)Palette.Length)];

        readonly Dictionary<NetworkPlayer, Plate> plates = new Dictionary<NetworkPlayer, Plate>();
        readonly List<NetworkPlayer> stale = new List<NetworkPlayer>();
        RectTransform area;
        Texture2D arrowTexture;

        public static PlayerNameplates Create(Transform parent)
        {
            var rt = UIFactory.Create("Nameplates", parent).Stretch();
            var np = rt.gameObject.AddComponent<PlayerNameplates>();
            np.area = rt;
            return np;
        }

        void OnEnable() => Canvas.willRenderCanvases += Refresh;
        void OnDisable() => Canvas.willRenderCanvases -= Refresh;

        void OnDestroy()
        {
            if (arrowTexture != null) Destroy(arrowTexture);
        }

        void Refresh()
        {
            if (area == null) return;
            Camera cam = Camera.main;

            // Drop plates for players that left.
            stale.Clear();
            foreach (var pair in plates)
                if (pair.Key == null || !pair.Key.IsSpawned) stale.Add(pair.Key);
            foreach (var p in stale)
            {
                if (plates[p].root != null) Destroy(plates[p].root.gameObject);
                plates.Remove(p);
            }

            foreach (var player in NetworkPlayer.All)
            {
                if (player == null || !player.IsSpawned || player.IsOwner) continue; // not over yourself
                if (!plates.TryGetValue(player, out Plate plate))
                {
                    plate = BuildPlate();
                    plates[player] = plate;
                }
                Position(plate, player, cam);
            }
        }

        void Position(Plate plate, NetworkPlayer player, Camera cam)
        {
            if (cam == null)
            {
                plate.group.alpha = 0f;
                return;
            }

            // Prefer the animated head bone (follows crouch/slide/roll); fall back to the collider height.
            if (plate.headBone == null && Time.unscaledTime >= plate.nextHeadSearch)
            {
                plate.nextHeadSearch = Time.unscaledTime + 1f;
                plate.headBone = FindHeadBone(player);
            }
            Vector3 head = plate.headBone != null
                ? plate.headBone.position + Vector3.up * (HeadTop * player.transform.lossyScale.y + HeightOffset)
                : player.transform.position + Vector3.up * (HeadHeight(player) + HeightOffset);
            Vector3 screen = cam.WorldToScreenPoint(head);
            if (screen.z <= 0.1f)
            {
                plate.group.alpha = 0f; // behind the camera
                return;
            }

            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, null, out Vector2 local);
            plate.root.localPosition = local;

            float dist = Vector3.Distance(cam.transform.position, head);
            plate.root.localScale = Vector3.one * Mathf.Clamp(14f / Mathf.Max(dist, 0.01f), 0.6f, 1.15f);
            plate.group.alpha = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(60f, 220f, dist));

            Color c = player.HasCustomColor ? player.CustomColor : ColorFor(player.OwnerClientId);
            plate.name.text = player.DisplayName;
            plate.name.color = c;
            plate.arrow.color = c;
            plate.distance.text = Mathf.RoundToInt(dist) + " M";
        }

        static Transform FindHeadBone(NetworkPlayer player)
        {
            foreach (var anim in player.GetComponentsInChildren<Animator>())
            {
                if (anim == null || !anim.isActiveAndEnabled || !anim.isHuman) continue;
                Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null) return head;
            }
            return null;
        }

        static float HeadHeight(NetworkPlayer player)
        {
            if (player.TryGetComponent(out CharacterController cc))
                return (cc.center.y + cc.height * 0.5f) * player.transform.lossyScale.y;
            return 1.8f;
        }

        Plate BuildPlate()
        {
            var root = UIFactory.Create("Plate", area);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0f); // bottom (arrow tip) sits on the head
            root.sizeDelta = new Vector2(260f, 80f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            var arrowRt = UIFactory.Create("Arrow", root);
            var arrowImg = arrowRt.gameObject.AddComponent<RawImage>();
            arrowImg.texture = ArrowTexture();
            arrowImg.raycastTarget = false;
            arrowRt.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(26f, 16f));

            Text dist = UIFactory.MakeText(root, "", 15, new Color(1f, 1f, 1f, 0.8f), TextAnchor.LowerCenter, FontStyle.Bold);
            dist.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(260f, 20f));
            AddOutline(dist);

            Text name = UIFactory.MakeText(root, "", 22, Color.white, TextAnchor.LowerCenter, FontStyle.Bold);
            name.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(260f, 28f));
            AddOutline(name);

            return new Plate { root = root, group = group, name = name, distance = dist, arrow = arrowImg };
        }

        static void AddOutline(Graphic g)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.75f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
        }

        // Downward-pointing triangle with soft edges.
        Texture2D ArrowTexture()
        {
            if (arrowTexture != null) return arrowTexture;
            const int w = 52, h = 32;
            arrowTexture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var px = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float half = (y / (float)(h - 1)) * (w * 0.5f); // 0 at the tip (bottom), widest at the top
                for (int x = 0; x < w; x++)
                {
                    float edge = half - Mathf.Abs(x - cx);           // >0 inside
                    float a = Mathf.Clamp01(edge + 0.5f);            // 1px anti-aliasing
                    bool border = edge < 2.5f || y > h - 4;          // dark rim for contrast
                    byte v = (byte)(border ? 40 : 255);
                    px[y * w + x] = new Color32(v, v, v, (byte)(a * 255));
                }
            }
            arrowTexture.SetPixels32(px);
            arrowTexture.Apply();
            return arrowTexture;
        }
    }
}
