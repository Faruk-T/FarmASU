using System.Collections.Generic;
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
            if (db == null) db = Resources.Load<ItemDatabase>("ItemDatabase");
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
                    }
                }
            }

            if (matched.Count > 0)
            {
                AppendPhase8FruitRecipesIfMissing(matched, machineId, db);
                matched.Sort((a, b) => a.UnlockLevel.CompareTo(b.UnlockLevel));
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
                    FruitTreeCatalog.GetOrCreateFruitItem(FruitTreeCatalog.ApplePieItemId, db), 1, 360f, 2, 14));
            }
            else if (machineId == SugarMillId && !HasRecipeId(list, "sugar_cherry_jam"))
            {
                list.Add(MakeRuntimeRecipe("sugar_cherry_jam", "Kiraz Reçeli",
                    new[]
                    {
                        new RecipeIngredient(FruitTreeCatalog.CherryItemId, "Kiraz", 3),
                        new RecipeIngredient("white_sugar", "Beyaz Şeker", 1)
                    },
                    FruitTreeCatalog.GetOrCreateFruitItem(FruitTreeCatalog.CherryJamItemId, db), 1, 420f, 3, 18));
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
                        LivestockCatalog.GetOrCreateItem(LivestockCatalog.ChickenFeedId, db), 3, 90f, 1, 3));
                }

                if (!HasRecipeId(list, "feed_cow"))
                {
                    list.Add(MakeRuntimeRecipe("feed_cow", "İnek Yemi",
                        new[]
                        {
                            new RecipeIngredient("corn", "Mısır", 2),
                            new RecipeIngredient("barley", "Arpa", 1)
                        },
                        LivestockCatalog.GetOrCreateItem(LivestockCatalog.CowFeedId, db), 3, 120f, 2, 4));
                }

                if (!HasRecipeId(list, "feed_sheep"))
                {
                    list.Add(MakeRuntimeRecipe("feed_sheep", "Koyun Yemi",
                        new[]
                        {
                            new RecipeIngredient("wheat", "Buğday", 3),
                            new RecipeIngredient("barley", "Arpa", 1)
                        },
                        LivestockCatalog.GetOrCreateItem(LivestockCatalog.SheepFeedId, db), 3, 150f, 3, 5));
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
                    GetOrFallbackItem(db, "bread", "Ekmek", 28), 1, 180f, 1, 5));

                list.Add(MakeRuntimeRecipe("bakery_cornbread", "Mısır Ekmeği",
                    new[] { new RecipeIngredient("corn", "Mısır", 2), new RecipeIngredient("egg", "Yumurta", 2) },
                    GetOrFallbackItem(db, "cornbread", "Mısır Ekmeği", 65), 1, 300f, 2, 8));

                list.Add(MakeRuntimeRecipe("bakery_cookie", "Kurabiye",
                    new[] { new RecipeIngredient("wheat", "Buğday", 2), new RecipeIngredient("egg", "Yumurta", 2), new RecipeIngredient("brown_sugar", "Esmer Şeker", 1) },
                    GetOrFallbackItem(db, "cookie", "Kurabiye", 95), 1, 420f, 3, 12));

                AppendPhase8FruitRecipesIfMissing(list, BakeryId, db);
            }
            else if (machineId == DairyId)
            {
                list.Add(MakeRuntimeRecipe("dairy_cream", "Krema",
                    new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 1) },
                    GetOrFallbackItem(db, "cream", "Krema", 55), 1, 240f, 2, 6));

                list.Add(MakeRuntimeRecipe("dairy_butter", "Tereyağı",
                    new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 2) },
                    GetOrFallbackItem(db, "butter", "Tereyağı", 95), 1, 360f, 3, 10));

                list.Add(MakeRuntimeRecipe("dairy_cheese", "Peynir",
                    new[] { new RecipeIngredient("cow_milk", "İnek Sütü", 3) },
                    GetOrFallbackItem(db, "cheese", "Peynir", 140), 1, 540f, 4, 15));
            }
            else if (machineId == SugarMillId)
            {
                list.Add(MakeRuntimeRecipe("sugar_brown", "Esmer Şeker",
                    new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 1) },
                    GetOrFallbackItem(db, "brown_sugar", "Esmer Şeker", 38), 1, 240f, 2, 6));

                list.Add(MakeRuntimeRecipe("sugar_white", "Beyaz Şeker",
                    new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 2) },
                    GetOrFallbackItem(db, "white_sugar", "Beyaz Şeker", 68), 1, 360f, 3, 9));

                list.Add(MakeRuntimeRecipe("sugar_syrup", "Şurup",
                    new[] { new RecipeIngredient("sugarcane", "Şeker Kamışı", 4) },
                    GetOrFallbackItem(db, "syrup", "Şurup", 115), 1, 480f, 4, 14));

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
            return runtime;
        }

        /// <summary>
        /// Builds a charming stylized 3D rustic model for Bakery, Dairy, or Sugar Mill
        /// (used both for BuildMenuUI placement and Phase 4 scene setup).
        /// </summary>
        public static GameObject BuildStylizedMachineModel(string machineId, string objectName)
        {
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
    }
}
