using FarmASU.Core;
using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// World interactable pickup for custom traditional agricultural tools (Sickle, Axe, Hoe, Pickaxe).
    /// Integrates directly with Valley of Legacy's existing IInteractable + PlayerInteractionDetector ([E]):
    /// 1) Player approaches -> prompt "Al: [Tool Name]" appears.
    /// 2) Pressing [E] triggers ToolManager.BeginWorldPickup(this) so the character physically reaches toward
    ///    the handle, closes all 5 fingers around it, attaches at the exact animation moment, adds the tool
    ///    to InventoryController, and transitions smoothly into the equipped holding pose.
    /// </summary>
    public class ToolPickup : MonoBehaviour, IInteractable
    {
        [Header("Tool Identity")]
        [SerializeField] private ToolDefinition _toolDefinition;
        [SerializeField] private ToolType _fallbackToolType = ToolType.Axe;
        [SerializeField] private bool _destroyAfterPickup = true;

        private ToolGripController _gripController;
        private bool _isBeingPickedUp;

        public ToolDefinition Definition => _toolDefinition;
        public ToolType FallbackToolType => _fallbackToolType;
        public bool DestroyAfterPickup => _destroyAfterPickup;

        public string InteractionPrompt
        {
            get
            {
                string label = _toolDefinition != null ? _toolDefinition.displayName : GetFallbackDisplayName(_fallbackToolType);
                return $"Al: {label}";
            }
        }

        public Vector3 WorldGripTargetPosition
        {
            get
            {
                if (_gripController == null) _gripController = GetComponent<ToolGripController>();
                return _gripController != null ? _gripController.GetClampedPrimaryGripWorldPos() : transform.position;
            }
        }

        public void Configure(ToolDefinition def, bool destroyAfterPickup = true)
        {
            _toolDefinition = def;
            if (def != null) _fallbackToolType = def.toolType;
            _destroyAfterPickup = destroyAfterPickup;

            _gripController = GetComponent<ToolGripController>();
            if (_gripController == null) _gripController = gameObject.AddComponent<ToolGripController>();
            if (def != null) _gripController.ConfigureFromDefinition(def);
        }

        public bool CanInteract(GameObject interactor)
        {
            return !_isBeingPickedUp && gameObject.activeInHierarchy;
        }

        public float GetInteractHoldDuration(GameObject interactor) => 0f;

        public void Interact(GameObject interactor)
        {
            if (_isBeingPickedUp) return;

            ToolManager manager = ToolManager.EnsureOnPlayer();
            if (manager == null) return;

            _isBeingPickedUp = true;
            manager.BeginWorldPickup(this);
        }

        public void CompletePickupRemoval()
        {
            if (_destroyAfterPickup)
            {
                Destroy(gameObject);
            }
            else
            {
                _isBeingPickedUp = false;
                gameObject.SetActive(false);
            }
        }

        public void CancelPickup()
        {
            _isBeingPickedUp = false;
        }

        private static string GetFallbackDisplayName(ToolType type)
        {
            switch (type)
            {
                case ToolType.Sickle: return "Geleneksel Orak";
                case ToolType.Axe: return "El Yapımı Balta";
                case ToolType.Hoe: return "Geleneksel Çapa";
                case ToolType.Pickaxe: return "Çift Uçlu Kazma";
                default: return "Tarım Aleti";
            }
        }
    }
}
