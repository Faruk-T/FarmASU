using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Forwards mouse-wheel scroll to a parent ScrollRect so sliders/buttons do not eat wheel input.
    /// </summary>
    public class UIScrollRelay : MonoBehaviour, IScrollHandler
    {
        [SerializeField] private ScrollRect _targetScroll;

        public void SetTarget(ScrollRect target)
        {
            _targetScroll = target;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_targetScroll == null || eventData == null)
            {
                return;
            }

            _targetScroll.OnScroll(eventData);
        }
    }
}