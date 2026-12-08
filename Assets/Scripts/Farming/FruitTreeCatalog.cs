using System.Collections.Generic;
using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Farming
{
    public readonly struct FruitTreeSpec
    {
        public readonly string TreeStructureId;
        public readonly string DisplayName;
        public readonly string FruitItemId;
        public readonly string FruitDisplayName;
        public readonly int BuildGoldCost;
        public readonly int PruneGoldCost;
        public readonly int UnlockLevel;
        public readonly float GrowthDurationSeconds;
        public readonly int HarvestYield;
        public readonly int HarvestXP;
        public readonly int MaxHarvestsBeforePrune;
        public readonly Color32 FoliageHealthyColor;
        public readonly Color32 FruitColor;

        public FruitTreeSpec(
            string treeStructureId,
            string displayName,
            string fruitItemId,
            string fruitDisplayName,
            int buildGoldCost,
            int pruneGoldCost,
            int unlockLevel,
            float growthDurationSeconds,
            int harvestYield,
            int harvestXP,
            int maxHarvestsBeforePrune,
            Color32 foliageHealthyColor,
            Color32 fruitColor)
        {
            TreeStructureId = treeStructureId;
            DisplayName = displayName;
            FruitItemId = fruitItemId;
            FruitDisplayName = fruitDisplayName;
            BuildGoldCost = buildGoldCost;
            PruneGoldCost = pruneGoldCost;
            UnlockLevel = unlockLevel;
            GrowthDurationSeconds = growthDurationSeconds;
            HarvestYield = harvestYield;
            HarvestXP = harvestXP;
            MaxHarvestsBeforePrune = maxHarvestsBeforePrune;
            FoliageHealthyColor = foliageHealthyColor;
            FruitColor = fruitColor;
        }
    }

    /// <summary>
    /// Phase 8 Central Fruit Tree & Orchard Item Catalog:
    /// - Defines Apple Tree ("fruit_tree_apple") and Cherry Tree ("fruit_tree_cherry") specs.
    /// - Registers orchard items (apple, cherry, apple_pie, cherry_jam) into ItemDatabase at runtime
    ///   with crisp procedural icons so Silo, Barn, Inventory, Production, Orders & Save/Load work immediately.
    /// - Builds stylized 3D fruit tree models with detachable fruit clusters.
    /// </summary>
    public static class FruitTreeCatalog
    {
        public const string AppleTreeId = "fruit_tree_apple";
        public const string CherryTreeId = "fruit_tree_cherry";

        public const string AppleItemId = "apple";
        public const string CherryItemId = "cherry";
        public const string ApplePieItemId = "apple_pie";
        public const string CherryJamItemId = "cherry_jam";

        public static readonly FruitTreeSpec AppleTreeSpec = new FruitTreeSpec(
            treeStructureId: AppleTreeId,
            displayName: "Elma Ağacı",
            fruitItemId: AppleItemId,
            fruitDisplayName: "Elma",
            buildGoldCost: 120,
            pruneGoldCost: 25,
            unlockLevel: 3,
            growthDurationSeconds: 180f,
            harvestYield: 3,
            harvestXP: 6,
            maxHarvestsBeforePrune: 4,
            foliageHealthyColor: new Color32(72, 146, 58, 255),
            fruitColor: new Color32(218, 42, 42, 255));

        public static readonly FruitTreeSpec CherryTreeSpec = new FruitTreeSpec(
            treeStructureId: CherryTreeId,
            displayName: "Kiraz Ağacı",
            fruitItemId: CherryItemId,
            fruitDisplayName: "Kiraz",
            buildGoldCost: 180,
            pruneGoldCost: 35,
            unlockLevel: 5,
            growthDurationSeconds: 240f,
            harvestYield: 3,
            harvestXP: 9,
            maxHarvestsBeforePrune: 4,
            foliageHealthyColor: new Color32(58, 134, 62, 255),
            fruitColor: new Color32(182, 20, 52, 255));

        private static readonly Dictionary<string, ItemDefinition> s_runtimeItems =
            new Dictionary<string, ItemDefinition>(System.StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Sprite> s_iconCache =
            new Dictionary<string, Sprite>(System.StringComparer.OrdinalIgnoreCase);

        public static bool IsFruitTreeId(string structureId)
        {
            return structureId == AppleTreeId || structureId == CherryTreeId;
        }

        public static FruitTreeSpec GetSpec(string structureId)
        {
            return structureId == CherryTreeId ? CherryTreeSpec : AppleTreeSpec;
        }

        public static ItemDatabase ResolveItemDatabase(ItemDatabase preferred = null)
        {
            if (preferred != null) return preferred;
            ItemDatabase loaded = Resources.Load<ItemDatabase>("ItemDatabase");
            if (loaded != null) return loaded;

            ItemDatabase[] all = Resources.FindObjectsOfTypeAll<ItemDatabase>();
            return all != null && all.Length > 0 ? all[0] : null;
        }

        /// <summary>
        /// Ensures Phase 8 orchard crops & processed goods are registered in ItemDatabase
        /// so Silo, Barn, Inventory, Production Machines, Order Board, and Save/Load recognize them.
        /// </summary>
        public static void EnsureFruitItemsRegistered(ItemDatabase db = null)
        {
            db = ResolveItemDatabase(db);

            RegisterSingleItem(db, AppleItemId, "Elma", ItemCategory.Crop, 18,
                "Elma ağacından toplanan sulu kırmızı elma. Silo'da saklanır veya Fırın'da Elmalı Turta yapılır.",
                new Color32(224, 52, 46, 255), new Color32(84, 154, 54, 255));

            RegisterSingleItem(db, CherryItemId, "Kiraz", ItemCategory.Crop, 26,
                "Kiraz ağacından toplanan tatlı kırmızı kiraz. Silo'da saklanır veya Şeker Değirmeni'nde Kiraz Reçeli yapılır.",
                new Color32(186, 22, 58, 255), new Color32(72, 146, 58, 255));

            RegisterSingleItem(db, ApplePieItemId, "Elmalı Turta", ItemCategory.ProcessedGood, 115,
                "Fırın'da taze elma, buğday ve yumurtayla pişen sıcak tarçınlı turta.",
                new Color32(216, 152, 72, 255), new Color32(184, 62, 42, 255));

            RegisterSingleItem(db, CherryJamItemId, "Kiraz Reçeli", ItemCategory.ProcessedGood, 145,
                "Şeker Değirmeni'nde taze kiraz ve beyaz şekerle kaynatılan ev yapımı kavanoz reçel.",
                new Color32(174, 28, 66, 255), new Color32(242, 224, 186, 255));
        }

        public static ItemDefinition GetOrCreateFruitItem(string itemId, ItemDatabase db = null)
        {
            EnsureFruitItemsRegistered(db);
            db = ResolveItemDatabase(db);
            if (db != null)
            {
                ItemDefinition existing = db.GetItem(itemId);
                if (existing != null) return existing;
            }

            s_runtimeItems.TryGetValue(itemId, out ItemDefinition fallback);
            return fallback;
        }

        public static Sprite GetOrCreateIcon(string key, Color32 primary, Color32 accent)
        {
            if (s_iconCache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color cMain = primary;
            Color cDark = Color.Lerp(cMain, Color.black, 0.28f);
            Color cHighlight = Color.Lerp(cMain, Color.white, 0.35f);
            Color cAccent = accent;

            Vector2 center = new Vector2(size * 0.5f, size * 0.45f);
            float radius = size * 0.33f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d = Vector2.Distance(p, center);
                    Color pixel = clear;

                    if (d <= radius)
                    {
                        float t = Mathf.Clamp01(d / radius);
                        pixel = Color.Lerp(cMain, cDark, t * t * 0.75f);
                        float hi = Vector2.Distance(p, center + new Vector2(-radius * 0.32f, radius * 0.30f));
                        if (hi < radius * 0.28f)
                        {
                            pixel = Color.Lerp(pixel, cHighlight, 1f - hi / (radius * 0.28f));
                        }
                    }

                    // Leaf / top garnish
                    Vector2 leafCenter = new Vector2(size * 0.56f, size * 0.80f);
                    float ld = Vector2.Distance(new Vector2((x - leafCenter.x) * 0.8f, (y - leafCenter.y) * 1.4f), Vector2.zero);
                    if (ld < size * 0.14f)
                    {
                        pixel = cAccent;
                    }

                    // Small stem
                    if (Mathf.Abs(x - size * 0.49f) <= 2f && y >= size * 0.72f && y <= size * 0.88f)
                    {
                        pixel = new Color32(104, 68, 36, 255);
                    }

                    tex.SetPixel(x, y, pixel);
                }
            }

            tex.Apply();
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            sprite.name = $"Icon_{key}";
            s_iconCache[key] = sprite;
            return sprite;
        }

        private static void RegisterSingleItem(
            ItemDatabase db,
            string id,
            string displayName,
            ItemCategory category,
            int sellPrice,
            string description,
            Color32 primaryColor,
            Color32 accentColor)
        {
            if (db != null && db.GetItem(id) != null)
            {
                s_runtimeItems[id] = db.GetItem(id);
                return;
            }

            if (!s_runtimeItems.TryGetValue(id, out ItemDefinition def) || def == null)
            {
                def = ScriptableObject.CreateInstance<ItemDefinition>();
                Sprite icon = GetOrCreateIcon(id, primaryColor, accentColor);
                def.Initialize(id, displayName, 99, icon, null, category, description, sellPrice);
                s_runtimeItems[id] = def;
            }

            if (db != null)
            {
                db.RegisterRuntimeItem(def);
            }
        }

        /// <summary>
        /// Builds a charming stylized 3D fruit tree prefab/template for BuildMenuUI and runtime spawning.
        /// Contains named child pivots ("VisualScaler", "CanopyRoot", "FruitClusterRoot", "BlossomClusterRoot")
        /// so FruitTreePlot can animate stages cleanly.
        /// </summary>
        public static GameObject BuildStylizedFruitTreeModel(string structureId, string objectName)
        {
            FruitTreeSpec spec = GetSpec(structureId);
            bool isCherry = structureId == CherryTreeId;

            GameObject root = new GameObject(objectName);

            GameObject scaler = new GameObject("VisualScaler");
            scaler.transform.SetParent(root.transform, false);

            // Soil mulch ring at base so tree sits nicely on a 1.50m grid cell
            AddPrimitivePart(scaler.transform, "MulchRing", PrimitiveType.Cylinder,
                new Vector3(0f, 0.04f, 0f), new Vector3(1.22f, 0.04f, 1.22f), new Color32(102, 74, 46, 255));

            // Sturdy rustic trunk + two angled boughs
            Color32 trunkCol = isCherry ? new Color32(98, 60, 42, 255) : new Color32(114, 74, 44, 255);
            AddPrimitivePart(scaler.transform, "Trunk", PrimitiveType.Cylinder,
                new Vector3(0f, 0.92f, 0f), new Vector3(0.32f, 0.92f, 0.32f), trunkCol);

            GameObject branchL = AddPrimitivePart(scaler.transform, "BranchL", PrimitiveType.Cylinder,
                new Vector3(-0.34f, 1.58f, 0.10f), new Vector3(0.14f, 0.45f, 0.14f), trunkCol);
            branchL.transform.localRotation = Quaternion.Euler(0f, 0f, 34f);

            GameObject branchR = AddPrimitivePart(scaler.transform, "BranchR", PrimitiveType.Cylinder,
                new Vector3(0.34f, 1.55f, -0.08f), new Vector3(0.14f, 0.44f, 0.14f), trunkCol);
            branchR.transform.localRotation = Quaternion.Euler(0f, 0f, -32f);

            // Lush multi-puff canopy
            GameObject canopyRoot = new GameObject("CanopyRoot");
            canopyRoot.transform.SetParent(scaler.transform, false);

            Color32 leafMain = spec.FoliageHealthyColor;
            Color32 leafLight = Color32.Lerp(leafMain, new Color32(148, 206, 92, 255), 0.30f);

            AddPrimitivePart(canopyRoot.transform, "CanopyCenter", PrimitiveType.Sphere,
                new Vector3(0f, 2.38f, 0f), new Vector3(1.88f, 1.52f, 1.88f), leafMain);
            AddPrimitivePart(canopyRoot.transform, "CanopyLeft", PrimitiveType.Sphere,
                new Vector3(-0.68f, 2.08f, 0.25f), new Vector3(1.22f, 1.06f, 1.22f), leafLight);
            AddPrimitivePart(canopyRoot.transform, "CanopyRight", PrimitiveType.Sphere,
                new Vector3(0.68f, 2.12f, -0.22f), new Vector3(1.26f, 1.08f, 1.26f), leafMain);
            AddPrimitivePart(canopyRoot.transform, "CanopyTop", PrimitiveType.Sphere,
                new Vector3(0.05f, 2.95f, 0.08f), new Vector3(1.28f, 0.96f, 1.28f), leafLight);

            // Blossom buds (visible during Growing stage)
            GameObject blossomsRoot = new GameObject("BlossomClusterRoot");
            blossomsRoot.transform.SetParent(scaler.transform, false);
            Color32 blossomCol = isCherry ? new Color32(255, 186, 212, 255) : new Color32(255, 246, 224, 255);
            Vector3[] fruitOffsets =
            {
                new Vector3(-0.78f, 2.05f,  0.54f),
                new Vector3( 0.72f, 2.16f,  0.56f),
                new Vector3( 0.02f, 2.42f,  0.88f),
                new Vector3(-0.66f, 2.28f, -0.62f),
                new Vector3( 0.68f, 2.02f, -0.58f),
                new Vector3( 0.08f, 2.66f, -0.78f),
                new Vector3(-0.96f, 2.12f, -0.06f),
                new Vector3( 0.95f, 2.22f,  0.08f),
                new Vector3(-0.22f, 2.98f,  0.46f)
            };

            for (int i = 0; i < fruitOffsets.Length; i++)
            {
                AddPrimitivePart(blossomsRoot.transform, $"Blossom_{i}", PrimitiveType.Sphere,
                    fruitOffsets[i], new Vector3(0.16f, 0.16f, 0.16f), blossomCol);
            }

            // Ripe 3D fruit cluster (visible when FruitReady!)
            GameObject fruitsRoot = new GameObject("FruitClusterRoot");
            fruitsRoot.transform.SetParent(scaler.transform, false);
            float fruitDiam = isCherry ? 0.18f : 0.25f;
            for (int i = 0; i < fruitOffsets.Length; i++)
            {
                Vector3 pos = fruitOffsets[i];
                AddPrimitivePart(fruitsRoot.transform, $"Fruit_{i}", PrimitiveType.Sphere,
                    pos, new Vector3(fruitDiam, fruitDiam, fruitDiam), spec.FruitColor);
                if (isCherry)
                {
                    // Twin cherry companion berry
                    AddPrimitivePart(fruitsRoot.transform, $"FruitTwin_{i}", PrimitiveType.Sphere,
                        pos + new Vector3(0.11f, -0.05f, 0.05f), new Vector3(fruitDiam * 0.92f, fruitDiam * 0.92f, fruitDiam * 0.92f), spec.FruitColor);
                }
            }

            // Trunk collider (walkable around canopy, solid trunk) + generous interact trigger
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.25f, 0f);
            col.size = new Vector3(1.10f, 2.50f, 1.10f);

            return root;
        }

        private static GameObject AddPrimitivePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;

            Collider c = p.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }

            Renderer r = p.GetComponent<Renderer>();
            if (r != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                else mat.color = color;
                r.sharedMaterial = mat;
            }
            return p;
        }
    }
}
