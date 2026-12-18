using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.Production;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Economy
{
    [Serializable]
    public class FarmOrderRequirement
    {
        public string ItemId;
        public string DisplayName;
        public int RequiredCount;

        public FarmOrderRequirement() { }

        public FarmOrderRequirement(string itemId, string displayName, int requiredCount)
        {
            ItemId = itemId ?? string.Empty;
            DisplayName = displayName ?? itemId ?? string.Empty;
            RequiredCount = Mathf.Max(1, requiredCount);
        }
    }

    [Serializable]
    public class FarmOrderEntry
    {
        public string OrderId;
        public string CustomerName;
        public string FlavorNote;
        public FarmOrderRequirement[] Requirements = Array.Empty<FarmOrderRequirement>();
        public int RewardGold;
        public int RewardXP;
        public float CooldownRemainingSeconds;

        public bool IsOnCooldown => CooldownRemainingSeconds > 0.05f || Requirements == null || Requirements.Length == 0;
    }

    /// <summary>
    /// Phase 5 Hay Day-style Order Board ("Sipariş Panosu") engine:
    /// - Maintains 6 level-aware village order cards asking ONLY for items unlocked at the player's Farm Level.
    /// - Checks combined stock across Player Inventory + Silo + Barn.
    /// - Grants generous Gold (1.35x base) + XP on delivery and immediately posts a new order.
    /// - Supports trashing unwanted orders with a 90s real-time refresh cooldown and full Save/Load persistence.
    /// </summary>
    public class OrderBoardManager : MonoBehaviour
    {
        public const int OrderSlotCount = 6;
        public const float TrashCooldownSeconds = 90f;
        public const float CompletedOrderCooldownSeconds = 35f;
        public const float StockRescueCooldownSeconds = 180f;
        private const float NormalOrderGoldMultiplier = 0.98f;
        private const float StockRescueGoldMultiplier = 0.78f;

        public static OrderBoardManager Instance { get; private set; }

        private readonly struct PoolItem
        {
            public readonly string ItemId;
            public readonly string DisplayName;
            public readonly int UnlockLevel;
            public readonly int BaseValue;
            public readonly int MinQty;
            public readonly int MaxQty;

            public PoolItem(string id, string name, int unlockLevel, int baseValue, int minQty, int maxQty)
            {
                ItemId = id;
                DisplayName = name;
                UnlockLevel = unlockLevel;
                BaseValue = baseValue;
                MinQty = minQty;
                MaxQty = maxQty;
            }
        }

        private static readonly PoolItem[] OrderItemPool =
        {
            // Chapter 1 (Sv.1): Wheat only until player unlocks Barley/Corn/Bakery at Sv.2
            new PoolItem("wheat",       "Buğday",        1, 14, 2, 5),

            // Chapter 2 (Sv.2): Barley, Corn & Bakery Bread
            new PoolItem("barley",      "Arpa",          2, 16, 2, 4),
            new PoolItem("corn",        "Mısır",         2, 22, 2, 4),
            new PoolItem("bread",       "Ekmek",         2, 34, 1, 3),

            // Chapter 3 (Sv.3): Chicken Coop Eggs, Apple Orchard, Cornbread & Apple Pie
            new PoolItem("egg",         "Yumurta",       3, 24, 2, 4),
            new PoolItem("apple",       "Elma",          3, 22, 2, 4),
            new PoolItem("cornbread",   "Mısır Ekmeği",  3, 72, 1, 2),
            new PoolItem("apple_pie",   "Elmalı Turta",  3, 118, 1, 2),

            // Chapter 4 (Sv.4): Tomato, Sugarcane & Cow Milk
            new PoolItem("tomato",      "Domates",       4, 28, 2, 4),
            new PoolItem("sugarcane",   "Şeker Kamışı",  4, 24, 2, 4),
            new PoolItem("cow_milk",    "İnek Sütü",     4, 38, 1, 3),

            // Chapter 5 (Sv.5): Dairy (Cream/Butter), Sugar Mill (Brown/White), Strawberry, Cherry & Cookies
            new PoolItem("strawberry",  "Çilek",         5, 34, 2, 4),
            new PoolItem("cream",       "Krema",         5, 60, 1, 2),
            new PoolItem("butter",      "Tereyağı",      5, 102, 1, 2),
            new PoolItem("brown_sugar", "Esmer Şeker",   5, 42, 1, 2),
            new PoolItem("white_sugar", "Beyaz Şeker",   5, 75, 1, 2),
            new PoolItem("cherry",      "Kiraz",         5, 30, 2, 4),
            new PoolItem("cookie",      "Kurabiye",      5, 105, 1, 2),

            // Chapter 6 (Sv.6+): Master Gourmet Tier
            new PoolItem("cheese",      "Peynir",        6, 148, 1, 2),
            new PoolItem("cherry_jam",  "Kiraz Reçeli",  6, 150, 1, 2),
            new PoolItem("syrup",       "Şurup",         6, 122, 1, 2),
            new PoolItem("wool",        "Yün",           6, 90, 1, 2)
        };

        private static readonly (string Name, string Note)[] VillageCustomers =
        {
            ("Fırıncı Hasan Usta", "Sabah oldu uyuma! Tezgah boş kaldı, acil yolla şunları!"),
            ("Hatçe Nine",         "Ula haylaz, nineni bekletme de şunları çabuk gönder bakem!"),
            ("Pazarcı Ayşe Teyze", "Taze olsun gari! Çürük çıkarsa bütün köye anlatırım ha!"),
            ("Laz Temel Ağa",      "Uyy uşağum acil lazumdur daa, bekletme beni!"),
            ("Trakyalı Recep",     "Abe kızanım şu işi çöz be ya, parası şıkır şıkır peşin!"),
            ("Pastacı Zeynep",     "Pastam sönmek üzere, acil yetiştirmezsen kriz geçiririm!"),
            ("Çiftçi Dede",        "Bizim zamanımızda şafakta teslim ederdik, haydi görek seni yeğen!"),
            ("Muhtar Kazım",       "Resmi mühürlü sipariş! Geç kalırsan tutanak tutarım ha!")
        };

        private readonly FarmOrderEntry[] _slots = new FarmOrderEntry[OrderSlotCount];
        private int _totalCompletedOrders;
        private int _orderCounter = 1;
        private float _stockRescueCooldown;
        private bool _initialized;

        public int TotalCompletedOrders => _totalCompletedOrders;

        public event Action OnOrdersChanged;

        public static OrderBoardManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            OrderBoardManager existing = FindAnyObjectByType<OrderBoardManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                existing.EnsureInitialized();
                return existing;
            }

            GameObject go = new GameObject("OrderBoardManager");
            Instance = go.AddComponent<OrderBoardManager>();
            Instance.EnsureInitialized();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (FarmProgressionManager.Instance != null)
            {
                FarmProgressionManager.Instance.OnLevelUp -= HandleFarmLevelUp;
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleFarmLevelUp(int newLevel, int newMaxPlots)
        {
            if (!_initialized) return;
            // Refresh half of the board immediately with newly unlocked variety!
            for (int i = 1; i < _slots.Length; i += 2)
            {
                if (_slots[i] == null || _slots[i].CooldownRemainingSeconds <= 0f)
                {
                    _slots[i] = GenerateOrderForCurrentLevel(i);
                }
            }
            OnOrdersChanged?.Invoke();
        }

        private void Update()
        {
            if (!_initialized) return;

            float dt = Time.deltaTime * Mathf.Max(0.1f, GameTestMode.GrowthSpeedMultiplier);
            if (_stockRescueCooldown > 0f)
            {
                _stockRescueCooldown = Mathf.Max(0f, _stockRescueCooldown - dt);
            }
            bool anyRefreshed = false;

            for (int i = 0; i < _slots.Length; i++)
            {
                FarmOrderEntry slot = _slots[i];
                if (slot != null && slot.CooldownRemainingSeconds > 0f)
                {
                    slot.CooldownRemainingSeconds = Mathf.Max(0f, slot.CooldownRemainingSeconds - dt);
                    if (slot.CooldownRemainingSeconds <= 0.01f)
                    {
                        _slots[i] = GenerateOrderForCurrentLevel(i);
                        anyRefreshed = true;
                    }
                }
            }

            if (anyRefreshed)
            {
                OnOrdersChanged?.Invoke();
            }
        }

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (FarmProgressionManager.Instance != null)
            {
                FarmProgressionManager.Instance.OnLevelUp -= HandleFarmLevelUp;
                FarmProgressionManager.Instance.OnLevelUp += HandleFarmLevelUp;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] == null)
                {
                    _slots[i] = GenerateOrderForCurrentLevel(i);
                }
            }
        }

        public void ResetForNewGame()
        {
            _initialized = true;
            _totalCompletedOrders = 0;
            _stockRescueCooldown = 0f;
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = GenerateOrderForCurrentLevel(i);
            }
            OnOrdersChanged?.Invoke();
        }

        public FarmOrderEntry GetOrder(int slotIndex)
        {
            EnsureInitialized();
            if (slotIndex < 0 || slotIndex >= _slots.Length) return null;
            return _slots[slotIndex];
        }

        public FarmOrderEntry[] ExportOrdersForSave()
        {
            EnsureInitialized();
            FarmOrderEntry[] copy = new FarmOrderEntry[_slots.Length];
            for (int i = 0; i < _slots.Length; i++)
            {
                copy[i] = _slots[i];
            }
            return copy;
        }

        public void LoadState(FarmOrderEntry[] savedOrders, int completedCount)
        {
            _initialized = true;
            _totalCompletedOrders = Mathf.Max(0, completedCount);

            for (int i = 0; i < _slots.Length; i++)
            {
                if (savedOrders != null && i < savedOrders.Length && savedOrders[i] != null)
                {
                    _slots[i] = savedOrders[i];
                }
                else
                {
                    _slots[i] = GenerateOrderForCurrentLevel(i);
                }
            }

            // Migrate legacy all-wheat saved boards (when player is level 2+) without wiping trash cooldowns
            bool allWheatOnly = true;
            bool hasAnyRequirement = false;
            for (int i = 0; i < _slots.Length; i++)
            {
                FarmOrderEntry entry = _slots[i];
                if (entry == null || entry.Requirements == null) continue;
                for (int r = 0; r < entry.Requirements.Length; r++)
                {
                    hasAnyRequirement = true;
                    if (!string.Equals(entry.Requirements[r].ItemId, "wheat", StringComparison.OrdinalIgnoreCase))
                    {
                        allWheatOnly = false;
                        break;
                    }
                }
                if (!allWheatOnly) break;
            }

            if (hasAnyRequirement && allWheatOnly)
            {
                for (int i = 1; i < _slots.Length; i++)
                {
                    _slots[i] = GenerateOrderForCurrentLevel(i);
                }
            }

            OnOrdersChanged?.Invoke();
        }

        /// <summary>
        /// Balanced anti-soft-lock lifeline (never spammable):
        /// Triggers ONLY when ALL active slots on the board are unfulfillable (0 completable orders)
        /// AND the 180s rescue cooldown has elapsed. Refreshes at most 1 slot with a modest-gold (0.78x)
        /// order using items the player currently owns, preventing economy deadlocks without enabling easy gold farming.
        /// </summary>
        public void EnsureBoardHasPlayableOrders(bool notify = true)
        {
            EnsureInitialized();
            if (GameTestMode.UnlimitedResources) return;
            if (_stockRescueCooldown > 0.05f) return;

            List<PoolItem> ownedPool = GetCurrentlyOwnedPoolItems();
            if (ownedPool.Count == 0) return;

            int activeCount = 0;
            int completableCount = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                FarmOrderEntry entry = _slots[i];
                if (entry == null || entry.IsOnCooldown) continue;
                activeCount++;
                if (CanFulfillOrder(i)) completableCount++;
            }

            // Only intervene if the board is genuinely deadlocked (0 completable out of active slots)
            if (activeCount == 0 || completableCount > 0) return;

            for (int i = 0; i < _slots.Length; i++)
            {
                FarmOrderEntry entry = _slots[i];
                if (entry == null || entry.IsOnCooldown) continue;

                _slots[i] = GenerateOwnedStockOrder(ownedPool);
                _stockRescueCooldown = StockRescueCooldownSeconds;
                if (notify)
                {
                    OnOrdersChanged?.Invoke();
                }
                return;
            }
        }

        public int GetTotalOwnedCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;

            int total = 0;
            InventoryController inv = FindAnyObjectByType<InventoryController>(FindObjectsInactive.Include);
            if (inv != null)
            {
                total += inv.CountItem(itemId);
            }

            FarmStorageManager storage = FarmStorageManager.Instance;
            if (storage != null)
            {
                total += storage.GetItemCount(FarmStorageKind.Silo, itemId);
                total += storage.GetItemCount(FarmStorageKind.Barn, itemId);
            }

            return total;
        }

        public bool CanFulfillOrder(int slotIndex)
        {
            FarmOrderEntry order = GetOrder(slotIndex);
            if (order == null || order.IsOnCooldown) return false;
            if (GameTestMode.UnlimitedResources) return true;

            for (int i = 0; i < order.Requirements.Length; i++)
            {
                FarmOrderRequirement req = order.Requirements[i];
                if (req == null) continue;
                if (GetTotalOwnedCount(req.ItemId) < req.RequiredCount)
                {
                    return false;
                }
            }
            return true;
        }

        public bool TryFulfillOrder(int slotIndex)
        {
            FarmOrderEntry order = GetOrder(slotIndex);
            if (order == null || order.IsOnCooldown) return false;

            if (!CanFulfillOrder(slotIndex))
            {
                ToastNotificationUI.Show("Bu siparişi tamamlamak için yeterli ürünün yok!", ToastType.Warning);
                return false;
            }

            // Consume items across Inventory -> Silo -> Barn
            if (!GameTestMode.UnlimitedResources)
            {
                for (int i = 0; i < order.Requirements.Length; i++)
                {
                    FarmOrderRequirement req = order.Requirements[i];
                    if (req == null) continue;
                    ConsumeFromAllSources(req.ItemId, req.RequiredCount);
                }
            }

            int gold = order.RewardGold;
            int xp = order.RewardXP;
            string customer = order.CustomerName;

            // Apply Phase 2 Village Relationship perks & active Village Festival multipliers
            float goldMult = 1f;
            float xpMult = 1f;
            string primaryItemId = (order.Requirements != null && order.Requirements.Length > 0 && order.Requirements[0] != null)
                ? order.Requirements[0].ItemId
                : null;

            VillageRelationshipManager rel = VillageRelationshipManager.EnsureInstance();
            if (rel != null)
            {
                goldMult *= rel.GetGoldBonusMultiplier(primaryItemId);
                xpMult *= rel.GetXpBonusMultiplier();
            }

            VillageEventManager ev = VillageEventManager.Instance;
            if (ev != null)
            {
                goldMult *= ev.GetEventGoldMultiplier(primaryItemId);
                xpMult *= ev.GetEventXpMultiplier(primaryItemId);
            }

            gold = Mathf.Max(1, Mathf.RoundToInt(gold * goldMult));
            xp = Mathf.Max(1, Mathf.RoundToInt(xp * xpMult));

            if (ClockAndGoldHUD.Instance != null && gold > 0)
            {
                ClockAndGoldHUD.Instance.AddGold(gold);
            }

            FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
            if (prog != null && xp > 0)
            {
                prog.AddXP(xp);
            }

            _totalCompletedOrders++;
            // Put delivered slot on a brief 35s courier cooldown instead of instant infinite-click refills
            _slots[slotIndex] = new FarmOrderEntry
            {
                OrderId = $"delivered_cd_{slotIndex}",
                CustomerName = "Kurye Yolda...",
                FlavorNote = "Sipariş teslim edildi, yeni köy talebi yolda.",
                Requirements = Array.Empty<FarmOrderRequirement>(),
                RewardGold = 0,
                RewardXP = 0,
                CooldownRemainingSeconds = CompletedOrderCooldownSeconds
            };

            string bonusTag = goldMult > 1.02f ? " ★Bonus!" : "";
            ToastNotificationUI.Show(
                $"{customer} siparişi teslim edildi! (+{gold}$, +{xp} XP, +18 Güven{bonusTag})",
                ToastType.Success);

            rel?.AddTrustByName(customer, 18);
            FarmAudioAndVfxFeedback.PlayCoinReward();
            StarterQuestManager.Instance?.NotifyOrderCompleted();
            FarmJournalAndAchievementsManager.Instance?.RecordOrderCompleted(gold);
            OnOrdersChanged?.Invoke();
            return true;
        }

        public bool TrashOrder(int slotIndex)
        {
            FarmOrderEntry order = GetOrder(slotIndex);
            if (order == null || order.IsOnCooldown) return false;

            _slots[slotIndex] = new FarmOrderEntry
            {
                OrderId = $"cooldown_{slotIndex}",
                CustomerName = "Yeni Sipariş Bekleniyor...",
                FlavorNote = "Kurye yeni sipariş getiriyor.",
                Requirements = Array.Empty<FarmOrderRequirement>(),
                RewardGold = 0,
                RewardXP = 0,
                CooldownRemainingSeconds = TrashCooldownSeconds
            };

            OnOrdersChanged?.Invoke();
            return true;
        }

        private void ConsumeFromAllSources(string itemId, int amount)
        {
            int remaining = amount;
            if (remaining <= 0) return;

            InventoryController inv = FindAnyObjectByType<InventoryController>(FindObjectsInactive.Include);
            if (inv != null && remaining > 0)
            {
                int inInv = inv.CountItem(itemId);
                int take = Mathf.Min(inInv, remaining);
                if (take > 0 && inv.RemoveItem(itemId, take))
                {
                    remaining -= take;
                }
            }

            FarmStorageManager storage = FarmStorageManager.Instance;
            if (storage != null && remaining > 0)
            {
                int inSilo = storage.GetItemCount(FarmStorageKind.Silo, itemId);
                int takeSilo = Mathf.Min(inSilo, remaining);
                if (takeSilo > 0)
                {
                    remaining -= storage.TryWithdraw(FarmStorageKind.Silo, itemId, takeSilo);
                }
            }

            if (storage != null && remaining > 0)
            {
                int inBarn = storage.GetItemCount(FarmStorageKind.Barn, itemId);
                int takeBarn = Mathf.Min(inBarn, remaining);
                if (takeBarn > 0)
                {
                    remaining -= storage.TryWithdraw(FarmStorageKind.Barn, itemId, takeBarn);
                }
            }
        }

        private FarmOrderEntry GenerateOrderForCurrentLevel(int slotHint)
        {
            int level = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;

            bool hasCoop = ChickenCoopController.ActiveCoops.Count > 0;
            bool hasBarn = AnimalBarnController.ActiveBarns.Count > 0;
            bool hasAnyMachine = FindAnyObjectByType<ProductionMachine>(FindObjectsInactive.Exclude) != null;

            List<PoolItem> eligible = new List<PoolItem>();
            List<PoolItem> aspirational = new List<PoolItem>();

            for (int i = 0; i < OrderItemPool.Length; i++)
            {
                PoolItem p = OrderItemPool[i];
                if (p.UnlockLevel > level) continue;

                bool needsMissingFacility =
                    (RequiresCoopEggs(p.ItemId) && !hasCoop && GetTotalOwnedCount(p.ItemId) <= 0) ||
                    (RequiresBarnAnimals(p.ItemId) && !hasBarn && GetTotalOwnedCount(p.ItemId) <= 0) ||
                    (RequiresProductionMachine(p.ItemId) && !hasAnyMachine && GetTotalOwnedCount(p.ItemId) <= 0);

                if (needsMissingFacility)
                {
                    aspirational.Add(p);
                }
                else
                {
                    eligible.Add(p);
                }
            }

            // Occasionally include 1 aspirational item (22% chance) to motivate building new coops/barns/machines
            if (aspirational.Count > 0 && UnityEngine.Random.value < 0.22f)
            {
                eligible.Add(aspirational[UnityEngine.Random.Range(0, aspirational.Count)]);
            }

            if (eligible.Count == 0)
            {
                eligible.Add(OrderItemPool[0]);
            }

            // Slot 0 at Level 1 always requests easy starter Wheat so Day-1 players can deliver their very first harvest!
            int reqCount = level <= 1
                ? (slotHint == 0 ? 1 : Mathf.Min(eligible.Count, UnityEngine.Random.Range(1, 3)))
                : Mathf.Min(eligible.Count, UnityEngine.Random.Range(1, level >= 3 ? 4 : 3));

            List<PoolItem> picked = new List<PoolItem>(reqCount);
            if (level <= 1 && slotHint == 0)
            {
                picked.Add(OrderItemPool[0]); // Buğday
            }
            else
            {
                List<PoolItem> bag = new List<PoolItem>(eligible);
                for (int r = 0; r < reqCount && bag.Count > 0; r++)
                {
                    int idx = UnityEngine.Random.Range(0, bag.Count);
                    picked.Add(bag[idx]);
                    bag.RemoveAt(idx);
                }
            }

            FarmOrderRequirement[] reqs = new FarmOrderRequirement[picked.Count];
            int totalBaseValue = 0;
            for (int i = 0; i < picked.Count; i++)
            {
                PoolItem item = picked[i];
                int qty = (level <= 1 && slotHint == 0)
                    ? 2
                    : UnityEngine.Random.Range(item.MinQty, item.MaxQty + 1);
                reqs[i] = new FarmOrderRequirement(item.ItemId, item.DisplayName, qty);
                totalBaseValue += item.BaseValue * qty;
            }

            return BuildOrderEntry(reqs, totalBaseValue, NormalOrderGoldMultiplier);
        }

        private List<PoolItem> GetCurrentlyOwnedPoolItems()
        {
            List<PoolItem> owned = new List<PoolItem>();
            for (int i = 0; i < OrderItemPool.Length; i++)
            {
                if (GetTotalOwnedCount(OrderItemPool[i].ItemId) >= 1)
                {
                    owned.Add(OrderItemPool[i]);
                }
            }
            return owned;
        }

        private FarmOrderEntry GenerateOwnedStockOrder(List<PoolItem> ownedPool)
        {
            int maxKinds = Mathf.Min(ownedPool.Count, UnityEngine.Random.Range(1, 3));
            List<PoolItem> bag = new List<PoolItem>(ownedPool);
            List<PoolItem> picked = new List<PoolItem>(maxKinds);

            for (int i = 0; i < maxKinds && bag.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, bag.Count);
                picked.Add(bag[idx]);
                bag.RemoveAt(idx);
            }

            FarmOrderRequirement[] reqs = new FarmOrderRequirement[picked.Count];
            int totalBaseValue = 0;
            for (int i = 0; i < picked.Count; i++)
            {
                PoolItem item = picked[i];
                int have = Mathf.Max(1, GetTotalOwnedCount(item.ItemId));
                int maxAsk = Mathf.Min(item.MaxQty, have);
                int minAsk = Mathf.Min(item.MinQty, maxAsk);
                int qty = UnityEngine.Random.Range(minAsk, maxAsk + 1);

                reqs[i] = new FarmOrderRequirement(item.ItemId, item.DisplayName, qty);
                totalBaseValue += item.BaseValue * qty;
            }

            return BuildOrderEntry(reqs, totalBaseValue, StockRescueGoldMultiplier);
        }

        private FarmOrderEntry BuildOrderEntry(FarmOrderRequirement[] reqs, int totalBaseValue, float goldMultiplier)
        {
            int rewardGold = Mathf.Max(15, Mathf.RoundToInt(totalBaseValue * goldMultiplier));
            int rewardXP = Mathf.Max(8, Mathf.RoundToInt(totalBaseValue * 0.22f) + (reqs.Length * 4));

            var cust = VillageCustomers[UnityEngine.Random.Range(0, VillageCustomers.Length)];
            return new FarmOrderEntry
            {
                OrderId = $"ord_{_orderCounter++}",
                CustomerName = cust.Name,
                FlavorNote = cust.Note,
                Requirements = reqs,
                RewardGold = rewardGold,
                RewardXP = rewardXP,
                CooldownRemainingSeconds = 0f
            };
        }

        private static bool RequiresCoopEggs(string id)
        {
            return id == "egg" || id == "cornbread" || id == "apple_pie" || id == "cookie";
        }

        private static bool RequiresBarnAnimals(string id)
        {
            return id == "cow_milk" || id == "cream" || id == "butter" || id == "cheese" || id == "wool";
        }

        private static bool RequiresProductionMachine(string id)
        {
            return id == "bread" || id == "cornbread" || id == "apple_pie" || id == "cookie"
                || id == "cream" || id == "butter" || id == "cheese"
                || id == "brown_sugar" || id == "white_sugar" || id == "cherry_jam" || id == "syrup";
        }
    }
}
