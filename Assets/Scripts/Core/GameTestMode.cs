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
    }
}
