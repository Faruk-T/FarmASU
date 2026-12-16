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
    /// Builds PauseButtonHUD.prefab and PauseMenuUI.prefab ("DURAKLATILDI") under Assets/Prefabs/UI/
    /// matching the Cozy Rustic Farm mockups 1:1 and wires them into the active scene.
    /// </summary>
    public static class PauseMenuSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PauseBtnPrefabPath = "Assets/Prefabs/UI/PauseButtonHUD.prefab";
        private const string PauseMenuPrefabPath = "Assets/Prefabs/UI/PauseMenuUI.prefab";

        [MenuItem("Valley of Legacy/UI/Setup Pause Button & Menu (Duraklatıldı)")]
        public static void SetupPauseButtonAndMenu()
        {
            if (!Directory.Exists(PrefabsFolder))
            {
                Directory.CreateDirectory(PrefabsFolder);
            }

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

            // Ensure UIManager exists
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

            // PC game UX: Pause menu opens with [Esc], so remove any on-screen mobile PauseButtonHUD
            GameObject existingPauseBtn = GameObject.Find("PauseButtonHUD");
            if (existingPauseBtn != null)
            {
                Object.DestroyImmediate(existingPauseBtn);
            }

            GameObject pauseMenuPrefab = BuildPauseMenuPrefab(art);
            GameObject pauseMenuInst = InstantiateOrReplace(pauseMenuPrefab, canvasTransform, "PauseMenuUI");

            // Ensure SettingsUI renders above PauseMenuUI when opened from Pause -> Ayarlar
            SettingsUI settings = Object.FindAnyObjectByType<SettingsUI>(FindObjectsInactive.Include);
            if (settings != null && pauseMenuInst != null)
            {
                settings.transform.SetAsLastSibling();
            }

            // Ensure ClockAndGoldHUD is on Top-Left (24, -24) and ToastNotificationUI below it (24, -252)
            // so PauseButtonHUD stays cleanly alone on Top-Right (-24, -24).
            AlignLeftColumnHUD();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[PauseMenuSetup] PauseButtonHUD.prefab & PauseMenuUI.prefab ('DURAKLATILDI') created in Assets/Prefabs/UI/ and linked in active scene!");
        }

        private static void AlignLeftColumnHUD()
        {
            ClockAndGoldHUD clock = Object.FindAnyObjectByType<ClockAndGoldHUD>(FindObjectsInactive.Include);
            if (clock != null)
            {
                RectTransform crt = clock.GetComponent<RectTransform>();
                Undo.RecordObject(crt, "Move ClockAndGoldHUD Top-Left");
                SetRect(crt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(304f, 212f));
                EditorUtility.SetDirty(crt);
            }

            ToastNotificationUI toast = Object.FindAnyObjectByType<ToastNotificationUI>(FindObjectsInactive.Include);
            if (toast != null)
            {
                RectTransform trt = toast.GetComponent<RectTransform>();
                Undo.RecordObject(trt, "Move ToastNotificationUI Below Clock");
                SetRect(trt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -252f), new Vector2(410f, 240f));
                EditorUtility.SetDirty(trt);
            }

            GameObject clockPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/ClockAndGoldHUD.prefab");
            if (clockPrefab != null)
            {
                SetRect(clockPrefab.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(304f, 212f));
                EditorUtility.SetDirty(clockPrefab);
            }

            GameObject toastPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/ToastNotificationUI.prefab");
            if (toastPrefab != null)
            {
                SetRect(toastPrefab.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -252f), new Vector2(410f, 240f));
                EditorUtility.SetDirty(toastPrefab);
            }
        }

        [MenuItem("Valley of Legacy/UI/Toggle Duraklatıldı Window Preview (Edit Mode)")]
        public static void TogglePauseMenuPreviewInEditor()
        {
            PauseMenuUI pause = Object.FindAnyObjectByType<PauseMenuUI>(FindObjectsInactive.Include);
            if (pause == null)
            {
                Debug.LogWarning("[PauseMenuSetup] PauseMenuUI not found in active scene. Run 'Setup Pause Button & Menu (Duraklatıldı)' first.");
                return;
            }

            Transform backdrop = pause.transform.Find("WindowBackdrop");
            if (backdrop != null)
            {
                Undo.RecordObject(backdrop.gameObject, "Toggle Duraklatıldı Preview");
                backdrop.gameObject.SetActive(!backdrop.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        private static GameObject BuildPauseButtonPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("PauseButtonHUD", typeof(RectTransform), typeof(CanvasGroup));
            RectTransform rt = root.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(82f, 82f));

            GameObject circleImgGo = CreateSimpleImage("CircleButtonGraphic", root.transform, art.PauseCircleButton, Color.white);
            SetRect(circleImgGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // 4 golden brass corner brackets framing the circular wooden pause button
            AddFourCornerBrackets(root.transform, art.CornerBracketTL, 24f, 0f);

            Button btn = root.AddComponent<Button>();
            btn.targetGraphic = circleImgGo.GetComponent<Image>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 242, 214, 255);
            cb.pressedColor = new Color32(215, 195, 168, 255);
            btn.colors = cb;

            PauseButtonHUD ctrl = root.AddComponent<PauseButtonHUD>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_button").objectReferenceValue = btn;
            so.FindProperty("_canvasGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PauseBtnPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildPauseMenuPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("PauseMenuUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Dimmed backdrop
            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(14, 9, 5, 172));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Tall Vertical Dark-Oak Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 650f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 42f, 3f);

            // Top Header Sign ("DURAKLATILDI" + Hourglass Icon)
            GameObject headerSign = CreateSlicedImage("HeaderSign_Duraklatildi", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(390f, 72f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "DURAKLATILDI", 33f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-18f, 0f), Vector2.zero);
            AddDarkShadow(headerTxt.gameObject);

            GameObject hourglassObj = CreateSimpleImage("HourglassIcon", headerSign.transform, art.HourglassIcon, Color.white);
            SetRect(hourglassObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(46f, 46f));

            // Top-Right Red Close Button ('X')
            GameObject closeBtnObj = CreateSimpleImage("CloseButton", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeBtnObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(52f, 52f));
            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnObj.GetComponent<Image>();

            // Inner Parchment Sheet + 4 Botanical Flourishes
            GameObject parchment = CreateSlicedImage("PauseParchmentSheet", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(464f, 522f));
            AddFourParchmentFlourishes(parchment.transform, art.ParchmentFlourishTL, 46f, 10f);

            // Vertical Button Stack (5 buttons matching mockup order & icons)
            GameObject stack = new GameObject("ButtonsStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stack.transform.SetParent(parchment.transform, false);
            SetRect(stack.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-80f, -86f));

            VerticalLayoutGroup vlg = stack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            Button resumeBtn = CreatePauseMenuButton(stack.transform, "Btn_Resume", "Oyuna Devam Et", null, art);
            Button saveBtn = CreatePauseMenuButton(stack.transform, "Btn_Save", "Oyunu Kaydet", art.FloppyDiskIcon, art);
            Button loadBtn = CreatePauseMenuButton(stack.transform, "Btn_Load", "Oyun Yükle", null, art);
            Button settingsBtn = CreatePauseMenuButton(stack.transform, "Btn_Settings", "Ayarlar", art.GearIcon, art);
            Button mainMenuBtn = CreatePauseMenuButton(stack.transform, "Btn_MainMenu", "Ana Menüye Dön", null, art);

            // Confirmation Dialog for "Ana Menüye Dön"
            BuildReturnConfirmDialog(backdrop.transform, art, out GameObject confirmRoot, out Button yesBtn, out Button cancelBtn);

            // Hidden initially until [Esc] or PauseButtonHUD is clicked
            backdrop.SetActive(false);

            PauseMenuUI ctrl = root.AddComponent<PauseMenuUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("_resumeButton").objectReferenceValue = resumeBtn;
            so.FindProperty("_saveButton").objectReferenceValue = saveBtn;
            so.FindProperty("_loadButton").objectReferenceValue = loadBtn;
            so.FindProperty("_settingsButton").objectReferenceValue = settingsBtn;
            so.FindProperty("_mainMenuButton").objectReferenceValue = mainMenuBtn;
            so.FindProperty("_confirmDialogRoot").objectReferenceValue = confirmRoot;
            so.FindProperty("_confirmYesButton").objectReferenceValue = yesBtn;
            so.FindProperty("_confirmCancelButton").objectReferenceValue = cancelBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PauseMenuPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Button CreatePauseMenuButton(Transform parent, string name, string label, Sprite rightIcon, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject plank = CreateSlicedImage(name, parent, art.WoodPlank, Color.white);
            plank.GetComponent<RectTransform>().sizeDelta = new Vector2(344f, 66f);

            Button btn = plank.AddComponent<Button>();
            btn.targetGraphic = plank.GetComponent<Image>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 242, 214, 255);
            cb.pressedColor = new Color32(215, 195, 168, 255);
            btn.colors = cb;

            AddFourCornerBrackets(plank.transform, art.CornerBracketTL, 22f, 2f);

            if (rightIcon != null)
            {
                GameObject row = new GameObject("ContentRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(plank.transform, false);
                SetRect(row.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-36f, -10f));

                HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 10f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;

                TextMeshProUGUI txt = CreateTMP("Label", row.transform, label, 25f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
                txt.rectTransform.sizeDelta = new Vector2(Mathf.Min(230f, label.Length * 16f + 22f), 44f);
                AddDarkShadow(txt.gameObject);
                txt.raycastTarget = false;

                GameObject iconGo = CreateSimpleImage("Icon", row.transform, rightIcon, Color.white);
                iconGo.GetComponent<RectTransform>().sizeDelta = new Vector2(32f, 32f);
                iconGo.GetComponent<Image>().raycastTarget = false;
            }
            else
            {
                TextMeshProUGUI txt = CreateTMP("Label", plank.transform, label, 25f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
                SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-28f, -8f));
                AddDarkShadow(txt.gameObject);
                txt.raycastTarget = false;
            }

            return btn;
        }

        private static void BuildReturnConfirmDialog(
            Transform parent,
            UIRusticArtGenerator.ArtBundle art,
            out GameObject dialogRoot,
            out Button yesBtn,
            out Button cancelBtn)
        {
            dialogRoot = CreateSimpleImage("ConfirmReturnDialog", parent, null, new Color32(10, 6, 3, 185));
            SetRect(dialogRoot.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject frame = CreateSlicedImage("DialogFrame", dialogRoot.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(480f, 250f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 36f, 2f);

            GameObject parchment = CreateSlicedImage("DialogParchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(436f, 206f));

            TextMeshProUGUI msg = CreateTMP(
                "ConfirmText",
                parchment.transform,
                "Kaydedilmemiş ilerleme kaybolabilir.\nAna menüye dönmek istiyor musunuz?",
                22f,
                FontStyles.Bold,
                UITheme.TextOnParchment,
                TextAlignmentOptions.Center);
            msg.textWrappingMode = TextWrappingModes.Normal;
            SetRect(msg.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(-40f, 94f));

            yesBtn = CreateSmallDialogButton(parchment.transform, "Btn_ConfirmYes", "Evet", new Vector2(-92f, 26f), art);
            cancelBtn = CreateSmallDialogButton(parchment.transform, "Btn_ConfirmCancel", "İptal", new Vector2(92f, 26f), art);

            dialogRoot.SetActive(false);
        }

        private static Button CreateSmallDialogButton(Transform parent, string name, string label, Vector2 anchoredPos, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject plank = CreateSlicedImage(name, parent, art.WoodPlank, Color.white);
            SetRect(plank.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchoredPos, new Vector2(156f, 52f));
            Button btn = plank.AddComponent<Button>();
            btn.targetGraphic = plank.GetComponent<Image>();

            TextMeshProUGUI txt = CreateTMP("Label", plank.transform, label, 22f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(txt.gameObject);
            txt.raycastTarget = false;
            return btn;
        }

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

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        private static GameObject InstantiateOrReplace(GameObject prefab, Transform parent, string name)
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
            return inst;
        }

        #endregion
    }
}
#endif
