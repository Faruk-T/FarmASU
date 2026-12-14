using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Inventory
{
    public enum FarmStorageKind
    {
        Silo = 0,
        Barn = 1
    }

    [Serializable]
    public struct StorageUpgradeRequirement
    {
        public string ItemId;
        public string DisplayName;
        public int RequiredCount;

        public StorageUpgradeRequirement(string itemId, string displayName, int requiredCount)
        {
            ItemId = itemId;
            DisplayName = displayName;
            RequiredCount = Mathf.Max(1, requiredCount);
        }
    }

    /// <summary>
    /// Hay Day-style dual farm storage manager:
    /// - Silo: stores Crops & Seeds (initial 50, +25 per upgrade)
    /// - Barn (Ambar): stores Resources, Feed, Animal Products, Processed Goods & Upgrade Materials (initial 50, +25 per upgrade)
    /// Accessed exclusively through physical 3D Silo & Barn buildings in the world ([E]).
    /// Capacity upgrades require BOTH Upgrade Materials (dropped as harvest bonuses) AND Gold.
    /// </summary>
    public class FarmStorageManager : MonoBehaviour
    {
        public const int BaseCapacity = 50;
        public const int CapacityStepPerUpgrade = 25;

        public const string NailItemId = "upgrade_nail";
        public const string ScrewItemId = "upgrade_screw";
        public const string PlankItemId = "upgrade_plank";
        public const string BoltItemId = "upgrade_bolt";
        public const string TapeItemId = "upgrade_tape";

        public static readonly string[] AllUpgradeMaterialIds =
        {
            NailItemId,
            ScrewItemId,
            PlankItemId,
            BoltItemId,
            TapeItemId
        };

        private static FarmStorageManager s_instance;

        [Header("Storage Levels")]
        [SerializeField] private int _siloLevel = 1;
        [SerializeField] private int _barnLevel = 1;

        [Header("Bonus Drop Pity")]
        [SerializeField] private int _harvestsSinceLastBonus = 0;
        [SerializeField] private int _harvestsPerGuaranteedDrop = 3;

        private readonly Dictionary<string, int> _siloItems = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _barnItems = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public static FarmStorageManager Instance
        {
            get
            {
                if (s_instance == null)
                {
                    s_instance = FindAnyObjectByType<FarmStorageManager>();
                }
                return s_instance;
            }
        }

        public int SiloLevel => Mathf.Max(1, _siloLevel);
        public int BarnLevel => Mathf.Max(1, _barnLevel);
        public int SiloCapacity => BaseCapacity + (SiloLevel - 1) * CapacityStepPerUpgrade;
        public int BarnCapacity => BaseCapacity + (BarnLevel - 1) * CapacityStepPerUpgrade;

        public event Action<FarmStorageKind> OnStorageChanged;

        public static FarmStorageManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("[FarmStorageManager]");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<FarmStorageManager>();
            return s_instance;
        }

        public static bool CanStoreIn(ItemDefinition item, FarmStorageKind kind)
        {
            if (item == null || item.Category == ItemCategory.Tool) return false;
            return GetPreferredStorage(item) == kind;
        }

        public static FarmStorageKind GetPreferredStorage(ItemDefinition item)
        {
            if (item == null) return FarmStorageKind.Barn;
            return (item.Category == ItemCategory.Crop || item.Category == ItemCategory.Seed)
                ? FarmStorageKind.Silo
                : FarmStorageKind.Barn;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            _siloLevel = Mathf.Max(1, _siloLevel);
            _barnLevel = Mathf.Max(1, _barnLevel);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private Dictionary<string, int> GetDict(FarmStorageKind kind)
        {
            return kind == FarmStorageKind.Silo ? _siloItems : _barnItems;
        }

        public int GetLevel(FarmStorageKind kind)
        {
            return kind == FarmStorageKind.Silo ? SiloLevel : BarnLevel;
        }

        public int GetCapacity(FarmStorageKind kind)
        {
            return kind == FarmStorageKind.Silo ? SiloCapacity : BarnCapacity;
        }

        /// <summary>
        /// Hay Day style: only this many grid slots are open. The rest stay locked until upgraded.
        /// Each slot holds 25 items, matching the capacity number.
        /// </summary>
        public int GetUnlockedSlotCount(FarmStorageKind kind)
        {
            const int stack = 25;
            int slots = Mathf.CeilToInt(GetCapacity(kind) / (float)stack);
            return Mathf.Clamp(slots, 1, 35);
        }

        public int GetUsedCapacity(FarmStorageKind kind)
        {
            int total = 0;
            foreach (var kv in GetDict(kind))
            {
                if (kv.Value > 0) total += kv.Value;
            }
            return total;
        }

        public int GetFreeCapacity(FarmStorageKind kind)
        {
            return Mathf.Max(0, GetCapacity(kind) - GetUsedCapacity(kind));
        }

        public int GetItemCount(FarmStorageKind kind, string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            return GetDict(kind).TryGetValue(itemId, out int count) ? count : 0;
        }

        public IReadOnlyDictionary<string, int> GetAllItems(FarmStorageKind kind)
        {
            return GetDict(kind);
        }

        /// <summary>
        /// Deposits up to quantity items into the target storage. Returns the number of items that could NOT fit.
        /// </summary>
        public int TryDeposit(FarmStorageKind kind, string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0) return Mathf.Max(0, quantity);

            int free = GetFreeCapacity(kind);
            if (free <= 0) return quantity;

            int toAdd = Mathf.Min(quantity, free);
            var dict = GetDict(kind);
            dict[itemId] = (dict.TryGetValue(itemId, out int existing) ? existing : 0) + toAdd;

            OnStorageChanged?.Invoke(kind);
            return quantity - toAdd;
        }

        /// <summary>
        /// Withdraws up to quantity items from the target storage. Returns the actual quantity withdrawn.
        /// </summary>
        public int TryWithdraw(FarmStorageKind kind, string itemId, int quantity)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0) return 0;

            var dict = GetDict(kind);
            if (!dict.TryGetValue(itemId, out int existing) || existing <= 0) return 0;

            int toRemove = Mathf.Min(existing, quantity);
            int remaining = existing - toRemove;
            if (remaining <= 0)
            {
                dict.Remove(itemId);
            }
            else
            {
                dict[itemId] = remaining;
            }

            OnStorageChanged?.Invoke(kind);
            return toRemove;
        }

        /// <summary>
        /// Transfers all matching items from the player's backpack into the specified storage (Silo or Barn).
        /// Returns total number of item units moved.
        /// </summary>
        public int DepositAllFromInventory(FarmStorageKind kind, InventoryController inv, ItemDatabase db)
        {
            if (inv == null || db == null) return 0;

            int totalMoved = 0;
            int slotCount = inv.SlotCount;
            // Iterate backward because InventoryState.RemoveItem consumes from the end of the slot array,
            // ensuring items split across multiple slots are all deposited in one click.
            for (int i = slotCount - 1; i >= 0; i--)
            {
                InventorySlot slot = inv.GetSlot(i);
                if (slot.IsEmpty) continue;

                ItemDefinition def = db.GetItem(slot.ItemId);
                if (!CanStoreIn(def, kind)) continue;

                int free = GetFreeCapacity(kind);
                if (free <= 0) break;

                int moveQty = Mathf.Min(slot.Quantity, free);
                if (moveQty <= 0) continue;

                if (inv.RemoveItem(slot.ItemId, moveQty))
                {
                    TryDeposit(kind, slot.ItemId, moveQty);
                    totalMoved += moveQty;
                }
            }

            return totalMoved;
        }

        public StorageUpgradeRequirement[] GetUpgradeRequirements(FarmStorageKind kind)
        {
            int lvl = GetLevel(kind);
            if (kind == FarmStorageKind.Silo)
            {
                return new[]
                {
                    new StorageUpgradeRequirement(NailItemId, "Çivi", lvl),
                    new StorageUpgradeRequirement(ScrewItemId, "Vida", lvl),
                    new StorageUpgradeRequirement(TapeItemId, "Bant", lvl)
                };
            }

            return new[]
            {
                new StorageUpgradeRequirement(PlankItemId, "Kalas", lvl),
                new StorageUpgradeRequirement(BoltItemId, "Cıvata", lvl),
                new StorageUpgradeRequirement(TapeItemId, "Bant", lvl)
            };
        }

        public int GetUpgradeGoldCost(FarmStorageKind kind)
        {
            int lvl = GetLevel(kind);
            return kind == FarmStorageKind.Silo ? 100 * lvl : 120 * lvl;
        }

        /// <summary>
        /// Total available count of an upgrade material across BOTH the player's backpack and the Barn.
        /// </summary>
        public int GetAvailableMaterialCount(string itemId, InventoryController inv)
        {
            int total = GetItemCount(FarmStorageKind.Barn, itemId);
            if (inv != null)
            {
                total += inv.CountItem(itemId);
            }
            return total;
        }

        public bool CanUpgrade(FarmStorageKind kind, InventoryController inv, int playerGold)
        {
            if (GameTestMode.UnlimitedResources) return true;

            int goldCost = GetUpgradeGoldCost(kind);
            if (playerGold < goldCost) return false;

            StorageUpgradeRequirement[] reqs = GetUpgradeRequirements(kind);
            for (int i = 0; i < reqs.Length; i++)
            {
                if (GetAvailableMaterialCount(reqs[i].ItemId, inv) < reqs[i].RequiredCount)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Upgrades Silo or Barn capacity (+25) by consuming BOTH upgrade materials AND Gold.
        /// </summary>
        public bool TryUpgradeStorage(FarmStorageKind kind, InventoryController inv, ClockAndGoldHUD goldHud, out string failureReason)
        {
            failureReason = string.Empty;
            int currentGold = goldHud != null ? goldHud.CurrentGold : 0;
            int goldCost = GetUpgradeGoldCost(kind);

            if (!GameTestMode.UnlimitedResources)
            {
                if (currentGold < goldCost)
                {
                    failureReason = $"Yetersiz altın! ({goldCost}g gerekli)";
                    return false;
                }

                StorageUpgradeRequirement[] reqs = GetUpgradeRequirements(kind);
                for (int i = 0; i < reqs.Length; i++)
                {
                    int have = GetAvailableMaterialCount(reqs[i].ItemId, inv);
                    if (have < reqs[i].RequiredCount)
                    {
                        failureReason = $"Yetersiz malzeme: {reqs[i].DisplayName} ({have}/{reqs[i].RequiredCount})";
                        return false;
                    }
                }

                // Consume materials (from Barn first, remainder from Backpack)
                for (int i = 0; i < reqs.Length; i++)
                {
                    int needed = reqs[i].RequiredCount;
                    int takenFromBarn = TryWithdraw(FarmStorageKind.Barn, reqs[i].ItemId, needed);
                    int remainder = needed - takenFromBarn;
                    if (remainder > 0 && inv != null)
                    {
                        inv.RemoveItem(reqs[i].ItemId, remainder);
                    }
                }

                if (goldHud != null)
                {
                    goldHud.AddGold(-goldCost);
                }
            }

            if (kind == FarmStorageKind.Silo)
            {
                _siloLevel++;
            }
            else
            {
                _barnLevel++;
            }

            OnStorageChanged?.Invoke(kind);
            return true;
        }

        /// <summary>
        /// Hay Day-style bonus drop rolled on every crop harvest.
        /// Guarantees an upgrade material drop every N harvests (default 3) or 25% chance.
        /// </summary>
        public ItemDefinition RollHarvestBonusMaterial(InventoryController inv, ItemDatabase db)
        {
            _harvestsSinceLastBonus++;
            bool shouldDrop = _harvestsSinceLastBonus >= _harvestsPerGuaranteedDrop || UnityEngine.Random.value < 0.25f;
            if (!shouldDrop || db == null) return null;

            _harvestsSinceLastBonus = 0;
            string pickedId = AllUpgradeMaterialIds[UnityEngine.Random.Range(0, AllUpgradeMaterialIds.Length)];
            ItemDefinition matDef = db.GetItem(pickedId);
            if (matDef == null) return null;

            // Try player's backpack first; if full, route directly to Barn
            bool stored = false;
            if (inv != null && inv.TryAddItem(matDef, 1) == 0)
            {
                stored = true;
            }
            else if (TryDeposit(FarmStorageKind.Barn, matDef.Id, 1) == 0)
            {
                stored = true;
            }

            return stored ? matDef : null;
        }

        public void LoadLevels(int siloLevel, int barnLevel)
        {
            _siloLevel = Mathf.Max(1, siloLevel);
            _barnLevel = Mathf.Max(1, barnLevel);
            OnStorageChanged?.Invoke(FarmStorageKind.Silo);
            OnStorageChanged?.Invoke(FarmStorageKind.Barn);
        }

        public void LoadFullState(
            int siloLevel,
            int barnLevel,
            IEnumerable<KeyValuePair<string, int>> siloItems,
            IEnumerable<KeyValuePair<string, int>> barnItems)
        {
            _siloLevel = Mathf.Max(1, siloLevel);
            _barnLevel = Mathf.Max(1, barnLevel);
            _siloItems.Clear();
            _barnItems.Clear();
            _harvestsSinceLastBonus = 0;

            if (siloItems != null)
            {
                foreach (var kv in siloItems)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0)
                        _siloItems[kv.Key] = kv.Value;
                }
            }

            if (barnItems != null)
            {
                foreach (var kv in barnItems)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0)
                        _barnItems[kv.Key] = kv.Value;
                }
            }

            OnStorageChanged?.Invoke(FarmStorageKind.Silo);
            OnStorageChanged?.Invoke(FarmStorageKind.Barn);
        }
    }
}
