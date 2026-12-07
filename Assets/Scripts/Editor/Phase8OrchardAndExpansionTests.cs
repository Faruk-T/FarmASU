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
        [MenuItem("FarmASU/Tests/Run Phase 8 Orchard & Land Expansion Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            RunTest("FruitItems_RegisteredAndStorageClassified", TestFruitItemsAndStorage, ref passed, ref failed);
            RunTest("FruitTree_GrowthHarvestWitherPruneCycle", TestFruitTreeLifecycle, ref passed, ref failed);
            RunTest("FruitRecipes_BakeryApplePieAndSugarCherryJam", TestFruitRecipes, ref passed, ref failed);
            RunTest("LandExpansion_LockCheckPurchaseAndSaveRoundTrip", TestLandExpansionZones, ref passed, ref failed);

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

                int baseLimit = prog.MaxSoilPlots;
                Assert(LandExpansionManager.TryGetDefinition("east_orchard", out LandExpansionZoneDef east), "east_orchard zone must exist.");
                Assert(mgr.IsPositionInLockedZone(east.Center, out _), "Locked zone center must be reported as locked.");
                Assert(!mgr.IsPositionInLockedZone(Vector3.zero, out _), "Starter spawn center must NOT be locked.");

                Assert(mgr.TryPurchaseZone("east_orchard", spawnBonusTree: false), "Purchasing east_orchard should succeed.");
                Assert(mgr.IsZoneUnlocked("east_orchard"), "east_orchard must now be unlocked.");
                Assert(!mgr.IsPositionInLockedZone(east.Center, out _), "Unlocked zone center must no longer be locked.");
                Assert(prog.MaxSoilPlots == baseLimit + east.BonusSoilPlots, "MaxSoilPlots must increase by zone bonus.");

                string[] exported = mgr.ExportUnlockedZones();
                mgr.ResetForNewGame();
                Assert(!mgr.IsZoneUnlocked("east_orchard"), "Reset must re-lock zone.");
                mgr.LoadUnlockedZones(exported);
                Assert(mgr.IsZoneUnlocked("east_orchard"), "LoadUnlockedZones must restore saved unlocked zone.");
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
                UnityEngine.Object.DestroyImmediate(mgrGo);
                UnityEngine.Object.DestroyImmediate(progGo);
            }
        }
    }
}
#endif
