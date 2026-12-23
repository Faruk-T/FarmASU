using System;
using System.Collections;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    public enum SoilPlotState
    {
        Untilled = 0,
        TilledDry = 1,
        TilledWet = 2
    }

    /// <summary>
    /// Interactive 3-state soil plot connecting:
    /// 1) Untilled Dry Soil prefab -> [Hoe] -> Tilled Dry Soil prefab
    /// 2) Tilled Dry Soil prefab   -> [Watering Can (Matara)] -> Tilled Wet Soil prefab
    /// 3) Tilled Soil (Dry or Wet) -> [Seed Bag] -> Planted Crop (Stage 1..N)
    /// 4) TimeManager.OnDayChanged -> Watered crops advance 1 day & soil dries back to TilledDry
    /// 5) Mature Crop              -> [Sickle / Hand] -> Harvest into InventoryController
    /// </summary>
    public class FarmSoilPlot : MonoBehaviour, IInteractable
    {
        public const string HoeItemId = "hoe";
        public const string WateringCanItemId = "watering_can";
        public const string SickleItemId = "scythe";
        public const float PlotGridStep = 1.50f;

        public const float HoldTillSeconds = 0.85f;
        public const float HoldWaterSeconds = 0.7f;
        public const float HoldPlantSeconds = 0.8f;
        public const float HoldHarvestSeconds = 1.0f;

        private static readonly HashSet<FarmSoilPlot> ActivePlots = new HashSet<FarmSoilPlot>();
        private static readonly int NeighborsPropId = Shader.PropertyToID("_Neighbors");
        private static Material s_organicUntilledMat;
        private static Material s_organicTilledDryMat;
        private static Material s_organicTilledWetMat;

        [Header("3 Soil State Visual Models (SoilPack)")]
        [SerializeField] private GameObject _untilledModel;
        [SerializeField] private GameObject _tilledDryModel;
        [SerializeField] private GameObject _tilledWetModel;
        [SerializeField] private Transform _cropAnchor;

        [Header("Catalog Reference")]
        [SerializeField] private CropDatabase _cropDatabase;

        [Header("Runtime State")]
        [SerializeField] private SoilPlotState _state = SoilPlotState.Untilled;
        [SerializeField] private CropDefinition _plantedCrop;
        [SerializeField] private float _elapsedGrowthSeconds;
        [SerializeField] private int _growthDay;
        [SerializeField] private int _wateredHoursAccumulated;

        private CropVisualizer _activeCropVisualizer;
        private HotbarController _hotbar;
        private InventoryController _inventory;
        private WateringCanState _wateringCan;
        private PlayerController _playerController;
        private MeshRenderer _organicSurfaceRenderer;
        private MeshFilter _organicSurfaceFilter;
        private MaterialPropertyBlock _mpb;

        public static int ActivePlotCount => ActivePlots.Count;
        public static IReadOnlyCollection<FarmSoilPlot> AllActivePlots => ActivePlots;

        public SoilPlotState State => _state;
        public bool IsWatered => _state == SoilPlotState.TilledWet;
        public bool IsSpeedBoosted => _state == SoilPlotState.TilledWet;
        public bool HasPlantedCrop => _plantedCrop != null;
        public CropDefinition PlantedCrop => _plantedCrop;
        public float ElapsedGrowthSeconds => _elapsedGrowthSeconds;
        public float TotalGrowthSeconds => _plantedCrop != null ? _plantedCrop.GrowthDurationSeconds : 0f;
        public float RemainingGrowthSeconds => _plantedCrop != null ? Mathf.Max(0f, TotalGrowthSeconds - _elapsedGrowthSeconds) : 0f;
        public float EffectiveRemainingSeconds => _plantedCrop != null ? RemainingGrowthSeconds : 0f;
        public float GrowthProgress01 => _plantedCrop != null && TotalGrowthSeconds > 0f
            ? Mathf.Clamp01(_elapsedGrowthSeconds / TotalGrowthSeconds)
            : 0f;
        public bool IsMature => _plantedCrop != null && _elapsedGrowthSeconds >= TotalGrowthSeconds;
        public bool IsActivelyGrowing => _plantedCrop != null && !IsMature && IsWatered;
        public int GrowthDay => _growthDay;
        public int MaxGrowthDays => _plantedCrop != null ? _plantedCrop.GrowthDays : 0;
        public string CropDisplayName => _plantedCrop != null ? _plantedCrop.DisplayName : GetSoilStateTitle();
        public string FormattedRemainingTime => FormatRemainingTime(EffectiveRemainingSeconds);

        public string InteractionPrompt
        {
            get
            {
                ResolvePlayerReferences();
                string prompt = BuildContextualPrompt();
                GameObject interactor = _playerController != null ? _playerController.gameObject : null;
                if (interactor != null && GetInteractHoldDuration(interactor) > 0.01f)
                {
                    return $"{prompt} · Basılı tut";
                }

                return prompt;
            }
        }

        /// <summary>True when another plot already occupies this 1.5m farm grid cell.</summary>
        public static bool IsGridCellOccupied(Vector3 worldPos)
        {
            float sx = Mathf.Round(worldPos.x / PlotGridStep) * PlotGridStep;
            float sz = Mathf.Round(worldPos.z / PlotGridStep) * PlotGridStep;
            float tol = PlotGridStep * 0.35f;

            foreach (FarmSoilPlot plot in ActivePlots)
            {
                if (plot == null) continue;
                float dx = Mathf.Abs(plot.transform.position.x - sx);
                float dz = Mathf.Abs(plot.transform.position.z - sz);
                if (dx < tol && dz < tol)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool AnyPlotInRotatedFootprint(Vector3 center, Vector3 halfExtents, Quaternion rot)
        {
            float pad = PlotGridStep * 0.36f;
            float checkR = Mathf.Max(halfExtents.x, halfExtents.z) + pad;
            float checkRSq = checkR * checkR;
            Quaternion invRot = Quaternion.Inverse(rot);

            foreach (FarmSoilPlot plot in ActivePlots)
            {
                if (plot == null) continue;
                Vector3 d = plot.transform.position - center;
                d.y = 0f;
                if (d.sqrMagnitude >= checkRSq) continue;

                Vector3 localPlot = invRot * d;
                if (Mathf.Abs(localPlot.x) < halfExtents.x + pad && Mathf.Abs(localPlot.z) < halfExtents.z + pad)
                {
                    return true;
                }
            }
            return false;
        }

        public static string FormatRemainingTime(float seconds)
        {
            int totalSec = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            return $"{mins:00}:{secs:00}";
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            EnsureWalkableTriggerColliders();
            ApplySoilVisualState();
        }

        private void EnsureWalkableTriggerColliders()
        {
            // Keep soil plot colliders as triggers so the player walks smoothly across flat ground
            // instead of stepping up onto a 24cm solid block, while crosshair/tooltip raycasts still hit them.
            Collider[] cols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null) continue;
                if (c is MeshCollider mc && !mc.convex)
                {
                    mc.enabled = false;
                }
                else
                {
                    c.isTrigger = true;
                    if (c is BoxCollider bc && bc.gameObject == gameObject && bc.size.y < 0.45f)
                    {
                        bc.size = new Vector3(bc.size.x, 0.52f, bc.size.z);
                        bc.center = new Vector3(bc.center.x, 0.24f, bc.center.z);
                    }
                }
            }
        }

        private void OnEnable()
        {
            ActivePlots.Add(this);
            SubscribeFarmTick();
        }

        private void Start()
        {
            ResolvePlayerReferences();
            StrawberryCropCatalog.EnsureRegistered(_cropDatabase, _hotbar != null ? _hotbar.ItemDatabase : null);
            SubscribeFarmTick();
            FarmProgressionManager.EnsureInstance();

            EnsureOrganicTerrainSurface();
            ApplySoilVisualState();
            RefreshSelfAndNeighbors();
        }

        private void OnDisable()
        {
            ActivePlots.Remove(this);
            RefreshNearbyNeighborsOnly();
            UnsubscribeFarmTick();
        }

        private void SubscribeFarmTick()
        {
            if (!Application.isPlaying) return;
            FarmTickManager tickMgr = FarmTickManager.EnsureInstance();
            if (tickMgr != null)
            {
                tickMgr.OnFarmTick -= HandleFarmTick;
                tickMgr.OnFarmTick += HandleFarmTick;
            }
        }

        private void UnsubscribeFarmTick()
        {
            FarmTickManager tickMgr = FarmTickManager.Instance;
            if (tickMgr != null)
            {
                tickMgr.OnFarmTick -= HandleFarmTick;
            }
        }

        public void ConfigurePrefabReferences(
            GameObject untilledModel,
            GameObject tilledDryModel,
            GameObject tilledWetModel,
            Transform cropAnchor,
            CropDatabase cropDatabase)
        {
            _untilledModel = untilledModel;
            _tilledDryModel = tilledDryModel;
            _tilledWetModel = tilledWetModel;
            _cropAnchor = cropAnchor;
            _cropDatabase = cropDatabase;
            _state = SoilPlotState.Untilled;
            ApplySoilVisualState();
        }

        public bool CanInteract(GameObject interactor)
        {
            return true;
        }

        /// <summary>Seconds to hold Interact; always 0 (instant single-tap [E] interaction).</summary>
        public float GetInteractHoldDuration(GameObject interactor)
        {
            return 0f;
        }

        private struct FarmChargedAction
        {
            public float HoldSeconds;
        }

        private bool TryGetChargedFarmAction(GameObject interactor, out FarmChargedAction action)
        {
            action = default;
            ResolvePlayerReferences();
            ItemDefinition heldItem = GetCurrentlyHeldItem();
            string heldId = heldItem != null ? heldItem.Id : string.Empty;

            if (_state == SoilPlotState.Untilled)
            {
                if (string.Equals(heldId, HoeItemId, StringComparison.OrdinalIgnoreCase))
                {
                    action.HoldSeconds = HoldTillSeconds * ToolUpgradeManager.GetHoldDurationMultiplier(HoeItemId);
                    return true;
                }

                return false;
            }

            if (_plantedCrop != null && IsMature)
            {
                if (_plantedCrop.RequiresSickle &&
                    !string.Equals(heldId, SickleItemId, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                float mult = _plantedCrop.RequiresSickle ? ToolUpgradeManager.GetHoldDurationMultiplier(SickleItemId) : 1f;
                action.HoldSeconds = HoldHarvestSeconds * mult;
                return true;
            }

            if (string.Equals(heldId, WateringCanItemId, StringComparison.OrdinalIgnoreCase))
            {
                if (_state == SoilPlotState.TilledWet)
                {
                    return false;
                }

                if (_wateringCan != null && _wateringCan.CurrentWater <= 0)
                {
                    return false;
                }

                action.HoldSeconds = HoldWaterSeconds * ToolUpgradeManager.GetHoldDurationMultiplier(WateringCanItemId);
                return true;
            }

            if (_plantedCrop == null)
            {
                CropDefinition seedCrop = _cropDatabase != null ? _cropDatabase.FindBySeedOrHarvestItemId(heldId) : null;
                if (seedCrop != null)
                {
                    if (!GameTestMode.UnlimitedResources &&
                        (_inventory == null || !_inventory.HasItem(heldId, 1)))
                    {
                        return false;
                    }

                    action.HoldSeconds = HoldPlantSeconds;
                    return true;
                }
            }

            return false;
        }

        public void Interact(GameObject interactor)
        {
            ResolvePlayerReferences();
            ItemDefinition heldItem = GetCurrentlyHeldItem();
            string heldId = heldItem != null ? heldItem.Id : string.Empty;

            // 1. Untilled Dry Soil -> MUST be hoed first! Cannot plant or water until tilled.
            if (_state == SoilPlotState.Untilled)
            {
                if (string.Equals(heldId, HoeItemId, StringComparison.OrdinalIgnoreCase))
                {
                    if (!PlayerEnergyManager.EnsureInstance().TryConsumeEnergy(PlayerEnergyManager.CostTill, "Çapalamak"))
                    {
                        return;
                    }
                    _state = SoilPlotState.TilledDry;
                    ApplySoilVisualState();
                    PlayerActionAnimationController.Play(PlayerActionKind.HoeTill);
                    WearHeldTool();

                    int extraTilled = ApplyAdjacentAoEAction(ToolUpgradeManager.GetMultiPlotCount(HoeItemId) - 1, p => p._state == SoilPlotState.Untilled, p =>
                    {
                        p._state = SoilPlotState.TilledDry;
                        p.ApplySoilVisualState();
                    });
                    string tillMsg = extraTilled > 0
                        ? $"{ToolUpgradeManager.GetTierDisplayName(ToolUpgradeManager.GetTier(HoeItemId))} Çapa ile {1 + extraTilled} tarla birden çapalandı!"
                        : "Toprak çapalandı! Şimdi tohum ekebilir ve sulayabilirsin.";
                    ToastNotificationUI.Show(tillMsg, ToastType.Success);
                }
                else
                {
                    ToastNotificationUI.Show("Önce eline Çapa alıp toprağı çapalamalısın!", ToastType.Warning);
                }
                return;
            }

            // 2. Mature crop -> Harvest (yields Crop + Seed + XP)!
            if (_plantedCrop != null && IsMature)
            {
                if (_plantedCrop.RequiresSickle && !string.Equals(heldId, SickleItemId, StringComparison.OrdinalIgnoreCase))
                {
                    ToastNotificationUI.Show($"{_plantedCrop.DisplayName} biçmek için eline Orak/Tırpan almalısın!", ToastType.Warning);
                    return;
                }

                if (!PlayerEnergyManager.EnsureInstance().TryConsumeEnergy(PlayerEnergyManager.CostHarvest, "Hasat"))
                {
                    return;
                }

                PlayerActionAnimationController.Play(PlayerActionKind.SickleHarvest);
                bool usedScythe = string.Equals(heldId, SickleItemId, StringComparison.OrdinalIgnoreCase);
                HarvestCrop();
                if (usedScythe)
                {
                    int extraSlots = ToolUpgradeManager.GetMultiPlotCount(SickleItemId) - 1;
                    ApplyAdjacentAoEAction(extraSlots, p => p._plantedCrop != null && p.IsMature, p => p.HarvestCrop(suppressToolWear: true));
                }
                return;
            }

            // 3. Watering action (TilledDry -> TilledWet starts real-time growth!)
            if (string.Equals(heldId, WateringCanItemId, StringComparison.OrdinalIgnoreCase))
            {
                if (_state == SoilPlotState.TilledWet)
                {
                    ToastNotificationUI.Show("Bu toprak zaten sulanmış!", ToastType.Info);
                    return;
                }

                if (!PlayerEnergyManager.EnsureInstance().HasEnoughEnergy(PlayerEnergyManager.CostWater))
                {
                    PlayerEnergyManager.EnsureInstance().TryConsumeEnergy(PlayerEnergyManager.CostWater, "Sulamak");
                    return;
                }

                if (_wateringCan != null && !_wateringCan.TryConsumeWater(1))
                {
                    ToastNotificationUI.Show("Sulama Matarası boş! Evin önündeki Su Kuyusu'ndan doldur.", ToastType.Warning);
                    return;
                }

                PlayerEnergyManager.EnsureInstance().TryConsumeEnergy(PlayerEnergyManager.CostWater, "Sulamak");

                _state = SoilPlotState.TilledWet;
                ApplySoilVisualState();
                PlayerActionAnimationController.Play(PlayerActionKind.WaterPour);
                FarmAudioAndVfxFeedback.PlayWaterFeedback(transform.position);
                StarterQuestManager.Instance?.NotifyPlotWatered();

                int extraWatered = ApplyAdjacentAoEAction(ToolUpgradeManager.GetMultiPlotCount(WateringCanItemId) - 1, p => p._state == SoilPlotState.TilledDry, p =>
                {
                    p._state = SoilPlotState.TilledWet;
                    p.ApplySoilVisualState();
                    FarmAudioAndVfxFeedback.PlayWaterFeedback(p.transform.position);
                    StarterQuestManager.Instance?.NotifyPlotWatered();
                });

                string remTxt = _wateringCan != null ? $" (Matara: {_wateringCan.CurrentWater}/{_wateringCan.MaxWater})" : "";
                if (extraWatered > 0)
                {
                    ToastNotificationUI.Show($"{ToolUpgradeManager.GetTierDisplayName(ToolUpgradeManager.GetTier(WateringCanItemId))} Matara ile {1 + extraWatered} tarla birden sulandı!{remTxt}", ToastType.Success);
                }
                else if (_plantedCrop != null)
                {
                    ToastNotificationUI.Show($"{_plantedCrop.DisplayName} sulandı! Büyüme başladı ({FormattedRemainingTime}).{remTxt}", ToastType.Success);
                }
                else
                {
                    ToastNotificationUI.Show($"Toprak sulandı! Şimdi tohum ekebilirsin.{remTxt}", ToastType.Info);
                }
                return;
            }

            // 3.5. Fertilizer action ("fertilizer" from Compost Barrel) -> boosts crop growth by +50%!
            if (string.Equals(heldId, CompostBarrelInteractable.FertilizerItemId, StringComparison.OrdinalIgnoreCase))
            {
                if (_plantedCrop == null)
                {
                    ToastNotificationUI.Show("Gübre kullanmak için önce bu parsele tohum ekmelisin!", ToastType.Warning);
                    return;
                }

                if (IsMature)
                {
                    ToastNotificationUI.Show($"{_plantedCrop.DisplayName} zaten hasada hazır!", ToastType.Info);
                    return;
                }

                if (!GameTestMode.UnlimitedResources && (_inventory == null || !_inventory.RemoveItem(heldId, 1)))
                {
                    ToastNotificationUI.Show("Elinde Gübre kalmadı!", ToastType.Warning);
                    return;
                }

                if (_state == SoilPlotState.TilledDry)
                {
                    _state = SoilPlotState.TilledWet;
                    ApplySoilVisualState();
                }

                float totalDur = Mathf.Max(1f, TotalGrowthSeconds);
                AdvanceGrowth(totalDur * 0.5f);
                PlayerActionAnimationController.Play(PlayerActionKind.PlantSeeds);
                FarmAudioAndVfxFeedback.PlayHarvestFeedback(transform.position);

                string statusMsg = IsMature
                    ? $"Gübre uygulandı! {_plantedCrop.DisplayName} hemen hasada hazır oldu!"
                    : $"Gübre uygulandı! {_plantedCrop.DisplayName} büyümesi %50 hızlandı ({FormattedRemainingTime}).";
                ToastNotificationUI.Show(statusMsg, ToastType.Success);
                return;
            }

            // 4. Planting seed or harvested crop action (only on tilled soil: TilledDry or TilledWet)
            if (_plantedCrop == null)
            {
                CropDefinition seedCrop = _cropDatabase != null ? _cropDatabase.FindBySeedOrHarvestItemId(heldId) : null;
                if (seedCrop != null)
                {
                    int reqCropLvl = FarmStoryProgression.GetCropUnlockLevel(seedCrop.CropId, seedCrop.UnlockLevel);
                    if (!FarmStoryProgression.IsUnlocked(reqCropLvl))
                    {
                        ToastNotificationUI.Show(FarmStoryProgression.FormatLockedToast(seedCrop.DisplayName, reqCropLvl), ToastType.Warning);
                        return;
                    }

                    if (!GameTestMode.UnlimitedResources && (_inventory == null || !_inventory.RemoveItem(heldId, 1)))
                    {
                        ToastNotificationUI.Show("Envanterde yeterli tohum veya ekin yok!", ToastType.Warning);
                        return;
                    }

                    PlantCrop(seedCrop);
                    PlayerActionAnimationController.Play(PlayerActionKind.PlantSeeds);
                    StarterQuestManager.Instance?.NotifyCropPlanted(seedCrop.CropId);
                    FarmJournalAndAchievementsManager.Instance?.RecordCropPlanted(1);
                    if (IsWatered)
                    {
                        StarterQuestManager.Instance?.NotifyPlotWatered();
                    }

                    Sprite plantedIcon = heldItem != null && heldItem.Icon != null
                        ? heldItem.Icon
                        : (seedCrop.SeedItem != null ? seedCrop.SeedItem.Icon : null);

                    if (IsWatered)
                    {
                        ToastNotificationUI.Show(
                            $"{seedCrop.DisplayName} sulu toprağa ekildi! Büyüme başladı ({FormattedRemainingTime}).",
                            ToastType.Success,
                            plantedIcon);
                    }
                    else
                    {
                        ToastNotificationUI.Show(
                            $"{seedCrop.DisplayName} ekildi! Büyümesi için Sulama Matarası ile sula.",
                            ToastType.Info,
                            plantedIcon);
                    }
                    return;
                }

                if (_state == SoilPlotState.TilledDry)
                {
                    ToastNotificationUI.Show("Toprak çapalı! Eline Tohum alıp ek, sonra Matara ile sula.", ToastType.Info);
                }
                else
                {
                    ToastNotificationUI.Show("Toprak sulu ve hazır! Ekmek için Hotbar'dan bir Tohum seç.", ToastType.Info);
                }
                return;
            }

            // 5. Planted crop clicked without watering can
            if (!IsWatered)
            {
                ToastNotificationUI.Show($"{_plantedCrop.DisplayName} kuru! Büyümesi için Sulama Matarası ile sulamalısın.", ToastType.Warning);
            }
            else
            {
                ToastNotificationUI.Show($"{_plantedCrop.DisplayName} büyüyor ({FormattedRemainingTime} kaldı).", ToastType.Info);
            }
        }

        /// <summary>
        /// Automatically waters a tilled dry soil plot during Rainy weather (Phase 7) without consuming watering can charges.
        /// Returns true if the plot transitioned from dry to watered.
        /// </summary>
        public bool WaterFromRain()
        {
            if (_state != SoilPlotState.TilledDry) return false;

            _state = SoilPlotState.TilledWet;
            ApplySoilVisualState();
            if (_plantedCrop != null)
            {
                StarterQuestManager.Instance?.NotifyPlotWatered();
            }
            return true;
        }

        public void PlantCrop(CropDefinition crop)
        {
            if (crop == null) return;

            _plantedCrop = crop;
            _elapsedGrowthSeconds = 0f;
            _growthDay = 0;
            _wateredHoursAccumulated = 0;

            ClearCropVisual();

            if (crop.VisualPrefab != null)
            {
                Transform parent = _cropAnchor != null ? _cropAnchor : transform;
                GameObject instance = Instantiate(crop.VisualPrefab, parent);
                instance.name = crop.DisplayName;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;

                _activeCropVisualizer = instance.GetComponent<CropVisualizer>();
                UpdateCropStageVisual();
            }
        }

        private int ApplyAdjacentAoEAction(int maxExtraPlots, System.Func<FarmSoilPlot, bool> predicate, System.Action<FarmSoilPlot> action)
        {
            if (maxExtraPlots <= 0 || predicate == null || action == null) return 0;
            FarmSoilPlot[] all = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            const float maxDistSq = 2.45f * 2.45f;

            var candidates = new System.Collections.Generic.List<(FarmSoilPlot plot, float dSq)>(8);
            Vector3 origin = transform.position;
            for (int i = 0; i < all.Length; i++)
            {
                FarmSoilPlot p = all[i];
                if (p == null || p == this || !predicate(p)) continue;
                Vector3 diff = p.transform.position - origin;
                diff.y = 0f;
                float dSq = diff.sqrMagnitude;
                if (dSq <= maxDistSq) candidates.Add((p, dSq));
            }

            if (candidates.Count == 0) return 0;
            candidates.Sort((a, b) => a.dSq.CompareTo(b.dSq));

            int applied = 0;
            for (int i = 0; i < candidates.Count && applied < maxExtraPlots; i++)
            {
                action(candidates[i].plot);
                applied++;
            }
            return applied;
        }

        private void HarvestCrop(bool suppressToolWear = false)
        {
            if (_plantedCrop == null) return;

            CropDefinition harvested = _plantedCrop;
            int cropYield = UnityEngine.Random.Range(harvested.MinYield, harvested.MaxYield + 1);
            if (harvested.RequiresSickle && UnityEngine.Random.value < ToolUpgradeManager.GetScytheBonusYieldChance())
            {
                cropYield += 1;
            }
            int seedYield = UnityEngine.Random.Range(harvested.MinSeedReturn, harvested.MaxSeedReturn + 1);

            int addedCrops = cropYield;
            int addedSeeds = seedYield;

            if (_inventory != null)
            {
                if (harvested.HarvestItem != null)
                {
                    int unaddedCrops = _inventory.TryAddItem(harvested.HarvestItem, cropYield);
                    if (unaddedCrops == cropYield)
                    {
                        ToastNotificationUI.Show("Çanta dolu! Önce yer açmalısın.", ToastType.Warning);
                        return;
                    }
                    addedCrops = cropYield - unaddedCrops;
                }

                // Separate-seed sustainable loop: return seed(s) alongside the harvested crop
                if (harvested.SeedItem != null && harvested.SeedItem != harvested.HarvestItem)
                {
                    int unaddedSeeds = _inventory.TryAddItem(harvested.SeedItem, seedYield);
                    addedSeeds = seedYield - unaddedSeeds;
                }
                else
                {
                    addedSeeds = 0;
                }
            }

            int xpEarned = harvested.HarvestXP;
            if (xpEarned > 0)
            {
                FarmProgressionManager.EnsureInstance()?.AddXP(xpEarned);
            }
            FarmAudioAndVfxFeedback.PlayHarvestFeedback(transform.position);
            StarterQuestManager.Instance?.NotifyCropHarvested(harvested.CropId);
            FarmJournalAndAchievementsManager.Instance?.RecordCropHarvested(Mathf.Max(1, addedCrops));

            string cropName = harvested.HarvestItem != null ? harvested.HarvestItem.DisplayName : harvested.DisplayName;
            string seedPart = addedSeeds > 0 && harvested.SeedItem != null
                ? $" + {addedSeeds} {harvested.SeedItem.DisplayName}"
                : string.Empty;
            string xpPart = xpEarned > 0 ? $" (+{xpEarned} XP)" : string.Empty;

            ToastNotificationUI.Show(
                $"+{addedCrops} {cropName}{seedPart}{xpPart}",
                ToastType.Success,
                harvested.HarvestItem != null ? harvested.HarvestItem.Icon : null);

            // Hay Day bonus drop: periodically drop a Silo/Barn upgrade material (Çivi, Vida, Kalas, Cıvata, Bant)
            ItemDatabase itemDb = _hotbar != null ? _hotbar.ItemDatabase : Resources.Load<ItemDatabase>("ItemDatabase");
            ItemDefinition bonusMat = FarmStorageManager.EnsureInstance()?.RollHarvestBonusMaterial(_inventory, itemDb);
            if (bonusMat != null)
            {
                ToastNotificationUI.Show($"Bonus Yükseltme Malzemesi: +1 {bonusMat.DisplayName}!", ToastType.Info, bonusMat.Icon);
            }

            if (harvested.RequiresSickle && !suppressToolWear)
            {
                WearHeldTool();
            }

            ClearCropVisual();
            _plantedCrop = null;
            _elapsedGrowthSeconds = 0f;
            _growthDay = 0;

            if (_state == SoilPlotState.TilledWet)
            {
                _state = SoilPlotState.TilledDry;
            }
            ApplySoilVisualState();
        }

        private void HandleFarmTick(float deltaSeconds)
        {
            AdvanceGrowth(deltaSeconds);
        }

        /// <summary>
        /// Advances real-time crop growth by deltaSeconds ONLY while the soil is watered (TilledWet).
        /// </summary>
        public void AdvanceGrowth(float deltaSeconds)
        {
            if (_plantedCrop == null || IsMature || !IsWatered || deltaSeconds <= 0f) return;

            _elapsedGrowthSeconds = Mathf.Min(TotalGrowthSeconds, _elapsedGrowthSeconds + deltaSeconds);
            _growthDay = Mathf.FloorToInt(GrowthProgress01 * _plantedCrop.GrowthDays);
            UpdateCropStageVisual();
        }

        public void SetSoilState(SoilPlotState newState)
        {
            _state = newState;
            ApplySoilVisualState();
        }

        /// <summary>
        /// Restores a soil plot's exact saved state (Untilled/TilledDry/TilledWet, planted crop & elapsed seconds).
        /// </summary>
        public void RestoreSavedState(SoilPlotState savedState, string plantedCropId, float elapsedGrowthSeconds)
        {
            _state = savedState;
            ClearCropVisual();
            _plantedCrop = null;
            _elapsedGrowthSeconds = 0f;
            _growthDay = 0;

            if (!string.IsNullOrEmpty(plantedCropId) && _cropDatabase != null)
            {
                CropDefinition crop = _cropDatabase.FindByCropId(plantedCropId);
                if (crop != null)
                {
                    PlantCrop(crop);
                    _elapsedGrowthSeconds = Mathf.Clamp(elapsedGrowthSeconds, 0f, TotalGrowthSeconds);
                    _growthDay = Mathf.FloorToInt(GrowthProgress01 * crop.GrowthDays);
                    UpdateCropStageVisual();
                }
            }

            ApplySoilVisualState();
        }

        private void UpdateCropStageVisual()
        {
            if (_activeCropVisualizer == null || _plantedCrop == null) return;

            int maxVisStage = Mathf.Max(1, _activeCropVisualizer.MaxStage);
            float progress = GrowthProgress01;
            int visualStage = Mathf.Clamp(1 + Mathf.FloorToInt(progress * (maxVisStage - 1)), 1, maxVisStage);
            if (IsMature) visualStage = maxVisStage;

            _activeCropVisualizer.SetStage(visualStage);
        }

        private void ApplySoilVisualState()
        {
            if (_organicSurfaceRenderer != null)
            {
                if (_untilledModel != null) _untilledModel.SetActive(false);
                if (_tilledDryModel != null) _tilledDryModel.SetActive(false);
                if (_tilledWetModel != null) _tilledWetModel.SetActive(false);

                Material targetMat = GetOrganicMaterialForState(_state);
                if (targetMat != null)
                {
                    _organicSurfaceRenderer.sharedMaterial = targetMat;
                }
                return;
            }

            if (_untilledModel != null) _untilledModel.SetActive(_state == SoilPlotState.Untilled);
            if (_tilledDryModel != null) _tilledDryModel.SetActive(_state == SoilPlotState.TilledDry);
            if (_tilledWetModel != null) _tilledWetModel.SetActive(_state == SoilPlotState.TilledWet);
        }

        private void EnsureOrganicTerrainSurface()
        {
            if (_organicSurfaceRenderer != null) return;

            Shader organicShader = Shader.Find("FarmASU/OrganicSoilBlend");
            if (organicShader == null) return;

            // Build cached shared organic blend materials from existing SoilPack textures
            if (s_organicUntilledMat == null)
                s_organicUntilledMat = BuildOrganicMatFromModel(organicShader, _untilledModel, new Color(0.95f, 0.90f, 0.84f), 0.10f);
            if (s_organicTilledDryMat == null)
                s_organicTilledDryMat = BuildOrganicMatFromModel(organicShader, _tilledDryModel, new Color(0.88f, 0.78f, 0.68f), 0.16f);
            if (s_organicTilledWetMat == null)
                s_organicTilledWetMat = BuildOrganicMatFromModel(organicShader, _tilledWetModel, new Color(0.55f, 0.44f, 0.36f), 0.55f);

            // Reset transform tilt to world-up so our terrain-conforming vertex grid maps cleanly to world XZ
            Vector3 worldPos = transform.position;
            transform.rotation = Quaternion.identity;
            transform.position = SoilPlotPlacer.SampleGroundHeight(worldPos);

            GameObject surfGo = new GameObject("OrganicSoilSurface");
            surfGo.transform.SetParent(transform, false);
            surfGo.transform.localPosition = Vector3.zero;
            surfGo.transform.localRotation = Quaternion.identity;

            _organicSurfaceFilter = surfGo.AddComponent<MeshFilter>();
            _organicSurfaceRenderer = surfGo.AddComponent<MeshRenderer>();
            _organicSurfaceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _organicSurfaceRenderer.receiveShadows = true;
            _organicSurfaceFilter.sharedMesh = BuildTerrainConformingPatchMesh(transform.position, PlotGridStep, 8);

            if (_cropAnchor != null)
            {
                _cropAnchor.localPosition = new Vector3(0f, 0.02f, 0f);
            }
        }

        private static Material BuildOrganicMatFromModel(Shader shader, GameObject modelRoot, Color tint, float smoothness)
        {
            Material mat = new Material(shader);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_WorldScale", 0.42f);
            mat.SetFloat("_EdgeSoftness", 0.14f);
            mat.SetFloat("_NoiseAmp", 0.085f);

            if (modelRoot != null)
            {
                Renderer r = modelRoot.GetComponentInChildren<Renderer>(true);
                if (r != null && r.sharedMaterial != null)
                {
                    Material src = r.sharedMaterial;
                    Texture diff = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);
                    Texture bump = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
                    if (diff != null) mat.SetTexture("_BaseMap", diff);
                    if (bump != null) mat.SetTexture("_BumpMap", bump);
                }
            }

            return mat;
        }

        private static Material GetOrganicMaterialForState(SoilPlotState state)
        {
            switch (state)
            {
                case SoilPlotState.TilledDry: return s_organicTilledDryMat;
                case SoilPlotState.TilledWet: return s_organicTilledWetMat;
                default: return s_organicUntilledMat;
            }
        }

        private static Mesh BuildTerrainConformingPatchMesh(Vector3 originWS, float size, int subdivisions)
        {
            int vertPerSide = subdivisions + 1;
            Vector3[] verts = new Vector3[vertPerSide * vertPerSide];
            Vector3[] norms = new Vector3[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[subdivisions * subdivisions * 6];

            float half = size * 0.5f;
            for (int iz = 0; iz < vertPerSide; iz++)
            {
                float vz = (float)iz / subdivisions;
                float localZ = Mathf.Lerp(-half, half, vz);
                for (int ix = 0; ix < vertPerSide; ix++)
                {
                    float vx = (float)ix / subdivisions;
                    float localX = Mathf.Lerp(-half, half, vx);

                    Vector3 samplePos = new Vector3(originWS.x + localX, originWS.y, originWS.z + localZ);
                    SoilPlotPlacer.SampleGroundPointAndNormal(samplePos, out Vector3 gp, out Vector3 gn);

                    int idx = iz * vertPerSide + ix;
                    verts[idx] = new Vector3(localX, (gp.y - originWS.y) + 0.022f, localZ);
                    norms[idx] = gn;
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int t = 0;
            for (int iz = 0; iz < subdivisions; iz++)
            {
                for (int ix = 0; ix < subdivisions; ix++)
                {
                    int bl = iz * vertPerSide + ix;
                    int br = bl + 1;
                    int tl = bl + vertPerSide;
                    int tr = tl + 1;

                    tris[t++] = bl; tris[t++] = tl; tris[t++] = tr;
                    tris[t++] = bl; tris[t++] = tr; tris[t++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "OrganicSoilPatch" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private void RefreshSelfAndNeighbors()
        {
            UpdateNeighborMask();
            RefreshNearbyNeighborsOnly();
        }

        private void RefreshNearbyNeighborsOnly()
        {
            float maxDist = PlotGridStep * 1.35f;
            foreach (FarmSoilPlot other in ActivePlots)
            {
                if (other == null || other == this) continue;
                Vector2 d = new Vector2(other.transform.position.x - transform.position.x, other.transform.position.z - transform.position.z);
                if (d.magnitude <= maxDist)
                {
                    other.UpdateNeighborMask();
                }
            }
        }

        public void UpdateNeighborMask()
        {
            if (_organicSurfaceRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            float n = 0f, s = 0f, e = 0f, w = 0f;
            float tol = PlotGridStep * 0.42f;

            foreach (FarmSoilPlot other in ActivePlots)
            {
                if (other == null || other == this) continue;
                float dx = other.transform.position.x - transform.position.x;
                float dz = other.transform.position.z - transform.position.z;

                if (Mathf.Abs(dx) < tol && Mathf.Abs(dz - PlotGridStep) < tol) n = 1f;
                if (Mathf.Abs(dx) < tol && Mathf.Abs(dz + PlotGridStep) < tol) s = 1f;
                if (Mathf.Abs(dz) < tol && Mathf.Abs(dx - PlotGridStep) < tol) e = 1f;
                if (Mathf.Abs(dz) < tol && Mathf.Abs(dx + PlotGridStep) < tol) w = 1f;
            }

            _organicSurfaceRenderer.GetPropertyBlock(_mpb);
            _mpb.SetVector(NeighborsPropId, new Vector4(n, s, e, w));
            _organicSurfaceRenderer.SetPropertyBlock(_mpb);
        }

        private void ClearCropVisual()
        {
            if (_activeCropVisualizer != null)
            {
                Destroy(_activeCropVisualizer.gameObject);
                _activeCropVisualizer = null;
            }
        }

        private string BuildContextualPrompt()
        {
            ResolvePlayerReferences();
            ItemDefinition held = GetCurrentlyHeldItem();
            string heldId = held != null ? held.Id : string.Empty;

            if (_state == SoilPlotState.Untilled)
            {
                return string.Equals(heldId, HoeItemId, StringComparison.OrdinalIgnoreCase)
                    ? "Toprağı Çapala"
                    : "Çapala (Çapa Gerekli)";
            }

            if (_plantedCrop != null && IsMature)
            {
                if (_plantedCrop.RequiresSickle && !string.Equals(heldId, SickleItemId, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{_plantedCrop.DisplayName} Hazır (Orak Gerekli)";
                }
                return $"Hasat Et: {_plantedCrop.DisplayName}";
            }

            if (string.Equals(heldId, WateringCanItemId, StringComparison.OrdinalIgnoreCase) && _state == SoilPlotState.TilledDry)
            {
                string waterInfo = _wateringCan != null ? $" ({_wateringCan.CurrentWater}/{_wateringCan.MaxWater})" : "";
                return $"Toprağı Sula{waterInfo}";
            }

            if (_plantedCrop == null)
            {
                CropDefinition seedCrop = _cropDatabase != null ? _cropDatabase.FindBySeedOrHarvestItemId(heldId) : null;
                if (seedCrop != null)
                {
                    return $"{seedCrop.DisplayName} Ek";
                }

                return _state == SoilPlotState.TilledDry
                    ? "Tohum Ek veya Sula"
                    : "Tohum Ek (Sulanmış)";
            }

            return IsWatered
                ? $"{_plantedCrop.DisplayName} ({FormattedRemainingTime})"
                : $"{_plantedCrop.DisplayName} (Sulama Gerekli)";
        }

        public string GetSoilStateTitle()
        {
            switch (_state)
            {
                case SoilPlotState.Untilled: return "Kuru Ham Toprak";
                case SoilPlotState.TilledDry: return "Çapalanmış Toprak";
                case SoilPlotState.TilledWet: return "Sulanmış Toprak";
                default: return "Toprak";
            }
        }

        private ItemDefinition GetCurrentlyHeldItem()
        {
            if (_hotbar == null) return null;
            var (slot, def) = _hotbar.GetSelectedItem();
            return slot.IsEmpty ? null : def;
        }

        private void ResolvePlayerReferences()
        {
            if (_hotbar == null) _hotbar = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryController>();
            if (_wateringCan == null) _wateringCan = FindAnyObjectByType<WateringCanState>();
            if (_playerController == null) _playerController = FindAnyObjectByType<PlayerController>();
        }

        private void WearHeldTool()
        {
            ResolvePlayerReferences();
            if (_hotbar == null || _inventory == null) return;

            ItemDefinition held = GetCurrentlyHeldItem();
            if (held == null || ToolDurability.MaxUses(held.Id) <= 0) return;

            if (_inventory.TryWearTool(_hotbar.SelectedSlotIndex, out string brokenId) && !string.IsNullOrEmpty(brokenId))
            {
                string name = held.DisplayName;
                ToastNotificationUI.Show($"{name} kırıldı!", ToastType.Warning);
            }
        }

        private void TriggerPlayerActionAnim()
        {
            if (_playerController != null)
            {
                _playerController.PlayPickUpAnimation();
            }
        }
    }
}
