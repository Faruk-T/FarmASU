using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FarmASU.Economy;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.Production;
using FarmASU.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmASU.Core
{
    /// <summary>
    /// Central manager for saving and loading the full game & world state:
    /// Player position/gold, Inventory (including packed structure items), Time,
    /// Farm Level/XP, Silo/Barn contents & levels, all placed Structures, and all Soil Plots + Crops.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }
        public static int PendingLoadSlotOnStart { get; set; } = -1;
        public static bool StartFreshNewGame { get; set; } = false;
        public static int ActiveSaveSlot { get; set; } = 0;
        public static float LastSaveRealtime { get; private set; } = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStartFlags()
        {
            Instance = null;
            PendingLoadSlotOnStart = -1;
            StartFreshNewGame = false;
            ActiveSaveSlot = 0;
            LastSaveRealtime = -1f;
        }

        [Header("System References")]
        [SerializeField] private PlayerController _playerController;
        [SerializeField] private InventoryController _inventoryController;
        [SerializeField] private ItemDatabase _itemDatabase;

        [Header("Save Configuration")]
        [SerializeField] private string _saveFolder = "Saves";
        [SerializeField] private string _saveFileName = "save_slot_{0}.json";
        [SerializeField] private bool _enableDebugKeybinds = true;

        public int LastSavedStructureCount { get; private set; }
        public int LastSavedPlotCount { get; private set; }

        public event Action<SaveData> OnGameSaved;
        public event Action<SaveData> OnGameLoaded;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            ResolveReferences();
        }

        private void Start()
        {
            StartCoroutine(LoadSavedWorldAfterSceneInit());
        }

        private IEnumerator LoadSavedWorldAfterSceneInit()
        {
            // Wait 1 frame so BuildMenuUI, SoilPlotPlacer, ClockAndGoldHUD, and Hotbar finish their Start()
            yield return null;

            bool loadedFromSave = false;
            if (PendingLoadSlotOnStart >= 0)
            {
                int slotToLoad = PendingLoadSlotOnStart;
                PendingLoadSlotOnStart = -1;
                StartFreshNewGame = false;
                if (HasSaveFile(slotToLoad))
                {
                    loadedFromSave = LoadGame(slotToLoad);
                }
            }
            else if (!StartFreshNewGame && HasSaveFile(0))
            {
                // Auto-restore slot 0 when entering MainScene directly (e.g. pressing Play in Editor after saving!)
                loadedFromSave = LoadGame(0);
            }

            StartFreshNewGame = false;

            if (loadedFromSave)
            {
                StarterFarmBootstrap.EnsureQuestHUDAndSceneStationsReady();
            }
            else
            {
                StarterFarmBootstrap.SetupFreshDay1Farm(_inventoryController, _itemDatabase);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_enableDebugKeybinds && Keyboard.current != null)
            {
                if (Keyboard.current.f5Key.wasPressedThisFrame)
                {
                    if (SaveGame(0))
                    {
                        ToastNotificationUI.Show($"Dünya kaydedildi! ({LastSavedStructureCount} yapı, {LastSavedPlotCount} toprak)", ToastType.Success);
                    }
                }
                else if (Keyboard.current.f9Key.wasPressedThisFrame)
                {
                    if (LoadGame(0))
                    {
                        ToastNotificationUI.Show("Kayıtlı dünya yüklendi!", ToastType.Info);
                    }
                }
            }
        }

        private void ResolveReferences()
        {
            if (_playerController == null)
            {
                _playerController = FindAnyObjectByType<PlayerController>();
            }

            if (_inventoryController == null && _playerController != null)
            {
                _inventoryController = _playerController.GetComponent<InventoryController>();
            }

            if (_inventoryController == null)
            {
                _inventoryController = FindAnyObjectByType<InventoryController>();
            }

            _itemDatabase = FruitTreeCatalog.ResolveItemDatabase(_itemDatabase);
            if (_itemDatabase == null)
            {
                HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
                if (hb != null) _itemDatabase = hb.ItemDatabase;
            }
        }

        public string GetSaveFilePath(int slotIndex = 0)
        {
            string folder = Path.Combine(Application.persistentDataPath, _saveFolder);
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            string filename = string.Format(_saveFileName, slotIndex);
            return Path.Combine(folder, filename);
        }

        public bool HasSaveFile(int slotIndex = 0)
        {
            return File.Exists(GetSaveFilePath(slotIndex));
        }

        public void DeleteSaveFile(int slotIndex = 0)
        {
            string path = GetSaveFilePath(slotIndex);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        public bool SaveGame(int slotIndex = 0)
        {
            ResolveReferences();

            try
            {
                SaveData saveData = new SaveData
                {
                    SaveVersion = SaveData.CurrentSaveVersion,
                    TimestampUtc = DateTime.UtcNow.Ticks
                };

                // 1. Player State & Gold
                if (_playerController != null)
                {
                    Vector3 savePlayerPos = FarmTruckVehicleController.IsPlayerDrivingAnyTruck
                        ? FarmTruckVehicleController.ActiveTruck.GetSafeExitPositionForSave()
                        : _playerController.transform.position;
                    saveData.Player.Position = savePlayerPos;
                    saveData.Player.RotationY = _playerController.transform.eulerAngles.y;
                }
                saveData.Player.Gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
                WateringCanState waterCan = FindAnyObjectByType<WateringCanState>(FindObjectsInactive.Include);
                if (waterCan != null)
                {
                    saveData.Player.WateringCanWater = waterCan.CurrentWater;
                }

                // 2. Inventory State
                if (_inventoryController != null)
                {
                    int slotCount = _inventoryController.SlotCount;
                    saveData.Inventory.SlotCount = slotCount;
                    saveData.Inventory.Slots = new InventorySlotSaveData[slotCount];

                    for (int i = 0; i < slotCount; i++)
                    {
                        InventorySlot slot = _inventoryController.GetSlot(i);
                        saveData.Inventory.Slots[i] = new InventorySlotSaveData(slot.ItemId, slot.Quantity, slot.Durability);
                    }
                }

                // 3. Time State
                if (TimeManager.Instance != null)
                {
                    saveData.Time.Day = TimeManager.Instance.Day;
                    saveData.Time.Hour = TimeManager.Instance.Hour;
                    saveData.Time.Minute = TimeManager.Instance.Minute;
                }

                // 4. Farm Progression (Level, XP & Starter Quests)
                FarmProgressionManager prog = FarmProgressionManager.Instance;
                if (prog != null)
                {
                    saveData.World.FarmLevel = prog.Level;
                    saveData.World.FarmXP = prog.CurrentXP;
                }

                StarterQuestManager quests = StarterQuestManager.Instance;
                if (quests != null)
                {
                    saveData.World.StarterQuestStep = quests.CurrentStepIndex;
                    saveData.World.StarterQuestProgress = quests.CurrentProgress;
                }

                OrderBoardManager orders = OrderBoardManager.Instance;
                if (orders != null)
                {
                    saveData.World.CompletedOrderCount = orders.TotalCompletedOrders;
                    saveData.World.ActiveOrders = orders.ExportOrdersForSave();
                }

                WeatherManager weather = WeatherManager.Instance;
                if (weather != null)
                {
                    saveData.World.CurrentWeather = (int)weather.CurrentWeather;
                }

                FarmJournalAndAchievementsManager journal = FarmJournalAndAchievementsManager.Instance;
                if (journal != null)
                {
                    saveData.World.LifetimeStats = journal.Stats;
                    saveData.World.UnlockedAchievements = journal.ExportUnlockedIds();
                }

                LandExpansionManager expansion = LandExpansionManager.Instance;
                if (expansion != null)
                {
                    saveData.World.UnlockedExpansionZones = expansion.ExportUnlockedZones();
                }

                LivingWorldNatureSpawner nature = LivingWorldNatureSpawner.Instance;
                if (nature != null)
                {
                    saveData.World.ClearedNatureIds = nature.ExportClearedNatureIds();
                }

                VillageRelationshipManager relMgr = VillageRelationshipManager.Instance;
                if (relMgr != null)
                {
                    saveData.World.VillagerTrustPoints = relMgr.ExportTrustPointsForSave();
                }
                saveData.World.SeenStoryMilestonesMask = StoryMilestoneCinematicController.ExportSeenMaskForSave();

                // 5. Silo & Barn Storage
                FarmStorageManager storage = FarmStorageManager.Instance;
                if (storage != null)
                {
                    saveData.World.SiloLevel = storage.SiloLevel;
                    saveData.World.BarnLevel = storage.BarnLevel;
                    saveData.World.SiloItems = ConvertStorageDict(storage.GetAllItems(FarmStorageKind.Silo));
                    saveData.World.BarnItems = ConvertStorageDict(storage.GetAllItems(FarmStorageKind.Barn));
                }

                // 6. All Player-Placed Structures (RemovableStructure — fruit trees saved separately with growth state)
                RemovableStructure[] structures = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<PlacedStructureSaveData> savedStructs = new List<PlacedStructureSaveData>(structures.Length);
                for (int i = 0; i < structures.Length; i++)
                {
                    RemovableStructure s = structures[i];
                    if (s == null || string.IsNullOrEmpty(s.StructureId)) continue;
                    if (FruitTreeCatalog.IsFruitTreeId(s.StructureId) || s.GetComponent<FruitTreePlot>() != null) continue;
                    if (s.GetComponent<ProductionMachine>() != null) continue;
                    if (s.GetComponent<LivestockShelterInteractable>() != null) continue;
                    PlacedStructureSaveData entry = new PlacedStructureSaveData(
                        s.StructureId,
                        s.transform.position,
                        s.transform.eulerAngles.y);
                    FenceSegmentEndpoints fenceSeg = s.GetComponent<FenceSegmentEndpoints>();
                    if (fenceSeg != null && fenceSeg.HasSliceBounds)
                    {
                        entry.HasSliceBounds = true;
                        entry.SliceSpansLocalX = fenceSeg.SpansLocalX;
                        entry.SliceLocalMin = fenceSeg.SliceLocalMin;
                        entry.SliceLocalMax = fenceSeg.SliceLocalMax;
                    }
                    savedStructs.Add(entry);
                }
                saveData.World.PlacedStructures = savedStructs.ToArray();
                LastSavedStructureCount = savedStructs.Count;

                // 7. All Soil Plots + Planted Crops + Real-Time Growth Progress
                FarmSoilPlot[] plots = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<SoilPlotSaveData> savedPlots = new List<SoilPlotSaveData>(plots.Length);
                for (int i = 0; i < plots.Length; i++)
                {
                    FarmSoilPlot p = plots[i];
                    if (p == null) continue;
                    savedPlots.Add(new SoilPlotSaveData(
                        p.transform.position,
                        p.transform.eulerAngles.y,
                        (int)p.State,
                        p.PlantedCrop != null ? p.PlantedCrop.CropId : string.Empty,
                        p.ElapsedGrowthSeconds));
                }
                saveData.World.SoilPlots = savedPlots.ToArray();
                LastSavedPlotCount = savedPlots.Count;

                // 7b. All Fruit Trees + Real-Time Growth / Remaining Harvests
                FruitTreePlot[] fruitTrees = FindObjectsByType<FruitTreePlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<FruitTreeSaveData> savedTrees = new List<FruitTreeSaveData>(fruitTrees.Length);
                for (int i = 0; i < fruitTrees.Length; i++)
                {
                    FruitTreePlot t = fruitTrees[i];
                    if (t == null) continue;
                    savedTrees.Add(new FruitTreeSaveData(
                        t.TreeStructureId,
                        t.transform.position,
                        t.transform.eulerAngles.y,
                        (int)t.Stage,
                        t.ElapsedSeconds,
                        t.RemainingHarvests));
                }
                saveData.World.FruitTrees = savedTrees.ToArray();

                // 7c. All Production Machines (Feed Mill, Bakery, Dairy, Sugar Mill) with queues & ready outputs
                ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<ProductionMachineSaveData> savedMachines = new List<ProductionMachineSaveData>(machines.Length);
                for (int i = 0; i < machines.Length; i++)
                {
                    ProductionMachine m = machines[i];
                    if (m == null || string.IsNullOrEmpty(m.MachineId)) continue;
                    m.ExportStateForSave(
                        out int unlockedSlots,
                        out string[] queuedRecipeIds,
                        out float activeElapsed,
                        out string[] readyItemIds,
                        out int[] readyQuantities,
                        out int[] readyXps);
                    savedMachines.Add(new ProductionMachineSaveData
                    {
                        MachineId = m.MachineId,
                        Position = m.transform.position,
                        RotationY = m.transform.eulerAngles.y,
                        UnlockedSlots = unlockedSlots,
                        QueuedRecipeIds = queuedRecipeIds,
                        ActiveElapsedSeconds = activeElapsed,
                        ReadyItemIds = readyItemIds,
                        ReadyQuantities = readyQuantities,
                        ReadyXps = readyXps,
                        CompletedBatchesSinceRepair = m.CompletedBatchesSinceRepair,
                        IsBroken = m.IsBroken
                    });
                }
                saveData.World.ProductionMachines = savedMachines.ToArray();

                // 7d. All Livestock Shelters (Chicken Coop, Animal Barn) with animals & feeding states
                LivestockShelterInteractable[] shelters = FindObjectsByType<LivestockShelterInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<LivestockShelterSaveData> savedShelters = new List<LivestockShelterSaveData>(shelters.Length);
                for (int i = 0; i < shelters.Length; i++)
                {
                    LivestockShelterInteractable sh = shelters[i];
                    if (sh == null || string.IsNullOrEmpty(sh.StructureId)) continue;
                    savedShelters.Add(new LivestockShelterSaveData(
                        sh.StructureId,
                        sh.transform.position,
                        sh.transform.eulerAngles.y,
                        sh.ExportSlotsForSave()));
                }
                saveData.World.LivestockShelters = savedShelters.ToArray();

                // 7e. Chicken Coops, Placed Animal Pens (Cows/Sheep) & Compost Barrels
                ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<ChickenCoopSaveData> savedCoops = new List<ChickenCoopSaveData>(coops.Length);
                for (int i = 0; i < coops.Length; i++)
                {
                    if (coops[i] == null) continue;
                    coops[i].ExportStateForSave(out float feed, out float water, out int eggs, out float acc);
                    savedCoops.Add(new ChickenCoopSaveData
                    {
                        Position = coops[i].transform.position,
                        FeedLevel = feed,
                        WaterLevel = water,
                        PendingEggs = eggs,
                        EggHourAccumulator = acc
                    });
                }
                saveData.World.ChickenCoops = savedCoops.ToArray();

                FarmAnimalPen[] placedPens = FindObjectsByType<FarmAnimalPen>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<PlacedAnimalPenSaveData> savedPens = new List<PlacedAnimalPenSaveData>(placedPens.Length);
                for (int i = 0; i < placedPens.Length; i++)
                {
                    if (placedPens[i] == null) continue;
                    placedPens[i].ExportStateForSave(out int[] states, out float[] elapsed);
                    savedPens.Add(new PlacedAnimalPenSaveData
                    {
                        Position = placedPens[i].transform.position,
                        States = states,
                        ElapsedSeconds = elapsed
                    });
                }
                saveData.World.PlacedAnimalPens = savedPens.ToArray();

                CompostBarrelInteractable[] barrels = FindObjectsByType<CompostBarrelInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<CompostBarrelSaveData> savedBarrels = new List<CompostBarrelSaveData>(barrels.Length);
                for (int i = 0; i < barrels.Length; i++)
                {
                    if (barrels[i] == null) continue;
                    savedBarrels.Add(new CompostBarrelSaveData
                    {
                        Position = barrels[i].transform.position,
                        CurrentFill = barrels[i].CurrentFill
                    });
                }
                saveData.World.CompostBarrels = savedBarrels.ToArray();

                // 7f. Player Energy, Tool Upgrades, Truck Cargo & Animal Shelter Upgrade Tiers
                ToolUpgradeManager toolUpgrades = ToolUpgradeManager.Instance;
                if (toolUpgrades != null)
                {
                    saveData.World.ToolUpgradeTiers = toolUpgrades.ExportSaveTiers();
                }

                TruckCargoDeliveryController truckCargo = TruckCargoDeliveryController.Instance;
                if (truckCargo != null)
                {
                    saveData.World.TruckCargoItems = truckCargo.ExportCargoSaveData();
                }

                PlayerEnergyManager energyMgr = PlayerEnergyManager.Instance;
                if (energyMgr != null)
                {
                    saveData.World.HasSavedEnergy = true;
                    saveData.World.SavedPlayerEnergy = energyMgr.CurrentEnergy;
                }

                AnimalShelterCapacity[] shelterCaps = FindObjectsByType<AnimalShelterCapacity>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<ShelterTierSaveData> savedTiers = new List<ShelterTierSaveData>(shelterCaps.Length);
                for (int i = 0; i < shelterCaps.Length; i++)
                {
                    if (shelterCaps[i] == null) continue;
                    savedTiers.Add(new ShelterTierSaveData
                    {
                        Position = shelterCaps[i].transform.position,
                        Tier = shelterCaps[i].Tier
                    });
                }
                saveData.World.ShelterTiers = savedTiers.ToArray();

                AnimalWolfVulnerability[] injuredList = FindObjectsByType<AnimalWolfVulnerability>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<WolfInjurySaveData> savedInjuries = new List<WolfInjurySaveData>(injuredList.Length);
                for (int i = 0; i < injuredList.Length; i++)
                {
                    if (injuredList[i] == null || !injuredList[i].IsInjured) continue;
                    savedInjuries.Add(new WolfInjurySaveData
                    {
                        Position = injuredList[i].transform.position,
                        StressedUntilDay = injuredList[i].StressedUntilDay
                    });
                }
                saveData.World.WolfInjuries = savedInjuries.ToArray();
                saveData.World.BrokenFencePositions = StormFenceDamageController.ExportBrokenFencePositionsForSave();

                bool carRepaired = FarmTruckVehicleController.ActiveTruck != null ||
                                   (RuinedCarInteractable.ActiveInstance != null && RuinedCarInteractable.ActiveInstance.IsRepaired);
                saveData.World.RuinedCarRepaired = carRepaired;
                if (FarmTruckVehicleController.ActiveTruck != null)
                {
                    saveData.World.RepairedCarHasSavedPose = true;
                    saveData.World.RepairedCarPosition = FarmTruckVehicleController.ActiveTruck.transform.position;
                    saveData.World.RepairedCarRotationY = FarmTruckVehicleController.ActiveTruck.transform.eulerAngles.y;
                }

                // 8. Atomic write to disk
                string json = JsonUtility.ToJson(saveData, true);
                string targetPath = GetSaveFilePath(slotIndex);
                string tempPath = targetPath + ".tmp";

                File.WriteAllText(tempPath, json);
                if (File.Exists(targetPath)) File.Delete(targetPath);
                File.Move(tempPath, targetPath);

                Debug.Log($"[SaveManager] World saved to '{targetPath}' ({LastSavedStructureCount} structures, {LastSavedPlotCount} plots, {saveData.Player.Gold}g).");
                OnGameSaved?.Invoke(saveData);
                ActiveSaveSlot = Mathf.Max(0, slotIndex);
                LastSaveRealtime = Time.realtimeSinceStartup;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to save game: {ex.Message}");
                return false;
            }
        }

        public bool LoadGame(int slotIndex = 0)
        {
            ResolveReferences();
            string path = GetSaveFilePath(slotIndex);

            if (!File.Exists(path))
            {
                Debug.Log($"[SaveManager] No save file found at: {path}. Starting fresh game.");
                return false;
            }

            try
            {
                string json = File.ReadAllText(path);
                SaveData saveData = JsonUtility.FromJson<SaveData>(json);
                if (saveData == null) throw new Exception("Parsed SaveData is null.");

                if (saveData.SaveVersion > SaveData.CurrentSaveVersion)
                {
                    Debug.LogWarning($"[SaveManager] Unsupported save version {saveData.SaveVersion}. Aborting load.");
                    return false;
                }

                // Ensure BuildMenuUI has initialized catalog & registered all packed_* structure items before inventory restore!
                BuildMenuUI buildMenu = BuildMenuUI.Instance != null
                    ? BuildMenuUI.Instance
                    : FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
                if (buildMenu != null)
                {
                    buildMenu.FindBuildDefById("soil_plot"); // Triggers InitializeIfNeeded + RegisterAllPackedStructureItems
                }
                FruitTreeCatalog.EnsureFruitItemsRegistered(_itemDatabase);
                LivestockCatalog.EnsureLivestockItemsRegistered(_itemDatabase);
                StrawberryCropCatalog.EnsureRegistered(Resources.Load<CropDatabase>("CropDatabase"), _itemDatabase);
                ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.BakeryId, _itemDatabase);
                ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.DairyId, _itemDatabase);
                ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.SugarMillId, _itemDatabase);
                ProductionMachineCatalog.ResolveRecipes(ProductionMachineCatalog.FeedMillId, _itemDatabase);

                // Cleanly exit any active vehicle BEFORE restoring player pose or truck state
                if (FarmTruckVehicleController.ActiveTruck != null && FarmTruckVehicleController.IsPlayerDrivingAnyTruck)
                {
                    FarmTruckVehicleController.ActiveTruck.ForceRestoreDriverImmediate();
                }

                // 1. Time Restoration
                if (TimeManager.Instance != null && saveData.Time != null)
                {
                    TimeManager.Instance.SetState(new GameTimeState(saveData.Time.Day, saveData.Time.Hour, saveData.Time.Minute));
                }

                // 2. Inventory Restoration (with dynamic packed_* support)
                if (_inventoryController != null && saveData.Inventory != null)
                {
                    int slotCount = saveData.Inventory.SlotCount > 0 ? saveData.Inventory.SlotCount : InventoryState.DefaultCapacity;
                    InventoryState restoredState = new InventoryState(slotCount);

                    if (saveData.Inventory.Slots != null)
                    {
                        for (int i = 0; i < saveData.Inventory.Slots.Length && i < slotCount; i++)
                        {
                            var savedSlot = saveData.Inventory.Slots[i];
                            if (savedSlot != null && !string.IsNullOrEmpty(savedSlot.ItemId))
                            {
                                if (savedSlot.ItemId.StartsWith(BuildMenuUI.PackedItemPrefix, StringComparison.OrdinalIgnoreCase) && buildMenu != null)
                                {
                                    string structId = savedSlot.ItemId.Substring(BuildMenuUI.PackedItemPrefix.Length);
                                    buildMenu.GetOrCreatePackedStructureItem(structId);
                                }

                                if (_itemDatabase != null && _itemDatabase.GetItem(savedSlot.ItemId) == null)
                                {
                                    Debug.LogWarning($"[SaveManager] Unknown item '{savedSlot.ItemId}' in save slot {i}. Skipping.");
                                    continue;
                                }

                                restoredState.SetSlot(i, new InventorySlot(savedSlot.ItemId, savedSlot.Quantity, savedSlot.Durability));
                            }
                        }
                    }

                    _inventoryController.LoadState(restoredState);
                }

                // 3. Player Position, Rotation & Gold Restoration
                if (_playerController != null && saveData.Player != null)
                {
                    CharacterController cc = _playerController.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;

                    _playerController.transform.position = saveData.Player.Position;
                    _playerController.transform.rotation = Quaternion.Euler(0.0f, saveData.Player.RotationY, 0.0f);

                    if (cc != null) cc.enabled = true;
                }

                if (ClockAndGoldHUD.Instance != null && saveData.Player != null && saveData.Player.Gold >= 0)
                {
                    ClockAndGoldHUD.Instance.SetGold(saveData.Player.Gold);
                }
                if (saveData.Player != null && saveData.Player.WateringCanWater >= 0)
                {
                    WateringCanState waterCan = FindAnyObjectByType<WateringCanState>(FindObjectsInactive.Include);
                    if (waterCan != null)
                    {
                        waterCan.SetWater(saveData.Player.WateringCanWater);
                    }
                }

                // 4. World Restoration (v2: Progression, Silo/Barn, Placed Structures, Soil Plots + Crops)
                if (saveData.World != null)
                {
                    FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
                    if (prog != null && saveData.World.FarmLevel >= 1)
                    {
                        prog.LoadState(saveData.World.FarmLevel, saveData.World.FarmXP);
                    }

                    StarterQuestManager quests = StarterQuestManager.EnsureInstance();
                    if (quests != null)
                    {
                        quests.LoadState(saveData.World.StarterQuestStep, saveData.World.StarterQuestProgress);
                    }

                    OrderBoardManager orders = OrderBoardManager.EnsureInstance();
                    if (orders != null)
                    {
                        orders.LoadState(saveData.World.ActiveOrders, saveData.World.CompletedOrderCount);
                    }

                    WeatherManager weather = WeatherManager.EnsureInstance();
                    if (weather != null)
                    {
                        weather.LoadState(saveData.World.CurrentWeather);
                    }

                    FarmJournalAndAchievementsManager journal = FarmJournalAndAchievementsManager.EnsureInstance();
                    if (journal != null)
                    {
                        journal.LoadState(saveData.World.LifetimeStats, saveData.World.UnlockedAchievements);
                    }

                    LandExpansionManager expansion = LandExpansionManager.EnsureInstance();
                    if (expansion != null)
                    {
                        expansion.LoadUnlockedZones(saveData.World.UnlockedExpansionZones);
                    }

                    VillageRelationshipManager relMgr = VillageRelationshipManager.EnsureInstance();
                    if (relMgr != null)
                    {
                        relMgr.LoadTrustPointsFromSave(saveData.World.VillagerTrustPoints);
                    }
                    StoryMilestoneCinematicController.LoadSeenMaskFromSave(saveData.World.SeenStoryMilestonesMask);
                    SeasonAtmosphereController.EnsureInstance().ClearSeasonPreview();
                    VillageEventManager.EnsureInstance().SyncForLoadedSave();

                    FarmStorageManager storage = FarmStorageManager.EnsureInstance();
                    if (storage != null)
                    {
                        storage.LoadFullState(
                            Mathf.Max(1, saveData.World.SiloLevel),
                            Mathf.Max(1, saveData.World.BarnLevel),
                            ToKeyValuePairs(saveData.World.SiloItems),
                            ToKeyValuePairs(saveData.World.BarnItems));
                    }

                    RestorePlacedStructures(buildMenu, saveData.World.PlacedStructures);

                    float offlineSeconds = 0f;
                    if (saveData.TimestampUtc > 0)
                    {
                        double elapsedSec = (DateTime.UtcNow - new DateTime(saveData.TimestampUtc, DateTimeKind.Utc)).TotalSeconds;
                        if (elapsedSec > 0) offlineSeconds = (float)Math.Min(elapsedSec, 86400.0);
                    }
                    RestoreSoilPlots(saveData.World.SoilPlots, offlineSeconds);
                    RestoreFruitTrees(buildMenu, saveData.World.FruitTrees, offlineSeconds);
                    RestoreProductionMachines(buildMenu, saveData.World.ProductionMachines, _itemDatabase, offlineSeconds);
                    RestoreLivestockShelters(buildMenu, saveData.World.LivestockShelters, offlineSeconds);
                    RestoreChickenCoopStates(saveData.World.ChickenCoops);
                    RestorePlacedAnimalPenStates(saveData.World.PlacedAnimalPens, offlineSeconds);
                    RestoreCompostBarrelStates(saveData.World.CompostBarrels);
                    RestoreShelterTiers(saveData.World.ShelterTiers);
                    RestoreWolfInjuries(saveData.World.WolfInjuries);
                    StormFenceDamageController.RestoreBrokenFencesFromSave(saveData.World.BrokenFencePositions);

                    ToolUpgradeManager toolUpgrades = ToolUpgradeManager.EnsureInstance();
                    if (toolUpgrades != null)
                    {
                        toolUpgrades.LoadSaveTiers(saveData.World.ToolUpgradeTiers);
                    }

                    TruckCargoDeliveryController truckCargo = TruckCargoDeliveryController.EnsureInstance();
                    if (truckCargo != null)
                    {
                        truckCargo.LoadCargoSaveData(saveData.World.TruckCargoItems);
                    }

                    PlayerEnergyManager energyMgr = PlayerEnergyManager.EnsureInstance();
                    if (energyMgr != null)
                    {
                        if (saveData.World.HasSavedEnergy)
                        {
                            energyMgr.SetEnergyFromSave(saveData.World.SavedPlayerEnergy);
                        }
                        else
                        {
                            energyMgr.RestoreFullEnergy(silent: true);
                        }
                    }

                    // Restore wild trees AFTER all saved buildings are placed so no tree ever spawns inside a structure!
                    LivingWorldNatureSpawner nature = LivingWorldNatureSpawner.EnsureInstance();
                    if (nature != null)
                    {
                        nature.LoadClearedNatureIds(saveData.World.ClearedNatureIds);
                        nature.ClearOverlappingNatureForAllStructures();
                    }

                    if (saveData.World.RuinedCarRepaired)
                    {
                        Vector3 truckPos = saveData.World.RepairedCarHasSavedPose
                            ? saveData.World.RepairedCarPosition
                            : (RuinedCarInteractable.ActiveInstance != null ? RuinedCarInteractable.ActiveInstance.transform.position : new Vector3(50.6f, 0f, 44.3f));
                        Quaternion truckRot = saveData.World.RepairedCarHasSavedPose
                            ? Quaternion.Euler(0f, saveData.World.RepairedCarRotationY, 0f)
                            : (RuinedCarInteractable.ActiveInstance != null ? RuinedCarInteractable.ActiveInstance.transform.rotation : Quaternion.Euler(0f, 215f, 0f));

                        if (RuinedCarInteractable.ActiveInstance != null)
                        {
                            Destroy(RuinedCarInteractable.ActiveInstance.gameObject);
                        }
                        RuinedCarInteractable.TrySpawnRepairedDrivableTruck(truckPos, truckRot);
                    }
                    else
                    {
                        if (FarmTruckVehicleController.ActiveTruck != null)
                        {
                            FarmTruckVehicleController oldTruck = FarmTruckVehicleController.ActiveTruck;
                            oldTruck.ForceRestoreDriverImmediate();
                            oldTruck.gameObject.SetActive(false);
                            Destroy(oldTruck.gameObject);
                        }
                        if (RuinedCarInteractable.ActiveInstance != null)
                        {
                            RuinedCarInteractable.ActiveInstance.SetRepairedState(false, playFeedback: false);
                        }
                        else if (nature != null)
                        {
                            nature.EnsureRuinedCarSpawned();
                        }
                    }
                }

                Debug.Log($"[SaveManager] Full world loaded successfully from: {path}");
                OnGameLoaded?.Invoke(saveData);
                ActiveSaveSlot = Mathf.Max(0, slotIndex);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to load save file: {ex.Message}");
                try
                {
                    string corruptBackupPath = path + ".corrupt";
                    if (File.Exists(corruptBackupPath)) File.Delete(corruptBackupPath);
                    File.Copy(path, corruptBackupPath);
                }
                catch { }
                return false;
            }
        }

        private static void RestorePlacedStructures(BuildMenuUI buildMenu, PlacedStructureSaveData[] savedStructures)
        {
            // Clear existing runtime-placed structures before respawning
            RemovableStructure[] existing = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null) Destroy(existing[i].gameObject);
            }

            if (buildMenu == null || savedStructures == null) return;

            for (int i = 0; i < savedStructures.Length; i++)
            {
                PlacedStructureSaveData s = savedStructures[i];
                if (s == null || string.IsNullOrEmpty(s.StructureId)) continue;
                buildMenu.SpawnSavedStructure(
                    s.StructureId,
                    s.Position,
                    s.RotationY,
                    s.HasSliceBounds,
                    s.SliceSpansLocalX,
                    s.SliceLocalMin,
                    s.SliceLocalMax);
            }
        }

        private static void RestoreFruitTrees(BuildMenuUI buildMenu, FruitTreeSaveData[] savedTrees, float offlineElapsedSeconds)
        {
            FruitTreePlot[] existing = FindObjectsByType<FruitTreePlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null) Destroy(existing[i].gameObject);
            }

            if (buildMenu == null || savedTrees == null || savedTrees.Length == 0) return;

            for (int i = 0; i < savedTrees.Length; i++)
            {
                FruitTreeSaveData s = savedTrees[i];
                if (s == null || string.IsNullOrEmpty(s.TreeId)) continue;

                GameObject go = buildMenu.SpawnSavedStructure(s.TreeId, s.Position, s.RotationY);
                if (go == null) continue;

                FruitTreePlot plot = go.GetComponent<FruitTreePlot>();
                if (plot != null)
                {
                    plot.RestoreSavedState((FruitTreeStage)s.Stage, s.ElapsedSeconds, s.RemainingHarvests, offlineElapsedSeconds);
                }
            }
        }

        private static void RestoreProductionMachines(
            BuildMenuUI buildMenu,
            ProductionMachineSaveData[] savedMachines,
            ItemDatabase itemDb,
            float offlineElapsedSeconds)
        {
            ProductionMachine[] existing = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null) Destroy(existing[i].gameObject);
            }

            if (buildMenu == null || savedMachines == null || savedMachines.Length == 0) return;

            for (int i = 0; i < savedMachines.Length; i++)
            {
                ProductionMachineSaveData s = savedMachines[i];
                if (s == null || string.IsNullOrEmpty(s.MachineId)) continue;

                GameObject go = buildMenu.SpawnSavedStructure(s.MachineId, s.Position, s.RotationY);
                if (go == null) continue;

                ProductionMachine machine = go.GetComponent<ProductionMachine>();
                if (machine != null)
                {
                    machine.SetWearStateFromSave(s.CompletedBatchesSinceRepair, s.IsBroken);
                    machine.RestoreSavedState(
                        s.UnlockedSlots,
                        s.QueuedRecipeIds,
                        s.ActiveElapsedSeconds,
                        s.ReadyItemIds,
                        s.ReadyQuantities,
                        s.ReadyXps,
                        itemDb,
                        offlineElapsedSeconds);
                }
            }
        }

        private static void RestoreLivestockShelters(
            BuildMenuUI buildMenu,
            LivestockShelterSaveData[] savedShelters,
            float offlineElapsedSeconds)
        {
            LivestockShelterInteractable[] existing = FindObjectsByType<LivestockShelterInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null) Destroy(existing[i].gameObject);
            }

            if (buildMenu == null || savedShelters == null || savedShelters.Length == 0) return;

            for (int i = 0; i < savedShelters.Length; i++)
            {
                LivestockShelterSaveData s = savedShelters[i];
                if (s == null || string.IsNullOrEmpty(s.StructureId)) continue;

                GameObject go = buildMenu.SpawnSavedStructure(s.StructureId, s.Position, s.RotationY);
                if (go == null) continue;

                LivestockShelterInteractable shelter = go.GetComponent<LivestockShelterInteractable>();
                if (shelter != null)
                {
                    shelter.RestoreSavedSlots(s.Animals, offlineElapsedSeconds);
                }
            }
        }

        private static void RestoreSoilPlots(SoilPlotSaveData[] savedPlots, float offlineElapsedSeconds)
        {
            // Clear existing soil plots before respawning
            FarmSoilPlot[] existing = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null) Destroy(existing[i].gameObject);
            }

            if (savedPlots == null || savedPlots.Length == 0) return;

            SoilPlotPlacer placer = SoilPlotPlacer.Instance != null
                ? SoilPlotPlacer.Instance
                : FindAnyObjectByType<SoilPlotPlacer>(FindObjectsInactive.Include);
            if (placer == null) return;

            for (int i = 0; i < savedPlots.Length; i++)
            {
                SoilPlotSaveData sp = savedPlots[i];
                if (sp == null) continue;

                GameObject plotObj = placer.SpawnSoilPlotInstance(sp.Position, Quaternion.Euler(0f, sp.RotationY, 0f));
                if (plotObj == null) continue;

                FarmSoilPlot plot = plotObj.GetComponent<FarmSoilPlot>();
                if (plot != null)
                {
                    plot.RestoreSavedState((SoilPlotState)sp.State, sp.PlantedCropId, sp.ElapsedGrowthSeconds);
                    if (offlineElapsedSeconds > 0f)
                    {
                        plot.AdvanceGrowth(offlineElapsedSeconds);
                    }
                }
            }
        }

        private static void RestoreShelterTiers(ShelterTierSaveData[] savedTiers)
        {
            if (savedTiers == null || savedTiers.Length == 0) return;
            AnimalShelterCapacity[] live = FindObjectsByType<AnimalShelterCapacity>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (live == null || live.Length == 0) return;

            for (int i = 0; i < savedTiers.Length; i++)
            {
                ShelterTierSaveData s = savedTiers[i];
                if (s == null) continue;

                AnimalShelterCapacity best = null;
                float bestDistSq = 2.5f * 2.5f;
                for (int j = 0; j < live.Length; j++)
                {
                    if (live[j] == null) continue;
                    float dSq = (live[j].transform.position - s.Position).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = live[j];
                    }
                }

                if (best != null)
                {
                    best.SetTierFromSave(s.Tier);
                }
            }
        }

        private static void RestoreWolfInjuries(WolfInjurySaveData[] savedInjuries)
        {
            if (savedInjuries == null || savedInjuries.Length == 0) return;

            List<GameObject> animals = new List<GameObject>(16);
            CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cows.Length; i++) if (cows[i] != null) animals.Add(cows[i].gameObject);
            ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < chickens.Length; i++) if (chickens[i] != null) animals.Add(chickens[i].gameObject);

            for (int i = 0; i < savedInjuries.Length; i++)
            {
                WolfInjurySaveData s = savedInjuries[i];
                if (s == null || s.StressedUntilDay <= 0) continue;

                GameObject best = null;
                float bestDistSq = 3.0f * 3.0f;
                for (int j = 0; j < animals.Count; j++)
                {
                    float dSq = (animals[j].transform.position - s.Position).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = animals[j];
                    }
                }

                if (best != null)
                {
                    AnimalWolfVulnerability.EnsureOn(best).SetStressedUntilDayFromSave(s.StressedUntilDay);
                }
            }
        }

        private static void RestoreChickenCoopStates(ChickenCoopSaveData[] savedCoops)
        {
            if (savedCoops == null || savedCoops.Length == 0) return;
            ChickenCoopController[] live = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            bool[] used = new bool[live.Length];
            for (int i = 0; i < savedCoops.Length; i++)
            {
                ChickenCoopSaveData s = savedCoops[i];
                if (s == null) continue;
                int best = -1;
                float bestDist = 4.0f;
                for (int j = 0; j < live.Length; j++)
                {
                    if (used[j] || live[j] == null) continue;
                    float d = Vector3.Distance(live[j].transform.position, s.Position);
                    if (d < bestDist) { bestDist = d; best = j; }
                }
                if (best >= 0)
                {
                    used[best] = true;
                    live[best].RestoreSavedState(s.FeedLevel, s.WaterLevel, s.PendingEggs, s.EggHourAccumulator);
                }
            }
        }

        private static void RestorePlacedAnimalPenStates(PlacedAnimalPenSaveData[] savedPens, float offlineSeconds)
        {
            if (savedPens == null || savedPens.Length == 0) return;
            FarmAnimalPen[] live = FindObjectsByType<FarmAnimalPen>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            bool[] used = new bool[live.Length];
            for (int i = 0; i < savedPens.Length; i++)
            {
                PlacedAnimalPenSaveData s = savedPens[i];
                if (s == null) continue;
                int best = -1;
                float bestDist = 4.0f;
                for (int j = 0; j < live.Length; j++)
                {
                    if (used[j] || live[j] == null) continue;
                    float d = Vector3.Distance(live[j].transform.position, s.Position);
                    if (d < bestDist) { bestDist = d; best = j; }
                }
                if (best >= 0)
                {
                    used[best] = true;
                    live[best].RestoreSavedState(s.States, s.ElapsedSeconds, offlineSeconds);
                }
            }
        }

        private static void RestoreCompostBarrelStates(CompostBarrelSaveData[] savedBarrels)
        {
            if (savedBarrels == null || savedBarrels.Length == 0) return;
            CompostBarrelInteractable[] live = FindObjectsByType<CompostBarrelInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            bool[] used = new bool[live.Length];
            for (int i = 0; i < savedBarrels.Length; i++)
            {
                CompostBarrelSaveData s = savedBarrels[i];
                if (s == null) continue;
                int best = -1;
                float bestDist = 3.0f;
                for (int j = 0; j < live.Length; j++)
                {
                    if (used[j] || live[j] == null) continue;
                    float d = Vector3.Distance(live[j].transform.position, s.Position);
                    if (d < bestDist) { bestDist = d; best = j; }
                }
                if (best >= 0)
                {
                    used[best] = true;
                    live[best].SetCurrentFill(s.CurrentFill);
                }
            }
        }

        private static InventorySlotSaveData[] ConvertStorageDict(IReadOnlyDictionary<string, int> dict)
        {
            if (dict == null || dict.Count == 0) return Array.Empty<InventorySlotSaveData>();
            List<InventorySlotSaveData> list = new List<InventorySlotSaveData>(dict.Count);
            foreach (var kv in dict)
            {
                if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0)
                {
                    list.Add(new InventorySlotSaveData(kv.Key, kv.Value));
                }
            }
            return list.ToArray();
        }

        private static List<KeyValuePair<string, int>> ToKeyValuePairs(InventorySlotSaveData[] arr)
        {
            List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>();
            if (arr == null) return list;
            for (int i = 0; i < arr.Length; i++)
            {
                if (arr[i] != null && !string.IsNullOrEmpty(arr[i].ItemId) && arr[i].Quantity > 0)
                {
                    list.Add(new KeyValuePair<string, int>(arr[i].ItemId, arr[i].Quantity));
                }
            }
            return list;
        }

        #region Testing Helpers

        public void SetReferencesForTesting(PlayerController player, InventoryController inventory, ItemDatabase database)
        {
            _playerController = player;
            _inventoryController = inventory;
            _itemDatabase = database;
        }

        #endregion
    }
}
