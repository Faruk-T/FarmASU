using System.Collections.Generic;
using System.IO;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Production;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 4 Editor Setup Utility:
    /// 1) Creates & registers Sugarcane Seed/Crop + 9 Processed Goods (Ekmek, Mısır Ekmeği, Kurabiye,
    ///    Krema, Tereyağı, Peynir, Esmer Şeker, Beyaz Şeker, Şurup) in ItemDatabase.
    /// 2) Creates CropDef_Sugarcane and registers it in CropDatabase.
    /// 3) Creates all 9 ProductionRecipeDefinition assets under Assets/Resources/Production/Recipes/.
    /// 4) Places physical 3D Bakery (Fırın), Dairy (Mandıra), and Sugar Mill (Şeker Değirmeni) in the active scene.
    /// </summary>
    public static class FarmProductionPhase4SetupUtility
    {
        private const string ItemsDir = "Assets/Data/Items";
        private const string RecipesDir = "Assets/Resources/Production/Recipes";
        private const string CropDefsDir = "Assets/ScriptableObjects/Definitions/Farming";
        private const string ItemDatabasePath = "Assets/Resources/ItemDatabase.asset";
        private const string CropDatabasePath = "Assets/ScriptableObjects/Definitions/Farming/CropDatabase.asset";
        private const string CornVisualPrefabPath = "Assets/Prefabs/Farming/Crops/Crop_Corn_Visual.prefab";

        [MenuItem("Valley of Legacy/Farming/Faz 4 - Firin Mandira Seker Degirmeni Kur", false, 3)]
        public static void SetupPhase4ProductionInActiveScene()
        {
            EnsureDir(ItemsDir);
            EnsureDir(RecipesDir);
            EnsureDir(CropDefsDir);

            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);

            // 1. Sugarcane Seed & Crop + 9 Processed Goods
            ItemDefinition sugarcaneSeed = CreateOrUpdateItem("sugarcane_seed", "Şeker Kamışı Tohumu", ItemCategory.Seed, "Çapalanmış toprağa ekilip sulandığında Şeker Kamışı yetiştirir.", 10);
            ItemDefinition sugarcane = CreateOrUpdateItem("sugarcane", "Şeker Kamışı", ItemCategory.Crop, "Tatlı taze şeker kamışı. Şeker Değirmeni'nde işlenir.", 26);

            ItemDefinition bread = CreateOrUpdateItem("bread", "Ekmek", ItemCategory.ProcessedGood, "Fırından yeni çıkmış sıcacık köy ekmeği.", 32);
            ItemDefinition cornbread = CreateOrUpdateItem("cornbread", "Mısır Ekmeği", ItemCategory.ProcessedGood, "Altın rengi çıtır mısır ekmeği.", 68);
            ItemDefinition cookie = CreateOrUpdateItem("cookie", "Kurabiye", ItemCategory.ProcessedGood, "Esmer şekerli ev yapımı tereyağlı kurabiye.", 98);

            ItemDefinition cream = CreateOrUpdateItem("cream", "Krema", ItemCategory.ProcessedGood, "Mandırada taze sütten elde edilen yoğun krema.", 58);
            ItemDefinition butter = CreateOrUpdateItem("butter", "Tereyağı", ItemCategory.ProcessedGood, "Doğal köy tereyağı.", 96);
            ItemDefinition cheese = CreateOrUpdateItem("cheese", "Peynir", ItemCategory.ProcessedGood, "Olgunlaştırılmış çiftlik peyniri.", 145);

            ItemDefinition brownSugar = CreateOrUpdateItem("brown_sugar", "Esmer Şeker", ItemCategory.ProcessedGood, "Şeker kamışından öğütülmüş aromatik esmer şeker.", 40);
            ItemDefinition whiteSugar = CreateOrUpdateItem("white_sugar", "Beyaz Şeker", ItemCategory.ProcessedGood, "İnce çekilmiş saf beyaz şeker.", 72);
            ItemDefinition syrup = CreateOrUpdateItem("syrup", "Şurup", ItemCategory.ProcessedGood, "Koyu kıvamlı doğal şeker şurubu.", 120);

            RegisterInItemDatabase(db, new[]
            {
                sugarcaneSeed, sugarcane,
                bread, cornbread, cookie,
                cream, butter, cheese,
                brownSugar, whiteSugar, syrup
            });

            // 2. Register CropDef_Sugarcane in CropDatabase
            GameObject visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CornVisualPrefabPath);
            string cropPath = $"{CropDefsDir}/CropDef_Sugarcane.asset";
            CropDefinition defSugarcane = AssetDatabase.LoadAssetAtPath<CropDefinition>(cropPath);
            if (defSugarcane == null)
            {
                defSugarcane = ScriptableObject.CreateInstance<CropDefinition>();
                AssetDatabase.CreateAsset(defSugarcane, cropPath);
            }
            defSugarcane.Initialize("sugarcane", "Şeker Kamışı", sugarcaneSeed, sugarcane, 3, 1, 2, true, visualPrefab, 180f, 1, 2, 2, 4, 1.5f);
            EditorUtility.SetDirty(defSugarcane);
            RegisterInCropDatabase(defSugarcane);

            // 3. Create all 9 Production Recipes under Assets/Resources/Production/Recipes/
            ProductionRecipeDefinition rBread = CreateOrUpdateRecipe("bakery_bread", "Ekmek",
                new[] { new RecipeIngredient("wheat", "Buğday", 3) }, bread, 1, 180f, 1, 5);
            ProductionRecipeDefinition rCornbread = CreateOrUpdateRecipe("bakery_cornbread", "Mısır Ekmeği",
                new[] { new RecipeIngredient("corn", "Mısır", 2), new RecipeIngredient("egg", "Yumurta", 2) }, cornbread, 1, 300f, 2, 8);
            ProductionRecipeDefinition rCookie = CreateOrUpdateRecipe("bakery_cookie", "Kurabiye",
                new[] { new RecipeIngredient("wheat", "Buğday", 2), new RecipeIngredient("egg", "Yumurta", 2), new RecipeIngredient("brown_sugar", "Esmer Şeker", 1) }, cookie, 1, 420f, 3, 12);

            ProductionRecipeDefinition rCream = CreateOrUpdateRecipe("dairy_cream", "Krema",
                new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 1) }, cream, 1, 240f, 2, 6);
            ProductionRecipeDefinition rButter = CreateOrUpdateRecipe("dairy_butter", "Tereyağı",
                new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 2) }, butter, 1, 360f, 3, 10);
            ProductionRecipeDefinition rCheese = CreateOrUpdateRecipe("dairy_cheese", "Peynir",
                new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 3) }, cheese, 1, 540f, 4, 15);

            ProductionRecipeDefinition rBrownSugar = CreateOrUpdateRecipe("sugar_brown", "Esmer Şeker",
                new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 1) }, brownSugar, 1, 240f, 2, 6);
            ProductionRecipeDefinition rWhiteSugar = CreateOrUpdateRecipe("sugar_white", "Beyaz Şeker",
                new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 2) }, whiteSugar, 1, 360f, 3, 9);
            ProductionRecipeDefinition rSyrup = CreateOrUpdateRecipe("sugar_syrup", "Şurup",
                new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 4) }, syrup, 1, 480f, 4, 14);

            // 4. Place physical 3D Bakery, Dairy & Sugar Mill in Active Scene
            Vector3 anchor = FindFarmsteadAnchor();
            PlaceProductionBuilding("Farm_Bakery_Machine", ProductionMachineCatalog.BakeryId, "Fırın", anchor + new Vector3(-22f, 0f, 4f), new[] { rBread, rCornbread, rCookie });
            PlaceProductionBuilding("Farm_Dairy_Machine", ProductionMachineCatalog.DairyId, "Mandıra", anchor + new Vector3(-22f, 0f, 11f), new[] { rCream, rButter, rCheese });
            PlaceProductionBuilding("Farm_SugarMill_Machine", ProductionMachineCatalog.SugarMillId, "Şeker Değirmeni", anchor + new Vector3(-15f, 0f, 11f), new[] { rBrownSugar, rWhiteSugar, rSyrup });

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[FarmProductionPhase4] Faz 4 kuruldu: Şeker Kamışı, 9 işlenmiş ürün/tarif ve 3D Fırın, Mandıra, Şeker Değirmeni eklendi!");
        }

        private static void PlaceProductionBuilding(string objName, string machineId, string displayName, Vector3 targetPos, ProductionRecipeDefinition[] recipes)
        {
            GameObject existing = GameObject.Find(objName);
            if (existing != null) Object.DestroyImmediate(existing);

            Vector3 grounded = SampleGround(targetPos);
            GameObject root = ProductionMachineCatalog.BuildStylizedMachineModel(machineId, objName);
            root.transform.position = grounded;
            root.transform.rotation = Quaternion.Euler(0f, 15f, 0f);

            GameObject machineTarget = root;
            string zoneName = ProductionMachineCatalog.GetInteriorInteractionZoneName(machineId);
            if (!string.IsNullOrEmpty(zoneName))
            {
                Transform interiorZone = root.transform.Find(zoneName);
                if (interiorZone != null) machineTarget = interiorZone.gameObject;
            }

            ProductionMachine machine = machineTarget.GetComponent<ProductionMachine>();
            if (machine == null) machine = machineTarget.AddComponent<ProductionMachine>();
            machine.Configure(machineId, displayName, recipes, initialSlots: 2, maxSlots: 6);
        }

        private static ItemDefinition CreateOrUpdateItem(string id, string displayName, ItemCategory cat, string desc, int sellPrice)
        {
            string path = $"{ItemsDir}/Item_{id}.asset";
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(id, displayName, 99, def.Icon, def.HeldPrefab, cat, desc, sellPrice);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static ProductionRecipeDefinition CreateOrUpdateRecipe(
            string id,
            string displayName,
            RecipeIngredient[] ingredients,
            ItemDefinition output,
            int qty,
            float durationSeconds,
            int unlockLevel,
            int xp)
        {
            string path = $"{RecipesDir}/Recipe_{id}.asset";
            ProductionRecipeDefinition def = AssetDatabase.LoadAssetAtPath<ProductionRecipeDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ProductionRecipeDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(id, displayName, ingredients, output, qty, durationSeconds, unlockLevel, xp);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static void RegisterInItemDatabase(ItemDatabase db, ItemDefinition[] defs)
        {
            if (db == null) return;
            SerializedObject so = new SerializedObject(db);
            SerializedProperty prop = so.FindProperty("_items");
            List<ItemDefinition> all = new List<ItemDefinition>();

            for (int i = 0; i < prop.arraySize; i++)
            {
                ItemDefinition existing = prop.GetArrayElementAtIndex(i).objectReferenceValue as ItemDefinition;
                if (existing != null && !all.Contains(existing)) all.Add(existing);
            }

            foreach (ItemDefinition d in defs)
            {
                if (d != null && !all.Contains(d)) all.Add(d);
            }

            prop.arraySize = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(db);
        }

        private static void RegisterInCropDatabase(CropDefinition crop)
        {
            CropDatabase cropDb = AssetDatabase.LoadAssetAtPath<CropDatabase>(CropDatabasePath);
            if (cropDb == null || crop == null) return;

            List<CropDefinition> list = new List<CropDefinition>();
            if (cropDb.Crops != null)
            {
                for (int i = 0; i < cropDb.Crops.Length; i++)
                {
                    if (cropDb.Crops[i] != null && !list.Contains(cropDb.Crops[i]))
                    {
                        list.Add(cropDb.Crops[i]);
                    }
                }
            }

            if (!list.Contains(crop))
            {
                list.Add(crop);
                cropDb.SetCrops(list.ToArray());
                EditorUtility.SetDirty(cropDb);
            }
        }

        private static Vector3 FindFarmsteadAnchor()
        {
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null) return farmstead.transform.position;
            GameObject player = GameObject.FindWithTag("Player");
            return player != null ? player.transform.position : Vector3.zero;
        }

        private static Vector3 SampleGround(Vector3 pos)
        {
            Terrain t = Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindAnyObjectByType<Terrain>();
            if (t != null)
            {
                return new Vector3(pos.x, t.SampleHeight(pos) + t.transform.position.y, pos.z);
            }
            return new Vector3(pos.x, 0f, pos.z);
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
    }
}
