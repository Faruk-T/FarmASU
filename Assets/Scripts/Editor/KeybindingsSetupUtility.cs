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
    /// Builds Assets/Prefabs/UI/KeybindingsModalUI.prefab ("KONTROLLERİ DEĞİŞTİR") matching the
    /// Cozy Rustic Farm 2-column 22-action keybindings mockup 1:1 and wires it into the active scene.
    /// </summary>
    public static class KeybindingsSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/KeybindingsModalUI.prefab";

        private struct EntrySpec
        {
            public KeybindingsModalUI.BindActionId ActionId;
            public string Label;
            public string DefaultToken;
        }

        private static readonly EntrySpec[] LeftColumnEntries =
        {
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.MoveForward, Label = "İleri", DefaultToken = "W" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.MoveBack, Label = "Geri", DefaultToken = "S" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.MoveRight, Label = "Sağ", DefaultToken = "D" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.MoveLeft, Label = "Sol", DefaultToken = "A" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Interact, Label = "Etkileşim", DefaultToken = "E" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Jump, Label = "Zıpla", DefaultToken = "Space" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Sprint, Label = "Koş", DefaultToken = "LeftShift" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Dodge, Label = "Yuvarlan/Atıl", DefaultToken = "LeftCtrl" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Inventory, Label = "Envanter", DefaultToken = "Tab" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Map, Label = "Harita", DefaultToken = "M" }
        };

        private static readonly EntrySpec[] RightColumnEntries =
        {
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.PrimaryAction, Label = "Alet/Eylem", DefaultToken = "Mouse0" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.SecondaryAction, Label = "Alternatif Eylem", DefaultToken = "Mouse1" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar1, Label = "Hızlı Slot 1", DefaultToken = "Digit1" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar2, Label = "Hızlı Slot 2", DefaultToken = "Digit2" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar3, Label = "Hızlı Slot 3", DefaultToken = "Digit3" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar4, Label = "Hızlı Slot 4", DefaultToken = "Digit4" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar5, Label = "Hızlı Slot 5", DefaultToken = "Digit5" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar6, Label = "Hızlı Slot 6", DefaultToken = "Digit6" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar7, Label = "Hızlı Slot 7", DefaultToken = "Digit7" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Hotbar8, Label = "Hızlı Slot 8", DefaultToken = "Digit8" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.BuildMode, Label = "İnşa Modu", DefaultToken = "B" },
            new EntrySpec { ActionId = KeybindingsModalUI.BindActionId.Pause, Label = "Duraklat", DefaultToken = "Escape" }
        };

        [MenuItem("Valley of Legacy/UI/Setup Keybindings Modal (Kontrolleri Değiştir) & Prefab")]
        public static void SetupKeybindingsModalAndPrefab()
        {
            if (!Directory.Exists(PrefabsFolder))
            {
                Directory.CreateDirectory(PrefabsFolder);
            }

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

            BuildAndInstantiate(art, canvasTransform);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[KeybindingsSetup] KeybindingsModalUI.prefab ('KONTROLLERİ DEĞİŞTİR') created in Assets/Prefabs/UI/ and added to active scene!");
        }

        [MenuItem("Valley of Legacy/UI/Toggle Kontrolleri Değiştir Preview (Edit Mode)")]
        public static void ToggleKeybindingsPreviewInEditor()
        {
            KeybindingsModalUI kb = Object.FindAnyObjectByType<KeybindingsModalUI>(FindObjectsInactive.Include);
            if (kb == null)
            {
                Debug.LogWarning("[KeybindingsSetup] KeybindingsModalUI not found in active scene. Run 'Setup Keybindings Modal' first.");
                return;
            }

            Transform backdrop = kb.transform.Find("WindowBackdrop");
            if (backdrop != null)
            {
                Undo.RecordObject(backdrop.gameObject, "Toggle Kontrolleri Değiştir Preview");
                backdrop.gameObject.SetActive(!backdrop.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        public static GameObject BuildAndInstantiate(UIRusticArtGenerator.ArtBundle art, Transform canvasTransform)
        {
            GameObject prefab = BuildKeybindingsPrefab(art);
            GameObject existing = GameObject.Find("KeybindingsModalUI");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, canvasTransform) as GameObject;
            if (inst != null)
            {
                inst.name = "KeybindingsModalUI";
                inst.transform.SetAsLastSibling();
                Undo.RegisterCreatedObjectUndo(inst, "Instantiate KeybindingsModalUI");
            }
            return inst;
        }

        private static GameObject BuildKeybindingsPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("KeybindingsModalUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(14, 9, 5, 178));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Outer Dark-Oak Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(1140f, 706f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 44f, 3f);

            // Top Header Sign ("KONTROLLERİ DEĞİŞTİR" + Gamepad Icon)
            GameObject headerSign = CreateSlicedImage("HeaderSign_Kontroller", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(490f, 74f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "KONTROLLERİ DEĞİŞTİR", 31f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-24f, 0f), Vector2.zero);
            AddDarkShadow(headerTxt.gameObject);

            GameObject padObj = CreateSimpleImage("GamepadIcon", headerSign.transform, art.GamepadIcon, Color.white);
            SetRect(padObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(48f, 48f));

            // Top-Right Red Close Button ('X')
            GameObject closeBtnObj = CreateSimpleImage("CloseButton", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeBtnObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(52f, 52f));
            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnObj.GetComponent<Image>();

            // Inner Parchment Sheet
            GameObject parchment = CreateSlicedImage("KeybindsParchmentSheet", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(1036f, 566f));

            AddCornerOrnament(parchment.transform, "MoonCorner_TL", art.MoonFlourishIcon, new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector3(1f, 1f, 1f), 44f);
            AddCornerOrnament(parchment.transform, "MoonCorner_TR", art.MoonFlourishIcon, new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector3(-1f, 1f, 1f), 44f);
            AddCornerOrnament(parchment.transform, "LeafCorner_BL", art.ParchmentFlourishTL, new Vector2(0f, 0f), new Vector2(10f, 10f), new Vector3(1f, -1f, 1f), 48f);
            AddCornerOrnament(parchment.transform, "MoonCorner_BR", art.MoonFlourishIcon, new Vector2(1f, 0f), new Vector2(-10f, 10f), new Vector3(-1f, -1f, 1f), 44f);

            // Left Column (10 rows)
            GameObject leftCol = CreateColumnContainer("LeftColumn", parchment.transform, new Vector2(-240f, 0f), new Vector2(440f, 520f), spacing: 9f);
            // Right Column (12 rows)
            GameObject rightCol = CreateColumnContainer("RightColumn", parchment.transform, new Vector2(236f, 0f), new Vector2(468f, 528f), spacing: 5f);

            List<KeybindingsModalUI.BindingRowRefs> allRowRefs = new List<KeybindingsModalUI.BindingRowRefs>();

            foreach (EntrySpec spec in LeftColumnEntries)
            {
                allRowRefs.Add(CreateKeybindRow(leftCol.transform, spec, 344f, 43f, 80f, art));
            }

            foreach (EntrySpec spec in RightColumnEntries)
            {
                allRowRefs.Add(CreateKeybindRow(rightCol.transform, spec, 360f, 38f, 92f, art));
            }

            // Bottom Docked Action Buttons ("Varsayılana Dön" | "Geri")
            Button resetBtn = BuildBottomButton(frame.transform, "Btn_VarsayilanaDon", "Varsayılana Dön", new Vector2(-148f, 8f), 258f, art);
            Button backBtn = BuildBottomButton(frame.transform, "Btn_Geri", "Geri", new Vector2(148f, 8f), 232f, art);

            backdrop.SetActive(false);

            KeybindingsModalUI ctrl = root.AddComponent<KeybindingsModalUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("_resetDefaultsButton").objectReferenceValue = resetBtn;
            so.FindProperty("_backButton").objectReferenceValue = backBtn;

            SerializedProperty rowsProp = so.FindProperty("_rows");
            rowsProp.arraySize = allRowRefs.Count;
            for (int i = 0; i < allRowRefs.Count; i++)
            {
                SerializedProperty el = rowsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("ActionId").enumValueIndex = (int)allRowRefs[i].ActionId;
                el.FindPropertyRelative("ActionLabel").stringValue = allRowRefs[i].ActionLabel;
                el.FindPropertyRelative("DefaultBindingToken").stringValue = allRowRefs[i].DefaultBindingToken;
                el.FindPropertyRelative("KeyButton").objectReferenceValue = allRowRefs[i].KeyButton;
                el.FindPropertyRelative("KeyText").objectReferenceValue = allRowRefs[i].KeyText;
                el.FindPropertyRelative("KeyBackground").objectReferenceValue = allRowRefs[i].KeyBackground;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateColumnContainer(string name, Transform parent, Vector2 anchoredPos, Vector2 size, float spacing)
        {
            GameObject col = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            col.transform.SetParent(parent, false);
            SetRect(col.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size);

            VerticalLayoutGroup vlg = col.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
            return col;
        }

        private static KeybindingsModalUI.BindingRowRefs CreateKeybindRow(
            Transform parent,
            EntrySpec spec,
            float pillWidth,
            float rowHeight,
            float keycapWidth,
            UIRusticArtGenerator.ArtBundle art)
        {
            GameObject row = new GameObject($"Row_{spec.ActionId}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(pillWidth + keycapWidth + 10f, rowHeight);

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            // Left Carved Wood Action Pill
            GameObject pill = CreateSlicedImage("ActionPlank", row.transform, art.WoodPlank, Color.white);
            pill.GetComponent<RectTransform>().sizeDelta = new Vector2(pillWidth, rowHeight);
            AddFourCornerBrackets(pill.transform, art.CornerBracketTL, 14f, 1.5f);

            TextMeshProUGUI actionTxt = CreateTMP("Label", pill.transform, spec.Label, 19.5f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(actionTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-18f, 0f));
            AddDarkShadow(actionTxt.gameObject);
            actionTxt.raycastTarget = false;

            // Right Dark 3D Keycap Button
            GameObject keycap = CreateSlicedImage("KeycapBtn", row.transform, art.DarkKeycap, Color.white);
            keycap.GetComponent<RectTransform>().sizeDelta = new Vector2(keycapWidth, rowHeight);
            Image keyBg = keycap.GetComponent<Image>();
            Button keyBtn = keycap.AddComponent<Button>();
            keyBtn.targetGraphic = keyBg;

            string display = KeybindingsModalUI.FormatTokenDisplay(spec.DefaultToken);
            TextMeshProUGUI keyTxt = CreateTMP("KeyText", keycap.transform, display, 17.5f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(keyTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1.5f), new Vector2(-8f, 0f));
            AddDarkShadow(keyTxt.gameObject);
            keyTxt.raycastTarget = false;

            return new KeybindingsModalUI.BindingRowRefs
            {
                ActionId = spec.ActionId,
                ActionLabel = spec.Label,
                DefaultBindingToken = spec.DefaultToken,
                KeyButton = keyBtn,
                KeyText = keyTxt,
                KeyBackground = keyBg
            };
        }

        private static Button BuildBottomButton(Transform parent, string name, string label, Vector2 anchoredPos, float width, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject go = CreateSlicedImage(name, parent, art.WoodPlank, Color.white);
            SetRect(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), anchoredPos, new Vector2(width, 54f));
            AddFourCornerBrackets(go.transform, art.CornerBracketTL, 20f, 2f);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            TextMeshProUGUI txt = CreateTMP("Label", go.transform, label, 23f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-16f, 0f));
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
            outline.effectDistance = new Vector2(1.5f, -1.5f);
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
