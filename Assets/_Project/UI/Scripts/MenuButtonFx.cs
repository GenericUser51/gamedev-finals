using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>Hover/select animation for buttons made by <see cref="UIFactory.MakeButton"/>: label slides right, accent strip widens.</summary>
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        RectTransform label, strip;
        float labelBase;
        float t, target;

        void Awake()
        {
            var text = GetComponentInChildren<Text>();
            if (text != null)
            {
                label = text.rectTransform;
                labelBase = label.offsetMin.x;
            }
            var s = transform.Find("Strip");
            if (s != null) strip = (RectTransform)s;
        }

        void OnDisable()
        {
            t = target = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            target = 1f;
            Showrunner.Player.GameAudio.UiHover();
        }
        public void OnPointerExit(PointerEventData eventData) => target = 0f;
        public void OnSelect(BaseEventData eventData) => target = 1f;
        public void OnDeselect(BaseEventData eventData) => target = 0f;

        void Update()
        {
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime * 8f);
            Apply();
        }

        void Apply()
        {
            float e = 1f - (1f - t) * (1f - t);
            if (label != null) label.offsetMin = new Vector2(labelBase + 14f * e, label.offsetMin.y);
            if (strip != null) strip.sizeDelta = new Vector2(4f + 6f * e, strip.sizeDelta.y);
        }
    }
}
