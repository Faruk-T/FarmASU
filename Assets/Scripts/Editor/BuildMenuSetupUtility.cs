#if UNITY_EDITOR
using System.IO;
using FarmASU.Farming;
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
    /// Builds Assets/Prefabs/UI/BuildMenuUI.prefab matching the Cozy Rustic Farm Build Menu
    /// mockup 1:1 (top "Yerleştirme Modu Etkin" hint bar + bottom 5-tab compact build bar)
    /// and wires it into the active scene.
    /// </summary>
    public static class BuildMenuSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/BuildMenuUI.prefab";

        [MenuItem("Valley of Legacy/UI/Setup Build Menu (İnşa Modu) & Prefab")]
        public static void SetupBuildMenuAndPrefab()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[BuildMenuSetup] Lütfen önce Play modundan çıkın.");
                return;
            }

            if (!Directory.Exists(PrefabsFolder)) Directory.CreateDirectory(PrefabsFolder);

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

            GameObject prefab = BuildMenuPrefab(art);
            InstantiateOrReplace(prefab, canvasTransform, "BuildMenuUI");

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[BuildMenuSetup] BuildMenuUI.prefab created in Assets/Prefabs/UI/ and linked in active scene!");
        }

        [MenuItem("Valley of Legacy/UI/Toggle İnşa Modu Preview (Edit Mode)")]
        public static void ToggleBuildMenuPreviewInEditor()
        {
            BuildMenuUI bm = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
            if (bm == null)
            {
                Debug.LogWarning("[BuildMenuSetup] BuildMenuUI not found in active scene. Run 'Setup Build Menu (İnşa Modu) & Prefab' first.");
                return;
            }

            Transform bar = bm.transform.Find("BottomBuildBar");
            Transform hint = bm.transform.Find("PlacementHintBar");
            if (bar != null)
            {
                bool next = !bar.gameObject.activeSelf;
                Undo.RecordObject(bar.gameObject, "Toggle BuildMenu Preview");
                bar.gameObject.SetActive(next);
                if (hint != null)
                {
                    Undo.RecordObject(hint.gameObject, "Toggle PlacementHint Preview");
                    hint.gameObject.SetActive(next);
                }
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        private static GameObject BuildMenuPrefab(UIRusticArtGenerator.ArtBundle art)
        {
            GameObject root = new GameObject("BuildMenuUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // ---------------- TOP FLOATING "Yerleştirme Modu Etkin" BAR ----------------
            GameObject hintBar = CreateSimpleImage("PlacementHintBar", root.transform, null, new Color32(42, 34, 26, 224));
            SetRect(hintBar.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(620f, 64f));
            Outline hintOutline = hintBar.AddComponent<Outline>();
            hintOutline.effectColor = new Color32(28, 20, 12, 240);
            hintOutline.effectDistance = new Vector2(2f, -2f);

            GameObject hintTitleTab = CreateSimpleImage("HintTitleTab", hintBar.transform, null, new Color32(52, 42, 32, 240));
            SetRect(hintTitleTab.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(280f, 34f));
            TextMeshProUGUI hintTitleTxt = CreateTMP("Label", hintTitleTab.transform, "Yerleştirme Modu Etkin", 21f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(hintTitleTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject pillsRow = new GameObject("PillsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pillsRow.transform.SetParent(hintBar.transform, false);
            SetRect(pillsRow.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -12f));
            HorizontalLayoutGroup pHlg = pillsRow.GetComponent<HorizontalLayoutGroup>();
            pHlg.spacing = 14f;
            pHlg.childAlignment = TextAnchor.MiddleCenter;
            pHlg.childControlWidth = false;
            pHlg.childControlHeight = false;

            CreateHintPill(pillsRow.transform, "[Sol Tık] Yerleştir", 174f, art);
            CreateHintPill(pillsRow.transform, "[R] 90° Döndür", 162f, art);
            CreateHintPill(pillsRow.transform, "[Sağ Tık / Esc] İptal", 214f, art);

            // ---------------- BOTTOM COMPACT BUILD BAR ----------------
            GameObject bottomBar = CreateSlicedImage("BottomBuildBar", root.transform, art.WoodFrame, Color.white);
            SetRect(bottomBar.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(1040f, 212f));
            AddFourCornerBrackets(bottomBar.transform, art.CornerBracketTL, 38f, 3f);

            // Inner Parchment Sheet + 4 Botanical Flourishes
            GameObject parchment = CreateSlicedImage("BuildParchmentSheet", bottomBar.transform, art.ParchmentCard, Color.white);
            SetRect(parchment.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(986f, 162f));
            AddFourFlourishes(parchment.transform, art.ParchmentFlourishTL, 36f, 6f);

            // 5 Category Tabs rendered AFTER parchment so active tab blends cleanly into parchment
            string[] tabTitles = { "ÇİTLER", "TARLA", "YAPILAR", "DEKOR", "HAYVANLAR" };
            Button[] tabBtns = new Button[5];
            Image[] tabImgs = new Image[5];
            RectTransform[] tabRts = new RectTransform[5];
            float startX = -348f;
            for (int i = 0; i < 5; i++)
            {
                bool active = (i == 2); // YAPILAR default
                CreateCategoryTab(
                    bottomBar.transform,
                    $"Tab_{tabTitles[i]}",
                    tabTitles[i],
                    new Vector2(startX + i * 174f, 174f),
                    active,
                    art,
                    out tabBtns[i],
                    out tabImgs[i],
                    out tabRts[i]);
            }

            // 4 Build Cards Row inside Parchment
            GameObject cardsRow = new GameObject("CardsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            cardsRow.transform.SetParent(parchment.transform, false);
            SetRect(cardsRow.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-44f, -14f));

            HorizontalLayoutGroup cHlg = cardsRow.GetComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 24f;
            cHlg.childAlignment = TextAnchor.MiddleCenter;
            cHlg.childControlWidth = false;
            cHlg.childControlHeight = false;

            BuildMenuUI.BuildCardRefs[] cardRefs = new BuildMenuUI.BuildCardRefs[4];
            for (int i = 0; i < 4; i++)
            {
                cardRefs[i] = CreateBuildCard(cardsRow.transform, $"BuildCard_{i + 1}", art);
            }

            hintBar.SetActive(false);
            bottomBar.SetActive(false);

            BuildMenuUI.BuildItemDef[] catalog = BuildDefaultCatalog(art);

            // Wire BuildMenuUI
            BuildMenuUI ctrl = root.AddComponent<BuildMenuUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_menuRoot").objectReferenceValue = bottomBar;
            so.FindProperty("_placementHintBarRoot").objectReferenceValue = hintBar;
            so.FindProperty("_activeTabSprite").objectReferenceValue = art.TabActiveParchment;
            so.FindProperty("_inactiveTabSprite").objectReferenceValue = art.TabInactiveTan;

            AssignArray(so.FindProperty("_tabButtons"), tabBtns);
            AssignArray(so.FindProperty("_tabImages"), tabImgs);
            AssignArray(so.FindProperty("_tabRects"), tabRts);

            SerializedProperty cardsProp = so.FindProperty("_cardSlots");
            cardsProp.arraySize = cardRefs.Length;
            for (int i = 0; i < cardRefs.Length; i++)
            {
                SerializedProperty cp = cardsProp.GetArrayElementAtIndex(i);
                cp.FindPropertyRelative("CardButton").objectReferenceValue = cardRefs[i].CardButton;
                cp.FindPropertyRelative("CardBackground").objectReferenceValue = cardRefs[i].CardBackground;
                cp.FindPropertyRelative("TitleText").objectReferenceValue = cardRefs[i].TitleText;
                cp.FindPropertyRelative("IconImage").objectReferenceValue = cardRefs[i].IconImage;
                cp.FindPropertyRelative("WoodCostGroup").objectReferenceValue = cardRefs[i].WoodCostGroup;
                cp.FindPropertyRelative("WoodCostText").objectReferenceValue = cardRefs[i].WoodCostText;
                cp.FindPropertyRelative("StoneCostGroup").objectReferenceValue = cardRefs[i].StoneCostGroup;
                cp.FindPropertyRelative("StoneCostText").objectReferenceValue = cardRefs[i].StoneCostText;
                cp.FindPropertyRelative("WheatCostGroup").objectReferenceValue = cardRefs[i].WheatCostGroup;
                cp.FindPropertyRelative("WheatCostText").objectReferenceValue = cardRefs[i].WheatCostText;
                cp.FindPropertyRelative("GoldCostGroup").objectReferenceValue = cardRefs[i].GoldCostGroup;
                cp.FindPropertyRelative("GoldCostText").objectReferenceValue = cardRefs[i].GoldCostText;
            }

            SerializedProperty catProp = so.FindProperty("_catalog");
            catProp.arraySize = catalog.Length;
            for (int i = 0; i < catalog.Length; i++)
            {
                SerializedProperty el = catProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Id").stringValue = catalog[i].Id;
                el.FindPropertyRelative("DisplayName").stringValue = catalog[i].DisplayName;
                el.FindPropertyRelative("Category").enumValueIndex = (int)catalog[i].Category;
                el.FindPropertyRelative("Icon").objectReferenceValue = catalog[i].Icon;
                el.FindPropertyRelative("WoodCost").intValue = catalog[i].WoodCost;
                el.FindPropertyRelative("StoneCost").intValue = catalog[i].StoneCost;
                el.FindPropertyRelative("WheatCost").intValue = catalog[i].WheatCost;
                el.FindPropertyRelative("GoldCost").intValue = catalog[i].GoldCost;
                el.FindPropertyRelative("WorldSize").vector3Value = catalog[i].WorldSize;
                el.FindPropertyRelative("StructureColor").colorValue = catalog[i].StructureColor;
            }

            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static BuildMenuUI.BuildItemDef[] BuildDefaultCatalog(UIRusticArtGenerator.ArtBundle art)
        {
            return new[]
            {
                // YAPILAR (Structures — shown in mockup!)
                new BuildMenuUI.BuildItemDef { Id = "barn", DisplayName = "Ahır", Category = BuildMenuUI.BuildCategory.Structures, Icon = art.BarnIcon, WoodCost = 50, StoneCost = 20, GoldCost = 250, WorldSize = new Vector3(3.2f, 2.4f, 3.2f), StructureColor = new Color32(174, 62, 48, 255) },
                new BuildMenuUI.BuildItemDef { Id = "house_upgrade", DisplayName = "Ev Yükseltme", Category = BuildMenuUI.BuildCategory.Structures, Icon = art.HouseUpgradeIcon, WoodCost = 100, StoneCost = 50, GoldCost = 1000, WorldSize = new Vector3(3.6f, 2.8f, 3.6f), StructureColor = new Color32(212, 178, 134, 255) },
                new BuildMenuUI.BuildItemDef { Id = "well", DisplayName = "Kuyu", Category = BuildMenuUI.BuildCategory.Structures, Icon = art.WellIcon, StoneCost = 30, GoldCost = 150, WorldSize = new Vector3(1.5f, 1.8f, 1.5f), StructureColor = new Color32(146, 152, 160, 255) },
                new BuildMenuUI.BuildItemDef { Id = "scarecrow", DisplayName = "Korkuluk", Category = BuildMenuUI.BuildCategory.Structures, Icon = art.ScarecrowIcon, WheatCost = 10, WoodCost = 5, GoldCost = 50, WorldSize = new Vector3(0.8f, 1.9f, 0.8f), StructureColor = new Color32(198, 138, 66, 255) },

                // ÇİTLER (Fences)
                new BuildMenuUI.BuildItemDef { Id = "wood_fence", DisplayName = "Ahşap Çit", Category = BuildMenuUI.BuildCategory.Fences, Icon = art.FenceIcon, WoodCost = 4, GoldCost = 10, WorldSize = new Vector3(1.8f, 1.1f, 0.25f), StructureColor = new Color32(146, 98, 54, 255) },
                new BuildMenuUI.BuildItemDef { Id = "fence_gate", DisplayName = "Çit Kapısı", Category = BuildMenuUI.BuildCategory.Fences, Icon = art.FenceIcon, WoodCost = 6, GoldCost = 20, WorldSize = new Vector3(1.8f, 1.2f, 0.3f), StructureColor = new Color32(168, 114, 64, 255) },
                new BuildMenuUI.BuildItemDef { Id = "stone_wall", DisplayName = "Taş Duvar", Category = BuildMenuUI.BuildCategory.Fences, Icon = art.StonePathIcon, StoneCost = 6, GoldCost = 25, WorldSize = new Vector3(1.8f, 1.2f, 0.4f), StructureColor = new Color32(142, 148, 156, 255) },
                new BuildMenuUI.BuildItemDef { Id = "corner_post", DisplayName = "Köşe Direği", Category = BuildMenuUI.BuildCategory.Fences, Icon = art.WoodLogIcon, WoodCost = 2, GoldCost = 5, WorldSize = new Vector3(0.4f, 1.3f, 0.4f), StructureColor = new Color32(126, 82, 42, 255) },

                // TARLA (Farming)
                new BuildMenuUI.BuildItemDef
                {
                    Id = "soil_plot",
                    DisplayName = "Toprak",
                    Category = BuildMenuUI.BuildCategory.Farming,
                    Icon = art.CropGrowthIcon,
                    InventoryItemId = SoilPlotPlacer.DrySoilItemId,
                    InventoryItemCost = 1,
                    WorldSize = new Vector3(1.5f, 0.2f, 1.5f),
                    StructureColor = new Color32(102, 71, 43, 255)
                },
                new BuildMenuUI.BuildItemDef { Id = "compost_bin", DisplayName = "Gübre Kutusu", Category = BuildMenuUI.BuildCategory.Farming, Icon = art.FertilizerIcon, WoodCost = 10, WheatCost = 4, GoldCost = 40, WorldSize = new Vector3(1.2f, 1.0f, 1.2f), StructureColor = new Color32(138, 96, 54, 255) },
                new BuildMenuUI.BuildItemDef { Id = "water_trough", DisplayName = "Sulama Yalağı", Category = BuildMenuUI.BuildCategory.Farming, Icon = art.WaterDropIcon, StoneCost = 12, GoldCost = 60, WorldSize = new Vector3(1.8f, 0.7f, 0.9f), StructureColor = new Color32(128, 144, 158, 255) },
                new BuildMenuUI.BuildItemDef { Id = "storage_chest", DisplayName = "Tarla Sandığı", Category = BuildMenuUI.BuildCategory.Farming, Icon = art.ChestIcon, WoodCost = 12, GoldCost = 50, WorldSize = new Vector3(1.1f, 0.8f, 0.8f), StructureColor = new Color32(158, 106, 56, 255) },

                // DEKOR (Decor)
                new BuildMenuUI.BuildItemDef { Id = "stone_path", DisplayName = "Taş Yol", Category = BuildMenuUI.BuildCategory.Decor, Icon = art.StonePathIcon, StoneCost = 3, GoldCost = 5, WorldSize = new Vector3(1.4f, 0.1f, 1.4f), StructureColor = new Color32(168, 174, 182, 255) },
                new BuildMenuUI.BuildItemDef { Id = "wood_bench", DisplayName = "Ahşap Bank", Category = BuildMenuUI.BuildCategory.Decor, Icon = art.WoodLogIcon, WoodCost = 8, GoldCost = 30, WorldSize = new Vector3(1.8f, 0.8f, 0.7f), StructureColor = new Color32(144, 94, 52, 255) },
                new BuildMenuUI.BuildItemDef { Id = "lantern_post", DisplayName = "Fener Direği", Category = BuildMenuUI.BuildCategory.Decor, Icon = art.SunIcon, WoodCost = 6, StoneCost = 4, GoldCost = 45, WorldSize = new Vector3(0.4f, 2.2f, 0.4f), StructureColor = new Color32(232, 188, 86, 255) },
                new BuildMenuUI.BuildItemDef { Id = "flower_box", DisplayName = "Çiçeklik", Category = BuildMenuUI.BuildCategory.Decor, Icon = art.SeedBagIcon, WoodCost = 4, WheatCost = 2, GoldCost = 20, WorldSize = new Vector3(1.2f, 0.6f, 0.6f), StructureColor = new Color32(118, 168, 74, 255) },

                // HAYVANLAR (Animals)
                new BuildMenuUI.BuildItemDef { Id = "chicken_coop", DisplayName = "Tavuk Kümesi", Category = BuildMenuUI.BuildCategory.Animals, Icon = art.HouseUpgradeIcon, WoodCost = 30, StoneCost = 10, GoldCost = 180, WorldSize = new Vector3(2.4f, 1.8f, 2.2f), StructureColor = new Color32(198, 128, 72, 255) },
                new BuildMenuUI.BuildItemDef { Id = "feed_trough", DisplayName = "Yemlik", Category = BuildMenuUI.BuildCategory.Animals, Icon = art.WheatIcon, WoodCost = 8, WheatCost = 5, GoldCost = 35, WorldSize = new Vector3(1.6f, 0.6f, 0.7f), StructureColor = new Color32(162, 114, 62, 255) },
                new BuildMenuUI.BuildItemDef { Id = "beehive", DisplayName = "Arı Kovanı", Category = BuildMenuUI.BuildCategory.Animals, Icon = art.ChestIcon, WoodCost = 14, GoldCost = 90, WorldSize = new Vector3(0.9f, 1.2f, 0.9f), StructureColor = new Color32(218, 174, 72, 255) },
                new BuildMenuUI.BuildItemDef { Id = "animal_pen", DisplayName = "Hayvan Ağılı", Category = BuildMenuUI.BuildCategory.Animals, Icon = art.BarnIcon, WoodCost = 40, StoneCost = 15, GoldCost = 220, WorldSize = new Vector3(3.0f, 1.4f, 3.0f), StructureColor = new Color32(158, 92, 54, 255) }
            };
        }

        private static void CreateHintPill(Transform parent, string label, float width, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject pill = CreateSlicedImage("HintPill", parent, art.WoodPlank, Color.white);
            pill.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 40f);
            TextMeshProUGUI txt = CreateTMP("Label", pill.transform, label, 17.5f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, 0f));
            AddDarkShadow(txt.gameObject);
        }

        private static void CreateCategoryTab(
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
            SetRect(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), bottomPos, new Vector2(166f, active ? 52f : 44f));
            img = go.GetComponent<Image>();

            btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            TextMeshProUGUI txt = CreateTMP("Label", go.transform, title, 19f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), Vector2.zero);
            txt.raycastTarget = false;
        }

        private static BuildMenuUI.BuildCardRefs CreateBuildCard(Transform parent, string name, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject cardGo = CreateSlicedImage(name, parent, art.WoodPlank, Color.white);
            cardGo.GetComponent<RectTransform>().sizeDelta = new Vector2(212f, 138f);

            Button btn = cardGo.AddComponent<Button>();
            btn.targetGraphic = cardGo.GetComponent<Image>();

            TextMeshProUGUI titleTxt = CreateTMP("Title", cardGo.transform, "Ahır", 19f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(titleTxt.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 26f));
            AddDarkShadow(titleTxt.gameObject);
            titleTxt.raycastTarget = false;

            GameObject iconObj = CreateSimpleImage("Icon", cardGo.transform, art.BarnIcon, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(74f, 74f));
            iconObj.GetComponent<Image>().raycastTarget = false;

            GameObject costsRow = new GameObject("CostsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            costsRow.transform.SetParent(cardGo.transform, false);
            SetRect(costsRow.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-14f, 24f));
            HorizontalLayoutGroup hlg = costsRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            CreateMiniCost(costsRow.transform, "WoodCost", art.WoodLogIcon, "x50", out GameObject woodGrp, out TextMeshProUGUI woodTxt);
            CreateMiniCost(costsRow.transform, "StoneCost", art.StoneRockIcon, "x20", out GameObject stoneGrp, out TextMeshProUGUI stoneTxt);
            CreateMiniCost(costsRow.transform, "WheatCost", art.WheatIcon, "x10", out GameObject wheatGrp, out TextMeshProUGUI wheatTxt);
            CreateMiniCost(costsRow.transform, "GoldCost", art.GoldCoinIcon, "250g", out GameObject goldGrp, out TextMeshProUGUI goldTxt);

            return new BuildMenuUI.BuildCardRefs
            {
                CardButton = btn,
                CardBackground = cardGo.GetComponent<Image>(),
                TitleText = titleTxt,
                IconImage = iconObj.GetComponent<Image>(),
                WoodCostGroup = woodGrp,
                WoodCostText = woodTxt,
                StoneCostGroup = stoneGrp,
                StoneCostText = stoneTxt,
                WheatCostGroup = wheatGrp,
                WheatCostText = wheatTxt,
                GoldCostGroup = goldGrp,
                GoldCostText = goldTxt
            };
        }

        private static void CreateMiniCost(Transform parent, string name, Sprite icon, string defaultText, out GameObject group, out TextMeshProUGUI text)
        {
            group = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            group.transform.SetParent(parent, false);
            group.GetComponent<RectTransform>().sizeDelta = new Vector2(64f, 22f);

            HorizontalLayoutGroup hlg = group.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 2f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            GameObject ic = CreateSimpleImage("Icon", group.transform, icon, Color.white);
            ic.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 18f);
            ic.GetComponent<Image>().raycastTarget = false;

            text = CreateTMP("Val", group.transform, defaultText, 13.5f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Left);
            text.rectTransform.sizeDelta = new Vector2(46f, 20f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            AddDarkShadow(text.gameObject);
            text.raycastTarget = false;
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

        private static void AssignArray<T>(SerializedProperty prop, T[] items) where T : Object
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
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
