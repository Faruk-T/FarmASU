#if UNITY_EDITOR
using System;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 1 automated verification tests (XP/Level progression, plot limit, real-time water-gated growth).
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Hay Day Phase 1 Tests
    /// </summary>
    public static class HayDayFarmingPhase1Tests
    {
        [MenuItem("Valley of Legacy/Tests/Run Hay Day Phase 1 Tests")]
        public static void RunAll()
        {
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            float prevSpeed = GameTestMode.GrowthSpeedMultiplier;
            GameTestMode.UnlimitedResources = false;
            GameTestMode.GrowthSpeedMultiplier = 1.0f;

            int passed = 0;
            int failed = 0;
            try
            {
                Run("Progression LevelUp & Plot Limit", TestProgressionLevelUp, ref passed, ref failed);
                Run("Real-Time Growth Requires Water", TestRealTimeGrowthRequiresWater, ref passed, ref failed);
                Run("Format Remaining Time (mm:ss)", TestFormatRemainingTime, ref passed, ref failed);
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
                GameTestMode.GrowthSpeedMultiplier = prevSpeed;
            }

            Debug.Log($"[HayDayPhase1Tests] Completed: {passed} passed, {failed} failed.");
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

        private static void TestProgressionLevelUp()
        {
            GameObject go = new GameObject("TestProgression");
            try
            {
                FarmProgressionManager prog = go.AddComponent<FarmProgressionManager>();
                AssertTrue(prog.Level == 1 && prog.MaxSoilPlots == 6, "Level 1 must allow 6 soil plots.");
                AssertTrue(prog.CanPlaceSoilPlot(5) && !prog.CanPlaceSoilPlot(6), "Plot cap at 6 must be enforced.");

                int reqLv1 = FarmProgressionManager.CalculateXPForNextLevel(1);
                prog.AddXP(reqLv1 + 5, showLevelUpToast: false);

                AssertTrue(prog.Level == 2, "Expected Level 2 after exceeding Lv1 XP.");
                AssertTrue(prog.CurrentXP == 5, "Expected 5 remainder XP.");
                AssertTrue(prog.MaxSoilPlots == 9, "Level 2 must allow 9 soil plots.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void TestRealTimeGrowthRequiresWater()
        {
            GameObject plotObj = new GameObject("TestPlot");
            CropDefinition crop = ScriptableObject.CreateInstance<CropDefinition>();
            ItemDefinition seed = ScriptableObject.CreateInstance<ItemDefinition>();
            ItemDefinition harvest = ScriptableObject.CreateInstance<ItemDefinition>();

            try
            {
                seed.Initialize("wheat_seed", "Buğday Tohumu", 99, null, null, ItemCategory.Seed);
                harvest.Initialize("wheat", "Buğday", 99, null, null, ItemCategory.Crop);
                crop.Initialize(
                    "wheat", "Buğday", seed, harvest,
                    growthDays: 2, minYield: 1, maxYield: 2,
                    requiresSickle: true, visualPrefab: null,
                    growthDurationSeconds: 120f, minSeedReturn: 1, maxSeedReturn: 2,
                    unlockLevel: 1, harvestXP: 2, waterSpeedMultiplier: 1.5f);

                FarmSoilPlot plot = plotObj.AddComponent<FarmSoilPlot>();
                plot.SetSoilState(SoilPlotState.TilledDry);
                plot.PlantCrop(crop);

                plot.AdvanceGrowth(60f);
                AssertTrue(plot.ElapsedGrowthSeconds < 0.01f, "Dry tilled soil must not grow.");

                plot.SetSoilState(SoilPlotState.TilledWet);
                plot.AdvanceGrowth(60f);
                AssertTrue(!plot.IsMature && Mathf.Abs(plot.GrowthProgress01 - 0.5f) < 0.02f, "Watered crop should be at 50% after 60s.");

                plot.AdvanceGrowth(60f);
                AssertTrue(plot.IsMature, "Watered crop should mature at 120s.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(plotObj);
                UnityEngine.Object.DestroyImmediate(crop);
                UnityEngine.Object.DestroyImmediate(seed);
                UnityEngine.Object.DestroyImmediate(harvest);
            }
        }

        private static void TestFormatRemainingTime()
        {
            AssertTrue(FarmSoilPlot.FormatRemainingTime(120f) == "02:00", "120s must format as 02:00.");
            AssertTrue(FarmSoilPlot.FormatRemainingTime(65f) == "01:05", "65s must format as 01:05.");
            AssertTrue(FarmSoilPlot.FormatRemainingTime(0f) == "00:00", "0s must format as 00:00.");
        }
    }
}
#endif
