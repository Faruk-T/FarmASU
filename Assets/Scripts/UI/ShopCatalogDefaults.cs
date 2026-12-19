using FarmASU.Farming;
using FarmASU.Inventory;

namespace FarmASU.UI
{
    /// <summary>
    /// Single source of truth for the merchant "SATIN AL" catalog (farming loop + essential materials & energy snack).
    /// </summary>
    public static class ShopCatalogDefaults
    {
        public static readonly (string ItemId, int BuyPrice)[] BuyEntries =
        {
            ("soil_untilled", 15),
            ("hoe", 40),
            ("watering_can", 60),
            ("scythe", 50),
            ("axe", 60),
            ("pickaxe", 75),
            ("wheat_seed_bag", 10),
            ("barley_seed", 12),
            ("corn_seed", 18),
            ("tomato_seed", 20),
            ("sugarcane_seed", 22),
            ("strawberry_seed", 26),
            ("apple", 28),
            ("upgrade_plank", 45),
            ("upgrade_bolt", 65),
        };

        public static bool CatalogHasFarmingEssentials(ShopUI.ShopCatalogItem[] catalog)
        {
            if (catalog == null || catalog.Length == 0) return false;

            bool hasSoil = false;
            bool hasHoe = false;
            bool hasAxe = false;
            bool hasPickaxe = false;
            bool hasSeed = false;
            bool hasApple = false;
            bool hasPlank = false;
            bool hasBolt = false;
            bool hasWool = false;

            for (int i = 0; i < catalog.Length; i++)
            {
                ShopUI.ShopCatalogItem entry = catalog[i];
                if (entry?.Item == null) continue;
                string id = entry.Item.Id;
                if (id == "soil_untilled") hasSoil = true;
                if (id == "hoe") hasHoe = true;
                if (id == "axe") hasAxe = true;
                if (id == "pickaxe") hasPickaxe = true;
                if (id == "wheat_seed_bag" || id == "barley_seed") hasSeed = true;
                if (id == "apple") hasApple = true;
                if (id == FarmStorageManager.PlankItemId) hasPlank = true;
                if (id == FarmStorageManager.BoltItemId) hasBolt = true;
                if (id == "wool") hasWool = true;
            }

            return hasSoil && hasHoe && hasAxe && hasPickaxe && hasSeed && hasApple && hasPlank && hasBolt && !hasWool;
        }

        public static ShopUI.ShopCatalogItem[] BuildFromDatabase(ItemDatabase database)
        {
            if (database == null) return new ShopUI.ShopCatalogItem[0];

            FruitTreeCatalog.EnsureFruitItemsRegistered(database);
            StrawberryCropCatalog.EnsureRegistered(null, database);

            var list = new System.Collections.Generic.List<ShopUI.ShopCatalogItem>(BuyEntries.Length);
            for (int i = 0; i < BuyEntries.Length; i++)
            {
                (string itemId, int price) = BuyEntries[i];
                ItemDefinition def = database.GetItem(itemId);
                if (def == null) continue;

                list.Add(new ShopUI.ShopCatalogItem { Item = def, BuyPrice = price });
            }

            return list.ToArray();
        }
    }
}