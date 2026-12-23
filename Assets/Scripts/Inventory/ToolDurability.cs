using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.Inventory
{
    /// <summary>
    /// Minecraft-style tool wear. Hoe, sickle and axe break after a fixed number of uses.
    /// Durability 0 on a slot means the tool is still at full uses.
    /// </summary>
    public static class ToolDurability
    {
        public const int DefaultMaxUses = 48;

        public static int MaxUses(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            switch (itemId.ToLowerInvariant())
            {
                case "hoe":
                case "scythe":
                case "axe":
                case "pickaxe":
                    return ToolUpgradeManager.GetMaxDurabilityFor(itemId);
                default:
                    return 0;
            }
        }

        public static int Remaining(string itemId, int storedDurability)
        {
            int max = MaxUses(itemId);
            if (max <= 0) return 0;
            return storedDurability <= 0 ? max : Mathf.Clamp(storedDurability, 1, max);
        }

        public static string FormatLabel(string itemId, int storedDurability)
        {
            int max = MaxUses(itemId);
            if (max <= 0) return string.Empty;
            int left = Remaining(itemId, storedDurability);
            return $"Dayanıklılık {left}/{max}";
        }

        public static void ApplyBar(Transform slotRoot, string itemId, int storedDurability)
        {
            if (slotRoot == null) return;

            int max = string.IsNullOrEmpty(itemId) ? 0 : MaxUses(itemId);
            Transform existing = slotRoot.Find("DurabilityBar");
            if (max <= 0)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }

            RectTransform bar = existing as RectTransform;
            if (bar == null)
            {
                GameObject barGo = new GameObject("DurabilityBar", typeof(RectTransform), typeof(Image));
                barGo.transform.SetParent(slotRoot, false);
                bar = barGo.GetComponent<RectTransform>();
                bar.anchorMin = new Vector2(0.12f, 0.08f);
                bar.anchorMax = new Vector2(0.88f, 0.16f);
                bar.offsetMin = Vector2.zero;
                bar.offsetMax = Vector2.zero;
                Image bg = barGo.GetComponent<Image>();
                bg.color = new Color32(28, 22, 16, 210);
                bg.raycastTarget = false;

                GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(bar, false);
                RectTransform fillRt = fillGo.GetComponent<RectTransform>();
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = Vector2.one;
                fillRt.offsetMin = new Vector2(1f, 1f);
                fillRt.offsetMax = new Vector2(-1f, -1f);
                Image fill = fillGo.GetComponent<Image>();
                fill.raycastTarget = false;
            }

            bar.gameObject.SetActive(true);
            Image fillImage = bar.GetComponentInChildren<Image>(false);
            // First image is the background on the bar itself; the child is the fill.
            Image[] images = bar.GetComponentsInChildren<Image>(true);
            if (images.Length > 1) fillImage = images[1];

            int left = Remaining(itemId, storedDurability);
            float pct = Mathf.Clamp01(left / (float)max);
            if (fillImage != null && fillImage.transform != bar)
            {
                RectTransform fillRt = fillImage.rectTransform;
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = new Vector2(Mathf.Max(0.04f, pct), 1f);
                fillRt.offsetMin = new Vector2(1f, 1f);
                fillRt.offsetMax = new Vector2(-1f, -1f);
                fillImage.color = Color.Lerp(new Color32(176, 64, 48, 255), new Color32(92, 168, 72, 255), pct);
            }
        }
    }
}
