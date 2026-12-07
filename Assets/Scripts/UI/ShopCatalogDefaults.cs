using FarmASU.Inventory;

namespace FarmASU.UI
{
    /// <summary>
    /// Single source of truth for the merchant "SATIN AL" catalog (farming loop + a few flavor extras).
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
            ("strawberry", 40),
            ("wool", 110),
        };

        public static bool CatalogHasFarmingEssentials(ShopUI.ShopCatalogItem[] catalog)
        {
            if (catalog == null || catalog.Length == 0) return false;

            bool hasSoil = false;
            bool hasHoe = false;
            bool hasAxe = false;
            bool hasPickaxe = false;
            bool hasSeed = false;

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
            }

            return hasSoil && hasHoe && hasAxe && hasPickaxe && hasSeed;
        }

        public static ShopUI.ShopCatalogItem[] BuildFromDatabase(ItemDatabase database)
        {
            if (database == null) return new ShopUI.ShopCatalogItem[0];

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