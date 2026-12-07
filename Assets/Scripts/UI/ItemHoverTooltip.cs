using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Small parchment tooltip shown while the pointer is over a tool or item.
    /// </summary>
    public class ItemHoverTooltip : MonoBehaviour
    {
        public static ItemHoverTooltip Instance { get; private set; }

        private RectTransform _panel;
        private TextMeshProUGUI _label;
        private Canvas _canvas;

        public static ItemHoverTooltip Ensure(Transform host)
        {
            if (Instance != null) return Instance;
            Canvas canvas = host != null ? host.GetComponentInParent<Canvas>() : null;
            if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return null;

            GameObject go = new GameObject("ItemHoverTooltip", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(canvas.transform, false);
            ItemHoverTooltip tip = go.AddComponent<ItemHoverTooltip>();
            tip.Build(go, canvas);
            return tip;
        }

        public void Show(ItemDefinition def, int storedDurability, Vector2 screenPosition)
        {
            if (def == null || _panel == null)
            {
                Hide();
                return;
            }

            string wear = ToolDurability.FormatLabel(def.Id, storedDurability);
            string desc = string.IsNullOrEmpty(def.Description) ? def.CategoryDisplayName : def.Description;
            _label.text = string.IsNullOrEmpty(wear)
                ? $"{def.DisplayName}\n{desc}"
                : $"{def.DisplayName}\n{desc}\n{wear}";

            _panel.gameObject.SetActive(true);
            _panel.SetAsLastSibling();

            RectTransform canvasRt = _canvas.transform as RectTransform;
            if (canvasRt == null) return;
            Camera cam = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, screenPosition, cam, out Vector2 local))
            {
                Vector2 pos = local + new Vector2(18f, -18f);
                Rect cr = canvasRt.rect;
                Vector2 sz = _panel.sizeDelta;
                pos.x = Mathf.Clamp(pos.x, cr.xMin + 8f, cr.xMax - sz.x - 8f);
                pos.y = Mathf.Clamp(pos.y, cr.yMin + sz.y + 8f, cr.yMax - 8f);
                _panel.anchoredPosition = pos;
            }
        }

        public void Hide()
        {
            if (_panel != null) _panel.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_panel == null || !_panel.gameObject.activeSelf) return;

            // Never leave a hover tooltip stuck on screen when cursor locks back into gameplay or clicks away.
            if (Cursor.lockState == CursorLockMode.Locked || !Cursor.visible)
            {
                Hide();
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            {
                Hide();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Build(GameObject go, Canvas canvas)
        {
            _canvas = canvas;
            _panel = go.GetComponent<RectTransform>();
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.sizeDelta = new Vector2(280f, 110f);
            Image bg = go.GetComponent<Image>();
            bg.color = new Color32(246, 232, 198, 245);
            bg.raycastTarget = false;

            GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            RectTransform tr = textGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(12f, 8f);
            tr.offsetMax = new Vector2(-12f, -8f);
            _label = textGo.GetComponent<TextMeshProUGUI>();
            _label.fontSize = 16f;
            _label.color = new Color32(58, 36, 18, 255);
            _label.alignment = TextAlignmentOptions.TopLeft;
            _label.textWrappingMode = TextWrappingModes.Normal;
            _label.raycastTarget = false;
            go.SetActive(false);
        }
    }
}
