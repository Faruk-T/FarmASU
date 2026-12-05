namespace FarmASU.Core
{
    /// <summary>
    /// Playtest convenience: free wood/stone/wheat, crafting ingredients, watering charges, and high gold.
    /// Inventory items consumed by placement (e.g. soil_untilled) are always required — never bypassed here.
    /// </summary>
    public static class GameTestMode
    {
        public static bool UnlimitedResources = true;

        /// <summary>
        /// Real-time growth speed multiplier for Hay Day-style timers (1.0 = normal speed).
        /// Increase (e.g. 5f or 10f) during quick playtests.
        /// </summary>
        public static float GrowthSpeedMultiplier = 1.0f;

        /// <summary>True when build/craft material checks (not inventory placement items) can be skipped.</summary>
        public static bool FreeBuildAndCraftMaterials => UnlimitedResources;
    }
}
