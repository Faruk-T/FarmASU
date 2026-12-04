#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmASU.Editor
{
    /// <summary>
    /// One-click end-to-end builder for FarmASU's interconnected Farming, Merchant, Water Well, and Sleep loop.
    /// Uses the real imported SoilPack (Untilled -> TilledDry -> TilledWet), Wheat, Barley, Corn, and Aletheia 3D assets.
    /// </summary>
    public static class FarmingLoopSetupUtility
    {
        private const string MainScenePath = "Assets/Scenes/Main/MainScene.unity";
        private const string FarmingMaterialsDir = "Assets/Art/Farming/Materials";
        private const string FarmingIconsDir = "Assets/Art/UI/Icons";
        private const string FarmingPrefabsDir = "Assets/Prefabs/Farming";
        private const string CropPrefabsDir = FarmingPrefabsDir + "/Crops";
        private const string HeldPrefabsDir = "Assets/Prefabs/HeldItems/Farming";
        private const string UIItemsDir = "Assets/ScriptableObjects/Definitions/UIItems";
        private const string FarmingDefsDir = "Assets/ScriptableObjects/Definitions/Farming";
        private const string ItemDatabasePath = "Assets/ScriptableObjects/Definitions/ItemDatabase.asset";
        private const string CropDatabasePath = FarmingDefsDir + "/CropDatabase.asset";
        private const string SoilPlotPrefabPath = FarmingPrefabsDir + "/FarmSoilPlot.prefab";

        [MenuItem("FarmASU/Farming/Sınırsız Test Materyali Modunu Aç-Kapat", false, 10)]
        public static void ToggleUnlimitedTestResources()
        {
            GameTestMode.UnlimitedResources = !GameTestMode.UnlimitedResources;
            Debug.Log($"[FarmingLoopSetup] Sınırsız Test Materyali Modu: {(GameTestMode.UnlimitedResources ? "AÇIK (Sınırsız)" : "KAPALI (Normal Ekonomi)")}");
        }

        [MenuItem("FarmASU/Farming/⭐ Tüm Bağlantılı Tarım & Tüccar Sistemini MainScene'e Kur", false, 0)]
        public static void SetupConnectedFarmingLoopInMainScene()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[FarmingLoopSetup] Lütfen önce Play modundan çıkın.");
                return;
            }

            EnsureDirectories();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != MainScenePath && File.Exists(MainScenePath))
            {
                scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }

            // 1. Upgrade any Built-in Standard materials in CornModels & Aletheia to URP Lit
            UpgradeFolderMaterialsToUrp("Assets/ortak asset/mısır/Assets/CornModels/Materials");

            // 2. Build SoilPack URP Lit Materials
            Material matUntilled = BuildSoilMaterial(
                FarmingMaterialsDir + "/M_Soil_Untilled.mat",
                "Assets/ortak asset/SoilPack/Textures/Soil_Untilled_Diffuse.png",
                "Assets/ortak asset/SoilPack/Textures/Soil_Untilled_Normal.png",
                new Color(0.62f, 0.48f, 0.34f), 0.08f);

            Material matTilledDry = BuildSoilMaterial(
                FarmingMaterialsDir + "/M_Soil_Tilled_Dry.mat",
                "Assets/ortak asset/SoilPack/Textures/Soil_Tilled_Dry_Diffuse.png",
                "Assets/ortak asset/SoilPack/Textures/Soil_Tilled_Dry_Normal.png",
                new Color(0.55f, 0.39f, 0.25f), 0.12f);

            Material matTilledWet = BuildSoilMaterial(
                FarmingMaterialsDir + "/M_Soil_Tilled_Wet.mat",
                "Assets/ortak asset/SoilPack/Textures/Soil_Tilled_Wet_Diffuse.png",
                "Assets/ortak asset/SoilPack/Textures/Soil_Tilled_Wet_Normal.png",
                new Color(0.32f, 0.21f, 0.13f), 0.46f);

            // 3. Build 4 Multi-Stage 3D Crop Visual Prefabs from real imported models
            GameObject wheatVisual = BuildGrainCropVisualPrefab(
                "Crop_Wheat_Visual",
                new[]
                {
                    "Assets/ortak asset/Wheat_Stage_1_Sprout.fbx",
                    "Assets/ortak asset/Wheat_Stage_2_Young.fbx",
                    "Assets/ortak asset/Wheat_Stage_3_Growing.fbx",
                    "Assets/ortak asset/Wheat_Stage_4_Mature.fbx"
                },
                new[]
                {
                    CreateSolidUrpMat("M_Wheat_S1", new Color(0.42f, 0.72f, 0.26f), 0.18f),
                    CreateSolidUrpMat("M_Wheat_S2", new Color(0.32f, 0.64f, 0.22f), 0.18f),
                    CreateSolidUrpMat("M_Wheat_S3", new Color(0.62f, 0.72f, 0.26f), 0.20f),
                    CreateSolidUrpMat("M_Wheat_S4", new Color(0.90f, 0.73f, 0.22f), 0.22f)
                },
                new[] { 0.18f, 0.38f, 0.62f, 0.86f });

            GameObject barleyVisual = BuildGrainCropVisualPrefab(
                "Crop_Barley_Visual",
                new[]
                {
                    "Assets/ortak asset/arpa/Barley_Stage_1_Seeds.fbx",
                    "Assets/ortak asset/arpa/Barley_Stage_2_Sprout.fbx",
                    "Assets/ortak asset/arpa/Barley_Stage_3_Growing.fbx",
                    "Assets/ortak asset/arpa/Barley_Stage_4_Mature.fbx"
                },
                new[]
                {
                    CreateSolidUrpMat("M_Barley_S1", new Color(0.76f, 0.68f, 0.44f), 0.14f),
                    CreateSolidUrpMat("M_Barley_S2", new Color(0.46f, 0.75f, 0.30f), 0.18f),
                    CreateSolidUrpMat("M_Barley_S3", new Color(0.56f, 0.72f, 0.34f), 0.18f),
                    CreateSolidUrpMat("M_Barley_S4", new Color(0.88f, 0.80f, 0.46f), 0.20f)
                },
                new[] { 0.10f, 0.32f, 0.56f, 0.82f });

            GameObject cornVisual = BuildCornVisualPrefab();
            GameObject tomatoVisual = BuildTomatoVisualPrefab();

            // 4. Build Held 3D Prefabs for Player's Right Hand
            GameObject heldDrySoil = BuildHeldFromModel("Held_Soil_Untilled", "Assets/ortak asset/SoilPack/Soil_Untilled.fbx", 0.26f, matUntilled);
            GameObject heldHoe = BuildHeldToolHoe();
            GameObject heldWateringCan = BuildHeldWateringCan();
            GameObject heldSickle = BuildHeldToolSickle();
            GameObject heldSeedSack = BuildHeldFromModel("Held_Seed_Sack", "Assets/Aletheia/Prefabs/sack.prefab", 0.28f, null);
            GameObject heldWheatSheaf = BuildHeldFromModel("Held_Crop_Wheat", "Assets/Aletheia/Prefabs/straw_01.prefab", 0.32f, null);
            GameObject heldBarleySheaf = BuildHeldFromModel("Held_Crop_Barley", "Assets/Aletheia/Prefabs/straw_02.prefab", 0.32f, null);
            GameObject heldTomato = BuildHeldFromModel("Held_Crop_Tomato", "Assets/Aletheia/Prefabs/tomatoes.prefab", 0.28f, null);
            GameObject heldCorn = BuildHeldCornCob();

            // 5. Generate Icons & ItemDefinitions and register into ItemDatabase
            UIRusticArtGenerator.ArtBundle art = UIRusticArtGenerator.GenerateAllAssets();
            Sprite drySoilIcon = BuildSimpleTileIcon($"{FarmingIconsDir}/Item_DrySoilPlot.png", new Color32(146, 106, 68, 255), new Color32(102, 71, 43, 255));
            Sprite barleySeedIcon = art.LooseSeedsIcon != null ? art.LooseSeedsIcon : art.SeedBagIcon;
            Sprite barleyCropIcon = art.WheatIcon;
            Sprite cornSeedIcon = art.SproutSeedIcon != null ? art.SproutSeedIcon : art.SeedBagIcon;
            Sprite cornCropIcon = BuildSimpleCornIcon($"{FarmingIconsDir}/Item_CornCob.png");
            Sprite tomatoCropIcon = BuildSimpleTomatoIcon($"{FarmingIconsDir}/Item_TomatoFruit.png");

            ItemDefinition itemDrySoil = CreateOrUpdateItem("soil_untilled", "Toprak", 99, drySoilIcon, heldDrySoil, ItemCategory.Resource, "Tüccar'dan alınan ham toprak. Eline alıp Sol Tık ile yere koy, sonra Çapa ile çapala.", 7);
            ItemDefinition itemHoe = CreateOrUpdateItem("hoe", "Çapa", 1, art.HoeIcon, heldHoe, ItemCategory.Tool, "Kuru ham toprağı çapalayarak ekime hazır hale getirir.", 0);
            ItemDefinition itemWateringCan = CreateOrUpdateItem("watering_can", "Sulama Matarası", 1, art.WateringCanIcon, heldWateringCan, ItemCategory.Tool, "Çapalanmış toprağı sular (10 kapasite). Bittikçe Su Kuyusu'ndan doldurulur.", 0);
            ItemDefinition itemSickle = CreateOrUpdateItem("scythe", "Orak", 1, art.ScytheIcon, heldSickle, ItemCategory.Tool, "Olgunlaşan buğday ve arpa başaklarını biçmek için gereklidir.", 0);

            ItemDefinition seedWheat = CreateOrUpdateItem("wheat_seed_bag", "Buğday Tohumu", 99, art.SeedBagIcon, heldSeedSack, ItemCategory.Seed, "Çapalanmış toprağa ekilir, sulandıkça 3 günde olgunlaşır. Orak ile biçilir.", 5);
            ItemDefinition seedBarley = CreateOrUpdateItem("barley_seed", "Arpa Tohumu", 99, barleySeedIcon, heldSeedSack, ItemCategory.Seed, "Çapalanmış toprağa ekilir, sulandıkça 3 günde olgunlaşır. Orak ile biçilir.", 6);
            ItemDefinition seedCorn = CreateOrUpdateItem("corn_seed", "Mısır Tohumu", 99, cornSeedIcon, heldSeedSack, ItemCategory.Seed, "Bereketli sarı mısır tohumu. Sulandıkça 4 günde olgunlaşır.", 9);
            ItemDefinition seedTomato = CreateOrUpdateItem("tomato_seed", "Domates Tohumu", 99, art.ShopTomatoSeedIcon != null ? art.ShopTomatoSeedIcon : art.SeedBagIcon, heldSeedSack, ItemCategory.Seed, "Sulu kırmızı domates tohumu. Sulandıkça 3 günde olgunlaşır.", 10);

            ItemDefinition cropWheat = CreateOrUpdateItem("wheat", "Buğday", 99, art.WheatIcon, heldWheatSheaf, ItemCategory.Crop, "Altın sarısı hasat edilmiş buğday. Tüccar'a satılabilir veya Üretim'de un yapılabilir.", 25);
            ItemDefinition cropBarley = CreateOrUpdateItem("barley", "Arpa", 99, barleyCropIcon, heldBarleySheaf, ItemCategory.Crop, "Hasat edilmiş taze arpa demeti. Tüccar'da iyi fiyata satılır.", 30);
            ItemDefinition cropCorn = CreateOrUpdateItem("corn", "Mısır", 99, cornCropIcon, heldCorn, ItemCategory.Crop, "Dolgun altın mısır koçanı. Tüccar'da yüksek fiyata satılır.", 42);
            ItemDefinition cropTomato = CreateOrUpdateItem("tomato", "Domates", 99, tomatoCropIcon, heldTomato, ItemCategory.Crop, "Taze toplanmış sulu kırmızı domates.", 45);

            ItemDatabase itemDb = RegisterAllInItemDatabase(new[]
            {
                itemDrySoil, itemHoe, itemWateringCan, itemSickle,
                seedWheat, seedBarley, seedCorn, seedTomato,
                cropWheat, cropBarley, cropCorn, cropTomato
            });

            // 6. Create CropDefinitions & CropDatabase (Hay Day real-time seconds + sustainable seed return + XP)
            CropDefinition defWheat = CreateOrUpdateCropDef("CropDef_Wheat", "wheat", "Buğday", seedWheat, cropWheat, 2, 1, 2, requiresSickle: true, wheatVisual, growthDurationSeconds: 120f, minSeedReturn: 1, maxSeedReturn: 2, unlockLevel: 1, harvestXP: 2);
            CropDefinition defBarley = CreateOrUpdateCropDef("CropDef_Barley", "barley", "Arpa", seedBarley, cropBarley, 3, 1, 2, requiresSickle: true, barleyVisual, growthDurationSeconds: 240f, minSeedReturn: 1, maxSeedReturn: 2, unlockLevel: 2, harvestXP: 3);
            CropDefinition defCorn = CreateOrUpdateCropDef("CropDef_Corn", "corn", "Mısır", seedCorn, cropCorn, 4, 1, 2, requiresSickle: false, cornVisual, growthDurationSeconds: 300f, minSeedReturn: 1, maxSeedReturn: 2, unlockLevel: 2, harvestXP: 4);
            CropDefinition defTomato = CreateOrUpdateCropDef("CropDef_Tomato", "tomato", "Domates", seedTomato, cropTomato, 3, 1, 2, requiresSickle: false, tomatoVisual, growthDurationSeconds: 360f, minSeedReturn: 1, maxSeedReturn: 2, unlockLevel: 3, harvestXP: 5);

            CropDatabase cropDb = AssetDatabase.LoadAssetAtPath<CropDatabase>(CropDatabasePath);
            if (cropDb == null)
            {
                cropDb = ScriptableObject.CreateInstance<CropDatabase>();
                AssetDatabase.CreateAsset(cropDb, CropDatabasePath);
            }
            cropDb.SetCrops(new[] { defWheat, defBarley, defCorn, defTomato });
            EditorUtility.SetDirty(cropDb);

            // 7. Build 3-State FarmSoilPlot.prefab (Untilled -> TilledDry -> TilledWet)
            GameObject soilPlotPrefab = BuildThreeStateSoilPlotPrefab(matUntilled, matTilledDry, matTilledWet, cropDb);

            // 8. Wire ShopUI catalog (both Prefab and Scene instance)
            ShopUI.ShopCatalogItem[] shopCatalog =
            {
                new ShopUI.ShopCatalogItem { Item = itemDrySoil, BuyPrice = 15 },
                new ShopUI.ShopCatalogItem { Item = itemHoe, BuyPrice = 40 },
                new ShopUI.ShopCatalogItem { Item = itemWateringCan, BuyPrice = 60 },
                new ShopUI.ShopCatalogItem { Item = itemSickle, BuyPrice = 50 },
                new ShopUI.ShopCatalogItem { Item = seedWheat, BuyPrice = 10 },
                new ShopUI.ShopCatalogItem { Item = seedBarley, BuyPrice = 12 },
                new ShopUI.ShopCatalogItem { Item = seedCorn, BuyPrice = 18 },
                new ShopUI.ShopCatalogItem { Item = seedTomato, BuyPrice = 20 }
            };
            WireShopCatalog(shopCatalog, itemDb);

            // 9. Wire BuildMenuUI real 3D Aletheia prefabs
            WireBuildMenuRealPrefabs();

            // 10. Wire Player & World Landmarks in MainScene
            WirePlayerAndWorldStations(soilPlotPrefab);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[FarmingLoopSetup] === TÜM BAĞLANTILI TARIM, TÜCCAR, MATARA, KUYU VE UYKU DÖNGÜSÜ MAİNSCENE'E KURULDU! ===");
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                "Assets/Art/Farming",
                FarmingMaterialsDir,
                FarmingIconsDir,
                FarmingPrefabsDir,
                CropPrefabsDir,
                HeldPrefabsDir,
                UIItemsDir,
                FarmingDefsDir
            };

            foreach (string d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        #region 3-State SoilPlot & Multi-Stage Crop Prefabs

        private static GameObject BuildThreeStateSoilPlotPrefab(
            Material matUntilled,
            Material matTilledDry,
            Material matTilledWet,
            CropDatabase cropDb)
        {
            GameObject root = new GameObject("FarmSoilPlot");

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.10f, 0f);
            col.size = new Vector3(1.50f, 0.24f, 1.50f);

            GameObject mUntilled = InstantiateFittedModel(
                "Model_Soil_Untilled",
                "Assets/ortak asset/SoilPack/Soil_Untilled.fbx",
                root.transform,
                targetHorizontalSpan: 1.52f,
                targetHeight: -1f,
                overrideMat: matUntilled);

            GameObject mTilledDry = InstantiateFittedModel(
                "Model_Soil_TilledDry",
                "Assets/ortak asset/SoilPack/Soil_Tilled_Dry.fbx",
                root.transform,
                targetHorizontalSpan: 1.52f,
                targetHeight: -1f,
                overrideMat: matTilledDry);

            GameObject mTilledWet = InstantiateFittedModel(
                "Model_Soil_TilledWet",
                "Assets/ortak asset/SoilPack/Soil_Tilled_Wet.fbx",
                root.transform,
                targetHorizontalSpan: 1.52f,
                targetHeight: -1f,
                overrideMat: matTilledWet);

            float topY = 0.08f;
            Bounds b = CalculateLocalRendererBounds(mTilledDry);
            if (b.size.y > 0.001f) topY = Mathf.Clamp(b.max.y, 0.03f, 0.22f);

            GameObject cropAnchor = new GameObject("CropAnchor");
            cropAnchor.transform.SetParent(root.transform, false);
            cropAnchor.transform.localPosition = new Vector3(0f, topY, 0f);

            FarmSoilPlot plot = root.AddComponent<FarmSoilPlot>();
            plot.ConfigurePrefabReferences(mUntilled, mTilledDry, mTilledWet, cropAnchor.transform, cropDb);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, SoilPlotPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildGrainCropVisualPrefab(
            string prefabName,
            string[] stageModelPaths,
            Material[] stageMaterials,
            float[] stageHeights)
        {
            GameObject root = new GameObject(prefabName);
            GameObject[] stages = new GameObject[stageModelPaths.Length];

            Vector2[] clusterOffsets =
            {
                new Vector2(-0.28f, -0.28f),
                new Vector2(0.28f, -0.28f),
                new Vector2(-0.28f, 0.28f),
                new Vector2(0.28f, 0.28f)
            };

            for (int i = 0; i < stageModelPaths.Length; i++)
            {
                GameObject stageRoot = new GameObject($"Stage_{i + 1}");
                stageRoot.transform.SetParent(root.transform, false);

                for (int c = 0; c < clusterOffsets.Length; c++)
                {
                    GameObject tuft = InstantiateFittedModel(
                        $"Tuft_{c + 1}",
                        stageModelPaths[i],
                        stageRoot.transform,
                        targetHorizontalSpan: 0.55f,
                        targetHeight: stageHeights[i],
                        overrideMat: stageMaterials[i]);
                    tuft.transform.localPosition += new Vector3(clusterOffsets[c].x, 0f, clusterOffsets[c].y);
                    tuft.transform.localRotation = Quaternion.Euler(0f, c * 90f + i * 15f, 0f);
                }

                stages[i] = stageRoot;
            }

            CropVisualizer vis = root.AddComponent<CropVisualizer>();
            vis.ConfigureStages(stages, 1);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{CropPrefabsDir}/{prefabName}.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildCornVisualPrefab()
        {
            string[] cornPrefabs =
            {
                "Assets/ortak asset/mısır/Assets/CornModels/Prefabs/Misir_Evre_1_Tohum_ve_Filiz.prefab",
                "Assets/ortak asset/mısır/Assets/CornModels/Prefabs/Misir_Evre_2_Genc_Fide.prefab",
                "Assets/ortak asset/mısır/Assets/CornModels/Prefabs/Misir_Evre_3_Ciceklenme_Yesil_Kocan.prefab",
                "Assets/ortak asset/mısır/Assets/CornModels/Prefabs/Misir_Evre_4_Olgun_Hasat.prefab"
            };
            float[] heights = { 0.22f, 0.52f, 0.92f, 1.28f };

            GameObject root = new GameObject("Crop_Corn_Visual");
            GameObject[] stages = new GameObject[cornPrefabs.Length];

            for (int i = 0; i < cornPrefabs.Length; i++)
            {
                GameObject stageRoot = new GameObject($"Stage_{i + 1}");
                stageRoot.transform.SetParent(root.transform, false);

                InstantiateFittedModel(
                    $"CornModel_{i + 1}",
                    cornPrefabs[i],
                    stageRoot.transform,
                    targetHorizontalSpan: 0.95f,
                    targetHeight: heights[i],
                    overrideMat: null,
                    hideSoilBaseChild: true);

                stages[i] = stageRoot;
            }

            CropVisualizer vis = root.AddComponent<CropVisualizer>();
            vis.ConfigureStages(stages, 1);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{CropPrefabsDir}/Crop_Corn_Visual.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildTomatoVisualPrefab()
        {
            Material leafLight = CreateSolidUrpMat("M_Tomato_LeafLight", new Color(0.36f, 0.68f, 0.24f), 0.18f);
            Material leafDark = CreateSolidUrpMat("M_Tomato_LeafDark", new Color(0.20f, 0.48f, 0.16f), 0.20f);
            Material tomatoRed = CreateSolidUrpMat("M_Tomato_Red", new Color(0.88f, 0.16f, 0.14f), 0.50f);

            GameObject root = new GameObject("Crop_Tomato_Visual");
            GameObject s1 = new GameObject("Stage_1"); s1.transform.SetParent(root.transform, false);
            GameObject s2 = new GameObject("Stage_2"); s2.transform.SetParent(root.transform, false);
            GameObject s3 = new GameObject("Stage_3"); s3.transform.SetParent(root.transform, false);

            // Stage 1: seedlings
            CreateCleanPrimitive("Sprout1", PrimitiveType.Sphere, s1.transform, new Vector3(-0.22f, 0.10f, -0.20f), new Vector3(0.20f, 0.16f, 0.20f), leafLight);
            CreateCleanPrimitive("Sprout2", PrimitiveType.Sphere, s1.transform, new Vector3(0.22f, 0.10f, 0.20f), new Vector3(0.20f, 0.16f, 0.20f), leafLight);

            // Stage 2: leafy bushes
            CreateCleanPrimitive("Bush1", PrimitiveType.Sphere, s2.transform, new Vector3(-0.24f, 0.24f, -0.22f), new Vector3(0.42f, 0.38f, 0.42f), leafDark);
            CreateCleanPrimitive("Bush2", PrimitiveType.Sphere, s2.transform, new Vector3(0.24f, 0.24f, 0.22f), new Vector3(0.42f, 0.38f, 0.42f), leafDark);

            // Stage 3: Aletheia tomatoes model + lush bush with ripe red tomatoes
            InstantiateFittedModel("AletheiaTomatoes", "Assets/Aletheia/Prefabs/tomatoes.prefab", s3.transform, 0.85f, 0.62f, null);
            CreateCleanPrimitive("TomatoA", PrimitiveType.Sphere, s3.transform, new Vector3(0.18f, 0.32f, 0.14f), Vector3.one * 0.12f, tomatoRed);
            CreateCleanPrimitive("TomatoB", PrimitiveType.Sphere, s3.transform, new Vector3(-0.18f, 0.36f, -0.12f), Vector3.one * 0.12f, tomatoRed);

            CropVisualizer vis = root.AddComponent<CropVisualizer>();
            vis.ConfigureStages(new[] { s1, s2, s3 }, 1);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{CropPrefabsDir}/Crop_Tomato_Visual.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        #endregion

        #region Held Prefab Builders

        private static GameObject BuildHeldFromModel(string name, string assetPath, float targetSpan, Material overrideMat)
        {
            GameObject root = new GameObject(name);
            GameObject visual = InstantiateFittedModel("Mesh", assetPath, root.transform, targetSpan, -1f, overrideMat);
            visual.transform.localPosition = Vector3.zero;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{HeldPrefabsDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHeldWateringCan()
        {
            GameObject pailAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Aletheia/Prefabs/milk_pail.prefab");
            if (pailAsset != null)
            {
                return BuildHeldFromModel("Held_WateringCan", "Assets/Aletheia/Prefabs/milk_pail.prefab", 0.30f, null);
            }

            Material canBlue = CreateSolidUrpMat("M_Held_CanBlue", new Color(0.22f, 0.52f, 0.72f), 0.55f);
            GameObject root = new GameObject("Held_WateringCan");
            CreateCleanPrimitive("Body", PrimitiveType.Cylinder, root.transform, Vector3.zero, new Vector3(0.18f, 0.14f, 0.18f), canBlue);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{HeldPrefabsDir}/Held_WateringCan.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHeldToolHoe()
        {
            Material wood = CreateSolidUrpMat("M_Tool_Wood", new Color(0.54f, 0.36f, 0.19f), 0.20f);
            Material iron = CreateSolidUrpMat("M_Tool_Iron", new Color(0.46f, 0.49f, 0.54f), 0.65f);

            GameObject root = new GameObject("Held_Hoe");
            CreateCleanPrimitive("Handle", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.035f, 0.42f, 0.035f), wood);
            GameObject blade = CreateCleanPrimitive("Blade", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.60f, 0.10f), new Vector3(0.16f, 0.025f, 0.20f), iron);
            blade.transform.localEulerAngles = new Vector3(18f, 0f, 0f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{HeldPrefabsDir}/Held_Hoe.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHeldToolSickle()
        {
            Material wood = CreateSolidUrpMat("M_Tool_Wood", new Color(0.54f, 0.36f, 0.19f), 0.20f);
            Material iron = CreateSolidUrpMat("M_Tool_Iron", new Color(0.46f, 0.49f, 0.54f), 0.65f);

            GameObject root = new GameObject("Held_Sickle");
            CreateCleanPrimitive("Grip", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.04f, 0.10f, 0.04f), wood);
            GameObject b1 = CreateCleanPrimitive("Blade1", PrimitiveType.Cube, root.transform, new Vector3(0.02f, 0.18f, 0.04f), new Vector3(0.02f, 0.14f, 0.05f), iron);
            b1.transform.localEulerAngles = new Vector3(24f, 0f, -12f);
            GameObject b2 = CreateCleanPrimitive("Blade2", PrimitiveType.Cube, root.transform, new Vector3(0.04f, 0.27f, 0.14f), new Vector3(0.02f, 0.15f, 0.05f), iron);
            b2.transform.localEulerAngles = new Vector3(68f, 0f, -8f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{HeldPrefabsDir}/Held_Sickle.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject BuildHeldCornCob()
        {
            Material yellow = CreateSolidUrpMat("M_Held_CornGold", new Color(0.95f, 0.78f, 0.16f), 0.32f);
            GameObject root = new GameObject("Held_Crop_Corn");
            CreateCleanPrimitive("Cob", PrimitiveType.Capsule, root.transform, Vector3.zero, new Vector3(0.09f, 0.15f, 0.09f), yellow);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{HeldPrefabsDir}/Held_Crop_Corn.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        #endregion

        #region Shop, BuildMenu & Scene Wiring

        private static void WireShopCatalog(ShopUI.ShopCatalogItem[] catalog, ItemDatabase db)
        {
            string shopPrefabPath = "Assets/Prefabs/UI/ShopUI.prefab";
            GameObject shopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(shopPrefabPath);
            if (shopPrefab != null)
            {
                ShopUI prefabCtrl = shopPrefab.GetComponent<ShopUI>();
                if (prefabCtrl != null) ApplyCatalogToShopComponent(prefabCtrl, catalog, db);
                EditorUtility.SetDirty(shopPrefab);
            }

            ShopUI sceneShop = Object.FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);
            if (sceneShop != null)
            {
                ApplyCatalogToShopComponent(sceneShop, catalog, db);
                EditorUtility.SetDirty(sceneShop);
            }
        }

        private static void ApplyCatalogToShopComponent(ShopUI shop, ShopUI.ShopCatalogItem[] catalog, ItemDatabase db)
        {
            SerializedObject so = new SerializedObject(shop);
            if (db != null)
            {
                so.FindProperty("_itemDatabase").objectReferenceValue = db;
            }

            SerializedProperty catProp = so.FindProperty("_buyCatalog");
            catProp.arraySize = catalog.Length;
            for (int i = 0; i < catalog.Length; i++)
            {
                SerializedProperty el = catProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("Item").objectReferenceValue = catalog[i].Item;
                el.FindPropertyRelative("BuyPrice").intValue = catalog[i].BuyPrice;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireBuildMenuRealPrefabs()
        {
            var prefabMap = new Dictionary<string, string>
            {
                { "barn", "Assets/Aletheia/Prefabs/barn_01.prefab" },
                { "house_upgrade", "Assets/Aletheia/Prefabs/house_01.prefab" },
                { "wood_fence", "Assets/Aletheia/Prefabs/fence_01.prefab" },
                { "fence_gate", "Assets/Aletheia/Prefabs/fence_02.prefab" },
                { "chicken_coop", "Assets/Aletheia/Prefabs/coop.prefab" },
                { "beehive", "Assets/Aletheia/Prefabs/hive.prefab" },
                { "wood_bench", "Assets/Aletheia/Prefabs/bench.prefab" },
                { "stone_path", "Assets/Aletheia/Prefabs/path_01.prefab" },
                { "soil_plot", SoilPlotPrefabPath }
            };

            BuildMenuUI sceneBm = Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
            if (sceneBm != null) ApplyPrefabsToBuildMenu(sceneBm, prefabMap);

            GameObject bmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/BuildMenuUI.prefab");
            if (bmPrefab != null)
            {
                BuildMenuUI pBm = bmPrefab.GetComponent<BuildMenuUI>();
                if (pBm != null) ApplyPrefabsToBuildMenu(pBm, prefabMap);
                EditorUtility.SetDirty(bmPrefab);
            }
        }

        private static void ApplyPrefabsToBuildMenu(BuildMenuUI bm, Dictionary<string, string> prefabMap)
        {
            SerializedObject so = new SerializedObject(bm);
            SerializedProperty cat = so.FindProperty("_catalog");
            for (int i = 0; i < cat.arraySize; i++)
            {
                SerializedProperty el = cat.GetArrayElementAtIndex(i);
                string id = el.FindPropertyRelative("Id").stringValue;
                if (prefabMap.TryGetValue(id, out string path))
                {
                    GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset != null)
                    {
                        el.FindPropertyRelative("StructurePrefab").objectReferenceValue = asset;
                    }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WirePlayerAndWorldStations(GameObject soilPlotPrefab)
        {
            // 1. Player components: WateringCanState & SoilPlotPlacer
            PlayerController player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                if (player.GetComponent<WateringCanState>() == null)
                {
                    player.gameObject.AddComponent<WateringCanState>();
                }

                SoilPlotPlacer placer = player.GetComponent<SoilPlotPlacer>();
                if (placer == null) placer = player.gameObject.AddComponent<SoilPlotPlacer>();
                placer.SetSoilPlotPrefab(soilPlotPrefab);
                EditorUtility.SetDirty(player.gameObject);
            }

            // 2. Farmstead Landmarks: Well, Cottage Sleep Trigger, Crafting Table, Signpost/Merchant Stand
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null)
            {
                Transform well = FindChildByNameContains(farmstead.transform, "well");
                if (well != null) AttachStation(well.gameObject, WorldStationKind.WaterWell, new Vector3(1.6f, 2.0f, 1.6f));

                Transform table = FindChildByNameContains(farmstead.transform, "table");
                if (table != null) AttachStation(table.gameObject, WorldStationKind.CraftingTable, new Vector3(1.8f, 1.5f, 1.8f));

                Transform pointer = FindChildByNameContains(farmstead.transform, "pointer");
                if (pointer != null) AttachStation(pointer.gameObject, WorldStationKind.MerchantShop, new Vector3(1.6f, 2.2f, 1.6f));
            }

            // 3. Place Merchant Cart ("Tüccar Tezgahı") near the signpost so player immediately sees where to shop!
            GameObject oldCart = GameObject.Find("Merchant_Cart_Shop");
            if (oldCart != null) Object.DestroyImmediate(oldCart);

            GameObject cartAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Aletheia/Prefabs/cart.prefab");
            GameObject merchantGo;
            Vector3 cartPos = SoilPlotPlacer.SampleGroundHeight(new Vector3(4.2f, 0f, 5.5f));
            if (cartAsset != null)
            {
                merchantGo = InstantiateFittedModel("Merchant_Cart_Shop", "Assets/Aletheia/Prefabs/cart.prefab", null, 2.4f, -1f, null);
                merchantGo.transform.position = cartPos;
                merchantGo.transform.rotation = Quaternion.Euler(0f, -125f, 0f);
            }
            else
            {
                merchantGo = new GameObject("Merchant_Cart_Shop");
                merchantGo.transform.position = cartPos;
            }
            AttachStation(merchantGo, WorldStationKind.MerchantShop, new Vector3(2.4f, 2.0f, 2.4f));

            // 4. Cottage Door Sleep Trigger ("Eve Gir ve Uyu")
            GameObject oldSleep = GameObject.Find("Cottage_SleepDoor_Trigger");
            if (oldSleep != null) Object.DestroyImmediate(oldSleep);

            GameObject sleepTrigger = new GameObject("Cottage_SleepDoor_Trigger");
            sleepTrigger.transform.position = SoilPlotPlacer.SampleGroundHeight(new Vector3(2.5f, 0f, 12.8f));
            BoxCollider sleepCol = sleepTrigger.AddComponent<BoxCollider>();
            sleepCol.isTrigger = true;
            sleepCol.center = new Vector3(0f, 1.0f, 0f);
            sleepCol.size = new Vector3(2.0f, 2.0f, 2.0f);
            sleepTrigger.AddComponent<WorldStationInteractable>().Configure(WorldStationKind.SleepHouse);
        }

        private static void AttachStation(GameObject target, WorldStationKind kind, Vector3 triggerSize)
        {
            if (target.GetComponent<Collider>() == null)
            {
                BoxCollider bc = target.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, triggerSize.y * 0.5f, 0f);
                bc.size = triggerSize;
            }

            WorldStationInteractable st = target.GetComponent<WorldStationInteractable>();
            if (st == null) st = target.AddComponent<WorldStationInteractable>();
            st.Configure(kind);
            EditorUtility.SetDirty(target);
        }

        private static Transform FindChildByNameContains(Transform root, string lowerSub)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.ToLowerInvariant().Contains(lowerSub))
                {
                    return child;
                }
            }
            return null;
        }

        #endregion

        #region Asset, Material & Model Fitting Helpers

        private static GameObject InstantiateFittedModel(
            string instanceName,
            string assetPath,
            Transform parent,
            float targetHorizontalSpan,
            float targetHeight,
            Material overrideMat,
            bool hideSoilBaseChild = false)
        {
            GameObject holder = new GameObject(instanceName);
            if (parent != null) holder.transform.SetParent(parent, false);
            holder.transform.position = Vector3.zero;
            holder.transform.rotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;

            GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (src == null)
            {
                Debug.LogWarning($"[FarmingLoopSetup] Missing model at {assetPath}, creating fallback cube.");
                CreateCleanPrimitive("Fallback", PrimitiveType.Cube, holder.transform, new Vector3(0f, 0.05f, 0f), new Vector3(targetHorizontalSpan, 0.1f, targetHorizontalSpan), overrideMat);
                return holder;
            }

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            if (model == null) model = Object.Instantiate(src);
            model.name = "Mesh";
            model.transform.SetParent(holder.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }

            if (hideSoilBaseChild)
            {
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.ToLowerInvariant().Contains("toprak"))
                    {
                        r.gameObject.SetActive(false);
                    }
                }
            }

            if (overrideMat != null)
            {
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = overrideMat;
                    r.sharedMaterials = mats;
                }
            }

            Bounds bounds = CalculateWorldRendererBounds(model);
            if (bounds.size.sqrMagnitude > 0.000001f)
            {
                float maxHoriz = Mathf.Max(0.001f, Mathf.Max(bounds.size.x, bounds.size.z));
                float scaleXZ = targetHorizontalSpan / maxHoriz;
                float scaleY = targetHeight > 0f && bounds.size.y > 0.001f
                    ? (targetHeight / bounds.size.y)
                    : scaleXZ;

                model.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);

                Bounds scaledBounds = CalculateWorldRendererBounds(model);
                Vector3 offset = new Vector3(-scaledBounds.center.x, -scaledBounds.min.y, -scaledBounds.center.z);
                model.transform.position += offset;
            }

            return holder;
        }

        private static Bounds CalculateWorldRendererBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static Bounds CalculateLocalRendererBounds(GameObject go)
        {
            return CalculateWorldRendererBounds(go);
        }

        private static void UpgradeFolderMaterialsToUrp(string folderPath)
        {
            if (!Directory.Exists(folderPath)) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            string[] matFiles = Directory.GetFiles(folderPath, "*.mat", SearchOption.AllDirectories);
            foreach (string f in matFiles)
            {
                string assetPath = f.Replace("\\", "/");
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
                if (mat != null && mat.shader != urpLit)
                {
                    Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    mat.shader = urpLit;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.2f);
                    EditorUtility.SetDirty(mat);
                }
            }
        }

        private static Material BuildSoilMaterial(string matPath, string diffusePath, string normalPath, Color fallbackColor, float smoothness)
        {
            if (File.Exists(normalPath))
            {
                TextureImporter imp = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }

            Texture2D diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffusePath);
            Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            Color c = diff != null ? Color.white : fallbackColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (diff != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diff);
            if (norm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", norm);
                mat.EnableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateSolidUrpMat(string name, Color color, float smoothness)
        {
            string path = $"{FarmingMaterialsDir}/{name}.mat";
            return BuildSoilMaterial(path, string.Empty, string.Empty, color, smoothness);
        }

        private static GameObject CreateCleanPrimitive(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static ItemDefinition CreateOrUpdateItem(
            string id,
            string displayName,
            int maxStack,
            Sprite icon,
            GameObject heldPrefab,
            ItemCategory category,
            string description,
            int sellPrice)
        {
            string path = $"{UIItemsDir}/Item_{id}.asset";
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(id, displayName, maxStack, icon, heldPrefab, category, description, sellPrice);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static CropDefinition CreateOrUpdateCropDef(
            string assetName,
            string cropId,
            string displayName,
            ItemDefinition seed,
            ItemDefinition harvest,
            int growthDays,
            int minYield,
            int maxYield,
            bool requiresSickle,
            GameObject visualPrefab,
            float growthDurationSeconds = 120f,
            int minSeedReturn = 1,
            int maxSeedReturn = 2,
            int unlockLevel = 1,
            int harvestXP = 2)
        {
            string path = $"{FarmingDefsDir}/{assetName}.asset";
            CropDefinition def = AssetDatabase.LoadAssetAtPath<CropDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<CropDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(cropId, displayName, seed, harvest, growthDays, minYield, maxYield, requiresSickle, visualPrefab, growthDurationSeconds, minSeedReturn, maxSeedReturn, unlockLevel, harvestXP, 1.5f);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static ItemDatabase RegisterAllInItemDatabase(ItemDefinition[] defs)
        {
            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (db == null) return null;

            SerializedObject so = new SerializedObject(db);
            SerializedProperty prop = so.FindProperty("_items");
            List<ItemDefinition> all = new List<ItemDefinition>();
            for (int i = 0; i < prop.arraySize; i++)
            {
                ItemDefinition ex = prop.GetArrayElementAtIndex(i).objectReferenceValue as ItemDefinition;
                if (ex != null && !all.Contains(ex)) all.Add(ex);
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
            return db;
        }

        private static Sprite BuildSimpleTileIcon(string path, Color32 light, Color32 dark)
        {
            const int s = 64;
            Color32[] px = new Color32[s * s];
            Color32 border = new Color32(48, 28, 12, 255);
            for (int y = 12; y < 52; y++)
            {
                for (int x = 8; x < 56; x++)
                {
                    bool edge = (x < 11 || x > 52 || y < 15 || y > 48);
                    bool furrow = ((x / 7) % 2 == 0);
                    px[y * s + x] = edge ? border : (furrow ? light : dark);
                }
            }
            return SaveIconSprite(path, s, px);
        }

        private static Sprite BuildSimpleCornIcon(string path)
        {
            const int s = 64;
            Color32[] px = new Color32[s * s];
            Color32 gold = new Color32(246, 204, 42, 255);
            Color32 leaf = new Color32(68, 154, 52, 255);
            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float nx = (float)x / s;
                    float d = Mathf.Sqrt(Mathf.Pow((nx - 0.5f) / 0.18f, 2) + Mathf.Pow((ny - 0.55f) / 0.30f, 2));
                    if (d <= 1f) px[y * s + x] = gold;
                    else if (ny < 0.45f && ny > 0.14f && Mathf.Abs(nx - 0.5f) < 0.24f) px[y * s + x] = leaf;
                }
            }
            return SaveIconSprite(path, s, px);
        }

        private static Sprite BuildSimpleTomatoIcon(string path)
        {
            const int s = 64;
            Color32[] px = new Color32[s * s];
            Color32 red = new Color32(228, 48, 38, 255);
            Color32 leaf = new Color32(56, 148, 46, 255);
            for (int y = 0; y < s; y++)
            {
                float ny = (float)y / s;
                for (int x = 0; x < s; x++)
                {
                    float nx = (float)x / s;
                    float d = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.44f));
                    if (d <= 0.30f) px[y * s + x] = red;
                    if (ny > 0.68f && ny < 0.82f && Mathf.Abs(nx - 0.5f) < 0.12f) px[y * s + x] = leaf;
                }
            }
            return SaveIconSprite(path, s, px);
        }

        private static Sprite SaveIconSprite(string path, int s, Color32[] px)
        {
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        #endregion
    }
}
#endif
