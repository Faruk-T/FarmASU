#if UNITY_EDITOR
using System;
using FarmASU.Core;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automated verification tests for Phase 6 (Level-Up Celebration Rewards, Unlock Registry,
    /// and Multi-Level Progression).
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Phase 6 Polish & Level-Up Tests
    /// </summary>
    public static class Phase6PolishTests
    {
        [MenuItem("Valley of Legacy/Tests/Run Phase 6 Polish & Level-Up Tests")]
        public static void RunAll()
        {
            int passed = 0;
            int failed = 0;

            Run("Level-Up Reward Registry (Levels 2, 3, 4, 5+)", TestLevelRewardRegistry, ref passed, ref failed);
            Run("FarmProgressionManager Multi-Level Up & OnLevelUp Event", TestProgressionMultiLevelUp, ref passed, ref failed);

            Debug.Log($"[Phase6PolishTests] Completed: {passed} passed, {failed} failed.");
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

        private static void TestLevelRewardRegistry()
        {
            FarmLevelRewardInfo lv2 = FarmProgressionManager.GetLevelRewardInfo(2);
            AssertTrue(lv2.NewLevel == 2, "Level 2 reward info must report NewLevel == 2.");
            AssertTrue(lv2.GoldBonus == 100, $"Level 2 gold bonus expected 100g, got {lv2.GoldBonus}g.");
            AssertTrue(lv2.PreviousSoilLimit == 6 && lv2.NewSoilLimit == 9, "Level 2 must increase soil limit from 6 to 9.");
            AssertTrue(lv2.Unlocks != null && lv2.Unlocks.Length >= 3, "Level 2 must list concrete unlocks.");

            FarmLevelRewardInfo lv3 = FarmProgressionManager.GetLevelRewardInfo(3);
            AssertTrue(lv3.GoldBonus == 150 && lv3.NewSoilLimit == 12, "Level 3 must award 150g and 12 soil plots.");

            FarmLevelRewardInfo lv4 = FarmProgressionManager.GetLevelRewardInfo(4);
            AssertTrue(lv4.GoldBonus == 200 && lv4.NewSoilLimit == 15, "Level 4 must award 200g and 15 soil plots.");
        }

        private static void TestProgressionMultiLevelUp()
        {
            GameObject go = new GameObject("TestProgMgr_Phase6");
            try
            {
                FarmProgressionManager prog = go.AddComponent<FarmProgressionManager>();
                prog.LoadState(1, 0);

                int levelUpEvents = 0;
                int lastReportedLevel = 1;
                prog.OnLevelUp += (lvl, maxPlots) =>
                {
                    levelUpEvents++;
                    lastReportedLevel = lvl;
                };

                // Level 1 -> 2 requires 20 XP; Level 2 -> 3 requires 40 XP => 65 XP should advance to Level 3 with 5 XP leftover!
                prog.AddXP(65, showLevelUpToast: false);
                AssertTrue(prog.Level == 3, $"Expected Level 3 after 65 XP, got Level {prog.Level}.");
                AssertTrue(levelUpEvents == 2 && lastReportedLevel == 3, "Must fire OnLevelUp twice for 1->2 and 2->3.");
                AssertTrue(prog.MaxSoilPlots == 12, "Level 3 must unlock 12 soil plots.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
#endif
