#if UNITY_EDITOR
using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Production;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 4 automated verification tests (Bakery, Dairy, Sugar Mill runtime catalog & multi-stage chain).
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Hay Day Phase 4 Tests
    /// </summary>
    public static class HayDayFarmingPhase4Tests
    {
        [MenuItem("Valley of Legacy/Tests/Run Hay Day Phase 4 Tests")]
        public static void RunAll()
        {
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            GameTestMode.UnlimitedResources = false;

            int passed = 0;
            int failed = 0;
            try
            {
                Run("ProductionMachineCatalog Resolves Bakery, Dairy, SugarMill", TestCatalogRecipes, ref passed, ref failed);
                Run("Bakery Multi-Ingredient Chain (Wheat + Egg + Brown Sugar -> Cookie)", TestBakeryChain, ref passed, ref failed);
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
            }

            Debug.Log($"[HayDayPhase4Tests] Completed: {passed} passed, {failed} failed.");
        }

        private static void Run(string name, Action test, ref int passed, ref int failed)
        {
            try
            {
                test();
                passed++;
                Debug.Log($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void TestCatalogRecipes()
        {
            ProductionRecipeDefinition[] bakery = ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.BakeryId);
            ProductionRecipeDefinition[] dairy = ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.DairyId);
            ProductionRecipeDefinition[] sugar = ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.SugarMillId);

            AssertTrue(bakery.Length >= 3, "Bakery must resolve at least 3 recipes.");
            AssertTrue(dairy.Length >= 3, "Dairy must resolve at least 3 recipes.");
            AssertTrue(sugar.Length >= 3, "Sugar Mill must resolve at least 3 recipes.");
        }

        private static void TestBakeryChain()
        {
            GameObject sugarObj = new GameObject("TestSugarMill");
            GameObject bakeryObj = new GameObject("TestBakery");
            GameObject storageObj = new GameObject("TestStorage");
            GameObject progObj = new GameObject("TestProg");

            try
            {
                FarmProgressionManager prog = progObj.AddComponent<FarmProgressionManager>();
                prog.LoadState(4, 0);

                FarmStorageManager storage = storageObj.AddComponent<FarmStorageManager>();
                storage.TryDeposit(FarmStorageKind.Silo, "sugarcane", 1);
                storage.TryDeposit(FarmStorageKind.Silo, "wheat", 2);
                storage.TryDeposit(FarmStorageKind.Barn, "egg", 2);

                ProductionMachine sugarMill = sugarObj.AddComponent<ProductionMachine>();
                ProductionMachineCatalog.ConfigureMachine(sugarMill, ProductionMachineCatalog.SugarMillId);

                // Step 1: Sugarcane -> Brown Sugar
                AssertTrue(sugarMill.TryEnqueueRecipe(sugarMill.Recipes[0], null, storage, out _), "Brown sugar enqueue must succeed.");
                sugarMill.AdvanceProduction(sugarMill.Recipes[0].DurationSeconds);
                AssertTrue(sugarMill.CollectAllReadyOutputs(null) == 1, "Should collect 1 brown sugar into Barn.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, "brown_sugar") == 1, "Barn must contain 1 brown_sugar.");

                // Step 2: Wheat + Egg + Brown Sugar -> Cookie
                ProductionMachine bakery = bakeryObj.AddComponent<ProductionMachine>();
                ProductionMachineCatalog.ConfigureMachine(bakery, ProductionMachineCatalog.BakeryId);

                ProductionRecipeDefinition cookieRec = bakery.Recipes[2];
                AssertTrue(bakery.TryEnqueueRecipe(cookieRec, null, storage, out _), "Cookie enqueue must succeed using Brown Sugar from Barn.");
                bakery.AdvanceProduction(cookieRec.DurationSeconds);
                AssertTrue(bakery.CollectAllReadyOutputs(null) == 1, "Should collect 1 cookie.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, "cookie") == 1, "Barn must contain 1 cookie.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(sugarObj);
                UnityEngine.Object.DestroyImmediate(bakeryObj);
                UnityEngine.Object.DestroyImmediate(storageObj);
                UnityEngine.Object.DestroyImmediate(progObj);
            }
        }
    }
}
#endif
