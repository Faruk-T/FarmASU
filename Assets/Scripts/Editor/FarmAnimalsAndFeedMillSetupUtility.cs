using System.Collections.Generic;
using System.IO;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.Production;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 3 Editor Setup Utility:
    /// 1) Creates/registers Feed & Animal Product items (Tavuk Yemi, İnek Yemi, Koyun Yemi, Yumurta, Süt, Yün).
    /// 2) Creates Feed Mill recipes & Chicken/Cow/Sheep AnimalDefinitions.
    /// 3) Places real 3D Feed Mill (mill.prefab), Chicken Coop (coop.prefab), Cow Pasture & Sheep Pen
    ///    with cozy wandering 3D animals in the active scene.
    /// </summary>
    public static class FarmAnimalsAndFeedMillSetupUtility
    {
        private const string ItemsDir = "Assets/Data/Items";
        private const string RecipesDir = "Assets/Data/Production/Recipes";
        private const string AnimalsDir = "Assets/Data/Farming/Animals";
        private const string ItemDatabasePath = "Assets/Resources/ItemDatabase.asset";
        private const string MillPrefabPath = "Assets/Aletheia/Prefabs/mill.prefab";
        private const string CustomCoopPrefabPath = "Assets/Prefabs/Buildings/chicken_coop_custom.prefab";
        private const string LegacyCoopPrefabPath = "Assets/Aletheia/Prefabs/coop.prefab";
        private const string CustomAnimalBarnPrefabPath = "Assets/Prefabs/Buildings/animal_barn_custom.prefab";
        private const string CustomCowPrefabPath = "Assets/Prefabs/Animals/cow_custom.prefab";
        private const string CustomChickenPrefabPath = "Assets/Prefabs/Animals/chicken_custom.prefab";
        private const string CustomSheepPrefabPath = "Assets/Prefabs/Animals/sheep_custom.prefab";

        [MenuItem("Valley of Legacy/Farming/Faz 3 - Yem Degirmeni ve Hayvanlari Kur", false, 2)]
        public static void SetupFeedMillAndAnimalsInActiveScene()
        {
            EnsureDir(ItemsDir);
            EnsureDir(RecipesDir);
            EnsureDir(AnimalsDir);

            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);

            // 1. Feed & Animal Product Items
            ItemDefinition feedChicken = CreateOrUpdateItem("feed_chicken", "Tavuk Yemi", ItemCategory.Feed, "Tavukları beslemek için taze tahıl yemi.", 12);
            ItemDefinition feedCow = CreateOrUpdateItem("feed_cow", "İnek Yemi", ItemCategory.Feed, "İnekler için besleyici mısır ve arpa yemi.", 18);
            ItemDefinition feedSheep = CreateOrUpdateItem("feed_sheep", "Koyun Yemi", ItemCategory.Feed, "Koyunlar için doğal buğday ve arpa yemi.", 20);

            ItemDefinition egg = CreateOrUpdateItem("egg", "Yumurta", ItemCategory.AnimalProduct, "Tavuk kümesinden toplanmış taze köy yumurtası.", 22);
            ItemDefinition milk = FindExistingOrCreateItem(db, "cow_milk", "İnek Sütü", ItemCategory.AnimalProduct, "İneklerden sağılmış taze süt.", 45);
            ItemDefinition wool = FindExistingOrCreateItem(db, "wool", "Yün", ItemCategory.AnimalProduct, "Koyunlardan kırkılmış yumuşak doğal yün.", 55);

            RegisterInItemDatabase(db, new[] { feedChicken, feedCow, feedSheep, egg, milk, wool });

            // 2. Feed Mill Recipes
            ProductionRecipeDefinition recChickenFeed = CreateOrUpdateRecipe(
                "Recipe_FeedChicken", "Tavuk Yemi",
                new[] { new RecipeIngredient("wheat", "Buğday", 2), new RecipeIngredient("corn", "Mısır", 1) },
                feedChicken, 3, durationSeconds: 90f, unlockLevel: 1, xp: 3);

            ProductionRecipeDefinition recCowFeed = CreateOrUpdateRecipe(
                "Recipe_FeedCow", "İnek Yemi",
                new[] { new RecipeIngredient("corn", "Mısır", 2), new RecipeIngredient("barley", "Arpa", 1) },
                feedCow, 3, durationSeconds: 120f, unlockLevel: 2, xp: 4);

            ProductionRecipeDefinition recSheepFeed = CreateOrUpdateRecipe(
                "Recipe_FeedSheep", "Koyun Yemi",
                new[] { new RecipeIngredient("wheat", "Buğday", 3), new RecipeIngredient("barley", "Arpa", 1) },
                feedSheep, 3, durationSeconds: 150f, unlockLevel: 3, xp: 5);

            // 3. Animal Definitions
            AnimalDefinition defChicken = CreateOrUpdateAnimal(
                "Animal_Chicken", "chicken", "Tavuk", "Tavuk Kümesi",
                feedChicken, egg, durationSeconds: 180f, collectXP: 2, maxAnimals: 6, unlockLevel: 1);

            AnimalDefinition defCow = CreateOrUpdateAnimal(
                "Animal_Cow", "cow", "İnek", "İnek Ahırı",
                feedCow, milk, durationSeconds: 300f, collectXP: 4, maxAnimals: 5, unlockLevel: 2);

            AnimalDefinition defSheep = CreateOrUpdateAnimal(
                "Animal_Sheep", "sheep", "Koyun", "Koyun Ağılı",
                feedSheep, wool, durationSeconds: 420f, collectXP: 6, maxAnimals: 5, unlockLevel: 3);

            // 4. Place physical 3D Feed Mill & 3 Animal Pens using Mustafa's latest shared building prefabs
            Vector3 anchor = FindFarmsteadAnchor();
            PlaceFeedMill(anchor + new Vector3(-27f, 0f, -6f), new[] { recChickenFeed, recCowFeed, recSheepFeed });
            PlaceAnimalPen("Farm_ChickenCoop_Pen", anchor + new Vector3(14f, 0f, -10f), defChicken, 4, CustomCoopPrefabPath, LegacyCoopPrefabPath, AnimalVisualKind.Chicken);
            PlaceAnimalPen("Farm_CowPasture_Pen", anchor + new Vector3(26f, 0f, -10f), defCow, 3, CustomAnimalBarnPrefabPath, null, AnimalVisualKind.Cow);
            PlaceAnimalPen("Farm_SheepPasture_Pen", anchor + new Vector3(18f, 0f, -24f), defSheep, 3, null, null, AnimalVisualKind.Sheep);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[FarmAnimalsSetup] Faz 3 kuruldu: Yem Değirmeni, Tavuk Kümesi, İnek Ahırı ve Koyun Ağılı sahneye yerleştirildi!");
        }

        private enum AnimalVisualKind { Chicken, Cow, Sheep }

        private static ItemDefinition FindExistingOrCreateItem(ItemDatabase db, string id, string displayName, ItemCategory cat, string desc, int sellPrice)
        {
            if (db != null)
            {
                ItemDefinition existing = db.GetItem(id);
                if (existing != null) return existing;
            }
            return CreateOrUpdateItem(id, displayName, cat, desc, sellPrice);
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
            string assetName,
            string displayName,
            RecipeIngredient[] ingredients,
            ItemDefinition output,
            int outputQty,
            float durationSeconds,
            int unlockLevel,
            int xp)
        {
            string path = $"{RecipesDir}/{assetName}.asset";
            ProductionRecipeDefinition def = AssetDatabase.LoadAssetAtPath<ProductionRecipeDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ProductionRecipeDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(assetName.ToLowerInvariant(), displayName, ingredients, output, outputQty, durationSeconds, unlockLevel, xp);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static AnimalDefinition CreateOrUpdateAnimal(
            string assetName,
            string id,
            string displayName,
            string penName,
            ItemDefinition feed,
            ItemDefinition product,
            float durationSeconds,
            int collectXP,
            int maxAnimals,
            int unlockLevel)
        {
            string path = $"{AnimalsDir}/{assetName}.asset";
            AnimalDefinition def = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<AnimalDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(id, displayName, penName, feed, product, durationSeconds, collectXP, maxAnimals, unlockLevel, 1);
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

        private static void PlaceFeedMill(Vector3 targetPos, ProductionRecipeDefinition[] recipes)
        {
            GameObject existing = GameObject.Find("Farm_FeedMill_Machine");
            if (existing != null) Object.DestroyImmediate(existing);

            Vector3 grounded = SampleGround(targetPos);
            GameObject millPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MillPrefabPath);
            GameObject root;

            if (millPrefab != null)
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(millPrefab);
                root.name = "Farm_FeedMill_Machine";
                root.transform.position = grounded;
                root.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
                SeatBottomOnGround(root, grounded);
            }
            else
            {
                root = new GameObject("Farm_FeedMill_Machine");
                root.transform.position = grounded;
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = new Vector3(2.8f, 2.6f, 2.8f);
                body.transform.localPosition = new Vector3(0f, 2.6f, 0f);
                ApplyColor(body, new Color32(148, 104, 62, 255));
            }

            EnsureCollider(root);
            ProductionMachine machine = root.GetComponent<ProductionMachine>();
            if (machine == null) machine = root.AddComponent<ProductionMachine>();
            machine.Configure("feed_mill", "Yem Değirmeni", recipes, initialSlots: 3, maxSlots: 6);
        }

        private static void PlaceAnimalPen(
            string objName,
            Vector3 targetPos,
            AnimalDefinition def,
            int count,
            string primaryBuildingPrefabPath,
            string fallbackShelterPrefabPath,
            AnimalVisualKind kind)
        {
            GameObject existing = GameObject.Find(objName);
            if (existing != null) Object.DestroyImmediate(existing);

            Vector3 grounded = SampleGround(targetPos);
            GameObject root = new GameObject(objName);
            root.transform.position = grounded;

            GameObject primaryPrefab = !string.IsNullOrEmpty(primaryBuildingPrefabPath)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(primaryBuildingPrefabPath)
                : null;

            if (primaryPrefab != null)
            {
                // Use Mustafa's enterable 3D building prefab (chicken_coop_custom / animal_barn_custom) with working hinged doors!
                GameObject building = (GameObject)PrefabUtility.InstantiatePrefab(primaryPrefab);
                building.name = $"{def.DisplayName}_Binasi";
                building.transform.SetParent(root.transform, false);
                building.transform.localPosition = Vector3.zero;
                building.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                // Place a cozy wooden feed trough / interaction station right beside the entrance
                // so the building's hinged doors AND bulk animal feeding/collecting both work with [E] cleanly!
                GameObject feedStation = new GameObject("Yemlik_Etkilesim");
                feedStation.transform.SetParent(root.transform, false);
                feedStation.transform.localPosition = new Vector3(0f, 0f, 4.6f);

                GameObject trough = GameObject.CreatePrimitive(PrimitiveType.Cube);
                trough.name = "YemTeknesi";
                trough.transform.SetParent(feedStation.transform, false);
                trough.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                trough.transform.localScale = new Vector3(1.8f, 0.55f, 0.7f);
                ApplyColor(trough, new Color32(126, 84, 46, 255));
                Object.DestroyImmediate(trough.GetComponent<Collider>());

                BoxCollider feedTrigger = feedStation.AddComponent<BoxCollider>();
                feedTrigger.center = new Vector3(0f, 0.9f, 0f);
                feedTrigger.size = new Vector3(2.8f, 1.8f, 2.2f);
                feedTrigger.isTrigger = true;

                FarmAnimalPen pen = feedStation.AddComponent<FarmAnimalPen>();
                pen.Configure(def, count);

                // Spawn roaming 3D animals cleanly on the interior wooden floor (inside stalls for Cow Barn!)
                Vector3[] cowStallSlots =
                {
                    new Vector3(-2.15f, 0.58f, -2.60f),
                    new Vector3( 2.15f, 0.58f, -2.60f),
                    new Vector3(-2.15f, 0.58f,  0.00f),
                    new Vector3( 2.15f, 0.58f,  0.00f),
                    new Vector3(-2.15f, 0.58f,  2.60f),
                    new Vector3( 2.15f, 0.58f,  2.60f)
                };

                for (int i = 0; i < count; i++)
                {
                    Vector3 localPos;
                    if (kind == AnimalVisualKind.Cow)
                    {
                        localPos = cowStallSlots[i % cowStallSlots.Length];
                    }
                    else
                    {
                        float angle = (i / (float)count) * Mathf.PI * 2f;
                        localPos = new Vector3(Mathf.Cos(angle) * 1.1f, 0.16f, Mathf.Sin(angle) * 1.1f);
                    }

                    GameObject animal = BuildStylizedAnimal(kind, $"{def.DisplayName}_{i + 1}");
                    animal.transform.SetParent(root.transform, false);
                    animal.transform.localPosition = localPos;
                    FarmAnimalWanderer wander = animal.AddComponent<FarmAnimalWanderer>();
                    wander.Configure(kind == AnimalVisualKind.Cow ? 0.65f : 1.1f, kind == AnimalVisualKind.Chicken ? 0.75f : 0.45f);
                    if (kind == AnimalVisualKind.Chicken && animal.GetComponent<ChickenCoopAI>() == null)
                    {
                        animal.AddComponent<ChickenCoopAI>();
                    }
                    else if (kind == AnimalVisualKind.Cow && animal.GetComponent<CowBarnAI>() == null)
                    {
                        animal.AddComponent<CowBarnAI>();
                    }
                }

                return;
            }

            // Fallback: Cozy wooden fence perimeter (6.2m x 6.2m) for Sheep Pasture or when prefab missing
            BuildWoodenFenceYard(root.transform, 6.2f, 6.2f);

            GameObject shelterPrefab = !string.IsNullOrEmpty(fallbackShelterPrefabPath)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(fallbackShelterPrefabPath)
                : null;

            if (shelterPrefab != null)
            {
                GameObject shelter = (GameObject)PrefabUtility.InstantiatePrefab(shelterPrefab);
                shelter.transform.SetParent(root.transform, false);
                shelter.transform.localPosition = new Vector3(-1.4f, 0f, 1.4f);
                shelter.transform.localRotation = Quaternion.Euler(0f, 145f, 0f);
            }
            else
            {
                BuildSimpleWoodenShelter(root.transform, new Vector3(-1.5f, 0f, 1.5f));
            }

            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                Vector3 localPos = new Vector3(Mathf.Cos(angle) * 1.4f + 0.5f, 0f, Mathf.Sin(angle) * 1.4f - 0.5f);
                GameObject animal = BuildStylizedAnimal(kind, $"{def.DisplayName}_{i + 1}");
                animal.transform.SetParent(root.transform, false);
                animal.transform.localPosition = localPos;
                FarmAnimalWanderer wander = animal.AddComponent<FarmAnimalWanderer>();
                wander.Configure(1.4f, kind == AnimalVisualKind.Chicken ? 0.85f : 0.5f);
            }

            BoxCollider interactionBox = root.AddComponent<BoxCollider>();
            interactionBox.center = new Vector3(0f, 1.1f, 0f);
            interactionBox.size = new Vector3(6.4f, 2.2f, 6.4f);
            interactionBox.isTrigger = true;

            FarmAnimalPen fallbackPen = root.AddComponent<FarmAnimalPen>();
            fallbackPen.Configure(def, count);
        }

        private static void BuildWoodenFenceYard(Transform parent, float width, float depth)
        {
            Color woodColor = new Color32(124, 86, 52, 255);
            float hw = width * 0.5f;
            float hd = depth * 0.5f;

            Vector3[] corners =
            {
                new Vector3(-hw, 0f, -hd),
                new Vector3(hw, 0f, -hd),
                new Vector3(hw, 0f, hd),
                new Vector3(-hw, 0f, hd)
            };

            for (int i = 0; i < 4; i++)
            {
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.name = $"FencePost_{i}";
                post.transform.SetParent(parent, false);
                post.transform.localPosition = corners[i] + Vector3.up * 0.55f;
                post.transform.localScale = new Vector3(0.18f, 1.1f, 0.18f);
                ApplyColor(post, woodColor);
                Object.DestroyImmediate(post.GetComponent<Collider>());

                Vector3 next = corners[(i + 1) % 4];
                Vector3 mid = (corners[i] + next) * 0.5f;
                float len = Vector3.Distance(corners[i], next);
                Quaternion rot = Quaternion.LookRotation((next - corners[i]).normalized, Vector3.up);

                for (int r = 0; r < 2; r++)
                {
                    GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.name = $"FenceRail_{i}_{r}";
                    rail.transform.SetParent(parent, false);
                    rail.transform.localPosition = mid + Vector3.up * (r == 0 ? 0.35f : 0.78f);
                    rail.transform.localRotation = rot;
                    rail.transform.localScale = new Vector3(0.08f, 0.10f, len);
                    ApplyColor(rail, woodColor);
                    Object.DestroyImmediate(rail.GetComponent<Collider>());
                }
            }
        }

        private static void BuildSimpleWoodenShelter(Transform parent, Vector3 localPos)
        {
            GameObject shelter = new GameObject("Shelter");
            shelter.transform.SetParent(parent, false);
            shelter.transform.localPosition = localPos;

            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.SetParent(shelter.transform, false);
            roof.transform.localPosition = new Vector3(0f, 1.9f, 0f);
            roof.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            roof.transform.localScale = new Vector3(2.6f, 0.16f, 2.2f);
            ApplyColor(roof, new Color32(142, 62, 42, 255));
            Object.DestroyImmediate(roof.GetComponent<Collider>());

            Vector3[] posts = { new Vector3(-1.1f, 0.9f, -0.9f), new Vector3(1.1f, 0.9f, -0.9f), new Vector3(-1.1f, 0.9f, 0.9f), new Vector3(1.1f, 0.9f, 0.9f) };
            foreach (Vector3 p in posts)
            {
                GameObject col = GameObject.CreatePrimitive(PrimitiveType.Cube);
                col.transform.SetParent(shelter.transform, false);
                col.transform.localPosition = p;
                col.transform.localScale = new Vector3(0.14f, 1.8f, 0.14f);
                ApplyColor(col, new Color32(98, 66, 38, 255));
                Object.DestroyImmediate(col.GetComponent<Collider>());
            }
        }

        private static GameObject BuildStylizedAnimal(AnimalVisualKind kind, string name)
        {
            GameObject go = new GameObject(name);

            if (kind == AnimalVisualKind.Chicken)
            {
                GameObject chickenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CustomChickenPrefabPath);
                if (chickenPrefab != null)
                {
                    Object.DestroyImmediate(go);
                    GameObject chickenInst = (GameObject)PrefabUtility.InstantiatePrefab(chickenPrefab);
                    chickenInst.name = name;
                    return chickenInst;
                }

                CreatePart(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.28f, 0f), new Vector3(0.36f, 0.32f, 0.44f), new Color32(246, 240, 224, 255));
                CreatePart(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.46f, 0.22f), new Vector3(0.20f, 0.20f, 0.20f), new Color32(246, 240, 224, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.56f, 0.22f), new Vector3(0.06f, 0.08f, 0.12f), new Color32(204, 48, 38, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.44f, 0.34f), new Vector3(0.06f, 0.05f, 0.09f), new Color32(235, 168, 42, 255));
            }
            else if (kind == AnimalVisualKind.Cow)
            {
                GameObject cowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CustomCowPrefabPath);
                if (cowPrefab != null)
                {
                    Object.DestroyImmediate(go);
                    GameObject cowInst = (GameObject)PrefabUtility.InstantiatePrefab(cowPrefab);
                    cowInst.name = name;
                    return cowInst;
                }

                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.72f, 0f), new Vector3(0.75f, 0.65f, 1.35f), new Color32(242, 238, 230, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0.20f, 0.78f, 0.15f), new Vector3(0.42f, 0.36f, 0.52f), new Color32(52, 46, 42, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.88f, 0.82f), new Vector3(0.46f, 0.44f, 0.48f), new Color32(236, 230, 220, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.78f, 1.06f), new Vector3(0.36f, 0.24f, 0.16f), new Color32(232, 176, 172, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(-0.24f, 0.25f, 0.45f), new Vector3(0.16f, 0.50f, 0.16f), new Color32(62, 54, 48, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0.24f, 0.25f, 0.45f), new Vector3(0.16f, 0.50f, 0.16f), new Color32(62, 54, 48, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(-0.24f, 0.25f, -0.45f), new Vector3(0.16f, 0.50f, 0.16f), new Color32(62, 54, 48, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0.24f, 0.25f, -0.45f), new Vector3(0.16f, 0.50f, 0.16f), new Color32(62, 54, 48, 255));
            }
            else // Sheep
            {
                GameObject sheepPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CustomSheepPrefabPath);
                if (sheepPrefab != null)
                {
                    Object.DestroyImmediate(go);
                    GameObject sheepInst = (GameObject)PrefabUtility.InstantiatePrefab(sheepPrefab);
                    sheepInst.name = name;
                    return sheepInst;
                }

                CreatePart(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.56f, 0f), new Vector3(0.72f, 0.62f, 0.96f), new Color32(246, 244, 236, 255));
                CreatePart(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.66f, 0.54f), new Vector3(0.34f, 0.34f, 0.42f), new Color32(68, 60, 56, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(-0.20f, 0.18f, 0.26f), new Vector3(0.12f, 0.36f, 0.12f), new Color32(68, 60, 56, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0.20f, 0.18f, 0.26f), new Vector3(0.12f, 0.36f, 0.12f), new Color32(68, 60, 56, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(-0.20f, 0.18f, -0.26f), new Vector3(0.12f, 0.36f, 0.12f), new Color32(68, 60, 56, 255));
                CreatePart(go.transform, PrimitiveType.Cube, new Vector3(0.20f, 0.18f, -0.26f), new Vector3(0.12f, 0.36f, 0.12f), new Color32(68, 60, 56, 255));
            }

            return go;
        }

        private static void CreatePart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            ApplyColor(p, color);
            Object.DestroyImmediate(p.GetComponent<Collider>());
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

        private static void SeatBottomOnGround(GameObject go, Vector3 targetPos)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            go.transform.position += new Vector3(0f, (targetPos.y - 0.10f) - b.min.y, 0f);
        }

        private static void EnsureCollider(GameObject go)
        {
            if (go.GetComponentInChildren<Collider>() != null) return;
            Renderer[] rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(b.center);
            Vector3 lossy = go.transform.lossyScale;
            box.size = new Vector3(
                b.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                b.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)),
                b.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)));
        }

        private static void ApplyColor(GameObject go, Color color)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            r.sharedMaterial = mat;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }
    }
}
