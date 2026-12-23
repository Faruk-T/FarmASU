using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    public enum NatureNodeKind
    {
        Tree = 0,
        Boulder = 1
    }

    /// <summary>
    /// Makes wild valley trees & mossy boulders clearable by holding [E] or Left-Click
    /// while holding an Axe (for trees -> +1 Kalas & +5 XP) or Pickaxe (for boulders -> +1 Civata & +6 XP).
    /// Nodes inside a locked LandExpansionZone cannot be cleared until that square is purchased!
    /// </summary>
    public class ClearableNatureNode : MonoBehaviour, IHoldInteractable
    {
        public const string AxeItemId = "axe";
        public const string PickaxeItemId = "pickaxe";
        public const float DefaultHoldSeconds = 1.4f;

        [SerializeField] private string _nodeId = string.Empty;
        [SerializeField] private NatureNodeKind _kind = NatureNodeKind.Tree;
        [SerializeField] private int _rewardAmount = 1;

        private Quaternion _baseRotation;
        private bool _hasBaseRotation;
        private float _lastChopFxTime = -10f;

        public string NodeId => _nodeId;
        public NatureNodeKind Kind => _kind;
        public string RequiredToolId => _kind == NatureNodeKind.Tree ? AxeItemId : PickaxeItemId;
        public string RequiredToolName => _kind == NatureNodeKind.Tree ? "Balta" : "Kazma";
        public int RequiredToolShopPrice => _kind == NatureNodeKind.Tree ? 60 : 75;
        public string RewardItemId => _kind == NatureNodeKind.Tree ? FarmStorageManager.PlankItemId : FarmStorageManager.BoltItemId;
        public string RewardDisplayName => _kind == NatureNodeKind.Tree ? "Kalas" : "Cıvata";
        public int RewardAmount => Mathf.Clamp(_rewardAmount, 1, 3);
        public int RewardQuantity => RewardAmount;
        public int RewardXP => _kind == NatureNodeKind.Tree
            ? (RewardAmount == 3 ? 12 : (RewardAmount == 2 ? 8 : 5))
            : (RewardAmount == 3 ? 13 : (RewardAmount == 2 ? 9 : 6));
        public string SizeTierLabel => RewardAmount == 3 ? "Büyük" : (RewardAmount == 2 ? "Orta" : "Küçük");

        public string InteractionPrompt
        {
            get
            {
                if (IsInsideLockedExpansion(out LandExpansionZoneDef lockedZone))
                {
                    string objName = _kind == NatureNodeKind.Tree ? $"{SizeTierLabel} Ağaç" : $"{SizeTierLabel} Kaya";
                    return $"{objName} — Kilitli Arazi ({lockedZone.DisplayName})";
                }

                if (IsHoldingRequiredTool(out _, out _))
                {
                    return _kind == NatureNodeKind.Tree
                        ? $"[Basılı Tut] {SizeTierLabel} Ağacı Kes (+{RewardAmount} {RewardDisplayName} · +{RewardXP} XP)"
                        : $"[Basılı Tut] {SizeTierLabel} Kayayı Kır (+{RewardAmount} {RewardDisplayName} · +{RewardXP} XP)";
                }

                return _kind == NatureNodeKind.Tree
                    ? $"{SizeTierLabel} ağacı kesmek için {RequiredToolName} tut (Tüccar {RequiredToolShopPrice}$)"
                    : $"{SizeTierLabel} kayayı kırmak için {RequiredToolName} tut (Tüccar {RequiredToolShopPrice}$)";
            }
        }

        public void Configure(string nodeId, NatureNodeKind kind, int rewardAmountOverride = 0)
        {
            _nodeId = nodeId ?? string.Empty;
            _kind = kind;
            _rewardAmount = rewardAmountOverride > 0
                ? Mathf.Clamp(rewardAmountOverride, 1, 3)
                : ComputeRewardAmountFromBounds(kind);
            _baseRotation = transform.localRotation;
            _hasBaseRotation = true;
        }

        /// <summary>
        /// Maps a normalized [0..1] node size to 1 (small), 2 (medium), or 3 (large) drops.
        /// </summary>
        public static int ComputeRewardTierFromNormalizedSize(float size01)
        {
            float clamped = Mathf.Clamp01(size01);
            if (clamped >= 0.67f) return 3;
            if (clamped >= 0.33f) return 2;
            return 1;
        }

        private int ComputeRewardAmountFromBounds(NatureNodeKind kind)
        {
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                {
                    if (rends[i] != null) b.Encapsulate(rends[i].bounds);
                }

                if (kind == NatureNodeKind.Tree)
                {
                    float size01 = Mathf.InverseLerp(5.8f, 10.6f, b.size.y);
                    return ComputeRewardTierFromNormalizedSize(size01);
                }
                else
                {
                    float avgSpan = (b.size.x + b.size.z) * 0.35f + b.size.y * 0.30f;
                    float size01 = Mathf.InverseLerp(0.85f, 1.58f, avgSpan);
                    return ComputeRewardTierFromNormalizedSize(size01);
                }
            }

            return 1;
        }

        private void Awake()
        {
            if (!_hasBaseRotation)
            {
                _baseRotation = transform.localRotation;
                _hasBaseRotation = true;
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public bool IsInsideLockedExpansion(out LandExpansionZoneDef lockedZone)
        {
            return LandExpansionManager.IsPositionBlockedByLockedZone(transform.position, out lockedZone);
        }

        public bool IsHoldingRequiredTool(out InventoryController inventory, out int selectedSlotIndex)
        {
            inventory = FindAnyObjectByType<InventoryController>();
            selectedSlotIndex = -1;
            if (inventory == null) return false;

            HotbarController hotbar = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
            if (hotbar == null) return false;

            selectedSlotIndex = hotbar.SelectedSlotIndex;
            if (selectedSlotIndex < 0 || selectedSlotIndex >= inventory.SlotCount) return false;

            InventorySlot slot = inventory.GetSlot(selectedSlotIndex);
            return !slot.IsEmpty && string.Equals(slot.ItemId, RequiredToolId, System.StringComparison.OrdinalIgnoreCase);
        }

        public float GetHoldDurationSeconds(GameObject interactor)
        {
            if (IsInsideLockedExpansion(out _))
            {
                return 0f; // Instant tap shows locked zone toast
            }

            if (!IsHoldingRequiredTool(out _, out _))
            {
                return 0f; // Instant tap shows "need Axe/Pickaxe" toast
            }

            int energyCost = _kind == NatureNodeKind.Tree ? PlayerEnergyManager.CostChopTree : PlayerEnergyManager.CostMineRock;
            if (!PlayerEnergyManager.EnsureInstance().HasEnoughEnergy(energyCost))
            {
                return 0f; // Instant tap shows low-energy warning toast
            }

            // Larger trees/rocks take slightly longer to chop/mine while yielding up to 3x resources.
            // Upgraded Copper/Iron/Gold Axe & Pickaxe speed this up significantly!
            float baseDur = RewardAmount == 3 ? 1.80f : (RewardAmount == 2 ? 1.50f : 1.25f);
            return baseDur * ToolUpgradeManager.GetHoldDurationMultiplier(RequiredToolId);
        }

        public void OnHoldTick(GameObject interactor, float progress01)
        {
            if (!_hasBaseRotation)
            {
                _baseRotation = transform.localRotation;
                _hasBaseRotation = true;
            }

            // Rhythmic chop/pick wobble feedback
            float freq = _kind == NatureNodeKind.Tree ? 26f : 34f;
            float amp = (_kind == NatureNodeKind.Tree ? 4.8f : 3.2f) * (0.45f + progress01 * 0.65f);
            float wobbleX = Mathf.Sin(Time.time * freq) * amp;
            float wobbleZ = Mathf.Cos(Time.time * freq * 0.85f) * (amp * 0.7f);
            transform.localRotation = _baseRotation * Quaternion.Euler(wobbleX, 0f, wobbleZ);

            if (Time.time - _lastChopFxTime >= 0.42f)
            {
                _lastChopFxTime = Time.time;
                Vector3 fxPos = transform.position + Vector3.up * (_kind == NatureNodeKind.Tree ? 1.15f : 0.45f);
                FarmAudioAndVfxFeedback.PlayBuildFeedback(fxPos);
                PlayerActionAnimationController.Play(PlayerActionKind.ChopOrMine);
            }
        }

        public void OnHoldCancelled()
        {
            if (_hasBaseRotation)
            {
                transform.localRotation = _baseRotation;
            }
        }

        public void Interact(GameObject interactor)
        {
            if (IsInsideLockedExpansion(out LandExpansionZoneDef lockedZone))
            {
                ToastNotificationUI.Show(
                    $"Bu {(_kind == NatureNodeKind.Tree ? "ağaç" : "kaya")} kilitli arazide ({lockedZone.DisplayName})! Önce kırmızı sınır çizgisine yaklaşıp [E] ile araziyi satın al.",
                    ToastType.Warning);
                return;
            }

            if (!IsHoldingRequiredTool(out InventoryController inventory, out int slotIndex))
            {
                ToastNotificationUI.Show(
                    $"{(_kind == NatureNodeKind.Tree ? "Ağacı kesmek" : "Kayayı kırmak")} için eline {RequiredToolName} al! (Tüccar'dan {RequiredToolShopPrice}$'a alabilirsin)",
                    ToastType.Warning);
                return;
            }

            int energyCost = _kind == NatureNodeKind.Tree ? PlayerEnergyManager.CostChopTree : PlayerEnergyManager.CostMineRock;
            string actionName = _kind == NatureNodeKind.Tree ? "Ağaç kesmek" : "Kaya kırmak";
            if (!PlayerEnergyManager.EnsureInstance().TryConsumeEnergy(energyCost, actionName))
            {
                return;
            }

            ClearAndGrantReward(inventory, slotIndex);
        }

        public bool ClearAndGrantReward(InventoryController inventory, int equippedToolSlotIndex)
        {
            // 1. Consume 1 use of Axe/Pickaxe durability (Minecraft/Hay Day wear)
            if (inventory != null && equippedToolSlotIndex >= 0 && !GameTestMode.UnlimitedResources)
            {
                if (inventory.TryWearTool(equippedToolSlotIndex, out string brokenToolName) && !string.IsNullOrEmpty(brokenToolName))
                {
                    ToastNotificationUI.Show($"{brokenToolName} kırıldı! Tüccar'dan yenisini alabilirsin.", ToastType.Warning);
                }
            }

            // 2. Deposit size-scaled reward (1–3 Kalas / Cıvata) + Blacksmith tool upgrade bonus into Barn/Inventory.
            int bonusDrop = ToolUpgradeManager.RollBonusNatureDrop(RequiredToolId);
            int desiredCount = RewardAmount + bonusDrop;
            int depositedBarn = 0;
            int addedInventory = 0;

            FarmStorageManager storage = FarmStorageManager.Instance;
            int remaining = desiredCount;
            if (storage != null)
            {
                remaining = storage.TryDeposit(FarmStorageKind.Barn, RewardItemId, desiredCount);
                depositedBarn = desiredCount - remaining;
            }

            if (remaining > 0 && inventory != null)
            {
                ItemDatabase db = FarmASU.Farming.FruitTreeCatalog.ResolveItemDatabase();
                ItemDefinition rewardDef = db != null ? db.GetItem(RewardItemId) : null;
                if (rewardDef != null)
                {
                    int unadded = inventory.TryAddItem(rewardDef, remaining);
                    addedInventory = remaining - unadded;
                }
            }

            int totalGranted = depositedBarn + addedInventory;

            // 3. XP, VFX/SFX, persistence & destroy
            FarmProgressionManager.Instance?.AddXP(RewardXP);
            Vector3 fxPos = transform.position + Vector3.up * (_kind == NatureNodeKind.Tree ? 1.3f : 0.5f);
            FarmAudioAndVfxFeedback.PlayHarvestFeedback(fxPos);

            string verb = _kind == NatureNodeKind.Tree ? $"{SizeTierLabel} ağaç kesildi" : $"{SizeTierLabel} kaya kırıldı";
            string destLabel = depositedBarn > 0 && addedInventory > 0
                ? "Ambar + Çanta'ya eklendi"
                : (depositedBarn > 0 ? "Ambar'a eklendi" : "Çanta'ya eklendi");
            string rewardMsg = totalGranted > 0
                ? $" (+{totalGranted} {RewardDisplayName} {destLabel} · +{RewardXP} XP)"
                : $" (+{RewardXP} XP)";
            ToastNotificationUI.Show($"{verb}!{rewardMsg}", ToastType.Success);

            LivingWorldNatureSpawner.Instance?.MarkNodeCleared(_nodeId);
            StarterQuestManager.Instance?.NotifyNatureCleared(_kind == NatureNodeKind.Tree);
            InteractiveGrassSystem.NotifyObstaclesChanged();

            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            return true;
        }
    }
}
