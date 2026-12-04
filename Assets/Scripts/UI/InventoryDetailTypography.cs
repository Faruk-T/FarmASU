using TMPro;
using UnityEngine;

namespace FarmASU.UI
{
    /// <summary>
    /// Applies consistent TextMeshPro rules for inventory detail cards so long Turkish descriptions
    /// wrap inside parchment panels instead of bleeding into neighboring UI.
    /// </summary>
    public static class InventoryDetailTypography
    {
        public static void ApplyTitleStyle(TextMeshProUGUI text)
        {
            if (text == null) return;

            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14f;
            text.fontSizeMax = 22f;
        }

        public static void ApplyDescriptionStyle(TextMeshProUGUI text, bool compact)
        {
            if (text == null) return;

            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = compact ? 10f : 11f;
            text.fontSizeMax = compact ? 14f : 16f;
            text.lineSpacing = compact ? -4f : -2f;
            text.margin = new Vector4(6f, 0f, 6f, 6f);
        }

        public static void ApplyQuantityStyle(TextMeshProUGUI text)
        {
            if (text == null) return;

            text.enableAutoSizing = true;
            text.fontSizeMin = 9f;
            text.fontSizeMax = 14f;
            text.overflowMode = TextOverflowModes.Truncate;
        }

        public static string TrimDescription(string description, int maxCharacters)
        {
            if (string.IsNullOrEmpty(description) || description.Length <= maxCharacters)
            {
                return description;
            }

            return description.Substring(0, Mathf.Max(0, maxCharacters - 1)).TrimEnd() + "…";
        }
    }
}