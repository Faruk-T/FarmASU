using System;
using FarmASU.Economy;
using FarmASU.Farming.Animals;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Root data-transfer object (DTO) for saving and loading the full game & world state in FarmASU.
    /// Pure C# serializable class compatible with Unity JsonUtility.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentSaveVersion = 2;

        [Tooltip("Schema version number for backwards compatibility and migrations.")]
        public int SaveVersion = CurrentSaveVersion;

        [Tooltip("UTC timestamp ticks when the save was recorded.")]
        public long TimestampUtc;

        public PlayerSaveData Player = new PlayerSaveData();
        public InventorySaveData Inventory = new InventorySaveData();
        public TimeSaveData Time = new TimeSaveData();
        public FarmWorldSaveData World = new FarmWorldSaveData();
    }

    [Serializable]
    public class PlayerSaveData
    {
        public Vector3 Position;
        public float RotationY;
        public int Gold;
        public int WateringCanWater = -1;

        public PlayerSaveData()
        {
            Position = Vector3.zero;
            RotationY = 0.0f;
            Gold = 0;
        }

        public PlayerSaveData(Vector3 position, float rotationY, int gold = 0)
        {
            Position = position;
            RotationY = rotationY;
            Gold = gold;
        }
    }

    [Serializable]
    public class InventorySaveData
    {
        public int SlotCount;
        public InventorySlotSaveData[] Slots = Array.Empty<InventorySlotSaveData>();

        public InventorySaveData()
        {
            SlotCount = 0;
            Slots = Array.Empty<InventorySlotSaveData>();
        }

        public InventorySaveData(int slotCount, InventorySlotSaveData[] slots)
        {
            SlotCount = slotCount;
            Slots = slots ?? Array.Empty<InventorySlotSaveData>();
        }
    }

    [Serializable]
    public class InventorySlotSaveData
    {
        public string ItemId;
        public int Quantity;
        public int Durability;

        public InventorySlotSaveData()
        {
            ItemId = string.Empty;
            Quantity = 0;
            Durability = 0;
        }

        public InventorySlotSaveData(string itemId, int quantity, int durability = 0)
        {
            ItemId = itemId ?? string.Empty;
            Quantity = quantity;
            Durability = Mathf.Max(0, durability);
        }
    }

    [Serializable]
    public class TimeSaveData
    {
        public int Day;
        public int Hour;
        public int Minute;

        public TimeSaveData()
        {
            Day = 1;
            Hour = 6;
            Minute = 0;
        }

        public TimeSaveData(int day, int hour, int minute)
        {
            Day = day;
            Hour = hour;
            Minute = minute;
        }
    }

    [Serializable]
    public class FarmWorldSaveData
    {
        public int FarmLevel = 1;
        public int FarmXP = 0;
        public int StarterQuestStep = 0;
        public int StarterQuestProgress = 0;
        public int SiloLevel = 1;
        public int BarnLevel = 1;
        public InventorySlotSaveData[] SiloItems = Array.Empty<InventorySlotSaveData>();
        public InventorySlotSaveData[] BarnItems = Array.Empty<InventorySlotSaveData>();
        public PlacedStructureSaveData[] PlacedStructures = Array.Empty<PlacedStructureSaveData>();
        public SoilPlotSaveData[] SoilPlots = Array.Empty<SoilPlotSaveData>();
        public int CompletedOrderCount = 0;
        public FarmOrderEntry[] ActiveOrders = Array.Empty<FarmOrderEntry>();
        public int CurrentWeather = 0;
        public FarmLifetimeStats LifetimeStats = new FarmLifetimeStats();
        public string[] UnlockedAchievements = Array.Empty<string>();
        public FruitTreeSaveData[] FruitTrees = Array.Empty<FruitTreeSaveData>();
        public ProductionMachineSaveData[] ProductionMachines = Array.Empty<ProductionMachineSaveData>();
        public LivestockShelterSaveData[] LivestockShelters = Array.Empty<LivestockShelterSaveData>();
        public string[] UnlockedExpansionZones = Array.Empty<string>();
        public string[] ClearedNatureIds = Array.Empty<string>();
        public bool RuinedCarRepaired = false;
        public bool RepairedCarHasSavedPose = false;
        public Vector3 RepairedCarPosition;
        public float RepairedCarRotationY;
        public int[] VillagerTrustPoints = Array.Empty<int>();
        public int SeenStoryMilestonesMask = 0;
        public ChickenCoopSaveData[] ChickenCoops = Array.Empty<ChickenCoopSaveData>();
        public PlacedAnimalPenSaveData[] PlacedAnimalPens = Array.Empty<PlacedAnimalPenSaveData>();
        public CompostBarrelSaveData[] CompostBarrels = Array.Empty<CompostBarrelSaveData>();
        public bool HasSavedEnergy = false;
        public float SavedPlayerEnergy = 100f;
        public ShelterTierSaveData[] ShelterTiers = Array.Empty<ShelterTierSaveData>();
        public WolfInjurySaveData[] WolfInjuries = Array.Empty<WolfInjurySaveData>();
        public Vector3[] BrokenFencePositions = Array.Empty<Vector3>();
        public int[] ToolUpgradeTiers = Array.Empty<int>();
        public InventorySlotSaveData[] TruckCargoItems = Array.Empty<InventorySlotSaveData>();
    }

    [Serializable]
    public class FruitTreeSaveData
    {
        public string TreeId;
        public Vector3 Position;
        public float RotationY;
        public int Stage;
        public float ElapsedSeconds;
        public int RemainingHarvests;

        public FruitTreeSaveData() { }

        public FruitTreeSaveData(string treeId, Vector3 position, float rotationY, int stage, float elapsedSeconds, int remainingHarvests)
        {
            TreeId = treeId ?? string.Empty;
            Position = position;
            RotationY = rotationY;
            Stage = stage;
            ElapsedSeconds = Mathf.Max(0f, elapsedSeconds);
            RemainingHarvests = Mathf.Max(0, remainingHarvests);
        }
    }

    [Serializable]
    public class PlacedStructureSaveData
    {
        public string StructureId;
        public Vector3 Position;
        public float RotationY;
        public bool HasSliceBounds;
        public bool SliceSpansLocalX;
        public float SliceLocalMin;
        public float SliceLocalMax;

        public PlacedStructureSaveData() { }

        public PlacedStructureSaveData(string structureId, Vector3 position, float rotationY)
        {
            StructureId = structureId ?? string.Empty;
            Position = position;
            RotationY = rotationY;
        }
    }

    [Serializable]
    public class SoilPlotSaveData
    {
        public Vector3 Position;
        public float RotationY;
        public int State;
        public string PlantedCropId;
        public float ElapsedGrowthSeconds;

        public SoilPlotSaveData() { }

        public SoilPlotSaveData(Vector3 position, float rotationY, int state, string plantedCropId, float elapsedGrowthSeconds)
        {
            Position = position;
            RotationY = rotationY;
            State = state;
            PlantedCropId = plantedCropId ?? string.Empty;
            ElapsedGrowthSeconds = Mathf.Max(0f, elapsedGrowthSeconds);
        }
    }

    [Serializable]
    public class ProductionMachineSaveData
    {
        public string MachineId;
        public Vector3 Position;
        public float RotationY;
        public int UnlockedSlots;
        public string[] QueuedRecipeIds = Array.Empty<string>();
        public float ActiveElapsedSeconds;
        public string[] ReadyItemIds = Array.Empty<string>();
        public int[] ReadyQuantities = Array.Empty<int>();
        public int[] ReadyXps = Array.Empty<int>();
        public int CompletedBatchesSinceRepair = 0;
        public bool IsBroken = false;

        public ProductionMachineSaveData() { }
    }

    [Serializable]
    public class LivestockShelterSaveData
    {
        public string StructureId;
        public Vector3 Position;
        public float RotationY;
        public LivestockSlotData[] Animals = Array.Empty<LivestockSlotData>();

        public LivestockShelterSaveData() { }

        public LivestockShelterSaveData(string structureId, Vector3 position, float rotationY, LivestockSlotData[] animals)
        {
            StructureId = structureId ?? string.Empty;
            Position = position;
            RotationY = rotationY;
            Animals = animals ?? Array.Empty<LivestockSlotData>();
        }
    }

    [Serializable]
    public class ChickenCoopSaveData
    {
        public Vector3 Position;
        public float FeedLevel = 1f;
        public float WaterLevel = 1f;
        public int PendingEggs = 0;
        public float EggHourAccumulator = 0f;
    }

    [Serializable]
    public class PlacedAnimalPenSaveData
    {
        public Vector3 Position;
        public int[] States = Array.Empty<int>();
        public float[] ElapsedSeconds = Array.Empty<float>();
    }

    [Serializable]
    public class CompostBarrelSaveData
    {
        public Vector3 Position;
        public float CurrentFill = 0f;
    }

    [Serializable]
    public class ShelterTierSaveData
    {
        public Vector3 Position;
        public int Tier = 1;
    }

    [Serializable]
    public class WolfInjurySaveData
    {
        public Vector3 Position;
        public int StressedUntilDay = 0;
    }
}
