using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>Small frame-rate readout in the bottom-right corner (Settings → Show FPS). Lives across scene loads.</summary>
    public class FpsCounter : MonoBehaviour
    {
        static FpsCounter instance;

        float elapsed;
        int frames;
        Text label;

        public static void SetVisible(bool visible)
        {
            if (visible && instance == null)
            {
                var go = new GameObject("FpsCounter");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<FpsCounter>();
                instance.Build();
            }
            else if (!visible && instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Build()
        {
            var canvas = UIFactory.CreateCanvas("FpsCanvas", transform, 500);
            Destroy(canvas.GetComponent<GraphicRaycaster>());
            label = UIFactory.MakeText(canvas, "", UIFactory.SizeLabel, UIFactory.TextColor, TextAnchor.LowerRight, FontStyle.Bold).Shadowed(1.5f);
            label.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 20f), new Vector2(200f, 26f));
        }

        void Update()
        {
            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < 0.5f) return;
            float fps = frames / elapsed;
            frames = 0;
            elapsed = 0f;
            label.text = $"{fps:0} FPS";
            label.color = fps >= 55f ? new Color(0.6f, 1f, 0.6f) : fps >= 30f ? UIFactory.Gold : UIFactory.Danger;
        }
    }
}
