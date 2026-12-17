#if UNITY_EDITOR
using System;
using FarmASU.Core;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.Production;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 3 automated verification tests (Feed Mill production queue & Animal Pen feed/produce/collect loop).
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Hay Day Phase 3 Tests
    /// </summary>
    public static class HayDayFarmingPhase3Tests
    {
        [MenuItem("Valley of Legacy/Tests/Run Hay Day Phase 3 Tests")]
        public static void RunAll()
        {
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            GameTestMode.UnlimitedResources = false;

            int passed = 0;
            int failed = 0;
            try
            {
                Run("Feed Mill Queue Enqueue, Spillover & Collect", TestFeedMillQueue, ref passed, ref failed);
                Run("Animal Pen Bulk Feed -> Produce -> Collect Cycle", TestAnimalPenCycle, ref passed, ref failed);
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
            }

            Debug.Log($"[HayDayPhase3Tests] Completed: {passed} passed, {failed} failed.");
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

        private static void TestFeedMillQueue()
        {
            GameObject millObj = new GameObject("TestFeedMill");
            GameObject storageObj = new GameObject("TestStorage");
            ItemDefinition feedOut = ScriptableObject.CreateInstance<ItemDefinition>();
            ProductionRecipeDefinition recipe = ScriptableObject.CreateInstance<ProductionRecipeDefinition>();

            try
            {
                feedOut.Initialize("feed_chicken", "Tavuk Yemi", 99, null, null, ItemCategory.Feed);
                recipe.Initialize(
                    "rec_chicken_feed", "Tavuk Yemi",
                    new[] { new RecipeIngredient("wheat", "Buğday", 2) },
                    feedOut, 3, durationSeconds: 60f, unlockLevel: 1, completionXP: 3);

                FarmStorageManager storage = storageObj.AddComponent<FarmStorageManager>();
                storage.TryDeposit(FarmStorageKind.Silo, "wheat", 4);

                ProductionMachine mill = millObj.AddComponent<ProductionMachine>();
                mill.Configure("feed_mill", "Yem Değirmeni", new[] { recipe }, initialSlots: 2, maxSlots: 4);

                AssertTrue(mill.TryEnqueueRecipe(recipe, null, storage, out _), "First enqueue must succeed.");
                AssertTrue(mill.TryEnqueueRecipe(recipe, null, storage, out _), "Second enqueue must succeed.");
                AssertTrue(!mill.TryEnqueueRecipe(recipe, null, storage, out _), "Third enqueue must fail (queue full 2/2).");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Silo, "wheat") == 0, "4 wheat should be consumed.");

                // Advance 90s -> Job 1 finishes (60s), Job 2 is 30s/60s done
                mill.AdvanceProduction(90f);
                AssertTrue(mill.ReadyOutputs.Count == 1, "Job 1 should be ready.");
                AssertTrue(mill.Queue.Count == 1, "Job 2 should still be active.");

                // Finish Job 2
                mill.AdvanceProduction(30f);
                AssertTrue(mill.ReadyOutputs.Count == 2 && mill.Queue.Count == 0, "Both jobs should be ready.");

                int collected = mill.CollectAllReadyOutputs(null);
                AssertTrue(collected == 6, "Should collect 6 chicken feed (2x3) into Barn.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, "feed_chicken") == 6, "Barn must hold 6 chicken feed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(millObj);
                UnityEngine.Object.DestroyImmediate(storageObj);
                UnityEngine.Object.DestroyImmediate(feedOut);
                UnityEngine.Object.DestroyImmediate(recipe);
            }
        }

        private static void TestAnimalPenCycle()
        {
            GameObject penObj = new GameObject("TestPen");
            GameObject storageObj = new GameObject("TestStorage");
            ItemDefinition feed = ScriptableObject.CreateInstance<ItemDefinition>();
            ItemDefinition egg = ScriptableObject.CreateInstance<ItemDefinition>();
            AnimalDefinition chicken = ScriptableObject.CreateInstance<AnimalDefinition>();

            try
            {
                feed.Initialize("feed_chicken", "Tavuk Yemi", 99, null, null, ItemCategory.Feed);
                egg.Initialize("egg", "Yumurta", 99, null, null, ItemCategory.AnimalProduct);
                chicken.Initialize("chicken", "Tavuk", "Tavuk Kümesi", feed, egg, 180f, 2, 6, 1, 1);

                FarmStorageManager storage = storageObj.AddComponent<FarmStorageManager>();
                storage.TryDeposit(FarmStorageKind.Barn, "feed_chicken", 2);

                FarmAnimalPen pen = penObj.AddComponent<FarmAnimalPen>();
                pen.Configure(chicken, 4);

                AssertTrue(pen.HungryCount == 4, "All 4 chickens should start hungry.");

                int fed = pen.FeedAllHungry(null, storage);
                AssertTrue(fed == 2, "Only 2 chickens should be fed with 2 feed.");
                AssertTrue(pen.ProducingCount == 2 && pen.HungryCount == 2, "Expected 2 producing, 2 hungry.");

                pen.AdvanceProduction(180f);
                AssertTrue(pen.ReadyCount == 2, "2 chickens should be ready to collect.");

                int collected = pen.CollectAllReady(null, storage);
                AssertTrue(collected == 2, "Should collect 2 eggs.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, "egg") == 2, "Barn should hold 2 eggs.");
                AssertTrue(pen.HungryCount == 4 && pen.ReadyCount == 0, "Collected chickens should return to Hungry.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(penObj);
                UnityEngine.Object.DestroyImmediate(storageObj);
                UnityEngine.Object.DestroyImmediate(feed);
                UnityEngine.Object.DestroyImmediate(egg);
                UnityEngine.Object.DestroyImmediate(chicken);
            }
        }
    }
}
#endif
