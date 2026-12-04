#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using FarmASU.Farming;
using FarmASU.UI;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Converts the imported BuildModels (.obj + textures) into shared .mat and .prefab assets
    /// under Assets/Art/BuildModels/Materials/ and Assets/Prefabs/Buildings/ so the whole team
    /// can drag-and-drop them in Edit Mode and BuildMenuUI references real prefabs.
    /// </summary>
    public static class BuildModelsPrefabExporter
    {
        private const string PrefabsOutputDir = "Assets/Prefabs/Buildings";
        private const string MaterialsOutputDir = "Assets/Art/BuildModels/Materials";
        private const string ManifestAssetPath = "Assets/Resources/BuildModels/manifest.json";

        [Serializable]
        private class ManifestRoot
        {
            public ManifestEntry[] items;
        }

        [Serializable]
        private class ManifestEntry
        {
            public string id;
            public string replaceId;
            public string displayName;
            public int category;
            public int woodCost;
            public int stoneCost;
            public int wheatCost;
            public int goldCost;
            public bool alignToSlope;
            public bool hiddenFromCatalog;
            public float[] worldSize;
            public string modelResourcePath;
            public string iconResourcePath;
            public MaterialEntry[] materials;
        }

        [Serializable]
        private class MaterialEntry
        {
            public string matName;
            public string texFile;
            public string texResourcePath;
            public float[] color;
            public float metallic;
            public float smoothness;
        }

        [InitializeOnLoadMethod]
        private static void AutoExportMissingPrefabsOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(ManifestAssetPath)) return;

                // Export only if key prefabs don't exist yet
                if (!File.Exists($"{PrefabsOutputDir}/merchant_shop.prefab") ||
                    !File.Exists($"{PrefabsOutputDir}/barn_custom.prefab") ||
                    !File.Exists($"{PrefabsOutputDir}/silo.prefab") ||
                    !File.Exists($"{PrefabsOutputDir}/chicken_coop_custom.prefab") ||
                    !File.Exists($"{PrefabsOutputDir}/animal_barn_custom.prefab"))
                {
                    ExportAllBuildModelPrefabs();
                }
            };
        }

        [MenuItem("FarmASU/Build/Export BuildModels to Shared Prefabs")]
        public static void ExportAllBuildModelPrefabs()
        {
            TextAsset manifestText = AssetDatabase.LoadAssetAtPath<TextAsset>(ManifestAssetPath);
            if (manifestText == null || string.IsNullOrWhiteSpace(manifestText.text))
            {
                Debug.LogWarning("[BuildModelsPrefabExporter] manifest.json not found.");
                return;
            }

            ManifestRoot manifest = JsonUtility.FromJson<ManifestRoot>(manifestText.text);
            if (manifest == null || manifest.items == null) return;

            EnsureFolder("Assets/Prefabs");
            EnsureFolder(PrefabsOutputDir);
            EnsureFolder("Assets/Art");
            EnsureFolder("Assets/Art/BuildModels");
            EnsureFolder(MaterialsOutputDir);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Dictionary<string, GameObject> generatedPrefabs = new Dictionary<string, GameObject>();
            Dictionary<string, ManifestEntry> entriesById = new Dictionary<string, ManifestEntry>();
            ManifestEntry barnExteriorEntry = null;
            ManifestEntry barnInteriorEntry = null;

            for (int i = 0; i < manifest.items.Length; i++)
            {
                ManifestEntry entry = manifest.items[i];
                if (entry == null || string.IsNullOrEmpty(entry.id)) continue;
                entriesById[entry.id] = entry;

                if (entry.id == "barn_custom") barnExteriorEntry = entry;
                if (entry.id == "barn_custom_interior") barnInteriorEntry = entry;
            }

            for (int i = 0; i < manifest.items.Length; i++)
            {
                ManifestEntry entry = manifest.items[i];
                if (entry == null || entry.hiddenFromCatalog) continue;

                if (entry.id == "barn_custom" && barnExteriorEntry != null && barnInteriorEntry != null)
                {
                    GameObject barnPrefab = CreateCombinedBarnPrefab(barnExteriorEntry, barnInteriorEntry, urpLit);
                    if (barnPrefab != null) generatedPrefabs[entry.id] = barnPrefab;
                    continue;
                }

                GameObject prefab = CreateSingleModelPrefab(entry, urpLit);
                if (prefab != null) generatedPrefabs[entry.id] = prefab;
            }

            WirePrefabsIntoBuildMenuAsset(generatedPrefabs, entriesById);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BuildModelsPrefabExporter] Exported {generatedPrefabs.Count} shared prefabs into {PrefabsOutputDir}/");
        }

        private static GameObject CreateSingleModelPrefab(ManifestEntry entry, Shader litShader)
        {
            string objPath = $"Assets/Resources/{entry.modelResourcePath}.obj";
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[BuildModelsPrefabExporter] Model not found at {objPath}");
                return null;
            }

            Material[] mats = BuildOrUpdateMaterials(entry, litShader);

            GameObject root = UnityEngine.Object.Instantiate(modelAsset);
            root.name = entry.id;
            ApplyMaterialsToRenderers(root, mats);

            if (!entry.alignToSlope)
            {
                AddUnrotatedBoundingCollider(root);
            }

            if (entry.id == "merchant_shop")
            {
                AddTriggerAndStation(root, new Vector3(0f, 1.8f, 0.45f), new Vector3(6.2f, 3.6f, 5.6f), WorldStationKind.MerchantShop);
            }
            else if (entry.id == "watering_trough")
            {
                AddTriggerAndStation(root, new Vector3(0f, 0.7f, 0f), new Vector3(2.4f, 1.6f, 1.6f), WorldStationKind.WaterWell);
            }

            string prefabPath = $"{PrefabsOutputDir}/{entry.id}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static GameObject CreateCombinedBarnPrefab(ManifestEntry extEntry, ManifestEntry intEntry, Shader litShader)
        {
            GameObject extAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{extEntry.modelResourcePath}.obj");
            GameObject intAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{intEntry.modelResourcePath}.obj");
            if (extAsset == null || intAsset == null) return null;

            Material[] extMats = BuildOrUpdateMaterials(extEntry, litShader);
            Material[] intMats = BuildOrUpdateMaterials(intEntry, litShader);

            GameObject root = new GameObject("barn_custom");

            GameObject extObj = UnityEngine.Object.Instantiate(extAsset, root.transform, false);
            extObj.name = "Exterior";
            extObj.transform.localPosition = Vector3.zero;
            ApplyMaterialsToRenderers(extObj, extMats);
            extObj.SetActive(true);

            GameObject intObj = UnityEngine.Object.Instantiate(intAsset, root.transform, false);
            intObj.name = "Interior";
            intObj.transform.localPosition = new Vector3(0f, 0f, -0.10f);
            ApplyMaterialsToRenderers(intObj, intMats);
            intObj.SetActive(false);

            AddBoxCol(root, "FloorCol", new Vector3(0f, 0.14f, 0f), new Vector3(4.96f, 0.28f, 5.10f), false);
            AddBoxCol(root, "BackWallCol", new Vector3(0f, 2.4f, -2.48f), new Vector3(4.96f, 4.8f, 0.24f), false);
            AddBoxCol(root, "LeftWallCol", new Vector3(-2.36f, 2.4f, 0f), new Vector3(0.24f, 4.8f, 5.10f), false);
            AddBoxCol(root, "RightWallCol", new Vector3(2.36f, 2.4f, 0f), new Vector3(0.24f, 4.8f, 5.10f), false);

            BoxCollider frontBlocker = AddBoxCol(root, "FrontDoorCol", new Vector3(0f, 2.4f, 2.52f), new Vector3(4.96f, 4.8f, 0.24f), false);
            AddBoxCol(root, "BarnInteractTrigger", new Vector3(0f, 1.5f, 2.65f), new Vector3(4.6f, 3.0f, 3.4f), true);

            BarnInteractable barn = root.AddComponent<BarnInteractable>();
            barn.Initialize(extObj, intObj, frontBlocker);

            string prefabPath = $"{PrefabsOutputDir}/barn_custom.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static Material[] BuildOrUpdateMaterials(ManifestEntry entry, Shader litShader)
        {
            if (entry.materials == null || entry.materials.Length == 0) return Array.Empty<Material>();

            Material[] result = new Material[entry.materials.Length];
            for (int m = 0; m < entry.materials.Length; m++)
            {
                MaterialEntry ms = entry.materials[m];
                string matPath = $"{MaterialsOutputDir}/{entry.id}_{ms.matName}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(litShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }

                Color col = (ms.color != null && ms.color.Length >= 4)
                    ? new Color(ms.color[0], ms.color[1], ms.color[2], ms.color[3])
                    : Color.white;
                mat.color = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);

                if (!string.IsNullOrEmpty(ms.texResourcePath))
                {
                    Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/{ms.texResourcePath}.png");
                    if (tex != null)
                    {
                        mat.mainTexture = tex;
                        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    }
                }

                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", ms.metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", ms.smoothness);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                EditorUtility.SetDirty(mat);
                result[m] = mat;
            }
            return result;
        }

        private static void ApplyMaterialsToRenderers(GameObject root, Material[] builtMats)
        {
            if (builtMats == null || builtMats.Length == 0) return;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int rIdx = 0; rIdx < renderers.Length; rIdx++)
            {
                Renderer r = renderers[rIdx];
                Material[] cur = r.sharedMaterials;
                Material[] next = new Material[cur.Length];
                for (int s = 0; s < cur.Length; s++)
                {
                    Material matched = null;
                    string slotName = cur[s] != null ? cur[s].name : string.Empty;
                    for (int b = 0; b < builtMats.Length; b++)
                    {
                        if (builtMats[b] != null && slotName.StartsWith($"Mat_{b}"))
                        {
                            matched = builtMats[b];
                            break;
                        }
                    }
                    next[s] = matched != null ? matched : builtMats[Mathf.Min(s, builtMats.Length - 1)];
                }
                r.sharedMaterials = next;
            }
        }

        private static void AddUnrotatedBoundingCollider(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = root.transform.InverseTransformPoint(b.center);
            bc.size = b.size;
        }

        private static void AddTriggerAndStation(GameObject root, Vector3 center, Vector3 size, WorldStationKind kind)
        {
            BoxCollider trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = center;
            trigger.size = size;

            WorldStationInteractable st = root.GetComponent<WorldStationInteractable>() ?? root.AddComponent<WorldStationInteractable>();
            st.Configure(kind);
        }

        private static BoxCollider AddBoxCol(GameObject parent, string childName, Vector3 center, Vector3 size, bool isTrigger)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(parent.transform, false);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = isTrigger;
            return bc;
        }

        private static void WirePrefabsIntoBuildMenuAsset(
            Dictionary<string, GameObject> prefabs,
            Dictionary<string, ManifestEntry> entries)
        {
            GameObject bmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/BuildMenuUI.prefab");
            if (bmPrefab == null) return;

            BuildMenuUI bm = bmPrefab.GetComponent<BuildMenuUI>();
            if (bm == null) return;

            SerializedObject so = new SerializedObject(bm);
            SerializedProperty cat = so.FindProperty("_catalog");
            if (cat == null) return;

            foreach (KeyValuePair<string, GameObject> kv in prefabs)
            {
                string id = kv.Key;
                GameObject prefabAsset = kv.Value;
                if (!entries.TryGetValue(id, out ManifestEntry entry) || prefabAsset == null) continue;

                int foundIdx = -1;
                for (int i = 0; i < cat.arraySize; i++)
                {
                    SerializedProperty el = cat.GetArrayElementAtIndex(i);
                    string curId = el.FindPropertyRelative("Id").stringValue;
                    if (curId == id || (!string.IsNullOrEmpty(entry.replaceId) && curId == entry.replaceId))
                    {
                        foundIdx = i;
                        break;
                    }
                }

                if (foundIdx < 0)
                {
                    foundIdx = cat.arraySize;
                    cat.InsertArrayElementAtIndex(foundIdx);
                }

                SerializedProperty targetEl = cat.GetArrayElementAtIndex(foundIdx);
                targetEl.FindPropertyRelative("Id").stringValue = entry.id;
                targetEl.FindPropertyRelative("DisplayName").stringValue = entry.displayName;
                targetEl.FindPropertyRelative("Category").enumValueIndex = entry.category;
                targetEl.FindPropertyRelative("WoodCost").intValue = entry.woodCost;
                targetEl.FindPropertyRelative("StoneCost").intValue = entry.stoneCost;
                targetEl.FindPropertyRelative("WheatCost").intValue = entry.wheatCost;
                targetEl.FindPropertyRelative("GoldCost").intValue = entry.goldCost;
                targetEl.FindPropertyRelative("AlignToSlope").boolValue = entry.alignToSlope;
                if (entry.worldSize != null && entry.worldSize.Length >= 3)
                {
                    targetEl.FindPropertyRelative("WorldSize").vector3Value =
                        new Vector3(entry.worldSize[0], entry.worldSize[1], entry.worldSize[2]);
                }
                targetEl.FindPropertyRelative("StructurePrefab").objectReferenceValue = prefabAsset;

                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Resources/{entry.iconResourcePath}.png");
                if (icon != null)
                {
                    targetEl.FindPropertyRelative("Icon").objectReferenceValue = icon;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bmPrefab);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
#endif
