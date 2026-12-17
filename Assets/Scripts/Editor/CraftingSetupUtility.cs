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
    /// Builds Assets/Prefabs/UI/CraftingUI.prefab ("ÜRETİM") matching the Cozy Rustic Farm
    /// crafting mockup 1:1, creates craftable ItemDefinitions in ItemDatabase, and wires
    /// live InventoryController crafting + ControlsHintHUD's [C] Üretim button.
    /// </summary>
    public static class CraftingSetupUtility
    {
        private const string PrefabsFolder = "Assets/Prefabs/UI";
        private const string PrefabPath = "Assets/Prefabs/UI/CraftingUI.prefab";
        private const string UIItemsFolder = "Assets/ScriptableObjects/Definitions/UIItems";
        private const string ItemDatabasePath = "Assets/ScriptableObjects/Definitions/ItemDatabase.asset";

        [MenuItem("Valley of Legacy/UI/Setup Crafting Menu (Üretim) & Prefab")]
        public static void SetupCraftingMenuAndPrefab()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[CraftingSetup] Lütfen önce Play modundan çıkın.");
                return;
            }

            if (!Directory.Exists(PrefabsFolder)) Directory.CreateDirectory(PrefabsFolder);
            if (!Directory.Exists(UIItemsFolder)) Directory.CreateDirectory(UIItemsFolder);

            EnsureEventSystem();
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Transform canvasTransform = EnsureHUDCanvas();

            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            CraftingUI.CraftingRecipe[] recipes = EnsureCraftableItemsAndRecipes(art, db);

            GameObject prefab = BuildCraftingPrefab(art, recipes);
            GameObject inst = InstantiateOrReplace(prefab, canvasTransform, "CraftingUI");

            ControlsHintHUD hints = Object.FindAnyObjectByType<ControlsHintHUD>(FindObjectsInactive.Include);
            if (hints != null && inst != null)
            {
                SerializedObject hSo = new SerializedObject(hints);
                SerializedProperty craftProp = hSo.FindProperty("_craftingUI");
                if (craftProp != null)
                {
                    craftProp.objectReferenceValue = inst.GetComponent<CraftingUI>();
                    hSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CraftingSetup] CraftingUI.prefab ('ÜRETİM') created in Assets/Prefabs/UI/ and wired to InventoryController & [C] Üretim!");
        }

        [MenuItem("Valley of Legacy/UI/Toggle Üretim Window Preview (Edit Mode)")]
        public static void ToggleCraftingPreviewInEditor()
        {
            CraftingUI craft = Object.FindAnyObjectByType<CraftingUI>(FindObjectsInactive.Include);
            if (craft == null)
            {
                Debug.LogWarning("[CraftingSetup] CraftingUI not found in active scene. Run 'Setup Crafting Menu (Üretim) & Prefab' first.");
                return;
            }

            Transform backdrop = craft.transform.Find("WindowBackdrop");
            if (backdrop != null)
            {
                Undo.RecordObject(backdrop.gameObject, "Toggle Üretim Preview");
                backdrop.gameObject.SetActive(!backdrop.gameObject.activeSelf);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            }
        }

        private static CraftingUI.CraftingRecipe[] EnsureCraftableItemsAndRecipes(UIRusticArtGenerator.ArtBundle art, ItemDatabase db)
        {
            ItemDefinition wood = db != null ? db.GetItem("wood") : null;
            if (wood == null)
            {
                wood = CreateOrUpdateItem("wood", "Odun", 99, art.WoodLogIcon, ItemCategory.Resource, "Ağaçlardan toplanan sağlam odun.", 4);
            }

            ItemDefinition stone = db != null ? db.GetItem("stone") : null;
            if (stone == null)
            {
                stone = CreateOrUpdateItem("stone", "Taş", 99, art.StoneRockIcon, ItemCategory.Resource, "İnşa ve üretimde kullanılan işlenmemiş taş.", 5);
            }

            ItemDefinition wheat = db != null ? db.GetItem("wheat") : null;
            if (wheat == null)
            {
                wheat = CreateOrUpdateItem("wheat", "Buğday", 99, art.WheatIcon, ItemCategory.Crop, "Taze hasat edilmiş buğday.", 15);
            }

            ItemDefinition carrot = db != null ? db.GetItem("carrot") : null;
            if (carrot == null)
            {
                carrot = CreateOrUpdateItem("carrot", "Havuç", 99, art.CarrotIcon, ItemCategory.Crop, "Taze havuç.", 22);
            }

            ItemDefinition flour = CreateOrUpdateItem("flour", "Un", 99, art.FlourIcon, ItemCategory.Resource, "Buğdaydan öğütülmüş taze ekmeklik un.", 25);
            ItemDefinition fence = CreateOrUpdateItem("wood_fence", "Ahşap Çit", 99, art.FenceIcon, ItemCategory.Resource, "Tarla sınırlarını korumak için sağlam ahşap çit.", 18);
            ItemDefinition bread = CreateOrUpdateItem("bread", "Ekmek", 99, art.BreadIcon, ItemCategory.Crop, "Fırından yeni çıkmış sıcacık köy ekmeği.", 45);
            ItemDefinition stonePath = CreateOrUpdateItem("stone_path", "Taş Yol", 99, art.StonePathIcon, ItemCategory.Resource, "Çiftlik yollarını döşemek için düz taş bloklar.", 14);
            ItemDefinition chest = CreateOrUpdateItem("wood_chest", "Sandık", 20, art.ChestIcon, ItemCategory.Resource, "Eşyalarını depolamak için ahşap sandık.", 65);
            ItemDefinition fertilizer = CreateOrUpdateItem("fertilizer", "Gübre", 99, art.FertilizerIcon, ItemCategory.Resource, "Ekinlerin verimini artıran organik tarım gübresi.", 30);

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

                ItemDefinition[] toAdd = { wood, stone, wheat, carrot, flour, fence, bread, stonePath, chest, fertilizer };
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

            return new[]
            {
                new CraftingUI.CraftingRecipe
                {
                    RecipeName = "Un",
                    OutputItem = flour,
                    OutputQuantity = 1,
                    Ingredients = new[]
                    {
                        new CraftingUI.IngredientRequirement { Item = wheat, Quantity = 3 }
                    }
                },
                new CraftingUI.CraftingRecipe
                {
                    RecipeName = "Ahşap Çit",
                    OutputItem = fence,
                    OutputQuantity = 5,
                    Ingredients = new[]
                    {
                        new CraftingUI.IngredientRequirement { Item = wood, Quantity = 5 }
                    }
                },
                new CraftingUI.CraftingRecipe
                {
                    RecipeName = "Ekmek",
                    OutputItem = bread,
                    OutputQuantity = 1,
                    Ingredients = new[]
                    {
                        new CraftingUI.IngredientRequirement { Item = flour, Quantity = 2 }
                    }
                },
                new CraftingUI.CraftingRecipe
                {
                    RecipeName = "Taş Yol",
                    OutputItem = stonePath,
                    OutputQuantity = 4,
                    Ingredients = new[]
                    {
                        new CraftingUI.IngredientRequirement { Item = stone, Quantity = 4 }
                    }
                },
                new CraftingUI.CraftingRecipe
                {
                    RecipeName = "Sandık",
                    OutputItem = chest,
                    OutputQuantity = 1,
                    Ingredients = new[]
                    {
                        new CraftingUI.IngredientRequirement { Item = wood, Quantity = 8 },
                        new CraftingUI.IngredientRequirement { Item = stone, Quantity = 2 }
                    }
                },
                new CraftingUI.CraftingRecipe
                {
                    RecipeName = "Gübre",
                    OutputItem = fertilizer,
                    OutputQuantity = 2,
                    Ingredients = new[]
                    {
                        new CraftingUI.IngredientRequirement { Item = wheat, Quantity = 2 },
                        new CraftingUI.IngredientRequirement { Item = carrot, Quantity = 1 }
                    }
                }
            };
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

        private static GameObject BuildCraftingPrefab(UIRusticArtGenerator.ArtBundle art, CraftingUI.CraftingRecipe[] recipes)
        {
            GameObject root = new GameObject("CraftingUI", typeof(RectTransform));
            SetRect(root.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            GameObject backdrop = CreateSimpleImage("WindowBackdrop", root.transform, null, new Color32(14, 9, 5, 175));
            SetRect(backdrop.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Main Outer Wood Frame
            GameObject frame = CreateSlicedImage("MainWoodFrame", backdrop.transform, art.WoodFrame, Color.white);
            SetRect(frame.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080f, 606f));
            AddFourCornerBrackets(frame.transform, art.CornerBracketTL, 44f, 3f);

            // Top Header Sign ("ÜRETİM" + Crossed Hammer & Wrench Icon)
            GameObject headerSign = CreateSlicedImage("HeaderSign_Uretim", frame.transform, art.WoodPlank, Color.white);
            SetRect(headerSign.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(390f, 74f));
            AddFourCornerBrackets(headerSign.transform, art.CornerBracketTL, 24f, 2f);

            TextMeshProUGUI headerTxt = CreateTMP("HeaderTitle", headerSign.transform, "ÜRETİM", 36f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(headerTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-22f, 0f), Vector2.zero);
            AddDarkShadow(headerTxt.gameObject);

            GameObject hwIcon = CreateSimpleImage("HammerWrenchIcon", headerSign.transform, art.HammerWrenchIcon, Color.white);
            SetRect(hwIcon.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-36f, 0f), new Vector2(48f, 48f));

            // Top-Right Red Close Button ('X')
            GameObject closeBtnObj = CreateSimpleImage("CloseButton", frame.transform, art.CloseRedCircle, Color.white);
            SetRect(closeBtnObj.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-6f, -6f), new Vector2(52f, 52f));
            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnObj.GetComponent<Image>();

            // ---------------- LEFT PARCHMENT RECIPE LIST ----------------
            GameObject leftParchment = CreateSlicedImage("LeftRecipesParchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(leftParchment.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42f, -10f), new Vector2(462f, 484f));
            AddFourCornerFlourishes(leftParchment.transform, art, 42f, 8f);

            // Rustic Vertical Scrollbar on Left Edge
            GameObject scrollbarGo = CreateSlicedImage("LeftScrollbar", leftParchment.transform, art.SliderTrack, Color.white);
            SetRect(scrollbarGo.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(16f, 404f));
            Scrollbar scrollbar = scrollbarGo.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;

            GameObject slidingArea = new GameObject("Sliding Area", typeof(RectTransform));
            slidingArea.transform.SetParent(scrollbarGo.transform, false);
            SetRect(slidingArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2f, -8f));

            GameObject handleGo = CreateSlicedImage("Handle", slidingArea.transform, art.SliderFillGold, Color.white);
            SetRect(handleGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            scrollbar.handleRect = handleGo.GetComponent<RectTransform>();
            scrollbar.targetGraphic = handleGo.GetComponent<Image>();

            // ScrollRect Viewport
            GameObject scrollRoot = new GameObject("RecipesScrollView", typeof(RectTransform), typeof(ScrollRect));
            scrollRoot.transform.SetParent(leftParchment.transform, false);
            SetRect(scrollRoot.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(14f, 0f), new Vector2(-62f, -44f));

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
            contentRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup contentVlg = content.GetComponent<VerticalLayoutGroup>();
            contentVlg.spacing = 10f;
            contentVlg.padding = new RectOffset(4, 4, 4, 4);
            contentVlg.childAlignment = TextAnchor.UpperCenter;
            contentVlg.childControlWidth = false;
            contentVlg.childControlHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollRoot.GetComponent<ScrollRect>();
            sr.viewport = viewport.GetComponent<RectTransform>();
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.verticalScrollbar = scrollbar;

            CraftingUI.RecipeRowRefs[] rowRefs = new CraftingUI.RecipeRowRefs[recipes.Length];
            for (int i = 0; i < recipes.Length; i++)
            {
                rowRefs[i] = CreateRecipeRow(content.transform, recipes[i], art);
            }

            // ---------------- RIGHT PARCHMENT DETAIL CARD ----------------
            GameObject rightParchment = CreateSlicedImage("RightDetailParchment", frame.transform, art.ParchmentCard, Color.white);
            SetRect(rightParchment.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-42f, -10f), new Vector2(518f, 484f));
            AddFourCornerFlourishes(rightParchment.transform, art, 42f, 8f);

            GameObject outputIconObj = CreateSimpleImage("OutputIcon", rightParchment.transform, recipes[0].OutputItem.Icon, Color.white);
            SetRect(outputIconObj.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(106f, 106f));

            TextMeshProUGUI outputTitle = CreateTMP("OutputTitle", rightParchment.transform, "Un x1", 31f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(outputTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(-48f, 40f));

            TextMeshProUGUI reqHeading = CreateTMP("RequiredHeader", rightParchment.transform, "Gerekli Malzemeler", 22f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(reqHeading.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -182f), new Vector2(-48f, 32f));

            GameObject topDiv = CreateSimpleImage("Divider", rightParchment.transform, null, UITheme.ParchmentDivider);
            SetRect(topDiv.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -216f), new Vector2(-72f, 2f));

            // 2 Ingredient Slots
            CraftingUI.IngredientRowRefs[] ingRows = new CraftingUI.IngredientRowRefs[2];
            ingRows[0] = CreateIngredientRow(rightParchment.transform, "Ingredient_1", -242f, art);
            ingRows[1] = CreateIngredientRow(rightParchment.transform, "Ingredient_2", -286f, art);

            // Quantity Selector Row (+ | 1 | / | 5 | Max)
            GameObject qtyRow = new GameObject("QuantitySelectorRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            qtyRow.transform.SetParent(rightParchment.transform, false);
            SetRect(qtyRow.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(264f, 44f));

            HorizontalLayoutGroup qHlg = qtyRow.GetComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 6f;
            qHlg.childAlignment = TextAnchor.MiddleCenter;
            qHlg.childControlWidth = false;
            qHlg.childControlHeight = false;

            Button incBtn = CreateSmallSquareBtn(qtyRow.transform, "Btn_Plus", "+", 42f, art, out _);
            Button qty1Btn = CreateSmallSquareBtn(qtyRow.transform, "Btn_Qty1", "1", 46f, art, out TextMeshProUGUI qty1Txt);

            TextMeshProUGUI slashTxt = CreateTMP("Slash", qtyRow.transform, "/", 26f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            slashTxt.rectTransform.sizeDelta = new Vector2(18f, 40f);

            Button qty5Btn = CreateSmallSquareBtn(qtyRow.transform, "Btn_Qty5", "5", 46f, art, out TextMeshProUGUI qty5Txt);
            Button qtyMaxBtn = CreateSmallSquareBtn(qtyRow.transform, "Btn_Max", "Max", 68f, art, out _);

            // Bottom "Üret" Button
            GameObject craftBtnGo = CreateSlicedImage("Btn_Uret", rightParchment.transform, art.WoodPlank, Color.white);
            SetRect(craftBtnGo.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(252f, 58f));
            AddFourCornerBrackets(craftBtnGo.transform, art.CornerBracketTL, 20f, 2f);
            Button craftBtn = craftBtnGo.AddComponent<Button>();
            craftBtn.targetGraphic = craftBtnGo.GetComponent<Image>();

            TextMeshProUGUI craftBtnTxt = CreateTMP("Label", craftBtnGo.transform, "Üret", 27f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Center);
            SetRect(craftBtnTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            AddDarkShadow(craftBtnTxt.gameObject);
            craftBtnTxt.raycastTarget = false;

            backdrop.SetActive(false);

            // Wire CraftingUI Serialized Fields
            CraftingUI ctrl = root.AddComponent<CraftingUI>();
            SerializedObject so = new SerializedObject(ctrl);
            so.FindProperty("_windowRoot").objectReferenceValue = backdrop;
            so.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("_craftableBadgeSprite").objectReferenceValue = art.CircleCheckBadge;
            so.FindProperty("_uncraftableBadgeSprite").objectReferenceValue = art.CircleCrossBadge;

            SerializedProperty recipesProp = so.FindProperty("_recipes");
            recipesProp.arraySize = recipes.Length;
            for (int i = 0; i < recipes.Length; i++)
            {
                SerializedProperty rProp = recipesProp.GetArrayElementAtIndex(i);
                rProp.FindPropertyRelative("RecipeName").stringValue = recipes[i].RecipeName;
                rProp.FindPropertyRelative("OutputItem").objectReferenceValue = recipes[i].OutputItem;
                rProp.FindPropertyRelative("OutputQuantity").intValue = recipes[i].OutputQuantity;

                SerializedProperty ingProp = rProp.FindPropertyRelative("Ingredients");
                ingProp.arraySize = recipes[i].Ingredients.Length;
                for (int j = 0; j < recipes[i].Ingredients.Length; j++)
                {
                    SerializedProperty iEl = ingProp.GetArrayElementAtIndex(j);
                    iEl.FindPropertyRelative("Item").objectReferenceValue = recipes[i].Ingredients[j].Item;
                    iEl.FindPropertyRelative("Quantity").intValue = recipes[i].Ingredients[j].Quantity;
                }
            }

            SerializedProperty rowRefsProp = so.FindProperty("_recipeRows");
            rowRefsProp.arraySize = rowRefs.Length;
            for (int i = 0; i < rowRefs.Length; i++)
            {
                SerializedProperty rr = rowRefsProp.GetArrayElementAtIndex(i);
                rr.FindPropertyRelative("RowButton").objectReferenceValue = rowRefs[i].RowButton;
                rr.FindPropertyRelative("RowBackground").objectReferenceValue = rowRefs[i].RowBackground;
                rr.FindPropertyRelative("ItemIcon").objectReferenceValue = rowRefs[i].ItemIcon;
                rr.FindPropertyRelative("RecipeNameText").objectReferenceValue = rowRefs[i].RecipeNameText;
                rr.FindPropertyRelative("StatusBadge").objectReferenceValue = rowRefs[i].StatusBadge;
            }

            so.FindProperty("_outputIcon").objectReferenceValue = outputIconObj.GetComponent<Image>();
            so.FindProperty("_outputTitleText").objectReferenceValue = outputTitle;

            SerializedProperty ingRowsProp = so.FindProperty("_ingredientRows");
            ingRowsProp.arraySize = ingRows.Length;
            for (int i = 0; i < ingRows.Length; i++)
            {
                SerializedProperty ir = ingRowsProp.GetArrayElementAtIndex(i);
                ir.FindPropertyRelative("Root").objectReferenceValue = ingRows[i].Root;
                ir.FindPropertyRelative("Icon").objectReferenceValue = ingRows[i].Icon;
                ir.FindPropertyRelative("NameAndRequiredText").objectReferenceValue = ingRows[i].NameAndRequiredText;
                ir.FindPropertyRelative("OwnedCountText").objectReferenceValue = ingRows[i].OwnedCountText;
            }

            so.FindProperty("_incrementButton").objectReferenceValue = incBtn;
            so.FindProperty("_qty1Button").objectReferenceValue = qty1Btn;
            so.FindProperty("_qty5Button").objectReferenceValue = qty5Btn;
            so.FindProperty("_qtyMaxButton").objectReferenceValue = qtyMaxBtn;
            so.FindProperty("_qty1Text").objectReferenceValue = qty1Txt;
            so.FindProperty("_qty5Text").objectReferenceValue = qty5Txt;
            so.FindProperty("_craftButton").objectReferenceValue = craftBtn;
            so.FindProperty("_craftButtonBg").objectReferenceValue = craftBtnGo.GetComponent<Image>();
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static CraftingUI.RecipeRowRefs CreateRecipeRow(Transform parent, CraftingUI.CraftingRecipe recipe, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject rowGo = CreateSlicedImage($"Recipe_{recipe.RecipeName}", parent, art.WoodPlank, Color.white);
            rowGo.GetComponent<RectTransform>().sizeDelta = new Vector2(378f, 64f);
            AddFourCornerBrackets(rowGo.transform, art.CornerBracketTL, 18f, 2f);

            Button btn = rowGo.AddComponent<Button>();
            btn.targetGraphic = rowGo.GetComponent<Image>();

            GameObject iconObj = CreateSimpleImage("Icon", rowGo.transform, recipe.OutputItem.Icon, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(44f, 44f));
            iconObj.GetComponent<Image>().raycastTarget = false;

            TextMeshProUGUI nameTxt = CreateTMP("Name", rowGo.transform, recipe.RecipeName, 22f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.Left);
            SetRect(nameTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(74f, 0f), new Vector2(-128f, 0f));
            AddDarkShadow(nameTxt.gameObject);
            nameTxt.raycastTarget = false;

            GameObject badgeObj = CreateSimpleImage("StatusBadge", rowGo.transform, art.CircleCheckBadge, Color.white);
            SetRect(badgeObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(30f, 30f));
            badgeObj.GetComponent<Image>().raycastTarget = false;

            return new CraftingUI.RecipeRowRefs
            {
                RowButton = btn,
                RowBackground = rowGo.GetComponent<Image>(),
                ItemIcon = iconObj.GetComponent<Image>(),
                RecipeNameText = nameTxt,
                StatusBadge = badgeObj.GetComponent<Image>()
            };
        }

        private static CraftingUI.IngredientRowRefs CreateIngredientRow(Transform parent, string name, float yFromTop, UIRusticArtGenerator.ArtBundle art)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            SetRect(row.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, yFromTop), new Vector2(-96f, 40f));

            GameObject iconObj = CreateSimpleImage("Icon", row.transform, art.WoodLogIcon, Color.white);
            SetRect(iconObj.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(36f, 36f));

            TextMeshProUGUI reqTxt = CreateTMP("ReqText", row.transform, "Odun x5", 22f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Left);
            SetRect(reqTxt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(52f, 0f), new Vector2(-130f, 0f));

            TextMeshProUGUI ownedTxt = CreateTMP("OwnedText", row.transform, "12", 24f, FontStyles.Bold, UITheme.LeafGreen, TextAlignmentOptions.Right);
            SetRect(ownedTxt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(72f, 0f));

            return new CraftingUI.IngredientRowRefs
            {
                Root = row,
                Icon = iconObj.GetComponent<Image>(),
                NameAndRequiredText = reqTxt,
                OwnedCountText = ownedTxt
            };
        }

        private static Button CreateSmallSquareBtn(Transform parent, string name, string label, float width, UIRusticArtGenerator.ArtBundle art, out TextMeshProUGUI labelTxt)
        {
            GameObject go = CreateSlicedImage(name, parent, art.KeycapBg, new Color32(218, 198, 166, 255));
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 40f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            labelTxt = CreateTMP("Label", go.transform, label, 21f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.Center);
            SetRect(labelTxt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1.5f), Vector2.zero);
            labelTxt.raycastTarget = false;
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

        private static void AddFourCornerFlourishes(Transform parent, UIRusticArtGenerator.ArtBundle art, float size, float inset)
        {
            AddCornerOrnament(parent, "Flourish_TL", art.ParchmentFlourishTL, new Vector2(0f, 1f), new Vector2(inset, -inset), new Vector3(1f, 1f, 1f), size);
            AddCornerOrnament(parent, "Flourish_TR", art.ParchmentFlourishTL, new Vector2(1f, 1f), new Vector2(-inset, -inset), new Vector3(-1f, 1f, 1f), size);
            AddCornerOrnament(parent, "Flourish_BL", art.ParchmentFlourishTL, new Vector2(0f, 0f), new Vector2(inset, inset), new Vector3(1f, -1f, 1f), size);
            AddCornerOrnament(parent, "Flourish_BR", art.MoonFlourishIcon, new Vector2(1f, 0f), new Vector2(-inset, inset), new Vector3(-1f, -1f, 1f), size);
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
