using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class HudHints : MonoBehaviour
    {
        const float VisibleFor = 6f;
        const float FadeTime = 0.8f;

        static readonly Color KeyColor = new Color(0f, 0f, 0f, 0.62f);

        CanvasGroup group;
        RectTransform list;
        string shown;
        float age;

        public static HudHints Create(Transform hud, float bottomMargin)
        {
            var rt = UIFactory.Create("Hints", hud)
                .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, bottomMargin), new Vector2(0f, 30f));
            var view = rt.gameObject.AddComponent<HudHints>();
            view.group = rt.gameObject.AddComponent<CanvasGroup>();
            view.group.blocksRaycasts = false;
            view.group.interactable = false;
            var h = UIFactory.HorizontalLayout(rt.gameObject, 28f);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childForceExpandHeight = false;
            rt.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.list = rt;
            return view;
        }

        void OnEnable() => age = 0f;

        void Update()
        {
            age += Time.unscaledDeltaTime;
            group.alpha = 1f - Mathf.Clamp01((age - VisibleFor) / FadeTime);
        }

        public void Show(IReadOnlyList<(string key, string action)> hints)
        {
            string signature = "";
            foreach (var (key, action) in hints) signature += key + "|" + action + ";";
            if (signature == shown) return;
            shown = signature;
            age = 0f;

            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
            foreach (var (key, action) in hints) BuildHint(key, action);
        }

        void BuildHint(string key, string action)
        {
            var hint = UIFactory.Create("Hint", list);
            var h = UIFactory.HorizontalLayout(hint.gameObject, 8f);
            h.childForceExpandHeight = false;
            h.childAlignment = TextAnchor.MiddleLeft;

            var cap = UIFactory.MakeImage(hint, "Key", KeyColor);
            cap.Height(28f);
            var capLayout = UIFactory.HorizontalLayout(cap.gameObject, 0f);
            capLayout.padding = new RectOffset(8, 8, 0, 0);
            capLayout.childAlignment = TextAnchor.MiddleCenter;
            var keyText = UIFactory.MakeText(cap.transform, key, UIFactory.SizeSmall, UIFactory.TextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            cap.gameObject.AddComponent<LayoutElement>().minWidth = 26f;
            keyText.raycastTarget = false;

            UIFactory.MakeText(hint, action, UIFactory.SizeSmall, UIFactory.TextColor, TextAnchor.MiddleLeft, FontStyle.Bold)
                .Shadowed(1.5f, 0.7f).Height(28f);
        }
    }
}
