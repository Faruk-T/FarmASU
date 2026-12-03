using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Bottom-right 3-plank rustic wooden Controls Hint HUD:
    /// 1. [E] Etkileşim
    /// 2. [Tab] Çanta
    /// 3. [B] İnşa Et (with top brass corner brackets)
    /// Supports both keyboard hotkeys (E, Tab/I, B) and direct mouse clicking on each plank!
    /// </summary>
    public class ControlsHintHUD : MonoBehaviour
    {
        private const string GoldKeyHex = "#F2BE6B";

        [Header("External References")]
        [SerializeField] private HotbarController _hotbarController;
        [SerializeField] private PlayerInteractionDetector _interactionDetector;
        [SerializeField] private InventoryScreenUI _inventoryScreen;
        [SerializeField] private CraftingUI _craftingUI;

        [Header("Plank Buttons & Labels")]
        [SerializeField] private Button _interactPlankButton;
        [SerializeField] private TextMeshProUGUI _interactPlankText;

        [SerializeField] private Button _bagPlankButton;
        [SerializeField] private TextMeshProUGUI _bagPlankText;

        [SerializeField] private Button _craftPlankButton;
        [SerializeField] private TextMeshProUGUI _craftPlankText;

        [SerializeField] private Button _buildPlankButton;
        [SerializeField] private TextMeshProUGUI _buildPlankText;
        [SerializeField] private Image _buildPlankBackground;

        private bool _hasInteractableTarget;
        private bool _isBuildModeActive;

        public bool IsBuildModeActive => _isBuildModeActive;
        public event Action<bool> OnBuildModeToggled;

        private void Start()
        {
            if (_hotbarController == null)
            {
                _hotbarController = FindAnyObjectByType<HotbarController>();
            }

            if (_interactionDetector == null)
            {
                _interactionDetector = FindAnyObjectByType<PlayerInteractionDetector>();
            }

            if (_inventoryScreen == null)
            {
                _inventoryScreen = FindAnyObjectByType<InventoryScreenUI>(FindObjectsInactive.Include);
            }

            if (_craftingUI == null)
            {
                _craftingUI = FindAnyObjectByType<CraftingUI>(FindObjectsInactive.Include);
            }

            if (_hotbarController != null)
            {
                _hotbarController.OnSelectedSlotChanged += HandleSelectedSlotChanged;
            }

            if (_interactionDetector != null)
            {
                _interactionDetector.OnTargetChanged += HandleTargetChanged;
            }

            if (_interactPlankButton != null)
            {
                _interactPlankButton.onClick.RemoveAllListeners();
                _interactPlankButton.onClick.AddListener(TriggerInteractAction);
            }

            if (_bagPlankButton != null)
            {
                _bagPlankButton.onClick.RemoveAllListeners();
                _bagPlankButton.onClick.AddListener(ToggleInventoryAction);
            }

            if (_craftPlankButton != null)
            {
                _craftPlankButton.onClick.RemoveAllListeners();
                _craftPlankButton.onClick.AddListener(ToggleCraftingAction);
            }

            if (_buildPlankButton != null)
            {
                _buildPlankButton.onClick.RemoveAllListeners();
                _buildPlankButton.onClick.AddListener(ToggleBuildModeAction);
            }

            SettingsUI.OnSettingsApplied -= RefreshHints;
            SettingsUI.OnSettingsApplied += RefreshHints;

            RefreshHints();
        }

        private void OnDestroy()
        {
            SettingsUI.OnSettingsApplied -= RefreshHints;

            if (_hotbarController != null)
            {
                _hotbarController.OnSelectedSlotChanged -= HandleSelectedSlotChanged;
            }

            if (_interactionDetector != null)
            {
                _interactionDetector.OnTargetChanged -= HandleTargetChanged;
            }
        }

        private void Update()
        {
            if (SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            bool bagPressed = (SettingsUI.BagKey != Key.None && kb[SettingsUI.BagKey].wasPressedThisFrame) ||
                              (SettingsUI.BagKey == Key.Tab && kb.iKey.wasPressedThisFrame);

            if (bagPressed)
            {
                ToggleInventoryAction();
            }
            else if (kb.cKey.wasPressedThisFrame)
            {
                ToggleCraftingAction();
            }
            else if (SettingsUI.BuildKey != Key.None && kb[SettingsUI.BuildKey].wasPressedThisFrame)
            {
                bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
                if (!modalOpen)
                {
                    ToggleBuildModeAction();
                }
            }
        }

        public void TriggerInteractAction()
        {
            if (InteractionPromptUI.Instance != null)
            {
                InteractionPromptUI.Instance.TriggerPromptAction();
            }
            else if (_interactionDetector != null)
            {
                _interactionDetector.TriggerInteract();
            }
        }

        public void ToggleInventoryAction()
        {
            if (_inventoryScreen == null)
            {
                _inventoryScreen = FindAnyObjectByType<InventoryScreenUI>(FindObjectsInactive.Include);
            }

            if (_inventoryScreen == null) return;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ToggleModal(_inventoryScreen);
            }
            else
            {
                if (_inventoryScreen.IsOpen) _inventoryScreen.Close();
                else _inventoryScreen.Open();
            }
        }

        public void ToggleCraftingAction()
        {
            if (_craftingUI == null)
            {
                _craftingUI = FindAnyObjectByType<CraftingUI>(FindObjectsInactive.Include);
            }

            if (_craftingUI == null) return;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ToggleModal(_craftingUI);
            }
            else
            {
                if (_craftingUI.IsOpen) _craftingUI.Close();
                else _craftingUI.Open();
            }
        }

        public void ToggleBuildModeAction()
        {
            BuildMenuUI buildMenu = BuildMenuUI.Instance != null
                ? BuildMenuUI.Instance
                : FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);

            if (buildMenu != null)
            {
                buildMenu.Toggle();
                _isBuildModeActive = buildMenu.IsOpen;
            }
            else
            {
                _isBuildModeActive = !_isBuildModeActive;
                ToastNotificationUI.Show(
                    _isBuildModeActive ? "İnşa Modu Açıldı" : "İnşa Modu Kapatıldı",
                    ToastType.Info);
            }

            RefreshHints();
            OnBuildModeToggled?.Invoke(_isBuildModeActive);
        }

        private void HandleSelectedSlotChanged(int slotIndex, InventorySlot slot, ItemDefinition itemDef)
        {
            RefreshHints();
        }

        private void HandleTargetChanged(IInteractable target)
        {
            _hasInteractableTarget = target != null;
            RefreshHints();
        }

        private void RefreshHints()
        {
            string eKey = SettingsUI.FormatKeyDisplayName(SettingsUI.InteractKey);
            string bagKey = SettingsUI.FormatKeyDisplayName(SettingsUI.BagKey);
            string buildKey = SettingsUI.FormatKeyDisplayName(SettingsUI.BuildKey);

            if (_interactPlankText != null)
            {
                _interactPlankText.text = $"<color={GoldKeyHex}>[{eKey}]</color> Etkileşim";
            }

            if (_bagPlankText != null)
            {
                _bagPlankText.text = $"<color={GoldKeyHex}>[{bagKey}]</color> Çanta";
            }

            if (_craftPlankText != null)
            {
                _craftPlankText.text = $"<color={GoldKeyHex}>[C]</color> Üretim";
            }

            if (_buildPlankText != null)
            {
                _buildPlankText.text = _isBuildModeActive
                    ? $"<color={GoldKeyHex}>[{buildKey}]</color> İnşa: Açık"
                    : $"<color={GoldKeyHex}>[{buildKey}]</color> İnşa Et";
            }

            if (_buildPlankBackground != null)
            {
                _buildPlankBackground.color = _isBuildModeActive
                    ? new Color32(255, 232, 180, 255)
                    : Color.white;
            }
        }
    }
}
