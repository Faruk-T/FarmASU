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
        VisitMerchant = 4,          // Buy Axe ("Balta Satın Al")
        CompleteFirstOrder = 5,

        // Chapter 2 (Sv.2): Arazi Aç -> Ağaç Kes -> Köy Fırını -> Ekmek
        UnlockFirstLand = 6,
        ChopTreesForBakery = 7,
        BuildProductionMachine = 8,
        BakeFirstBread = 9,

        // Chapter 3 (Sv.3): Kazma Al -> Kaya Kır -> Yem Değirmeni -> Kümes & Yumurta
        BuyFirstPickaxe = 10,
        MineRocksForMill = 11,
        BuildFeedMill = 12,
        BuildChickenCoop = 13,
        PlaceFirstChicken = 14,
        CollectFirstEgg = 15,

        // Chapter 4 (Sv.4): Büyük Ahır & Süt
        BuildAnimalBarn = 16,
        PlaceFirstCow = 17,
        SprinklerOrMilk = 18,

        // Chapter 5 (Sv.5): Mandıra & Şeker Değirmeni
        BuildDairy = 19,
        BuildSugarMill = 20,

        AllCompleted = 21,

        // Backwards-compat alias
        ExpandOrCompost = UnlockFirstLand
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
            new StarterQuestInfo(StarterQuestStep.PlantFirstWheat,        1, "MİRAS ÇİFTLİK",  1, "İlk Ekim",            "Toprağa yaklaşıp [1] Çapa ile [E] basılı tut, sonra [4] Buğday Tohumu ek",          1,  15,  8),
            new StarterQuestInfo(StarterQuestStep.WaterFirstCrop,         1, "MİRAS ÇİFTLİK",  1, "Can Suyu",            "[2] Sulama Matarasını seç, ektiğin toprağa [E] basılı tutup sula",                  1,  15,  8),
            new StarterQuestInfo(StarterQuestStep.HarvestFirstCrop,       1, "MİRAS ÇİFTLİK",  1, "İlk Hasat",           "Buğday olgunlaşınca [3] Orak seç, [E] basılı tutup biç",                            1,  30, 12),
            new StarterQuestInfo(StarterQuestStep.PlaceFencesOrGate,      1, "MİRAS ÇİFTLİK",  1, "Tarlanı Çevir",       "[B] → ÇİTLER sekmesinden 2 Bahçe Çiti/Kapı seç, yeşil çizgili alana [Sol Tık] koy", 2,  40, 12),
            new StarterQuestInfo(StarterQuestStep.VisitMerchant,          1, "MİRAS ÇİFTLİK",  1, "Balta Satın Al",      "Altın oku takip et, Tüccar tezgahında [E] basıp 1 Balta satın al",                  1,  65, 14),
            new StarterQuestInfo(StarterQuestStep.CompleteFirstOrder,     1, "MİRAS ÇİFTLİK",  1, "İlk Sipariş",         "Ok yönündeki Sipariş Panosuna [E] bas ve 1 siparişi teslim et",                     1,  85, 16),

            // Chapter 2 (Sv.2 — Arazi Aç -> Ağaç Kes -> Köy Fırını -> Ekmek)
            new StarterQuestInfo(StarterQuestStep.UnlockFirstLand,        2, "KÖY FIRINI",     2, "İlk Arazini Aç",      "Altın oku takip et, kırmızı sınır çizgisine gidip [E] bas ve yeni arazi aç",        1, 100, 24),
            new StarterQuestInfo(StarterQuestStep.ChopTreesForBakery,     2, "KÖY FIRINI",     2, "Ağaç Kes & Kalas Al", "Balta ile yeni açtığın arazideki 1 ağaca yaklaşıp [E] basılı tutarak kes",          1,  80, 26),
            new StarterQuestInfo(StarterQuestStep.BuildProductionMachine, 2, "KÖY FIRINI",     2, "Köy Fırını Kur",      "[B] → YAPILAR sekmesinden Fırın seç (3 Kalas), yeşil önerilen alana [Sol Tık] kur", 1, 120, 30),
            new StarterQuestInfo(StarterQuestStep.BakeFirstBread,         2, "KÖY FIRINI",     2, "İlk Sıcak Ekmek",     "Fırına yaklaşıp [E] bas, Ekmek pişir (18 sn) ve hazır olunca [E] ile topla",        1,  95, 32),

            // Chapter 3 (Sv.3 — Kazma Al -> Kaya Kır -> Yem Değirmeni -> Kümes & Yumurta)
            new StarterQuestInfo(StarterQuestStep.BuyFirstPickaxe,        3, "KÜMES & BAHÇE",  2, "Kazma Satın Al",      "Yem Değirmeni için taş/cıvata lazım! Tüccar tezgahından [E] Kazma satın al",        1,  90, 24),
            new StarterQuestInfo(StarterQuestStep.MineRocksForMill,       3, "KÜMES & BAHÇE",  2, "Kaya Kır & Malzeme",  "Kazma ile arazindeki 1 kayayı [E] basılı tutup kır (+2 Cıvata verir)",              1,  95, 26),
            new StarterQuestInfo(StarterQuestStep.BuildFeedMill,          3, "KÜMES & BAHÇE",  3, "Yem Değirmeni Kur",   "(1 ağaç daha kesip 3 Kalas tamamla) [B] → YAPILAR'dan Yem Değirmeni kur",           1, 140, 30),
            new StarterQuestInfo(StarterQuestStep.BuildChickenCoop,       3, "KÜMES & BAHÇE",  3, "Tavuk Kümesi Kur",    "(1 ağaç + 1 kaya ile malzeme topla) [B] → HAYVANLAR'dan Tavuk Kümesi inşa et",      1, 160, 32),
            new StarterQuestInfo(StarterQuestStep.PlaceFirstChicken,      3, "KÜMES & BAHÇE",  3, "İlk Tavuğun",         "[B] → HAYVANLAR sekmesinden 1 Tavuk seç, kümesin yanındaki yeşil alana koy",        1,  95, 28),
            new StarterQuestInfo(StarterQuestStep.CollectFirstEgg,        3, "KÜMES & BAHÇE",  3, "Taze Yumurta",        "Yem Değirmeninde yem üret, kümeste yem/suyu doldur ve Folluktan [E] Yumurta al",    1, 130, 36),

            // Chapter 4 (Sv.4 — Büyük Ahır & Süt)
            new StarterQuestInfo(StarterQuestStep.BuildAnimalBarn,        4, "BÜYÜK AHIR",     4, "Hayvan Ahırı Kur",    "(2 ağaç + 2 kaya ile 6 Kalas, 4 Cıvata topla) [B] → HAYVANLAR'dan Hayvan Ahırı kur",1, 240, 48),
            new StarterQuestInfo(StarterQuestStep.PlaceFirstCow,          4, "BÜYÜK AHIR",     4, "Holstein İnek",       "[B] → HAYVANLAR sekmesinden 1 İnek seç, ahırın yanındaki yeşil alana koy",          1, 165, 45),
            new StarterQuestInfo(StarterQuestStep.SprinklerOrMilk,        4, "BÜYÜK AHIR",     4, "Modern Çiftlik",      "(1 kaya kırıp) [B] → TARLA'dan Fıskiye kur veya ahırdaki İneğe [E] basıp süt sağ",  1, 185, 50),

            // Chapter 5 (Sv.5 — Mandıra & Şeker Değirmeni)
            new StarterQuestInfo(StarterQuestStep.BuildDairy,             5, "MANDIRA & ŞEKER",5, "Mandıra İnşa Et",     "(6 Kalas + 4 Cıvata topla) [B] → YAPILAR'dan Mandıra kur (Krema & Tereyağı)",       1, 250, 65),
            new StarterQuestInfo(StarterQuestStep.BuildSugarMill,         5, "MANDIRA & ŞEKER",5, "Şeker Değirmeni",     "(6 Kalas + 4 Cıvata topla) [B] → YAPILAR'dan Şeker Değirmeni kur (Vadi Ustası!)",   1, 360, 95)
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
            CheckAutoSatisfiedPrerequisiteStep();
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
            CheckAutoSatisfiedPrerequisiteStep();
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
                // Optional bonus decor/farming structure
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

        public void NotifyItemPurchased(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            if (string.Equals(itemId, "axe", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceIfActive(StarterQuestStep.VisitMerchant, 1);
            }
            else if (string.Equals(itemId, "pickaxe", StringComparison.OrdinalIgnoreCase))
            {
                AdvanceIfActive(StarterQuestStep.BuyFirstPickaxe, 1);
            }
        }

        public void NotifyMerchantTrade()
        {
            // Only advance VisitMerchant ("Balta Satın Al") if player now holds an Axe (or in headless unit tests with no inventory).
            FarmASU.Inventory.InventoryController inv = FindAnyObjectByType<FarmASU.Inventory.InventoryController>();
            if (inv == null || inv.CountItem("axe") > 0)
            {
                AdvanceIfActive(StarterQuestStep.VisitMerchant, 1);
            }
            if (inv != null && inv.CountItem("pickaxe") > 0)
            {
                AdvanceIfActive(StarterQuestStep.BuyFirstPickaxe, 1);
            }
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
            AdvanceIfActive(StarterQuestStep.UnlockFirstLand, 1);
        }

        public void NotifyNatureCleared(bool isTree)
        {
            if (isTree)
            {
                AdvanceIfActive(StarterQuestStep.ChopTreesForBakery, 1);
            }
            else
            {
                AdvanceIfActive(StarterQuestStep.MineRocksForMill, 1);
            }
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
                    $"Tebrikler! Vadinin Ustası oldun — tüm hikaye görevleri tamamlandı! (+{completed.RewardGold}$, +{completed.RewardXP} XP)",
                    ToastType.Success);
            }
            else
            {
                StarterQuestInfo next = Steps[_currentStepIndex];
                if (next.ChapterNumber > prevChapter)
                {
                    ToastNotificationUI.Show(
                        $"Bölüm {next.ChapterNumber} Başladı: {next.ChapterTitle}! (+{completed.RewardGold}$, +{completed.RewardXP} XP)",
                        ToastType.Success);
                }
                else
                {
                    ToastNotificationUI.Show(
                        $"Görev Tamamlandı: {completed.Title} (+{completed.RewardGold}$, +{completed.RewardXP} XP)",
                        ToastType.Success);
                }
            }

            OnQuestStateChanged?.Invoke();
            CheckAutoSatisfiedPrerequisiteStep();
        }

        private bool _isCheckingAutoStep;

        private void CheckAutoSatisfiedPrerequisiteStep()
        {
            // Prevent soft-locks if player already bought Axe / Pickaxe or unlocked a Land Parcel earlier!
            if (_isCheckingAutoStep || IsAllCompleted) return;
            _isCheckingAutoStep = true;
            try
            {
                int guard = 0;
                while (!IsAllCompleted && guard++ < 5)
                {
                    StarterQuestStep cur = Steps[_currentStepIndex].Step;
                    if (cur == StarterQuestStep.VisitMerchant)
                    {
                        FarmASU.Inventory.InventoryController inv = FindAnyObjectByType<FarmASU.Inventory.InventoryController>();
                        if (inv != null && inv.CountItem("axe") > 0)
                        {
                            AdvanceIfActive(StarterQuestStep.VisitMerchant, 1);
                            continue;
                        }
                    }
                    else if (cur == StarterQuestStep.UnlockFirstLand)
                    {
                        FarmASU.Environment.LandExpansionManager lem = FarmASU.Environment.LandExpansionManager.Instance;
                        if (lem != null && lem.UnlockedZoneCount > 0)
                        {
                            AdvanceIfActive(StarterQuestStep.UnlockFirstLand, 1);
                            continue;
                        }
                    }
                    else if (cur == StarterQuestStep.BuyFirstPickaxe)
                    {
                        FarmASU.Inventory.InventoryController inv = FindAnyObjectByType<FarmASU.Inventory.InventoryController>();
                        if (inv != null && inv.CountItem("pickaxe") > 0)
                        {
                            AdvanceIfActive(StarterQuestStep.BuyFirstPickaxe, 1);
                            continue;
                        }
                    }
                    break;
                }
            }
            finally
            {
                _isCheckingAutoStep = false;
            }
        }
    }
}
