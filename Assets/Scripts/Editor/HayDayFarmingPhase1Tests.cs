using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using NUnit.Framework;
using UnityEngine;

namespace FarmASU.Editor.Tests
{
    public class HayDayFarmingPhase1Tests
    {
        private bool _prevUnlimited;
        private float _prevSpeed;

        [SetUp]
        public void SetUp()
        {
            _prevUnlimited = GameTestMode.UnlimitedResources;
            _prevSpeed = GameTestMode.GrowthSpeedMultiplier;
            GameTestMode.UnlimitedResources = false;
            GameTestMode.GrowthSpeedMultiplier = 1.0f;
        }

        [TearDown]
        public void TearDown()
        {
            GameTestMode.UnlimitedResources = _prevUnlimited;
            GameTestMode.GrowthSpeedMultiplier = _prevSpeed;
        }

        [Test]
        public void Progression_LevelUp_IncreasesMaxSoilPlotsAndResetsRemainderXP()
        {
            GameObject go = new GameObject("TestProgression");
            try
            {
                FarmProgressionManager prog = go.AddComponent<FarmProgressionManager>();
                Assert.AreEqual(1, prog.Level);
                Assert.AreEqual(6, prog.MaxSoilPlots);
                Assert.IsTrue(prog.CanPlaceSoilPlot(5));
                Assert.IsFalse(prog.CanPlaceSoilPlot(6));

                int reqLv1 = FarmProgressionManager.CalculateXPForNextLevel(1);
                prog.AddXP(reqLv1 + 5, showLevelUpToast: false);

                Assert.AreEqual(2, prog.Level);
                Assert.AreEqual(5, prog.CurrentXP);
                Assert.AreEqual(9, prog.MaxSoilPlots);
                Assert.IsTrue(prog.CanPlaceSoilPlot(8));
                Assert.IsFalse(prog.CanPlaceSoilPlot(9));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SoilPlot_RealTimeGrowth_RequiresWaterBeforeGrowing()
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

                Assert.IsTrue(plot.HasPlantedCrop);
                Assert.IsFalse(plot.IsMature);

                // Dry tilled soil must NOT advance growth
                plot.AdvanceGrowth(60f);
                Assert.AreEqual(0f, plot.ElapsedGrowthSeconds, 0.01f);
                Assert.IsFalse(plot.IsActivelyGrowing);

                // Once watered, real-time growth starts and matures at exact duration
                plot.SetSoilState(SoilPlotState.TilledWet);
                Assert.IsTrue(plot.IsActivelyGrowing);

                plot.AdvanceGrowth(60f);
                Assert.IsFalse(plot.IsMature);
                Assert.AreEqual(0.5f, plot.GrowthProgress01, 0.01f);

                plot.AdvanceGrowth(60f);
                Assert.IsTrue(plot.IsMature);
                Assert.AreEqual(0f, plot.RemainingGrowthSeconds, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(plotObj);
                Object.DestroyImmediate(crop);
                Object.DestroyImmediate(seed);
                Object.DestroyImmediate(harvest);
            }
        }

        [Test]
        public void SoilPlot_FormatRemainingTime_FormatsMinutesAndSeconds()
        {
            Assert.AreEqual("02:00", FarmSoilPlot.FormatRemainingTime(120f));
            Assert.AreEqual("01:05", FarmSoilPlot.FormatRemainingTime(65f));
            Assert.AreEqual("00:00", FarmSoilPlot.FormatRemainingTime(0f));
        }
    }
}
