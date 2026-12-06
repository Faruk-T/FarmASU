using System;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    public enum StarterQuestStep
    {
        PlantFirstWheat = 0,
        WaterFirstCrop = 1,
        HarvestFirstCrop = 2,
        PlaceFencesOrGate = 3,
        VisitMerchant = 4,
        CompleteFirstOrder = 5,
        BuildProductionMachine = 6,
        AllCompleted = 7
    }

    public readonly struct StarterQuestInfo
    {
        public readonly StarterQuestStep Step;
        public readonly string Title;
        public readonly string Description;
        public readonly int TargetCount;
        public readonly int RewardGold;
        public readonly int RewardXP;

        public StarterQuestInfo(StarterQuestStep step, string title, string description, int targetCount, int rewardGold, int rewardXP)
        {
            Step = step;
            Title = title;
            Description = description;
            TargetCount = Mathf.Max(1, targetCount);
            RewardGold = rewardGold;
            RewardXP = rewardXP;
        }
    }

    /// <summary>
    /// Tracks the Day-1 cozy onboarding guide ("İlk Adımlar / Çiftçi Rehberi"):
    /// Plant → Water → Harvest → Place 2 Fences/Gate → Trade at Merchant → Build 1st Production Machine.
    /// Grants Gold + XP on each step completion and persists cleanly through SaveManager.
    /// </summary>
    public class StarterQuestManager : MonoBehaviour
    {
        public static StarterQuestManager Instance { get; private set; }

        private static readonly StarterQuestInfo[] Steps =
        {
            new StarterQuestInfo(StarterQuestStep.PlantFirstWheat,        "İlk Ekim",         "Çapa [1] ile çapala, Buğday Tohumu [4] ek",     1,  15, 10),
            new StarterQuestInfo(StarterQuestStep.WaterFirstCrop,         "Can Suyu",         "Sulama Matarası [2] ile ektiğin buğdayı sula",  1,  15, 10),
            new StarterQuestInfo(StarterQuestStep.HarvestFirstCrop,       "İlk Hasat",        "Olgunlaşan buğdayı Orak [3] ile hasat et",      1,  30, 15),
            new StarterQuestInfo(StarterQuestStep.PlaceFencesOrGate,      "Tarlanı Çevir",    "[B] menüsünden 2 Bahçe Çiti veya Çit Kapısı koy", 2, 40, 15),
            new StarterQuestInfo(StarterQuestStep.VisitMerchant,          "Tüccar Ziyareti",  "Tüccarda [E] tohum satın al veya mahsul sat",    1,  50, 20),
            new StarterQuestInfo(StarterQuestStep.CompleteFirstOrder,     "İlk Sipariş",      "Sipariş Panosundan [E] 1 sipariş teslim et",     1,  75, 25),
            new StarterQuestInfo(StarterQuestStep.BuildProductionMachine, "Üretime Geç",      "[B] menüsünden Fırın veya Yem Değirmeni kur",    1, 100, 35)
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
            else if (structureId == "bakery" || structureId == "feed_mill" ||
                     structureId == "dairy" || structureId == "sugar_mill")
            {
                AdvanceIfActive(StarterQuestStep.BuildProductionMachine, 1);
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
                    $"Tebrikler! Tüm başlangıç görevleri tamamlandı! (+{completed.RewardGold}g, +{completed.RewardXP} XP)",
                    ToastType.Success);
            }
            else
            {
                ToastNotificationUI.Show(
                    $"Görev Tamamlandı: {completed.Title} (+{completed.RewardGold}g, +{completed.RewardXP} XP)",
                    ToastType.Success);
            }

            OnQuestStateChanged?.Invoke();
        }
    }
}
