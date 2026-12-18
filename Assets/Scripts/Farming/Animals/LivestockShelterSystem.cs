using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Inventory;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.Farming.Animals
{
    public enum LivestockSpecies
    {
        Chicken = 0,
        Cow = 1,
        Sheep = 2
    }

    public readonly struct LivestockSpeciesSpec
    {
        public readonly LivestockSpecies Species;
        public readonly string DisplayName;
        public readonly string PluralName;
        public readonly string FeedItemId;
        public readonly string FeedDisplayName;
        public readonly string ProductItemId;
        public readonly string ProductDisplayName;
        public readonly int BuyGoldCost;
        public readonly int UnlockLevel;
        public readonly int MaxCount;
        public readonly float ProductionDurationSeconds;
        public readonly int CollectXP;

        public LivestockSpeciesSpec(
            LivestockSpecies species,
            string displayName,
            string pluralName,
            string feedItemId,
            string feedDisplayName,
            string productItemId,
            string productDisplayName,
            int buyGoldCost,
            int unlockLevel,
            int maxCount,
            float productionDurationSeconds,
            int collectXP)
        {
            Species = species;
            DisplayName = displayName;
            PluralName = pluralName;
            FeedItemId = feedItemId;
            FeedDisplayName = feedDisplayName;
            ProductItemId = productItemId;
            ProductDisplayName = productDisplayName;
            BuyGoldCost = buyGoldCost;
            UnlockLevel = unlockLevel;
            MaxCount = maxCount;
            ProductionDurationSeconds = productionDurationSeconds;
            CollectXP = collectXP;
        }
    }

    [Serializable]
    public class LivestockSlotData
    {
        public int Species; // (int)LivestockSpecies
        public int State;   // (int)AnimalState (0=Hungry, 1=Producing, 2=ReadyToCollect)
        public float ElapsedSeconds;

        public LivestockSlotData() { }

        public LivestockSlotData(LivestockSpecies species, AnimalState state = AnimalState.Hungry, float elapsed = 0f)
        {
            Species = (int)species;
            State = (int)state;
            ElapsedSeconds = Mathf.Max(0f, elapsed);
        }
    }

    /// <summary>
    /// Central specs & runtime ItemDatabase registration for Hay Day livestock items
    /// (Tavuk Yemi, İnek Yemi, Koyun Yemi, Yumurta, İnek Sütü, Yün).
    /// </summary>
    public static class LivestockCatalog
    {
        public const string ChickenFeedId = "feed_chicken";
        public const string CowFeedId = "feed_cow";
        public const string SheepFeedId = "feed_sheep";

        public static readonly LivestockSpeciesSpec ChickenSpec = new LivestockSpeciesSpec(
            LivestockSpecies.Chicken, "Tavuk", "Tavuklar",
            "feed_chicken", "Tavuk Yemi",
            "egg", "Yumurta",
            buyGoldCost: 40, unlockLevel: 1, maxCount: 6,
            productionDurationSeconds: 150f, collectXP: 3);

        public static readonly LivestockSpeciesSpec CowSpec = new LivestockSpeciesSpec(
            LivestockSpecies.Cow, "İnek", "İnekler",
            "feed_cow", "İnek Yemi",
            "cow_milk", "İnek Sütü",
            buyGoldCost: 90, unlockLevel: 2, maxCount: 5,
            productionDurationSeconds: 240f, collectXP: 5);

        public static readonly LivestockSpeciesSpec SheepSpec = new LivestockSpeciesSpec(
            LivestockSpecies.Sheep, "Koyun", "Koyunlar",
            "feed_sheep", "Koyun Yemi",
            "wool", "Yün",
            buyGoldCost: 110, unlockLevel: 3, maxCount: 5,
            productionDurationSeconds: 320f, collectXP: 7);

        public static LivestockSpeciesSpec GetSpec(LivestockSpecies species)
        {
            switch (species)
            {
                case LivestockSpecies.Cow: return CowSpec;
                case LivestockSpecies.Sheep: return SheepSpec;
                default: return ChickenSpec;
            }
        }

        public static void EnsureLivestockItemsRegistered(ItemDatabase db = null)
        {
            db = FruitTreeCatalog.ResolveItemDatabase(db);
            EnsureItem(db, "feed_chicken", "Tavuk Yemi", ItemCategory.Feed, 12, "Tavukları beslemek için taze tahıl yemi.", new Color32(222, 188, 92, 255), new Color32(154, 114, 46, 255));
            EnsureItem(db, "feed_cow", "İnek Yemi", ItemCategory.Feed, 18, "İnekler için besleyici mısır ve arpa yemi.", new Color32(198, 152, 68, 255), new Color32(104, 146, 62, 255));
            EnsureItem(db, "feed_sheep", "Koyun Yemi", ItemCategory.Feed, 20, "Koyunlar için doğal buğday ve arpa yemi.", new Color32(174, 196, 102, 255), new Color32(118, 86, 46, 255));
            EnsureItem(db, "egg", "Yumurta", ItemCategory.AnimalProduct, 22, "Tavuk kümesinden toplanmış taze köy yumurtası.", new Color32(246, 238, 214, 255), new Color32(226, 178, 88, 255));
            EnsureItem(db, "cow_milk", "İnek Sütü", ItemCategory.AnimalProduct, 45, "İneklerden sağılmış taze süt.", new Color32(246, 248, 252, 255), new Color32(118, 168, 212, 255));
            EnsureItem(db, "wool", "Yün", ItemCategory.AnimalProduct, 55, "Koyunlardan kırkılmış yumuşak doğal yün.", new Color32(238, 234, 222, 255), new Color32(186, 172, 152, 255));
        }

        public static ItemDefinition GetOrCreateItem(string id, ItemDatabase db = null)
        {
            db = FruitTreeCatalog.ResolveItemDatabase(db);
            EnsureLivestockItemsRegistered(db);
            return db != null ? db.GetItem(id) : null;
        }

        private static void EnsureItem(ItemDatabase db, string id, string displayName, ItemCategory cat, int price, string desc, Color32 c1, Color32 c2)
        {
            if (db == null || db.GetItem(id) != null) return;
            ItemDefinition def = ScriptableObject.CreateInstance<ItemDefinition>();
            Sprite icon = FruitTreeCatalog.GetOrCreateIcon(id, c1, c2);
            def.Initialize(id, displayName, 99, icon, null, cat, desc, price);
            db.RegisterRuntimeItem(def);
        }
    }

    /// <summary>
    /// Playable Livestock Shelter attached automatically to placed Chicken Coops ("chicken_coop_custom")
    /// and Animal Barns ("animal_barn_custom"):
    /// - Buy Chickens (Coop) or Cows & Sheep (Barn) with Gold -> spawns cute wandering 3D animals outside!
    /// - Feed hungry animals using Feed Mill feed (Inventory + Barn) -> real-time production via FarmTickManager.
    /// - Collect fresh Eggs, Milk, and Wool into Barn/Inventory + XP + bonus upgrade drop roll.
    /// - Syncs chicken count with CoopEggNestInteractable and persists fully via SaveManager!
    /// </summary>
    public class LivestockShelterInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string _structureId = "chicken_coop_custom";
        [SerializeField] private string _shelterTitle = "Tavuk Kümesi";
        [SerializeField] private LivestockSpecies[] _supportedSpecies = { LivestockSpecies.Chicken };

        private readonly List<LivestockSlotData> _animals = new List<LivestockSlotData>();
        private readonly List<GameObject> _visualAnimals = new List<GameObject>();
        private Transform _animalsRoot;
        private CoopEggNestInteractable _linkedEggNest;

        public string StructureId => _structureId;
        public string ShelterTitle => _shelterTitle;
        public LivestockSpecies[] SupportedSpecies => _supportedSpecies;
        public IReadOnlyList<LivestockSlotData> Animals => _animals;

        public event Action<LivestockShelterInteractable> OnShelterChanged;

        public string InteractionPrompt
        {
            get
            {
                int total = _animals.Count;
                if (total == 0) return $"{_shelterTitle} — Hayvan Satın Al / Yönet";

                int ready = CountByState(AnimalState.ReadyToCollect);
                if (ready > 0) return $"{_shelterTitle} — {ready} Hazır Ürün Topla / Yönet";

                int hungry = CountByState(AnimalState.Hungry);
                if (hungry > 0) return $"{_shelterTitle} — {hungry} Aç Hayvanı Besle / Yönet";

                return $"{_shelterTitle} — Hayvanlar Üretimde ({total} Hayvan)";
            }
        }

        public void ConfigureForStructure(string structureId)
        {
            _structureId = structureId;
            LivestockCatalog.EnsureLivestockItemsRegistered();

            if (structureId == "animal_barn_custom")
            {
                _shelterTitle = "Hayvan Ahırı";
                _supportedSpecies = new[] { LivestockSpecies.Cow, LivestockSpecies.Sheep };
            }
            else
            {
                _shelterTitle = "Tavuk Kümesi";
                _supportedSpecies = new[] { LivestockSpecies.Chicken };
            }

            _linkedEggNest = GetComponentInChildren<CoopEggNestInteractable>(true);
            SyncLinkedEggNest();
        }

        private void OnEnable()
        {
            SubscribeTick();
        }

        private void Start()
        {
            LivestockCatalog.EnsureLivestockItemsRegistered();
            SubscribeTick();
            _linkedEggNest = GetComponentInChildren<CoopEggNestInteractable>(true);
            SyncLinkedEggNest();
        }

        private void OnDisable()
        {
            FarmTickManager tick = FarmTickManager.Instance;
            if (tick != null) tick.OnFarmTick -= HandleFarmTick;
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

        private void HandleFarmTick(float deltaSeconds)
        {
            AdvanceProduction(deltaSeconds);
        }

        public void AdvanceProduction(float deltaSeconds)
        {
            if (deltaSeconds <= 0f || _animals.Count == 0) return;

            // FarmTickManager already scales deltaSeconds by GameTestMode.GrowthSpeedMultiplier
            bool changed = false;

            for (int i = 0; i < _animals.Count; i++)
            {
                LivestockSlotData slot = _animals[i];
                if ((AnimalState)slot.State != AnimalState.Producing) continue;

                LivestockSpeciesSpec spec = LivestockCatalog.GetSpec((LivestockSpecies)slot.Species);
                slot.ElapsedSeconds += deltaSeconds;
                if (slot.ElapsedSeconds >= spec.ProductionDurationSeconds)
                {
                    slot.ElapsedSeconds = spec.ProductionDurationSeconds;
                    slot.State = (int)AnimalState.ReadyToCollect;
                }
                changed = true;
            }

            if (changed) OnShelterChanged?.Invoke(this);
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            LivestockShelterUI ui = LivestockShelterUI.EnsureCreated();
            if (ui != null)
            {
                ui.OpenFor(this);
            }
        }

        public int CountSpecies(LivestockSpecies species)
        {
            int c = 0;
            for (int i = 0; i < _animals.Count; i++)
                if ((LivestockSpecies)_animals[i].Species == species) c++;
            return c;
        }

        public int CountByState(AnimalState state, LivestockSpecies? speciesFilter = null)
        {
            int c = 0;
            for (int i = 0; i < _animals.Count; i++)
            {
                if ((AnimalState)_animals[i].State != state) continue;
                if (speciesFilter.HasValue && (LivestockSpecies)_animals[i].Species != speciesFilter.Value) continue;
                c++;
            }
            return c;
        }

        public float GetShortestRemainingSeconds(LivestockSpecies species)
        {
            LivestockSpeciesSpec spec = LivestockCatalog.GetSpec(species);
            float best = float.MaxValue;
            for (int i = 0; i < _animals.Count; i++)
            {
                if ((LivestockSpecies)_animals[i].Species != species) continue;
                if ((AnimalState)_animals[i].State != AnimalState.Producing) continue;
                float rem = Mathf.Max(0f, spec.ProductionDurationSeconds - _animals[i].ElapsedSeconds);
                if (rem < best) best = rem;
            }
            return best < float.MaxValue ? best : 0f;
        }

        public bool TryBuyAnimal(LivestockSpecies species)
        {
            LivestockSpeciesSpec spec = LivestockCatalog.GetSpec(species);
            int current = CountSpecies(species);
            if (current >= spec.MaxCount)
            {
                ToastNotificationUI.Show($"{spec.PluralName} için kapasite dolu ({current}/{spec.MaxCount})!", ToastType.Warning);
                return false;
            }

            int level = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            if (!GameTestMode.UnlimitedResources && level < spec.UnlockLevel)
            {
                ToastNotificationUI.Show($"{spec.DisplayName} almak için Seviye {spec.UnlockLevel} gerekli!", ToastType.Warning);
                return false;
            }

            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
            {
                if (ClockAndGoldHUD.Instance.CurrentGold < spec.BuyGoldCost)
                {
                    ToastNotificationUI.Show($"{spec.DisplayName} için {spec.BuyGoldCost}$ Altın gerekli!", ToastType.Warning);
                    return false;
                }
                ClockAndGoldHUD.Instance.AddGold(-spec.BuyGoldCost);
            }

            _animals.Add(new LivestockSlotData(species, AnimalState.Hungry, 0f));
            SpawnWanderingAnimalVisual(species, current);
            SyncLinkedEggNest();

            FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.2f);
            ToastNotificationUI.Show(
                $"Yeni {spec.DisplayName} çiftliğine katıldı! ({current + 1}/{spec.MaxCount}) — {spec.FeedDisplayName} ile besleyebilirsin.",
                ToastType.Success);

            OnShelterChanged?.Invoke(this);
            return true;
        }

        public int FeedSpecies(LivestockSpecies species)
        {
            LivestockSpeciesSpec spec = LivestockCatalog.GetSpec(species);
            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;

            int fed = 0;
            for (int i = 0; i < _animals.Count; i++)
            {
                LivestockSlotData slot = _animals[i];
                if ((LivestockSpecies)slot.Species != species || (AnimalState)slot.State != AnimalState.Hungry) continue;

                if (!GameTestMode.UnlimitedResources && !TryConsumeOneItem(spec.FeedItemId, inv, storage))
                {
                    break;
                }

                slot.State = (int)AnimalState.Producing;
                slot.ElapsedSeconds = 0f;
                fed++;
            }

            if (fed > 0)
            {
                string dur = FarmSoilPlot.FormatRemainingTime(spec.ProductionDurationSeconds);
                FarmAudioAndVfxFeedback.PlayHarvestFeedback(transform.position + Vector3.up * 1.1f);
                ToastNotificationUI.Show(
                    $"{fed} {spec.DisplayName} beslendi! ({dur} sonra {spec.ProductDisplayName} hazır)",
                    ToastType.Success);
                OnShelterChanged?.Invoke(this);
            }
            else if (CountByState(AnimalState.Hungry, species) > 0)
            {
                ToastNotificationUI.Show(
                    $"Yeterli {spec.FeedDisplayName} yok! Yem Değirmeni'nde üretebilirsin.",
                    ToastType.Warning);
            }

            return fed;
        }

        public int CollectSpecies(LivestockSpecies species)
        {
            LivestockSpeciesSpec spec = LivestockCatalog.GetSpec(species);
            LivestockCatalog.EnsureLivestockItemsRegistered();
            ItemDatabase db = FruitTreeCatalog.ResolveItemDatabase();
            ItemDefinition prodDef = db != null ? db.GetItem(spec.ProductItemId) : null;

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;

            int collected = 0;
            for (int i = 0; i < _animals.Count; i++)
            {
                LivestockSlotData slot = _animals[i];
                if ((LivestockSpecies)slot.Species != species || (AnimalState)slot.State != AnimalState.ReadyToCollect) continue;

                bool stored = false;
                if (storage != null)
                {
                    stored = storage.TryDeposit(FarmStorageKind.Barn, spec.ProductItemId, 1) == 0;
                }
                if (!stored && inv != null && prodDef != null)
                {
                    stored = inv.TryAddItem(prodDef, 1) == 0;
                }

                if (!stored)
                {
                    ToastNotificationUI.Show("Ambar ve çanta dolu! Ürün toplamak için yer aç.", ToastType.Warning);
                    break;
                }

                slot.State = (int)AnimalState.Hungry;
                slot.ElapsedSeconds = 0f;
                collected++;
            }

            if (collected > 0)
            {
                int totalXP = collected * spec.CollectXP;
                FarmProgressionManager.Instance?.AddXP(totalXP);
                FarmJournalAndAchievementsManager.Instance?.RecordCropHarvested(collected);
                FarmAudioAndVfxFeedback.PlayHarvestFeedback(transform.position + Vector3.up * 1.2f);
                if (storage != null) storage.RollHarvestBonusMaterial(inv, db);

                ToastNotificationUI.Show(
                    $"+{collected}× {spec.ProductDisplayName} toplandı! (+{totalXP} XP)",
                    ToastType.Success);
                OnShelterChanged?.Invoke(this);
            }

            return collected;
        }

        public LivestockSlotData[] ExportSlotsForSave()
        {
            LivestockSlotData[] copy = new LivestockSlotData[_animals.Count];
            for (int i = 0; i < _animals.Count; i++)
            {
                copy[i] = new LivestockSlotData((LivestockSpecies)_animals[i].Species, (AnimalState)_animals[i].State, _animals[i].ElapsedSeconds);
            }
            return copy;
        }

        public void RestoreSavedSlots(LivestockSlotData[] saved, float offlineElapsedSeconds = 0f)
        {
            _animals.Clear();
            ClearVisualAnimals();

            if (saved != null)
            {
                for (int i = 0; i < saved.Length; i++)
                {
                    if (saved[i] == null) continue;
                    LivestockSpecies sp = (LivestockSpecies)saved[i].Species;
                    _animals.Add(new LivestockSlotData(sp, (AnimalState)saved[i].State, saved[i].ElapsedSeconds));
                    SpawnWanderingAnimalVisual(sp, i);
                }
            }

            if (offlineElapsedSeconds > 0f)
            {
                AdvanceProduction(offlineElapsedSeconds);
            }

            SyncLinkedEggNest();
            OnShelterChanged?.Invoke(this);
        }

        private void SyncLinkedEggNest()
        {
            // CoopEggNestInteractable now delegates directly to ChickenCoopController (PR #21).
            if (_linkedEggNest == null) _linkedEggNest = GetComponentInChildren<CoopEggNestInteractable>(true);
        }

        private static bool TryConsumeOneItem(string itemId, InventoryController inv, FarmStorageManager storage)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            if (inv != null && inv.CountItem(itemId) > 0 && inv.RemoveItem(itemId, 1)) return true;
            if (storage != null && storage.GetItemCount(FarmStorageKind.Barn, itemId) > 0 &&
                storage.TryWithdraw(FarmStorageKind.Barn, itemId, 1) > 0) return true;
            return false;
        }

        private void ClearVisualAnimals()
        {
            for (int i = 0; i < _visualAnimals.Count; i++)
            {
                if (_visualAnimals[i] != null)
                {
                    if (Application.isPlaying) Destroy(_visualAnimals[i]);
                    else DestroyImmediate(_visualAnimals[i]);
                }
            }
            _visualAnimals.Clear();
        }

        private void SpawnWanderingAnimalVisual(LivestockSpecies species, int index)
        {
            if (_animalsRoot == null)
            {
                GameObject r = new GameObject("WanderingAnimals");
                r.transform.SetParent(transform, false);
                _animalsRoot = r.transform;
            }

            // Place nicely in a cozy semi-circle yard in front/beside the coop or barn
            float angle = (-1.15f + (index % 6) * 0.46f);
            float dist = species == LivestockSpecies.Chicken ? 3.2f : 5.4f;
            Vector3 localOffset = new Vector3(Mathf.Sin(angle) * dist, 0f, Mathf.Cos(angle) * dist);
            Vector3 worldPos = transform.TransformPoint(localOffset);
            SoilPlotPlacer.SampleGroundPointAndNormal(worldPos, out Vector3 grounded, out _);

            GameObject animal = null;
            if (species == LivestockSpecies.Sheep)
            {
                SheepAssetConfig cfg = Resources.Load<SheepAssetConfig>("Environment/SheepAssetConfig");
                if (cfg != null && cfg.SheepPrefab != null)
                {
                    animal = Instantiate(cfg.SheepPrefab, grounded, Quaternion.identity, _animalsRoot);
                    animal.name = $"Farm_{species}_{index}";
                }
            }
            else if (species == LivestockSpecies.Cow)
            {
                CowAssetConfig cfg = Resources.Load<CowAssetConfig>("Environment/CowAssetConfig");
                if (cfg != null && cfg.CowPrefab != null)
                {
                    animal = Instantiate(cfg.CowPrefab, grounded, Quaternion.identity, _animalsRoot);
                    animal.name = $"Farm_{species}_{index}";
                }
            }
            else if (species == LivestockSpecies.Chicken)
            {
                ChickenAssetConfig cfg = Resources.Load<ChickenAssetConfig>("Environment/ChickenAssetConfig");
                if (cfg != null && cfg.ChickenPrefab != null)
                {
                    animal = Instantiate(cfg.ChickenPrefab, grounded, Quaternion.identity, _animalsRoot);
                    animal.name = $"Farm_{species}_{index}";
                }
            }

            if (animal == null)
            {
                animal = new GameObject($"Farm_{species}_{index}");
                animal.transform.SetParent(_animalsRoot, false);
                animal.transform.position = grounded;
                BuildStylizedAnimalMesh(animal.transform, species);
            }

            // Strip standalone AI/interactable components from visual-only shelter animals so they never double-register
            // with ChickenCoopController or open broken CowInteractionMenuUI without a FarmAnimalPen.
            ChickenCoopAI[] coopAis = animal.GetComponentsInChildren<ChickenCoopAI>(true);
            for (int c = 0; c < coopAis.Length; c++)
            {
                if (Application.isPlaying) Destroy(coopAis[c]);
                else DestroyImmediate(coopAis[c]);
            }
            CowBarnAI[] cowAis = animal.GetComponentsInChildren<CowBarnAI>(true);
            for (int c = 0; c < cowAis.Length; c++)
            {
                if (Application.isPlaying) Destroy(cowAis[c]);
                else DestroyImmediate(cowAis[c]);
            }
            FarmAnimalPen[] pens = animal.GetComponentsInChildren<FarmAnimalPen>(true);
            for (int c = 0; c < pens.Length; c++)
            {
                if (Application.isPlaying) Destroy(pens[c]);
                else DestroyImmediate(pens[c]);
            }

            FarmAnimalWanderer wander = animal.GetComponent<FarmAnimalWanderer>();
            if (wander == null) wander = animal.AddComponent<FarmAnimalWanderer>();
            wander.Configure(species == LivestockSpecies.Chicken ? 1.8f : 2.6f, species == LivestockSpecies.Chicken ? 0.95f : 0.72f);
            _visualAnimals.Add(animal);
        }

        private static void BuildStylizedAnimalMesh(Transform root, LivestockSpecies species)
        {
            if (species == LivestockSpecies.Chicken)
            {
                Material white = MakeMat(new Color32(246, 240, 224, 255));
                Material beak = MakeMat(new Color32(236, 152, 42, 255));
                Material comb = MakeMat(new Color32(212, 44, 44, 255));
                AddPart(root, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.28f, 0f), new Vector3(0.34f, 0.30f, 0.42f), white);
                AddPart(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.48f, 0.20f), new Vector3(0.20f, 0.20f, 0.20f), white);
                AddPart(root, PrimitiveType.Cube, "Beak", new Vector3(0f, 0.46f, 0.32f), new Vector3(0.06f, 0.05f, 0.10f), beak);
                AddPart(root, PrimitiveType.Cube, "Comb", new Vector3(0f, 0.60f, 0.20f), new Vector3(0.05f, 0.08f, 0.12f), comb);
            }
            else if (species == LivestockSpecies.Cow)
            {
                Material coat = MakeMat(new Color32(244, 240, 234, 255));
                Material spot = MakeMat(new Color32(52, 44, 40, 255));
                Material snout = MakeMat(new Color32(236, 184, 178, 255));
                AddPart(root, PrimitiveType.Cube, "Body", new Vector3(0f, 0.85f, 0f), new Vector3(0.76f, 0.66f, 1.32f), coat);
                AddPart(root, PrimitiveType.Cube, "SpotA", new Vector3(0.39f, 0.90f, 0.15f), new Vector3(0.04f, 0.34f, 0.42f), spot);
                AddPart(root, PrimitiveType.Cube, "SpotB", new Vector3(-0.39f, 0.84f, -0.22f), new Vector3(0.04f, 0.36f, 0.46f), spot);
                AddPart(root, PrimitiveType.Cube, "Head", new Vector3(0f, 1.06f, 0.78f), new Vector3(0.46f, 0.44f, 0.48f), coat);
                AddPart(root, PrimitiveType.Cube, "Snout", new Vector3(0f, 0.94f, 1.02f), new Vector3(0.38f, 0.22f, 0.16f), snout);
                AddPart(root, PrimitiveType.Cube, "LegFL", new Vector3(-0.24f, 0.30f, 0.44f), new Vector3(0.16f, 0.60f, 0.16f), spot);
                AddPart(root, PrimitiveType.Cube, "LegFR", new Vector3(0.24f, 0.30f, 0.44f), new Vector3(0.16f, 0.60f, 0.16f), coat);
                AddPart(root, PrimitiveType.Cube, "LegBL", new Vector3(-0.24f, 0.30f, -0.44f), new Vector3(0.16f, 0.60f, 0.16f), coat);
                AddPart(root, PrimitiveType.Cube, "LegBR", new Vector3(0.24f, 0.30f, -0.44f), new Vector3(0.16f, 0.60f, 0.16f), spot);
            }
            else // Sheep
            {
                Material wool = MakeMat(new Color32(246, 242, 232, 255));
                Material face = MakeMat(new Color32(68, 58, 52, 255));
                AddPart(root, PrimitiveType.Sphere, "Fleece", new Vector3(0f, 0.62f, 0f), new Vector3(0.74f, 0.62f, 0.96f), wool);
                AddPart(root, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.72f, 0.54f), new Vector3(0.34f, 0.32f, 0.38f), face);
                AddPart(root, PrimitiveType.Cube, "LegFL", new Vector3(-0.18f, 0.22f, 0.28f), new Vector3(0.12f, 0.44f, 0.12f), face);
                AddPart(root, PrimitiveType.Cube, "LegFR", new Vector3(0.18f, 0.22f, 0.28f), new Vector3(0.12f, 0.44f, 0.12f), face);
                AddPart(root, PrimitiveType.Cube, "LegBL", new Vector3(-0.18f, 0.22f, -0.28f), new Vector3(0.12f, 0.44f, 0.12f), face);
                AddPart(root, PrimitiveType.Cube, "LegBR", new Vector3(0.18f, 0.22f, -0.28f), new Vector3(0.12f, 0.44f, 0.12f), face);
            }
        }

        private static void AddPart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static Material MakeMat(Color c)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s) { enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
            return m;
        }
    }

    /// <summary>
    /// Cozy Rustic modal for managing Chickens (Coop) or Cows & Sheep (Animal Barn):
    /// Buy animals with Gold, bulk-feed with Feed Mill feed, and collect ready Eggs / Milk / Wool.
    /// </summary>
    public class LivestockShelterUI : MonoBehaviour, IModalUI
    {
        public static LivestockShelterUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TextMeshProUGUI _titleText;
        private Transform _rowsContainer;
        private LivestockShelterInteractable _activeShelter;
        private bool _isOpen;
        private float _refreshTimer;

        public string WindowId => "LivestockShelterUI";
        public bool IsOpen => _isOpen;

        public static LivestockShelterUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            LivestockShelterUI existing = FindAnyObjectByType<LivestockShelterUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ClockAndGoldHUD.Instance != null
                ? ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>()
                : FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude);
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("LivestockShelterUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<LivestockShelterUI>();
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
            BuildUI();
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_isOpen) return;
            if (_activeShelter == null)
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
                return;
            }
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.75f)
            {
                _refreshTimer = 0f;
                RebuildRows();
            }
        }

        public void OpenFor(LivestockShelterInteractable shelter)
        {
            if (shelter == null) return;
            _activeShelter = shelter;
            _refreshTimer = 0f;
            RebuildRows();

            if (UIManager.Instance != null) UIManager.Instance.OpenModal(this);
            else Open();
        }

        public void Open()
        {
            _isOpen = true;
            if (_modalRoot != null)
            {
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);
            }
        }

        public void Close()
        {
            _isOpen = false;
            _activeShelter = null;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void RebuildRows()
        {
            if (_activeShelter == null || _rowsContainer == null) return;

            if (_titleText != null) _titleText.text = $"{_activeShelter.ShelterTitle.ToUpperInvariant()} — HAYVAN YÖNETİMİ";

            for (int i = _rowsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_rowsContainer.GetChild(i).gameObject);
            }

            LivestockSpecies[] list = _activeShelter.SupportedSpecies;
            for (int i = 0; i < list.Length; i++)
            {
                BuildSpeciesCard(list[i]);
            }
        }

        private void BuildSpeciesCard(LivestockSpecies species)
        {
            LivestockSpeciesSpec spec = LivestockCatalog.GetSpec(species);
            int count = _activeShelter.CountSpecies(species);
            int hungry = _activeShelter.CountByState(AnimalState.Hungry, species);
            int producing = _activeShelter.CountByState(AnimalState.Producing, species);
            int ready = _activeShelter.CountByState(AnimalState.ReadyToCollect, species);
            int ownedFeed = CountOwnedFeed(spec.FeedItemId);
            string remText = producing > 0 ? FarmSoilPlot.FormatRemainingTime(_activeShelter.GetShortestRemainingSeconds(species)) : "-";

            GameObject card = new GameObject($"SpeciesCard_{species}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            card.transform.SetParent(_rowsContainer, false);
            card.GetComponent<Image>().color = new Color32(238, 222, 186, 255);
            Outline ol = card.GetComponent<Outline>();
            ol.effectColor = new Color32(118, 76, 38, 255);
            ol.effectDistance = new Vector2(2f, -2f);
            card.GetComponent<LayoutElement>().preferredHeight = 142f;

            TextMeshProUGUI header = MakeText(card.transform, "Header", 18f, FontStyles.Bold, new Color32(62, 38, 18, 255), TextAlignmentOptions.Left);
            header.text = $"{spec.PluralName}  ({count}/{spec.MaxCount})   •   Ürün: {spec.ProductDisplayName}";
            RectTransform hRt = header.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f); hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -10f);
            hRt.sizeDelta = new Vector2(-28f, 26f);

            TextMeshProUGUI status = MakeText(card.transform, "Status", 14.5f, FontStyles.Normal, new Color32(82, 54, 28, 255), TextAlignmentOptions.Left);
            status.text = $"Aç: <b>{hungry}</b>  •  Üretimde: <b>{producing}</b> ({remText})  •  Hazır: <b>{ready}</b>  •  Stok {spec.FeedDisplayName}: <b>{ownedFeed}</b>";
            RectTransform sRt = status.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f); sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = new Vector2(0f, -42f);
            sRt.sizeDelta = new Vector2(-28f, 26f);

            // 3 Action Buttons: Buy, Feed All, Collect Ready
            GameObject btnRow = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            btnRow.transform.SetParent(card.transform, false);
            RectTransform brRt = btnRow.GetComponent<RectTransform>();
            brRt.anchorMin = new Vector2(0f, 0f); brRt.anchorMax = new Vector2(1f, 0f);
            brRt.pivot = new Vector2(0.5f, 0f);
            brRt.offsetMin = new Vector2(14f, 14f);
            brRt.offsetMax = new Vector2(-14f, 58f);
            HorizontalLayoutGroup hlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button buyBtn = MakeBtn(btnRow.transform, "BuyBtn",
                count >= spec.MaxCount ? "DOLU" : $"+ {spec.DisplayName.ToUpper()} AL ({spec.BuyGoldCost}$)",
                count >= spec.MaxCount ? new Color32(132, 120, 104, 230) : new Color32(194, 134, 38, 255));
            buyBtn.interactable = count < spec.MaxCount;
            buyBtn.onClick.AddListener(() => { _activeShelter?.TryBuyAnimal(species); RebuildRows(); });

            Button feedBtn = MakeBtn(btnRow.transform, "FeedBtn",
                hungry > 0 ? $"BESLE ({hungry})" : "AÇ YOK",
                hungry > 0 ? new Color32(72, 138, 66, 255) : new Color32(132, 120, 104, 230));
            feedBtn.interactable = hungry > 0;
            feedBtn.onClick.AddListener(() => { _activeShelter?.FeedSpecies(species); RebuildRows(); });

            Button colBtn = MakeBtn(btnRow.transform, "CollectBtn",
                ready > 0 ? $"TOPLA ({ready} {spec.ProductDisplayName})" : "HAZIR YOK",
                ready > 0 ? new Color32(46, 134, 168, 255) : new Color32(132, 120, 104, 230));
            colBtn.interactable = ready > 0;
            colBtn.onClick.AddListener(() => { _activeShelter?.CollectSpecies(species); RebuildRows(); });
        }

        private static int CountOwnedFeed(string feedId)
        {
            int total = 0;
            InventoryController inv = FindAnyObjectByType<InventoryController>();
            if (inv != null) total += inv.CountItem(feedId);
            if (FarmStorageManager.Instance != null) total += FarmStorageManager.Instance.GetItemCount(FarmStorageKind.Barn, feedId);
            return total;
        }

        private void BuildUI()
        {
            RectTransform rt = GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            _modalRoot = new GameObject("LivestockModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            RectTransform mRt = _modalRoot.GetComponent<RectTransform>();
            mRt.anchorMin = Vector2.zero; mRt.anchorMax = Vector2.one;
            mRt.offsetMin = Vector2.zero; mRt.offsetMax = Vector2.zero;
            _modalRoot.GetComponent<Image>().color = new Color32(16, 12, 8, 160);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
            card.transform.SetParent(_modalRoot.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f); cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(640f, 430f);
            card.GetComponent<Image>().color = new Color32(246, 234, 204, 255);
            Outline ol = card.GetComponent<Outline>();
            ol.effectColor = new Color32(94, 58, 28, 255);
            ol.effectDistance = new Vector2(4f, -4f);

            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(card.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f); hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 54f);
            header.GetComponent<Image>().color = new Color32(96, 58, 28, 255);

            _titleText = MakeText(header.transform, "Title", 20f, FontStyles.Bold, new Color32(255, 240, 200, 255), TextAlignmentOptions.Center);
            RectTransform tRt = _titleText.rectTransform;
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(12f, 4f); tRt.offsetMax = new Vector2(-12f, -4f);

            GameObject rowsGo = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup));
            rowsGo.transform.SetParent(card.transform, false);
            _rowsContainer = rowsGo.transform;
            RectTransform rRt = rowsGo.GetComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero; rRt.anchorMax = Vector2.one;
            rRt.offsetMin = new Vector2(20f, 70f); rRt.offsetMax = new Vector2(-20f, -68f);
            VerticalLayoutGroup vlg = rowsGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            Button closeBtn = MakeBtn(card.transform, "CloseBtn", "KAPAT", new Color32(142, 74, 52, 255));
            RectTransform cbRt = closeBtn.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.5f, 0f); cbRt.anchorMax = new Vector2(0.5f, 0f);
            cbRt.pivot = new Vector2(0.5f, 0f);
            cbRt.anchoredPosition = new Vector2(0f, 16f);
            cbRt.sizeDelta = new Vector2(180f, 42f);
            closeBtn.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });
        }

        private static Button MakeBtn(Transform parent, string name, string label, Color bgCol)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image bg = go.GetComponent<Image>();
            bg.color = bgCol;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            TextMeshProUGUI tmp = MakeText(go.transform, "Label", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform rt = tmp.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4f, 2f); rt.offsetMax = new Vector2(-4f, -2f);
            tmp.text = label;
            return btn;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, float size, FontStyles style, Color col, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (refTmp != null && refTmp.font != null) tmp.font = refTmp.font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }

    /// <summary>
    /// Child trigger-zone proxy so the player can interact with a Chicken Coop or Animal Barn
    /// from its front/side yards without conflicting with HingedDoorInteractable on the root.
    /// </summary>
    public class LivestockShelterTriggerProxy : MonoBehaviour, IInteractable
    {
        private LivestockShelterInteractable _parentShelter;

        private LivestockShelterInteractable Shelter
        {
            get
            {
                if (_parentShelter == null)
                {
                    _parentShelter = GetComponentInParent<LivestockShelterInteractable>();
                }
                return _parentShelter;
            }
        }

        public string InteractionPrompt => Shelter != null ? Shelter.InteractionPrompt : "Hayvan Barınağı";

        public bool CanInteract(GameObject interactor) => Shelter != null && Shelter.CanInteract(interactor);

        public void Interact(GameObject interactor)
        {
            Shelter?.Interact(interactor);
        }
    }
}
