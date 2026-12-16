using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Farm Pause Menu Modal ("DURAKLATILDI") implementing IModalUI.
    /// Registers itself with UIManager so [Esc] (or custom Pause key) and PauseButtonHUD open/close it.
    /// Integrates directly with SaveManager, TimeManager, SettingsUI, and ToastNotificationUI.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour, IModalUI
    {
        public static PauseMenuUI Instance { get; private set; }

        [Header("Window Chrome")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private Button _closeButton;

        [Header("Main Menu Buttons")]
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _saveButton;
        [SerializeField] private Button _loadButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _mainMenuButton;
        [SerializeField] private Button _quitGameButton;

        [Header("Return to Main Menu Confirmation")]
        [SerializeField] private GameObject _confirmDialogRoot;
        [SerializeField] private Button _confirmYesButton;
        [SerializeField] private Button _confirmCancelButton;

        [Header("Scene & Save Config")]
        [SerializeField] private int _defaultSaveSlot = 0;
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        private bool _isInitialized;

        public string WindowId => "PauseMenu";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;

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
            if (UIManager.Instance != null)
            {
                UIManager.Instance.RegisterPauseMenu(this);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            WireButton(_closeButton, ResumeGame);
            WireButton(_resumeButton, ResumeGame);
            WireButton(_saveButton, SaveGameClicked);
            WireButton(_loadButton, LoadGameClicked);
            WireButton(_settingsButton, OpenSettingsClicked);
            WireButton(_mainMenuButton, ShowReturnConfirm);
            EnsureQuitGameButton();
            WireButton(_quitGameButton, ShowQuitConfirm);
            WireButton(_confirmYesButton, ConfirmReturnToMainMenu);
            WireButton(_confirmCancelButton, HideReturnConfirm);

            if (_confirmDialogRoot != null)
            {
                _confirmDialogRoot.SetActive(false);
            }
        }

        public void Open()
        {
            InitializeIfNeeded();

            if (_confirmDialogRoot != null)
            {
                _confirmDialogRoot.SetActive(false);
            }

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            Time.timeScale = 0f;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.Pause();
            }
        }

        public void Close()
        {
            if (_confirmDialogRoot != null)
            {
                _confirmDialogRoot.SetActive(false);
            }

            if (_windowRoot != null) _windowRoot.SetActive(false);
            else gameObject.SetActive(false);

            Time.timeScale = 1f;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.Resume();
            }
        }

        public void ResumeGame()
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

        private void SaveGameClicked()
        {
            SaveManager sm = SaveManager.Instance != null ? SaveManager.Instance : FindAnyObjectByType<SaveManager>();
            if (sm == null)
            {
                GameObject smGo = new GameObject("SaveManager");
                sm = smGo.AddComponent<SaveManager>();
            }

            int slot = GetActiveSaveSlot();
            bool ok = sm.SaveGame(slot);
            if (ok)
            {
                ToastNotificationUI.Show($"Dünya Kaydedildi! ({sm.LastSavedStructureCount} yapı, {sm.LastSavedPlotCount} toprak)", ToastType.Success);
            }
            else
            {
                ToastNotificationUI.Show("Kayıt Başarısız!", ToastType.Warning);
            }
        }

        private void LoadGameClicked()
        {
            SaveManager sm = SaveManager.Instance != null ? SaveManager.Instance : FindAnyObjectByType<SaveManager>();
            int slot = GetActiveSaveSlot();
            if (sm == null || !sm.HasSaveFile(slot))
            {
                ToastNotificationUI.Show("Kayıtlı oyun bulunamadı!", ToastType.Warning);
                return;
            }

            bool loaded = sm.LoadGame(slot);
            if (loaded)
            {
                ResumeGame();
                ToastNotificationUI.Show("Kayıt Yüklendi!", ToastType.Success);
            }
            else
            {
                ToastNotificationUI.Show("Kayıt yüklenemedi!", ToastType.Warning);
            }
        }

        private void OpenSettingsClicked()
        {
            SettingsUI settings = SettingsUI.Instance != null
                ? SettingsUI.Instance
                : FindAnyObjectByType<SettingsUI>(FindObjectsInactive.Include);

            if (settings == null)
            {
                ToastNotificationUI.Show("Ayarlar penceresi bulunamadı!", ToastType.Warning);
                return;
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(settings);
            }
            else
            {
                settings.Open();
            }
        }

        private void ShowReturnConfirm()
        {
            if (_confirmDialogRoot != null)
            {
                _confirmDialogRoot.SetActive(false);
            }
            UnsavedExitGuardUI.RequestReturnToMainMenu(_mainMenuSceneName, GetActiveSaveSlot());
        }

        private void ShowQuitConfirm()
        {
            if (_confirmDialogRoot != null)
            {
                _confirmDialogRoot.SetActive(false);
            }
            UnsavedExitGuardUI.RequestQuitGame(GetActiveSaveSlot());
        }

        private int GetActiveSaveSlot()
        {
            return SaveManager.ActiveSaveSlot >= 0 ? SaveManager.ActiveSaveSlot : _defaultSaveSlot;
        }

        private void EnsureQuitGameButton()
        {
            if (_quitGameButton != null || _mainMenuButton == null) return;

            Transform parent = _mainMenuButton.transform.parent;
            if (parent == null) return;

            Transform existing = parent.Find("Btn_QuitGame");
            if (existing != null)
            {
                _quitGameButton = existing.GetComponent<Button>();
                return;
            }

            // Clone Main Menu button styling seamlessly so "Oyundan Çık" matches the Pause Menu 1:1
            GameObject clone = Instantiate(_mainMenuButton.gameObject, parent);
            clone.name = "Btn_QuitGame";
            clone.transform.SetSiblingIndex(_mainMenuButton.transform.GetSiblingIndex() + 1);

            TextMeshProUGUI lbl = clone.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null)
            {
                lbl.text = "Oyundan Çık";
            }

            Image img = clone.GetComponent<Image>();
            if (img != null)
            {
                img.color = new Color32(235, 168, 158, 255);
            }

            // Tighten vertical layout slightly & expand frame slightly so all 6 buttons fit cleanly with zero clipping
            VerticalLayoutGroup vlg = parent.GetComponent<VerticalLayoutGroup>();
            if (vlg != null && vlg.spacing > 10f)
            {
                vlg.spacing = 10f;
            }
            if (parent.parent != null)
            {
                RectTransform parchRt = parent.parent.GetComponent<RectTransform>();
                if (parchRt != null && parchRt.sizeDelta.y < 576f)
                {
                    parchRt.sizeDelta = new Vector2(parchRt.sizeDelta.x, 576f);
                }
                if (parent.parent.parent != null)
                {
                    RectTransform frameRt = parent.parent.parent.GetComponent<RectTransform>();
                    if (frameRt != null && frameRt.sizeDelta.y < 704f)
                    {
                        frameRt.sizeDelta = new Vector2(frameRt.sizeDelta.x, 704f);
                    }
                }
            }

            _quitGameButton = clone.GetComponent<Button>();
        }

        private void HideReturnConfirm()
        {
            if (_confirmDialogRoot != null)
            {
                _confirmDialogRoot.SetActive(false);
            }
        }

        private void ConfirmReturnToMainMenu()
        {
            Time.timeScale = 1f;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.Resume();
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseAllModals();
            }
            else
            {
                Close();
            }

            if (Application.CanStreamedLevelBeLoaded(_mainMenuSceneName))
            {
                SceneManager.LoadScene(_mainMenuSceneName);
            }
            else
            {
                ToastNotificationUI.Show("Ana Menü sahnesi henüz eklenmedi (Faz 7)", ToastType.Info);
            }
        }

        private static void WireButton(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }
    }
}
