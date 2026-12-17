using System;
using System.Collections.Generic;
using System.IO;
using FarmASU.Farming;
using FarmASU.Inventory;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically creates and registers the persistent Chapter 5 Strawberry crop assets:
    /// - Crop_Strawberry_Visual.prefab (4-stage 3D strawberry bush)
    /// - Shop_StrawberrySeed.png (rustic seed packet with strawberry emblem)
    /// - Item_strawberry_seed.asset & updated Item_strawberry.asset in ItemDatabase
    /// - CropDef_Strawberry.asset in CropDatabase
    /// Runs automatically once on Editor load if missing, or manually via Valley of Legacy > Farming > Setup Strawberry Crop Cycle.
    /// </summary>
    [InitializeOnLoad]
    public static class StrawberryCropSetup
    {
        private const string CropPrefabsDir = "Assets/Prefabs/Farming/Crops";
        private const string CropMatsDir = "Assets/Art/Farming/Materials";
        private const string IconsDir = "Assets/Art/UI/Icons";
        private const string UIItemsDir = "Assets/ScriptableObjects/Definitions/UIItems";
        private const string FarmingDefsDir = "Assets/ScriptableObjects/Definitions/Farming";
        private const string CropDbPath = "Assets/ScriptableObjects/Definitions/Farming/CropDatabase.asset";
        private const string ItemDbPath = "Assets/ScriptableObjects/Definitions/ItemDatabase.asset";

        static StrawberryCropSetup()
        {
            EditorApplication.delayCall += AutoSetupIfMissing;
        }

        private static void AutoSetupIfMissing()
        {
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!File.Exists($"{FarmingDefsDir}/CropDef_Strawberry.asset") ||
                !File.Exists($"{UIItemsDir}/Item_strawberry_seed.asset") ||
                !File.Exists($"{CropPrefabsDir}/Crop_Strawberry_Visual.prefab"))
            {
                SetupStrawberryCropCycle();
            }
        }

        [MenuItem("Valley of Legacy/Farming/Setup Strawberry Crop Cycle")]
        public static void SetupStrawberryCropCycle()
        {
            EnsureFolder(CropPrefabsDir);
            EnsureFolder(CropMatsDir);
            EnsureFolder(IconsDir);
            EnsureFolder(UIItemsDir);
            EnsureFolder(FarmingDefsDir);

            // 1. Create URP Lit materials for the 4-stage Strawberry plant
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material leafLight = EnsureMat($"{CropMatsDir}/M_Strawberry_LeafLight.mat", urpLit, new Color(0.32f, 0.68f, 0.24f), 0.20f);
            Material leafDark = EnsureMat($"{CropMatsDir}/M_Strawberry_LeafDark.mat", urpLit, new Color(0.16f, 0.44f, 0.16f), 0.22f);
            Material blossomWhite = EnsureMat($"{CropMatsDir}/M_Strawberry_Blossom.mat", urpLit, new Color(0.98f, 0.97f, 0.94f), 0.30f);
            Material blossomCenter = EnsureMat($"{CropMatsDir}/M_Strawberry_BlossomCenter.mat", urpLit, new Color(0.96f, 0.78f, 0.18f), 0.28f);
            Material berryRed = EnsureMat($"{CropMatsDir}/M_Strawberry_Red.mat", urpLit, new Color(0.86f, 0.11f, 0.16f), 0.58f);
            Material calyxGreen = EnsureMat($"{CropMatsDir}/M_Strawberry_Calyx.mat", urpLit, new Color(0.24f, 0.58f, 0.20f), 0.25f);

            // 2. Build & save Crop_Strawberry_Visual.prefab (4 stages)
            GameObject tempVisual = StrawberryCropCatalog.BuildFourStageStrawberryVisual(
                leafLight, leafDark, blossomWhite, blossomCenter, berryRed, calyxGreen);
            string visualPath = $"{CropPrefabsDir}/Crop_Strawberry_Visual.prefab";
            GameObject visualPrefab = PrefabUtility.SaveAsPrefabAsset(tempVisual, visualPath);
            UnityEngine.Object.DestroyImmediate(tempVisual);

            // 3. Build crisp Strawberry Seed icon & load existing Strawberry fruit icon
            Sprite fruitIcon = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconsDir}/Shop_Strawberry.png");
            Sprite seedIcon = EnsureStrawberrySeedIcon($"{IconsDir}/Shop_StrawberrySeed.png");
            if (seedIcon == null) seedIcon = fruitIcon;

            GameObject seedHeld = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/HeldItems/Farming/Held_Seed_Sack.prefab");

            // 4. Create/update Item_strawberry_seed and Item_strawberry
            ItemDefinition seedItem = CreateOrUpdateItem(
                $"{UIItemsDir}/Item_strawberry_seed.asset",
                StrawberryCropCatalog.SeedItemId,
                "Çilek Tohumu",
                99,
                seedIcon,
                seedHeld,
                ItemCategory.Seed,
                "Tatlı kırmızı çilek tohumu. Sulandıkça 3 günde çiçek açıp olgunlaşır. Elle toplanır.",
                StrawberryCropCatalog.SeedSellPrice);

            ItemDefinition harvestItem = CreateOrUpdateItem(
                $"{UIItemsDir}/Item_strawberry.asset",
                StrawberryCropCatalog.HarvestItemId,
                "Çilek",
                99,
                fruitIcon,
                null,
                ItemCategory.Crop,
                "Taze hasat edilmiş tatlı bahar çileği. Tüccar'da satılabilir, yenebilir veya siparişlerde kullanılabilir.",
                StrawberryCropCatalog.HarvestSellPrice);

            // 5. Register both in ItemDatabase (SerializedProperty so persistent asset updates cleanly)
            ItemDatabase itemDb = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDbPath);
            if (itemDb != null)
            {
                SerializedObject so = new SerializedObject(itemDb);
                SerializedProperty arr = so.FindProperty("_items");
                if (arr != null && arr.isArray)
                {
                    AddIfMissing(arr, seedItem);
                    AddIfMissing(arr, harvestItem);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                itemDb.RegisterRuntimeItem(seedItem);
                itemDb.RegisterRuntimeItem(harvestItem);
                EditorUtility.SetDirty(itemDb);
            }

            // 6. Create/update CropDef_Strawberry and register in CropDatabase
            string cropDefPath = $"{FarmingDefsDir}/CropDef_Strawberry.asset";
            CropDefinition cropDef = AssetDatabase.LoadAssetAtPath<CropDefinition>(cropDefPath);
            if (cropDef == null)
            {
                cropDef = ScriptableObject.CreateInstance<CropDefinition>();
                AssetDatabase.CreateAsset(cropDef, cropDefPath);
            }

            cropDef.Initialize(
                StrawberryCropCatalog.CropId,
                "Çilek",
                seedItem,
                harvestItem,
                StrawberryCropCatalog.GrowthDays,
                minYield: 2,
                maxYield: 3,
                requiresSickle: false,
                visualPrefab: visualPrefab,
                growthDurationSeconds: StrawberryCropCatalog.GrowthDurationSeconds,
                minSeedReturn: 1,
                maxSeedReturn: 2,
                unlockLevel: StrawberryCropCatalog.UnlockLevel,
                harvestXP: StrawberryCropCatalog.HarvestXP,
                waterSpeedMultiplier: 1.5f);
            EditorUtility.SetDirty(cropDef);

            CropDatabase cropDb = AssetDatabase.LoadAssetAtPath<CropDatabase>(CropDbPath);
            if (cropDb != null)
            {
                List<CropDefinition> crops = new List<CropDefinition>(cropDb.Crops ?? Array.Empty<CropDefinition>());
                if (!crops.Contains(cropDef)) crops.Add(cropDef);
                cropDb.SetCrops(crops.ToArray());
                EditorUtility.SetDirty(cropDb);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[StrawberryCropSetup] Çilek ekin döngüsü (4 aşamalı 3B bitki, Çilek Tohumu, CropDef_Strawberry & veritabanı kayıtları) başarıyla kuruldu!");
        }

        private static ItemDefinition CreateOrUpdateItem(
            string assetPath,
            string id,
            string displayName,
            int maxStack,
            Sprite icon,
            GameObject heldPrefab,
            ItemCategory category,
            string description,
            int sellPrice)
        {
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(assetPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(def, assetPath);
            }

            Sprite finalIcon = icon != null ? icon : def.Icon;
            GameObject finalHeld = heldPrefab != null ? heldPrefab : def.HeldPrefab;
            def.Initialize(id, displayName, maxStack, finalIcon, finalHeld, category, description, sellPrice);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static Material EnsureMat(string path, Shader shader, Color color, float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite EnsureStrawberrySeedIcon(string assetPath)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null) return existing;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 bagOuter = new Color32(142, 98, 58, 255);
            Color32 bagInner = new Color32(196, 152, 102, 255);
            Color32 bagCrimp = new Color32(112, 74, 42, 255);
            Color32 berryRed = new Color32(218, 34, 46, 255);
            Color32 berrySeed = new Color32(252, 224, 138, 255);
            Color32 leafGreen = new Color32(58, 154, 52, 255);

            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color32 c = clear;
                    // Kraft seed packet body
                    if (x >= 22 && x <= 106 && y >= 14 && y <= 110)
                    {
                        bool border = x < 27 || x > 101 || y < 19 || y > 105;
                        bool topFold = y >= 94 && y <= 105;
                        c = border ? bagOuter : (topFold ? bagCrimp : bagInner);

                        // Strawberry emblem in packet center
                        float dx = (x - 64f) / 22f;
                        float dy = (y - 54f) / 24f;
                        float taper = Mathf.Lerp(0.65f, 1.15f, Mathf.Clamp01((y - 30f) / 48f));
                        float dist = (dx / taper) * (dx / taper) + dy * dy;
                        if (dist <= 1.0f && y <= 76)
                        {
                            c = berryRed;
                            // Tiny golden seeds
                            if (((x + y * 2) % 11 == 0) && (x % 7 < 2) && (y % 7 < 2))
                            {
                                c = berrySeed;
                            }
                        }
                        // Green calyx crown above berry
                        if (y >= 72 && y <= 84 && Mathf.Abs(x - 64) <= (84 - y) * 1.4f + 4f)
                        {
                            c = leafGreen;
                        }
                    }
                    px[y * size + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void AddIfMissing(SerializedProperty arrayProp, ItemDefinition item)
        {
            if (arrayProp == null || item == null) return;
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                if (arrayProp.GetArrayElementAtIndex(i).objectReferenceValue == item) return;
            }
            int idx = arrayProp.arraySize;
            arrayProp.InsertArrayElementAtIndex(idx);
            arrayProp.GetArrayElementAtIndex(idx).objectReferenceValue = item;
        }

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
