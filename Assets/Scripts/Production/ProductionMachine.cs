using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Production
{
    [Serializable]
    public class ProductionJob
    {
        public ProductionRecipeDefinition Recipe;
        public float ElapsedSeconds;

        public float TotalSeconds => Recipe != null ? Recipe.DurationSeconds : 1f;
        public float RemainingSeconds => Mathf.Max(0f, TotalSeconds - ElapsedSeconds);
        public float Progress01 => Mathf.Clamp01(ElapsedSeconds / Mathf.Max(0.01f, TotalSeconds));

        public ProductionJob(ProductionRecipeDefinition recipe)
        {
            Recipe = recipe;
            ElapsedSeconds = 0f;
        }
    }

    [Serializable]
    public struct ReadyProductionOutput
    {
        public ItemDefinition Item;
        public int Quantity;
        public int XP;

        public ReadyProductionOutput(ItemDefinition item, int quantity, int xp)
        {
            Item = item;
            Quantity = Mathf.Max(1, quantity);
            XP = Mathf.Max(0, xp);
        }
    }

    /// <summary>
    /// Reusable Hay Day-style Production Machine (Feed Mill, Bakery, Dairy, Sugar Mill).
    /// Supports real-time queued crafting (via FarmTickManager), expandable queue slots,
    /// ingredient pulling from Backpack + Silo + Barn, and physical [E] interaction.
    /// </summary>
    public class ProductionMachine : MonoBehaviour, IInteractable
    {
        [Header("Machine Identity")]
        [SerializeField] private string _machineId = "feed_mill";
        [SerializeField] private string _displayName = "Yem Değirmeni";
        [SerializeField] private int _unlockedSlots = 3;
        [SerializeField] private int _maxSlots = 6;
        [SerializeField] private int _slotUnlockBaseGold = 150;

        [Header("Recipes")]
        [SerializeField] private ProductionRecipeDefinition[] _recipes = Array.Empty<ProductionRecipeDefinition>();

        [Header("Optional Visual Indicator")]
        [SerializeField] private GameObject _readyBadgeObject;

        public const int BatchesBeforeBreakdown = 12;

        private readonly List<ProductionJob> _queue = new List<ProductionJob>();
        private readonly List<ReadyProductionOutput> _readyOutputs = new List<ReadyProductionOutput>();

        [Header("Wear & Breakdown")]
        [SerializeField] private int _completedBatchesSinceRepair = 0;
        [SerializeField] private bool _isBroken = false;

        public string MachineId => _machineId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _machineId : _displayName;
        public int UnlockedSlots => Mathf.Clamp(_unlockedSlots, 1, Mathf.Max(1, _maxSlots));
        public int MaxSlots => Mathf.Max(1, _maxSlots);
        public int NextSlotGoldCost => _slotUnlockBaseGold * UnlockedSlots;
        public bool CanUnlockAnotherSlot => UnlockedSlots < MaxSlots;
        public ProductionRecipeDefinition[] Recipes => _recipes ?? Array.Empty<ProductionRecipeDefinition>();
        public IReadOnlyList<ProductionJob> Queue => _queue;
        public IReadOnlyList<ReadyProductionOutput> ReadyOutputs => _readyOutputs;
        public bool HasReadyOutputs => _readyOutputs.Count > 0;
        public bool IsWorking => !_isBroken && _queue.Count > 0;
        public bool IsBroken => _isBroken;
        public int CompletedBatchesSinceRepair => _completedBatchesSinceRepair;
        public int RepairGoldCost => _machineId == ProductionMachineCatalog.BakeryId
            ? 70
            : ((_machineId == ProductionMachineCatalog.DairyId || _machineId == ProductionMachineCatalog.SugarMillId) ? 140 : 80);
        public int RepairBoltCost => _machineId == ProductionMachineCatalog.BakeryId
            ? 0
            : ((_machineId == ProductionMachineCatalog.DairyId || _machineId == ProductionMachineCatalog.SugarMillId) ? 2 : 1);
        public int RepairPlankCost => _machineId == ProductionMachineCatalog.BakeryId
            ? 2
            : ((_machineId == ProductionMachineCatalog.DairyId || _machineId == ProductionMachineCatalog.SugarMillId) ? 2 : 1);

        public event Action<ProductionMachine> OnMachineStateChanged;

        public string InteractionPrompt
        {
            get
            {
                if (_isBroken)
                {
                    return RepairBoltCost > 0
                        ? $"{DisplayName} ARIZALI — Tamir Et ({RepairGoldCost}$ · {RepairBoltCost} Cıvata · {RepairPlankCost} Kalas)"
                        : $"{DisplayName} ARIZALI — Tamir Et ({RepairGoldCost}$ · {RepairPlankCost} Kalas)";
                }

                if (_readyOutputs.Count > 0)
                {
                    int totalReady = 0;
                    for (int i = 0; i < _readyOutputs.Count; i++) totalReady += _readyOutputs[i].Quantity;
                    return $"{DisplayName} — {totalReady} Hazır Ürün Topla / Aç";
                }

                if (_queue.Count > 0)
                {
                    ProductionJob active = _queue[0];
                    string rem = FarmSoilPlot.FormatRemainingTime(active.RemainingSeconds);
                    return $"{DisplayName} ({active.Recipe.DisplayName} {rem})";
                }

                return $"{DisplayName} Aç";
            }
        }

        public void Configure(string machineId, string displayName, ProductionRecipeDefinition[] recipes, int initialSlots = 3, int maxSlots = 6)
        {
            _machineId = machineId;
            _displayName = displayName;
            _recipes = recipes ?? Array.Empty<ProductionRecipeDefinition>();
            _unlockedSlots = Mathf.Max(1, initialSlots);
            _maxSlots = Mathf.Max(_unlockedSlots, maxSlots);
            if (Application.isPlaying) SugarMillWheelAnimator.AttachIfSugarMill(this);
        }

        private void OnEnable()
        {
            SubscribeTick();
            UpdateReadyVisual();
        }

        private void Start()
        {
            SubscribeTick();
            UpdateReadyVisual();
            SugarMillWheelAnimator.AttachIfSugarMill(this);
        }

        private void OnDisable()
        {
            FarmTickManager tick = FarmTickManager.Instance;
            if (tick != null)
            {
                tick.OnFarmTick -= HandleFarmTick;
            }
        }

        private void SubscribeTick()
        {
            if (!Application.isPlaying) return;
            FarmTickManager tick = FarmTickManager.EnsureInstance();
            if (tick != null)
            {
                tick.OnFarmTick -= HandleFarmTick;
                tick.OnFarmTick += HandleFarmTick;
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            if (_isBroken)
            {
                TryRepair();
                return;
            }

            // Hay Day convenience: if outputs are ready, collect them immediately first!
            if (_readyOutputs.Count > 0)
            {
                InventoryController inv = FindAnyObjectByType<InventoryController>();
                int collected = CollectAllReadyOutputs(inv);
                if (collected > 0)
                {
                    return;
                }
            }

            ProductionMachineUI ui = ProductionMachineUI.EnsureInstance();
            if (ui != null)
            {
                ui.OpenFor(this);
            }
        }

        private void HandleFarmTick(float deltaSeconds)
        {
            AdvanceProduction(deltaSeconds);
        }

        /// <summary>
        /// Advances the front job in the queue in real time. Spillover seconds carry cleanly to the next job.
        /// </summary>
        public void AdvanceProduction(float deltaSeconds)
        {
            if (_isBroken || _queue.Count == 0 || deltaSeconds <= 0f) return;

            float remaining = deltaSeconds;
            bool changed = false;

            while (_queue.Count > 0 && remaining > 0f && !_isBroken)
            {
                ProductionJob current = _queue[0];
                if (current.Recipe == null)
                {
                    _queue.RemoveAt(0);
                    changed = true;
                    continue;
                }

                float needed = current.RemainingSeconds;
                if (remaining >= needed)
                {
                    remaining -= needed;
                    _queue.RemoveAt(0);
                    _readyOutputs.Add(new ReadyProductionOutput(
                        current.Recipe.OutputItem,
                        current.Recipe.OutputQuantity,
                        current.Recipe.CompletionXP));

                    _completedBatchesSinceRepair++;
                    if (_completedBatchesSinceRepair >= BatchesBeforeBreakdown && !GameTestMode.UnlimitedResources)
                    {
                        _isBroken = true;
                        FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.6f);
                    }
                    changed = true;
                }
                else
                {
                    current.ElapsedSeconds += remaining;
                    remaining = 0f;
                    changed = true;
                }
            }

            if (changed)
            {
                UpdateReadyVisual();
                OnMachineStateChanged?.Invoke(this);
            }
        }

        public void ForceBreakForTest()
        {
            _isBroken = true;
            _completedBatchesSinceRepair = BatchesBeforeBreakdown;
            FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.6f);
            OnMachineStateChanged?.Invoke(this);
        }

        public void SetWearStateFromSave(int completedBatches, bool isBroken)
        {
            _completedBatchesSinceRepair = Mathf.Max(0, completedBatches);
            _isBroken = isBroken;
            OnMachineStateChanged?.Invoke(this);
        }

        public bool TryRepair()
        {
            if (!_isBroken) return false;

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;

            if (!GameTestMode.FreeBuildAndCraftMaterials)
            {
                int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
                int bolts = GetTotalAvailableIngredient(FarmStorageManager.BoltItemId, inv, storage);
                int planks = GetTotalAvailableIngredient(FarmStorageManager.PlankItemId, inv, storage);

                if (gold < RepairGoldCost || bolts < RepairBoltCost || planks < RepairPlankCost)
                {
                    string reqMsg = RepairBoltCost > 0
                        ? $"{RepairGoldCost}$, {RepairBoltCost} Cıvata (var: {bolts}), {RepairPlankCost} Kalas (var: {planks})"
                        : $"{RepairGoldCost}$, {RepairPlankCost} Kalas (var: {planks})";
                    ToastNotificationUI.Show($"Tamir için eksik malzeme! Gerekli: {reqMsg}.", ToastType.Warning);
                    return false;
                }

                if (RepairGoldCost > 0) ClockAndGoldHUD.Instance?.AddGold(-RepairGoldCost);
                if (RepairBoltCost > 0) ConsumeRepairMaterial(FarmStorageManager.BoltItemId, RepairBoltCost, inv, storage);
                if (RepairPlankCost > 0) ConsumeRepairMaterial(FarmStorageManager.PlankItemId, RepairPlankCost, inv, storage);
            }

            _isBroken = false;
            _completedBatchesSinceRepair = 0;
            FarmProgressionManager.Instance?.AddXP(15);
            FarmASU.Player.PlayerActionAnimationController.Play(FarmASU.Player.PlayerActionKind.RepairWork);
            FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.4f);
            OnMachineStateChanged?.Invoke(this);
            return true;
        }

        private static void ConsumeRepairMaterial(string itemId, int amount, InventoryController inv, FarmStorageManager storage)
        {
            int remaining = amount;
            if (inv != null && remaining > 0)
            {
                int has = inv.CountItem(itemId);
                if (has > 0)
                {
                    int take = Mathf.Min(has, remaining);
                    if (inv.RemoveItem(itemId, take)) remaining -= take;
                }
            }
            if (storage != null && remaining > 0)
            {
                storage.TryWithdraw(FarmStorageKind.Barn, itemId, remaining);
            }
        }

        public int GetTotalAvailableIngredient(string itemId, InventoryController inv, FarmStorageManager storage)
        {
            int count = 0;
            if (inv != null) count += inv.CountItem(itemId);
            if (storage != null)
            {
                count += storage.GetItemCount(FarmStorageKind.Silo, itemId);
                count += storage.GetItemCount(FarmStorageKind.Barn, itemId);
            }
            return count;
        }

        public bool CanEnqueue(ProductionRecipeDefinition recipe, InventoryController inv, FarmStorageManager storage, out string reason)
        {
            reason = string.Empty;
            if (_isBroken)
            {
                reason = $"{DisplayName} arızalı! Önce tamir etmelisin.";
                return false;
            }
            if (recipe == null)
            {
                reason = "Geçersiz tarif.";
                return false;
            }

            if (_queue.Count >= UnlockedSlots)
            {
                reason = $"Üretim kuyruğu dolu! ({_queue.Count}/{UnlockedSlots})";
                return false;
            }

            int reqLvl = recipe.EffectiveUnlockLevel;
            if (!FarmStoryProgression.IsUnlocked(reqLvl))
            {
                reason = FarmStoryProgression.FormatLockedToast(recipe.DisplayName, reqLvl);
                return false;
            }

            if (!GameTestMode.UnlimitedResources)
            {
                foreach (RecipeIngredient ing in recipe.Ingredients)
                {
                    int have = GetTotalAvailableIngredient(ing.ItemId, inv, storage);
                    if (have < ing.Quantity)
                    {
                        reason = $"Yetersiz malzeme: {ing.DisplayName} ({have}/{ing.Quantity})";
                        return false;
                    }
                }
            }

            return true;
        }

        public bool TryEnqueueRecipe(ProductionRecipeDefinition recipe, InventoryController inv, FarmStorageManager storage, out string failureReason)
        {
            if (!CanEnqueue(recipe, inv, storage, out failureReason))
            {
                return false;
            }

            if (!GameTestMode.UnlimitedResources)
            {
                foreach (RecipeIngredient ing in recipe.Ingredients)
                {
                    ConsumeIngredient(ing.ItemId, ing.Quantity, inv, storage);
                }
            }

            _queue.Add(new ProductionJob(recipe));
            UpdateReadyVisual();
            OnMachineStateChanged?.Invoke(this);
            return true;
        }

        public int CollectAllReadyOutputs(InventoryController inv)
        {
            if (_readyOutputs.Count == 0) return 0;

            int totalCollectedUnits = 0;
            int totalXp = 0;
            FarmStorageManager storage = FarmStorageManager.Instance;

            for (int i = _readyOutputs.Count - 1; i >= 0; i--)
            {
                ReadyProductionOutput output = _readyOutputs[i];
                if (output.Item == null)
                {
                    _readyOutputs.RemoveAt(i);
                    continue;
                }

                int remaining = output.Quantity;
                if (inv != null)
                {
                    remaining = inv.TryAddItem(output.Item, remaining);
                }

                if (remaining > 0 && storage != null)
                {
                    FarmStorageKind kind = FarmStorageManager.GetPreferredStorage(output.Item);
                    remaining = storage.TryDeposit(kind, output.Item.Id, remaining);
                }

                int collectedNow = output.Quantity - remaining;
                if (collectedNow > 0)
                {
                    totalCollectedUnits += collectedNow;
                    totalXp += output.XP;
                    StarterQuestManager.Instance?.NotifyProductionCollected(_machineId, output.Item.Id);
                }

                if (remaining <= 0)
                {
                    _readyOutputs.RemoveAt(i);
                }
                else
                {
                    _readyOutputs[i] = new ReadyProductionOutput(output.Item, remaining, 0);
                }
            }

            if (totalCollectedUnits > 0)
            {
                if (totalXp > 0)
                {
                    FarmProgressionManager.EnsureInstance()?.AddXP(totalXp);
                }

                if (Application.isPlaying)
                {
                    string xpStr = totalXp > 0 ? $" (+{totalXp} XP)" : "";
                    ToastNotificationUI.Show($"{DisplayName}: +{totalCollectedUnits} ürün toplandı{xpStr}", ToastType.Success);
                }

                UpdateReadyVisual();
                OnMachineStateChanged?.Invoke(this);
            }
            else if (Application.isPlaying)
            {
                ToastNotificationUI.Show("Çanta ve depo dolu! Önce yer açmalısın.", ToastType.Warning);
            }

            return totalCollectedUnits;
        }

        public bool TryUnlockExtraSlot(ClockAndGoldHUD goldHud, out string failureReason)
        {
            failureReason = string.Empty;
            if (!CanUnlockAnotherSlot)
            {
                failureReason = "Maksimum kuyruk slotuna ulaşıldı.";
                return false;
            }

            int cost = NextSlotGoldCost;
            if (!GameTestMode.UnlimitedResources)
            {
                int gold = goldHud != null ? goldHud.CurrentGold : 0;
                if (gold < cost)
                {
                    failureReason = $"Yetersiz altın! ({cost}$ gerekli)";
                    return false;
                }
                if (goldHud != null) goldHud.AddGold(-cost);
            }

            _unlockedSlots++;
            OnMachineStateChanged?.Invoke(this);
            return true;
        }

        private static void ConsumeIngredient(string itemId, int quantity, InventoryController inv, FarmStorageManager storage)
        {
            int rem = quantity;

            // Pull from Silo first, then Barn, then Backpack (seamless Hay Day UX)
            if (rem > 0 && storage != null)
            {
                rem -= storage.TryWithdraw(FarmStorageKind.Silo, itemId, rem);
            }
            if (rem > 0 && storage != null)
            {
                rem -= storage.TryWithdraw(FarmStorageKind.Barn, itemId, rem);
            }
            if (rem > 0 && inv != null)
            {
                inv.RemoveItem(itemId, rem);
            }
        }

        public void ExportStateForSave(
            out int unlockedSlots,
            out string[] queuedRecipeIds,
            out float activeElapsedSeconds,
            out string[] readyItemIds,
            out int[] readyQuantities,
            out int[] readyXps)
        {
            unlockedSlots = UnlockedSlots;
            queuedRecipeIds = new string[_queue.Count];
            for (int i = 0; i < _queue.Count; i++)
            {
                queuedRecipeIds[i] = _queue[i]?.Recipe != null ? _queue[i].Recipe.RecipeId : string.Empty;
            }
            activeElapsedSeconds = _queue.Count > 0 ? _queue[0].ElapsedSeconds : 0f;

            readyItemIds = new string[_readyOutputs.Count];
            readyQuantities = new int[_readyOutputs.Count];
            readyXps = new int[_readyOutputs.Count];
            for (int i = 0; i < _readyOutputs.Count; i++)
            {
                readyItemIds[i] = _readyOutputs[i].Item != null ? _readyOutputs[i].Item.Id : string.Empty;
                readyQuantities[i] = _readyOutputs[i].Quantity;
                readyXps[i] = _readyOutputs[i].XP;
            }
        }

        public void RestoreSavedState(
            int unlockedSlots,
            string[] queuedRecipeIds,
            float activeElapsedSeconds,
            string[] readyItemIds,
            int[] readyQuantities,
            int[] readyXps,
            ItemDatabase itemDb,
            float offlineElapsedSeconds)
        {
            _unlockedSlots = Mathf.Clamp(unlockedSlots, 1, Mathf.Max(1, _maxSlots));
            _queue.Clear();
            _readyOutputs.Clear();

            if (queuedRecipeIds != null)
            {
                for (int i = 0; i < queuedRecipeIds.Length; i++)
                {
                    ProductionRecipeDefinition rec = FindRecipeById(queuedRecipeIds[i]);
                    if (rec == null) continue;
                    ProductionJob job = new ProductionJob(rec);
                    if (_queue.Count == 0 && activeElapsedSeconds > 0f)
                    {
                        job.ElapsedSeconds = Mathf.Clamp(activeElapsedSeconds, 0f, rec.DurationSeconds);
                    }
                    _queue.Add(job);
                }
            }

            if (readyItemIds != null)
            {
                for (int i = 0; i < readyItemIds.Length; i++)
                {
                    if (string.IsNullOrEmpty(readyItemIds[i])) continue;
                    ItemDefinition item = itemDb != null ? itemDb.GetItem(readyItemIds[i]) : null;
                    if (item == null) continue;
                    int qty = readyQuantities != null && i < readyQuantities.Length ? readyQuantities[i] : 1;
                    int xp = readyXps != null && i < readyXps.Length ? readyXps[i] : 0;
                    _readyOutputs.Add(new ReadyProductionOutput(item, qty, xp));
                }
            }

            if (offlineElapsedSeconds > 0f && _queue.Count > 0)
            {
                AdvanceProduction(offlineElapsedSeconds);
            }
            else
            {
                UpdateReadyVisual();
                OnMachineStateChanged?.Invoke(this);
            }
        }

        private ProductionRecipeDefinition FindRecipeById(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId) || _recipes == null) return null;
            for (int i = 0; i < _recipes.Length; i++)
            {
                if (_recipes[i] != null && string.Equals(_recipes[i].RecipeId, recipeId, StringComparison.OrdinalIgnoreCase))
                {
                    return _recipes[i];
                }
            }
            return null;
        }

        private void UpdateReadyVisual()
        {
            if (_readyBadgeObject != null)
            {
                _readyBadgeObject.SetActive(_readyOutputs.Count > 0);
            }
        }
    }
}
