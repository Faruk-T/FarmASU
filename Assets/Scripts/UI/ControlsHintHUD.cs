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

        private InteractHoldRingView _interactHoldRing;
        private PlayerInteractionDetector _detectorForHoldRing;

        private bool _hasInteractableTarget;
        private bool _isBuildModeActive;

        public bool IsBuildModeActive => _isBuildModeActive;
        public RectTransform BuildPlankRect => _buildPlankButton != null ? _buildPlankButton.GetComponent<RectTransform>() : null;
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
                if (_interactPlankButton.GetComponent<InteractHoldUIButton>() == null)
                {
                    _interactPlankButton.gameObject.AddComponent<InteractHoldUIButton>();
                }

                _interactHoldRing = InteractHoldRingView.InstallOnPlank(
                    _interactPlankButton.transform,
                    _interactPlankText);
            }

            _detectorForHoldRing = _interactionDetector;
            if (_detectorForHoldRing != null)
            {
                _detectorForHoldRing.OnHoldProgressChanged -= HandleInteractHoldProgress;
                _detectorForHoldRing.OnHoldProgressChanged += HandleInteractHoldProgress;
            }

            if (_bagPlankButton != null)
            {
                _bagPlankButton.onClick.RemoveAllListeners();
                _bagPlankButton.onClick.AddListener(ToggleInventoryAction);
                ApplyIllustratedButtonSkin(_bagPlankButton, "UI/VillageRelations/Btn_Bag_Tab", out _);
            }

            if (_craftPlankButton != null)
            {
                _craftPlankButton.onClick.RemoveAllListeners();
                _craftPlankButton.onClick.AddListener(ToggleCraftingAction);
                ApplyIllustratedButtonSkin(_craftPlankButton, "UI/VillageRelations/Btn_Craft_C", out _);
            }

            if (_buildPlankButton != null)
            {
                _buildPlankButton.onClick.RemoveAllListeners();
                _buildPlankButton.onClick.AddListener(ToggleBuildModeAction);
                if (ApplyIllustratedButtonSkin(_buildPlankButton, "UI/VillageRelations/Btn_Build_B", out Image buildImg) && buildImg != null)
                {
                    _buildPlankBackground = buildImg;
                }
            }

            SettingsUI.OnSettingsApplied -= RefreshHints;
            SettingsUI.OnSettingsApplied += RefreshHints;

            RefreshHints();
            if (_interactPlankButton != null)
            {
                _interactPlankButton.gameObject.SetActive(false);
            }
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

            if (_detectorForHoldRing != null)
            {
                _detectorForHoldRing.OnHoldProgressChanged -= HandleInteractHoldProgress;
            }
        }

        private void HandleInteractHoldProgress(float progress01)
        {
            if (_interactHoldRing != null)
            {
                _interactHoldRing.SetProgress01(progress01);
            }
        }

        private void Update()
        {
            if (SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) return;
            if (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            bool buildOpen = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsOpen;
            bool anyModalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            bool invOpen = _inventoryScreen != null && _inventoryScreen.IsOpen;
            bool journalOpen = FarmJournalUI.Instance != null && FarmJournalUI.Instance.IsOpen;

            bool bagPressed = !buildOpen && (!anyModalOpen || invOpen) && (
                (SettingsUI.BagKey != Key.None && kb[SettingsUI.BagKey].wasPressedThisFrame) ||
                (SettingsUI.BagKey == Key.Tab && kb.iKey.wasPressedThisFrame));

            if (bagPressed)
            {
                ToggleInventoryAction();
            }
            else if (!buildOpen && (!anyModalOpen || journalOpen) && (kb.cKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame))
            {
                ToggleCraftingAction();
            }
            else if (SettingsUI.BuildKey != Key.None && kb[SettingsUI.BuildKey].wasPressedThisFrame)
            {
                bool otherModalOpen = anyModalOpen && !buildOpen;
                if (!otherModalOpen)
                {
                    ToggleBuildModeAction();
                }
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
            // [C] / bottom-left journal shortcut opens the active Farm Journal & Achievements modal
            // (replacing the legacy CraftingUI whose ingredients were superseded by Production Machines).
            FarmJournalUI journal = FarmJournalUI.Instance != null
                ? FarmJournalUI.Instance
                : FarmJournalUI.EnsureCreated();

            if (journal == null) return;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.ToggleModal(journal);
            }
            else
            {
                if (journal.IsOpen) journal.Close();
                else journal.Open();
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
                _interactPlankText.text = eKey;
            }

            if (_bagPlankText != null)
            {
                _bagPlankText.text = bagKey;
            }

            if (_craftPlankText != null)
            {
                _craftPlankText.text = "C";
            }

            if (_buildPlankText != null)
            {
                _buildPlankText.text = buildKey;
            }

            if (_buildPlankBackground != null)
            {
                _buildPlankBackground.color = _isBuildModeActive
                    ? new Color32(255, 224, 140, 255)
                    : Color.white;
            }
        }

        private static bool ApplyIllustratedButtonSkin(Button btn, string resourcePath, out Image appliedImage)
        {
            appliedImage = null;
            if (btn == null || string.IsNullOrEmpty(resourcePath)) return false;

            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    sprite = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }

            if (sprite == null) return false;

            // Hide legacy child icon / badge / corner art so the 1:1 illustrated sprite renders cleanly
            Transform t = btn.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                t.GetChild(i).gameObject.SetActive(false);
            }

            Image img = btn.GetComponent<Image>();
            if (img == null)
            {
                img = btn.gameObject.AddComponent<Image>();
            }

            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            btn.targetGraphic = img;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 248, 226, 255);
            cb.pressedColor = new Color32(215, 204, 184, 255);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (btn.GetComponent<Shadow>() == null)
            {
                Shadow sh = btn.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color32(10, 6, 2, 165);
                sh.effectDistance = new Vector2(0f, -3f);
            }

            appliedImage = img;
            return true;
        }
    }
}
