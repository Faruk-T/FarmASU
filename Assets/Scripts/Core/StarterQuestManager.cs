using System;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    public enum StarterQuestStep
    {
        // Chapter 1 (Sv.1): Miras Çiftlik
        PlantFirstWheat = 0,
        WaterFirstCrop = 1,
        HarvestFirstCrop = 2,
        PlaceFencesOrGate = 3,
        VisitMerchant = 4,
        CompleteFirstOrder = 5,

        // Chapter 2 (Sv.2): Köy Fırını & Balta
        BuildProductionMachine = 6,
        BakeFirstBread = 7,
        ExpandOrCompost = 8,

        // Chapter 3 (Sv.3): Kümes & Yem Değirmeni
        BuildFeedMill = 9,
        BuildChickenCoop = 10,
        PlaceFirstChicken = 11,
        CollectFirstEgg = 12,

        // Chapter 4 (Sv.4): Büyük Ahır & Süt
        BuildAnimalBarn = 13,
        PlaceFirstCow = 14,
        SprinklerOrMilk = 15,

        // Chapter 5 (Sv.5): Mandıra & Şeker Değirmeni
        BuildDairy = 16,
        BuildSugarMill = 17,

        AllCompleted = 18
    }

    public readonly struct StarterQuestInfo
    {
        public readonly StarterQuestStep Step;
        public readonly int ChapterNumber;
        public readonly string ChapterTitle;
        public readonly int RequiredLevel;
        public readonly string Title;
        public readonly string Description;
        public readonly int TargetCount;
        public readonly int RewardGold;
        public readonly int RewardXP;

        public StarterQuestInfo(
            StarterQuestStep step,
            int chapterNumber,
            string chapterTitle,
            int requiredLevel,
            string title,
            string description,
            int targetCount,
            int rewardGold,
            int rewardXP)
        {
            Step = step;
            ChapterNumber = Mathf.Max(1, chapterNumber);
            ChapterTitle = chapterTitle ?? "Miras Çiftlik";
            RequiredLevel = Mathf.Max(1, requiredLevel);
            Title = title;
            Description = description;
            TargetCount = Mathf.Max(1, targetCount);
            RewardGold = rewardGold;
            RewardXP = rewardXP;
        }
    }

    /// <summary>
    /// Tracks Valley of Legacy's 18-step, 5-chapter sequential story guide ("Miras Kalan Vadi"):
    /// - Chapter 1 (Sv.1): Plant -> Water -> Harvest -> Fences -> Merchant -> Order Board
    /// - Chapter 2 (Sv.2): Bakery -> Bake Bread -> Land Expansion / Chop Tree / Compost Barrel
    /// - Chapter 3 (Sv.3): Feed Mill -> Chicken Coop -> Place Chicken -> Collect Egg
    /// - Chapter 4 (Sv.4): Animal Barn -> Place Holstein Cow -> Sprinkler or Milk Cow
    /// - Chapter 5 (Sv.5): Dairy -> Sugar Mill -> Master of the Valley!
    /// Persists cleanly through SaveManager (backwards-compatible with v1..v2 step indices 0..6).
    /// </summary>
    public class StarterQuestManager : MonoBehaviour
    {
        public static StarterQuestManager Instance { get; private set; }

        private static readonly StarterQuestInfo[] Steps =
        {
            // Chapter 1 (Sv.1 — Miras Çiftlik)
            new StarterQuestInfo(StarterQuestStep.PlantFirstWheat,        1, "MİRAS ÇİFTLİK",  1, "İlk Ekim",            "Çapa [1] ile çapala, Buğday Tohumu [4] ek",            1,  15,  8),
            new StarterQuestInfo(StarterQuestStep.WaterFirstCrop,         1, "MİRAS ÇİFTLİK",  1, "Can Suyu",            "Sulama Matarası [2] ile buğdayını sula",               1,  15,  8),
            new StarterQuestInfo(StarterQuestStep.HarvestFirstCrop,       1, "MİRAS ÇİFTLİK",  1, "İlk Hasat",           "Olgunlaşan buğdayı Orak [3] ile biç",                  1,  30, 12),
            new StarterQuestInfo(StarterQuestStep.PlaceFencesOrGate,      1, "MİRAS ÇİFTLİK",  1, "Tarlanı Çevir",       "[B] menüsünden 2 Bahçe Çiti veya Kapı koy",            2,  40, 12),
            new StarterQuestInfo(StarterQuestStep.VisitMerchant,          1, "MİRAS ÇİFTLİK",  1, "Tüccar Ziyareti",     "Tüccarda [E] tohum/balta al veya mahsul sat",          1,  50, 14),
            new StarterQuestInfo(StarterQuestStep.CompleteFirstOrder,     1, "MİRAS ÇİFTLİK",  1, "İlk Sipariş",         "Sipariş Panosundan [E] 1 sipariş teslim et",           1,  75, 16),

            // Chapter 2 (Sv.2 — Köy Fırını & Balta)
            new StarterQuestInfo(StarterQuestStep.BuildProductionMachine, 2, "KÖY FIRINI",     2, "Köy Fırını Kur",      "[B] Yapılar'dan Fırın inşa et",                        1, 110, 22),
            new StarterQuestInfo(StarterQuestStep.BakeFirstBread,         2, "KÖY FIRINI",     2, "İlk Sıcak Ekmek",     "Fırında [E] Ekmek pişir ve hazır olunca topla",        1,  85, 22),
            new StarterQuestInfo(StarterQuestStep.ExpandOrCompost,        2, "KÖY FIRINI",     2, "Arazi & Doğa",        "Satılık Arazi aç, ağaç kes veya Gübre Varili kur",     1, 110, 26),

            // Chapter 3 (Sv.3 — Kümes & Yem Değirmeni)
            new StarterQuestInfo(StarterQuestStep.BuildFeedMill,          3, "KÜMES & BAHÇE",  3, "Yem Değirmeni",       "[B] Yapılar'dan Yem Değirmeni inşa et",                1, 130, 28),
            new StarterQuestInfo(StarterQuestStep.BuildChickenCoop,       3, "KÜMES & BAHÇE",  3, "Tavuk Kümesi",        "[B] Hayvanlar'dan Tavuk Kümesi inşa et",               1, 150, 30),
            new StarterQuestInfo(StarterQuestStep.PlaceFirstChicken,      3, "KÜMES & BAHÇE",  3, "İlk Tavuğun",         "[B] Hayvanlar'dan 1 Tavuk yerleştir",                  1,  90, 26),
            new StarterQuestInfo(StarterQuestStep.CollectFirstEgg,        3, "KÜMES & BAHÇE",  3, "Taze Yumurta",        "Kümes yem/suyunu doldur, Folluktan [E] Yumurta al",    1, 120, 34),

            // Chapter 4 (Sv.4 — Büyük Ahır & Süt)
            new StarterQuestInfo(StarterQuestStep.BuildAnimalBarn,        4, "BÜYÜK AHIR",     4, "Hayvan Ahırı Kur",    "[B] Hayvanlar'dan 6 bölmeli Hayvan Ahırı kur",         1, 220, 45),
            new StarterQuestInfo(StarterQuestStep.PlaceFirstCow,          4, "BÜYÜK AHIR",     4, "Holstein İnek",       "[B] Hayvanlar'dan 1 İnek yerleştir. Otlar, sütü dolunca ahıra girer.",1, 160, 45),
            new StarterQuestInfo(StarterQuestStep.SprinklerOrMilk,        4, "BÜYÜK AHIR",     4, "Modern Çiftlik",      "[B] Tarla'dan Fıskiye kur veya İnek sütü sağ",         1, 180, 50),

            // Chapter 5 (Sv.5 — Mandıra & Şeker Değirmeni)
            new StarterQuestInfo(StarterQuestStep.BuildDairy,             5, "MANDIRA & ŞEKER",5, "Mandıra İnşa Et",     "[B] Yapılar'dan Mandıra kur (Krema & Tereyağı)",       1, 240, 65),
            new StarterQuestInfo(StarterQuestStep.BuildSugarMill,         5, "MANDIRA & ŞEKER",5, "Şeker Değirmeni",     "[B] Yapılar'dan Şeker Değirmeni kur (Vadi Ustası!)",   1, 350, 95)
        };

        private int _currentStepIndex = 0;
        private int _currentProgress = 0;

        public int CurrentStepIndex => _currentStepIndex;
        public int CurrentProgress => _currentProgress;
        public int TotalSteps => Steps.Length;
        public bool IsAllCompleted => _currentStepIndex >= Steps.Length;
        public StarterQuestStep CurrentStep => IsAllCompleted ? StarterQuestStep.AllCompleted : Steps[_currentStepIndex].Step;

        public event Action OnQuestStateChanged;

        public static StarterQuestManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            StarterQuestManager existing = FindAnyObjectByType<StarterQuestManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("StarterQuestManager");
            Instance = go.AddComponent<StarterQuestManager>();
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
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool TryGetActiveQuest(out StarterQuestInfo info)
        {
            if (IsAllCompleted || _currentStepIndex < 0)
            {
                info = default;
                return false;
            }

            info = Steps[_currentStepIndex];
            return true;
        }

        public void ResetToStart()
        {
            _currentStepIndex = 0;
            _currentProgress = 0;
            OnQuestStateChanged?.Invoke();
        }

        public void LoadState(int stepIndex, int progress)
        {
            _currentStepIndex = Mathf.Clamp(stepIndex, 0, Steps.Length);
            if (_currentStepIndex >= Steps.Length)
            {
                _currentProgress = 0;
            }
            else
            {
                _currentProgress = Mathf.Clamp(progress, 0, Steps[_currentStepIndex].TargetCount - 1);
            }
            OnQuestStateChanged?.Invoke();
        }

        public void NotifyCropPlanted(string cropId)
        {
            AdvanceIfActive(StarterQuestStep.PlantFirstWheat, 1);
        }

        public void NotifyPlotWatered()
        {
            AdvanceIfActive(StarterQuestStep.WaterFirstCrop, 1);
        }

        public void NotifyCropHarvested(string cropId)
        {
            AdvanceIfActive(StarterQuestStep.HarvestFirstCrop, 1);
        }

        public void NotifyStructureBuilt(string structureId)
        {
            if (string.IsNullOrEmpty(structureId)) return;

            if (structureId == "wood_fence" || structureId == "fence_gate_wood" ||
                structureId == "fence_gate" || structureId == "fence_post_single" ||
                structureId == "corner_post")
            {
                AdvanceIfActive(StarterQuestStep.PlaceFencesOrGate, 1);
            }
            else if (structureId == "bakery")
            {
                AdvanceIfActive(StarterQuestStep.BuildProductionMachine, 1);
            }
            else if (structureId == "compost_barrel")
            {
                AdvanceIfActive(StarterQuestStep.ExpandOrCompost, 1);
            }
            else if (structureId == "feed_mill")
            {
                AdvanceIfActive(StarterQuestStep.BuildProductionMachine, 1);
                AdvanceIfActive(StarterQuestStep.BuildFeedMill, 1);
            }
            else if (structureId == "chicken_coop_custom")
            {
                AdvanceIfActive(StarterQuestStep.BuildChickenCoop, 1);
            }
            else if (structureId == "farm_chicken")
            {
                AdvanceIfActive(StarterQuestStep.PlaceFirstChicken, 1);
            }
            else if (structureId == "animal_barn_custom")
            {
                AdvanceIfActive(StarterQuestStep.BuildAnimalBarn, 1);
            }
            else if (structureId == "farm_cow")
            {
                AdvanceIfActive(StarterQuestStep.PlaceFirstCow, 1);
            }
            else if (structureId == "sprinkler_basic")
            {
                AdvanceIfActive(StarterQuestStep.SprinklerOrMilk, 1);
            }
            else if (structureId == "dairy")
            {
                AdvanceIfActive(StarterQuestStep.BuildDairy, 1);
            }
            else if (structureId == "sugar_mill")
            {
                AdvanceIfActive(StarterQuestStep.BuildSugarMill, 1);
            }
        }

        public void NotifyMerchantTrade()
        {
            AdvanceIfActive(StarterQuestStep.VisitMerchant, 1);
        }

        public void NotifyOrderCompleted()
        {
            AdvanceIfActive(StarterQuestStep.CompleteFirstOrder, 1);
        }

        public void NotifyProductionCollected(string machineId, string outputItemId)
        {
            if (machineId == "bakery" || string.Equals(outputItemId, "bread", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceIfActive(StarterQuestStep.BakeFirstBread, 1);
            }
        }

        public void NotifyLandExpanded()
        {
            AdvanceIfActive(StarterQuestStep.ExpandOrCompost, 1);
        }

        public void NotifyNatureCleared(bool isTree)
        {
            AdvanceIfActive(StarterQuestStep.ExpandOrCompost, 1);
        }

        public void NotifyAnimalProductCollected(string productItemId)
        {
            if (string.Equals(productItemId, "egg", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceIfActive(StarterQuestStep.CollectFirstEgg, 1);
            }
            else if (string.Equals(productItemId, "cow_milk", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceIfActive(StarterQuestStep.SprinklerOrMilk, 1);
            }
        }

        private void AdvanceIfActive(StarterQuestStep expectedStep, int delta)
        {
            if (IsAllCompleted || delta <= 0) return;

            StarterQuestInfo active = Steps[_currentStepIndex];
            if (active.Step != expectedStep) return;

            _currentProgress += delta;
            if (_currentProgress >= active.TargetCount)
            {
                CompleteCurrentQuest(active);
            }
            else
            {
                OnQuestStateChanged?.Invoke();
            }
        }

        private void CompleteCurrentQuest(StarterQuestInfo completed)
        {
            int prevChapter = completed.ChapterNumber;
            _currentStepIndex++;
            _currentProgress = 0;

            if (ClockAndGoldHUD.Instance != null && completed.RewardGold > 0)
            {
                ClockAndGoldHUD.Instance.AddGold(completed.RewardGold);
            }
            FarmAudioAndVfxFeedback.PlayCoinReward();

            FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
            if (prog != null && completed.RewardXP > 0)
            {
                prog.AddXP(completed.RewardXP);
            }

            if (IsAllCompleted)
            {
                ToastNotificationUI.Show(
                    $"Tebrikler! Vadinin Ustası oldun — tüm hikaye görevleri tamamlandı! (+{completed.RewardGold}g, +{completed.RewardXP} XP)",
                    ToastType.Success);
            }
            else
            {
                StarterQuestInfo next = Steps[_currentStepIndex];
                if (next.ChapterNumber > prevChapter)
                {
                    ToastNotificationUI.Show(
                        $"Bölüm {next.ChapterNumber} Başladı: {next.ChapterTitle}! (+{completed.RewardGold}g, +{completed.RewardXP} XP)",
                        ToastType.Success);
                }
                else
                {
                    ToastNotificationUI.Show(
                        $"Görev Tamamlandı: {completed.Title} (+{completed.RewardGold}g, +{completed.RewardXP} XP)",
                        ToastType.Success);
                }
            }

            OnQuestStateChanged?.Invoke();
        }
    }
}
