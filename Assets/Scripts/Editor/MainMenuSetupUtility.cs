#if UNITY_EDITOR
using System.Collections.Generic;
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
    /// Builds Assets/Prefabs/UI/MainMenuUI.prefab ("Valley of Legacy" Ana Menü) matching the reference mockup 1:1,
    /// creates & opens Assets/Scenes/Main/MainMenu.unity with SettingsUI + KeybindingsModalUI + UIManager,
    /// and registers MainMenu.unity & MainScene.unity in Build Settings.
    /// </summary>
    public static class MainMenuSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/MainMenuUI.prefab";
        private const string MainMenuScenePath = "Assets/Scenes/Main/MainMenu.unity";
        private const string MainScenePath = "Assets/Scenes/Main/MainScene.unity";

        [MenuItem("Valley of Legacy/UI/Setup Main Menu Scene (Ana Menü) & Prefab")]
        public static void SetupMainMenuSceneAndPrefab()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[MainMenuSetup] Lütfen önce Play modundan çıkın.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!Directory.Exists(PrefabsFolder)) Directory.CreateDirectory(PrefabsFolder);
            if (!Directory.Exists("Assets/Scenes/Main")) Directory.CreateDirectory("Assets/Scenes/Main");

            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            GameObject mainMenuPrefab = BuildMainMenuPrefab(art);

            // Create / overwrite MainMenu.unity cleanly
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject uiRoot = new GameObject("UI_System");

            // EventSystem
            GameObject esGo = new GameObject("EventSystem");
            esGo.transform.SetParent(uiRoot.transform, false);
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // UIManager
            GameObject umPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/UIManager.prefab");
            GameObject umInst = umPrefab != null
                ? PrefabUtility.InstantiatePrefab(umPrefab, uiRoot.transform) as GameObject
                : new GameObject("UIManager");
            if (umInst != null)
            {
                umInst.name = "UIManager";
                if (umInst.GetComponent<UIManager>() == null) umInst.AddComponent<UIManager>();
                umInst.transform.SetParent(uiRoot.transform, false);
            }

            // Main Canvas (1920x1080, Match 0.5)
            GameObject canvasObj = new GameObject("Canvas_MainMenu");
            canvasObj.transform.SetParent(uiRoot.transform, false);
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            // Instantiate MainMenuUI
            GameObject menuInst = PrefabUtility.InstantiatePrefab(mainMenuPrefab, canvasObj.transform) as GameObject;
            if (menuInst != null) menuInst.name = "MainMenuUI";

            // Instantiate SettingsUI + KeybindingsModalUI so AYARLAR works directly from Main Menu!
            GameObject settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/SettingsUI.prefab");
            if (settingsPrefab != null)
            {
                GameObject sInst = PrefabUtility.InstantiatePrefab(settingsPrefab, canvasObj.transform) as GameObject;
                if (sInst != null) sInst.name = "SettingsUI";
            }

            GameObject kbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/KeybindingsModalUI.prefab");
            if (kbPrefab != null)
            {
                GameObject kInst = PrefabUtility.InstantiatePrefab(kbPrefab, canvasObj.transform) as GameObject;
                if (kInst != null) kInst.name = "KeybindingsModalUI";
            }

            EnsureBuildSettingsScenes();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[MainMenuSetup] MainMenu.unity & MainMenuUI.prefab created and registered in Build Settings!");
        }

        private static GameObject BuildMainMenuPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("MainMenuUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Fullscreen Cozy Farmstead Backdrop
            GameObject bgObj = CreateSimpleImage("MainMenuBackdrop", root.transform, art.MainMenuBackdrop, Color.white);
            Image bgImg = bgObj.GetComponent<Image>();
            bgImg.preserveAspect = false;
            bgImg.raycastTarget = false;
            SetRect(bgObj.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Left-Docked Dark Oak Vertical Menu Panel
            GameObject frame = CreateSlicedImage("MainMenuWoodFrame", root.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, -36f), new Vector2(452f, 668f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 42f, 3f);

            // Inner Parchment Sheet + 4 Botanical Flourishes
            GameObject parchment = CreateSlicedImage("MenuParchmentSheet", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-42f, -44f));
            AddFourFlourishes(parchment.transform, art.ParchmentFlourishTL, 44f, 8f);

            // Top "Valley of Legacy" Script Logo Perched on Top Edge
            GameObject logoObj = CreateSimpleImage("ValleyOfLegacyLogo", frame.transform, art.MainMenuLogo, Color.white);
            SetRect(logoObj.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 32f), new Vector2(440f, 112f));
            logoObj.GetComponent<Image>().raycastTarget = false;

            // 6 Stacked Carved Wooden Plank Buttons
            GameObject stack = new GameObject("ButtonsStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stack.transform.SetParent(parchment.transform, false);
            SetRect(stack.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(-56f, -80f));

            VerticalLayoutGroup vlg = stack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 15f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            // 1. DEVAM ET (+ golden glow border & Day/Time subtitle)
            Button continueBtn = CreateMainMenuButton(stack.transform, "Btn_DevamEt", "DEVAM ET", hasSubtitle: true, hasGoldGlow: true, art, out Image continueBg, out GameObject continueGlow, out TextMeshProUGUI continueSubTxt);
            // 2. YENİ OYUN
            Button newGameBtn = CreateMainMenuButton(stack.transform, "Btn_YeniOyun", "YENİ OYUN", hasSubtitle: false, hasGoldGlow: false, art, out _, out _, out _);
            // 3. OYUNU YÜKLE
            Button loadGameBtn = CreateMainMenuButton(stack.transform, "Btn_OyunuYukle", "OYUNU YÜKLE", hasSubtitle: false, hasGoldGlow: false, art, out _, out _, out _);
            // 4. AYARLAR
            Button settingsBtn = CreateMainMenuButton(stack.transform, "Btn_Ayarlar", "AYARLAR", hasSubtitle: false, hasGoldGlow: false, art, out _, out _, out _);
            // 5. YAPIMCILAR
            Button creditsBtn = CreateMainMenuButton(stack.transform, "Btn_Yapimcilar", "YAPIMCILAR", hasSubtitle: false, hasGoldGlow: false, art, out _, out _, out _);
            // 6. ÇIKIŞ
            Button exitBtn = CreateMainMenuButton(stack.transform, "Btn_Cikis", "ÇIKIŞ", hasSubtitle: false, hasGoldGlow: false, art, out _, out _, out _);

            // Overlay 1: Load Game (3 Slots)
            BuildLoadOverlay(root.transform, art, out GameObject loadOverlay, out Button loadCloseBtn, out MainMenuUI.LoadSlotCardRefs[] loadCards);

            // Overlay 2: Credits (YAPIMCILAR)
            BuildCreditsOverlay(root.transform, art, out GameObject creditsOverlay, out Button creditsCloseBtn);

            MainMenuUI ctrl = root.AddComponent<MainMenuUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_continueButton").objectReferenceValue = continueBtn;
            so.FindProperty("_continueButtonBg").objectReferenceValue = continueBg;
            so.FindProperty("_continueGoldGlow").objectReferenceValue = continueGlow;
            so.FindProperty("_continueSubtitleText").objectReferenceValue = continueSubTxt;
            so.FindProperty("_newGameButton").objectReferenceValue = newGameBtn;
            so.FindProperty("_loadGameButton").objectReferenceValue = loadGameBtn;
            so.FindProperty("_settingsButton").objectReferenceValue = settingsBtn;
            so.FindProperty("_creditsButton").objectReferenceValue = creditsBtn;
            so.FindProperty("_exitButton").objectReferenceValue = exitBtn;

            so.FindProperty("_loadOverlayRoot").objectReferenceValue = loadOverlay;
            so.FindProperty("_loadOverlayCloseButton").objectReferenceValue = loadCloseBtn;

            SerializedProperty slotsProp = so.FindProperty("_loadSlots");
            slotsProp.arraySize = loadCards.Length;
            for (int i = 0; i < loadCards.Length; i++)
            {
                SerializedProperty el = slotsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Root").objectReferenceValue = loadCards[i].Root;
                el.FindPropertyRelative("SlotTitleText").objectReferenceValue = loadCards[i].SlotTitleText;
                el.FindPropertyRelative("SlotInfoText").objectReferenceValue = loadCards[i].SlotInfoText;
                el.FindPropertyRelative("LoadButton").objectReferenceValue = loadCards[i].LoadButton;
                el.FindPropertyRelative("DeleteButton").objectReferenceValue = loadCards[i].DeleteButton;
            }

            so.FindProperty("_creditsOverlayRoot").objectReferenceValue = creditsOverlay;
            so.FindProperty("_creditsCloseButton").objectReferenceValue = creditsCloseBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Button CreateMainMenuButton(
            Transform parent,
            string name,
            string label,
            bool hasSubtitle,
            bool hasGoldGlow,
            UIRusticArtGenerator.ArtBundle art,
            out Image bgImage,
            out GameObject goldGlowObj,
            out TextMeshProUGUI subtitleTxt)
        {
            GameObject plank = CreateSlicedImage(name, parent, art.WoodPlank, Color.white);
            plank.GetComponent<RectTransform>().sizeDelta = new Vector2(334f, 68f);
            bgImage = plank.GetComponent<Image>();

            goldGlowObj = null;
            if (hasGoldGlow)
            {
                goldGlowObj = CreateSlicedImage("GoldGlow", plank.transform, art.SlotSelectedGold, UITheme.SlotSelectedGold);
                SetRect(goldGlowObj.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
                goldGlowObj.GetComponent<Image>().raycastTarget = false;
            }

            AddFourCornerBrackets(plank.transform, art.CornerBracketTL, 22f, 2f);

            Button btn = plank.AddComponent<Button>();
            btn.targetGraphic = bgImage;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 242, 214, 255);
            cb.pressedColor = new Color32(215, 195, 168, 255);
            cb.disabledColor = new Color32(150, 135, 118, 220);
            btn.colors = cb;

            if (hasSubtitle)
            {
                TextMeshProUGUI title = CreateTMP("Label", plank.transform, label, 26f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
                SetRect(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-24f, 34f));
                AddDarkShadow(title.gameObject);
                title.raycastTarget = false;

                subtitleTxt = CreateTMP("Subtitle", plank.transform, "Kayıtlı Oyun Yok", 14.5f, FontStyles.Bold, UITheme.TextMutedOnDark, TextAlignmentOptions.Center);
                SetRect(subtitleTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-24f, 22f));
                AddDarkShadow(subtitleTxt.gameObject);
                subtitleTxt.raycastTarget = false;
            }
            else
            {
                TextMeshProUGUI title = CreateTMP("Label", plank.transform, label, 26f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
                SetRect(title.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f));
                AddDarkShadow(title.gameObject);
                title.raycastTarget = false;
                subtitleTxt = null;
            }

            return btn;
        }

        private static void BuildLoadOverlay(
            Transform parent,
            UIRusticArtGenerator.ArtBundle art,
            out GameObject overlayRoot,
            out Button closeBtn,
            out MainMenuUI.LoadSlotCardRefs[] cards)
        {
            overlayRoot = CreateSimpleImage("LoadGameOverlay", parent, null, new Color32(12, 8, 5, 185));
            SetRect(overlayRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject frame = CreateSlicedImage("LoadFrame", overlayRoot.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 520f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 40f, 3f);

            GameObject header = CreateSlicedImage("HeaderSign", frame.transform, art.WoodPlank, Color.white);
            SetRect(header.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(360f, 68f));
            TextMeshProUGUI hTxt = CreateTMP("Title", header.transform, "OYUNU YÜKLE", 31f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(hTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(hTxt.gameObject);

            GameObject closeGo = CreateSimpleImage("CloseBtn", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeGo.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(50f, 50f));
            closeBtn = closeGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeGo.GetComponent<Image>();

            GameObject parchment = CreateSlicedImage("Parchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(-56f, -96f));

            GameObject list = new GameObject("SlotsStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            list.transform.SetParent(parchment.transform, false);
            SetRect(list.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-44f, -44f));
            VerticalLayoutGroup vlg = list.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 16f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;

            cards = new MainMenuUI.LoadSlotCardRefs[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject row = CreateSlicedImage($"SaveSlot_{i + 1}", list.transform, art.WoodPlank, Color.white);
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 108f);

                TextMeshProUGUI titleTxt = CreateTMP("SlotTitle", row.transform, $"Kayıt Slotu {i + 1}", 22f, FontStyles.Bold, UITheme.SlotSelectedGold, TextAlignmentOptions.Left);
                SetRect(titleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -12f), new Vector2(260f, 30f));
                AddDarkShadow(titleTxt.gameObject);

                TextMeshProUGUI infoTxt = CreateTMP("SlotInfo", row.transform, "Boş Kayıt Slotu", 16.5f, FontStyles.Normal, UITheme.TextOnDark, TextAlignmentOptions.Left);
                SetRect(infoTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 14f), new Vector2(300f, 48f));
                AddDarkShadow(infoTxt.gameObject);

                Button loadBtn = CreateOverlayActionBtn(row.transform, "Btn_Load", "Yükle", new Vector2(-126f, 0f), 110f, art);
                Button delBtn = CreateOverlayActionBtn(row.transform, "Btn_Delete", "Sil", new Vector2(-22f, 0f), 88f, art);

                cards[i] = new MainMenuUI.LoadSlotCardRefs
                {
                    Root = row,
                    SlotTitleText = titleTxt,
                    SlotInfoText = infoTxt,
                    LoadButton = loadBtn,
                    DeleteButton = delBtn
                };
            }

            overlayRoot.SetActive(false);
        }

        private static void BuildCreditsOverlay(
            Transform parent,
            UIRusticArtGenerator.ArtBundle art,
            out GameObject overlayRoot,
            out Button closeBtn)
        {
            overlayRoot = CreateSimpleImage("CreditsOverlay", parent, null, new Color32(12, 8, 5, 185));
            SetRect(overlayRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject frame = CreateSlicedImage("CreditsFrame", overlayRoot.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 420f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 38f, 3f);

            GameObject header = CreateSlicedImage("HeaderSign", frame.transform, art.WoodPlank, Color.white);
            SetRect(header.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(320f, 66f));
            TextMeshProUGUI hTxt = CreateTMP("Title", header.transform, "YAPIMCILAR", 30f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(hTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(hTxt.gameObject);

            GameObject parchment = CreateSlicedImage("Parchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(-56f, -96f));
            AddFourFlourishes(parchment.transform, art.ParchmentFlourishTL, 42f, 8f);

            TextMeshProUGUI body = CreateTMP(
                "CreditsBody",
                parchment.transform,
                "Valley of Legacy Geliştirme Ekibi\n\n" +
                "• Faruk\n" +
                "• Tamer\n" +
                "• Mustafa Ekmen\n\n" +
                "Cozy Rustic Farm Engine • Unity 6",
                22f,
                FontStyles.Bold,
                UITheme.TextOnParchment,
                TextAlignmentOptions.Center);
            SetRect(body.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(-48f, -90f));

            GameObject closeGo = CreateSlicedImage("Btn_CloseCredits", parchment.transform, art.WoodPlank, Color.white);
            SetRect(closeGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(180f, 50f));
            closeBtn = closeGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeGo.GetComponent<Image>();
            TextMeshProUGUI cTxt = CreateTMP("Label", closeGo.transform, "Kapat", 22f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(cTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(cTxt.gameObject);
            cTxt.raycastTarget = false;

            overlayRoot.SetActive(false);
        }

        private static Button CreateOverlayActionBtn(Transform parent, string name, string label, Vector2 rightPos, float width, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject go = CreateSlicedImage(name, parent, art.DarkKeycap, Color.white);
            SetRect(go.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), rightPos, new Vector2(width, 46f));
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            TextMeshProUGUI txt = CreateTMP("Label", go.transform, label, 19f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1.5f), Vector2.zero);
            AddDarkShadow(txt.gameObject);
            txt.raycastTarget = false;
            return btn;
        }

        private static void EnsureBuildSettingsScenes()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(MainMenuScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(MainMenuScenePath, true));
            }
            if (File.Exists(MainScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(MainScenePath, true));
            }

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing != null &&
                    existing.path != MainMenuScenePath &&
                    existing.path != MainScenePath)
                {
                    scenes.Add(existing);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        #region Shared Helpers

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
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void AddFourFlourishes(Transform parent, Sprite flourishTL, float size, float inset)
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

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        #endregion
    }
}
#endif
