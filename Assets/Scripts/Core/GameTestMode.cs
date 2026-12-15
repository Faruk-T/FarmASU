using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Playtest convenience flags. Defaults to real Day-1 Hay Day gameplay economy (UnlimitedResources = false).
    /// Flip UnlimitedResources = true only for sandbox/creative testing.
    /// </summary>
    public static class GameTestMode
    {
        public static bool UnlimitedResources = false;

        /// <summary>
        /// Real-time growth speed multiplier for Hay Day-style timers (1.0 = normal speed).
        /// Increase (e.g. 5f or 10f) during quick playtests.
        /// </summary>
        public static float GrowthSpeedMultiplier = 1.0f;

        /// <summary>True when build/craft material checks (not inventory placement items) can be skipped.</summary>
        public static bool FreeBuildAndCraftMaterials => UnlimitedResources;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticDefaults()
        {
            UnlimitedResources = false;
            GrowthSpeedMultiplier = 1.0f;
        }
    }
}
