using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Showrunner.UI
{
    /// <summary>
    /// Hover/select animation for buttons made by <see cref="UIFactory.MakeButton"/>: label slides right, accent strip
    /// widens. Hovering selects the button, so the mouse and keys/gamepad share one highlight.
    /// </summary>
    public class MenuButtonFx : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        RectTransform label, strip;
        float labelBase;
        float t, target;
        Selectable selectable;

        void Awake()
        {
            selectable = GetComponent<Selectable>();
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
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData eventData)
        {
            target = 1f;
            Showrunner.Player.GameAudio.UiHover();
        }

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
            if (label != null) label.offsetMin = new Vector2(labelBase + 12f * e, label.offsetMin.y);
            if (strip != null) strip.sizeDelta = new Vector2(4f + 6f * e, strip.sizeDelta.y);
        }
    }
}
