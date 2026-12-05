using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Keeps the inventory modal inside the game view with consistent anchors and spacing.
    /// </summary>
    public static class InventoryScreenLayout
    {
        private const float ScreenMarginH = 28f;
        private const float ScreenMarginV = 22f;

        public static void Apply(Transform inventoryRoot)
        {
            if (inventoryRoot == null) return;

            RectTransform backdrop = FindRect(inventoryRoot, "WindowBackdrop");
            if (backdrop != null)
            {
                StretchFull(backdrop);
            }

            RectTransform frame = FindRect(inventoryRoot, "WindowBackdrop/MainWoodFrame");
            if (frame == null) return;

            StretchWithMargins(frame, ScreenMarginH, ScreenMarginV);

            EnsureClipMask(frame);

            // Header, then tabs (no overlap)
            StretchNormalized(frame, "HeaderSign_Canta", 0.30f, 0.88f, 0.70f, 0.98f);
            StretchNormalized(frame, "Tab_Envanter", 0.08f, 0.76f, 0.30f, 0.86f);
            StretchNormalized(frame, "Tab_Ekipman", 0.31f, 0.76f, 0.53f, 0.86f);
            LayoutCornerButton(frame, "CloseButton", 48f);

            StretchNormalized(frame, "LeftGridParchment", 0.03f, 0.15f, 0.56f, 0.74f);
            StretchNormalized(frame, "RightDetailParchment", 0.58f, 0.15f, 0.97f, 0.74f);
            StretchNormalized(frame, "QuickAccessDock", 0.18f, 0.03f, 0.82f, 0.13f);

            LayoutDetailActionButtons(frame);
        }

        private static void LayoutDetailActionButtons(RectTransform frame)
        {
            RectTransform right = FindRect(frame, "RightDetailParchment");
            if (right == null) return;

            RectTransform sellBox = FindRect(right, "SellValueBox");
            if (sellBox == null) return;

            const float yMin = 0.03f;
            const float yMax = 0.12f;

            Transform discard = right.Find("DiscardButton");
            if (discard is RectTransform discardRect)
            {
                discardRect.anchorMin = new Vector2(0.06f, yMin);
                discardRect.anchorMax = new Vector2(0.48f, yMax);
                discardRect.pivot = new Vector2(0.5f, 0.5f);
                discardRect.anchoredPosition = Vector2.zero;
                discardRect.offsetMin = Vector2.zero;
                discardRect.offsetMax = Vector2.zero;
                discardRect.localScale = Vector3.one;
            }

            sellBox.anchorMin = new Vector2(0.52f, yMin);
            sellBox.anchorMax = new Vector2(0.94f, yMax);
            sellBox.pivot = new Vector2(0.5f, 0.5f);
            sellBox.anchoredPosition = Vector2.zero;
            sellBox.offsetMin = Vector2.zero;
            sellBox.offsetMax = Vector2.zero;
            sellBox.localScale = Vector3.one;
        }

        private static void LayoutCornerButton(RectTransform parent, string childName, float size)
        {
            Transform child = parent.Find(childName);
            if (child is not RectTransform rect) return;

            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-10f, -10f);
            rect.sizeDelta = new Vector2(size, size);
            rect.localScale = Vector3.one;
        }

        private static void EnsureClipMask(RectTransform frame)
        {
            if (frame.GetComponent<RectMask2D>() == null)
            {
                frame.gameObject.AddComponent<RectMask2D>();
            }
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static void StretchWithMargins(RectTransform rect, float marginH, float marginV)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = new Vector2(marginH, marginV);
            rect.offsetMax = new Vector2(-marginH, -marginV);
            rect.localScale = Vector3.one;
        }

        private static void StretchNormalized(RectTransform parent, string childName, float xMin, float yMin, float xMax, float yMax)
        {
            if (parent == null) return;

            Transform child = parent.Find(childName);
            if (child is not RectTransform rect) return;

            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static RectTransform FindRect(Transform root, string path)
        {
            Transform t = string.IsNullOrEmpty(path) ? root : root.Find(path);
            return t as RectTransform;
        }
    }
}