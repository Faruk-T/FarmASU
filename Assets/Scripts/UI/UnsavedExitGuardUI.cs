using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Rustic "Unsaved Changes — Save Now?" exit confirmation guard:
    /// - Intercepts "Ana Menüye Dön" and "Oyundan Çık" from PauseMenuUI so players NEVER accidentally lose farm progress.
    /// - Also hooks Application.wantsToQuit in standalone builds so clicking window [X] or Alt+F4 pops this
    ///   exact save prompt instead of abruptly closing without saving.
    /// </summary>
    public class UnsavedExitGuardUI : MonoBehaviour
    {
        public enum PendingExitAction
        {
            None = 0,
            ReturnToMainMenu = 1,
            QuitApplication = 2
        }

        public static UnsavedExitGuardUI Instance { get; private set; }

        private static readonly Color32 WoodOuterBg     = new Color32(91, 56, 32, 255);
        private static readonly Color32 GoldBorder      = new Color32(216, 173, 86, 255);
        private static readonly Color32 GoldTitle       = new Color32(246, 216, 140, 255);
        private static readonly Color32 ParchmentPage   = new Color32(244, 232, 205, 255);
        private static readonly Color32 CardCream       = new Color32(251, 244, 228, 255);
        private static readonly Color32 CardBorderOuter = new Color32(194, 166, 119, 255);
        private static readonly Color32 GreenBtnBg      = new Color32(58, 126, 66, 255);
        private static readonly Color32 CrimsonBtnBg    = new Color32(158, 53, 42, 255);
        private static readonly Color32 NeutralBtnBg    = new Color32(126, 88, 52, 255);
        private static readonly Color32 InkEspresso     = new Color32(43, 24, 10, 255);
        private static readonly Color32 InkMuted        = new Color32(104, 74, 44, 255);

        private static bool s_allowQuitBypass;

        private GameObject _dialogRoot;
        private TextMeshProUGUI _bodyText;
        private TextMeshProUGUI _lastSaveStatusText;
        private TextMeshProUGUI _saveAndExitLabel;
        private TextMeshProUGUI _exitWithoutSaveLabel;

        private PendingExitAction _pendingAction = PendingExitAction.None;
        private string _targetMainMenuScene = "MainMenu";
        private int _targetSaveSlot;
        private float _previousTimeScale = 1f;
        private bool _pausedByGuard;
        private int _closedOnFrame = -1;

        public bool IsOpen => _dialogRoot != null && _dialogRoot.activeSelf;
        public static bool IsBlockingEscape => Instance != null && (Instance.IsOpen || Instance._closedOnFrame == Time.frameCount);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
            s_allowQuitBypass = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureCreated();
        }

        public static UnsavedExitGuardUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            UnsavedExitGuardUI existing = FindAnyObjectByType<UnsavedExitGuardUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[UnsavedExitGuardUI]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<UnsavedExitGuardUI>();
            return Instance;
        }

        public static void RequestReturnToMainMenu(string mainMenuSceneName, int saveSlot)
        {
            UnsavedExitGuardUI guard = EnsureCreated();
            guard.ShowPrompt(PendingExitAction.ReturnToMainMenu, mainMenuSceneName, saveSlot);
        }

        public static void RequestQuitGame(int saveSlot)
        {
            UnsavedExitGuardUI guard = EnsureCreated();
            guard.ShowPrompt(PendingExitAction.QuitApplication, "MainMenu", saveSlot);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.wantsToQuit -= HandleApplicationWantsToQuit;
            Application.wantsToQuit += HandleApplicationWantsToQuit;
            BuildUI();
        }

        private void OnDestroy()
        {
            Application.wantsToQuit -= HandleApplicationWantsToQuit;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                OnCancelClicked();
            }
        }

        private bool HandleApplicationWantsToQuit()
        {
            if (s_allowQuitBypass) return true;

            // Never trap the Unity Editor when the developer clicks Stop in Play Mode
            if (Application.isEditor) return true;

            // Only intercept during active gameplay (when a SaveManager exists in the scene)
            SaveManager sm = SaveManager.Instance != null ? SaveManager.Instance : FindAnyObjectByType<SaveManager>();
            if (sm == null) return true;

            // Cancel accidental window [X] / Alt+F4 close and show the Save-Now dialog instead!
            ShowPrompt(PendingExitAction.QuitApplication, "MainMenu", SaveManager.ActiveSaveSlot);
            return false;
        }

        private void ShowPrompt(PendingExitAction action, string mainMenuSceneName, int saveSlot)
        {
            if (_dialogRoot == null) BuildUI();

            _pendingAction = action;
            _targetMainMenuScene = string.IsNullOrEmpty(mainMenuSceneName) ? "MainMenu" : mainMenuSceneName;
            _targetSaveSlot = Mathf.Max(0, saveSlot);

            bool isMainMenu = action == PendingExitAction.ReturnToMainMenu;

            if (_bodyText != null)
            {
                _bodyText.text = isMainMenu
                    ? "Yaptığın son değişiklikler henüz kaydedilmedi.\nAna menüye dönmeden önce oyununu şimdi kaydetmek ister misin?"
                    : "Yaptığın son değişiklikler henüz kaydedilmedi.\nOyundan çıkmadan önce çiftliğini şimdi kaydetmek ister misin?";
            }

            if (_lastSaveStatusText != null)
            {
                if (SaveManager.LastSaveRealtime < 0f)
                {
                    _lastSaveStatusText.text = $"Son kayıt: Bu oturumda henüz kaydedilmedi (Slot {_targetSaveSlot + 1})";
                }
                else
                {
                    int secsAgo = Mathf.Max(0, Mathf.RoundToInt(Time.realtimeSinceStartup - SaveManager.LastSaveRealtime));
                    string agoStr = secsAgo < 60 ? $"{secsAgo} saniye önce" : $"{secsAgo / 60} dakika önce";
                    _lastSaveStatusText.text = $"Son kayıt: {agoStr} (Slot {_targetSaveSlot + 1})";
                }
            }

            if (_saveAndExitLabel != null)
            {
                _saveAndExitLabel.text = isMainMenu ? "ŞİMDİ KAYDET VE MENÜYE DÖN" : "ŞİMDİ KAYDET VE ÇIK";
            }

            if (_exitWithoutSaveLabel != null)
            {
                _exitWithoutSaveLabel.text = isMainMenu ? "Kaydetmeden Menüye Dön" : "Kaydetmeden Çık";
            }

            // Ensure game is paused and cursor is visible while deciding
            if (Time.timeScale > 0f)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                TimeManager.Instance?.Pause();
                _pausedByGuard = true;
            }
            else
            {
                _pausedByGuard = false;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _dialogRoot.SetActive(true);
            _dialogRoot.transform.SetAsLastSibling();
        }

        private void OnSaveAndExitClicked()
        {
            SaveManager sm = SaveManager.Instance != null ? SaveManager.Instance : FindAnyObjectByType<SaveManager>();
            if (sm == null)
            {
                GameObject smGo = new GameObject("SaveManager");
                sm = smGo.AddComponent<SaveManager>();
            }

            bool saved = sm.SaveGame(_targetSaveSlot);
            if (!saved)
            {
                ToastNotificationUI.Show("Kayıt sırasında bir hata oluştu! Çıkış iptal edildi.", ToastType.Warning);
                return;
            }

            ToastNotificationUI.Show($"Oyun kaydedildi! (Slot {_targetSaveSlot + 1})", ToastType.Success);
            ExecutePendingExit();
        }

        private void OnExitWithoutSaveClicked()
        {
            ExecutePendingExit();
        }

        public void CancelDialog()
        {
            OnCancelClicked();
        }

        private void OnCancelClicked()
        {
            _closedOnFrame = Time.frameCount;
            if (_dialogRoot != null) _dialogRoot.SetActive(false);

            if (_pausedByGuard)
            {
                Time.timeScale = _previousTimeScale > 0f ? _previousTimeScale : 1f;
                TimeManager.Instance?.Resume();
                _pausedByGuard = false;

                if (UIManager.Instance == null || !UIManager.Instance.IsAnyModalOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            _pendingAction = PendingExitAction.None;
        }

        private void ExecutePendingExit()
        {
            PendingExitAction action = _pendingAction;
            _pendingAction = PendingExitAction.None;
            if (_dialogRoot != null) _dialogRoot.SetActive(false);

            Time.timeScale = 1f;
            TimeManager.Instance?.Resume();
            _pausedByGuard = false;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseAllModals();
            }

            if (action == PendingExitAction.ReturnToMainMenu)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (Application.CanStreamedLevelBeLoaded(_targetMainMenuScene))
                {
                    SceneManager.LoadScene(_targetMainMenuScene);
                }
                else
                {
                    ToastNotificationUI.Show("Ana Menü sahnesi bulunamadı.", ToastType.Info);
                }
            }
            else if (action == PendingExitAction.QuitApplication)
            {
                s_allowQuitBypass = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        // =====================================================================
        // RUSTIC CARVED-WALNUT & PARCHMENT CONFIRMATION UI
        // =====================================================================

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("UnsavedExitGuardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999; // Always above PauseMenu & all other modals

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _dialogRoot = CreateUI("Backdrop", canvasGo.transform);
            StretchFull(_dialogRoot.GetComponent<RectTransform>());
            _dialogRoot.AddComponent<Image>().color = new Color32(10, 6, 3, 198);

            // Outer Carved Walnut Panel (600 x 390)
            GameObject frame = CreateUI("WoodFrame", _dialogRoot.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(600f, 396f);
            frame.AddComponent<Image>().color = WoodOuterBg;

            Outline fOut = frame.AddComponent<Outline>();
            fOut.effectColor = GoldBorder;
            fOut.effectDistance = new Vector2(3f, -3f);

            Shadow fSh = frame.AddComponent<Shadow>();
            fSh.effectColor = new Color32(6, 3, 1, 215);
            fSh.effectDistance = new Vector2(0f, -10f);

            // Header Title
            TextMeshProUGUI title = CreateTMP("Title", frame.transform, "DEĞİŞİKLİKLER KAYDEDİLMEDİ!", 23f, FontStyles.Bold, GoldTitle, TextAlignmentOptions.Center);
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -14f);
            tRt.sizeDelta = new Vector2(-32f, 40f);

            // Inner Parchment Page
            GameObject sheet = CreateUI("ParchmentSheet", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 20f, 20f, 20f, 66f);
            sheet.AddComponent<Image>().color = ParchmentPage;
            Outline sOut = sheet.AddComponent<Outline>();
            sOut.effectColor = new Color32(142, 104, 62, 220);
            sOut.effectDistance = new Vector2(2f, -2f);

            // Message Card
            GameObject msgCard = CreateUI("MsgCard", sheet.transform);
            RectTransform mcRt = msgCard.GetComponent<RectTransform>();
            mcRt.anchorMin = new Vector2(0f, 1f);
            mcRt.anchorMax = new Vector2(1f, 1f);
            mcRt.pivot = new Vector2(0.5f, 1f);
            mcRt.offsetMin = new Vector2(18f, -148f);
            mcRt.offsetMax = new Vector2(-18f, -18f);
            msgCard.AddComponent<Image>().color = CardCream;
            Outline mcOut = msgCard.AddComponent<Outline>();
            mcOut.effectColor = CardBorderOuter;
            mcOut.effectDistance = new Vector2(1.6f, -1.6f);

            _bodyText = CreateTMP("BodyText", msgCard.transform,
                "Yaptığın son değişiklikler henüz kaydedilmedi.\nÇıkmadan önce çiftliğini şimdi kaydetmek ister misin?",
                17.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
            RectTransform bRt = _bodyText.rectTransform;
            bRt.anchorMin = new Vector2(0f, 0.30f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.offsetMin = new Vector2(16f, 4f);
            bRt.offsetMax = new Vector2(-16f, -10f);

            _lastSaveStatusText = CreateTMP("LastSaveText", msgCard.transform,
                "Son kayıt: Bu oturumda henüz kaydedilmedi",
                14f, FontStyles.Italic, InkMuted, TextAlignmentOptions.Center);
            RectTransform lsRt = _lastSaveStatusText.rectTransform;
            lsRt.anchorMin = new Vector2(0f, 0f);
            lsRt.anchorMax = new Vector2(1f, 0.32f);
            lsRt.offsetMin = new Vector2(16f, 8f);
            lsRt.offsetMax = new Vector2(-16f, 0f);

            // Primary Green Button: "ŞİMDİ KAYDET VE ÇIK"
            CreateActionButton(sheet.transform, "BtnSaveAndExit", "ŞİMDİ KAYDET VE ÇIK", GreenBtnBg,
                new Vector2(18f, 82f), new Vector2(-18f, 134f), OnSaveAndExitClicked, out _saveAndExitLabel);

            // Bottom Row: Left = "Kaydetmeden Çık" (Crimson), Right = "İptal" (Neutral Wood)
            CreateActionButton(sheet.transform, "BtnExitWithoutSave", "Kaydetmeden Çık", CrimsonBtnBg,
                new Vector2(18f, 18f), new Vector2(-286f, 68f), OnExitWithoutSaveClicked, out _exitWithoutSaveLabel);

            CreateActionButton(sheet.transform, "BtnCancel", "İptal (Oyuna Dön)", NeutralBtnBg,
                new Vector2(286f, 18f), new Vector2(-18f, 68f), OnCancelClicked, out _);

            _dialogRoot.SetActive(false);
        }

        private void CreateActionButton(
            Transform parent,
            string name,
            string text,
            Color32 bgColor,
            Vector2 offsetMin,
            Vector2 offsetMax,
            UnityEngine.Events.UnityAction onClick,
            out TextMeshProUGUI label)
        {
            GameObject go = CreateUI(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;

            Outline o = go.AddComponent<Outline>();
            o.effectColor = GoldBorder;
            o.effectDistance = new Vector2(1.8f, -1.8f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 245, 224, 255);
            cb.pressedColor = new Color32(205, 194, 174, 255);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            label = CreateTMP("Label", go.transform, text, 17f, FontStyles.Bold, new Color32(255, 248, 232, 255), TextAlignmentOptions.Center);
            StretchFull(label.rectTransform);
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color32 color, TextAlignmentOptions align)
        {
            GameObject go = CreateUI(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }
    }
}
