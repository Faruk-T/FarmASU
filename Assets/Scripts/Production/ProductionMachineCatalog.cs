using System.Collections.Generic;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Production
{
    /// <summary>
    /// Central runtime & editor catalog for Hay Day production buildings
    /// (Feed Mill, Bakery, Dairy, Sugar Mill).
    /// Automatically resolves recipes from Resources/Production/Recipes or builds runtime fallbacks
    /// from ItemDatabase so machines placed from BuildMenuUI ([B]) always work immediately.
    /// </summary>
    public static class ProductionMachineCatalog
    {
        public const string FeedMillId = "feed_mill";
        public const string BakeryId = "bakery";
        public const string DairyId = "dairy";
        public const string SugarMillId = "sugar_mill";

        public static string GetDisplayName(string machineId)
        {
            switch (machineId)
            {
                case BakeryId: return "Fırın";
                case DairyId: return "Mandıra";
                case SugarMillId: return "Şeker Değirmeni";
                case FeedMillId: return "Yem Değirmeni";
                default: return "Üretim Makinesi";
            }
        }

        public static int GetInitialSlots(string machineId)
        {
            return machineId == FeedMillId ? 3 : 2;
        }

        public static ProductionRecipeDefinition[] ResolveRecipes(string machineId, ItemDatabase db = null)
        {
            db = FruitTreeCatalog.ResolveItemDatabase(db);
            FruitTreeCatalog.EnsureFruitItemsRegistered(db);
            LivestockCatalog.EnsureLivestockItemsRegistered(db);

            ProductionRecipeDefinition[] allResources = Resources.LoadAll<ProductionRecipeDefinition>("Production/Recipes");
            List<ProductionRecipeDefinition> matched = new List<ProductionRecipeDefinition>();

            string prefix = GetRecipePrefix(machineId);
            if (allResources != null && !string.IsNullOrEmpty(prefix))
            {
                for (int i = 0; i < allResources.Length; i++)
                {
                    if (allResources[i] != null && allResources[i].RecipeId.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    {
                        matched.Add(allResources[i]);
                        if (db != null && allResources[i].OutputItem != null)
                        {
                            db.RegisterRuntimeItem(allResources[i].OutputItem);
                        }
                    }
                }
            }

            if (matched.Count > 0)
            {
                AppendPhase8FruitRecipesIfMissing(matched, machineId, db);
                matched.Sort((a, b) =>
                {
                    int lvl = a.EffectiveUnlockLevel.CompareTo(b.EffectiveUnlockLevel);
                    return lvl != 0 ? lvl : a.DurationSeconds.CompareTo(b.DurationSeconds);
                });
                return matched.ToArray();
            }

            return BuildRuntimeFallbackRecipes(machineId, db);
        }

        private static void AppendPhase8FruitRecipesIfMissing(List<ProductionRecipeDefinition> list, string machineId, ItemDatabase db)
        {
            if (machineId == BakeryId && !HasRecipeId(list, "bakery_apple_pie"))
            {
                list.Add(MakeRuntimeRecipe("bakery_apple_pie", "Elmalı Turta",
                    new[]
                    {
                        new RecipeIngredient(FruitTreeCatalog.AppleItemId, "Elma", 2),
                        new RecipeIngredient("wheat", "Buğday", 2),
                        new RecipeIngredient("egg", "Yumurta", 1)
                    },
                    FruitTreeCatalog.GetOrCreateFruitItem(FruitTreeCatalog.ApplePieItemId, db), 1, 360f, 3, 14));
            }
            else if (machineId == SugarMillId && !HasRecipeId(list, "sugar_cherry_jam"))
            {
                list.Add(MakeRuntimeRecipe("sugar_cherry_jam", "Kiraz Reçeli",
                    new[]
                    {
                        new RecipeIngredient(FruitTreeCatalog.CherryItemId, "Kiraz", 3),
                        new RecipeIngredient("white_sugar", "Beyaz Şeker", 1)
                    },
                    FruitTreeCatalog.GetOrCreateFruitItem(FruitTreeCatalog.CherryJamItemId, db), 1, 420f, 6, 18));
            }
            else if (machineId == FeedMillId)
            {
                if (!HasRecipeId(list, "feed_chicken"))
                {
                    list.Add(MakeRuntimeRecipe("feed_chicken", "Tavuk Yemi",
                        new[]
                        {
                            new RecipeIngredient("wheat", "Buğday", 2),
                            new RecipeIngredient("corn", "Mısır", 1)
                        },
                        LivestockCatalog.GetOrCreateItem(LivestockCatalog.ChickenFeedId, db), 3, 90f, 3, 3));
                }

                if (!HasRecipeId(list, "feed_cow"))
                {
                    list.Add(MakeRuntimeRecipe("feed_cow", "İnek Yemi",
                        new[]
                        {
                            new RecipeIngredient("corn", "Mısır", 2),
                            new RecipeIngredient("barley", "Arpa", 1)
                        },
                        LivestockCatalog.GetOrCreateItem(LivestockCatalog.CowFeedId, db), 3, 120f, 4, 4));
                }

                if (!HasRecipeId(list, "feed_sheep"))
                {
                    list.Add(MakeRuntimeRecipe("feed_sheep", "Koyun Yemi",
                        new[]
                        {
                            new RecipeIngredient("wheat", "Buğday", 3),
                            new RecipeIngredient("barley", "Arpa", 1)
                        },
                        LivestockCatalog.GetOrCreateItem(LivestockCatalog.SheepFeedId, db), 3, 150f, 6, 5));
                }
            }
        }

        private static bool HasRecipeId(List<ProductionRecipeDefinition> list, string recipeId)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].RecipeId, recipeId, System.StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static void ConfigureMachine(ProductionMachine machine, string machineId, ItemDatabase db = null)
        {
            if (machine == null) return;
            ProductionRecipeDefinition[] recipes = ResolveRecipes(machineId, db);
            machine.Configure(machineId, GetDisplayName(machineId), recipes, GetInitialSlots(machineId), maxSlots: 6);
        }

        private static string GetRecipePrefix(string machineId)
        {
            switch (machineId)
            {
                case BakeryId: return "bakery_";
                case DairyId: return "dairy_";
                case SugarMillId: return "sugar_";
                case FeedMillId: return "feed_";
                default: return string.Empty;
            }
        }

        private static ProductionRecipeDefinition[] BuildRuntimeFallbackRecipes(string machineId, ItemDatabase db)
        {
            List<ProductionRecipeDefinition> list = new List<ProductionRecipeDefinition>();

            if (machineId == BakeryId)
            {
                list.Add(MakeRuntimeRecipe("bakery_bread", "Ekmek",
                    new[] { new RecipeIngredient("wheat", "Buğday", 3) },
                    GetOrFallbackItem(db, "bread", "Ekmek", 28), 1, 180f, 2, 5));

                list.Add(MakeRuntimeRecipe("bakery_cornbread", "Mısır Ekmeği",
                    new[] { new RecipeIngredient("corn", "Mısır", 2), new RecipeIngredient("egg", "Yumurta", 2) },
                    GetOrFallbackItem(db, "cornbread", "Mısır Ekmeği", 65), 1, 300f, 3, 8));

                list.Add(MakeRuntimeRecipe("bakery_cookie", "Kurabiye",
                    new[] { new RecipeIngredient("wheat", "Buğday", 2), new RecipeIngredient("egg", "Yumurta", 2), new RecipeIngredient("brown_sugar", "Esmer Şeker", 1) },
                    GetOrFallbackItem(db, "cookie", "Kurabiye", 95), 1, 420f, 5, 12));

                AppendPhase8FruitRecipesIfMissing(list, BakeryId, db);
            }
            else if (machineId == DairyId)
            {
                list.Add(MakeRuntimeRecipe("dairy_cream", "Krema",
                    new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 1) },
                    GetOrFallbackItem(db, "cream", "Krema", 55), 1, 240f, 5, 6));

                list.Add(MakeRuntimeRecipe("dairy_butter", "Tereyağı",
                    new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 2) },
                    GetOrFallbackItem(db, "butter", "Tereyağı", 95), 1, 360f, 5, 10));

                list.Add(MakeRuntimeRecipe("dairy_cheese", "Peynir",
                    new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 3) },
                    GetOrFallbackItem(db, "cheese", "Peynir", 140), 1, 540f, 6, 15));
            }
            else if (machineId == SugarMillId)
            {
                list.Add(MakeRuntimeRecipe("sugar_brown", "Esmer Şeker",
                    new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 1) },
                    GetOrFallbackItem(db, "brown_sugar", "Esmer Şeker", 38), 1, 240f, 5, 6));

                list.Add(MakeRuntimeRecipe("sugar_white", "Beyaz Şeker",
                    new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 2) },
                    GetOrFallbackItem(db, "white_sugar", "Beyaz Şeker", 68), 1, 360f, 5, 9));

                list.Add(MakeRuntimeRecipe("sugar_syrup", "Şurup",
                    new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 4) },
                    GetOrFallbackItem(db, "syrup", "Şurup", 115), 1, 480f, 6, 14));

                AppendPhase8FruitRecipesIfMissing(list, SugarMillId, db);
            }
            else if (machineId == FeedMillId)
            {
                AppendPhase8FruitRecipesIfMissing(list, FeedMillId, db);
            }

            return list.ToArray();
        }

        private static ProductionRecipeDefinition MakeRuntimeRecipe(
            string id,
            string displayName,
            RecipeIngredient[] ingredients,
            ItemDefinition output,
            int qty,
            float duration,
            int unlockLevel,
            int xp)
        {
            ProductionRecipeDefinition rec = ScriptableObject.CreateInstance<ProductionRecipeDefinition>();
            rec.Initialize(id, displayName, ingredients, output, qty, duration, unlockLevel, xp);
            return rec;
        }

        private static ItemDefinition GetOrFallbackItem(ItemDatabase db, string id, string displayName, int sellPrice)
        {
            if (db != null)
            {
                ItemDefinition existing = db.GetItem(id);
                if (existing != null) return existing;
            }

            ItemDefinition runtime = ScriptableObject.CreateInstance<ItemDefinition>();
            runtime.Initialize(id, displayName, 99, null, null, ItemCategory.ProcessedGood, $"{displayName} (işlenmiş çiftlik ürünü).", sellPrice);
            db?.RegisterRuntimeItem(runtime);
            return runtime;
        }

        public static ProductionBuildingAssetConfig GetCustomBuildingConfig(string machineId)
        {
            if (machineId == BakeryId)
                return Resources.Load<ProductionBuildingAssetConfig>("Environment/FirinAssetConfig");
            if (machineId == DairyId)
                return Resources.Load<ProductionBuildingAssetConfig>("Environment/MandiraAssetConfig");
            if (machineId == SugarMillId)
                return Resources.Load<ProductionBuildingAssetConfig>("Environment/SekerDegirmeniAssetConfig");
            if (machineId == FeedMillId)
                return Resources.Load<ProductionBuildingAssetConfig>("Environment/YemDegirmeniAssetConfig");
            return null;
        }

        public static string GetInteriorInteractionZoneName(string machineId)
        {
            if (machineId == DairyId) return "MandiraUretimEtkilesim";
            if (machineId == SugarMillId) return "SekerDegirmeniUretimEtkilesim";
            if (machineId == FeedMillId) return "YemDegirmeniUretimEtkilesim";
            return null;
        }

        /// <summary>
        /// Builds the 3D model for Bakery, Dairy, Feed Mill, or Sugar Mill
        /// (uses the custom baked Blender prefab for Fırın & Mandıra when available,
        /// with stylized procedural fallback for other machines).
        /// </summary>
        public static GameObject BuildStylizedMachineModel(string machineId, string objectName)
        {
            ProductionBuildingAssetConfig customCfg = GetCustomBuildingConfig(machineId);
            if (customCfg != null && customCfg.BuildingPrefab != null)
            {
                GameObject customInst = Object.Instantiate(customCfg.BuildingPrefab);
                customInst.name = objectName;
                return customInst;
            }

            GameObject root = new GameObject(objectName);

            if (machineId == BakeryId)
            {
                // Stone bakery oven with brick dome, glowing hearth, timber counter & tall chimney
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(3.4f, 0.4f, 3.0f), new Color32(124, 118, 110, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.35f, -0.15f), new Vector3(2.8f, 1.9f, 2.3f), new Color32(218, 198, 166, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 2.55f, -0.15f), new Vector3(3.2f, 0.45f, 2.7f), new Color32(158, 68, 44, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0.85f, 3.35f, -0.45f), new Vector3(0.65f, 1.8f, 0.65f), new Color32(132, 62, 46, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.95f, 1.02f), new Vector3(0.95f, 0.85f, 0.16f), new Color32(236, 126, 36, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(-0.95f, 0.72f, 1.25f), new Vector3(1.0f, 0.16f, 0.55f), new Color32(118, 78, 44, 255));
            }
            else if (machineId == DairyId)
            {
                // Whitewashed creamery with slate-blue gable roof & metallic milk churns
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(3.6f, 0.36f, 3.2f), new Color32(130, 124, 118, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.38f, 0f), new Vector3(3.1f, 2.05f, 2.6f), new Color32(244, 240, 232, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 2.62f, 0f), new Vector3(3.5f, 0.50f, 3.0f), new Color32(66, 108, 146, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.05f, 1.32f), new Vector3(0.9f, 1.45f, 0.12f), new Color32(112, 76, 46, 255));
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(-1.15f, 0.62f, 1.35f), new Vector3(0.38f, 0.42f, 0.38f), new Color32(204, 212, 220, 255));
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(1.15f, 0.62f, 1.35f), new Vector3(0.38f, 0.42f, 0.38f), new Color32(204, 212, 220, 255));
            }
            else if (machineId == FeedMillId)
            {
                // Cozy rustic feed mill tower with timber roof & spinning sail blades
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.2f, 0f), new Vector3(3.4f, 0.4f, 3.4f), new Color32(124, 118, 110, 255));
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 2.0f, 0f), new Vector3(2.5f, 1.8f, 2.5f), new Color32(166, 116, 68, 255));
                AddPart(root.transform, PrimitiveType.Sphere, new Vector3(0f, 3.85f, 0f), new Vector3(2.8f, 1.4f, 2.8f), new Color32(142, 62, 42, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 2.75f, 1.38f), new Vector3(2.9f, 0.24f, 0.08f), new Color32(236, 224, 194, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 2.75f, 1.38f), new Vector3(0.24f, 2.9f, 0.08f), new Color32(236, 224, 194, 255));
            }
            else // SugarMillId
            {
                // Timber-framed sugar crusher with warm terracotta roof & brass rollers
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(3.4f, 0.36f, 3.0f), new Color32(118, 96, 72, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 1.30f, -0.1f), new Vector3(2.8f, 1.9f, 2.3f), new Color32(162, 116, 72, 255));
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 2.48f, -0.1f), new Vector3(3.3f, 0.42f, 2.8f), new Color32(178, 128, 48, 255));
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(-0.45f, 1.05f, 1.18f), new Vector3(0.45f, 0.55f, 0.45f), new Color32(216, 178, 78, 255));
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(0.45f, 1.05f, 1.18f), new Vector3(0.45f, 0.55f, 0.45f), new Color32(216, 178, 78, 255));
            }

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.4f, 0f);
            col.size = new Vector3(3.6f, 2.8f, 3.2f);
            return root;
        }

        private static void AddPart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            Object.DestroyImmediate(p.GetComponent<Collider>());

            Renderer r = p.GetComponent<Renderer>();
            if (r != null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(urpLit);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                else mat.color = color;
                r.sharedMaterial = mat;
            }
        }

        private static readonly Dictionary<string, Sprite> s_machineIcons = new Dictionary<string, Sprite>();

        /// <summary>
        /// Generates crisp stylized 64x64 rustic emblem icons for BuildMenuUI production building cards
        /// (Yem Değirmeni, Fırın, Mandıra, Şeker Değirmeni) so cards are never blank.
        /// </summary>
        public static Sprite GetOrCreateMachineIcon(string machineId)
        {
            if (string.IsNullOrEmpty(machineId)) return null;
            if (s_machineIcons.TryGetValue(machineId, out Sprite cached) && cached != null) return cached;

            const int w = 64, h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(46, 26, 12, 255);

            // Soft circular warm parchment medallion backdrop
            DrawIconCircle(px, w, h, 32f, 32f, 29f, new Color32(78, 48, 24, 150));
            DrawIconCircle(px, w, h, 32f, 32f, 26.5f, new Color32(236, 214, 174, 235));

            if (machineId == FeedMillId)
            {
                // Rustic wooden windmill tower + red cap + crisp windmill blades
                DrawIconRect(px, w, h, 22, 10, 42, 34, outline);
                DrawIconRect(px, w, h, 24, 12, 40, 32, new Color32(174, 122, 70, 255));
                DrawIconRect(px, w, h, 28, 12, 36, 21, new Color32(94, 58, 30, 255)); // door
                DrawIconCircle(px, w, h, 32f, 35f, 11f, outline);
                DrawIconCircle(px, w, h, 32f, 35f, 9f, new Color32(162, 68, 44, 255));
                // Four diagonal white sails centered at (32, 37)
                DrawIconLine(px, w, h, 14f, 55f, 50f, 19f, 3.2f, outline);
                DrawIconLine(px, w, h, 14f, 19f, 50f, 55f, 3.2f, outline);
                DrawIconLine(px, w, h, 15f, 54f, 49f, 20f, 1.9f, new Color32(246, 236, 208, 255));
                DrawIconLine(px, w, h, 15f, 20f, 49f, 54f, 1.9f, new Color32(246, 236, 208, 255));
                DrawIconCircle(px, w, h, 32f, 37f, 3.6f, new Color32(234, 184, 72, 255));
            }
            else if (machineId == BakeryId)
            {
                // Cozy stone bakery oven with terracotta roof, brick chimney & glowing fire hearth
                DrawIconRect(px, w, h, 40, 36, 50, 54, outline);
                DrawIconRect(px, w, h, 42, 38, 48, 52, new Color32(146, 68, 48, 255)); // chimney
                DrawIconCircle(px, w, h, 46f, 56f, 3.5f, new Color32(244, 240, 234, 210)); // puff
                DrawIconRect(px, w, h, 13, 12, 51, 36, outline);
                DrawIconRect(px, w, h, 15, 14, 49, 34, new Color32(226, 204, 168, 255)); // body
                DrawIconRect(px, w, h, 10, 33, 54, 42, outline);
                DrawIconRect(px, w, h, 12, 35, 52, 40, new Color32(172, 70, 44, 255)); // roof
                DrawIconCircle(px, w, h, 32f, 22f, 9f, outline);
                DrawIconCircle(px, w, h, 32f, 22f, 7f, new Color32(236, 114, 28, 255)); // hearth fire
                DrawIconCircle(px, w, h, 32f, 20f, 4.2f, new Color32(255, 214, 72, 255)); // bright flame
            }
            else if (machineId == DairyId)
            {
                // Whitewashed creamery with slate-blue gable roof + silver milk churn
                DrawIconRect(px, w, h, 13, 12, 45, 34, outline);
                DrawIconRect(px, w, h, 15, 14, 43, 32, new Color32(246, 242, 234, 255)); // walls
                DrawIconRect(px, w, h, 10, 32, 48, 42, outline);
                DrawIconRect(px, w, h, 12, 34, 46, 40, new Color32(66, 116, 164, 255)); // blue roof
                DrawIconRect(px, w, h, 24, 14, 34, 26, new Color32(126, 86, 48, 255)); // door
                // Milk churn right side
                DrawIconRect(px, w, h, 43, 11, 56, 29, outline);
                DrawIconRect(px, w, h, 45, 13, 54, 27, new Color32(204, 218, 232, 255));
                DrawIconRect(px, w, h, 46, 28, 53, 34, outline);
                DrawIconRect(px, w, h, 47, 29, 52, 33, new Color32(244, 248, 255, 255));
            }
            else // SugarMillId
            {
                // Timber sugar crusher with warm amber roof, brass rollers & green cane stalks
                DrawIconRect(px, w, h, 14, 12, 50, 34, outline);
                DrawIconRect(px, w, h, 16, 14, 48, 32, new Color32(168, 120, 74, 255)); // timber body
                DrawIconRect(px, w, h, 10, 32, 54, 42, outline);
                DrawIconRect(px, w, h, 12, 34, 52, 40, new Color32(206, 146, 46, 255)); // golden roof
                // Twin brass crushing rollers
                DrawIconCircle(px, w, h, 26f, 23f, 6.2f, outline);
                DrawIconCircle(px, w, h, 26f, 23f, 4.6f, new Color32(236, 194, 76, 255));
                DrawIconCircle(px, w, h, 38f, 23f, 6.2f, outline);
                DrawIconCircle(px, w, h, 38f, 23f, 4.6f, new Color32(236, 194, 76, 255));
                // Sugar cane stalks rising behind
                DrawIconLine(px, w, h, 18f, 41f, 23f, 54f, 2.2f, new Color32(94, 168, 62, 255));
                DrawIconLine(px, w, h, 25f, 41f, 29f, 55f, 2.2f, new Color32(124, 194, 74, 255));
            }

            tex.SetPixels32(px);
            tex.Apply();
            Sprite spr = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            s_machineIcons[machineId] = spr;
            return spr;
        }

        private static void DrawIconRect(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color32 col)
        {
            x0 = Mathf.Clamp(x0, 0, w - 1); x1 = Mathf.Clamp(x1, 0, w - 1);
            y0 = Mathf.Clamp(y0, 0, h - 1); y1 = Mathf.Clamp(y1, 0, h - 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    px[y * w + x] = col;
        }

        private static void DrawIconCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r));
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy <= r2) px[y * w + x] = col;
                }
            }
        }

        private static void DrawIconLine(Color32[] px, int w, int h, float x0, float y0, float x1, float y1, float r, Color32 col)
        {
            int steps = Mathf.Max(8, Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)) * 2f));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                DrawIconCircle(px, w, h, Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), r, col);
            }
        }
    }
}
