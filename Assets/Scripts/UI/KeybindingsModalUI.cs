using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Full 22-action Keybindings Modal ("KONTROLLERİ DEĞİŞTİR") opened from Settings -> KONTROLLER -> "Kontrolleri Ayarla".
    /// Supports keyboard keys and mouse buttons (Sol Tık, Sağ Tık, Orta Tık), persists via PlayerPrefs,
    /// and syncs live with SettingsUI, HotbarController, ControlsHintHUD, InteractionPromptUI, and UIManager.
    /// </summary>
    public class KeybindingsModalUI : MonoBehaviour, IModalUI
    {
        public static KeybindingsModalUI Instance { get; private set; }

        public enum BindActionId
        {
            MoveForward,
            MoveBack,
            MoveRight,
            MoveLeft,
            Interact,
            Jump,
            Sprint,
            Dodge,
            Inventory,
            Map,
            PrimaryAction,
            SecondaryAction,
            Hotbar1,
            Hotbar2,
            Hotbar3,
            Hotbar4,
            Hotbar5,
            Hotbar6,
            Hotbar7,
            Hotbar8,
            BuildMode,
            Pause
        }

        [Serializable]
        public class BindingRowRefs
        {
            public BindActionId ActionId;
            public string ActionLabel;
            public string DefaultBindingToken;
            public Button KeyButton;
            public TextMeshProUGUI KeyText;
            public Image KeyBackground;
        }

        private const string PrefPrefix = "FarmASU_Bind_";

        private static readonly Dictionary<BindActionId, string> DefaultTokens = new Dictionary<BindActionId, string>
        {
            { BindActionId.MoveForward, "W" },
            { BindActionId.MoveBack, "S" },
            { BindActionId.MoveRight, "D" },
            { BindActionId.MoveLeft, "A" },
            { BindActionId.Interact, "E" },
            { BindActionId.Jump, "Space" },
            { BindActionId.Sprint, "LeftShift" },
            { BindActionId.Dodge, "LeftCtrl" },
            { BindActionId.Inventory, "Tab" },
            { BindActionId.Map, "M" },
            { BindActionId.PrimaryAction, "Mouse0" },
            { BindActionId.SecondaryAction, "Mouse1" },
            { BindActionId.Hotbar1, "Digit1" },
            { BindActionId.Hotbar2, "Digit2" },
            { BindActionId.Hotbar3, "Digit3" },
            { BindActionId.Hotbar4, "Digit4" },
            { BindActionId.Hotbar5, "Digit5" },
            { BindActionId.Hotbar6, "Digit6" },
            { BindActionId.Hotbar7, "Digit7" },
            { BindActionId.Hotbar8, "Digit8" },
            { BindActionId.BuildMode, "B" },
            { BindActionId.Pause, "Escape" }
        };

        private static readonly Dictionary<BindActionId, string> LiveBindings = new Dictionary<BindActionId, string>();
        private static bool _bindingsLoaded;

        public static event Action OnBindingsChanged;

        [Header("Window Chrome")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _resetDefaultsButton;
        [SerializeField] private Button _backButton;

        [Header("22 Binding Rows")]
        [SerializeField] private BindingRowRefs[] _rows;

        private BindActionId? _waitingAction;
        private int _waitStartFrame;
        private bool _isInitialized;

        public string WindowId => "Keybindings";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;
        public bool IsWaitingForRebind => _waitingAction.HasValue;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            EnsureLoaded();
            InitializeIfNeeded();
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
            if (!IsOpen || !_waitingAction.HasValue) return;
            if (Time.frameCount <= _waitStartFrame) return;

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                // Do not capture Left Click when clicking a UI button (Cancel / Close / Back / Reset)
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null &&
                              UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                if (mouse.leftButton.wasPressedThisFrame && !overUi)
                {
                    CommitRebind("Mouse0");
                    return;
                }
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    CommitRebind("Mouse1");
                    return;
                }
                if (mouse.middleButton.wasPressedThisFrame)
                {
                    CommitRebind("Mouse2");
                    return;
                }
            }

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    _waitingAction = null;
                    RefreshAllRows();
                    return;
                }
                foreach (KeyControl kc in kb.allKeys)
                {
                    if (kc != null && kc.wasPressedThisFrame)
                    {
                        CommitRebind(kc.keyCode.ToString());
                        return;
                    }
                }
            }
        }

        public static string GetBindingToken(BindActionId action)
        {
            EnsureLoaded();
            if (LiveBindings.TryGetValue(action, out string tok) && !string.IsNullOrEmpty(tok))
            {
                return tok;
            }

            return DefaultTokens.TryGetValue(action, out string def) ? def : string.Empty;
        }

        public static Key GetKeyBinding(BindActionId action, Key fallback)
        {
            string tok = GetBindingToken(action);
            return Enum.TryParse(tok, true, out Key parsed) ? parsed : fallback;
        }

        public static void SetKeyBinding(BindActionId action, Key key, bool save = true)
        {
            EnsureLoaded();
            LiveBindings[action] = key.ToString();
            if (save)
            {
                PlayerPrefs.SetString(PrefPrefix + action, key.ToString());
                PlayerPrefs.Save();
            }
            OnBindingsChanged?.Invoke();
        }

        public static bool WasActionPressedThisFrame(BindActionId action)
        {
            string tok = GetBindingToken(action);
            if (tok == "Mouse0") return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (tok == "Mouse1") return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            if (tok == "Mouse2") return Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame;

            if (Enum.TryParse(tok, true, out Key key) && key != Key.None && Keyboard.current != null)
            {
                return Keyboard.current[key].wasPressedThisFrame;
            }

            return false;
        }

        public static string FormatTokenDisplay(string token)
        {
            switch (token)
            {
                case "Mouse0": return "Sol Tık";
                case "Mouse1": return "Sağ Tık";
                case "Mouse2": return "Orta Tık";
                case "Escape": return "Esc";
                case "Tab": return "Tab";
                case "Space": return "Space";
                case "LeftShift":
                case "RightShift": return "Shift";
                case "LeftCtrl":
                case "RightCtrl": return "Ctrl";
                default:
                    if (!string.IsNullOrEmpty(token) && token.StartsWith("Digit") && token.Length == 6)
                    {
                        return token.Substring(5);
                    }
                    return token;
            }
        }

        private static void EnsureLoaded()
        {
            if (_bindingsLoaded) return;
            _bindingsLoaded = true;

            foreach (KeyValuePair<BindActionId, string> kv in DefaultTokens)
            {
                string saved = PlayerPrefs.GetString(PrefPrefix + kv.Key, kv.Value);
                LiveBindings[kv.Key] = string.IsNullOrEmpty(saved) ? kv.Value : saved;
            }
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(CloseClicked);
            }

            if (_backButton != null)
            {
                _backButton.onClick.RemoveAllListeners();
                _backButton.onClick.AddListener(CloseClicked);
            }

            if (_resetDefaultsButton != null)
            {
                _resetDefaultsButton.onClick.RemoveAllListeners();
                _resetDefaultsButton.onClick.AddListener(ResetAllToDefaults);
            }

            if (_rows != null)
            {
                for (int i = 0; i < _rows.Length; i++)
                {
                    BindingRowRefs row = _rows[i];
                    if (row == null || row.KeyButton == null) continue;

                    BindActionId captured = row.ActionId;
                    row.KeyButton.onClick.RemoveAllListeners();
                    row.KeyButton.onClick.AddListener(() => ToggleListenForAction(captured));
                }
            }
        }

        public void Open()
        {
            EnsureLoaded();
            InitializeIfNeeded();
            _waitingAction = null;

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            transform.SetAsLastSibling();
            RefreshAllRows();
        }

        public void Close()
        {
            _waitingAction = null;

            if (_windowRoot != null) _windowRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        public void CloseClicked()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }
        }

        private void ToggleListenForAction(BindActionId action)
        {
            if (_waitingAction.HasValue && _waitingAction.Value == action)
            {
                _waitingAction = null;
            }
            else
            {
                _waitingAction = action;
                _waitStartFrame = Time.frameCount;
            }

            RefreshAllRows();
        }

        private void CommitRebind(string token)
        {
            if (!_waitingAction.HasValue) return;

            BindActionId action = _waitingAction.Value;
            _waitingAction = null;

            LiveBindings[action] = token;
            PlayerPrefs.SetString(PrefPrefix + action, token);
            PlayerPrefs.Save();

            SyncCoreSettingsKeys(action, token);
            RefreshAllRows();
            OnBindingsChanged?.Invoke();

            ToastNotificationUI.Show($"Tuş Güncellendi: {FormatTokenDisplay(token)}", ToastType.Info);
        }

        private void ResetAllToDefaults()
        {
            _waitingAction = null;

            foreach (KeyValuePair<BindActionId, string> kv in DefaultTokens)
            {
                LiveBindings[kv.Key] = kv.Value;
                PlayerPrefs.SetString(PrefPrefix + kv.Key, kv.Value);
                SyncCoreSettingsKeys(kv.Key, kv.Value);
            }
            PlayerPrefs.Save();

            RefreshAllRows();
            OnBindingsChanged?.Invoke();

            ToastNotificationUI.Show("Varsayılan tuşlar geri yüklendi", ToastType.Success);
        }

        private static void SyncCoreSettingsKeys(BindActionId action, string token)
        {
            if (!Enum.TryParse(token, true, out Key key)) return;

            if (action == BindActionId.Interact) PlayerPrefs.SetString("FarmASU_Key_Interact", key.ToString());
            else if (action == BindActionId.Inventory) PlayerPrefs.SetString("FarmASU_Key_Bag", key.ToString());
            else if (action == BindActionId.BuildMode) PlayerPrefs.SetString("FarmASU_Key_Build", key.ToString());
            else if (action == BindActionId.Pause) PlayerPrefs.SetString("FarmASU_Key_Pause", key.ToString());
        }

        private void RefreshAllRows()
        {
            if (_rows == null) return;

            for (int i = 0; i < _rows.Length; i++)
            {
                BindingRowRefs row = _rows[i];
                if (row == null) continue;

                bool waiting = _waitingAction.HasValue && _waitingAction.Value == row.ActionId;
                string tok = GetBindingToken(row.ActionId);

                if (row.KeyText != null)
                {
                    row.KeyText.text = waiting ? "..." : FormatTokenDisplay(tok);
                    row.KeyText.color = waiting ? UITheme.SlotSelectedGold : UITheme.TextOnDark;
                }

                if (row.KeyBackground != null)
                {
                    row.KeyBackground.color = waiting ? new Color32(255, 224, 140, 255) : Color.white;
                }
            }
        }
    }
}
