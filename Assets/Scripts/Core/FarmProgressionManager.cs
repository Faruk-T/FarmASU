using System;
using FarmASU.Environment;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    public readonly struct FarmLevelRewardInfo
    {
        public readonly int NewLevel;
        public readonly int PreviousSoilLimit;
        public readonly int NewSoilLimit;
        public readonly int GoldBonus;
        public readonly string[] Unlocks;

        public FarmLevelRewardInfo(int newLevel, int prevSoilLimit, int newSoilLimit, int goldBonus, string[] unlocks)
        {
            NewLevel = newLevel;
            PreviousSoilLimit = prevSoilLimit;
            NewSoilLimit = newSoilLimit;
            GoldBonus = goldBonus;
            Unlocks = unlocks ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Manages Hay Day-style Farm Level, XP progression, level-up gold bonuses, and soil plot capacity unlocks.
    /// Level 1 starts with 6 soil plots and unlocks +3 plots per level.
    /// </summary>
    public class FarmProgressionManager : MonoBehaviour
    {
        public const int BaseSoilPlotLimit = 6;
        public const int SoilPlotsPerLevel = 3;

        private static FarmProgressionManager s_instance;

        [Header("Progression State")]
        [SerializeField] private int _level = 1;
        [SerializeField] private int _currentXP = 0;

        public static FarmProgressionManager Instance
        {
            get
            {
                if (s_instance == null)
                {
                    s_instance = FindAnyObjectByType<FarmProgressionManager>();
                }
                return s_instance;
            }
        }

        public int Level => Mathf.Max(1, _level);
        public int CurrentXP => Mathf.Max(0, _currentXP);
        public int RequiredXPForNextLevel => CalculateXPForNextLevel(Level);
        public float LevelProgress01 => Mathf.Clamp01((float)CurrentXP / Mathf.Max(1, RequiredXPForNextLevel));
        public int MaxSoilPlots => CalculateMaxSoilPlots(Level) + (LandExpansionManager.Instance != null ? LandExpansionManager.Instance.TotalBonusSoilPlots : 0);

        /// <summary>Fired whenever XP changes: (level, currentXP, requiredXP).</summary>
        public event Action<int, int, int> OnXPChanged;

        /// <summary>Fired whenever the player levels up: (newLevel, newMaxSoilPlots).</summary>
        public event Action<int, int> OnLevelUp;

        public static FarmProgressionManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            GameObject go = new GameObject("[FarmProgressionManager]");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<FarmProgressionManager>();
            return s_instance;
        }

        public static int CalculateXPForNextLevel(int level)
        {
            int safeLevel = Mathf.Max(1, level);
            int offset = safeLevel - 1;
            // Medium-Strategic pacing: Lv1->2: 60, Lv2->3: 135, Lv3->4: 250, Lv4->5: 405, Lv5->6: 600 (total 1,450 XP)
            return 60 + offset * 55 + offset * offset * 20;
        }

        public static int CalculateMaxSoilPlots(int level)
        {
            int safeLevel = Mathf.Max(1, level);
            return BaseSoilPlotLimit + (safeLevel - 1) * SoilPlotsPerLevel;
        }

        public static int CalculateLevelUpGoldBonus(int newLevel)
        {
            int safeLevel = Mathf.Max(2, newLevel);
            return safeLevel * 35;
        }

        public static FarmLevelRewardInfo GetLevelRewardInfo(int newLevel)
        {
            int lvl = Mathf.Max(2, newLevel);
            int prevPlots = CalculateMaxSoilPlots(lvl - 1);
            int newPlots = CalculateMaxSoilPlots(lvl);
            int goldBonus = CalculateLevelUpGoldBonus(lvl);

            string[] unlocks;
            switch (lvl)
            {
                case 2:
                    unlocks = new[]
                    {
                        "Bölüm 2 — Köy Fırını: Fırın (Ekmek) inşa et ve ilk ekmeğini pişir",
                        "Tüccar & Aletler: Arpa, Mısır tohumu ve Balta (ağaç kes → Kalas)",
                        "Tarla & Dekor: Gübre Varili (fazla mahsul → +%50 büyüme), Fener Direği",
                        "Arazi & Sipariş: 1. Halka parseller ve Arpa/Mısır/Ekmek siparişleri"
                    };
                    break;
                case 3:
                    unlocks = new[]
                    {
                        "Bölüm 3 — Kümes & Bahçe: Tavuk Kümesi ve gezen 3D Tavuklar açıldı",
                        "Yeni Üretim: Yem Değirmeni (Tavuk Yemi), Mısır Ekmeği & Elmalı Turta",
                        "Bahçe & Aletler: Elma Ağacı fidanı, Sulama Yalağı ve Kazma (Civata)",
                        "Arazi & Sipariş: Köşe parseller ve Yumurta/Elma/Turta siparişleri"
                    };
                    break;
                case 4:
                    unlocks = new[]
                    {
                        "Bölüm 4 — Büyük Ahır: 6 bölmeli Hayvan Ahırı ve Holstein İnek açıldı",
                        "Yeni Ekin & Yem: Domates, Şeker Kamışı tohumları ve İnek Yemi",
                        "Modern Tarım: Otomatik Sulama Fıskiyesi (3.6m etki alanı)",
                        "Arazi & Sipariş: 2. Halka Orta Orman ve Süt/Domates siparişleri"
                    };
                    break;
                case 5:
                    unlocks = new[]
                    {
                        "Bölüm 5 — Mandıra & Şeker: Mandıra (Krema & Tereyağı) açıldı",
                        "Yeni Üretim: Şeker Değirmeni (Esmer & Beyaz Şeker) ve Kurabiye",
                        "Bahçe & Mağaza: Kiraz Ağacı fidanı ve Çilek açıldı",
                        "Arazi & Sipariş: 3. Halka Geniş Koru ve tatlı/süt siparişleri"
                    };
                    break;
                case 6:
                    unlocks = new[]
                    {
                        "Bölüm 6 — Vadinin Ustası: Peynir, Kiraz Reçeli ve Şeker Şurubu",
                        "Yem & Ticaret: Koyun Yemi ve Tüccar'da Yün açıldı",
                        "Arazi Genişleme: 4. Halka Dağ Eteği Ovaları artık satın alınabilir",
                        "Sipariş Panosu: En yüksek kazançlı gurme köy siparişleri aktif"
                    };
                    break;
                default:
                    unlocks = new[]
                    {
                        $"Çiftlik Kapasitesi Arttı: Toplam {newPlots} tarla parseli",
                        $"Vadinin Ustası Ödülü: +{goldBonus}$ Altın kasana eklendi",
                        "Tüm üretim binaları, hayvanlar ve gurme köy siparişleri aktif"
                    };
                    break;
            }

            return new FarmLevelRewardInfo(lvl, prevPlots, newPlots, goldBonus, unlocks);
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
            _level = Mathf.Max(1, _level);
            _currentXP = Mathf.Max(0, _currentXP);
        }

        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        public bool IsLevelUnlocked(int requiredLevel)
        {
            return Level >= Mathf.Max(1, requiredLevel);
        }

        public bool CanPlaceSoilPlot(int currentPlotCount)
        {
            if (GameTestMode.UnlimitedResources) return true;
            return currentPlotCount < MaxSoilPlots;
        }

        public void AddXP(int amount, bool showLevelUpToast = true)
        {
            if (amount <= 0) return;

            _currentXP += amount;
            bool leveledUp = false;

            while (_currentXP >= RequiredXPForNextLevel)
            {
                _currentXP -= RequiredXPForNextLevel;
                _level++;
                leveledUp = true;

                int goldBonus = CalculateLevelUpGoldBonus(_level);
                if (ClockAndGoldHUD.Instance != null && goldBonus > 0)
                {
                    ClockAndGoldHUD.Instance.AddGold(goldBonus);
                }

                OnLevelUp?.Invoke(_level, MaxSoilPlots);
                FarmJournalAndAchievementsManager.Instance?.RecordLevelReached(_level);

                if (showLevelUpToast && Application.isPlaying)
                {
                    LevelUpCelebrationUI celebration = LevelUpCelebrationUI.EnsureCreated();
                    if (celebration != null)
                    {
                        celebration.EnqueueLevelUp(GetLevelRewardInfo(_level));
                    }
                    else
                    {
                        ToastNotificationUI.Show(
                            $"Seviye {_level} Oldun! +{goldBonus}$ • Yeni Toprak Limiti: {MaxSoilPlots} parsel",
                            ToastType.Success);
                    }
                }
            }

            OnXPChanged?.Invoke(_level, _currentXP, RequiredXPForNextLevel);

            if (leveledUp)
            {
                Debug.Log($"[FarmProgression] Level Up -> Lv.{_level} (Max Soil Plots: {MaxSoilPlots})");
            }
        }

        public void LoadState(int level, int currentXp)
        {
            _level = Mathf.Max(1, level);
            _currentXP = Mathf.Max(0, currentXp);
            OnXPChanged?.Invoke(_level, _currentXP, RequiredXPForNextLevel);
        }
    }
}
