using System;
using FarmASU.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Farm 3-tab Settings Modal ("AYARLAR" — SES / GÖRÜNTÜ / KONTROLLER).
    /// Persists all audio, display, mouse sensitivity, and custom keybindings via PlayerPrefs,
    /// applying changes to Unity systems and broadcasting live updates to HUD hints.
    /// </summary>
    public class SettingsUI : MonoBehaviour, IModalUI
    {
        public static SettingsUI Instance { get; private set; }

        public enum SettingsTab
        {
            Audio = 0,
            Video = 1,
            Controls = 2
        }

        private enum RebindAction
        {
            None,
            Interact,
            Bag,
            Build,
            Pause
        }

        private struct ResolutionOption
        {
            public int Width;
            public int Height;
            public string Label => $"{Width} x {Height}";
        }

        private static readonly ResolutionOption[] PresetResolutions =
        {
            new ResolutionOption { Width = 1280, Height = 720 },
            new ResolutionOption { Width = 1600, Height = 900 },
            new ResolutionOption { Width = 1920, Height = 1080 },
            new ResolutionOption { Width = 2560, Height = 1440 },
            new ResolutionOption { Width = 3840, Height = 2160 }
        };

        private static readonly string[] ScreenModeLabels = { "Tam Ekran", "Pencereli", "Özel Tam Ekran" };
        private static readonly string[] QualityLabels = { "Düşük", "Orta", "Yüksek" };

        // PlayerPrefs Keys
        private const string PrefMusic = "FarmASU_MusicVol";
        private const string PrefSfx = "FarmASU_SfxVol";
        private const string PrefAmbient = "FarmASU_AmbientVol";
        private const string PrefMaster = "FarmASU_MasterVol";
        private const string PrefResIdx = "FarmASU_ResIndex";
        private const string PrefScreenMode = "FarmASU_ScreenMode";
        private const string PrefQuality = "FarmASU_Quality";
        private const string PrefVSync = "FarmASU_VSync";
        private const string PrefSensitivity = "FarmASU_MouseSens";
        private const string PrefKeyInteract = "FarmASU_Key_Interact";
        private const string PrefKeyBag = "FarmASU_Key_Bag";
        private const string PrefKeyBuild = "FarmASU_Key_Build";
        private const string PrefKeyPause = "FarmASU_Key_Pause";

        // Live Global Keybinds & Volumes
        public static Key InteractKey { get; private set; } = Key.E;
        public static Key BagKey { get; private set; } = Key.Tab;
        public static Key BuildKey { get; private set; } = Key.B;
        public static Key PauseKey { get; private set; } = Key.Escape;

        public static float MusicVolume { get; private set; } = 0.70f;
        public static float SfxVolume { get; private set; } = 0.50f;
        public static float AmbientVolume { get; private set; } = 0.30f;
        public static float MasterVolume { get; private set; } = 0.80f;
        public static int QualityProfileIndex { get; private set; } = 2;

        public static event Action OnSettingsApplied;

        [Header("Window Chrome")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _applyButton;
        [SerializeField] private Button _backButton;

        [Header("Tab Buttons & Sprites")]
        [SerializeField] private Sprite _activeTabSprite;
        [SerializeField] private Sprite _inactiveTabSprite;
        [SerializeField] private Button _audioTabButton;
        [SerializeField] private Image _audioTabImage;
        [SerializeField] private RectTransform _audioTabRect;
        [SerializeField] private Button _videoTabButton;
        [SerializeField] private Image _videoTabImage;
        [SerializeField] private RectTransform _videoTabRect;
        [SerializeField] private Button _controlsTabButton;
        [SerializeField] private Image _controlsTabImage;
        [SerializeField] private RectTransform _controlsTabRect;

        [Header("Tab Content Panels")]
        [SerializeField] private GameObject _audioPanel;
        [SerializeField] private GameObject _videoPanel;
        [SerializeField] private GameObject _controlsPanel;

        [Header("Tab 1 — SES (Audio)")]
        [SerializeField] private Slider _musicSlider;
        [SerializeField] private TextMeshProUGUI _musicPercentText;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private TextMeshProUGUI _sfxPercentText;
        [SerializeField] private Slider _ambientSlider;
        [SerializeField] private TextMeshProUGUI _ambientPercentText;
        [SerializeField] private Slider _masterSlider;
        [SerializeField] private TextMeshProUGUI _masterPercentText;

        [Header("Tab 2 — GÖRÜNTÜ (Video)")]
        [SerializeField] private Button _resolutionDropdownButton;
        [SerializeField] private TextMeshProUGUI _resolutionValueText;
        [SerializeField] private GameObject _resolutionPopupPanel;
        [SerializeField] private Button[] _resolutionOptionButtons;
        [SerializeField] private TextMeshProUGUI[] _resolutionOptionLabels;

        [SerializeField] private Button _screenModePrevButton;
        [SerializeField] private Button _screenModeNextButton;
        [SerializeField] private Button _screenModeCenterButton;
        [SerializeField] private TextMeshProUGUI _screenModeValueText;

        [SerializeField] private Button _qualityPrevButton;
        [SerializeField] private Button _qualityNextButton;
        [SerializeField] private Button _qualityCenterButton;
        [SerializeField] private TextMeshProUGUI _qualityValueText;

        [SerializeField] private Button _vsyncToggleButton;
        [SerializeField] private Image _vsyncCheckmarkImage;

        [Header("Tab 3 — KONTROLLER (Controls)")]
        [SerializeField] private Slider _sensitivitySlider;
        [SerializeField] private TextMeshProUGUI _sensitivityPercentText;
        [SerializeField] private Button _openKeybindingsButton;
        [SerializeField] private Button _rebindInteractButton;
        [SerializeField] private TextMeshProUGUI _rebindInteractText;
        [SerializeField] private Image _rebindInteractBg;
        [SerializeField] private Button _rebindBagButton;
        [SerializeField] private TextMeshProUGUI _rebindBagText;
        [SerializeField] private Image _rebindBagBg;
        [SerializeField] private Button _rebindBuildButton;
        [SerializeField] private TextMeshProUGUI _rebindBuildText;
        [SerializeField] private Image _rebindBuildBg;
        [SerializeField] private Button _rebindPauseButton;
        [SerializeField] private TextMeshProUGUI _rebindPauseText;
        [SerializeField] private Image _rebindPauseBg;

        // Draft State while editing inside modal
        private SettingsTab _currentTab = SettingsTab.Audio;
        private float _draftMusic = 0.70f;
        private float _draftSfx = 0.50f;
        private float _draftAmbient = 0.30f;
        private float _draftMaster = 0.80f;
        private int _draftResIndex = 2; // 1920x1080
        private int _draftScreenMode = 0; // Tam Ekran
        private int _draftQuality = 2; // Yüksek
        private bool _draftVSync = true;
        private float _draftSensitivity = 0.50f;
        private Key _draftKeyInteract = Key.E;
        private Key _draftKeyBag = Key.Tab;
        private Key _draftKeyBuild = Key.B;
        private Key _draftKeyPause = Key.Escape;

        private RebindAction _activeRebind = RebindAction.None;
        private int _rebindWaitFrame;
        private bool _isInitialized;

        public string WindowId => "Settings";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;
        public bool IsWaitingForRebind => _activeRebind != RebindAction.None;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            InitializeIfNeeded();
        }

        private void Start()
        {
            InitializeIfNeeded();
            LoadSavedIntoDraft();
            ApplySettingsToEngine(saveToDisk: false);

            KeybindingsModalUI.OnBindingsChanged -= SyncFromKeybindingsModal;
            KeybindingsModalUI.OnBindingsChanged += SyncFromKeybindingsModal;
        }

        private void OnDestroy()
        {
            KeybindingsModalUI.OnBindingsChanged -= SyncFromKeybindingsModal;

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsOpen || _activeRebind == RebindAction.None) return;
            if (Time.frameCount <= _rebindWaitFrame) return;

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                _activeRebind = RebindAction.None;
                RefreshControlsTabUI();
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            foreach (KeyControl keyCtrl in kb.allKeys)
            {
                if (keyCtrl != null && keyCtrl.wasPressedThisFrame)
                {
                    AssignReboundKey(_activeRebind, keyCtrl.keyCode);
                    _activeRebind = RebindAction.None;
                    RefreshControlsTabUI();
                    return;
                }
            }
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            LoadSavedIntoDraft();

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(CancelAndClose);
            }

            if (_backButton != null)
            {
                _backButton.onClick.RemoveAllListeners();
                _backButton.onClick.AddListener(CancelAndClose);
            }

            if (_applyButton != null)
            {
                _applyButton.onClick.RemoveAllListeners();
                _applyButton.onClick.AddListener(ApplyAndSaveClicked);
            }

            // Tabs
            if (_audioTabButton != null)
            {
                _audioTabButton.onClick.RemoveAllListeners();
                _audioTabButton.onClick.AddListener(() => SelectTab(SettingsTab.Audio));
            }
            if (_videoTabButton != null)
            {
                _videoTabButton.onClick.RemoveAllListeners();
                _videoTabButton.onClick.AddListener(() => SelectTab(SettingsTab.Video));
            }
            if (_controlsTabButton != null)
            {
                _controlsTabButton.onClick.RemoveAllListeners();
                _controlsTabButton.onClick.AddListener(() => SelectTab(SettingsTab.Controls));
            }

            // Audio Sliders
            WireSlider(_musicSlider, val => { _draftMusic = val; UpdatePercentLabel(_musicPercentText, val); });
            WireSlider(_sfxSlider, val => { _draftSfx = val; UpdatePercentLabel(_sfxPercentText, val); });
            WireSlider(_ambientSlider, val => { _draftAmbient = val; UpdatePercentLabel(_ambientPercentText, val); });
            WireSlider(_masterSlider, val =>
            {
                _draftMaster = val;
                UpdatePercentLabel(_masterPercentText, val);
                AudioListener.volume = val;
            });

            // Video Controls
            if (_resolutionDropdownButton != null)
            {
                _resolutionDropdownButton.onClick.RemoveAllListeners();
                _resolutionDropdownButton.onClick.AddListener(ToggleResolutionPopup);
            }

            if (_resolutionOptionButtons != null)
            {
                for (int i = 0; i < _resolutionOptionButtons.Length && i < PresetResolutions.Length; i++)
                {
                    int idx = i;
                    if (_resolutionOptionLabels != null && i < _resolutionOptionLabels.Length && _resolutionOptionLabels[i] != null)
                    {
                        _resolutionOptionLabels[i].text = PresetResolutions[i].Label;
                    }

                    if (_resolutionOptionButtons[i] != null)
                    {
                        _resolutionOptionButtons[i].onClick.RemoveAllListeners();
                        _resolutionOptionButtons[i].onClick.AddListener(() => SelectResolutionOption(idx));
                    }
                }
            }

            WireButton(_screenModePrevButton, () => CycleScreenMode(-1));
            WireButton(_screenModeNextButton, () => CycleScreenMode(1));
            WireButton(_screenModeCenterButton, () => CycleScreenMode(1));

            WireButton(_qualityPrevButton, () => CycleQuality(-1));
            WireButton(_qualityNextButton, () => CycleQuality(1));
            WireButton(_qualityCenterButton, () => CycleQuality(1));

            WireButton(_vsyncToggleButton, () =>
            {
                _draftVSync = !_draftVSync;
                RefreshVideoTabUI();
            });

            // Controls Tab
            WireSlider(_sensitivitySlider, val =>
            {
                _draftSensitivity = val;
                UpdatePercentLabel(_sensitivityPercentText, val);
            });

            WireButton(_rebindInteractButton, () => BeginRebind(RebindAction.Interact));
            WireButton(_rebindBagButton, () => BeginRebind(RebindAction.Bag));
            WireButton(_rebindBuildButton, () => BeginRebind(RebindAction.Build));
            WireButton(_rebindPauseButton, () => BeginRebind(RebindAction.Pause));
            WireButton(_openKeybindingsButton, OpenKeybindingsModal);
        }

        private void OpenKeybindingsModal()
        {
            KeybindingsModalUI modal = KeybindingsModalUI.Instance != null
                ? KeybindingsModalUI.Instance
                : FindAnyObjectByType<KeybindingsModalUI>(FindObjectsInactive.Include);

            if (modal == null)
            {
                ToastNotificationUI.Show("Tuş ayarları penceresi bulunamadı!", ToastType.Warning);
                return;
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(modal);
            }
            else
            {
                modal.Open();
            }
        }

        private void SyncFromKeybindingsModal()
        {
            _draftKeyInteract = KeybindingsModalUI.GetKeyBinding(KeybindingsModalUI.BindActionId.Interact, Key.E);
            _draftKeyBag = KeybindingsModalUI.GetKeyBinding(KeybindingsModalUI.BindActionId.Inventory, Key.Tab);
            _draftKeyBuild = KeybindingsModalUI.GetKeyBinding(KeybindingsModalUI.BindActionId.BuildMode, Key.B);
            _draftKeyPause = KeybindingsModalUI.GetKeyBinding(KeybindingsModalUI.BindActionId.Pause, Key.Escape);

            InteractKey = _draftKeyInteract;
            BagKey = _draftKeyBag;
            BuildKey = _draftKeyBuild;
            PauseKey = _draftKeyPause;

            RefreshControlsTabUI();
            OnSettingsApplied?.Invoke();
        }

        public void Open()
        {
            InitializeIfNeeded();
            _activeRebind = RebindAction.None;
            if (_resolutionPopupPanel != null) _resolutionPopupPanel.SetActive(false);

            LoadSavedIntoDraft();
            RefreshAllTabsUI();
            SelectTab(_currentTab);

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            transform.SetAsLastSibling();
        }

        public void Close()
        {
            _activeRebind = RebindAction.None;
            // Always restore committed master volume in case user moved slider and hit [Esc] without Apply
            AudioListener.volume = MasterVolume;
            if (_resolutionPopupPanel != null) _resolutionPopupPanel.SetActive(false);

            if (_windowRoot != null) _windowRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        public void SelectTab(SettingsTab tab)
        {
            _currentTab = tab;
            _activeRebind = RebindAction.None;
            if (_resolutionPopupPanel != null) _resolutionPopupPanel.SetActive(false);

            if (_audioPanel != null) _audioPanel.SetActive(tab == SettingsTab.Audio);
            if (_videoPanel != null) _videoPanel.SetActive(tab == SettingsTab.Video);
            if (_controlsPanel != null) _controlsPanel.SetActive(tab == SettingsTab.Controls);

            UpdateTabVisual(_audioTabImage, _audioTabRect, tab == SettingsTab.Audio);
            UpdateTabVisual(_videoTabImage, _videoTabRect, tab == SettingsTab.Video);
            UpdateTabVisual(_controlsTabImage, _controlsTabRect, tab == SettingsTab.Controls);

            RefreshAllTabsUI();
        }

        private void UpdateTabVisual(Image img, RectTransform rt, bool active)
        {
            if (img != null)
            {
                img.sprite = active ? _activeTabSprite : _inactiveTabSprite;
                img.color = Color.white;
            }

            if (rt != null)
            {
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, active ? 58f : 50f);
            }
        }

        private void ApplyAndSaveClicked()
        {
            ApplySettingsToEngine(saveToDisk: true);
            ToastNotificationUI.Show("Ayarlar Uygulandı", ToastType.Success);
        }

        public void CancelAndClose()
        {
            // Revert any unapplied draft changes back to saved values
            LoadSavedIntoDraft();
            AudioListener.volume = MasterVolume;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }
        }

        private void LoadSavedIntoDraft()
        {
            _draftMusic = PlayerPrefs.GetFloat(PrefMusic, 0.70f);
            _draftSfx = PlayerPrefs.GetFloat(PrefSfx, 0.50f);
            _draftAmbient = PlayerPrefs.GetFloat(PrefAmbient, 0.30f);
            _draftMaster = PlayerPrefs.GetFloat(PrefMaster, 0.80f);

            _draftResIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefResIdx, 2), 0, PresetResolutions.Length - 1);
            _draftScreenMode = Mathf.Clamp(PlayerPrefs.GetInt(PrefScreenMode, 0), 0, ScreenModeLabels.Length - 1);
            _draftQuality = Mathf.Clamp(PlayerPrefs.GetInt(PrefQuality, 2), 0, QualityLabels.Length - 1);
            _draftVSync = PlayerPrefs.GetInt(PrefVSync, 1) == 1;

            _draftSensitivity = PlayerPrefs.GetFloat(PrefSensitivity, 0.50f);
            _draftKeyInteract = ParseKey(PlayerPrefs.GetString(PrefKeyInteract, Key.E.ToString()), Key.E);
            _draftKeyBag = ParseKey(PlayerPrefs.GetString(PrefKeyBag, Key.Tab.ToString()), Key.Tab);
            _draftKeyBuild = ParseKey(PlayerPrefs.GetString(PrefKeyBuild, Key.B.ToString()), Key.B);
            _draftKeyPause = ParseKey(PlayerPrefs.GetString(PrefKeyPause, Key.Escape.ToString()), Key.Escape);

            MusicVolume = _draftMusic;
            SfxVolume = _draftSfx;
            AmbientVolume = _draftAmbient;
            MasterVolume = _draftMaster;
            QualityProfileIndex = _draftQuality;
            InteractKey = _draftKeyInteract;
            BagKey = _draftKeyBag;
            BuildKey = _draftKeyBuild;
            PauseKey = _draftKeyPause;
        }

        private void ApplySettingsToEngine(bool saveToDisk)
        {
            MusicVolume = _draftMusic;
            SfxVolume = _draftSfx;
            AmbientVolume = _draftAmbient;
            MasterVolume = _draftMaster;
            QualityProfileIndex = _draftQuality;
            AudioListener.volume = _draftMaster;

            // Quality & VSync
            int qCount = QualitySettings.names != null ? QualitySettings.names.Length : 0;
            if (qCount > 0)
            {
                int mappedQuality = Mathf.Clamp(Mathf.RoundToInt((_draftQuality / 2f) * (qCount - 1)), 0, qCount - 1);
                QualitySettings.SetQualityLevel(mappedQuality, applyExpensiveChanges: false);
            }
            QualitySettings.vSyncCount = _draftVSync ? 1 : 0;

            // Resolution & Fullscreen Mode (applied cleanly in Player builds; safe in Editor too)
            ResolutionOption res = PresetResolutions[Mathf.Clamp(_draftResIndex, 0, PresetResolutions.Length - 1)];
            FullScreenMode fsMode = _draftScreenMode == 0
                ? FullScreenMode.FullScreenWindow
                : (_draftScreenMode == 1 ? FullScreenMode.Windowed : FullScreenMode.ExclusiveFullScreen);

            if (!Application.isEditor)
            {
                Screen.SetResolution(res.Width, res.Height, fsMode);
            }

            // Mouse Sensitivity (50% = 1.0x multiplier)
            float sensMultiplier = Mathf.Lerp(0.25f, 1.75f, _draftSensitivity);
            PlayerCameraTarget camTarget = FindAnyObjectByType<PlayerCameraTarget>();
            if (camTarget != null)
            {
                camTarget.SetSensitivityMultiplier(sensMultiplier);
            }

            // Keybindings (keep KeybindingsModalUI store in sync so editing unrelated keys never reverts these)
            InteractKey = _draftKeyInteract;
            BagKey = _draftKeyBag;
            BuildKey = _draftKeyBuild;
            PauseKey = _draftKeyPause;
            KeybindingsModalUI.SetKeyBinding(KeybindingsModalUI.BindActionId.Interact, _draftKeyInteract);
            KeybindingsModalUI.SetKeyBinding(KeybindingsModalUI.BindActionId.Inventory, _draftKeyBag);
            KeybindingsModalUI.SetKeyBinding(KeybindingsModalUI.BindActionId.BuildMode, _draftKeyBuild);
            KeybindingsModalUI.SetKeyBinding(KeybindingsModalUI.BindActionId.Pause, _draftKeyPause);

            if (saveToDisk)
            {
                PlayerPrefs.SetFloat(PrefMusic, _draftMusic);
                PlayerPrefs.SetFloat(PrefSfx, _draftSfx);
                PlayerPrefs.SetFloat(PrefAmbient, _draftAmbient);
                PlayerPrefs.SetFloat(PrefMaster, _draftMaster);
                PlayerPrefs.SetInt(PrefResIdx, _draftResIndex);
                PlayerPrefs.SetInt(PrefScreenMode, _draftScreenMode);
                PlayerPrefs.SetInt(PrefQuality, _draftQuality);
                PlayerPrefs.SetInt(PrefVSync, _draftVSync ? 1 : 0);
                PlayerPrefs.SetFloat(PrefSensitivity, _draftSensitivity);
                PlayerPrefs.SetString(PrefKeyInteract, _draftKeyInteract.ToString());
                PlayerPrefs.SetString(PrefKeyBag, _draftKeyBag.ToString());
                PlayerPrefs.SetString(PrefKeyBuild, _draftKeyBuild.ToString());
                PlayerPrefs.SetString(PrefKeyPause, _draftKeyPause.ToString());
                PlayerPrefs.Save();
            }

            OnSettingsApplied?.Invoke();
        }

        private void RefreshAllTabsUI()
        {
            // Audio
            SetSliderSilent(_musicSlider, _draftMusic, _musicPercentText);
            SetSliderSilent(_sfxSlider, _draftSfx, _sfxPercentText);
            SetSliderSilent(_ambientSlider, _draftAmbient, _ambientPercentText);
            SetSliderSilent(_masterSlider, _draftMaster, _masterPercentText);

            RefreshVideoTabUI();
            RefreshControlsTabUI();
        }

        private void RefreshVideoTabUI()
        {
            if (_resolutionValueText != null)
            {
                _resolutionValueText.text = PresetResolutions[Mathf.Clamp(_draftResIndex, 0, PresetResolutions.Length - 1)].Label;
            }

            if (_screenModeValueText != null)
            {
                _screenModeValueText.text = ScreenModeLabels[Mathf.Clamp(_draftScreenMode, 0, ScreenModeLabels.Length - 1)];
            }

            if (_qualityValueText != null)
            {
                _qualityValueText.text = QualityLabels[Mathf.Clamp(_draftQuality, 0, QualityLabels.Length - 1)];
            }

            if (_vsyncCheckmarkImage != null)
            {
                _vsyncCheckmarkImage.enabled = _draftVSync;
            }
        }

        private void RefreshControlsTabUI()
        {
            SetSliderSilent(_sensitivitySlider, _draftSensitivity, _sensitivityPercentText);

            UpdateKeycapBadge(_rebindInteractText, _rebindInteractBg, _draftKeyInteract, _activeRebind == RebindAction.Interact);
            UpdateKeycapBadge(_rebindBagText, _rebindBagBg, _draftKeyBag, _activeRebind == RebindAction.Bag);
            UpdateKeycapBadge(_rebindBuildText, _rebindBuildBg, _draftKeyBuild, _activeRebind == RebindAction.Build);
            UpdateKeycapBadge(_rebindPauseText, _rebindPauseBg, _draftKeyPause, _activeRebind == RebindAction.Pause);
        }

        private static void UpdateKeycapBadge(TextMeshProUGUI txt, Image bg, Key key, bool waiting)
        {
            if (txt != null)
            {
                txt.text = waiting ? "..." : FormatKeyDisplayName(key);
                txt.color = waiting ? UITheme.SlotSelectedGold : UITheme.TextOnDark;
            }

            if (bg != null)
            {
                bg.color = waiting ? new Color32(255, 224, 140, 255) : Color.white;
            }
        }

        private void ToggleResolutionPopup()
        {
            if (_resolutionPopupPanel != null)
            {
                _resolutionPopupPanel.SetActive(!_resolutionPopupPanel.activeSelf);
                if (_resolutionPopupPanel.activeSelf)
                {
                    _resolutionPopupPanel.transform.SetAsLastSibling();
                }
            }
        }

        private void SelectResolutionOption(int idx)
        {
            _draftResIndex = Mathf.Clamp(idx, 0, PresetResolutions.Length - 1);
            if (_resolutionPopupPanel != null) _resolutionPopupPanel.SetActive(false);
            RefreshVideoTabUI();
        }

        private void CycleScreenMode(int dir)
        {
            _draftScreenMode = (_draftScreenMode + dir + ScreenModeLabels.Length) % ScreenModeLabels.Length;
            RefreshVideoTabUI();
        }

        private void CycleQuality(int dir)
        {
            _draftQuality = (_draftQuality + dir + QualityLabels.Length) % QualityLabels.Length;
            RefreshVideoTabUI();
        }

        private void BeginRebind(RebindAction action)
        {
            _activeRebind = action;
            _rebindWaitFrame = Time.frameCount;
            RefreshControlsTabUI();
        }

        private void AssignReboundKey(RebindAction action, Key newKey)
        {
            switch (action)
            {
                case RebindAction.Interact: _draftKeyInteract = newKey; break;
                case RebindAction.Bag: _draftKeyBag = newKey; break;
                case RebindAction.Build: _draftKeyBuild = newKey; break;
                case RebindAction.Pause: _draftKeyPause = newKey; break;
            }
        }

        public static string FormatKeyDisplayName(Key key)
        {
            switch (key)
            {
                case Key.Escape: return "Esc";
                case Key.Tab: return "Tab";
                case Key.Space: return "Boşluk";
                case Key.LeftShift:
                case Key.RightShift: return "Shift";
                case Key.LeftCtrl:
                case Key.RightCtrl: return "Ctrl";
                default:
                    string raw = key.ToString();
                    if (raw.StartsWith("Digit") && raw.Length == 6) return raw.Substring(5);
                    return raw;
            }
        }

        private static Key ParseKey(string saved, Key fallback)
        {
            return Enum.TryParse(saved, true, out Key parsed) ? parsed : fallback;
        }

        private static void WireSlider(Slider slider, Action<float> callback)
        {
            if (slider == null) return;
            slider.onValueChanged.RemoveAllListeners();
            slider.onValueChanged.AddListener(v => callback?.Invoke(v));
        }

        private static void WireButton(Button btn, Action callback)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => callback?.Invoke());
        }

        private static void SetSliderSilent(Slider slider, float val, TextMeshProUGUI pctLabel)
        {
            if (slider != null)
            {
                slider.SetValueWithoutNotify(val);
            }
            UpdatePercentLabel(pctLabel, val);
        }

        private static void UpdatePercentLabel(TextMeshProUGUI label, float val01)
        {
            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(val01) * 100f)}%";
            }
        }
    }
}
