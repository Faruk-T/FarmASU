#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Inventory;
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
    /// Builds Assets/Prefabs/UI/ShopUI.prefab ("TÜCCAR") matching the Cozy Rustic Farm
    /// Shop UI mockup 1:1, creates Shop ItemDefinitions in ItemDatabase, and wires it into the active scene.
    /// </summary>
    public static class ShopSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/ShopUI.prefab";
        private const string UIItemsFolder = "Assets/ScriptableObjects/Definitions/UIItems";
        private const string ItemDatabasePath = "Assets/ScriptableObjects/Definitions/ItemDatabase.asset";

        [MenuItem("FarmASU/UI/Setup Shop Menu (Tüccar) & Prefab")]
        public static void SetupShopAndPrefab()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[ShopSetup] Lütfen önce Play modundan çıkın.");
                return;
            }

            if (!Directory.Exists(PrefabsFolder)) Directory.CreateDirectory(PrefabsFolder);
            if (!Directory.Exists(UIItemsFolder)) Directory.CreateDirectory(UIItemsFolder);

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            ShopUI.ShopCatalogItem[] catalog = EnsureShopCatalog(art, db);

            GameObject prefab = BuildShopPrefab(art, catalog, db);
            InstantiateOrReplace(prefab, canvasTransform, "ShopUI");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[ShopSetup] ShopUI.prefab ('TÜCCAR') created in Assets/Prefabs/UI/ and added to active scene! Visit the Merchant station and press [E] to open.");
        }

        [MenuItem("FarmASU/UI/Toggle Tüccar Window Preview (Edit Mode)")]
        public static void ToggleShopPreviewInEditor()
        {
            ShopUI shop = Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);
            if (shop == null)
            {
                Debug.LogWarning("[ShopSetup] ShopUI not found in active scene. Run 'Setup Shop Menu (Tüccar) & Prefab' first.");
                return;
            }

            Transform backdrop = shop.transform.Find("WindowBackdrop");
            if (backdrop != null)
            {
                Undo.RecordObject(backdrop.gameObject, "Toggle Tüccar Preview");
                backdrop.gameObject.SetActive(!backdrop.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        private static ShopUI.ShopCatalogItem[] EnsureShopCatalog(UIRusticArtGenerator.ArtBundle art, ItemDatabase db)
        {
            ItemDefinition tomatoSeed = CreateOrUpdateItem("tomato_seed", "Domates Tohumu", 99, art.ShopTomatoSeedIcon, ItemCategory.Seed, "Baharda ekilen sulu domates tohumu.", 10);
            ItemDefinition cowMilk = CreateOrUpdateItem("cow_milk", "İnek Sütü", 99, art.ShopMilkIcon, ItemCategory.Crop, "Çiftlikten taze sağılmış günlük inek sütü.", 75);
            ItemDefinition wool = CreateOrUpdateItem("wool", "Yün", 99, art.ShopWoolIcon, ItemCategory.Resource, "Yumuşacık temiz koyun yünü.", 55);
            ItemDefinition strawberry = CreateOrUpdateItem("strawberry", "Çilek", 99, art.ShopStrawberryIcon, ItemCategory.Crop, "Tatlı ve taze bahar çileği.", 22);

            ItemDefinition wheatSeed = db != null ? db.GetItem("wheat_seed_bag") : null;
            ItemDefinition carrotSeed = db != null ? db.GetItem("carrot_seeds") : null;

            if (db != null)
            {
                SerializedObject dbSo = new SerializedObject(db);
                SerializedProperty itemsProp = dbSo.FindProperty("_items");
                List<ItemDefinition> list = new List<ItemDefinition>();
                for (int i = 0; i < itemsProp.arraySize; i++)
                {
                    ItemDefinition existing = itemsProp.GetArrayElementAtIndex(i).objectReferenceValue as ItemDefinition;
                    if (existing != null && !list.Contains(existing)) list.Add(existing);
                }

                ItemDefinition[] toAdd = { tomatoSeed, cowMilk, wool, strawberry };
                foreach (ItemDefinition def in toAdd)
                {
                    if (def != null && !list.Contains(def)) list.Add(def);
                }

                itemsProp.arraySize = list.Count;
                for (int i = 0; i < list.Count; i++)
                {
                    itemsProp.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                }
                dbSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(db);
            }

            var catalog = new List<ShopUI.ShopCatalogItem>
            {
                new ShopUI.ShopCatalogItem { Item = tomatoSeed, BuyPrice = 20 },
                new ShopUI.ShopCatalogItem { Item = cowMilk, BuyPrice = 150 },
                new ShopUI.ShopCatalogItem { Item = wool, BuyPrice = 110 },
                new ShopUI.ShopCatalogItem { Item = strawberry, BuyPrice = 40 }
            };

            if (wheatSeed != null) catalog.Add(new ShopUI.ShopCatalogItem { Item = wheatSeed, BuyPrice = 12 });
            if (carrotSeed != null) catalog.Add(new ShopUI.ShopCatalogItem { Item = carrotSeed, BuyPrice = 15 });

            return catalog.ToArray();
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

        private static GameObject BuildShopPrefab(UIRusticArtGenerator.ArtBundle art, ShopUI.ShopCatalogItem[] catalog, ItemDatabase db)
        {
            GameObject root = new GameObject("ShopUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(14, 9, 5, 175));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Tall Outer Dark-Oak Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(656f, 728f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 42f, 3f);

            // Top Header Sign ("TÜCCAR")
            GameObject headerSign = CreateSlicedImage("HeaderSign_Tuccar", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(360f, 72f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "TÜCCAR", 36f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(headerTxt.gameObject);

            // Inner Parchment Sheet
            GameObject parchment = CreateSlicedImage("ShopParchmentSheet", frame.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 66f), new Vector2(566f, 540f));

            // 2 Folder Tabs rendered AFTER parchment ("SATIN AL" | "SAT")
            CreateFolderTab(frame.transform, "Tab_SATIN_AL", "SATIN AL", new Vector2(-132f, 602f), active: true, art,
                out Button buyTabBtn, out Image buyTabImg, out RectTransform buyTabRt);
            CreateFolderTab(frame.transform, "Tab_SAT", "SAT", new Vector2(132f, 602f), active: false, art,
                out Button sellTabBtn, out Image sellTabImg, out RectTransform sellTabRt);

            // Top-Right Gold Counter Pill inside Parchment
            GameObject goldPill = CreateSlicedImage("PlayerGoldPill", parchment.transform, art.WoodPlank, Color.white);
            SetRect(goldPill.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -14f), new Vector2(186f, 40f));
            GameObject coinObj = CreateSimpleImage("CoinIcon", goldPill.transform, art.GoldCoinIcon, Color.white);
            SetRect(coinObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(26f, 26f));
            TextMeshProUGUI goldTxt = CreateTMP("GoldText", goldPill.transform, "500g", 21f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Right);
            SetRect(goldTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-14f, 0f), new Vector2(-54f, 0f));
            AddDarkShadow(goldTxt.gameObject);

            // Right-Side Golden Vertical Scrollbar
            GameObject scrollbarGo = CreateSlicedImage("RightScrollbar", parchment.transform, art.SliderTrack, Color.white);
            SetRect(scrollbarGo.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, -26f), new Vector2(14f, 444f));
            Scrollbar scrollbar = scrollbarGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            GameObject slidingArea = new GameObject("Sliding Area", typeof(RectTransform));
            slidingArea.transform.SetParent(scrollbarGo.transform, false);
            SetRect(slidingArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2f, -8f));
            GameObject handleGo = CreateSlicedImage("Handle", slidingArea.transform, art.SliderFillGold, Color.white);
            SetRect(handleGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            scrollbar.handleRect = handleGo.GetComponent<RectTransform>();
            scrollbar.targetGraphic = handleGo.GetComponent<Image>();

            // ScrollRect for Item Rows
            GameObject scrollRoot = new GameObject("ShopScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollRoot.transform.SetParent(parchment.transform, false);
            SetRect(scrollRoot.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-10f, -26f), new Vector2(-54f, -76f));

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollRoot.transform, false);
            SetRect(viewport.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollRoot.GetComponent<ScrollRect>();
            sr.viewport = viewport.GetComponent<RectTransform>();
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.verticalScrollbar = scrollbar;

            TextMeshProUGUI emptySellMsg = CreateTMP("EmptySellMessage", parchment.transform, "Satılacak mahsul veya eşya yok.", 22f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(emptySellMsg.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(-60f, 0f));
            emptySellMsg.gameObject.SetActive(false);

            // 10 Pooled Shop Rows
            ShopUI.ShopRowRefs[] rowPool = new ShopUI.ShopRowRefs[10];
            for (int i = 0; i < rowPool.Length; i++)
            {
                rowPool[i] = CreateShopRow(content.transform, i, art);
            }

            // Bottom Docked "KAPAT" Button
            GameObject closeBtnGo = CreateSlicedImage("Btn_Kapat", frame.transform, art.WoodPlank, Color.white);
            SetRect(closeBtnGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(216f, 54f));
            Button closeBtn = closeBtnGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnGo.GetComponent<Image>();

            TextMeshProUGUI closeTxt = CreateTMP("Label", closeBtnGo.transform, "KAPAT", 26f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(closeTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(closeTxt.gameObject);
            closeTxt.raycastTarget = false;

            backdrop.SetActive(false);

            // Wire ShopUI
            ShopUI ctrl = root.AddComponent<ShopUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("_playerGoldText").objectReferenceValue = goldTxt;
            so.FindProperty("_itemDatabase").objectReferenceValue = db;
            so.FindProperty("_emptySellMessage").objectReferenceValue = emptySellMsg.gameObject;

            so.FindProperty("_activeTabSprite").objectReferenceValue = art.TabActiveParchment;
            so.FindProperty("_inactiveTabSprite").objectReferenceValue = art.TabInactiveTan;
            so.FindProperty("_buyTabButton").objectReferenceValue = buyTabBtn;
            so.FindProperty("_buyTabImage").objectReferenceValue = buyTabImg;
            so.FindProperty("_buyTabRect").objectReferenceValue = buyTabRt;
            so.FindProperty("_sellTabButton").objectReferenceValue = sellTabBtn;
            so.FindProperty("_sellTabImage").objectReferenceValue = sellTabImg;
            so.FindProperty("_sellTabRect").objectReferenceValue = sellTabRt;

            SerializedProperty catProp = so.FindProperty("_buyCatalog");
            catProp.arraySize = catalog.Length;
            for (int i = 0; i < catalog.Length; i++)
            {
                SerializedProperty el = catProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Item").objectReferenceValue = catalog[i].Item;
                el.FindPropertyRelative("BuyPrice").intValue = catalog[i].BuyPrice;
            }

            SerializedProperty poolProp = so.FindProperty("_rowPool");
            poolProp.arraySize = rowPool.Length;
            for (int i = 0; i < rowPool.Length; i++)
            {
                SerializedProperty rp = poolProp.GetArrayElementAtIndex(i);
                rp.FindPropertyRelative("Root").objectReferenceValue = rowPool[i].Root;
                rp.FindPropertyRelative("ItemIcon").objectReferenceValue = rowPool[i].ItemIcon;
                rp.FindPropertyRelative("ItemNameText").objectReferenceValue = rowPool[i].ItemNameText;
                rp.FindPropertyRelative("UnitPriceText").objectReferenceValue = rowPool[i].UnitPriceText;
                rp.FindPropertyRelative("TotalPriceText").objectReferenceValue = rowPool[i].TotalPriceText;
                rp.FindPropertyRelative("DecrementButton").objectReferenceValue = rowPool[i].DecrementButton;
                rp.FindPropertyRelative("IncrementButton").objectReferenceValue = rowPool[i].IncrementButton;
                rp.FindPropertyRelative("QuantitySlider").objectReferenceValue = rowPool[i].QuantitySlider;
                rp.FindPropertyRelative("MinQtyText").objectReferenceValue = rowPool[i].MinQtyText;
                rp.FindPropertyRelative("MaxQtyText").objectReferenceValue = rowPool[i].MaxQtyText;
                rp.FindPropertyRelative("ActionButton").objectReferenceValue = rowPool[i].ActionButton;
                rp.FindPropertyRelative("ActionButtonText").objectReferenceValue = rowPool[i].ActionButtonText;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void CreateFolderTab(
            Transform parent,
            string name,
            string title,
            Vector2 bottomPos,
            bool active,
            UIRusticArtGenerator.ArtBundle art,
            out Button btn,
            out Image img,
            out RectTransform rt)
        {
            GameObject go = CreateSlicedImage(name, parent, active ? art.TabActiveParchment : art.TabInactiveTan, Color.white);
            rt = go.GetComponent<RectTransform>();
            SetRect(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), bottomPos, new Vector2(256f, active ? 52f : 44f));
            img = go.GetComponent<Image>();

            btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            TextMeshProUGUI txt = CreateTMP("Label", go.transform, title, 22f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero);
            txt.raycastTarget = false;
        }

        private static ShopUI.ShopRowRefs CreateShopRow(Transform parent, int index, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject rowGo = CreateSlicedImage($"ShopRow_{index + 1}", parent, art.WoodPlank, Color.white);
            rowGo.GetComponent<RectTransform>().sizeDelta = new Vector2(496f, 96f);

            // Left Item Icon
            GameObject iconObj = CreateSimpleImage("ItemIcon", rowGo.transform, art.ShopTomatoSeedIcon, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(66f, 66f));

            // Top Line: Name | Unit Price | Total Price
            TextMeshProUGUI nameTxt = CreateTMP("ItemName", rowGo.transform, "Domates Tohumu", 19f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Left);
            SetRect(nameTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -10f), new Vector2(210f, 26f));
            AddDarkShadow(nameTxt.gameObject);

            TextMeshProUGUI unitTxt = CreateTMP("UnitPrice", rowGo.transform, "20g", 19f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(unitTxt.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(328f, -10f), new Vector2(68f, 26f));
            AddDarkShadow(unitTxt.gameObject);

            TextMeshProUGUI totalTxt = CreateTMP("TotalPrice", rowGo.transform, "20g", 20f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Right);
            SetRect(totalTxt.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -10f), new Vector2(104f, 26f));
            AddDarkShadow(totalTxt.gameObject);

            // Bottom Line: [-] [Slider] [+] [SATIN AL]
            Button decBtn = CreateMiniStepBtn(rowGo.transform, "Btn_Dec", "-", new Vector2(108f, 34f), art);

            // Slider
            GameObject sliderGo = new GameObject("QtySlider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(rowGo.transform, false);
            SetRect(sliderGo.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(216f, 34f), new Vector2(168f, 30f));

            GameObject bgGo = CreateSlicedImage("Background", sliderGo.transform, art.SliderTrack, Color.white);
            SetRect(bgGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 14f));
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            SetRect(fillArea.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-4f, 10f));
            GameObject fillGo = CreateSlicedImage("Fill", fillArea.transform, art.SliderFillGold, Color.white);
            SetRect(fillGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            SetRect(handleArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-18f, 0f));
            GameObject handleGo = CreateSlicedImage("Handle", handleArea.transform, art.SliderKnob, Color.white);
            SetRect(handleGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 0f));

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleGo.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            slider.minValue = 1;
            slider.maxValue = 999;

            Button incBtn = CreateMiniStepBtn(rowGo.transform, "Btn_Inc", "+", new Vector2(324f, 34f), art);

            // Min/Max small labels under slider ends
            TextMeshProUGUI minTxt = CreateTMP("MinTxt", rowGo.transform, "1", 12.5f, FontStyles.Bold, UITheme.TextMutedOnDark, TextAlignmentOptions.Left);
            SetRect(minTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(134f, 6f), new Vector2(40f, 16f));

            TextMeshProUGUI maxTxt = CreateTMP("MaxTxt", rowGo.transform, "999", 12.5f, FontStyles.Bold, UITheme.TextMutedOnDark, TextAlignmentOptions.Right);
            SetRect(maxTxt.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(298f, 6f), new Vector2(44f, 16f));

            // Right Action Button ("SATIN AL" / "SAT")
            GameObject actGo = CreateSlicedImage("Btn_Action", rowGo.transform, art.DarkKeycap, Color.white);
            SetRect(actGo.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-14f, 32f), new Vector2(130f, 38f));
            Button actBtn = actGo.AddComponent<Button>();
            actBtn.targetGraphic = actGo.GetComponent<Image>();

            TextMeshProUGUI actTxt = CreateTMP("Label", actGo.transform, "SATIN AL", 17f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(actTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1.5f), Vector2.zero);
            AddDarkShadow(actTxt.gameObject);
            actTxt.raycastTarget = false;

            return new ShopUI.ShopRowRefs
            {
                Root = rowGo,
                ItemIcon = iconObj.GetComponent<Image>(),
                ItemNameText = nameTxt,
                UnitPriceText = unitTxt,
                TotalPriceText = totalTxt,
                DecrementButton = decBtn,
                IncrementButton = incBtn,
                QuantitySlider = slider,
                MinQtyText = minTxt,
                MaxQtyText = maxTxt,
                ActionButton = actBtn,
                ActionButtonText = actTxt
            };
        }

        private static Button CreateMiniStepBtn(Transform parent, string name, string label, Vector2 pos, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject go = CreateSlicedImage(name, parent, art.DarkKeycap, Color.white);
            SetRect(go.GetComponent<RectTransform>(), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), pos, new Vector2(30f, 30f));
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            TextMeshProUGUI txt = CreateTMP("Label", go.transform, label, 18f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero);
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
            outline.effectDistance = new Vector2(1.4f, -1.4f);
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
