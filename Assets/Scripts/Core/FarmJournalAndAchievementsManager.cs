using System;
using System.Collections.Generic;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    [Serializable]
    public class FarmLifetimeStats
    {
        public int TotalCropsPlanted;
        public int TotalCropsHarvested;
        public int TotalStructuresBuilt;
        public int TotalOrdersCompleted;
        public int TotalVillagerSales;
        public int TotalGoldEarned;
    }

    public readonly struct FarmAchievementDef
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Description;
        public readonly int TargetValue;
        public readonly int RewardGold;
        public readonly int RewardXP;

        public FarmAchievementDef(string id, string title, string description, int targetValue, int rewardGold, int rewardXP)
        {
            Id = id;
            Title = title;
            Description = description;
            TargetValue = Mathf.Max(1, targetValue);
            RewardGold = rewardGold;
            RewardXP = rewardXP;
        }
    }

    /// <summary>
    /// Phase 9 Farm Lifetime Ledger & Achievements Manager:
    /// - Tracks lifetime crops planted/harvested, structures built, orders completed, villager sales, and gold earned.
    /// - Evaluates 10 cozy milestone achievements, awarding Gold + XP + golden Toast + Coin SFX on unlock.
    /// - Fully persisted via SaveManager / FarmWorldSaveData.
    /// </summary>
    public class FarmJournalAndAchievementsManager : MonoBehaviour
    {
        public static FarmJournalAndAchievementsManager Instance { get; private set; }

        private static readonly FarmAchievementDef[] Definitions =
        {
            new FarmAchievementDef("first_harvest",    "İlk Başak",          "İlk ekinini hasat et",                        1,   25, 10),
            new FarmAchievementDef("green_thumb",      "Toprak Dostu",       "Toplam 10 tohum ek",                         10,   50, 20),
            new FarmAchievementDef("master_harvester", "Bereketli Eller",    "Toplam 15 ekin hasat et",                    15,  100, 35),
            new FarmAchievementDef("first_builder",    "Çiftlik Mimarı",     "5 yapı, çit veya makine inşa et",             5,   60, 20),
            new FarmAchievementDef("grand_architect",  "Köy Ustası",         "20 yapı, çit veya makine inşa et",           20,  180, 50),
            new FarmAchievementDef("first_order",      "Köyün Tedarikçisi",  "Sipariş Panosundan 1 sipariş teslim et",      1,   50, 20),
            new FarmAchievementDef("order_champion",   "Sipariş Şampiyonu",  "Sipariş Panosundan 5 sipariş tamamla",        5,  200, 60),
            new FarmAchievementDef("villager_friend",  "Köylülerin Gözdesi", "Ziyaretçi köylülere 3 doğrudan satış yap",    3,  120, 35),
            new FarmAchievementDef("gold_collector",   "Altın Kese",         "Toplam 500g altın kazan",                   500,  100, 30),
            new FarmAchievementDef("rising_farmer",    "Yükselen Çiftçi",    "Çiftlik Seviyesi 3'e ulaş",                   3,  150, 40)
        };

        private FarmLifetimeStats _stats = new FarmLifetimeStats();
        private readonly HashSet<string> _unlockedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public FarmLifetimeStats Stats => _stats;
        public int TotalAchievements => Definitions.Length;
        public int UnlockedCount => _unlockedIds.Count;

        public event Action OnJournalUpdated;
        public event Action<FarmAchievementDef> OnAchievementUnlocked;

        public static FarmJournalAndAchievementsManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            FarmJournalAndAchievementsManager existing = FindAnyObjectByType<FarmJournalAndAchievementsManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FarmJournalAndAchievements]");
            Instance = go.AddComponent<FarmJournalAndAchievementsManager>();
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
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static FarmAchievementDef[] GetAllDefinitions() => Definitions;

        public bool IsUnlocked(string achievementId)
        {
            return !string.IsNullOrEmpty(achievementId) && _unlockedIds.Contains(achievementId);
        }

        public int GetCurrentValueFor(string achievementId)
        {
            switch (achievementId)
            {
                case "first_harvest":
                case "master_harvester":
                    return _stats.TotalCropsHarvested;
                case "green_thumb":
                    return _stats.TotalCropsPlanted;
                case "first_builder":
                case "grand_architect":
                    return _stats.TotalStructuresBuilt;
                case "first_order":
                case "order_champion":
                    return _stats.TotalOrdersCompleted;
                case "villager_friend":
                    return _stats.TotalVillagerSales;
                case "gold_collector":
                    return _stats.TotalGoldEarned;
                case "rising_farmer":
                    return FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
                default:
                    return 0;
            }
        }

        public void ResetForNewGame()
        {
            _stats = new FarmLifetimeStats();
            _unlockedIds.Clear();
            OnJournalUpdated?.Invoke();
        }

        public void LoadState(FarmLifetimeStats savedStats, string[] unlockedIds)
        {
            _stats = savedStats ?? new FarmLifetimeStats();
            _unlockedIds.Clear();
            if (unlockedIds != null)
            {
                for (int i = 0; i < unlockedIds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(unlockedIds[i]))
                    {
                        _unlockedIds.Add(unlockedIds[i]);
                    }
                }
            }
            OnJournalUpdated?.Invoke();
        }

        public string[] ExportUnlockedIds()
        {
            string[] arr = new string[_unlockedIds.Count];
            _unlockedIds.CopyTo(arr);
            return arr;
        }

        public void RecordCropPlanted(int count = 1)
        {
            if (count <= 0) return;
            _stats.TotalCropsPlanted += count;
            EvaluateAllAchievements();
        }

        public void RecordCropHarvested(int count = 1)
        {
            if (count <= 0) return;
            _stats.TotalCropsHarvested += count;
            EvaluateAllAchievements();
        }

        public void RecordStructureBuilt(int count = 1)
        {
            if (count <= 0) return;
            _stats.TotalStructuresBuilt += count;
            EvaluateAllAchievements();
        }

        public void RecordOrderCompleted(int goldEarned)
        {
            _stats.TotalOrdersCompleted++;
            if (goldEarned > 0) _stats.TotalGoldEarned += goldEarned;
            EvaluateAllAchievements();
        }

        public void RecordVillagerSale(int goldEarned)
        {
            _stats.TotalVillagerSales++;
            if (goldEarned > 0) _stats.TotalGoldEarned += goldEarned;
            EvaluateAllAchievements();
        }

        public void RecordGoldEarned(int goldEarned)
        {
            if (goldEarned <= 0) return;
            _stats.TotalGoldEarned += goldEarned;
            EvaluateAllAchievements();
        }

        public void RecordLevelReached(int level)
        {
            EvaluateAllAchievements();
        }

        public void EvaluateAllAchievements()
        {
            bool anyNew = false;

            for (int i = 0; i < Definitions.Length; i++)
            {
                FarmAchievementDef def = Definitions[i];
                if (_unlockedIds.Contains(def.Id)) continue;

                int current = GetCurrentValueFor(def.Id);
                if (current >= def.TargetValue)
                {
                    _unlockedIds.Add(def.Id);
                    anyNew = true;

                    if (def.RewardGold > 0)
                    {
                        _stats.TotalGoldEarned += def.RewardGold;
                        if (ClockAndGoldHUD.Instance != null)
                        {
                            ClockAndGoldHUD.Instance.AddGold(def.RewardGold);
                        }
                    }

                    if (def.RewardXP > 0)
                    {
                        FarmProgressionManager.EnsureInstance()?.AddXP(def.RewardXP);
                    }

                    if (Application.isPlaying)
                    {
                        FarmAudioAndVfxFeedback.PlayCoinReward();
                        ToastNotificationUI.Show(
                            $"+ Başarım Açıldı: {def.Title}! (+{def.RewardGold}g, +{def.RewardXP} XP)",
                            ToastType.Success);
                    }

                    OnAchievementUnlocked?.Invoke(def);
                }
            }

            if (anyNew || true)
            {
                OnJournalUpdated?.Invoke();
            }
        }
    }
}
