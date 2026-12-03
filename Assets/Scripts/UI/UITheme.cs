using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.UI
{
    /// <summary>
    /// Centralized Cozy Rustic Farm visual theme palette matched 1:1 to the studio UI mockups.
    /// </summary>
    public static class UITheme
    {
        // Wood Surfaces & Borders
        public static readonly Color WoodFrameDark = new Color32(74, 48, 27, 255);      // #4A301B
        public static readonly Color WoodPlankMid = new Color32(104, 71, 41, 255);      // #684729
        public static readonly Color WoodHeaderSign = new Color32(99, 66, 36, 255);     // #634224
        public static readonly Color WoodOutline = new Color32(43, 24, 11, 255);        // #2B180B
        public static readonly Color DarkOakPanel = new Color32(59, 40, 24, 242);       // #3B2818
        public static readonly Color DarkOakBorder = new Color32(36, 22, 11, 255);      // #24160B

        // Parchment Surfaces
        public static readonly Color ParchmentBg = new Color32(242, 229, 203, 255);     // #F2E5CB
        public static readonly Color ParchmentSoft = new Color32(226, 209, 176, 255);   // #E2D1B0
        public static readonly Color ParchmentDivider = new Color32(196, 174, 138, 255);// #C4AE8A

        // Inventory & Hotbar Slots
        public static readonly Color SlotNormalBg = new Color32(188, 162, 126, 255);    // #BCA27E
        public static readonly Color SlotSelectedBg = new Color32(214, 186, 137, 255);  // #D6BA89
        public static readonly Color SlotHoverBg = new Color32(202, 176, 138, 255);     // #CAB08A
        public static readonly Color SlotSelectedGold = new Color32(255, 216, 84, 255); // #FFD854

        // Brass & Accents
        public static readonly Color HarvestGold = new Color32(229, 169, 59, 255);      // #E5A93B
        public static readonly Color BrassBright = new Color32(242, 191, 82, 255);      // #F2BF52
        public static readonly Color LeafGreen = new Color32(78, 154, 68, 255);         // #4E9A44
        public static readonly Color ToastForestGreen = new Color32(59, 94, 37, 255);   // #3B5E25
        public static readonly Color WarningRed = new Color32(201, 74, 56, 255);        // #C94A38
        public static readonly Color ToastCrimsonRed = new Color32(153, 40, 32, 255);   // #992820
        public static readonly Color WaterBlue = new Color32(29, 111, 165, 255);        // #1D6FA5
        public static readonly Color CloseRedButton = new Color32(200, 90, 59, 255);    // #C85A3B

        // Category Pill Badges
        public static readonly Color CategoryToolBg = new Color32(140, 123, 86, 255);   // #8C7B56 ("Alet")
        public static readonly Color CategoryCropBg = new Color32(106, 142, 63, 255);   // #6A8E3F ("Mahsul")
        public static readonly Color CategorySeedBg = new Color32(166, 123, 61, 255);   // #A67B3D ("Tohum")
        public static readonly Color CategoryResourceBg = new Color32(122, 101, 82, 255);// #7A6552 ("Malzeme")

        // Typography
        public static readonly Color TextOnDark = new Color32(255, 245, 220, 255);      // #FFF5DC
        public static readonly Color TextKeyGold = new Color32(242, 190, 107, 255);     // #F2BE6B
        public static readonly Color TextMutedOnDark = new Color32(214, 198, 174, 255);
        public static readonly Color TextOnParchment = new Color32(61, 36, 18, 255);    // #3D2412

        public static Color GetCategoryColor(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Tool: return CategoryToolBg;
                case ItemCategory.Crop: return CategoryCropBg;
                case ItemCategory.Seed: return CategorySeedBg;
                default: return CategoryResourceBg;
            }
        }
    }
}
