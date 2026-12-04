using System;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Manages Hay Day-style Farm Level, XP progression, and soil plot capacity unlocks.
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
        public int MaxSoilPlots => CalculateMaxSoilPlots(Level);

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
            return 20 + offset * 15 + offset * offset * 5;
        }

        public static int CalculateMaxSoilPlots(int level)
        {
            int safeLevel = Mathf.Max(1, level);
            return BaseSoilPlotLimit + (safeLevel - 1) * SoilPlotsPerLevel;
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

                OnLevelUp?.Invoke(_level, MaxSoilPlots);

                if (showLevelUpToast && Application.isPlaying)
                {
                    ToastNotificationUI.Show(
                        $"Seviye {_level} Oldun! Yeni Toprak Limiti: {MaxSoilPlots} parsel",
                        ToastType.Success);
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
