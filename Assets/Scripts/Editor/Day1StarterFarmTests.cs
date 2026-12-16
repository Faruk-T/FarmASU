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
    /// Automated verification tests for Day-1 Starter Farm bootstrap, Pure Hay Day Gold Economy,
    /// and the 6-step StarterQuestManager onboarding progression & Save/Load persistence.
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Day-1 Starter Farm & Quest Tests
    /// </summary>
    public static class Day1StarterFarmTests
    {
        [MenuItem("Valley of Legacy/Tests/Run Day-1 Starter Farm & Quest Tests")]
        public static void RunAll()
        {
            int passed = 0;
            int failed = 0;

            Run("Pure Hay Day Real Economy Enabled By Default", TestRealEconomyDefault, ref passed, ref failed);
            Run("Starter Quest 6-Step Progression & Save/Load Restore", TestStarterQuestFlow, ref passed, ref failed);
            Run("Day-1 Starter Hotbar Loadout (Hoe, Watering Can, Scythe, 6x Wheat, 4x Soil)", TestStarterInventoryLoadout, ref passed, ref failed);

            Debug.Log($"[Day1StarterFarmTests] Completed: {passed} passed, {failed} failed.");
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

        private static void TestRealEconomyDefault()
        {
            AssertTrue(!GameTestMode.UnlimitedResources, "GameTestMode.UnlimitedResources must default to false for real Day-1 gameplay.");
            AssertTrue(StarterFarmBootstrap.StarterGoldAmount == 150, "Day-1 starter gold must be 150g.");
        }

        private static void TestStarterQuestFlow()
        {
            GameObject qObj = new GameObject("TestStarterQuestManager");
            try
            {
                StarterQuestManager qm = qObj.AddComponent<StarterQuestManager>();
                qm.ResetToStart();

                AssertTrue(qm.CurrentStep == StarterQuestStep.PlantFirstWheat, "Initial step must be PlantFirstWheat.");

                // Out-of-order events must NOT prematurely advance the active step
                qm.NotifyMerchantTrade();
                AssertTrue(qm.CurrentStep == StarterQuestStep.PlantFirstWheat, "Out-of-order trade must not skip PlantFirstWheat.");

                // Step 1: Plant wheat
                qm.NotifyCropPlanted("wheat");
                AssertTrue(qm.CurrentStep == StarterQuestStep.WaterFirstCrop, "Planting wheat must advance to WaterFirstCrop.");

                // Step 2: Water wheat
                qm.NotifyPlotWatered();
                AssertTrue(qm.CurrentStep == StarterQuestStep.HarvestFirstCrop, "Watering must advance to HarvestFirstCrop.");

                // Step 3: Harvest wheat
                qm.NotifyCropHarvested("wheat");
                AssertTrue(qm.CurrentStep == StarterQuestStep.PlaceFencesOrGate, "Harvesting must advance to PlaceFencesOrGate.");

                // Step 4: Place 2 fences/gates (test partial progress + Save/Load persistence!)
                qm.NotifyStructureBuilt("wood_fence");
                AssertTrue(qm.CurrentStep == StarterQuestStep.PlaceFencesOrGate && qm.CurrentProgress == 1,
                    "First fence must record 1/2 progress.");

                int savedStep = qm.CurrentStepIndex;
                int savedProg = qm.CurrentProgress;
                qm.ResetToStart();
                qm.LoadState(savedStep, savedProg);
                AssertTrue(qm.CurrentStep == StarterQuestStep.PlaceFencesOrGate && qm.CurrentProgress == 1,
                    "LoadState must restore exact saved step and partial progress.");

                qm.NotifyStructureBuilt("fence_gate_wood");
                AssertTrue(qm.CurrentStep == StarterQuestStep.VisitMerchant, "Second fence/gate must advance to VisitMerchant.");

                // Step 5: Trade at Merchant
                qm.NotifyMerchantTrade();
                AssertTrue(qm.CurrentStep == StarterQuestStep.CompleteFirstOrder, "Trading at Merchant must advance to CompleteFirstOrder.");

                // Step 6: Complete 1 Order on Order Board
                qm.NotifyOrderCompleted();
                AssertTrue(qm.CurrentStep == StarterQuestStep.BuildProductionMachine, "Completing 1st order must advance to BuildProductionMachine.");

                // Step 7: Build Bakery (Chapter 2)
                qm.NotifyStructureBuilt("bakery");
                AssertTrue(qm.CurrentStep == StarterQuestStep.BakeFirstBread, "Building bakery must advance to BakeFirstBread.");

                // Steps 8-9: Bake bread & expand/chop/compost
                qm.NotifyProductionCollected("bakery", "bread");
                AssertTrue(qm.CurrentStep == StarterQuestStep.ExpandOrCompost, "Baking bread must advance to ExpandOrCompost.");
                qm.NotifyLandExpanded();
                AssertTrue(qm.CurrentStep == StarterQuestStep.BuildFeedMill, "Expanding land must advance to Chapter 3 BuildFeedMill.");

                // Steps 10-13: Feed Mill -> Chicken Coop -> Chicken -> Egg (Chapter 3)
                qm.NotifyStructureBuilt("feed_mill");
                qm.NotifyStructureBuilt("chicken_coop_custom");
                qm.NotifyStructureBuilt("farm_chicken");
                qm.NotifyAnimalProductCollected("egg");
                AssertTrue(qm.CurrentStep == StarterQuestStep.BuildAnimalBarn, "Collecting egg must advance to Chapter 4 BuildAnimalBarn.");

                // Steps 14-16: Animal Barn -> Cow -> Sprinkler/Milk (Chapter 4)
                qm.NotifyStructureBuilt("animal_barn_custom");
                qm.NotifyStructureBuilt("farm_cow");
                qm.NotifyStructureBuilt("sprinkler_basic");
                AssertTrue(qm.CurrentStep == StarterQuestStep.BuildDairy, "Placing sprinkler must advance to Chapter 5 BuildDairy.");

                // Steps 17-18: Dairy -> Sugar Mill (Chapter 5 Finale)
                qm.NotifyStructureBuilt("dairy");
                qm.NotifyStructureBuilt("sugar_mill");
                AssertTrue(qm.IsAllCompleted, "Building Sugar Mill must complete all 18 story quests.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(qObj);
            }
        }

        private static void TestStarterInventoryLoadout()
        {
            GameObject invObj = new GameObject("TestStarterInventory");
            try
            {
                InventoryController inv = invObj.AddComponent<InventoryController>();
                inv.EnsureCapacity(InventoryState.DefaultCapacity);

                StarterFarmBootstrap.PopulateDay1Inventory(inv, null);

                AssertTrue(inv.CountItem(FarmSoilPlot.HoeItemId) == 1, "Starter Hotbar must include 1 Hoe.");
                AssertTrue(inv.CountItem(FarmSoilPlot.WateringCanItemId) == 1, "Starter Hotbar must include 1 Watering Can.");
                AssertTrue(inv.CountItem(FarmSoilPlot.SickleItemId) == 1, "Starter Hotbar must include 1 Scythe.");
                AssertTrue(inv.CountItem("wheat_seed_bag") == StarterFarmBootstrap.StarterWheatSeeds,
                    $"Starter Hotbar must include {StarterFarmBootstrap.StarterWheatSeeds} wheat seed bags.");
                AssertTrue(inv.CountItem(SoilPlotPlacer.DrySoilItemId) == StarterFarmBootstrap.StarterExtraSoil,
                    $"Starter Hotbar must include {StarterFarmBootstrap.StarterExtraSoil} extra dry soil items.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(invObj);
            }
        }
    }
}
#endif
