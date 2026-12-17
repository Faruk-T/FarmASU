#if UNITY_EDITOR
using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 2 automated verification tests (Silo & Barn capacity, routing, Material+Gold upgrades).
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Hay Day Phase 2 Tests
    /// </summary>
    public static class HayDayFarmingPhase2Tests
    {
        [MenuItem("Valley of Legacy/Tests/Run Hay Day Phase 2 Tests")]
        public static void RunAll()
        {
            bool prevUnlimited = GameTestMode.UnlimitedResources;
            GameTestMode.UnlimitedResources = false;

            int passed = 0;
            int failed = 0;
            try
            {
                Run("Silo & Barn Capacity & Withdraw", TestCapacityAndWithdraw, ref passed, ref failed);
                Run("Upgrade Requires Materials + Gold", TestUpgradeRequiresMaterialsAndGold, ref passed, ref failed);
                Run("Category Routing (Silo vs Barn)", TestCategoryRouting, ref passed, ref failed);
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
            }

            Debug.Log($"[HayDayPhase2Tests] Completed: {passed} passed, {failed} failed.");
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

        private static void TestCapacityAndWithdraw()
        {
            GameObject go = new GameObject("TestStorage");
            try
            {
                FarmStorageManager storage = go.AddComponent<FarmStorageManager>();
                AssertTrue(storage.SiloCapacity == 50 && storage.BarnCapacity == 50, "Initial capacities must be 50.");

                int unadded = storage.TryDeposit(FarmStorageKind.Silo, "wheat", 45);
                AssertTrue(unadded == 0 && storage.GetUsedCapacity(FarmStorageKind.Silo) == 45, "Expected 45 stored.");

                int overflow = storage.TryDeposit(FarmStorageKind.Silo, "corn", 10);
                AssertTrue(overflow == 5 && storage.GetUsedCapacity(FarmStorageKind.Silo) == 50, "Expected 5 overflow at cap 50.");

                int withdrawn = storage.TryWithdraw(FarmStorageKind.Silo, "wheat", 20);
                AssertTrue(withdrawn == 20 && storage.GetItemCount(FarmStorageKind.Silo, "wheat") == 25, "Expected 25 wheat remaining.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void TestUpgradeRequiresMaterialsAndGold()
        {
            GameObject storageObj = new GameObject("TestStorage");
            GameObject hudObj = new GameObject("TestGoldHUD");
            try
            {
                FarmStorageManager storage = storageObj.AddComponent<FarmStorageManager>();
                ClockAndGoldHUD goldHud = hudObj.AddComponent<ClockAndGoldHUD>();
                goldHud.SetGold(50);

                storage.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.NailItemId, 1);
                storage.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.ScrewItemId, 1);
                storage.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.TapeItemId, 1);

                AssertTrue(!storage.TryUpgradeStorage(FarmStorageKind.Silo, null, goldHud, out _), "Upgrade must fail without 100g.");
                AssertTrue(storage.SiloCapacity == 50, "Capacity must remain 50 on failed upgrade.");

                goldHud.SetGold(150);
                AssertTrue(storage.TryUpgradeStorage(FarmStorageKind.Silo, null, goldHud, out _), "Upgrade must succeed with materials + 100g.");
                AssertTrue(storage.SiloLevel == 2 && storage.SiloCapacity == 75, "Expected Lv2 capacity 75.");
                AssertTrue(goldHud.CurrentGold == 50, "Expected 100g deducted.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, FarmStorageManager.NailItemId) == 0, "Nail must be consumed.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, FarmStorageManager.ScrewItemId) == 0, "Screw must be consumed.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Barn, FarmStorageManager.TapeItemId) == 0, "Tape must be consumed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(storageObj);
                UnityEngine.Object.DestroyImmediate(hudObj);
            }
        }

        private static void TestCategoryRouting()
        {
            ItemDefinition crop = ScriptableObject.CreateInstance<ItemDefinition>();
            ItemDefinition seed = ScriptableObject.CreateInstance<ItemDefinition>();
            ItemDefinition mat = ScriptableObject.CreateInstance<ItemDefinition>();
            ItemDefinition tool = ScriptableObject.CreateInstance<ItemDefinition>();
            try
            {
                crop.Initialize("wheat", "Buğday", 99, null, null, ItemCategory.Crop);
                seed.Initialize("wheat_seed", "Buğday Tohumu", 99, null, null, ItemCategory.Seed);
                mat.Initialize("upgrade_nail", "Çivi", 99, null, null, ItemCategory.UpgradeMaterial);
                tool.Initialize("hoe", "Çapa", 1, null, null, ItemCategory.Tool);

                AssertTrue(FarmStorageManager.CanStoreIn(crop, FarmStorageKind.Silo), "Crops go to Silo.");
                AssertTrue(FarmStorageManager.CanStoreIn(seed, FarmStorageKind.Silo), "Seeds go to Silo.");
                AssertTrue(FarmStorageManager.CanStoreIn(mat, FarmStorageKind.Barn), "Upgrade materials go to Barn.");
                AssertTrue(!FarmStorageManager.CanStoreIn(tool, FarmStorageKind.Silo) && !FarmStorageManager.CanStoreIn(tool, FarmStorageKind.Barn), "Tools cannot be stored in Silo/Barn.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(crop);
                UnityEngine.Object.DestroyImmediate(seed);
                UnityEngine.Object.DestroyImmediate(mat);
                UnityEngine.Object.DestroyImmediate(tool);
            }
        }
    }
}
#endif
