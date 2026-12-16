using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    public enum AnimalState
    {
        Hungry = 0,
        Producing = 1,
        ReadyToCollect = 2
    }

    [Serializable]
    public class AnimalSlotRuntime
    {
        public AnimalState State = AnimalState.Hungry;
        public float ElapsedSeconds = 0f;
    }

    /// <summary>
    /// Cozy Hay Day-style Animal Pen (Chicken Coop, Cow Barn, Sheep Pasture).
    /// Animals never die; they cycle Hungry -> [Feed] -> Producing (real-time) -> ReadyToCollect -> [Collect] -> Hungry.
    /// Walk up to the pen and press [E] for fluid bulk collect or bulk feed.
    /// </summary>
    public class FarmAnimalPen : MonoBehaviour, IInteractable
    {
        [Header("Pen Configuration")]
        [SerializeField] private AnimalDefinition _animalDefinition;
        [SerializeField] private int _animalCount = 4;

        [Header("Runtime Animals")]
        [SerializeField] private List<AnimalSlotRuntime> _animals = new List<AnimalSlotRuntime>();

        public AnimalDefinition Definition => _animalDefinition;
        public int AnimalCount => _animals.Count;

        public int HungryCount => CountInState(AnimalState.Hungry);
        public int ProducingCount => CountInState(AnimalState.Producing);
        public int ReadyCount => CountInState(AnimalState.ReadyToCollect);

        public event Action<FarmAnimalPen> OnPenChanged;

        public string InteractionPrompt
        {
            get
            {
                if (_animalDefinition == null) return "Hayvan Barınağı";

                int ready = ReadyCount;
                if (ready > 0)
                {
                    string prodName = _animalDefinition.ProductItem != null ? _animalDefinition.ProductItem.DisplayName : "Ürün";
                    int totalUnits = ready * _animalDefinition.ProductYieldPerAnimal;
                    return $"{_animalDefinition.PenDisplayName} — {totalUnits} {prodName} Topla";
                }

                int hungry = HungryCount;
                if (hungry > 0)
                {
                    string feedName = _animalDefinition.FeedItem != null ? _animalDefinition.FeedItem.DisplayName : "Yem";
                    return $"{_animalDefinition.PenDisplayName} — {hungry} {_animalDefinition.DisplayName} Besle ({feedName})";
                }

                float shortestRem = GetShortestRemainingSeconds();
                return $"{_animalDefinition.PenDisplayName} — Üretimde ({FarmSoilPlot.FormatRemainingTime(shortestRem)})";
            }
        }

        public void Configure(AnimalDefinition def, int initialAnimalCount)
        {
            _animalDefinition = def;
            _animalCount = Mathf.Clamp(initialAnimalCount, 1, def != null ? def.MaxAnimalsInPen : 6);
            EnsureAnimalListInitialized();
        }

        private void Awake()
        {
            EnsureAnimalListInitialized();
        }

        private void OnEnable()
        {
            EnsureAnimalListInitialized();
            SubscribeTick();
        }

        private void Start()
        {
            EnsureAnimalListInitialized();
            SubscribeTick();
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

        private void EnsureAnimalListInitialized()
        {
            int target = Mathf.Max(1, _animalCount);
            if (_animalDefinition != null)
            {
                target = Mathf.Clamp(target, 1, _animalDefinition.MaxAnimalsInPen);
            }

            while (_animals.Count < target)
            {
                _animals.Add(new AnimalSlotRuntime());
            }
            if (_animals.Count > target)
            {
                _animals.RemoveRange(target, _animals.Count - target);
            }
        }

        public void ExportStateForSave(out int[] states, out float[] elapsedSeconds)
        {
            EnsureAnimalListInitialized();
            states = new int[_animals.Count];
            elapsedSeconds = new float[_animals.Count];
            for (int i = 0; i < _animals.Count; i++)
            {
                states[i] = (int)_animals[i].State;
                elapsedSeconds[i] = _animals[i].ElapsedSeconds;
            }
        }

        public void RestoreSavedState(int[] states, float[] elapsedSeconds, float offlineSeconds)
        {
            EnsureAnimalListInitialized();
            if (states != null)
            {
                int count = Mathf.Min(_animals.Count, states.Length);
                for (int i = 0; i < count; i++)
                {
                    _animals[i].State = (AnimalState)Mathf.Clamp(states[i], 0, 2);
                    _animals[i].ElapsedSeconds = (elapsedSeconds != null && i < elapsedSeconds.Length)
                        ? Mathf.Max(0f, elapsedSeconds[i])
                        : 0f;
                }
            }
            if (offlineSeconds > 0f)
            {
                AdvanceProduction(offlineSeconds);
            }
            OnPenChanged?.Invoke(this);
        }

        public bool CanInteract(GameObject interactor) => _animalDefinition != null;

        public void Interact(GameObject interactor)
        {
            if (_animalDefinition == null) return;

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.EnsureInstance();

            // 1. Prioritize collecting ready products
            if (ReadyCount > 0)
            {
                CollectAllReady(inv, storage);
                return;
            }

            // 2. Next, bulk-feed hungry animals
            if (HungryCount > 0)
            {
                int fed = FeedAllHungry(inv, storage);
                if (fed == 0 && Application.isPlaying)
                {
                    string feedName = _animalDefinition.FeedItem != null ? _animalDefinition.FeedItem.DisplayName : "Yem";
                    ToastNotificationUI.Show($"Yeterli {feedName} yok! Yem Değirmeni'nde üret.", ToastType.Warning);
                }
                return;
            }

            // 3. All animals currently producing -> show shortest countdown
            if (Application.isPlaying)
            {
                string rem = FarmSoilPlot.FormatRemainingTime(GetShortestRemainingSeconds());
                ToastNotificationUI.Show($"{_animalDefinition.PenDisplayName}: Hayvanlar üretimde ({rem} kaldı).", ToastType.Info);
            }
        }

        private void HandleFarmTick(float deltaSeconds)
        {
            AdvanceProduction(deltaSeconds);
        }

        public void AdvanceProduction(float deltaSeconds)
        {
            if (_animalDefinition == null || deltaSeconds <= 0f) return;

            AnimalWolfVulnerability vuln = GetComponentInParent<AnimalWolfVulnerability>();
            if (vuln != null && vuln.IsInjured) return;

            float duration = _animalDefinition.ProductionDurationSeconds;
            bool changed = false;

            for (int i = 0; i < _animals.Count; i++)
            {
                AnimalSlotRuntime slot = _animals[i];
                if (slot.State != AnimalState.Producing) continue;

                slot.ElapsedSeconds += deltaSeconds;
                if (slot.ElapsedSeconds >= duration)
                {
                    slot.ElapsedSeconds = duration;
                    slot.State = AnimalState.ReadyToCollect;
                }
                changed = true;
            }

            if (changed)
            {
                OnPenChanged?.Invoke(this);
            }
        }

        /// <summary>
        /// Pasture grazing fills milk. Hungry slots start producing without a feed item.
        /// </summary>
        public int BeginPastureProduction()
        {
            if (_animalDefinition == null) return 0;
            int started = 0;
            for (int i = 0; i < _animals.Count; i++)
            {
                if (_animals[i].State != AnimalState.Hungry) continue;
                _animals[i].State = AnimalState.Producing;
                _animals[i].ElapsedSeconds = 0f;
                started++;
            }

            if (started > 0) OnPenChanged?.Invoke(this);
            return started;
        }

        public int FeedAllHungry(InventoryController inv, FarmStorageManager storage)
        {
            if (_animalDefinition == null) return 0;

            string feedId = _animalDefinition.FeedItem != null ? _animalDefinition.FeedItem.Id : string.Empty;
            int fedCount = 0;

            for (int i = 0; i < _animals.Count; i++)
            {
                if (_animals[i].State != AnimalState.Hungry) continue;

                if (!GameTestMode.UnlimitedResources)
                {
                    if (!TryConsumeOneFeed(feedId, inv, storage))
                    {
                        break;
                    }
                }

                _animals[i].State = AnimalState.Producing;
                _animals[i].ElapsedSeconds = 0f;
                fedCount++;
            }

            if (fedCount > 0)
            {
                if (Application.isPlaying)
                {
                    string dur = FarmSoilPlot.FormatRemainingTime(_animalDefinition.ProductionDurationSeconds);
                    string prodName = _animalDefinition.ProductItem != null ? _animalDefinition.ProductItem.DisplayName : "Ürün";
                    ToastNotificationUI.Show(
                        $"{fedCount} {_animalDefinition.DisplayName} beslendi! ({dur} sonra {prodName} hazır)",
                        ToastType.Success);
                }

                OnPenChanged?.Invoke(this);
            }

            return fedCount;
        }

        public int CollectAllReady(InventoryController inv, FarmStorageManager storage)
        {
            if (_animalDefinition == null || _animalDefinition.ProductItem == null) return 0;

            int totalCollected = 0;
            int collectedAnimals = 0;
            ItemDefinition prod = _animalDefinition.ProductItem;
            int yieldEach = _animalDefinition.ProductYieldPerAnimal;

            for (int i = 0; i < _animals.Count; i++)
            {
                if (_animals[i].State != AnimalState.ReadyToCollect) continue;

                int rem = yieldEach;
                if (inv != null)
                {
                    rem = inv.TryAddItem(prod, rem);
                }
                if (rem > 0 && storage != null)
                {
                    rem = storage.TryDeposit(FarmStorageKind.Barn, prod.Id, rem);
                }

                int added = yieldEach - rem;
                if (added <= 0)
                {
                    break;
                }

                totalCollected += added;
                collectedAnimals++;
                _animals[i].State = AnimalState.Hungry;
                _animals[i].ElapsedSeconds = 0f;
            }

            if (totalCollected > 0)
            {
                int xp = collectedAnimals * _animalDefinition.CollectXP;
                if (xp > 0)
                {
                    FarmProgressionManager.EnsureInstance()?.AddXP(xp);
                }
                StarterQuestManager.Instance?.NotifyAnimalProductCollected(prod.Id);

                if (Application.isPlaying)
                {
                    string xpTxt = xp > 0 ? $" (+{xp} XP)" : "";
                    ToastNotificationUI.Show(
                        $"{_animalDefinition.PenDisplayName}: +{totalCollected} {prod.DisplayName}{xpTxt}",
                        ToastType.Success,
                        prod.Icon);

                    // Bonus upgrade material chance on animal collection too (authentic Hay Day feel!)
                    ItemDatabase itemDb = FruitTreeCatalog.ResolveItemDatabase();
                    ItemDefinition bonusMat = storage != null ? storage.RollHarvestBonusMaterial(inv, itemDb) : null;
                    if (bonusMat != null)
                    {
                        ToastNotificationUI.Show($"Bonus Yükseltme Malzemesi: +1 {bonusMat.DisplayName}!", ToastType.Info, bonusMat.Icon);
                    }
                }

                OnPenChanged?.Invoke(this);
            }
            else if (Application.isPlaying)
            {
                ToastNotificationUI.Show("Çanta ve Ambar dolu! Önce yer açmalısın.", ToastType.Warning);
            }

            return totalCollected;
        }

        public float GetShortestRemainingSeconds()
        {
            if (_animalDefinition == null) return 0f;

            float duration = _animalDefinition.ProductionDurationSeconds;
            float best = float.MaxValue;
            for (int i = 0; i < _animals.Count; i++)
            {
                if (_animals[i].State == AnimalState.Producing)
                {
                    float rem = Mathf.Max(0f, duration - _animals[i].ElapsedSeconds);
                    if (rem < best) best = rem;
                }
            }

            return best < float.MaxValue ? best : 0f;
        }

        private int CountInState(AnimalState state)
        {
            int count = 0;
            for (int i = 0; i < _animals.Count; i++)
            {
                if (_animals[i].State == state) count++;
            }
            return count;
        }

        private static bool TryConsumeOneFeed(string feedId, InventoryController inv, FarmStorageManager storage)
        {
            if (string.IsNullOrEmpty(feedId)) return false;

            if (inv != null && inv.RemoveItem(feedId, 1))
            {
                return true;
            }

            if (storage != null && storage.TryWithdraw(FarmStorageKind.Barn, feedId, 1) > 0)
            {
                return true;
            }

            return false;
        }
    }
}
