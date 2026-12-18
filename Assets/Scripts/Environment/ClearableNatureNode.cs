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
        public int RewardQuantity => _kind == NatureNodeKind.Tree ? 3 : 2;
        public int RewardXP => _kind == NatureNodeKind.Tree ? 6 : 7;

        public string InteractionPrompt
        {
            get
            {
                if (IsInsideLockedExpansion(out LandExpansionZoneDef lockedZone))
                {
                    string objName = _kind == NatureNodeKind.Tree ? "Ağaç" : "Kaya";
                    return $"{objName} — Kilitli Arazi ({lockedZone.DisplayName})";
                }

                if (IsHoldingRequiredTool(out _, out _))
                {
                    return _kind == NatureNodeKind.Tree
                        ? $"[Basılı Tut] Ağacı Kes (+{RewardQuantity} {RewardDisplayName} · +{RewardXP} XP)"
                        : $"[Basılı Tut] Kayayı Kır (+{RewardQuantity} {RewardDisplayName} · +{RewardXP} XP)";
                }

                return _kind == NatureNodeKind.Tree
                    ? $"Ağacı kesmek için {RequiredToolName} tut (Tüccar {RequiredToolShopPrice}$)"
                    : $"Kayayı kırmak için {RequiredToolName} tut (Tüccar {RequiredToolShopPrice}$)";
            }
        }

        public void Configure(string nodeId, NatureNodeKind kind)
        {
            _nodeId = nodeId ?? string.Empty;
            _kind = kind;
            _baseRotation = transform.localRotation;
            _hasBaseRotation = true;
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

            return DefaultHoldSeconds;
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

            // 2. Deposit reward (Kalas / Civata) into Barn (or Inventory fallback). TryDeposit returns unfitted remainder.
            int totalQty = RewardQuantity;
            int rem = totalQty;
            bool storedInBarn = false;
            FarmStorageManager storage = FarmStorageManager.Instance;
            if (storage != null)
            {
                rem = storage.TryDeposit(FarmStorageKind.Barn, RewardItemId, totalQty);
                if (rem < totalQty) storedInBarn = true;
            }

            if (rem > 0 && inventory != null)
            {
                ItemDatabase db = FarmASU.Farming.FruitTreeCatalog.ResolveItemDatabase();
                ItemDefinition rewardDef = db != null ? db.GetItem(RewardItemId) : null;
                if (rewardDef != null)
                {
                    rem = inventory.TryAddItem(rewardDef, rem);
                }
            }
            int storedCount = totalQty - rem;

            // 3. XP, VFX/SFX, persistence & destroy
            FarmProgressionManager.Instance?.AddXP(RewardXP);
            Vector3 fxPos = transform.position + Vector3.up * (_kind == NatureNodeKind.Tree ? 1.3f : 0.5f);
            FarmAudioAndVfxFeedback.PlayHarvestFeedback(fxPos);

            string verb = _kind == NatureNodeKind.Tree ? "Ağaç kesildi" : "Kaya kırıldı";
            string destLabel = storedInBarn ? "Ambar'a eklendi" : "Çanta'ya eklendi";
            string rewardMsg = storedCount > 0 ? $" (+{storedCount} {RewardDisplayName} {destLabel} · +{RewardXP} XP)" : $" (+{RewardXP} XP)";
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
