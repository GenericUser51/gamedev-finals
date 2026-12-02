using UnityEngine;

namespace Showrunner.UI
{
    /// <summary>Small frame-rate readout in the top-right corner (Settings → Show FPS). Lives across scene loads.</summary>
    public class FpsCounter : MonoBehaviour
    {
        static FpsCounter instance;

        float elapsed, shown;
        int frames;
        GUIStyle style;

        public static void SetVisible(bool visible)
        {
            if (visible && instance == null)
            {
                var go = new GameObject("FpsCounter");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<FpsCounter>();
            }
            else if (!visible && instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Update()
        {
            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < 0.5f) return;
            shown = frames / elapsed;
            frames = 0;
            elapsed = 0f;
        }

        void OnGUI()
        {
            float scale = Mathf.Max(0.6f, Screen.height / 1080f);
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold };
            style.fontSize = Mathf.RoundToInt(18 * scale);
            style.normal.textColor = shown >= 55f ? new Color(0.6f, 1f, 0.6f) : shown >= 30f ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.45f, 0.4f);
            var rect = new Rect(Screen.width - 160f * scale, 8f * scale, 150f * scale, 30f * scale);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), $"{shown:0} FPS", style);
            GUI.color = Color.white;
            GUI.Label(rect, $"{shown:0} FPS", style);
        }
    }
}
