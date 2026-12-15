using FarmASU.Player;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FarmASU.UI
{
    /// <summary>
    /// Hold-to-interact on the on-screen [E] plank (pointer down/up).
    /// </summary>
    public class InteractHoldUIButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private PlayerInteractionDetector _detector;

        private void Awake()
        {
            _detector = FindAnyObjectByType<PlayerInteractionDetector>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (_detector != null) _detector.SetPointerInteractHeld(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_detector != null) _detector.SetPointerInteractHeld(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_detector != null) _detector.SetPointerInteractHeld(false);
        }

        private void OnDisable()
        {
            if (_detector != null) _detector.SetPointerInteractHeld(false);
        }
    }
}