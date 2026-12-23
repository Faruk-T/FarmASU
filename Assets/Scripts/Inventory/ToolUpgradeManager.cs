using System;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Inventory
{
    public enum ToolTier
    {
        Standard = 0,
        Copper = 1,
        Iron = 2,
        Gold = 3
    }

    public readonly struct ToolUpgradeSpec
    {
        public readonly string ToolId;
        public readonly string DisplayName;
        public readonly ToolTier NextTier;
        public readonly int RequiredLevel;
        public readonly int GoldCost;
        public readonly int PlankCost;
        public readonly int BoltCost;
        public readonly string BenefitSummary;

        public ToolUpgradeSpec(
            string toolId,
            string displayName,
            ToolTier nextTier,
            int requiredLevel,
            int goldCost,
            int plankCost,
            int boltCost,
            string benefitSummary)
        {
            ToolId = toolId;
            DisplayName = displayName;
            NextTier = nextTier;
            RequiredLevel = requiredLevel;
            GoldCost = goldCost;
            PlankCost = plankCost;
            BoltCost = boltCost;
            BenefitSummary = benefitSummary;
        }
    }

    /// <summary>
    /// Phase 1 Tool Upgrade & Blacksmith Progression System ("Demirci Atölyesi & Alet Yükseltme"):
    /// Upgrades 5 core tools (Çapa, Sulama Matarası, Orak, Balta, Kazma) across 4 tiers:
    /// Standart (0) -> Bakır (1) -> Demir (2) -> Altın (3).
    /// Grants multi-plot AoE farming (2 / 3 / 5 plots at once), expanded Watering Can capacity,
    /// faster chop/mine/farm speed, bonus Kalas/Cıvata/Harvest yields, and higher durability.
    /// </summary>
    public class ToolUpgradeManager : MonoBehaviour
    {
        public static ToolUpgradeManager Instance { get; private set; }

        public static readonly string[] UpgradableToolIds =
        {
            "hoe",
            "watering_can",
            "scythe",
            "axe",
            "pickaxe"
        };

        // Indexed in exact UpgradableToolIds order (0=hoe, 1=watering_can, 2=scythe, 3=axe, 4=pickaxe)
        private readonly int[] _tiers = new int[5];

        public event Action<string, ToolTier> OnToolUpgraded;
        public event Action OnAnyToolTierChanged;

        public static ToolUpgradeManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            ToolUpgradeManager existing = FindAnyObjectByType<ToolUpgradeManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ToolUpgradeManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ToolUpgradeManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static int GetToolSlotIndex(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;
            string low = itemId.Trim().ToLowerInvariant();
            for (int i = 0; i < UpgradableToolIds.Length; i++)
            {
                if (UpgradableToolIds[i] == low) return i;
            }
            return -1;
        }

        public static ToolTier GetTier(string itemId)
        {
            if (Instance == null) return ToolTier.Standard;
            int idx = GetToolSlotIndex(itemId);
            if (idx < 0) return ToolTier.Standard;
            return (ToolTier)Mathf.Clamp(Instance._tiers[idx], 0, (int)ToolTier.Gold);
        }

        public int[] ExportSaveTiers()
        {
            int[] copy = new int[_tiers.Length];
            Array.Copy(_tiers, copy, _tiers.Length);
            return copy;
        }

        public void LoadSaveTiers(int[] savedTiers)
        {
            Array.Clear(_tiers, 0, _tiers.Length);
            if (savedTiers != null)
            {
                int len = Mathf.Min(_tiers.Length, savedTiers.Length);
                for (int i = 0; i < len; i++)
                {
                    _tiers[i] = Mathf.Clamp(savedTiers[i], 0, (int)ToolTier.Gold);
                }
            }
            OnAnyToolTierChanged?.Invoke();
        }

        public void ResetForNewGame()
        {
            Array.Clear(_tiers, 0, _tiers.Length);
            OnAnyToolTierChanged?.Invoke();
        }

        // =========================================================================
        // GAMEPLAY STAT SCALING HELPERS
        // =========================================================================

        public static string GetTierDisplayName(ToolTier tier)
        {
            switch (tier)
            {
                case ToolTier.Copper: return "Bakır";
                case ToolTier.Iron:   return "Demir";
                case ToolTier.Gold:   return "Altın";
                default:              return "Standart";
            }
        }

        public static Color32 GetTierBadgeColor(ToolTier tier)
        {
            switch (tier)
            {
                case ToolTier.Copper: return new Color32(216, 126, 70, 255);
                case ToolTier.Iron:   return new Color32(174, 198, 224, 255);
                case ToolTier.Gold:   return new Color32(248, 206, 66, 255);
                default:              return new Color32(146, 124, 96, 255);
            }
        }

        public static string GetToolTurkishName(string toolId)
        {
            switch (toolId)
            {
                case "hoe":          return "Çapa";
                case "watering_can": return "Sulama Matarası";
                case "scythe":       return "Orak";
                case "axe":          return "Balta";
                case "pickaxe":      return "Kazma";
                default:             return toolId;
            }
        }

        /// <summary>Total plots affected in a single action (1 -> 2 -> 3 -> 5).</summary>
        public static int GetMultiPlotCount(string toolId)
        {
            switch (GetTier(toolId))
            {
                case ToolTier.Copper: return 2;
                case ToolTier.Iron:   return 3;
                case ToolTier.Gold:   return 5;
                default:              return 1;
            }
        }

        /// <summary>Hold duration multiplier (lower = faster: 1.0 -> 0.80 -> 0.62 -> 0.45).</summary>
        public static float GetHoldDurationMultiplier(string toolId)
        {
            switch (GetTier(toolId))
            {
                case ToolTier.Copper: return 0.80f;
                case ToolTier.Iron:   return 0.62f;
                case ToolTier.Gold:   return 0.45f;
                default:              return 1.00f;
            }
        }

        /// <summary>Durability max uses for Hoe, Scythe, Axe, Pickaxe (48 -> 72 -> 108 -> 160).</summary>
        public static int GetMaxDurabilityFor(string toolId)
        {
            switch (GetTier(toolId))
            {
                case ToolTier.Copper: return 72;
                case ToolTier.Iron:   return 108;
                case ToolTier.Gold:   return 160;
                default:              return ToolDurability.DefaultMaxUses;
            }
        }

        /// <summary>Watering Can total capacity (10 -> 18 -> 28 -> 45).</summary>
        public static int GetWateringCanCapacity(int baseMax = 10)
        {
            switch (GetTier("watering_can"))
            {
                case ToolTier.Copper: return Mathf.Max(baseMax, 18);
                case ToolTier.Iron:   return Mathf.Max(baseMax, 28);
                case ToolTier.Gold:   return Mathf.Max(baseMax, 45);
                default:              return Mathf.Max(1, baseMax);
            }
        }

        /// <summary>Bonus crop chance on Scythe harvest (0% -> 15% -> 30% -> 50%).</summary>
        public static float GetScytheBonusYieldChance()
        {
            switch (GetTier("scythe"))
            {
                case ToolTier.Copper: return 0.15f;
                case ToolTier.Iron:   return 0.30f;
                case ToolTier.Gold:   return 0.50f;
                default:              return 0f;
            }
        }

        /// <summary>Extra Kalas (Axe) or Cıvata (Pickaxe) rolled when clearing trees/boulders.</summary>
        public static int RollBonusNatureDrop(string toolId)
        {
            switch (GetTier(toolId))
            {
                case ToolTier.Copper: return UnityEngine.Random.value < 0.50f ? 1 : 0;
                case ToolTier.Iron:   return 1;
                case ToolTier.Gold:   return 2;
                default:              return 0;
            }
        }

        public static string DescribeCurrentBenefits(string toolId, ToolTier tier)
        {
            switch (toolId)
            {
                case "hoe":
                    return tier == ToolTier.Standard ? "1 tarla • 48 dayanıklılık"
                         : tier == ToolTier.Copper   ? "2 tarla birden • %20 hızlı • 72 dayanıklılık"
                         : tier == ToolTier.Iron     ? "3 tarla birden • %38 hızlı • 108 dayanıklılık"
                                                     : "5 tarla birden • %55 hızlı • 160 dayanıklılık";
                case "watering_can":
                    return tier == ToolTier.Standard ? "10 su kapasitesi • 1 tarla"
                         : tier == ToolTier.Copper   ? "18 su kapasitesi • 2 tarla birden sular"
                         : tier == ToolTier.Iron     ? "28 su kapasitesi • 3 tarla birden sular"
                                                     : "45 su kapasitesi • 5 tarla birden sular";
                case "scythe":
                    return tier == ToolTier.Standard ? "1 tarla biçer • 48 dayanıklılık"
                         : tier == ToolTier.Copper   ? "2 tarla birden • +%15 bereket • 72 dayanıklılık"
                         : tier == ToolTier.Iron     ? "3 tarla birden • +%30 bereket • 108 dayanıklılık"
                                                     : "5 tarla birden • +%50 bereket • 160 dayanıklılık";
                case "axe":
                    return tier == ToolTier.Standard ? "Normal kesim • 48 dayanıklılık"
                         : tier == ToolTier.Copper   ? "%20 hızlı kesim • %50 +1 Kalas • 72 dayanıklılık"
                         : tier == ToolTier.Iron     ? "%38 hızlı kesim • +1 garanti Kalas • 108 dayanıklılık"
                                                     : "%55 hızlı kesim • +2 garanti Kalas • 160 dayanıklılık";
                case "pickaxe":
                    return tier == ToolTier.Standard ? "Normal kırım • 48 dayanıklılık"
                         : tier == ToolTier.Copper   ? "%20 hızlı kırım • %50 +1 Cıvata • 72 dayanıklılık"
                         : tier == ToolTier.Iron     ? "%38 hızlı kırım • +1 garanti Cıvata • 108 dayanıklılık"
                                                     : "%55 hızlı kırım • +2 garanti Cıvata • 160 dayanıklılık";
                default:
                    return string.Empty;
            }
        }

        public static bool TryGetNextUpgradeSpec(string toolId, out ToolUpgradeSpec spec)
        {
            spec = default;
            int idx = GetToolSlotIndex(toolId);
            if (idx < 0) return false;

            ToolTier cur = GetTier(toolId);
            if (cur >= ToolTier.Gold) return false;

            ToolTier next = cur + 1;
            int reqLvl = next == ToolTier.Copper ? 2 : (next == ToolTier.Iron ? 3 : 4);
            int gold   = next == ToolTier.Copper ? 180 : (next == ToolTier.Iron ? 420 : 950);
            int planks = next == ToolTier.Copper ? 3 : (next == ToolTier.Iron ? 5 : 8);
            int bolts  = next == ToolTier.Copper ? 2 : (next == ToolTier.Iron ? 4 : 7);

            spec = new ToolUpgradeSpec(
                toolId,
                GetToolTurkishName(toolId),
                next,
                reqLvl,
                gold,
                planks,
                bolts,
                DescribeCurrentBenefits(toolId, next));
            return true;
        }

        public static int CountAvailableMaterial(string itemId, InventoryController inv)
        {
            int total = 0;
            if (inv != null) total += inv.CountItem(itemId);
            if (FarmStorageManager.Instance != null)
            {
                total += FarmStorageManager.Instance.GetItemCount(FarmStorageKind.Barn, itemId);
                total += FarmStorageManager.Instance.GetItemCount(FarmStorageKind.Silo, itemId);
            }
            return total;
        }

        private static bool ConsumeMaterialFromInventoryOrBarn(string itemId, int amount, InventoryController inv)
        {
            if (amount <= 0 || GameTestMode.UnlimitedResources) return true;
            if (CountAvailableMaterial(itemId, inv) < amount) return false;

            int remaining = amount;
            if (FarmStorageManager.Instance != null && remaining > 0)
            {
                int withdrawn = FarmStorageManager.Instance.TryWithdraw(FarmStorageKind.Barn, itemId, remaining);
                remaining -= withdrawn;
            }
            if (inv != null && remaining > 0)
            {
                int inBag = Mathf.Min(remaining, inv.CountItem(itemId));
                if (inBag > 0 && inv.RemoveItem(itemId, inBag))
                {
                    remaining -= inBag;
                }
            }
            return remaining <= 0;
        }

        public bool TryUpgradeTool(string toolId, out string feedbackMessage)
        {
            feedbackMessage = string.Empty;
            int idx = GetToolSlotIndex(toolId);
            if (idx < 0 || !TryGetNextUpgradeSpec(toolId, out ToolUpgradeSpec spec))
            {
                feedbackMessage = "Bu alet zaten en yüksek (Altın) seviyede!";
                return false;
            }

            int farmLevel = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            if (!GameTestMode.UnlimitedResources && farmLevel < spec.RequiredLevel)
            {
                feedbackMessage = $"{GetTierDisplayName(spec.NextTier)} {spec.DisplayName} için Çiftlik Sv.{spec.RequiredLevel} gerekiyor!";
                return false;
            }

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            int havePlanks = CountAvailableMaterial(FarmStorageManager.PlankItemId, inv);
            int haveBolts  = CountAvailableMaterial(FarmStorageManager.BoltItemId, inv);
            int haveGold   = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            if (!GameTestMode.UnlimitedResources)
            {
                if (haveGold < spec.GoldCost)
                {
                    feedbackMessage = $"Yetersiz para! ({haveGold}$ / {spec.GoldCost}$)";
                    return false;
                }
                if (havePlanks < spec.PlankCost)
                {
                    feedbackMessage = $"Yetersiz Kalas! ({havePlanks} / {spec.PlankCost} Kalas)";
                    return false;
                }
                if (haveBolts < spec.BoltCost)
                {
                    feedbackMessage = $"Yetersiz Cıvata! ({haveBolts} / {spec.BoltCost} Cıvata)";
                    return false;
                }

                if (ClockAndGoldHUD.Instance != null)
                {
                    ClockAndGoldHUD.Instance.AddGold(-spec.GoldCost);
                }

                ConsumeMaterialFromInventoryOrBarn(FarmStorageManager.PlankItemId, spec.PlankCost, inv);
                ConsumeMaterialFromInventoryOrBarn(FarmStorageManager.BoltItemId, spec.BoltCost, inv);
            }

            _tiers[idx] = (int)spec.NextTier;

            // Auto-repair tool durability in inventory or refill Watering Can to new higher max!
            if (toolId == "watering_can")
            {
                WateringCanState wc = FindAnyObjectByType<WateringCanState>(FindObjectsInactive.Include);
                wc?.RefillToMax();
            }
            else if (inv != null)
            {
                for (int s = 0; s < inv.SlotCount; s++)
                {
                    InventorySlot slot = inv.GetSlot(s);
                    if (!slot.IsEmpty && string.Equals(slot.ItemId, toolId, StringComparison.OrdinalIgnoreCase))
                    {
                        slot.Durability = 0; // 0 = full max uses for the new tier
                        inv.SetSlot(s, slot);
                    }
                }
            }

            FarmProgressionManager.Instance?.AddXP(spec.NextTier == ToolTier.Copper ? 18 : (spec.NextTier == ToolTier.Iron ? 32 : 55));
            FarmAudioAndVfxFeedback.PlayCoinReward();

            OnToolUpgraded?.Invoke(toolId, spec.NextTier);
            OnAnyToolTierChanged?.Invoke();

            feedbackMessage = $"{GetTierDisplayName(spec.NextTier)} {spec.DisplayName} dövüldü! ({spec.BenefitSummary})";
            ToastNotificationUI.Show(feedbackMessage, ToastType.Success);
            return true;
        }
    }
}
