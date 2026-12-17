#if UNITY_EDITOR
using System;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Production;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 8 Automated EditMode Tests:
    /// Verifies Fruit Trees (Apple & Cherry), Silo/Barn item classification, Fruit Production Recipes
    /// (Elmalı Turta & Kiraz Reçeli), and Land Expansion Zones (lock bounds, capacity increase, Save/Load).
    /// </summary>
    public static class Phase8OrchardAndExpansionTests
    {
        [MenuItem("Valley of Legacy/Tests/Run Phase 8 Orchard & Land Expansion Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            RunTest("FruitItems_RegisteredAndStorageClassified", TestFruitItemsAndStorage, ref passed, ref failed);
            RunTest("FruitTree_GrowthHarvestWitherPruneCycle", TestFruitTreeLifecycle, ref passed, ref failed);
            RunTest("FruitRecipes_BakeryApplePieAndSugarCherryJam", TestFruitRecipes, ref passed, ref failed);
            RunTest("LandExpansion_DoubleRing32TilesAndAdjacency", TestLandExpansionZones, ref passed, ref failed);
            RunTest("ClearableNature_LockedGateAxePlankAndShopTools", TestClearableNatureAndShopTools, ref passed, ref failed);

            Debug.Log($"[Phase8Tests] Completed: {passed} passed, {failed} failed.");
        }

        private static void RunTest(string name, Action testAction, ref int passed, ref int failed)
        {
            try
            {
                testAction();
                passed++;
                Debug.Log($"[Phase8Tests] PASS: {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"[Phase8Tests] FAIL: {name} -> {ex.Message}");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void TestFruitItemsAndStorage()
        {
            ItemDatabase db = ScriptableObject.CreateInstance<ItemDatabase>();
            try
            {
                FruitTreeCatalog.EnsureFruitItemsRegistered(db);

                ItemDefinition apple = db.GetItem(FruitTreeCatalog.AppleItemId);
                ItemDefinition cherry = db.GetItem(FruitTreeCatalog.CherryItemId);
                ItemDefinition pie = db.GetItem(FruitTreeCatalog.ApplePieItemId);
                ItemDefinition jam = db.GetItem(FruitTreeCatalog.CherryJamItemId);

                Assert(apple != null && apple.Category == ItemCategory.Crop, "Apple must be registered as Crop.");
                Assert(cherry != null && cherry.Category == ItemCategory.Crop, "Cherry must be registered as Crop.");
                Assert(pie != null && pie.Category == ItemCategory.ProcessedGood, "Apple Pie must be registered as ProcessedGood.");
                Assert(jam != null && jam.Category == ItemCategory.ProcessedGood, "Cherry Jam must be registered as ProcessedGood.");

                Assert(FarmStorageManager.GetPreferredStorage(apple) == FarmStorageKind.Silo, "Apple must go to Silo.");
                Assert(FarmStorageManager.GetPreferredStorage(cherry) == FarmStorageKind.Silo, "Cherry must go to Silo.");
                Assert(FarmStorageManager.GetPreferredStorage(pie) == FarmStorageKind.Barn, "Apple Pie must go to Barn.");
                Assert(FarmStorageManager.GetPreferredStorage(jam) == FarmStorageKind.Barn, "Cherry Jam must go to Barn.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(db);
            }
        }

        private static void TestFruitTreeLifecycle()
        {
            GameObject storageGo = new GameObject("TestStorage_P8");
            GameObject treeGo = FruitTreeCatalog.BuildStylizedFruitTreeModel(FruitTreeCatalog.AppleTreeId, "TestAppleTree");
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            float prevMult = GameTestMode.GrowthSpeedMultiplier;
            GameTestMode.UnlimitedResources = true;
            GameTestMode.GrowthSpeedMultiplier = 1f;

            try
            {
                FarmStorageManager storage = storageGo.AddComponent<FarmStorageManager>();
                FruitTreePlot tree = treeGo.AddComponent<FruitTreePlot>();
                tree.Configure(FruitTreeCatalog.AppleTreeId, resetState: true);

                Assert(tree.Stage == FruitTreeStage.Sapling, "Newly planted tree must start as Sapling.");
                tree.AdvanceGrowth(90f);
                Assert(tree.Stage == FruitTreeStage.Growing, "At 50% duration tree must enter Growing stage.");
                tree.AdvanceGrowth(100f);
                Assert(tree.Stage == FruitTreeStage.FruitReady, "At full duration tree must enter FruitReady stage.");

                int harvests = FruitTreeCatalog.AppleTreeSpec.MaxHarvestsBeforePrune;
                for (int i = 0; i < harvests; i++)
                {
                    Assert(tree.TryHarvest(), $"Harvest #{i + 1} should succeed.");
                    if (i < harvests - 1)
                    {
                        Assert(tree.Stage == FruitTreeStage.Growing, "Tree should return to Growing after harvest.");
                        tree.AdvanceGrowth(200f);
                        Assert(tree.Stage == FruitTreeStage.FruitReady, "Tree should ripen again after regrow.");
                    }
                }

                Assert(tree.Stage == FruitTreeStage.Withered, "Tree must become Withered after max harvests.");
                int storedApples = storage.GetItemCount(FarmStorageKind.Silo, FruitTreeCatalog.AppleItemId);
                Assert(storedApples == harvests * FruitTreeCatalog.AppleTreeSpec.HarvestYield,
                    $"Expected {harvests * FruitTreeCatalog.AppleTreeSpec.HarvestYield} apples in Silo, got {storedApples}.");

                Assert(tree.TryPruneAndRevive(), "Pruning withered tree should succeed.");
                Assert(tree.Stage == FruitTreeStage.Growing && tree.RemainingHarvests == harvests,
                    "Pruned tree must revive to Growing with full remaining harvests.");
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
                GameTestMode.GrowthSpeedMultiplier = prevMult;
                UnityEngine.Object.DestroyImmediate(treeGo);
                UnityEngine.Object.DestroyImmediate(storageGo);
            }
        }

        private static void TestFruitRecipes()
        {
            ItemDatabase db = ScriptableObject.CreateInstance<ItemDatabase>();
            try
            {
                ProductionRecipeDefinition[] bakeryRecipes = ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.BakeryId, db);
                ProductionRecipeDefinition[] sugarRecipes = ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.SugarMillId, db);

                bool hasApplePie = false;
                for (int i = 0; i < bakeryRecipes.Length; i++)
                {
                    if (bakeryRecipes[i] != null && bakeryRecipes[i].RecipeId == "bakery_apple_pie") hasApplePie = true;
                }

                bool hasCherryJam = false;
                for (int i = 0; i < sugarRecipes.Length; i++)
                {
                    if (sugarRecipes[i] != null && sugarRecipes[i].RecipeId == "sugar_cherry_jam") hasCherryJam = true;
                }

                Assert(hasApplePie, "Bakery must include 'bakery_apple_pie' (Elmalı Turta).");
                Assert(hasCherryJam, "Sugar Mill must include 'sugar_cherry_jam' (Kiraz Reçeli).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(db);
            }
        }

        private static void TestLandExpansionZones()
        {
            GameObject mgrGo = new GameObject("TestLandExpansion_P8");
            GameObject progGo = new GameObject("TestProg_P8");
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            GameTestMode.UnlimitedResources = true;

            try
            {
                FarmProgressionManager prog = progGo.AddComponent<FarmProgressionManager>();
                LandExpansionManager mgr = mgrGo.AddComponent<LandExpansionManager>();
                mgr.ResetForNewGame();

                Assert(mgr.TotalZoneCount == 96, $"Expected 96 4-ring expansion squares, got {mgr.TotalZoneCount}.");

                int baseLimit = prog.MaxSoilPlots;
                Assert(LandExpansionManager.TryGetDefinition("east_orchard", out LandExpansionZoneDef east1), "Ring 1 east_orchard zone must exist.");
                Assert(LandExpansionManager.TryGetDefinition("tile_3_0", out LandExpansionZoneDef east2), "Ring 2 tile_3_0 must exist.");
                Assert(LandExpansionManager.TryGetDefinition("tile_4_0", out LandExpansionZoneDef east3), "Ring 3 tile_4_0 must exist.");
                Assert(LandExpansionManager.TryGetDefinition("tile_5_0", out LandExpansionZoneDef east4), "Ring 4 tile_5_0 must exist.");

                Assert(mgr.IsPositionInLockedZone(east1.Center, out _), "Locked zone center must be reported as locked.");
                Assert(!mgr.IsPositionInLockedZone(Vector3.zero, out _), "Starter spawn center must NOT be locked.");
                Assert(mgr.IsBarrierCurrentlyVisible("east_orchard"), "Ring 1 barrier must be visible at start.");
                Assert(!mgr.IsBarrierCurrentlyVisible("tile_3_0"), "Ring 2 barrier must stay hidden before Ring 1 unlock.");
                Assert(!mgr.IsBarrierCurrentlyVisible("tile_4_0"), "Ring 3 barrier must stay hidden before Ring 2 unlock.");
                Assert(!mgr.IsBarrierCurrentlyVisible("tile_5_0"), "Ring 4 barrier must stay hidden before Ring 3 unlock.");

                // Unlock 1 -> reveals 2
                Assert(mgr.TryPurchaseZone("east_orchard", spawnBonusTree: false), "Purchasing Ring 1 east_orchard should succeed.");
                Assert(mgr.IsZoneUnlocked("east_orchard"), "east_orchard must now be unlocked.");
                Assert(mgr.IsBarrierCurrentlyVisible("tile_3_0"), "Ring 2 tile_3_0 barrier MUST appear once east_orchard is unlocked.");
                Assert(!mgr.IsBarrierCurrentlyVisible("tile_4_0"), "Ring 3 tile_4_0 barrier must stay hidden until Ring 2 is unlocked.");
                Assert(prog.MaxSoilPlots == baseLimit + east1.BonusSoilPlots, "MaxSoilPlots must increase by Ring 1 zone bonus.");

                // Unlock 2 -> reveals 3!
                Assert(mgr.TryPurchaseZone("tile_3_0", spawnBonusTree: false), "Purchasing Ring 2 tile_3_0 should succeed.");
                Assert(mgr.IsBarrierCurrentlyVisible("tile_4_0"), "Ring 3 tile_4_0 barrier MUST appear once Ring 2 is unlocked.");
                Assert(!mgr.IsBarrierCurrentlyVisible("tile_5_0"), "Ring 4 tile_5_0 barrier must stay hidden until Ring 3 is unlocked.");

                // Unlock 3 -> reveals 4!
                Assert(mgr.TryPurchaseZone("tile_4_0", spawnBonusTree: false), "Purchasing Ring 3 tile_4_0 should succeed.");
                Assert(mgr.IsBarrierCurrentlyVisible("tile_5_0"), "Ring 4 tile_5_0 barrier MUST appear once Ring 3 is unlocked.");

                Assert(!mgr.IsPositionInLockedZone(east1.Center, out _), "Unlocked zone center must no longer be locked.");
                Assert(mgr.IsPositionInLockedZone(east4.Center, out _), "Still-locked Ring 4 tile must remain blocked.");

                string[] exported = mgr.ExportUnlockedZones();
                mgr.ResetForNewGame();
                Assert(!mgr.IsZoneUnlocked("east_orchard"), "Reset must re-lock zone.");
                mgr.LoadUnlockedZones(exported);
                Assert(mgr.IsZoneUnlocked("east_orchard") && mgr.IsZoneUnlocked("tile_4_0"), "LoadUnlockedZones must restore saved unlocked zones.");
                Assert(mgr.IsBarrierCurrentlyVisible("tile_5_0"), "Ring 4 frontier barrier must be visible after reload.");
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
                UnityEngine.Object.DestroyImmediate(mgrGo);
                UnityEngine.Object.DestroyImmediate(progGo);
            }
        }

        private static void TestClearableNatureAndShopTools()
        {
            GameObject mgrGo = new GameObject("TestLand_NatureP8");
            GameObject storageGo = new GameObject("TestStorage_NatureP8");
            GameObject treeGo = new GameObject("TestWildTree_P8");
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            GameTestMode.UnlimitedResources = true;

            try
            {
                // Verify Axe & Pickaxe are in Merchant Shop defaults
                bool hasAxe = false;
                bool hasPickaxe = false;
                for (int i = 0; i < FarmASU.UI.ShopCatalogDefaults.BuyEntries.Length; i++)
                {
                    string id = FarmASU.UI.ShopCatalogDefaults.BuyEntries[i].ItemId;
                    if (id == "axe") hasAxe = true;
                    if (id == "pickaxe") hasPickaxe = true;
                }
                Assert(hasAxe && hasPickaxe, "Merchant Shop defaults must include both axe and pickaxe.");

                LandExpansionManager mgr = mgrGo.AddComponent<LandExpansionManager>();
                mgr.ResetForNewGame();
                FarmStorageManager storage = storageGo.AddComponent<FarmStorageManager>();

                Assert(LandExpansionManager.TryGetDefinition("east_orchard", out LandExpansionZoneDef east), "east_orchard must exist.");
                treeGo.transform.position = east.Center;
                ClearableNatureNode node = treeGo.AddComponent<ClearableNatureNode>();
                node.Configure("wild_tree_test", NatureNodeKind.Tree);

                Assert(node.IsInsideLockedExpansion(out _), "Wild tree inside locked square must be blocked.");
                mgr.TryPurchaseZone("east_orchard", spawnBonusTree: false);
                Assert(!node.IsInsideLockedExpansion(out _), "Wild tree must become clearable after unlocking its square.");

                Assert(node.ClearAndGrantReward(null, -1), "Clearing tree must succeed.");
                Assert(storage.GetItemCount(FarmStorageKind.Barn, FarmStorageManager.PlankItemId) == 1,
                    "Clearing a tree must deposit 1x Kalas (upgrade_plank) into Barn.");
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
                if (treeGo != null) UnityEngine.Object.DestroyImmediate(treeGo);
                UnityEngine.Object.DestroyImmediate(storageGo);
                UnityEngine.Object.DestroyImmediate(mgrGo);
            }
        }
    }
}
#endif
