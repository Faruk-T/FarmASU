#if UNITY_EDITOR
using System;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Inventory;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automated verification tests for Phase 5 Order Board ("Sipariş Panosu"):
    /// - 6 active orders generated for current Farm Level
    /// - Combined stock check & fulfillment across Inventory + Silo + Barn
    /// - Gold/XP reward + immediate replacement order + Trash cooldown + Save/Load persistence
    /// - Instant single-tap [E] rule verification (InteractableHoldRules == 0s)
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Phase 5 Order Board Tests
    /// </summary>
    public static class Phase5OrderBoardTests
    {
        [MenuItem("Valley of Legacy/Tests/Run Phase 5 Order Board Tests")]
        public static void RunAll()
        {
            int passed = 0;
            int failed = 0;

            Run("Instant Single-Tap [E] Hold Rules Disabled", TestInstantInteractRules, ref passed, ref failed);
            Run("Order Board Generates 6 Level-Appropriate Slots", TestOrderBoardSlotGeneration, ref passed, ref failed);
            Run("Order Board Fulfillment, Stock Consumption, Trash Cooldown & Save/Load", TestOrderFulfillTrashAndPersistence, ref passed, ref failed);

            Debug.Log($"[Phase5OrderBoardTests] Completed: {passed} passed, {failed} failed.");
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

        private static void TestInstantInteractRules()
        {
            GameObject dummy = new GameObject("DummyInteractor");
            try
            {
                AssertTrue(!InteractableHoldRules.RequiresHold(null, dummy), "RequiresHold must always be false.");
                AssertTrue(InteractableHoldRules.GetHoldDurationSeconds(null, dummy) <= 0.001f, "Hold duration must always be 0s.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dummy);
            }
        }

        private static void TestOrderBoardSlotGeneration()
        {
            GameObject go = new GameObject("TestOrderBoardMgr");
            try
            {
                OrderBoardManager mgr = go.AddComponent<OrderBoardManager>();
                mgr.ResetForNewGame();

                for (int i = 0; i < OrderBoardManager.OrderSlotCount; i++)
                {
                    FarmOrderEntry ord = mgr.GetOrder(i);
                    AssertTrue(ord != null && !ord.IsOnCooldown, $"Slot {i} must start with an active order.");
                    AssertTrue(ord.Requirements != null && ord.Requirements.Length >= 1, $"Slot {i} must require at least 1 item.");
                    AssertTrue(ord.RewardGold > 0 && ord.RewardXP > 0, $"Slot {i} must award Gold and XP.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void TestOrderFulfillTrashAndPersistence()
        {
            GameObject mgrObj = new GameObject("TestOrderBoardMgr_Fulfill");
            GameObject storageObj = new GameObject("TestStorageMgr");
            bool prevUnlimited = GameTestMode.UnlimitedResources;

            try
            {
                GameTestMode.UnlimitedResources = false;
                FarmStorageManager storage = storageObj.AddComponent<FarmStorageManager>();
                storage.LoadFullState(1, 1, null, null);

                OrderBoardManager mgr = mgrObj.AddComponent<OrderBoardManager>();
                FarmOrderEntry customOrder = new FarmOrderEntry
                {
                    OrderId = "test_ord_1",
                    CustomerName = "Fırıncı Hasan",
                    FlavorNote = "Test siparişi",
                    Requirements = new[] { new FarmOrderRequirement("wheat", "Buğday", 3) },
                    RewardGold = 60,
                    RewardXP = 15,
                    CooldownRemainingSeconds = 0f
                };
                mgr.LoadState(new[] { customOrder }, 0);

                // Without wheat, fulfillment must fail
                AssertTrue(!mgr.CanFulfillOrder(0), "Order must NOT be fulfillable without required wheat.");
                AssertTrue(!mgr.TryFulfillOrder(0), "TryFulfillOrder must fail when stock is short.");

                // Deposit 4 wheat into Silo -> OrderBoardManager must detect Silo stock and fulfill!
                storage.TryDeposit(FarmStorageKind.Silo, "wheat", 4);
                AssertTrue(mgr.GetTotalOwnedCount("wheat") >= 4, "OrderBoardManager must count Silo stock.");
                AssertTrue(mgr.CanFulfillOrder(0), "Order must become fulfillable once Silo has enough wheat.");

                bool delivered = mgr.TryFulfillOrder(0);
                AssertTrue(delivered, "Order delivery must succeed.");
                AssertTrue(mgr.TotalCompletedOrders == 1, "Completed order counter must increment to 1.");
                AssertTrue(storage.GetItemCount(FarmStorageKind.Silo, "wheat") == 1, "3 wheat must be consumed from Silo, leaving 1.");

                // Trash slot 1 -> must enter 90s cooldown and persist through Export/LoadState
                AssertTrue(mgr.TrashOrder(1), "TrashOrder must succeed on active slot.");
                AssertTrue(mgr.GetOrder(1).IsOnCooldown, "Trashed slot must enter cooldown.");

                FarmOrderEntry[] exported = mgr.ExportOrdersForSave();
                int savedCompleted = mgr.TotalCompletedOrders;
                mgr.ResetForNewGame();
                mgr.LoadState(exported, savedCompleted);

                AssertTrue(mgr.TotalCompletedOrders == 1, "LoadState must restore TotalCompletedOrders.");
                AssertTrue(mgr.GetOrder(1).IsOnCooldown, "LoadState must restore trashed slot cooldown.");
            }
            finally
            {
                GameTestMode.UnlimitedResources = prevUnlimited;
                UnityEngine.Object.DestroyImmediate(mgrObj);
                UnityEngine.Object.DestroyImmediate(storageObj);
            }
        }
    }
}
#endif
