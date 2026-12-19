using System;
using System.Collections.Generic;
using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Runtime & shared catalog helper for the Chapter 5 Strawberry crop cycle:
    /// strawberry_seed -> 4-stage 3D bush (Sprout -> Foliage -> White Blossoms -> Ripe Red Strawberries) -> Harvest (strawberry + strawberry_seed).
    /// Guarantees that strawberry_seed and CropDef_Strawberry are always registered in ItemDatabase and CropDatabase
    /// even if the Editor setup pass has not yet been run on a fresh pull.
    /// </summary>
    public static class StrawberryCropCatalog
    {
        public const string CropId = "strawberry";
        public const string SeedItemId = "strawberry_seed";
        public const string HarvestItemId = "strawberry";
        public const int UnlockLevel = 5;
        public const float GrowthDurationSeconds = 420f;
        public const int GrowthDays = 3;
        public const int HarvestXP = 7;
        public const int SeedBuyPrice = 26;
        public const int SeedSellPrice = 12;
        public const int HarvestSellPrice = 55;

        private static GameObject s_runtimeVisualTemplate;
        private static Material s_leafLightMat;
        private static Material s_leafDarkMat;
        private static Material s_blossomWhiteMat;
        private static Material s_blossomCenterMat;
        private static Material s_berryRedMat;
        private static Material s_calyxGreenMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_runtimeVisualTemplate = null;
            s_leafLightMat = null;
            s_leafDarkMat = null;
            s_blossomWhiteMat = null;
            s_blossomCenterMat = null;
            s_berryRedMat = null;
            s_calyxGreenMat = null;
        }

        /// <summary>
        /// Ensures strawberry_seed and strawberry exist in ItemDatabase and CropDef_Strawberry exists in CropDatabase.
        /// Safe to call repeatedly at startup or when opening Shop/FarmSoilPlot.
        /// </summary>
        public static void EnsureRegistered(CropDatabase cropDb, ItemDatabase itemDb)
        {
            if (itemDb == null)
            {
                itemDb = Resources.Load<ItemDatabase>("ItemDatabase");
            }

            ItemDefinition harvestItem = null;
            ItemDefinition seedItem = null;

            if (itemDb != null)
            {
                harvestItem = itemDb.GetItem(HarvestItemId);
                if (harvestItem == null)
                {
                    harvestItem = ScriptableObject.CreateInstance<ItemDefinition>();
                    harvestItem.name = "Item_strawberry";
                    harvestItem.Initialize(
                        HarvestItemId,
                        "Çilek",
                        99,
                        null,
                        null,
                        ItemCategory.Crop,
                        "Taze hasat edilmiş tatlı bahar çileği. Tüccar'da satılabilir, yenebilir veya siparişlerde kullanılabilir.",
                        HarvestSellPrice);
                    itemDb.RegisterRuntimeItem(harvestItem);
                }

                seedItem = itemDb.GetItem(SeedItemId);
                if (seedItem == null)
                {
                    seedItem = ScriptableObject.CreateInstance<ItemDefinition>();
                    seedItem.name = "Item_strawberry_seed";
                    Sprite seedIcon = harvestItem.Icon;
                    GameObject seedHeld = null;
                    ItemDefinition tomatoSeed = itemDb.GetItem("tomato_seed");
                    if (tomatoSeed != null)
                    {
                        if (seedIcon == null) seedIcon = tomatoSeed.Icon;
                        seedHeld = tomatoSeed.HeldPrefab;
                    }
                    seedItem.Initialize(
                        SeedItemId,
                        "Çilek Tohumu",
                        99,
                        seedIcon,
                        seedHeld,
                        ItemCategory.Seed,
                        "Tatlı kırmızı çilek tohumu. Sulandıkça 3 günde çiçek açıp olgunlaşır. Elle toplanır.",
                        SeedSellPrice);
                    itemDb.RegisterRuntimeItem(seedItem);
                }
            }

            if (cropDb != null && cropDb.FindByCropId(CropId) == null && seedItem != null && harvestItem != null)
            {
                CropDefinition def = ScriptableObject.CreateInstance<CropDefinition>();
                def.name = "CropDef_Strawberry";
                GameObject visual = GetOrCreateRuntimeVisualTemplate();
                def.Initialize(
                    CropId,
                    "Çilek",
                    seedItem,
                    harvestItem,
                    GrowthDays,
                    minYield: 2,
                    maxYield: 3,
                    requiresSickle: false,
                    visualPrefab: visual,
                    growthDurationSeconds: GrowthDurationSeconds,
                    minSeedReturn: 1,
                    maxSeedReturn: 2,
                    unlockLevel: UnlockLevel,
                    harvestXP: HarvestXP,
                    waterSpeedMultiplier: 1.5f);

                CropDefinition[] existing = cropDb.Crops ?? Array.Empty<CropDefinition>();
                CropDefinition[] expanded = new CropDefinition[existing.Length + 1];
                Array.Copy(existing, expanded, existing.Length);
                expanded[existing.Length] = def;
                cropDb.SetCrops(expanded);
            }
        }

        /// <summary>
        /// Builds a clean 4-stage 3D strawberry plant hierarchy with CropVisualizer:
        /// Stage 1: Young green sprouts
        /// Stage 2: Spreading leafy strawberry foliage
        /// Stage 3: Lush bushes dotted with white strawberry blossoms
        /// Stage 4: Mature bushes loaded with glossy ruby-red strawberries
        /// </summary>
        public static GameObject BuildFourStageStrawberryVisual(
            Material leafLight,
            Material leafDark,
            Material blossomWhite,
            Material blossomCenter,
            Material berryRed,
            Material calyxGreen)
        {
            GameObject root = new GameObject("Crop_Strawberry_Visual");
            GameObject s1 = new GameObject("Stage_1"); s1.transform.SetParent(root.transform, false);
            GameObject s2 = new GameObject("Stage_2"); s2.transform.SetParent(root.transform, false);
            GameObject s3 = new GameObject("Stage_3"); s3.transform.SetParent(root.transform, false);
            GameObject s4 = new GameObject("Stage_4"); s4.transform.SetParent(root.transform, false);

            Vector3[] moundOffsets =
            {
                new Vector3(-0.24f, 0f, -0.22f),
                new Vector3( 0.24f, 0f, -0.18f),
                new Vector3(-0.20f, 0f,  0.22f),
                new Vector3( 0.22f, 0f,  0.24f)
            };

            // Stage 1: Delicate fresh green sprouts
            for (int i = 0; i < moundOffsets.Length; i++)
            {
                Vector3 p = moundOffsets[i];
                AddPart(s1.transform, $"Sprout_{i}A", PrimitiveType.Sphere, p + new Vector3(-0.03f, 0.06f, 0.01f), new Vector3(0.11f, 0.08f, 0.11f), leafLight);
                AddPart(s1.transform, $"Sprout_{i}B", PrimitiveType.Sphere, p + new Vector3(0.04f, 0.05f, -0.02f), new Vector3(0.09f, 0.07f, 0.09f), leafDark);
            }

            // Stage 2: Low spreading trifoliate strawberry bushes
            for (int i = 0; i < moundOffsets.Length; i++)
            {
                Vector3 p = moundOffsets[i];
                AddPart(s2.transform, $"LeafMound_{i}A", PrimitiveType.Sphere, p + new Vector3(0f, 0.11f, 0f), new Vector3(0.28f, 0.18f, 0.28f), leafDark);
                AddPart(s2.transform, $"LeafMound_{i}B", PrimitiveType.Sphere, p + new Vector3(0.05f, 0.15f, -0.03f), new Vector3(0.19f, 0.14f, 0.19f), leafLight);
            }

            // Stage 3: Full bushy mounds dotted with crisp white strawberry blossoms + golden centers
            for (int i = 0; i < moundOffsets.Length; i++)
            {
                Vector3 p = moundOffsets[i];
                AddPart(s3.transform, $"Bush_{i}Base", PrimitiveType.Sphere, p + new Vector3(0f, 0.14f, 0f), new Vector3(0.36f, 0.24f, 0.36f), leafDark);
                AddPart(s3.transform, $"Bush_{i}Crown", PrimitiveType.Sphere, p + new Vector3(-0.04f, 0.20f, 0.03f), new Vector3(0.25f, 0.18f, 0.25f), leafLight);

                Vector3 fl1 = p + new Vector3(0.11f, 0.23f, 0.06f);
                Vector3 fl2 = p + new Vector3(-0.10f, 0.22f, -0.08f);
                AddPart(s3.transform, $"Flower_{i}A", PrimitiveType.Sphere, fl1, new Vector3(0.075f, 0.035f, 0.075f), blossomWhite);
                AddPart(s3.transform, $"Flower_{i}AC", PrimitiveType.Sphere, fl1 + Vector3.up * 0.015f, new Vector3(0.032f, 0.025f, 0.032f), blossomCenter);
                AddPart(s3.transform, $"Flower_{i}B", PrimitiveType.Sphere, fl2, new Vector3(0.070f, 0.032f, 0.070f), blossomWhite);
                AddPart(s3.transform, $"Flower_{i}BC", PrimitiveType.Sphere, fl2 + Vector3.up * 0.015f, new Vector3(0.030f, 0.022f, 0.030f), blossomCenter);
            }

            // Stage 4: Mature lush bushes heavy with glossy ruby-red strawberries & green leafy caps
            for (int i = 0; i < moundOffsets.Length; i++)
            {
                Vector3 p = moundOffsets[i];
                AddPart(s4.transform, $"MatureBush_{i}A", PrimitiveType.Sphere, p + new Vector3(0f, 0.15f, 0f), new Vector3(0.40f, 0.26f, 0.40f), leafDark);
                AddPart(s4.transform, $"MatureBush_{i}B", PrimitiveType.Sphere, p + new Vector3(0.04f, 0.21f, -0.03f), new Vector3(0.28f, 0.19f, 0.28f), leafLight);

                Vector3[] berryOffsets =
                {
                    new Vector3( 0.13f, 0.17f,  0.09f),
                    new Vector3(-0.14f, 0.16f,  0.06f),
                    new Vector3( 0.03f, 0.24f, -0.11f)
                };
                for (int b = 0; b < berryOffsets.Length; b++)
                {
                    Vector3 bp = p + berryOffsets[b];
                    AddPart(s4.transform, $"Berry_{i}_{b}", PrimitiveType.Sphere, bp, new Vector3(0.078f, 0.096f, 0.078f), berryRed);
                    AddPart(s4.transform, $"Calyx_{i}_{b}", PrimitiveType.Sphere, bp + new Vector3(0f, 0.044f, 0f), new Vector3(0.056f, 0.022f, 0.056f), calyxGreen);
                }
            }

            CropVisualizer vis = root.AddComponent<CropVisualizer>();
            vis.ConfigureStages(new[] { s1, s2, s3, s4 }, 1);
            return root;
        }

        private static GameObject GetOrCreateRuntimeVisualTemplate()
        {
            if (s_runtimeVisualTemplate != null) return s_runtimeVisualTemplate;

            EnsureRuntimeMaterials();
            s_runtimeVisualTemplate = BuildFourStageStrawberryVisual(
                s_leafLightMat,
                s_leafDarkMat,
                s_blossomWhiteMat,
                s_blossomCenterMat,
                s_berryRedMat,
                s_calyxGreenMat);
            s_runtimeVisualTemplate.hideFlags = HideFlags.HideAndDontSave;
            s_runtimeVisualTemplate.SetActive(false);
            return s_runtimeVisualTemplate;
        }

        private static void EnsureRuntimeMaterials()
        {
            if (s_leafLightMat != null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            s_leafLightMat = MakeMat(lit, new Color(0.32f, 0.68f, 0.24f), 0.20f);
            s_leafDarkMat = MakeMat(lit, new Color(0.16f, 0.44f, 0.16f), 0.22f);
            s_blossomWhiteMat = MakeMat(lit, new Color(0.98f, 0.97f, 0.94f), 0.30f);
            s_blossomCenterMat = MakeMat(lit, new Color(0.96f, 0.78f, 0.18f), 0.28f);
            s_berryRedMat = MakeMat(lit, new Color(0.86f, 0.11f, 0.16f), 0.58f);
            s_calyxGreenMat = MakeMat(lit, new Color(0.24f, 0.58f, 0.20f), 0.25f);
        }

        private static Material MakeMat(Shader shader, Color color, float smoothness)
        {
            Material m = new Material(shader);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static void AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }
    }
}
