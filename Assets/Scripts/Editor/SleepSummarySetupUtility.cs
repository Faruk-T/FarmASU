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
    /// Builds Assets/Prefabs/UI/SleepSummaryUI.prefab ("GÜNÜN ÖZETİ") matching the Cozy Rustic Farm
    /// mockup 1:1 and wires it into the active scene's Canvas.
    /// </summary>
    public static class SleepSummarySetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/SleepSummaryUI.prefab";

        [MenuItem("Valley of Legacy/UI/Setup Sleep Summary (Günün Özeti) & Prefab")]
        public static void SetupSleepSummaryAndPrefab()
        {
            if (!Directory.Exists(PrefabsFolder))
            {
                Directory.CreateDirectory(PrefabsFolder);
            }

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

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

            GameObject sleepPrefab = BuildSleepSummaryPrefab(art);
            InstantiateOrReplace(sleepPrefab, canvasTransform, "SleepSummaryUI");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[SleepSummarySetup] SleepSummaryUI.prefab ('GÜNÜN ÖZETİ') created in Assets/Prefabs/UI/ and added to active scene!");
        }

        [MenuItem("Valley of Legacy/UI/Toggle Günün Özeti Preview (Edit Mode)")]
        public static void ToggleSleepSummaryPreviewInEditor()
        {
            SleepSummaryUI sleep = Object.FindAnyObjectByType<SleepSummaryUI>(FindObjectsInactive.Include);
            if (sleep == null)
            {
                Debug.LogWarning("[SleepSummarySetup] SleepSummaryUI not found in active scene. Run 'Setup Sleep Summary (Günün Özeti) & Prefab' first.");
                return;
            }

            Transform backdrop = sleep.transform.Find("WindowBackdrop");
            if (backdrop != null)
            {
                Undo.RecordObject(backdrop.gameObject, "Toggle Günün Özeti Preview");
                backdrop.gameObject.SetActive(!backdrop.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        private static GameObject BuildSleepSummaryPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("SleepSummaryUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Dimmed / Sleep Fade Backdrop
            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(12, 8, 5, 195));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CanvasGroup fadeGroup = backdrop.AddComponent<CanvasGroup>();

            // Tall Vertical Dark-Oak Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 650f));
            CanvasGroup cardGroup = frame.AddComponent<CanvasGroup>();
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 42f, 3f);

            // Top Header Sign ("GÜNÜN ÖZETİ" + Crescent Moon & Cloud Icon)
            GameObject headerSign = CreateSlicedImage("HeaderSign_GununOzeti", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(404f, 72f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "GÜNÜN ÖZETİ", 33f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-22f, 0f), Vector2.zero);
            AddDarkShadow(headerTxt.gameObject);

            GameObject moonCloudObj = CreateSimpleImage("MoonCloudIcon", headerSign.transform, art.MoonCloudIcon, Color.white);
            SetRect(moonCloudObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-30f, 2f), new Vector2(46f, 46f));

            // Top-Right Red Close Button ('X')
            GameObject closeBtnObj = CreateSimpleImage("CloseButton", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeBtnObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(52f, 52f));
            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnObj.GetComponent<Image>();

            // Inner Parchment Sheet
            GameObject parchment = CreateSlicedImage("SummaryParchmentSheet", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(464f, 522f));

            // Corner Ornaments matching mockup: Top-Left Moon, Top-Right Moon, Bottom-Left Leaf, Bottom-Right Moon
            AddCornerOrnament(parchment.transform, "MoonCorner_TL", art.MoonFlourishIcon, new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector3(1f, 1f, 1f), 44f);
            AddCornerOrnament(parchment.transform, "MoonCorner_TR", art.MoonFlourishIcon, new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector3(-1f, 1f, 1f), 44f);
            AddCornerOrnament(parchment.transform, "LeafCorner_BL", art.ParchmentFlourishTL, new Vector2(0f, 0f), new Vector2(10f, 10f), new Vector3(1f, -1f, 1f), 48f);
            AddCornerOrnament(parchment.transform, "MoonCorner_BR", art.MoonFlourishIcon, new Vector2(1f, 0f), new Vector2(-10f, 10f), new Vector3(-1f, -1f, 1f), 44f);

            // Title: "Gün 4 Tamamlandı"
            TextMeshProUGUI dayCompletedTxt = CreateTMP("DayCompletedTitle", parchment.transform, "Gün 4 Tamamlandı", 30f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(dayCompletedTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(-90f, 42f));

            // Thin divider under title
            GameObject topDiv = CreateSimpleImage("TopDivider", parchment.transform, null, UITheme.ParchmentDivider);
            SetRect(topDiv.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -86f), new Vector2(-72f, 2f));

            // 4 Summary Rows matching mockup
            BuildSummaryRow(parchment.transform, "Row_Crops", art.CropGrowthIcon, "Büyüyen Ekinler", "+8", UITheme.TextOnParchment, -130f, out TextMeshProUGUI cropsValTxt);
            BuildSummaryRow(parchment.transform, "Row_Earned", art.GoldCoinIcon, "Kazanılan Altın", "+350$", UITheme.LeafGreen, -196f, out TextMeshProUGUI earnedValTxt);
            BuildSummaryRow(parchment.transform, "Row_Spent", art.ShoppingBagIcon, "Harcanan Altın", "-120$", UITheme.WarningRed, -262f, out TextMeshProUGUI spentValTxt);

            GameObject midDiv = CreateSimpleImage("MidDivider", parchment.transform, null, UITheme.ParchmentDivider);
            SetRect(midDiv.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -304f), new Vector2(-72f, 2f));

            BuildSummaryRow(parchment.transform, "Row_Net", art.GoldCoinIcon, "Toplam Net Gelir", "+230$", UITheme.TextOnParchment, -342f, out TextMeshProUGUI netValTxt);

            GameObject botDiv = CreateSimpleImage("BottomDivider", parchment.transform, null, UITheme.ParchmentDivider);
            SetRect(botDiv.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -396f), new Vector2(-120f, 2f));

            // Bottom Action Button: "Yeni Güne Başla"
            GameObject btnGo = CreateSlicedImage("Btn_StartNewDay", parchment.transform, art.WoodPlank, Color.white);
            SetRect(btnGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(302f, 64f));
            AddFourCornerBrackets(btnGo.transform, art.CornerBracketTL, 22f, 2f);

            Button startBtn = btnGo.AddComponent<Button>();
            startBtn.targetGraphic = btnGo.GetComponent<Image>();
            ColorBlock cb = startBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 242, 214, 255);
            cb.pressedColor = new Color32(215, 195, 168, 255);
            startBtn.colors = cb;

            TextMeshProUGUI btnTxt = CreateTMP("Label", btnGo.transform, "Yeni Güne Başla", 25f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(btnTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, 0f));
            AddDarkShadow(btnTxt.gameObject);
            btnTxt.raycastTarget = false;

            // Hidden initially until sleep / [N] triggers it
            backdrop.SetActive(false);

            SleepSummaryUI ctrl = root.AddComponent<SleepSummaryUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_fadeBackdropGroup").objectReferenceValue = fadeGroup;
            so.FindProperty("_cardGroup").objectReferenceValue = cardGroup;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("_startNewDayButton").objectReferenceValue = startBtn;

            so.FindProperty("_dayCompletedText").objectReferenceValue = dayCompletedTxt;
            so.FindProperty("_growingCropsValueText").objectReferenceValue = cropsValTxt;
            so.FindProperty("_earnedGoldValueText").objectReferenceValue = earnedValTxt;
            so.FindProperty("_spentGoldValueText").objectReferenceValue = spentValTxt;
            so.FindProperty("_netGoldValueText").objectReferenceValue = netValTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildSummaryRow(
            Transform parent,
            string name,
            Sprite icon,
            string label,
            string defaultVal,
            Color valColor,
            float yFromTop,
            out TextMeshProUGUI valueText)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            SetRect(row.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, yFromTop), new Vector2(-68f, 48f));

            GameObject iconObj = CreateSimpleImage("RowIcon", row.transform, icon, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(40f, 40f));

            TextMeshProUGUI lbl = CreateTMP("Label", row.transform, label, 23f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(-150f, 0f));

            valueText = CreateTMP("ValueText", row.transform, defaultVal, 24f, FontStyles.Bold, valColor, TextAlignmentOptions.Right);
            SetRect(valueText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(104f, 0f));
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
