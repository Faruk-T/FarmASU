using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Single source of truth for Valley of Legacy's 6-chapter sequential story & level progression
    /// ("Miras Kalan Vadi" — Levels 1 through 6+):
    ///
    /// - Sv.1 (Bölüm 1: Miras Çiftlik): Wheat farming, basic fences/paths, Silo, Barn, Merchant, Order Board.
    /// - Sv.2 (Bölüm 2: Köy Fırını): Barley & Corn, Axe (chop trees -> Kalas), Blender Bakery (Bread),
    ///        Compost Barrel (Fertilizer), Lantern, Ring 1 Land Expansion.
    /// - Sv.3 (Bölüm 3: Kümes & Bahçe): Pickaxe (mine rocks -> Civata), Blender Feed Mill (Chicken Feed),
    ///        Chicken Coop + Rigged Animated Chickens (Eggs), Apple Tree, Cornbread & Apple Pie.
    /// - Sv.4 (Bölüm 4: Büyük Ahır): Tomato & Sugarcane, Blender Animal Barn (6 stalls) + Rigged Holstein Cows (Milk),
    ///        Cow Feed, Automatic Sprinkler, Ring 2 Land Expansion.
    /// - Sv.5 (Bölüm 5: Mandıra & Şeker): Blender Dairy (Cream & Butter), Blender Sugar Mill (Brown & White Sugar),
    ///        Cherry Tree, Cookies, Strawberry, Ring 3 Land Expansion.
    /// - Sv.6 (Bölüm 6: Vadinin Ustası): Cheese, Cherry Jam, Syrup, Sheep Feed, Wool, Ring 4 Foothills.
    /// </summary>
    public static class FarmStoryProgression
    {
        public static int CurrentLevel => FarmProgressionManager.Instance != null
            ? FarmProgressionManager.Instance.Level
            : 1;

        public static bool IsUnlocked(int requiredLevel)
        {
            if (GameTestMode.UnlimitedResources) return true;
            return CurrentLevel >= Mathf.Max(1, requiredLevel);
        }

        public static int GetChapterNumber(int level)
        {
            return Mathf.Clamp(level, 1, 6);
        }

        public static string GetChapterTitle(int level)
        {
            switch (Mathf.Clamp(level, 1, 6))
            {
                case 1: return "Miras Çiftlik";
                case 2: return "Köy Fırını & Balta";
                case 3: return "Kümes & Yem Değirmeni";
                case 4: return "Büyük Ahır & Süt";
                case 5: return "Mandıra & Şeker";
                default: return "Vadinin Ustası";
            }
        }

        public static string GetChapterTag(int level)
        {
            int ch = GetChapterNumber(level);
            return $"Bölüm {ch}: {GetChapterTitle(level)}";
        }

        /// <summary>
        /// Required Farm Level to purchase and place a building, animal, tree, gadget, or decor from BuildMenuUI ([B]).
        /// </summary>
        public static int GetBuildItemUnlockLevel(string buildId)
        {
            if (string.IsNullOrEmpty(buildId)) return 1;

            switch (buildId.ToLowerInvariant())
            {
                // Chapter 1 (Sv.1) — Starter farm essentials
                case "soil_plot":
                case "fence_post_single":
                case "corner_post":
                case "wood_fence":
                case "fence_gate_wood":
                case "fence_gate":
                case "stone_path_tile":
                case "stone_path":
                case "raised_garden_bed":
                case "farm_scarecrow":
                case "barn_custom":
                case "silo":
                case "merchant_shop":
                    return 1;

                // Chapter 2 (Sv.2) — Village Bakery, Compost, Beehive & Yard Lighting
                case "bakery":
                case "compost_barrel":
                case "bee_hive_custom":
                case "harvest_wheelbarrow":
                case "lantern_post_iron":
                case "lantern_post":
                case "stone_wall":
                    return 2;

                // Chapter 3 (Sv.3) — Feed Mill, Chicken Coop, Rigged Chickens & Rooster, Doghouse, Apple Orchard
                case "feed_mill":
                case "chicken_coop_custom":
                case "farm_chicken":
                case "farm_rooster":
                case "doghouse_custom":
                case "fruit_tree_apple":
                case "watering_trough":
                    return 3;

                // Chapter 4 (Sv.4) — Animal Barn, Rigged Holstein Cows, Custom Sheep & Automated Irrigation
                case "animal_barn_custom":
                case "farm_cow":
                case "farm_sheep":
                case "sprinkler_basic":
                    return 4;

                // Chapter 5 (Sv.5) — Dairy, Sugar Mill & Cherry Orchard
                case "dairy":
                case "sugar_mill":
                case "fruit_tree_cherry":
                    return 5;

                default:
                    return 1;
            }
        }

        /// <summary>
        /// Required Farm Level to purchase a seed, tool, or item from the Merchant Shop (ShopUI).
        /// </summary>
        public static int GetShopItemUnlockLevel(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 1;

            switch (itemId.ToLowerInvariant())
            {
                // Chapter 1 (Sv.1)
                case "soil_untilled":
                case "hoe":
                case "watering_can":
                case "scythe":
                case "wheat_seed_bag":
                case "apple":
                    return 1;

                // Chapter 2 (Sv.2) — New grains, Axe, and emergency Kalas/Civata construction materials
                case "barley_seed":
                case "corn_seed":
                case "axe":
                case "upgrade_plank":
                case "upgrade_bolt":
                    return 2;

                // Chapter 3 (Sv.3) — Pickaxe for clearing rocks & gathering bolts
                case "pickaxe":
                    return 3;

                // Chapter 4 (Sv.4) — Tomato & Sugarcane
                case "tomato_seed":
                case "sugarcane_seed":
                    return 4;

                // Chapter 5 (Sv.5) — Specialty fruit & Strawberry crop
                case "strawberry_seed":
                case "strawberry":
                    return 5;

                // Chapter 6 (Sv.6) — Master valley luxury good
                case "wool":
                    return 6;

                default:
                    return 1;
            }
        }

        /// <summary>
        /// Required Farm Level to plant a crop on a FarmSoilPlot.
        /// </summary>
        public static int GetCropUnlockLevel(string cropId, int fallbackLevel = 1)
        {
            if (string.IsNullOrEmpty(cropId)) return Mathf.Max(1, fallbackLevel);

            switch (cropId.ToLowerInvariant())
            {
                case "wheat": return 1;
                case "barley": return 2;
                case "corn": return 2;
                case "tomato": return 4;
                case "sugarcane": return 4;
                case "strawberry": return 5;
                default: return Mathf.Max(1, fallbackLevel);
            }
        }

        /// <summary>
        /// Required Farm Level for every Production Machine recipe (synchronized with building & ingredient unlocks).
        /// </summary>
        public static int GetRecipeUnlockLevel(string recipeId, int fallbackLevel = 1)
        {
            if (string.IsNullOrEmpty(recipeId)) return Mathf.Max(1, fallbackLevel);

            switch (recipeId.ToLowerInvariant())
            {
                // Chapter 2 (Sv.2) — Bakery opens with Bread
                case "bakery_bread": return 2;

                // Chapter 3 (Sv.3) — Feed Mill + Chicken Coop + Apple Tree
                case "feed_chicken": return 3;
                case "bakery_cornbread": return 3;
                case "bakery_apple_pie": return 3;

                // Chapter 4 (Sv.4) — Animal Barn + Holstein Cow
                case "feed_cow": return 4;

                // Chapter 5 (Sv.5) — Dairy + Sugar Mill + Cherry Tree
                case "dairy_cream": return 5;
                case "dairy_butter": return 5;
                case "sugar_brown": return 5;
                case "sugar_white": return 5;
                case "bakery_cookie": return 5;

                // Chapter 6 (Sv.6) — Master Gourmet Tier
                case "dairy_cheese": return 6;
                case "sugar_cherry_jam": return 6;
                case "sugar_syrup": return 6;
                case "feed_sheep": return 6;

                default: return Mathf.Max(1, fallbackLevel);
            }
        }

        public static string FormatLockedToast(string displayName, int requiredLevel)
        {
            return $"{displayName} — Seviye {requiredLevel} ({GetChapterTag(requiredLevel)}) ile açılır!";
        }
    }
}
