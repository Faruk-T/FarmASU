#if UNITY_EDITOR
using System.IO;
using FarmASU.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.Editor
{
    /// <summary>
    /// Builds the 3-tab Cozy Rustic Farm Settings Modal ("AYARLAR" — SES / GÖRÜNTÜ / KONTROLLER)
    /// as Assets/Prefabs/UI/SettingsUI.prefab and wires it into the active scene's Canvas.
    /// </summary>
    public static class SettingsSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/SettingsUI.prefab";

        [MenuItem("Valley of Legacy/UI/Setup Settings Menu (Ayarlar) & Prefab")]
        public static void SetupSettingsMenuAndPrefab()
        {
            if (!Directory.Exists(PrefabsFolder))
            {
                Directory.CreateDirectory(PrefabsFolder);
            }

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

            // Ensure UIManager exists in scene so [Esc] & cursor lock work immediately
            if (Object.FindAnyObjectByType<UIManager>() == null)
            {
                GameObject umPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/UIManager.prefab");
                if (umPrefab != null)
                {
                    GameObject umInst = PrefabUtility.InstantiatePrefab(umPrefab) as GameObject;
                    if (umInst != null) umInst.name = "UIManager";
                }
                else
                {
                    GameObject umGo = new GameObject("UIManager");
                    umGo.AddComponent<UIManager>();
                }
            }

            GameObject settingsPrefab = BuildSettingsPrefab(art);
            InstantiateOrReplace(settingsPrefab, canvasTransform, "SettingsUI");

            // Also ensure KeybindingsModalUI ("KONTROLLERİ DEĞİŞTİR") is built & wired above SettingsUI
            KeybindingsSetupUtility.BuildAndInstantiate(art, canvasTransform);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[SettingsSetup] SettingsUI.prefab ('AYARLAR') created in Assets/Prefabs/UI/ and added to active scene!");
        }

        [MenuItem("Valley of Legacy/UI/Toggle Ayarlar Window Preview (Edit Mode)")]
        public static void ToggleSettingsPreviewInEditor()
        {
            SettingsUI settings = Object.FindAnyObjectByType<SettingsUI>(FindObjectsInactive.Include);
            if (settings == null)
            {
                Debug.LogWarning("[SettingsSetup] SettingsUI not found in active scene. Run 'Setup Settings Menu (Ayarlar) & Prefab' first.");
                return;
            }

            Transform backdrop = settings.transform.Find("WindowBackdrop");
            if (backdrop != null)
            {
                Undo.RecordObject(backdrop.gameObject, "Toggle Ayarlar Preview");
                backdrop.gameObject.SetActive(!backdrop.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        public static GameObject BuildSettingsPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("SettingsUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Full-screen dimmed backdrop
            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(14, 9, 5, 168));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Outer Dark-Oak Wooden Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(1080f, 566f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 44f, 3f);

            // Top Header Sign ("AYARLAR" + Gear Icon)
            GameObject headerSign = CreateSlicedImage("HeaderSign_Ayarlar", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(396f, 74f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "AYARLAR", 36f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-24f, 0f), Vector2.zero);
            AddDarkShadow(headerTxt.gameObject);

            GameObject gearObj = CreateSimpleImage("GearIcon", headerSign.transform, art.GearIcon, Color.white);
            SetRect(gearObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-42f, 0f), new Vector2(52f, 52f));

            // Top-Right Red Close Button ('X')
            GameObject closeBtnObj = CreateSimpleImage("CloseButton", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeBtnObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(52f, 52f));
            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnObj.GetComponent<Image>();

            // Inner Parchment Sheet + 4 Botanical Corner Flourishes
            GameObject parchment = CreateSlicedImage("SettingsParchmentSheet", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(992f, 384f));
            AddFourParchmentFlourishes(parchment.transform, art.ParchmentFlourishTL, 48f, 8f);

            // 3 Folder Tabs rendered AFTER parchment so active tab's open bottom seamlessly joins parchment!
            CreateFolderTab(frame.transform, "Tab_SES", "SES", new Vector2(-304f, 432f), activeDefault: true, art,
                out Button audioTabBtn, out Image audioTabImg, out RectTransform audioTabRt);
            CreateFolderTab(frame.transform, "Tab_GORUNTU", "GÖRÜNTÜ", new Vector2(0f, 432f), activeDefault: false, art,
                out Button videoTabBtn, out Image videoTabImg, out RectTransform videoTabRt);
            CreateFolderTab(frame.transform, "Tab_KONTROLLER", "KONTROLLER", new Vector2(304f, 432f), activeDefault: false, art,
                out Button controlsTabBtn, out Image controlsTabImg, out RectTransform controlsTabRt);

            // ---------------- TAB 1: SES ----------------
            GameObject audioPanel = CreateTabContentContainer("Panel_SES", parchment.transform);
            BuildAudioSliderRow(audioPanel.transform, "Row_Music", "Müzik", art.MusicNoteIcon, -56f, 0.70f, "70%", art, out Slider musicSlider, out TextMeshProUGUI musicPct);
            BuildAudioSliderRow(audioPanel.transform, "Row_SFX", "Efektler (SFX)", art.SpeakerIcon, -138f, 0.50f, "50%", art, out Slider sfxSlider, out TextMeshProUGUI sfxPct);
            BuildAudioSliderRow(audioPanel.transform, "Row_Ambient", "Ortam Sesi", art.AmbientTreeIcon, -220f, 0.30f, "30%", art, out Slider ambientSlider, out TextMeshProUGUI ambientPct);
            BuildAudioSliderRow(audioPanel.transform, "Row_Master", "Ana Ses (Master)", art.SpeakerIcon, -302f, 0.80f, "80%", art, out Slider masterSlider, out TextMeshProUGUI masterPct);

            // ---------------- TAB 2: GÖRÜNTÜ ----------------
            GameObject videoPanel = CreateTabContentContainer("Panel_GORUNTU", parchment.transform);

            // Row 1: Çözünürlük Dropdown
            CreateRowLabel(videoPanel.transform, "Lbl_Resolution", "Çözünürlük", -58f);
            GameObject resBar = CreateSlicedImage("Dropdown_Resolution", videoPanel.transform, art.WoodPlank, Color.white);
            SetRect(resBar.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(390f, -58f), new Vector2(536f, 54f));
            Button resDropdownBtn = resBar.AddComponent<Button>();
            resDropdownBtn.targetGraphic = resBar.GetComponent<Image>();

            TextMeshProUGUI resValTxt = CreateTMP("ValueText", resBar.transform, "1920 x 1080", 25f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(resValTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-12f, 0f), Vector2.zero);
            AddDarkShadow(resValTxt.gameObject);
            resValTxt.raycastTarget = false;

            GameObject resArrow = CreateSimpleImage("DownArrow", resBar.transform, art.ArrowDownIcon, Color.white);
            SetRect(resArrow.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(28f, 28f));
            resArrow.GetComponent<Image>().raycastTarget = false;

            // Row 2: Ekran Modu (< Tam Ekran >)
            CreateRowLabel(videoPanel.transform, "Lbl_ScreenMode", "Ekran Modu", -142f);
            BuildArrowCycleRow(videoPanel.transform, "Cycle_ScreenMode", "Tam Ekran", -142f, art,
                out Button smPrev, out Button smNext, out Button smCenter, out TextMeshProUGUI smValTxt);

            // Row 3: Kalite Seviyesi (< Yüksek >)
            CreateRowLabel(videoPanel.transform, "Lbl_Quality", "Kalite Seviyesi", -226f);
            BuildArrowCycleRow(videoPanel.transform, "Cycle_Quality", "Yüksek", -226f, art,
                out Button qPrev, out Button qNext, out Button qCenter, out TextMeshProUGUI qValTxt);

            // Row 4: VSync Checkbox
            CreateRowLabel(videoPanel.transform, "Lbl_VSync", "VSync", -308f);
            GameObject vsyncBox = CreateSlicedImage("Checkbox_VSync", videoPanel.transform, art.DarkKeycap, Color.white);
            SetRect(vsyncBox.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(658f, -308f), new Vector2(54f, 54f));
            Button vsyncBtn = vsyncBox.AddComponent<Button>();
            vsyncBtn.targetGraphic = vsyncBox.GetComponent<Image>();

            GameObject checkObj = CreateSimpleImage("Checkmark", vsyncBox.transform, art.CheckmarkGreenIcon, Color.white);
            SetRect(checkObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(4f, 4f), new Vector2(54f, 54f));
            checkObj.GetComponent<Image>().raycastTarget = false;

            // Resolution Dropdown Popup Overlay (placed LAST in videoPanel so it renders on top!)
            GameObject resPopup = CreateSlicedImage("ResolutionPopupPanel", videoPanel.transform, art.WoodFrame, Color.white);
            SetRect(resPopup.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(390f, -88f), new Vector2(536f, 246f));
            VerticalLayoutGroup popVlg = resPopup.AddComponent<VerticalLayoutGroup>();
            popVlg.padding = new RectOffset(10, 10, 10, 10);
            popVlg.spacing = 4f;
            popVlg.childAlignment = TextAnchor.UpperCenter;
            popVlg.childControlWidth = true;
            popVlg.childControlHeight = false;

            string[] resDefaults = { "1280 x 720", "1600 x 900", "1920 x 1080", "2560 x 1440", "3840 x 2160" };
            Button[] resOptBtns = new Button[5];
            TextMeshProUGUI[] resOptLbls = new TextMeshProUGUI[5];
            for (int i = 0; i < 5; i++)
            {
                GameObject optGo = CreateSlicedImage($"ResOption_{i}", resPopup.transform, art.WoodPlank, Color.white);
                optGo.GetComponent<RectTransform>().sizeDelta = new Vector2(512f, 42f);
                resOptBtns[i] = optGo.AddComponent<Button>();
                resOptBtns[i].targetGraphic = optGo.GetComponent<Image>();

                resOptLbls[i] = CreateTMP("Label", optGo.transform, resDefaults[i], 20f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
                SetRect(resOptLbls[i].rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                resOptLbls[i].raycastTarget = false;
            }
            resPopup.SetActive(false);
            videoPanel.SetActive(false);

            // ---------------- TAB 3: KONTROLLER ----------------
            GameObject controlsPanel = CreateTabContentContainer("Panel_KONTROLLER", parchment.transform);
            BuildAudioSliderRow(controlsPanel.transform, "Row_Sensitivity", "Fare Hassasiyeti", art.MouseIcon, -52f, 0.50f, "50%", art,
                out Slider sensSlider, out TextMeshProUGUI sensPct);

            GameObject ctrlDiv = CreateSimpleImage("ControlsDivider", controlsPanel.transform, null, UITheme.ParchmentDivider);
            SetRect(ctrlDiv.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -98f), new Vector2(-108f, 2f));

            BuildKeybindRow(controlsPanel.transform, "Row_Key_Interact", "Etkileşim", "E", 64f, -130f, art, out Button kbInteractBtn, out TextMeshProUGUI kbInteractTxt, out Image kbInteractBg);
            BuildKeybindRow(controlsPanel.transform, "Row_Key_Bag", "Çanta", "Tab", 82f, -178f, art, out Button kbBagBtn, out TextMeshProUGUI kbBagTxt, out Image kbBagBg);
            BuildKeybindRow(controlsPanel.transform, "Row_Key_Build", "İnşa Et", "B", 64f, -226f, art, out Button kbBuildBtn, out TextMeshProUGUI kbBuildTxt, out Image kbBuildBg);
            BuildKeybindRow(controlsPanel.transform, "Row_Key_Pause", "Duraklat", "Esc", 82f, -274f, art, out Button kbPauseBtn, out TextMeshProUGUI kbPauseTxt, out Image kbPauseBg);

            // "Kontrolleri Ayarla" Button opening KeybindingsModalUI ("KONTROLLERİ DEĞİŞTİR")
            GameObject openKbGo = CreateSlicedImage("Btn_OpenKeybindings", controlsPanel.transform, art.WoodPlank, Color.white);
            SetRect(openKbGo.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -334f), new Vector2(316f, 52f));
            AddFourCornerBrackets(openKbGo.transform, art.CornerBracketTL, 20f, 2f);
            Button openKbBtn = openKbGo.AddComponent<Button>();
            openKbBtn.targetGraphic = openKbGo.GetComponent<Image>();

            TextMeshProUGUI openKbTxt = CreateTMP("Label", openKbGo.transform, "Kontrolleri Ayarla", 22f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(openKbTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-16f, 0f), Vector2.zero);
            AddDarkShadow(openKbTxt.gameObject);
            openKbTxt.raycastTarget = false;

            GameObject openKbIcon = CreateSimpleImage("GamepadIcon", openKbGo.transform, art.GamepadIcon, Color.white);
            SetRect(openKbIcon.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(32f, 32f));
            openKbIcon.GetComponent<Image>().raycastTarget = false;

            controlsPanel.SetActive(false);

            // ---------------- BOTTOM DOCKED ACTION BUTTONS (Uygula | Geri) ----------------
            Button applyBtn = BuildBottomActionButton(frame.transform, "Btn_Uygula", "Uygula", new Vector2(-114f, 6f), art);
            Button backBtn = BuildBottomActionButton(frame.transform, "Btn_Geri", "Geri", new Vector2(114f, 6f), art);

            // Hidden by default in Play Mode; [Esc] or Toggle Preview opens it!
            backdrop.SetActive(false);

            // Serialize all references onto SettingsUI
            SettingsUI ctrl = root.AddComponent<SettingsUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("_applyButton").objectReferenceValue = applyBtn;
            so.FindProperty("_backButton").objectReferenceValue = backBtn;

            so.FindProperty("_activeTabSprite").objectReferenceValue = art.TabActiveParchment;
            so.FindProperty("_inactiveTabSprite").objectReferenceValue = art.TabInactiveTan;

            so.FindProperty("_audioTabButton").objectReferenceValue = audioTabBtn;
            so.FindProperty("_audioTabImage").objectReferenceValue = audioTabImg;
            so.FindProperty("_audioTabRect").objectReferenceValue = audioTabRt;

            so.FindProperty("_videoTabButton").objectReferenceValue = videoTabBtn;
            so.FindProperty("_videoTabImage").objectReferenceValue = videoTabImg;
            so.FindProperty("_videoTabRect").objectReferenceValue = videoTabRt;

            so.FindProperty("_controlsTabButton").objectReferenceValue = controlsTabBtn;
            so.FindProperty("_controlsTabImage").objectReferenceValue = controlsTabImg;
            so.FindProperty("_controlsTabRect").objectReferenceValue = controlsTabRt;

            so.FindProperty("_audioPanel").objectReferenceValue = audioPanel;
            so.FindProperty("_videoPanel").objectReferenceValue = videoPanel;
            so.FindProperty("_controlsPanel").objectReferenceValue = controlsPanel;

            so.FindProperty("_musicSlider").objectReferenceValue = musicSlider;
            so.FindProperty("_musicPercentText").objectReferenceValue = musicPct;
            so.FindProperty("_sfxSlider").objectReferenceValue = sfxSlider;
            so.FindProperty("_sfxPercentText").objectReferenceValue = sfxPct;
            so.FindProperty("_ambientSlider").objectReferenceValue = ambientSlider;
            so.FindProperty("_ambientPercentText").objectReferenceValue = ambientPct;
            so.FindProperty("_masterSlider").objectReferenceValue = masterSlider;
            so.FindProperty("_masterPercentText").objectReferenceValue = masterPct;

            so.FindProperty("_resolutionDropdownButton").objectReferenceValue = resDropdownBtn;
            so.FindProperty("_resolutionValueText").objectReferenceValue = resValTxt;
            so.FindProperty("_resolutionPopupPanel").objectReferenceValue = resPopup;
            AssignArray(so.FindProperty("_resolutionOptionButtons"), resOptBtns);
            AssignArray(so.FindProperty("_resolutionOptionLabels"), resOptLbls);

            so.FindProperty("_screenModePrevButton").objectReferenceValue = smPrev;
            so.FindProperty("_screenModeNextButton").objectReferenceValue = smNext;
            so.FindProperty("_screenModeCenterButton").objectReferenceValue = smCenter;
            so.FindProperty("_screenModeValueText").objectReferenceValue = smValTxt;

            so.FindProperty("_qualityPrevButton").objectReferenceValue = qPrev;
            so.FindProperty("_qualityNextButton").objectReferenceValue = qNext;
            so.FindProperty("_qualityCenterButton").objectReferenceValue = qCenter;
            so.FindProperty("_qualityValueText").objectReferenceValue = qValTxt;

            so.FindProperty("_vsyncToggleButton").objectReferenceValue = vsyncBtn;
            so.FindProperty("_vsyncCheckmarkImage").objectReferenceValue = checkObj.GetComponent<Image>();

            so.FindProperty("_sensitivitySlider").objectReferenceValue = sensSlider;
            so.FindProperty("_sensitivityPercentText").objectReferenceValue = sensPct;
            so.FindProperty("_openKeybindingsButton").objectReferenceValue = openKbBtn;
            so.FindProperty("_rebindInteractButton").objectReferenceValue = kbInteractBtn;
            so.FindProperty("_rebindInteractText").objectReferenceValue = kbInteractTxt;
            so.FindProperty("_rebindInteractBg").objectReferenceValue = kbInteractBg;
            so.FindProperty("_rebindBagButton").objectReferenceValue = kbBagBtn;
            so.FindProperty("_rebindBagText").objectReferenceValue = kbBagTxt;
            so.FindProperty("_rebindBagBg").objectReferenceValue = kbBagBg;
            so.FindProperty("_rebindBuildButton").objectReferenceValue = kbBuildBtn;
            so.FindProperty("_rebindBuildText").objectReferenceValue = kbBuildTxt;
            so.FindProperty("_rebindBuildBg").objectReferenceValue = kbBuildBg;
            so.FindProperty("_rebindPauseButton").objectReferenceValue = kbPauseBtn;
            so.FindProperty("_rebindPauseText").objectReferenceValue = kbPauseTxt;
            so.FindProperty("_rebindPauseBg").objectReferenceValue = kbPauseBg;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        #region Widget Builders

        private static GameObject CreateTabContentContainer(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            SetRect(go.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return go;
        }

        private static void CreateFolderTab(
            Transform parent,
            string name,
            string title,
            Vector2 bottomAnchoredPos,
            bool activeDefault,
            UIRusticArtGenerator.ArtBundle art,
            out Button btn,
            out Image img,
            out RectTransform rt)
        {
            GameObject go = CreateSlicedImage(name, parent, activeDefault ? art.TabActiveParchment : art.TabInactiveTan, Color.white);
            rt = go.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), bottomAnchoredPos, new Vector2(284f, activeDefault ? 58f : 50f));
            img = go.GetComponent<Image>();

            btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            TextMeshProUGUI txt = CreateTMP("Label", go.transform, title, 24f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero);
            txt.raycastTarget = false;
        }

        private static void BuildAudioSliderRow(
            Transform parent,
            string name,
            string label,
            Sprite icon,
            float yFromTop,
            float initialVal,
            string initialPct,
            UIRusticArtGenerator.ArtBundle art,
            out Slider slider,
            out TextMeshProUGUI pctText)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            SetRect(row.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, yFromTop), new Vector2(-112f, 54f));

            TextMeshProUGUI lbl = CreateTMP("Label", row.transform, label, 28f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(285f, 0f));

            GameObject iconObj = CreateSimpleImage("RowIcon", row.transform, icon, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(316f, 0f), new Vector2(46f, 46f));

            // Rustic Slider
            GameObject sliderGo = new GameObject("RusticSlider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(row.transform, false);
            SetRect(sliderGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(138f, 0f), new Vector2(-468f, 42f));

            GameObject bgGo = CreateSlicedImage("Background", sliderGo.transform, art.SliderTrack, Color.white);
            SetRect(bgGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 24f));

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetRect(fillArea.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, 20f));

            GameObject fillGo = CreateSlicedImage("Fill", fillArea.transform, art.SliderFillGold, Color.white);
            SetRect(fillGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            SetRect(handleArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f));

            GameObject handleGo = CreateSlicedImage("Handle", handleArea.transform, art.SliderKnob, Color.white);
            SetRect(handleGo.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28f, 0f));

            slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleGo.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialVal;

            pctText = CreateTMP("PercentText", row.transform, initialPct, 28f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Right);
            SetRect(pctText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(92f, 0f));
        }

        private static void CreateRowLabel(Transform parent, string name, string text, float yFromTop)
        {
            TextMeshProUGUI lbl = CreateTMP(name, parent, text, 28f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(lbl.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(56f, yFromTop), new Vector2(310f, 50f));
        }

        private static void BuildArrowCycleRow(
            Transform parent,
            string name,
            string defaultVal,
            float yFromTop,
            UIRusticArtGenerator.ArtBundle art,
            out Button prevBtn,
            out Button nextBtn,
            out Button centerBtn,
            out TextMeshProUGUI valTxt)
        {
            GameObject group = new GameObject(name, typeof(RectTransform));
            group.transform.SetParent(parent, false);
            SetRect(group.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(390f, yFromTop), new Vector2(536f, 54f));

            GameObject prevGo = CreateSlicedImage("Btn_Prev", group.transform, art.DarkKeycap, Color.white);
            SetRect(prevGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
            prevBtn = prevGo.AddComponent<Button>();
            prevBtn.targetGraphic = prevGo.GetComponent<Image>();
            GameObject prevIcon = CreateSimpleImage("ArrowL", prevGo.transform, art.ArrowLeftIcon, Color.white);
            SetRect(prevIcon.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(26f, 26f));
            prevIcon.GetComponent<Image>().raycastTarget = false;

            GameObject centerGo = CreateSlicedImage("CenterPlank", group.transform, art.WoodPlank, Color.white);
            SetRect(centerGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(408f, 52f));
            centerBtn = centerGo.AddComponent<Button>();
            centerBtn.targetGraphic = centerGo.GetComponent<Image>();

            valTxt = CreateTMP("ValueText", centerGo.transform, defaultVal, 25f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(valTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(valTxt.gameObject);
            valTxt.raycastTarget = false;

            GameObject nextGo = CreateSlicedImage("Btn_Next", group.transform, art.DarkKeycap, Color.white);
            SetRect(nextGo.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(52f, 52f));
            nextBtn = nextGo.AddComponent<Button>();
            nextBtn.targetGraphic = nextGo.GetComponent<Image>();
            GameObject nextIcon = CreateSimpleImage("ArrowR", nextGo.transform, art.ArrowLeftIcon, Color.white);
            RectTransform nextIconRt = nextIcon.GetComponent<RectTransform>();
            SetRect(nextIconRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(26f, 26f));
            nextIconRt.localScale = new Vector3(-1f, 1f, 1f);
            nextIcon.GetComponent<Image>().raycastTarget = false;
        }

        private static void BuildKeybindRow(
            Transform parent,
            string name,
            string actionLabel,
            string defaultKeyText,
            float keycapWidth,
            float yFromTop,
            UIRusticArtGenerator.ArtBundle art,
            out Button keyBtn,
            out TextMeshProUGUI keyTxt,
            out Image keyBg)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            SetRect(row.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, yFromTop), new Vector2(-112f, 52f));

            TextMeshProUGUI lbl = CreateTMP("ActionLabel", row.transform, actionLabel, 27f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.6f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject keycap = CreateSlicedImage("KeycapBtn", row.transform, art.DarkKeycap, Color.white);
            SetRect(keycap.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-41f, 0f), new Vector2(keycapWidth, 48f));
            keyBg = keycap.GetComponent<Image>();
            keyBtn = keycap.AddComponent<Button>();
            keyBtn.targetGraphic = keyBg;

            keyTxt = CreateTMP("KeyText", keycap.transform, defaultKeyText, 21f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(keyTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero);
            AddDarkShadow(keyTxt.gameObject);
            keyTxt.raycastTarget = false;
        }

        private static Button BuildBottomActionButton(Transform parent, string name, string label, Vector2 anchoredPos, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject go = CreateSlicedImage(name, parent, art.WoodPlank, Color.white);
            SetRect(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, new Vector2(204f, 54f));
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            TextMeshProUGUI txt = CreateTMP("Label", go.transform, label, 25f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(txt.gameObject);
            txt.raycastTarget = false;

            return btn;
        }

        private static void AddFourParchmentFlourishes(Transform parent, Sprite flourishTL, float size, float inset)
        {
            AddCornerOrnament(parent, "Flourish_TL", flourishTL, new Vector2(0f, 1f), new Vector2(inset, -inset), new Vector3(1f, 1f, 1f), size);
            AddCornerOrnament(parent, "Flourish_TR", flourishTL, new Vector2(1f, 1f), new Vector2(-inset, -inset), new Vector3(-1f, 1f, 1f), size);
            AddCornerOrnament(parent, "Flourish_BL", flourishTL, new Vector2(0f, 0f), new Vector2(inset, inset), new Vector3(1f, -1f, 1f), size);
            AddCornerOrnament(parent, "Flourish_BR", flourishTL, new Vector2(1f, 0f), new Vector2(-inset, inset), new Vector3(-1f, -1f, 1f), size);
        }

        private static void AddFourCornerBrackets(Transform parent, Sprite bracketTL, float size, float inset)
        {
            AddCornerOrnament(parent, "Corner_TL", bracketTL, new Vector2(0f, 1f), new Vector2(inset, -inset), new Vector3(1f, 1f, 1f), size);
            AddCornerOrnament(parent, "Corner_TR", bracketTL, new Vector2(1f, 1f), new Vector2(-inset, -inset), new Vector3(-1f, 1f, 1f), size);
            AddCornerOrnament(parent, "Corner_BL", bracketTL, new Vector2(0f, 0f), new Vector2(inset, inset), new Vector3(1f, -1f, 1f), size);
            AddCornerOrnament(parent, "Corner_BR", bracketTL, new Vector2(1f, 0f), new Vector2(-inset, inset), new Vector3(-1f, -1f, 1f), size);
        }

        private static void AddCornerOrnament(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 offset, Vector3 scale, float size)
        {
            GameObject go = CreateSimpleImage(name, parent, sprite, Color.white);
            go.GetComponent<Image>().raycastTarget = false;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            float half = size * 0.5f;
            Vector2 centerFromCorner = new Vector2(anchor.x < 0.5f ? half : -half, anchor.y > 0.5f ? -half : half);
            rt.anchoredPosition = centerFromCorner + offset;
            rt.sizeDelta = new Vector2(size, size);
            rt.localScale = scale;
        }

        #endregion

        #region Shared Helpers

        private static void EnsureEventSystem()
        {
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static Transform EnsureHUDCanvas()
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c != null && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    CanvasScaler s = c.GetComponent<CanvasScaler>() ?? c.gameObject.AddComponent<CanvasScaler>();
                    s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    s.referenceResolution = new Vector2(1920f, 1080f);
                    s.matchWidthOrHeight = 0.5f;
                    if (c.GetComponent<GraphicRaycaster>() == null) c.gameObject.AddComponent<GraphicRaycaster>();
                    return c.transform;
                }
            }

            GameObject canvasObj = new GameObject("Canvas_UI_Dev");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();
            return canvasObj.transform;
        }

        private static GameObject CreateSlicedImage(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null) go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return go;
        }

        private static GameObject CreateSimpleImage(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            if (parent != null) go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = sprite != null;
            img.color = color;
            return go;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            return tmp;
        }

        private static void AddDarkShadow(GameObject tmpGo)
        {
            Outline outline = tmpGo.AddComponent<Outline>();
            outline.effectColor = new Color32(38, 20, 8, 240);
            outline.effectDistance = new Vector2(1.6f, -1.6f);
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        private static void AssignArray<T>(SerializedProperty prop, T[] items) where T : Object
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void InstantiateOrReplace(GameObject prefab, Transform parent, string name)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (inst != null)
            {
                inst.name = name;
                Undo.RegisterCreatedObjectUndo(inst, $"Instantiate {name}");
            }
        }

        #endregion
    }
}
#endif
