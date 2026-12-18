#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Player;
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
    /// Builds all 7 Cozy Rustic Farm UI designs as independent prefabs under Assets/Prefabs/UI/,
    /// generates illustrated item definitions in ItemDatabase, and wires full interactivity in the active scene.
    /// </summary>
    public static class CoreHUDSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string UIItemsFolder = "Assets/ScriptableObjects/Definitions/UIItems";
        private const string ItemDatabasePath = "Assets/ScriptableObjects/Definitions/ItemDatabase.asset";

        private class GeneratedItems
        {
            public ItemDatabase Database;
            public ItemDefinition Pickaxe;
            public ItemDefinition WateringCan;
            public ItemDefinition Hoe;
            public ItemDefinition Axe;
            public ItemDefinition Scythe;
            public ItemDefinition SeedBag;
            public ItemDefinition MixedSeeds;
            public ItemDefinition SproutSeed;
            public ItemDefinition Wheat;
            public ItemDefinition Carrot;
        }

        [MenuItem("Valley of Legacy/UI/Setup Core HUD & Prefabs")]
        public static void SetupCoreHUDAndPrefabs()
        {
            EnsureDirectories();
            EnsureEventSystem();

            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            GeneratedItems items = EnsureFarmingItemsAndDatabase(art);

            Transform canvasTransform = EnsureMainHUDCanvas();

            // Clean up legacy HUD duplicates if present
            RemoveIfExists("Hotbar_Panel");
            RemoveIfExists("InteractionPrompt_Panel");

            // 1. UIManager
            GameObject uiManagerPrefab = BuildUIManagerPrefab();
            InstantiateOrReplaceInScene(uiManagerPrefab, null, "UIManager");

            // 2. ClockAndGoldHUD (Top-Right — Image 3)
            GameObject clockPrefab = BuildClockAndGoldPrefab(art);
            InstantiateOrReplaceInScene(clockPrefab, canvasTransform, "ClockAndGoldHUD");

            // 3. ToastNotificationUI (Top-Left Stacked Parchment Banners — Image 5)
            GameObject toastPrefab = BuildToastNotificationPrefab(art);
            InstantiateOrReplaceInScene(toastPrefab, canvasTransform, "ToastNotificationUI");

            // 4. HotbarHUD (Bottom-Center 8-Slot Wooden Bar — Image 6)
            GameObject hotbarPrefab = BuildHotbarHUDPrefab(art, items.Database);
            GameObject hotbarInstance = InstantiateOrReplaceInScene(hotbarPrefab, canvasTransform, "HotbarHUD");

            // 5. InteractionPromptUI (Above Hotbar "[E] Toprağı Sür" — Image 4)
            GameObject promptPrefab = BuildInteractionPromptPrefab(art);
            InstantiateOrReplaceInScene(promptPrefab, canvasTransform, "InteractionPromptUI");

            // 6. ControlsHintHUD (Bottom-Right 3 Wooden Planks — Image 2)
            GameObject hintsPrefab = BuildControlsHintPrefab(art);
            GameObject hintsInstance = InstantiateOrReplaceInScene(hintsPrefab, canvasTransform, "ControlsHintHUD");

            // 7. CropTooltipUI (World-Space Torn Parchment — Image 1)
            GameObject cropTooltipPrefab = BuildCropTooltipPrefab(art);
            InstantiateOrReplaceInScene(cropTooltipPrefab, null, "CropTooltipUI");

            // 8. InventoryScreenUI ("ÇANTA" Modal — Image 7)
            GameObject inventoryPrefab = BuildInventoryScreenPrefab(art, items.Database);
            GameObject inventoryInstance = InstantiateOrReplaceInScene(inventoryPrefab, canvasTransform, "InventoryScreenUI");

            // Cross-wire scene references cleanly
            if (hintsInstance != null && inventoryInstance != null)
            {
                SerializedObject hintsSo = new SerializedObject(hintsInstance.GetComponent<ControlsHintHUD>());
                hintsSo.FindProperty("_inventoryScreen").objectReferenceValue = inventoryInstance.GetComponent<InventoryScreenUI>();
                if (hotbarInstance != null)
                {
                    hintsSo.FindProperty("_hotbarController").objectReferenceValue = hotbarInstance.GetComponent<HotbarController>();
                }
                hintsSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (inventoryInstance != null && hotbarInstance != null)
            {
                SerializedObject invSo = new SerializedObject(inventoryInstance.GetComponent<InventoryScreenUI>());
                invSo.FindProperty("_hotbar").objectReferenceValue = hotbarInstance.GetComponent<HotbarController>();
                invSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // If in UI Sandbox scene (no PlayerController), spawn interactive demo rig + 3D plot + starter loadout
            SetupSandboxDemoRigIfNeeded(items);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CoreHUDSetup] All 7 Cozy Rustic Farm UI designs created as prefabs in Assets/Prefabs/UI/ and wired interactively!");
        }

        [MenuItem("Valley of Legacy/UI/Toggle Çanta Window Preview (Edit Mode)")]
        public static void ToggleInventoryPreviewInEditor()
        {
            InventoryScreenUI inv = Object.FindAnyObjectByType<InventoryScreenUI>(FindObjectsInactive.Include);
            if (inv == null)
            {
                Debug.LogWarning("[CoreHUDSetup] InventoryScreenUI not found in active scene. Run 'Setup Core HUD & Prefabs' first.");
                return;
            }

            Transform winRoot = inv.transform.Find("WindowBackdrop");
            if (winRoot != null)
            {
                Undo.RecordObject(winRoot.gameObject, "Toggle Çanta Preview");
                winRoot.gameObject.SetActive(!winRoot.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        #region Item Definitions & Database

        private static GeneratedItems EnsureFarmingItemsAndDatabase(UIRusticArtGenerator.ArtBundle art)
        {
            if (!Directory.Exists(UIItemsFolder))
            {
                Directory.CreateDirectory(UIItemsFolder);
            }

            GeneratedItems g = new GeneratedItems
            {
                Pickaxe = CreateOrUpdateItem("pickaxe", "Kazma", 1, art.PickaxeIcon, ItemCategory.Tool, "Kayaları ve madenleri kırmak için kullanılır.", 0),
                WateringCan = CreateOrUpdateItem("watering_can", "Sulama Kabı", 1, art.WateringCanIcon, ItemCategory.Tool, "Ekili tohumları ve büyüyen ekinleri sulamak için kullanılır.", 0),
                Hoe = CreateOrUpdateItem("hoe", "Çapa", 1, art.HoeIcon, ItemCategory.Tool, "Toprağı sürüp ekime hazır hale getirmek için kullanılır.", 0),
                Axe = CreateOrUpdateItem("axe", "Balta", 1, art.AxeIcon, ItemCategory.Tool, "Ağaçları kesmek ve odun toplamak için kullanılır.", 0),
                Scythe = CreateOrUpdateItem("scythe", "Tırpan", 1, art.ScytheIcon, ItemCategory.Tool, "Olgunlaşmış ekinleri ve yabani otları biçmek için kullanılır.", 0),
                SeedBag = CreateOrUpdateItem("wheat_seed_bag", "Buğday Tohumu", 99, art.SeedBagIcon, ItemCategory.Seed, "Baharda sürülmüş toprağa ekilir. Sulanırsa 3 günde olgunlaşır.", 8),
                MixedSeeds = CreateOrUpdateItem("mixed_seeds", "Karışık Tohum", 99, art.LooseSeedsIcon, ItemCategory.Seed, "Doğadan toplanan çeşitli mevsimlik tarla tohumları.", 5),
                SproutSeed = CreateOrUpdateItem("carrot_seeds", "Havuç Tohumu", 99, art.SproutSeedIcon, ItemCategory.Seed, "Taze ve kütür kütür havuç yetiştirmek için ekilir.", 10),
                Wheat = CreateOrUpdateItem("wheat", "Buğday", 99, art.WheatIcon, ItemCategory.Crop, "Taze hasat edilmiş lezzetli buğday. Fırında un yapılabilir.", 15),
                Carrot = CreateOrUpdateItem("carrot", "Havuç", 99, art.CarrotIcon, ItemCategory.Crop, "Topraktan yeni çıkarılmış besleyici taze havuç.", 22)
            };

            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (db != null)
            {
                SerializedObject dbSo = new SerializedObject(db);
                SerializedProperty itemsProp = dbSo.FindProperty("_items");

                List<ItemDefinition> allDefs = new List<ItemDefinition>();
                for (int i = 0; i < itemsProp.arraySize; i++)
                {
                    ItemDefinition existing = itemsProp.GetArrayElementAtIndex(i).objectReferenceValue as ItemDefinition;
                    if (existing != null && !allDefs.Contains(existing))
                    {
                        allDefs.Add(existing);
                    }
                }

                ItemDefinition[] toAdd =
                {
                    g.Pickaxe, g.WateringCan, g.Hoe, g.Axe, g.Scythe,
                    g.SeedBag, g.MixedSeeds, g.SproutSeed, g.Wheat, g.Carrot
                };

                foreach (ItemDefinition item in toAdd)
                {
                    if (item != null && !allDefs.Contains(item))
                    {
                        allDefs.Add(item);
                    }
                }

                itemsProp.arraySize = allDefs.Count;
                for (int i = 0; i < allDefs.Count; i++)
                {
                    itemsProp.GetArrayElementAtIndex(i).objectReferenceValue = allDefs[i];
                }

                dbSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(db);
                g.Database = db;
            }

            return g;
        }

        private static ItemDefinition CreateOrUpdateItem(
            string id,
            string displayName,
            int maxStack,
            Sprite icon,
            ItemCategory category,
            string description,
            int sellPrice)
        {
            string path = $"{UIItemsFolder}/Item_{id}.asset";
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(id, displayName, maxStack, icon, null, category, description, sellPrice);
            EditorUtility.SetDirty(def);
            return def;
        }

        #endregion

        #region Prefab Builders

        private static GameObject BuildUIManagerPrefab()
        {
            GameObject root = new GameObject("UIManager");
            root.AddComponent<UIManager>();
            return SavePrefab(root, $"{PrefabsFolder}/UIManager.prefab");
        }

        /// <summary>
        /// Image 3: Wood frame + 4 brass corner brackets + upper parchment ("06:00", Sun, "Gün 1 / BAHAR")
        /// + lower parchment (Gold coin + "500g").
        /// </summary>
        private static GameObject BuildClockAndGoldPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = CreateSlicedImage("ClockAndGoldHUD", null, art.WoodFrame, Color.white);
            RectTransform rt = root.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(304f, 212f));

            // Upper Parchment Card
            GameObject upperCard = CreateSlicedImage("UpperParchment", root.transform, art.ParchmentCard, Color.white);
            SetRect(upperCard.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -15f), new Vector2(-32f, 114f));

            TextMeshProUGUI timeText = CreateTMP("TimeText", upperCard.transform, "06:00", 42f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(timeText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -10f), new Vector2(175f, 54f));

            GameObject sunIconObj = CreateSimpleImage("DayPhaseIcon", upperCard.transform, art.SunIcon, Color.white);
            SetRect(sunIconObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -7f), new Vector2(58f, 58f));

            GameObject divider = CreateSimpleImage("Divider", upperCard.transform, null, UITheme.ParchmentDivider);
            SetRect(divider.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 44f), new Vector2(-32f, 2f));

            TextMeshProUGUI dayText = CreateTMP("DaySeasonText", upperCard.transform, "Gün 1 / BAHAR", 22f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(dayText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 7f), new Vector2(-16f, 32f));

            // Lower Parchment Card (Gold)
            GameObject lowerCard = CreateSlicedImage("LowerParchment", root.transform, art.ParchmentCard, Color.white);
            SetRect(lowerCard.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 15f), new Vector2(-32f, 52f));

            GameObject coinIconObj = CreateSimpleImage("GoldCoinIcon", lowerCard.transform, art.GoldCoinIcon, Color.white);
            SetRect(coinIconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(36f, 36f));

            TextMeshProUGUI goldText = CreateTMP("GoldText", lowerCard.transform, "500$", 30f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Right);
            SetRect(goldText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-16f, 0f), new Vector2(-64f, 0f));

            AddFourCornerBrackets(root.transform, art.CornerBracketTL, 36f, 3f);

            ClockAndGoldHUD ctrl = root.AddComponent<ClockAndGoldHUD>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_timeText").objectReferenceValue = timeText;
            so.FindProperty("_dayText").objectReferenceValue = dayText;
            so.FindProperty("_goldText").objectReferenceValue = goldText;
            so.FindProperty("_dayPhaseIcon").objectReferenceValue = sunIconObj.GetComponent<Image>();
            so.FindProperty("_goldIcon").objectReferenceValue = coinIconObj.GetComponent<Image>();
            so.FindProperty("_sunSprite").objectReferenceValue = art.SunIcon;
            so.FindProperty("_moonSprite").objectReferenceValue = art.MoonIcon;
            so.FindProperty("_currentGold").intValue = 500;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/ClockAndGoldHUD.prefab");
        }

        /// <summary>
        /// Image 5: Stacked parchment toast banners with vertical wood clasp + 2 brass rivets on left.
        /// </summary>
        private static GameObject BuildToastNotificationPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("ToastNotificationUI", typeof(RectTransform));
            RectTransform rt = root.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -252f), new Vector2(410f, 240f));

            VerticalLayoutGroup vlg = root.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            ToastNotificationUI ctrl = root.AddComponent<ToastNotificationUI>();
            SerializedObject so = new SerializedObject(ctrl);
            SerializedProperty slotsProp = so.FindProperty("_bannerSlots");
            slotsProp.arraySize = 3;

            for (int i = 0; i < 3; i++)
            {
                GameObject slotHolder = new GameObject($"ToastBanner_{i + 1}", typeof(RectTransform), typeof(CanvasGroup));
                slotHolder.transform.SetParent(root.transform, false);
                RectTransform holderRt = slotHolder.GetComponent<RectTransform>();
                holderRt.sizeDelta = new Vector2(400f, 68f);

                GameObject slideContent = new GameObject("SlideContent", typeof(RectTransform), typeof(Button));
                slideContent.transform.SetParent(slotHolder.transform, false);
                RectTransform slideRt = slideContent.GetComponent<RectTransform>();
                SetRect(slideRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

                // Parchment banner strip
                GameObject parchment = CreateSlicedImage("ParchmentStrip", slideContent.transform, art.ParchmentCard, Color.white);
                SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(-16f, 58f));
                slideContent.GetComponent<Button>().targetGraphic = parchment.GetComponent<Image>();

                // Left vertical wood clasp with rivets
                GameObject clasp = CreateSlicedImage("WoodClasp", slideContent.transform, art.WoodClaspVertical, Color.white);
                SetRect(clasp.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(24f, 68f));

                // Item / Alert Icon
                GameObject iconObj = CreateSimpleImage("ToastIcon", parchment.transform, art.WheatIcon, Color.white);
                SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(44f, 44f));

                // Bold colored text with auto-fit so long messages never overflow the parchment banner
                TextMeshProUGUI msgTxt = CreateTMP("MessageText", parchment.transform, "+2 Buğday", 21f, FontStyles.Bold, UITheme.ToastForestGreen, TextAlignmentOptions.Left);
                msgTxt.enableAutoSizing = true;
                msgTxt.fontSizeMin = 13f;
                msgTxt.fontSizeMax = 21f;
                msgTxt.textWrappingMode = TextWrappingModes.Normal;
                msgTxt.overflowMode = TextOverflowModes.Ellipsis;
                SetRect(msgTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(26f, 0f), new Vector2(-84f, -8f));

                SerializedProperty el = slotsProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Root").objectReferenceValue = slotHolder;
                el.FindPropertyRelative("CanvasGroup").objectReferenceValue = slotHolder.GetComponent<CanvasGroup>();
                el.FindPropertyRelative("RectTransform").objectReferenceValue = slideRt;
                el.FindPropertyRelative("IconImage").objectReferenceValue = iconObj.GetComponent<Image>();
                el.FindPropertyRelative("MessageText").objectReferenceValue = msgTxt;
                el.FindPropertyRelative("DismissButton").objectReferenceValue = slideContent.GetComponent<Button>();
            }

            so.FindProperty("_defaultSuccessIcon").objectReferenceValue = art.WheatIcon;
            so.FindProperty("_warningExclamationIcon").objectReferenceValue = art.ExclamationIcon;
            so.FindProperty("_goldCoinIcon").objectReferenceValue = art.GoldCoinIcon;
            so.FindProperty("_waterDropIcon").objectReferenceValue = art.WaterDropIcon;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/ToastNotificationUI.prefab");
        }

        /// <summary>
        /// Image 6: 8-slot horizontal dark oak Hotbar with 4 brass corner brackets, numbered recessed tan slots,
        /// and golden active slot highlight.
        /// </summary>
        private static GameObject BuildHotbarHUDPrefab(UIRusticArtGenerator.ArtBundle art, ItemDatabase db)
        {
            GameObject root = CreateSlicedImage("HotbarHUD", null, art.WoodFrame, Color.white);
            RectTransform rt = root.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(692f, 100f));

            GameObject slotsContainer = new GameObject("SlotsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            slotsContainer.transform.SetParent(root.transform, false);
            SetRect(slotsContainer.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-36f, -20f));

            HorizontalLayoutGroup hlg = slotsContainer.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            HotbarSlotUI[] slotUIs = new HotbarSlotUI[8];
            for (int i = 0; i < 8; i++)
            {
                slotUIs[i] = CreateHotbarSlotCell(slotsContainer.transform, art, i);
            }

            AddFourCornerBrackets(root.transform, art.CornerBracketTL, 32f, 2f);

            HotbarController ctrl = root.AddComponent<HotbarController>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_itemDatabase").objectReferenceValue = db;
            so.FindProperty("_hotbarSize").intValue = 8;
            SerializedProperty viewsProp = so.FindProperty("_slotViews");
            viewsProp.arraySize = 8;
            for (int i = 0; i < 8; i++)
            {
                viewsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotUIs[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/HotbarHUD.prefab");
        }

        private static HotbarSlotUI CreateHotbarSlotCell(Transform parent, UIRusticArtGenerator.ArtBundle art, int index)
        {
            GameObject slotGo = CreateSlicedImage($"HotbarSlot_{index + 1}", parent, art.SlotNormal, UITheme.SlotNormalBg);
            slotGo.GetComponent<RectTransform>().sizeDelta = new Vector2(74f, 74f);

            GameObject selBorder = CreateSlicedImage("SelectionGold", slotGo.transform, art.SlotSelectedGold, UITheme.SlotSelectedGold);
            SetRect(selBorder.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            selBorder.GetComponent<Image>().raycastTarget = false;
            selBorder.SetActive(index == 0);

            GameObject iconGo = CreateSimpleImage("ItemIcon", slotGo.transform, null, Color.white);
            SetRect(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            iconGo.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI numTxt = CreateTMP("KeyNum", slotGo.transform, (index + 1).ToString(), 15f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.TopLeft);
            SetRect(numTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(7f, -5f), new Vector2(24f, 20f));
            numTxt.raycastTarget = false;

            TextMeshProUGUI qtyTxt = CreateTMP("QuantityText", slotGo.transform, "", 15f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.BottomRight);
            SetRect(qtyTxt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 4f), new Vector2(46f, 20f));
            AddTextOutlineShadow(qtyTxt.gameObject);
            qtyTxt.raycastTarget = false;

            HotbarSlotUI ui = slotGo.AddComponent<HotbarSlotUI>();
            SerializedObject so = new SerializedObject(ui);
            so.FindProperty("_slotBackground").objectReferenceValue = slotGo.GetComponent<Image>();
            so.FindProperty("_itemIcon").objectReferenceValue = iconGo.GetComponent<Image>();
            so.FindProperty("_quantityText").objectReferenceValue = qtyTxt;
            so.FindProperty("_keyNumberText").objectReferenceValue = numTxt;
            so.FindProperty("_selectionHighlight").objectReferenceValue = selBorder.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return ui;
        }

        /// <summary>
        /// Image 4: Wooden plank with 4 brass corner brackets, 3D raised keycap "E", and bold "Toprağı Sür".
        /// </summary>
        private static GameObject BuildInteractionPromptPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = CreateSlicedImage("InteractionPromptUI", null, art.WoodPlank, Color.white);
            CanvasGroup cg = root.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            RectTransform rt = root.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 130f), new Vector2(292f, 70f));

            GameObject keycap = CreateSlicedImage("KeycapBadge", root.transform, art.KeycapBg, Color.white);
            SetRect(keycap.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 1f), new Vector2(48f, 48f));

            TextMeshProUGUI keyTxt = CreateTMP("KeyText", keycap.transform, "E", 26f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(keyTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero);
            keyTxt.raycastTarget = false;

            TextMeshProUGUI actionTxt = CreateTMP("ActionText", root.transform, "Toprağı Sür", 24f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Left);
            actionTxt.enableAutoSizing = true;
            actionTxt.fontSizeMin = 15f;
            actionTxt.fontSizeMax = 24f;
            actionTxt.textWrappingMode = TextWrappingModes.NoWrap;
            actionTxt.overflowMode = TextOverflowModes.Ellipsis;
            SetRect(actionTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(30f, 0f), new Vector2(-86f, -8f));
            AddTextOutlineShadow(actionTxt.gameObject);
            actionTxt.raycastTarget = false;

            AddFourCornerBrackets(root.transform, art.CornerBracketTL, 26f, 2f);

            InteractionPromptUI ctrl = root.AddComponent<InteractionPromptUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_actionText").objectReferenceValue = actionTxt;
            so.FindProperty("_keyBadgeText").objectReferenceValue = keyTxt;
            so.FindProperty("_promptBackground").objectReferenceValue = root.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/InteractionPromptUI.prefab");
        }

        /// <summary>
        /// Image 2: 3 stacked carved wood planks on bottom-right:
        /// [E] Etkileşim, [Tab] Çanta, and [B] İnşa Et (with 2 top golden corner brackets).
        /// </summary>
        /// <summary>
        /// Bottom-left 4-tile compact horizontal rustic icon bar:
        /// [E] Hand (Interact), [Tab] Backpack (Inventory), [C] Hammer (Crafting), [B] Fence (Build).
        /// </summary>
        private static GameObject BuildControlsHintPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("ControlsHintHUD", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            RectTransform rt = root.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 22f), new Vector2(332f, 76f));

            HorizontalLayoutGroup hlg = root.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.LowerLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateHintIconTile(root.transform, "Tile_Interact", "E", 28f, art.HandIcon, art, out Button btnE, out TextMeshProUGUI txtE, out _);
            CreateHintIconTile(root.transform, "Tile_Bag", "Tab", 42f, art.BackpackIcon, art, out Button btnTab, out TextMeshProUGUI txtTab, out _);
            CreateHintIconTile(root.transform, "Tile_Craft", "C", 28f, art.HammerIcon != null ? art.HammerIcon : art.HammerWrenchIcon, art, out Button btnCraft, out TextMeshProUGUI txtCraft, out _);
            CreateHintIconTile(root.transform, "Tile_Build", "B", 28f, art.FenceIcon, art, out Button btnB, out TextMeshProUGUI txtB, out Image bgB);

            ControlsHintHUD ctrl = root.AddComponent<ControlsHintHUD>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_interactPlankButton").objectReferenceValue = btnE;
            so.FindProperty("_interactPlankText").objectReferenceValue = txtE;
            so.FindProperty("_bagPlankButton").objectReferenceValue = btnTab;
            so.FindProperty("_bagPlankText").objectReferenceValue = txtTab;
            so.FindProperty("_craftPlankButton").objectReferenceValue = btnCraft;
            so.FindProperty("_craftPlankText").objectReferenceValue = txtCraft;
            so.FindProperty("_buildPlankButton").objectReferenceValue = btnB;
            so.FindProperty("_buildPlankText").objectReferenceValue = txtB;
            so.FindProperty("_buildPlankBackground").objectReferenceValue = bgB;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/ControlsHintHUD.prefab");
        }

        private static void CreateHintIconTile(
            Transform parent,
            string name,
            string keyLabel,
            float keyBadgeWidth,
            Sprite iconSprite,
            UIRusticArtGenerator.ArtBundle art,
            out Button button,
            out TextMeshProUGUI keyText,
            out Image frameImage)
        {
            // Outer rustic dark wooden square frame (74x74)
            GameObject tile = CreateSlicedImage(name, parent, art.WoodFrame, Color.white);
            tile.GetComponent<RectTransform>().sizeDelta = new Vector2(74f, 74f);
            frameImage = tile.GetComponent<Image>();

            button = tile.AddComponent<Button>();
            button.targetGraphic = frameImage;
            ColorBlock cb = button.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 242, 214, 255);
            cb.pressedColor = new Color32(215, 195, 168, 255);
            button.colors = cb;

            // Inner recessed warm-brown slot backing
            GameObject inner = CreateSlicedImage("InnerSlot", tile.transform, art.SlotNormal, UITheme.SlotNormalBg);
            SetRect(inner.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, -12f));
            inner.GetComponent<Image>().raycastTarget = false;

            // 4 brass corner brackets matching Hotbar aesthetic
            AddSingleCornerBracket(tile.transform, "Bracket_TL", art.CornerBracketTL, new Vector2(0f, 1f), new Vector2(1f, -1f), new Vector3(1f, 1f, 1f), 16f);
            AddSingleCornerBracket(tile.transform, "Bracket_TR", art.CornerBracketTL, new Vector2(1f, 1f), new Vector2(-1f, -1f), new Vector3(-1f, 1f, 1f), 16f);
            AddSingleCornerBracket(tile.transform, "Bracket_BL", art.CornerBracketTL, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector3(1f, -1f, 1f), 16f);
            AddSingleCornerBracket(tile.transform, "Bracket_BR", art.CornerBracketTL, new Vector2(1f, 0f), new Vector2(-1f, 1f), new Vector3(-1f, -1f, 1f), 16f);

            // Centered illustrated icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(tile.transform, false);
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(44f, 44f));

            // Overlapping top-left golden parchment keycap badge
            GameObject keyBadge = CreateSlicedImage("KeyBadge", tile.transform, art.KeycapBg, Color.white);
            RectTransform keyRt = keyBadge.GetComponent<RectTransform>();
            SetRect(keyRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-4f, 5f), new Vector2(keyBadgeWidth, 24f));
            keyBadge.GetComponent<Image>().raycastTarget = false;

            keyText = CreateTMP("KeyText", keyBadge.transform, keyLabel, keyLabel.Length > 1 ? 13f : 15f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(keyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(-4f, -2f));
            keyText.raycastTarget = false;
        }

        /// <summary>
        /// Image 1: Notched aged parchment 3D tooltip ("Buğday", divider, droplet + "Sulanmış", "2/3 Gün").
        /// </summary>
        private static GameObject BuildCropTooltipPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = CreateSlicedImage("CropTooltipUI", null, art.ParchmentCard, Color.white);
            Canvas worldCanvas = root.AddComponent<Canvas>();
            worldCanvas.renderMode = RenderMode.WorldSpace;
            worldCanvas.sortingOrder = 60;
            CanvasGroup cg = root.AddComponent<CanvasGroup>();

            RectTransform rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(256f, 178f);
            rt.localScale = Vector3.one * 0.0065f;

            TextMeshProUGUI cropName = CreateTMP("CropNameText", root.transform, "Buğday", 32f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(cropName.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-24f, 44f));

            GameObject divider = CreateSimpleImage("Divider", root.transform, null, UITheme.ParchmentDivider);
            SetRect(divider.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -64f), new Vector2(-42f, 2f));

            GameObject waterRow = new GameObject("HydrationRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            waterRow.transform.SetParent(root.transform, false);
            SetRect(waterRow.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(-24f, 40f));
            HorizontalLayoutGroup hlg = waterRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            GameObject dropObj = CreateSimpleImage("WaterDropIcon", waterRow.transform, art.WaterDropIcon, Color.white);
            dropObj.GetComponent<RectTransform>().sizeDelta = new Vector2(32f, 32f);

            TextMeshProUGUI hydrationTxt = CreateTMP("HydrationText", waterRow.transform, "Sulanmış", 25f, FontStyles.Bold, UITheme.WaterBlue, TextAlignmentOptions.Left);
            hydrationTxt.rectTransform.sizeDelta = new Vector2(130f, 36f);

            TextMeshProUGUI growthTxt = CreateTMP("GrowthText", root.transform, "2/3 Gün", 25f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(growthTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(-20f, 36f));

            CropTooltipUI ctrl = root.AddComponent<CropTooltipUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_cropNameText").objectReferenceValue = cropName;
            so.FindProperty("_hydrationText").objectReferenceValue = hydrationTxt;
            so.FindProperty("_growthText").objectReferenceValue = growthTxt;
            so.FindProperty("_hydrationIcon").objectReferenceValue = dropObj.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/CropTooltipUI.prefab");
        }

        /// <summary>
        /// Image 7: Full "ÇANTA" Inventory & Equipment modal window with 8x4 parchment grid,
        /// Envanter/Ekipman tabs, dual right-side item cards, "Satış Değeri: 15g" pill, and 6-slot "Hızlı Erişim" dock.
        /// </summary>
        private static GameObject BuildInventoryScreenPrefab(UIRusticArtGenerator.ArtBundle art, ItemDatabase db)
        {
            GameObject root = new GameObject("InventoryScreenUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Dimmed Modal Backdrop
            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(14, 9, 5, 168));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Main Wood Window Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(1160f, 640f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 44f, 3f);

            // Top Header Sign ("ÇANTA" + Backpack icon)
            GameObject headerSign = CreateSlicedImage("HeaderSign_Canta", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(390f, 74f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "ÇANTA", 38f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-18f, 0f), Vector2.zero);
            AddTextOutlineShadow(headerTxt.gameObject);

            GameObject bagIcon = CreateSimpleImage("BackpackIcon", headerSign.transform, art.BackpackIcon, Color.white);
            SetRect(bagIcon.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 4f), new Vector2(62f, 62f));

            // Top-Right Red Close Button ('X')
            GameObject closeBtnObj = CreateSimpleImage("CloseButton", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeBtnObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(52f, 52f));
            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnObj.GetComponent<Image>();

            // Tabs ("Envanter" | "Ekipman")
            CreateInventoryTab(frame.transform, "Tab_Envanter", "Envanter", new Vector2(215f, -54f), activeDefault: true, art,
                out Button invTabBtn, out Image invTabBg, out Image invTabBorder, out TextMeshProUGUI invTabTxt);
            CreateInventoryTab(frame.transform, "Tab_Ekipman", "Ekipman", new Vector2(445f, -54f), activeDefault: false, art,
                out Button eqTabBtn, out Image eqTabBg, out Image eqTabBorder, out TextMeshProUGUI eqTabTxt);

            // Left Parchment Grid Area (8x4 = 32 slots)
            GameObject leftParchment = CreateSlicedImage("LeftGridParchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(leftParchment.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 64f), new Vector2(726f, 444f));

            GameObject gridContainer = new GameObject("SlotsGrid_8x4", typeof(RectTransform), typeof(GridLayoutGroup));
            gridContainer.transform.SetParent(leftParchment.transform, false);
            SetRect(gridContainer.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-36f, -34f));

            GridLayoutGroup glg = gridContainer.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(76f, 76f);
            glg.spacing = new Vector2(10f, 14f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 8;
            glg.childAlignment = TextAnchor.MiddleCenter;

            InventorySlotUI[] gridSlots = new InventorySlotUI[32];
            for (int i = 0; i < 32; i++)
            {
                gridSlots[i] = CreateInventorySlotCell(gridContainer.transform, $"GridSlot_{i:00}", art);
            }

            // Right Parchment Detail Card (Dual Top Equipped + Bottom Inspected + Sell Pill)
            GameObject rightParchment = CreateSlicedImage("RightDetailParchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(rightParchment.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 64f), new Vector2(354f, 444f));

            // Top Equipped Section
            BuildDetailCardSection(rightParchment.transform, "EquippedSection", new Vector2(0f, -16f), 178f, art,
                "KAZMA", "Alet", UITheme.CategoryToolBg, "Kayaları ve madenleri kırmak için kullanılır.",
                out Image eqIcon, out TextMeshProUGUI eqName, out Image eqPill, out TextMeshProUGUI eqCatTxt, out TextMeshProUGUI eqDesc);
            eqIcon.sprite = art.PickaxeIcon;

            GameObject cardDiv = CreateSimpleImage("CardDivider", rightParchment.transform, null, UITheme.ParchmentDivider);
            SetRect(cardDiv.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(-36f, 2f));

            // Bottom Inspected Section
            GameObject inspectedSec = BuildDetailCardSection(rightParchment.transform, "InspectedSection", new Vector2(0f, -212f), 172f, art,
                "BUĞDAY", "Mahsul", UITheme.CategoryCropBg, "Taze hasat edilmiş lezzetli buğday. Fırında un yapılabilir.",
                out Image inIcon, out TextMeshProUGUI inName, out Image inPill, out TextMeshProUGUI inCatTxt, out TextMeshProUGUI inDesc);
            inIcon.sprite = art.WheatIcon;

            // Sell Price Recessed Pill Box ("Satış Değeri: 🪙 15g")
            GameObject sellBox = CreateSlicedImage("SellValueBox", rightParchment.transform, art.PillBadge, UITheme.ParchmentSoft);
            SetRect(sellBox.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(304f, 42f));
            Outline sellOutline = sellBox.AddComponent<Outline>();
            sellOutline.effectColor = new Color32(168, 144, 108, 255);
            sellOutline.effectDistance = new Vector2(1.5f, -1.5f);
            Button sellBtn = sellBox.AddComponent<Button>();
            sellBtn.targetGraphic = sellBox.GetComponent<Image>();

            TextMeshProUGUI sellLabel = CreateTMP("SellPrefix", sellBox.transform, "Satış Değeri:", 18f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(sellLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0.6f, 1f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), Vector2.zero);
            sellLabel.raycastTarget = false;

            GameObject sellCoin = CreateSimpleImage("CoinIcon", sellBox.transform, art.GoldCoinIcon, Color.white);
            SetRect(sellCoin.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, 0f), new Vector2(24f, 24f));
            sellCoin.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI sellValTxt = CreateTMP("SellPriceText", sellBox.transform, "15$", 20f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(sellValTxt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(66f, 0f));
            sellValTxt.raycastTarget = false;

            // Bottom Docked Quick Access Bar ("Hızlı Erişim" + 6 slots)
            GameObject quickDock = CreateSlicedImage("QuickAccessDock", frame.transform, art.WoodFrame, Color.white);
            SetRect(quickDock.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(548f, 98f));
            AddFourCornerBrackets(quickDock.transform, art.CornerBracketTL, 28f, 2f);

            GameObject quickPlaque = CreateSlicedImage("QuickAccessLabelPlaque", quickDock.transform, art.WoodPlank, Color.white);
            SetRect(quickPlaque.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(174f, 36f));
            TextMeshProUGUI quickLabelTxt = CreateTMP("Label", quickPlaque.transform, "Hızlı Erişim", 18f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(quickLabelTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject quickRow = new GameObject("QuickSlotsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            quickRow.transform.SetParent(quickDock.transform, false);
            SetRect(quickRow.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(-34f, -22f));
            HorizontalLayoutGroup qHlg = quickRow.GetComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 8f;
            qHlg.childAlignment = TextAnchor.MiddleCenter;
            qHlg.childControlWidth = false;
            qHlg.childControlHeight = false;

            InventorySlotUI[] quickSlots = new InventorySlotUI[6];
            for (int i = 0; i < 6; i++)
            {
                quickSlots[i] = CreateInventorySlotCell(quickRow.transform, $"QuickSlot_{i:00}", art);
            }

            // Floating Drag Ghost
            GameObject dragGhost = CreateSimpleImage("DragGhost", backdrop.transform, null, Color.white);
            RectTransform ghostRt = dragGhost.GetComponent<RectTransform>();
            ghostRt.sizeDelta = new Vector2(64f, 64f);
            dragGhost.GetComponent<Image>().raycastTarget = false;
            dragGhost.SetActive(false);

            // Closed initially so gameplay HUD is visible; Tab / [Tab] Çanta opens it!
            backdrop.SetActive(false);

            InventoryScreenUI ctrl = root.AddComponent<InventoryScreenUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_itemDatabase").objectReferenceValue = db;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;

            so.FindProperty("_inventoryTabButton").objectReferenceValue = invTabBtn;
            so.FindProperty("_inventoryTabBg").objectReferenceValue = invTabBg;
            so.FindProperty("_inventoryTabBorder").objectReferenceValue = invTabBorder;
            so.FindProperty("_inventoryTabText").objectReferenceValue = invTabTxt;

            so.FindProperty("_equipmentTabButton").objectReferenceValue = eqTabBtn;
            so.FindProperty("_equipmentTabBg").objectReferenceValue = eqTabBg;
            so.FindProperty("_equipmentTabBorder").objectReferenceValue = eqTabBorder;
            so.FindProperty("_equipmentTabText").objectReferenceValue = eqTabTxt;

            AssignObjectArray(so.FindProperty("_gridSlots"), gridSlots);
            AssignObjectArray(so.FindProperty("_quickAccessSlots"), quickSlots);

            so.FindProperty("_equippedIcon").objectReferenceValue = eqIcon;
            so.FindProperty("_equippedNameText").objectReferenceValue = eqName;
            so.FindProperty("_equippedCategoryPill").objectReferenceValue = eqPill;
            so.FindProperty("_equippedCategoryText").objectReferenceValue = eqCatTxt;
            so.FindProperty("_equippedDescText").objectReferenceValue = eqDesc;

            so.FindProperty("_inspectedSectionRoot").objectReferenceValue = inspectedSec;
            so.FindProperty("_inspectedIcon").objectReferenceValue = inIcon;
            so.FindProperty("_inspectedNameText").objectReferenceValue = inName;
            so.FindProperty("_inspectedCategoryPill").objectReferenceValue = inPill;
            so.FindProperty("_inspectedCategoryText").objectReferenceValue = inCatTxt;
            so.FindProperty("_inspectedDescText").objectReferenceValue = inDesc;

            so.FindProperty("_sellValueBox").objectReferenceValue = sellBox;
            so.FindProperty("_sellValueButton").objectReferenceValue = sellBtn;
            so.FindProperty("_sellValueText").objectReferenceValue = sellValTxt;

            so.FindProperty("_dragGhostRect").objectReferenceValue = ghostRt;
            so.FindProperty("_dragGhostIcon").objectReferenceValue = dragGhost.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{PrefabsFolder}/InventoryScreenUI.prefab");
        }

        private static void CreateInventoryTab(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            bool activeDefault,
            UIRusticArtGenerator.ArtBundle art,
            out Button btn,
            out Image bg,
            out Image goldBorder,
            out TextMeshProUGUI txt)
        {
            GameObject tab = CreateSlicedImage(name, parent, art.SlotNormal, activeDefault ? UITheme.ParchmentBg : UITheme.WoodPlankMid);
            SetRect(tab.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), anchoredPos, new Vector2(216f, 52f));
            bg = tab.GetComponent<Image>();

            GameObject borderGo = CreateSlicedImage("ActiveGoldBorder", tab.transform, art.SlotSelectedGold, UITheme.SlotSelectedGold);
            SetRect(borderGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));
            goldBorder = borderGo.GetComponent<Image>();
            goldBorder.raycastTarget = false;
            borderGo.SetActive(activeDefault);

            txt = CreateTMP("Label", tab.transform, label, 23f, FontStyles.Bold, activeDefault ? UITheme.TextOnParchment : UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            txt.raycastTarget = false;

            btn = tab.AddComponent<Button>();
            btn.targetGraphic = bg;
        }

        private static InventorySlotUI CreateInventorySlotCell(Transform parent, string name, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject slotGo = CreateSlicedImage(name, parent, art.SlotNormal, UITheme.SlotNormalBg);
            slotGo.GetComponent<RectTransform>().sizeDelta = new Vector2(74f, 74f);

            GameObject borderGo = CreateSlicedImage("SelectionBorder", slotGo.transform, art.SlotSelectedGold, UITheme.SlotSelectedGold);
            SetRect(borderGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            borderGo.GetComponent<Image>().raycastTarget = false;
            borderGo.SetActive(false);

            GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
            contentGo.transform.SetParent(slotGo.transform, false);
            SetRect(contentGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject iconGo = CreateSimpleImage("ItemIcon", contentGo.transform, null, Color.white);
            SetRect(iconGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
            iconGo.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI qtyTxt = CreateTMP("QuantityText", contentGo.transform, "", 16f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.BottomRight);
            SetRect(qtyTxt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-6f, 4f), new Vector2(52f, 22f));
            AddTextOutlineShadow(qtyTxt.gameObject);
            qtyTxt.raycastTarget = false;

            InventorySlotUI ui = slotGo.AddComponent<InventorySlotUI>();
            SerializedObject so = new SerializedObject(ui);
            so.FindProperty("_slotBackground").objectReferenceValue = slotGo.GetComponent<Image>();
            so.FindProperty("_selectionBorder").objectReferenceValue = borderGo.GetComponent<Image>();
            so.FindProperty("_itemIcon").objectReferenceValue = iconGo.GetComponent<Image>();
            so.FindProperty("_quantityText").objectReferenceValue = qtyTxt;
            so.FindProperty("_contentCanvasGroup").objectReferenceValue = contentGo.GetComponent<CanvasGroup>();
            so.ApplyModifiedPropertiesWithoutUndo();

            return ui;
        }

        private static GameObject BuildDetailCardSection(
            Transform parent,
            string name,
            Vector2 topAnchoredPos,
            float height,
            UIRusticArtGenerator.ArtBundle art,
            string defaultTitle,
            string defaultCat,
            Color defaultCatCol,
            string defaultDesc,
            out Image iconImg,
            out TextMeshProUGUI titleTxt,
            out Image catPillImg,
            out TextMeshProUGUI catTxt,
            out TextMeshProUGUI descTxt)
        {
            GameObject sec = new GameObject(name, typeof(RectTransform));
            sec.transform.SetParent(parent, false);
            SetRect(sec.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), topAnchoredPos, new Vector2(-36f, height));

            GameObject iconObj = CreateSimpleImage("Icon", sec.transform, null, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(78f, 78f));
            iconImg = iconObj.GetComponent<Image>();

            titleTxt = CreateTMP("ItemTitle", sec.transform, defaultTitle, 26f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(titleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(44f, -6f), new Vector2(-92f, 34f));

            GameObject pill = CreateSlicedImage("CategoryPill", sec.transform, art.PillBadge, defaultCatCol);
            SetRect(pill.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(44f, -44f), new Vector2(126f, 28f));
            catPillImg = pill.GetComponent<Image>();

            catTxt = CreateTMP("CategoryText", pill.transform, defaultCat, 16f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(catTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            descTxt = CreateTMP("Description", sec.transform, defaultDesc, 16.5f, FontStyles.Normal, UITheme.TextOnParchment, TextAlignmentOptions.TopLeft);
            descTxt.textWrappingMode = TextWrappingModes.Normal;
            SetRect(descTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(-8f, -92f));

            return sec;
        }

        #endregion

        #region Interactive Sandbox Rig (Mustafa_UI_Dev)

        private static void SetupSandboxDemoRigIfNeeded(GeneratedItems items)
        {
            PlayerController existingPlayer = Object.FindAnyObjectByType<PlayerController>();
            if (existingPlayer != null)
            {
                // Gameplay scene (MainScene) — ensure player's InventoryController has 32 capacity
                InventoryController playerInv = existingPlayer.GetComponent<InventoryController>();
                if (playerInv != null)
                {
                    playerInv.EnsureCapacity(32);
                    EditorUtility.SetDirty(playerInv);
                }
                return;
            }

            // UI Sandbox Scene: create self-contained interactive demo rig + 3D crop plot
            RemoveIfExists("UI_Sandbox_DemoRig");
            GameObject rig = new GameObject("UI_Sandbox_DemoRig");

            TimeManager tm = rig.AddComponent<TimeManager>();
            GameTimeConfig cfg = AssetDatabase.LoadAssetAtPath<GameTimeConfig>("Assets/ScriptableObjects/Configs/GameTimeConfig.asset");
            if (cfg != null)
            {
                tm.SetConfig(cfg);
            }

            InventoryController inv = rig.AddComponent<InventoryController>();
            inv.EnsureCapacity(32);

            // Populate exact starter loadout matching Image 6 & Image 7!
            inv.SetSlot(0, new InventorySlot(items.Pickaxe.Id, 1));
            inv.SetSlot(1, new InventorySlot(items.WateringCan.Id, 1));
            inv.SetSlot(2, new InventorySlot(items.Hoe.Id, 1));
            inv.SetSlot(3, new InventorySlot(items.Axe.Id, 1));
            inv.SetSlot(4, new InventorySlot(items.Scythe.Id, 1));
            inv.SetSlot(5, new InventorySlot(items.MixedSeeds.Id, 5));
            inv.SetSlot(6, new InventorySlot(items.SproutSeed.Id, 3));
            inv.SetSlot(7, new InventorySlot(items.SeedBag.Id, 5));

            inv.SetSlot(8, new InventorySlot(items.MixedSeeds.Id, 8));
            inv.SetSlot(9, new InventorySlot(items.SeedBag.Id, 5));
            inv.SetSlot(10, new InventorySlot(items.SeedBag.Id, 5));
            inv.SetSlot(11, new InventorySlot(items.SeedBag.Id, 12));
            inv.SetSlot(12, new InventorySlot(items.MixedSeeds.Id, 5));
            inv.SetSlot(15, new InventorySlot(items.Wheat.Id, 5));

            inv.SetSlot(16, new InventorySlot(items.Wheat.Id, 5));
            inv.SetSlot(17, new InventorySlot(items.Carrot.Id, 12));
            inv.SetSlot(18, new InventorySlot(items.Wheat.Id, 12));
            inv.SetSlot(19, new InventorySlot(items.Carrot.Id, 3));
            inv.SetSlot(20, new InventorySlot(items.Wheat.Id, 6));
            inv.SetSlot(21, new InventorySlot(items.Carrot.Id, 5));
            inv.SetSlot(22, new InventorySlot("wood", 12));
            inv.SetSlot(23, new InventorySlot("stone", 8));

            // Position Main Camera nicely overlooking warm countryside ground + interactive 3D plot
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 3.2f, -4.2f);
                cam.transform.rotation = Quaternion.Euler(28f, 0f, 0f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(142, 166, 98, 255);
            }

            // Grassy ground backdrop
            GameObject meadow = GameObject.CreatePrimitive(PrimitiveType.Plane);
            meadow.name = "MeadowGround";
            meadow.transform.SetParent(rig.transform, false);
            meadow.transform.position = new Vector3(0f, -0.05f, 0f);
            meadow.transform.localScale = new Vector3(3f, 1f, 3f);
            Object.DestroyImmediate(meadow.GetComponent<Collider>());
            Renderer meadowRen = meadow.GetComponent<Renderer>();
            if (meadowRen != null && meadowRen.sharedMaterial != null)
            {
                Material grassMat = new Material(meadowRen.sharedMaterial) { color = new Color32(126, 158, 76, 255) };
                if (grassMat.HasProperty("_BaseColor")) grassMat.SetColor("_BaseColor", new Color32(126, 158, 76, 255));
                meadowRen.sharedMaterial = grassMat;
            }

            // Left Plot: Untilled -> drives "[E] Toprağı Sür" badge on HUD + [T] dual-toast shortcut
            CreateSandboxPlot(
                rig.transform,
                "Demo_SoilPlot_Untilled",
                new Vector3(-1.1f, 0f, -0.4f),
                inv,
                items.Wheat,
                DemoInteractablePlot.PlotStage.Untilled,
                isWatered: false,
                growthDay: 0,
                driveHUDPrompt: true);

            // Right Plot: Planted Wheat ("Buğday", "Sulanmış", "2/3 Gün") -> hover with mouse to see CropTooltipUI!
            CreateSandboxPlot(
                rig.transform,
                "Demo_SoilPlot_PlantedWheat",
                new Vector3(1.1f, 0f, -0.4f),
                inv,
                items.Wheat,
                DemoInteractablePlot.PlotStage.Planted,
                isWatered: true,
                growthDay: 2,
                driveHUDPrompt: false);
        }

        private static void CreateSandboxPlot(
            Transform parent,
            string name,
            Vector3 localPos,
            InventoryController inv,
            ItemDefinition wheatItem,
            DemoInteractablePlot.PlotStage initialStage,
            bool isWatered,
            int growthDay,
            bool driveHUDPrompt)
        {
            GameObject plotRoot = new GameObject(name);
            plotRoot.transform.SetParent(parent, false);
            plotRoot.transform.localPosition = localPos;
            BoxCollider plotCol = plotRoot.AddComponent<BoxCollider>();
            plotCol.center = new Vector3(0f, 0.35f, 0f);
            plotCol.size = new Vector3(1.75f, 0.9f, 1.75f);

            GameObject soilMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            soilMesh.name = "SoilBed";
            soilMesh.transform.SetParent(plotRoot.transform, false);
            soilMesh.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            soilMesh.transform.localScale = new Vector3(1.6f, 0.12f, 1.6f);
            Object.DestroyImmediate(soilMesh.GetComponent<Collider>());

            GameObject sproutGrp = CreateCropStageCluster(plotRoot.transform, "Stage1_Sprout", 0.22f, new Color32(110, 178, 72, 255));
            GameObject growingGrp = CreateCropStageCluster(plotRoot.transform, "Stage2_Growing", 0.48f, new Color32(138, 186, 68, 255));
            GameObject matureGrp = CreateCropStageCluster(plotRoot.transform, "Stage3_MatureWheat", 0.72f, new Color32(236, 192, 68, 255));

            DemoInteractablePlot demoPlot = plotRoot.AddComponent<DemoInteractablePlot>();
            SerializedObject plotSo = new SerializedObject(demoPlot);
            plotSo.FindProperty("_inventory").objectReferenceValue = inv;
            plotSo.FindProperty("_harvestCropItem").objectReferenceValue = wheatItem;
            plotSo.FindProperty("_soilRenderer").objectReferenceValue = soilMesh.GetComponent<Renderer>();
            plotSo.FindProperty("_sproutVisual").objectReferenceValue = sproutGrp;
            plotSo.FindProperty("_growingVisual").objectReferenceValue = growingGrp;
            plotSo.FindProperty("_matureVisual").objectReferenceValue = matureGrp;
            plotSo.FindProperty("_stage").enumValueIndex = (int)initialStage;
            plotSo.FindProperty("_isWatered").boolValue = isWatered;
            plotSo.FindProperty("_growthDay").intValue = growthDay;
            plotSo.FindProperty("_driveHUDPromptInSandbox").boolValue = driveHUDPrompt;
            plotSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateCropStageCluster(Transform parent, string name, float height, Color stalkColor)
        {
            GameObject grp = new GameObject(name);
            grp.transform.SetParent(parent, false);

            Vector3[] offsets =
            {
                new Vector3(-0.35f, 0f, -0.35f),
                new Vector3(0.35f, 0f, -0.35f),
                new Vector3(0f, 0f, 0f),
                new Vector3(-0.35f, 0f, 0.35f),
                new Vector3(0.35f, 0f, 0.35f)
            };

            Renderer refRen = parent.GetComponentInChildren<Renderer>();
            Material sharedShaderMat = refRen != null ? refRen.sharedMaterial : null;

            for (int i = 0; i < offsets.Length; i++)
            {
                GameObject stalk = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                stalk.transform.SetParent(grp.transform, false);
                stalk.transform.localPosition = offsets[i] + new Vector3(0f, height * 0.5f + 0.08f, 0f);
                stalk.transform.localScale = new Vector3(0.12f, height * 0.5f, 0.12f);
                Object.DestroyImmediate(stalk.GetComponent<Collider>());

                Renderer r = stalk.GetComponent<Renderer>();
                if (r != null && sharedShaderMat != null)
                {
                    Material m = new Material(sharedShaderMat) { color = stalkColor };
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", stalkColor);
                    r.sharedMaterial = m;
                }
            }

            return grp;
        }

        #endregion

        #region UI Construction Helpers

        private static void EnsureDirectories()
        {
            if (!Directory.Exists(PrefabsFolder)) Directory.CreateDirectory(PrefabsFolder);
            if (!Directory.Exists(UIItemsFolder)) Directory.CreateDirectory(UIItemsFolder);
        }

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

        private static Transform EnsureMainHUDCanvas()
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

        private static TextMeshProUGUI CreateTMP(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.richText = true;
            return tmp;
        }

        private static void AddTextOutlineShadow(GameObject tmpObject)
        {
            Outline outline = tmpObject.AddComponent<Outline>();
            outline.effectColor = new Color32(38, 20, 8, 240);
            outline.effectDistance = new Vector2(1.6f, -1.6f);
        }

        private static void AddFourCornerBrackets(Transform parent, Sprite bracketTL, float size, float inset)
        {
            AddSingleCornerBracket(parent, "Corner_TL", bracketTL, new Vector2(0f, 1f), new Vector2(inset, -inset), new Vector3(1f, 1f, 1f), size);
            AddSingleCornerBracket(parent, "Corner_TR", bracketTL, new Vector2(1f, 1f), new Vector2(-inset, -inset), new Vector3(-1f, 1f, 1f), size);
            AddSingleCornerBracket(parent, "Corner_BL", bracketTL, new Vector2(0f, 0f), new Vector2(inset, inset), new Vector3(1f, -1f, 1f), size);
            AddSingleCornerBracket(parent, "Corner_BR", bracketTL, new Vector2(1f, 0f), new Vector2(-inset, inset), new Vector3(-1f, -1f, 1f), size);
        }

        private static void AddSingleCornerBracket(
            Transform parent,
            string name,
            Sprite bracketTL,
            Vector2 cornerAnchor,
            Vector2 offset,
            Vector3 scaleFlip,
            float size)
        {
            GameObject b = CreateSimpleImage(name, parent, bracketTL, Color.white);
            b.GetComponent<Image>().raycastTarget = false;
            RectTransform rt = b.GetComponent<RectTransform>();
            rt.anchorMin = cornerAnchor;
            rt.anchorMax = cornerAnchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            float half = size * 0.5f;
            Vector2 centerFromCorner = new Vector2(
                cornerAnchor.x < 0.5f ? half : -half,
                cornerAnchor.y > 0.5f ? -half : half);
            rt.anchoredPosition = centerFromCorner + offset;
            rt.sizeDelta = new Vector2(size, size);
            rt.localScale = scaleFlip;
        }

        private static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        private static void AssignObjectArray<T>(SerializedProperty arrayProp, T[] elements) where T : Object
        {
            arrayProp.arraySize = elements.Length;
            for (int i = 0; i < elements.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = elements[i];
            }
        }

        private static GameObject SavePrefab(GameObject tempRoot, string prefabPath)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, prefabPath);
            Object.DestroyImmediate(tempRoot);
            return prefab;
        }

        private static GameObject InstantiateOrReplaceInScene(GameObject prefab, Transform parent, string objectName)
        {
            RemoveIfExists(objectName);
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance != null)
            {
                instance.name = objectName;
                Undo.RegisterCreatedObjectUndo(instance, $"Instantiate {objectName}");
            }
            return instance;
        }

        private static void RemoveIfExists(string objectName)
        {
            GameObject existing = GameObject.Find(objectName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }
        }

        #endregion
    }
}
#endif
