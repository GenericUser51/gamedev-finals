using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class HoverSelect : MonoBehaviour, IPointerEnterHandler, ISelectHandler
    {
        public bool playSound;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (TryGetComponent(out Selectable s) && s.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (playSound) Showrunner.Player.GameAudio.UiHover();
        }
    }
}
