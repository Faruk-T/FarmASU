namespace FarmASU.Core
{
    /// <summary>
    /// Global toggle for development & playtest convenience.
    /// While UnlimitedResources is true, Gold, Build materials, Crafting ingredients,
    /// Soil plots, Seeds, and Watering Can charges never run out.
    /// </summary>
    public static class GameTestMode
    {
        public static bool UnlimitedResources = true;

        /// <summary>
        /// Real-time growth speed multiplier for Hay Day-style timers (1.0 = normal speed).
        /// Increase (e.g. 5f or 10f) during quick playtests.
        /// </summary>
        public static float GrowthSpeedMultiplier = 1.0f;
    }
}
