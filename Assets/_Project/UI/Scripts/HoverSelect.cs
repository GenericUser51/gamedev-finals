using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Showrunner.UI
{
    public class HoverSelect : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (TryGetComponent(out Selectable s) && s.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
}
