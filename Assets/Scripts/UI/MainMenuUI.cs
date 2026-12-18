using System;
using System.IO;
using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Farm Main Menu ("Valley of Legacy") with all 6 functional buttons:
    /// DEVAM ET (with live Day/Time subtitle), YENİ OYUN, OYUNU YÜKLE (3-slot picker),
    /// AYARLAR (opens SettingsUI + KeybindingsModalUI), YAPIMCILAR (Credits modal), and ÇIKIŞ.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Serializable]
        public class LoadSlotCardRefs
        {
            public GameObject Root;
            public TextMeshProUGUI SlotTitleText;
            public TextMeshProUGUI SlotInfoText;
            public Button LoadButton;
            public Button DeleteButton;
        }

        [Header("Scene Configuration")]
        [SerializeField] private string _gameplaySceneName = "MainScene";

        [Header("Primary Menu Buttons")]
        [SerializeField] private Button _continueButton;
        [SerializeField] private Image _continueButtonBg;
        [SerializeField] private GameObject _continueGoldGlow;
        [SerializeField] private TextMeshProUGUI _continueSubtitleText;
        [SerializeField] private Button _newGameButton;
        [SerializeField] private Button _loadGameButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _creditsButton;
        [SerializeField] private Button _exitButton;

        [Header("Load Game Overlay (3 Slots)")]
        [SerializeField] private GameObject _loadOverlayRoot;
        [SerializeField] private Button _loadOverlayCloseButton;
        [SerializeField] private LoadSlotCardRefs[] _loadSlots;

        [Header("Credits Overlay (YAPIMCILAR)")]
        [SerializeField] private GameObject _creditsOverlayRoot;
        [SerializeField] private Button _creditsCloseButton;

        private int _latestSaveSlot = -1;

        private void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureMenuCanvasVisible();
        }

        private static void EnsureMenuCanvasVisible()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay) continue;

                Transform root = canvas.transform;
                if (root.localScale.sqrMagnitude < 0.001f)
                {
                    root.localScale = Vector3.one;
                }
            }
        }

        private void Start()
        {
            WireButton(_continueButton, OnContinueClicked);
            WireButton(_newGameButton, OnNewGameClicked);
            WireButton(_loadGameButton, OpenLoadOverlay);
            WireButton(_settingsButton, OpenSettings);
            WireButton(_creditsButton, OpenCreditsOverlay);
            WireButton(_exitButton, OnExitClicked);

            WireButton(_loadOverlayCloseButton, CloseOverlays);
            WireButton(_creditsCloseButton, CloseOverlays);

            if (_loadSlots != null)
            {
                for (int i = 0; i < _loadSlots.Length; i++)
                {
                    int slotIdx = i;
                    if (_loadSlots[i] == null) continue;
                    WireButton(_loadSlots[i].LoadButton, () => LoadSlotAndStart(slotIdx));
                    WireButton(_loadSlots[i].DeleteButton, () => DeleteSlot(slotIdx));
                }
            }

            CloseOverlays();
            RefreshContinueButton();
            PlayMenuMusic();
        }

        private void PlayMenuMusic()
        {
            FarmASU.Core.FarmSoundBank bank = FarmASU.Core.FarmSoundBank.Load();
            if (bank == null || bank.menuMusic == null) return;

            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0.34f;
            source.clip = bank.menuMusic;
            source.Play();
        }

        private void RefreshContinueButton()
        {
            _latestSaveSlot = -1;
            long newestTicks = long.MinValue;
            SaveData newestData = null;

            for (int i = 0; i < 3; i++)
            {
                if (TryReadSaveData(i, out SaveData data))
                {
                    if (data.TimestampUtc >= newestTicks)
                    {
                        newestTicks = data.TimestampUtc;
                        newestData = data;
                        _latestSaveSlot = i;
                    }
                }
            }

            bool hasSave = _latestSaveSlot >= 0 && newestData != null;

            if (_continueButton != null)
            {
                _continueButton.interactable = hasSave;
            }

            if (_continueButtonBg != null)
            {
                _continueButtonBg.color = hasSave ? Color.white : new Color32(185, 165, 145, 225);
            }

            if (_continueGoldGlow != null)
            {
                _continueGoldGlow.SetActive(hasSave);
            }

            if (_continueSubtitleText != null)
            {
                if (hasSave && newestData.Time != null)
                {
                    _continueSubtitleText.text = $"Gün {newestData.Time.Day} / {newestData.Time.Hour:00}:{newestData.Time.Minute:00}";
                }
                else
                {
                    _continueSubtitleText.text = "Kayıtlı Oyun Yok";
                }
            }
        }

        private void OnContinueClicked()
        {
            if (_latestSaveSlot < 0) return;
            LoadSlotAndStart(_latestSaveSlot);
        }

        private void OnNewGameClicked()
        {
            SaveManager.StartFreshNewGame = true;
            SaveManager.PendingLoadSlotOnStart = -1;
            LoadGameplayScene();
        }

        private void OpenLoadOverlay()
        {
            CloseOverlays();
            RefreshLoadSlotCards();
            if (_loadOverlayRoot != null)
            {
                _loadOverlayRoot.SetActive(true);
                _loadOverlayRoot.transform.SetAsLastSibling();
            }
        }

        private void RefreshLoadSlotCards()
        {
            if (_loadSlots == null) return;

            for (int i = 0; i < _loadSlots.Length; i++)
            {
                LoadSlotCardRefs card = _loadSlots[i];
                if (card == null) continue;

                if (card.SlotTitleText != null)
                {
                    card.SlotTitleText.text = $"Kayıt Slotu {i + 1}";
                }

                if (TryReadSaveData(i, out SaveData data))
                {
                    string dateStr = new DateTime(data.TimestampUtc, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                    string timeStr = data.Time != null ? $"Gün {data.Time.Day} ({data.Time.Hour:00}:{data.Time.Minute:00})" : "Gün 1";
                    int gold = data.Player != null ? data.Player.Gold : 0;

                    if (card.SlotInfoText != null)
                    {
                        card.SlotInfoText.text = $"{timeStr}  •  {gold}$\n{dateStr}";
                    }
                    if (card.LoadButton != null) card.LoadButton.interactable = true;
                    if (card.DeleteButton != null) card.DeleteButton.interactable = true;
                }
                else
                {
                    if (card.SlotInfoText != null) card.SlotInfoText.text = "Boş Kayıt Slotu";
                    if (card.LoadButton != null) card.LoadButton.interactable = false;
                    if (card.DeleteButton != null) card.DeleteButton.interactable = false;
                }
            }
        }

        private void LoadSlotAndStart(int slotIndex)
        {
            SaveManager.StartFreshNewGame = false;
            SaveManager.PendingLoadSlotOnStart = slotIndex;
            LoadGameplayScene();
        }

        private void DeleteSlot(int slotIndex)
        {
            string path = GetSaveFilePath(slotIndex);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            RefreshLoadSlotCards();
            RefreshContinueButton();
        }

        private void OpenSettings()
        {
            CloseOverlays();
            SettingsUI settings = SettingsUI.Instance != null
                ? SettingsUI.Instance
                : FindAnyObjectByType<SettingsUI>(FindObjectsInactive.Include);

            if (settings == null) return;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(settings);
            }
            else
            {
                settings.Open();
            }
        }

        private void OpenCreditsOverlay()
        {
            CloseOverlays();
            if (_creditsOverlayRoot != null)
            {
                _creditsOverlayRoot.SetActive(true);
                _creditsOverlayRoot.transform.SetAsLastSibling();
            }
        }

        public static bool TryCloseActiveOverlay()
        {
            MainMenuUI menu = FindAnyObjectByType<MainMenuUI>();
            if (menu == null) return false;
            bool loadOpen = menu._loadOverlayRoot != null && menu._loadOverlayRoot.activeSelf;
            bool creditsOpen = menu._creditsOverlayRoot != null && menu._creditsOverlayRoot.activeSelf;
            if (!loadOpen && !creditsOpen) return false;
            menu.CloseOverlays();
            return true;
        }

        private void CloseOverlays()
        {
            if (_loadOverlayRoot != null) _loadOverlayRoot.SetActive(false);
            if (_creditsOverlayRoot != null) _creditsOverlayRoot.SetActive(false);
        }

        private void OnExitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void LoadGameplayScene()
        {
            if (Application.CanStreamedLevelBeLoaded(_gameplaySceneName))
            {
                SceneManager.LoadScene(_gameplaySceneName);
            }
            else
            {
                Debug.LogError($"[MainMenuUI] Gameplay scene '{_gameplaySceneName}' is not in Build Settings!");
            }
        }

        private static string GetSaveFilePath(int slotIndex)
        {
            return Path.Combine(Application.persistentDataPath, "Saves", $"save_slot_{slotIndex}.json");
        }

        private static bool TryReadSaveData(int slotIndex, out SaveData data)
        {
            data = null;
            string path = GetSaveFilePath(slotIndex);
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;
                data = JsonUtility.FromJson<SaveData>(json);
                return data != null;
            }
            catch
            {
                return false;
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
