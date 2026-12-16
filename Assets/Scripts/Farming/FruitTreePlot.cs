using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    public enum FruitTreeStage
    {
        Sapling = 0,
        Growing = 1,
        FruitReady = 2,
        Withered = 3
    }

    /// <summary>
    /// Phase 8 Hay Day-style Orchard Fruit Tree (Apple Tree & Cherry Tree).
    /// - Grows in real time via FarmTickManager (scales with GameTestMode.GrowthSpeedMultiplier).
    /// - Press [E] when FruitReady to harvest 3x fruits directly into Silo (or Inventory fallback) + XP + bonus drop chance.
    /// - Produces up to 4 harvests per cycle before needing cozy pruning ([E] for a small Gold fee) to bloom again.
    /// - Fully persisted in SaveManager (with offline timestamp progression) and removable via [X] mode.
    /// </summary>
    public class FruitTreePlot : MonoBehaviour, IInteractable
    {
        [SerializeField] private string _treeStructureId = FruitTreeCatalog.AppleTreeId;
        [SerializeField] private FruitTreeStage _stage = FruitTreeStage.Sapling;
        [SerializeField] private float _elapsedSeconds = 0f;
        [SerializeField] private int _remainingHarvests = 4;

        private Transform _visualScaler;
        private Transform _canopyRoot;
        private GameObject _blossomClusterRoot;
        private GameObject _fruitClusterRoot;
        private Renderer[] _canopyRenderers;
        private Color[] _canopyOriginalColors;

        public string TreeStructureId => _treeStructureId;
        public FruitTreeSpec Spec => FruitTreeCatalog.GetSpec(_treeStructureId);
        public FruitTreeStage Stage => _stage;
        public float ElapsedSeconds => _elapsedSeconds;
        public int RemainingHarvests => _remainingHarvests;
        public float RemainingGrowthSeconds => _stage == FruitTreeStage.Sapling || _stage == FruitTreeStage.Growing
            ? Mathf.Max(0f, Spec.GrowthDurationSeconds - _elapsedSeconds)
            : 0f;
        public float GrowthProgress01 => _stage == FruitTreeStage.FruitReady
            ? 1f
            : Mathf.Clamp01(_elapsedSeconds / Mathf.Max(1f, Spec.GrowthDurationSeconds));

        public event Action<FruitTreePlot> OnTreeStateChanged;

        public string InteractionPrompt
        {
            get
            {
                FruitTreeSpec spec = Spec;
                switch (_stage)
                {
                    case FruitTreeStage.FruitReady:
                        return $"{spec.DisplayName} — {spec.HarvestYield}× {spec.FruitDisplayName} Topla";
                    case FruitTreeStage.Withered:
                        return $"{spec.DisplayName} — Budayıp Canlandır ({spec.PruneGoldCost}g)";
                    default:
                        string rem = FarmSoilPlot.FormatRemainingTime(RemainingGrowthSeconds);
                        int pct = Mathf.RoundToInt(GrowthProgress01 * 100f);
                        return $"{spec.DisplayName} — Büyüyor ({rem} · %{pct})";
                }
            }
        }

        public void Configure(string treeStructureId, bool resetState = true)
        {
            _treeStructureId = FruitTreeCatalog.IsFruitTreeId(treeStructureId)
                ? treeStructureId
                : FruitTreeCatalog.AppleTreeId;

            FruitTreeCatalog.EnsureFruitItemsRegistered();

            if (resetState)
            {
                _stage = FruitTreeStage.Sapling;
                _elapsedSeconds = 0f;
                _remainingHarvests = Spec.MaxHarvestsBeforePrune;
            }

            CacheVisualParts();
            RefreshVisuals();
        }

        public void RestoreSavedState(FruitTreeStage savedStage, float elapsedSeconds, int remainingHarvests, float offlineElapsedSeconds = 0f)
        {
            _stage = savedStage;
            _elapsedSeconds = Mathf.Max(0f, elapsedSeconds);
            _remainingHarvests = Mathf.Clamp(remainingHarvests, 0, Mathf.Max(1, Spec.MaxHarvestsBeforePrune));

            if (offlineElapsedSeconds > 0f && (_stage == FruitTreeStage.Sapling || _stage == FruitTreeStage.Growing))
            {
                AdvanceGrowth(offlineElapsedSeconds);
            }
            else
            {
                CacheVisualParts();
                RefreshVisuals();
            }
        }

        private void Awake()
        {
            CacheVisualParts();
        }

        private void OnEnable()
        {
            SubscribeTick();
            RefreshVisuals();
        }

        private void Start()
        {
            FruitTreeCatalog.EnsureFruitItemsRegistered();
            SubscribeTick();
            CacheVisualParts();
            RefreshVisuals();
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

        private void HandleFarmTick(float deltaSeconds)
        {
            AdvanceGrowth(deltaSeconds);
        }

        public void AdvanceGrowth(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;
            if (_stage != FruitTreeStage.Sapling && _stage != FruitTreeStage.Growing) return;

            // FarmTickManager already scales deltaSeconds by GameTestMode.GrowthSpeedMultiplier
            _elapsedSeconds += deltaSeconds;

            float duration = Mathf.Max(1f, Spec.GrowthDurationSeconds);
            FruitTreeStage prevStage = _stage;

            if (_elapsedSeconds >= duration)
            {
                _elapsedSeconds = duration;
                _stage = FruitTreeStage.FruitReady;
            }
            else if (_elapsedSeconds >= duration * 0.45f)
            {
                _stage = FruitTreeStage.Growing;
            }

            if (prevStage != _stage)
            {
                RefreshVisuals();
                OnTreeStateChanged?.Invoke(this);
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            if (_stage == FruitTreeStage.FruitReady)
            {
                TryHarvest();
                return;
            }

            if (_stage == FruitTreeStage.Withered)
            {
                TryPruneAndRevive();
                return;
            }

            string rem = FarmSoilPlot.FormatRemainingTime(RemainingGrowthSeconds);
            ToastNotificationUI.Show(
                $"{Spec.DisplayName} henüz olgunlaşmadı (Kalan: {rem}).",
                ToastType.Info);
        }

        public bool TryHarvest(InventoryController overrideInventory = null)
        {
            if (_stage != FruitTreeStage.FruitReady) return false;

            FruitTreeSpec spec = Spec;
            ItemDefinition fruitDef = FruitTreeCatalog.GetOrCreateFruitItem(spec.FruitItemId);
            int yieldCount = Mathf.Max(1, spec.HarvestYield);
            int remaining = yieldCount;

            // Primary Hay Day destination: Silo (since fruits are Crop items). TryDeposit returns unfitted remainder.
            FarmStorageManager storage = FarmStorageManager.Instance;
            if (storage != null)
            {
                remaining = storage.TryDeposit(FarmStorageKind.Silo, spec.FruitItemId, remaining);
            }

            // Overflow fallback into player backpack. TryAddItem returns unfitted remainder.
            InventoryController inv = overrideInventory != null
                ? overrideInventory
                : FindAnyObjectByType<InventoryController>();

            if (remaining > 0 && inv != null && fruitDef != null)
            {
                remaining = inv.TryAddItem(fruitDef, remaining);
            }

            int storedTotal = yieldCount - remaining;
            if (storedTotal <= 0)
            {
                ToastNotificationUI.Show(
                    "Silo ve çanta dolu! Meyveleri toplamak için önce yer aç.",
                    ToastType.Warning);
                return false;
            }

            // Award XP, journal stats, SFX/VFX, and bonus upgrade drop roll
            FarmProgressionManager.Instance?.AddXP(spec.HarvestXP);
            FarmJournalAndAchievementsManager.Instance?.RecordCropHarvested(storedTotal);
            FarmASU.Player.PlayerActionAnimationController.Play(FarmASU.Player.PlayerActionKind.PickFruit);
            FarmAudioAndVfxFeedback.PlayHarvestFeedback(transform.position + Vector3.up * 2.1f);
            if (storage != null)
            {
                storage.RollHarvestBonusMaterial(inv, FruitTreeCatalog.ResolveItemDatabase());
            }

            _remainingHarvests = Mathf.Max(0, _remainingHarvests - 1);
            if (_remainingHarvests <= 0)
            {
                _stage = FruitTreeStage.Withered;
                _elapsedSeconds = 0f;
                ToastNotificationUI.Show(
                    $"+{storedTotal}× {spec.FruitDisplayName} (+{spec.HarvestXP} XP) toplandı! Ağaç yoruldu — [E] ile budayıp canlandırabilirsin.",
                    ToastType.Success);
            }
            else
            {
                _stage = FruitTreeStage.Growing;
                _elapsedSeconds = spec.GrowthDurationSeconds * 0.45f; // Regrows fruit faster than initial sapling!
                ToastNotificationUI.Show(
                    $"+{storedTotal}× {spec.FruitDisplayName} toplandı! (+{spec.HarvestXP} XP · Kalan hasat: {_remainingHarvests})",
                    ToastType.Success);
            }

            RefreshVisuals();
            OnTreeStateChanged?.Invoke(this);
            return true;
        }

        public bool TryPruneAndRevive()
        {
            if (_stage != FruitTreeStage.Withered) return false;

            FruitTreeSpec spec = Spec;
            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
            {
                if (ClockAndGoldHUD.Instance.CurrentGold < spec.PruneGoldCost)
                {
                    ToastNotificationUI.Show(
                        $"Ağacı budamak için {spec.PruneGoldCost}g Altın gerekli!",
                        ToastType.Warning);
                    return false;
                }
                ClockAndGoldHUD.Instance.AddGold(-spec.PruneGoldCost);
            }

            _remainingHarvests = spec.MaxHarvestsBeforePrune;
            _stage = FruitTreeStage.Growing;
            _elapsedSeconds = spec.GrowthDurationSeconds * 0.45f;

            FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.4f);
            ToastNotificationUI.Show(
                $"{spec.DisplayName} budandı ve yeniden çiçek açtı! ({spec.MaxHarvestsBeforePrune} yeni hasat)",
                ToastType.Success);

            RefreshVisuals();
            OnTreeStateChanged?.Invoke(this);
            return true;
        }

        private void CacheVisualParts()
        {
            if (_visualScaler == null) _visualScaler = transform.Find("VisualScaler");
            if (_visualScaler != null)
            {
                if (_canopyRoot == null) _canopyRoot = _visualScaler.Find("CanopyRoot");
                if (_blossomClusterRoot == null)
                {
                    Transform bt = _visualScaler.Find("BlossomClusterRoot");
                    if (bt != null) _blossomClusterRoot = bt.gameObject;
                }
                if (_fruitClusterRoot == null)
                {
                    Transform ft = _visualScaler.Find("FruitClusterRoot");
                    if (ft != null) _fruitClusterRoot = ft.gameObject;
                }
            }

            if (_canopyRoot != null && (_canopyRenderers == null || _canopyRenderers.Length == 0))
            {
                _canopyRenderers = _canopyRoot.GetComponentsInChildren<Renderer>(true);
                _canopyOriginalColors = new Color[_canopyRenderers.Length];
                for (int i = 0; i < _canopyRenderers.Length; i++)
                {
                    Renderer r = _canopyRenderers[i];
                    Material mat = r != null ? r.sharedMaterial : null;
                    if (mat != null)
                    {
                        _canopyOriginalColors[i] = mat.HasProperty("_BaseColor")
                            ? mat.GetColor("_BaseColor")
                            : mat.color;
                    }
                    else
                    {
                        _canopyOriginalColors[i] = Spec.FoliageHealthyColor;
                    }
                }
            }
        }

        public void RefreshVisuals()
        {
            CacheVisualParts();
            FruitTreeSpec spec = Spec;
            bool isCherry = _treeStructureId == FruitTreeCatalog.CherryTreeId;

            if (_visualScaler != null)
            {
                float s = _stage == FruitTreeStage.Sapling ? 0.58f
                        : _stage == FruitTreeStage.Growing ? 0.86f
                        : _stage == FruitTreeStage.Withered ? 0.94f
                        : 1.0f;
                _visualScaler.localScale = Vector3.one * s;
            }

            if (_blossomClusterRoot != null)
            {
                // Keep cherry blossoms visible on the full-grown cherry tree (Growing + FruitReady) so the iconic sakura crown shines!
                bool showBlossoms = isCherry
                    ? (_stage == FruitTreeStage.Growing || _stage == FruitTreeStage.FruitReady)
                    : (_stage == FruitTreeStage.Growing);
                _blossomClusterRoot.SetActive(showBlossoms);
            }

            if (_fruitClusterRoot != null)
            {
                _fruitClusterRoot.SetActive(_stage == FruitTreeStage.FruitReady);
            }

            if (_canopyRenderers != null && _canopyRenderers.Length > 0)
            {
                Color32 witheredCol = new Color32(158, 118, 56, 255);
                for (int i = 0; i < _canopyRenderers.Length; i++)
                {
                    Renderer r = _canopyRenderers[i];
                    if (r == null) continue;
                    Material mat = Application.isPlaying ? r.material : r.sharedMaterial;
                    if (mat == null) continue;

                    Color healthyCol = (_canopyOriginalColors != null && i < _canopyOriginalColors.Length)
                        ? _canopyOriginalColors[i]
                        : (Color)spec.FoliageHealthyColor;
                    Color targetCol = _stage == FruitTreeStage.Withered
                        ? Color.Lerp(healthyCol, witheredCol, 0.72f)
                        : healthyCol;

                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", targetCol);
                    else mat.color = targetCol;
                }
            }
        }
    }
}
