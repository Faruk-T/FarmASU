#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Environment;
using FarmASU.Farming.Animals;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Builds all URP Lit materials for BOTH the custom Blender Beehive ("Arı Kovanı") and 13-bone rigged Honeybee ("Arı"),
    /// sizes the bee proportionally (0.032x -> ~6.7 cm length, ~2.1 cm folded height) so bees fit cleanly through both the
    /// bottom entrance slot (2.6 cm tall) and the oval brood/super holes (~10-11 cm tall), builds:
    ///   - Assets/Prefabs/Animals/bee_custom.prefab (with BeeProceduralAnimator & BeeAgentAI)
    ///   - Assets/Prefabs/Animals/beehive_custom.prefab (with BeehiveColonyController & exact entrance anchors)
    /// and wires Assets/Resources/Environment/BeehiveAssetConfig.asset.
    /// </summary>
    public static class BeehivePrefabSync
    {
        public const string HiveSharedFolder = "Assets/ortak asset/ari_kovani";
        public const string HiveFbxPath = HiveSharedFolder + "/ari_kovani.fbx";
        public const string HiveTexturesFolder = HiveSharedFolder + "/Textures";
        public const string HiveMaterialsFolder = HiveSharedFolder + "/Materials";
        public const string HiveAlbedoPath = HiveTexturesFolder + "/Beehive_Albedo.png";
        public const string HiveNormalPath = HiveTexturesFolder + "/Beehive_Normal.png";
        public const string HiveIconPath = HiveTexturesFolder + "/Beehive_Icon.png";

        public const string BeeSharedFolder = "Assets/ortak asset/ari";
        public const string BeeFbxPath = BeeSharedFolder + "/ari.fbx";
        public const string BeeTexturesFolder = BeeSharedFolder + "/Textures";
        public const string BeeMaterialsFolder = BeeSharedFolder + "/Materials";
        public const string BeeAlbedoPath = BeeTexturesFolder + "/Bee_Albedo.png";
        public const string BeeNormalPath = BeeTexturesFolder + "/Bee_Normal.png";

        public const string PrefabFolder = "Assets/Prefabs/Animals";
        public const string HivePrefabPath = PrefabFolder + "/beehive_custom.prefab";
        public const string BeePrefabPath = PrefabFolder + "/bee_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/BeehiveAssetConfig.asset";

        private const int PrefabVersion = 1;
        private const string VersionPrefKey = "FarmASU_CustomBeehivePrefabVersion";

        // Waist-high Langstroth beehive (~0.77m wide x 0.82m deep x 1.12m tall)
        private const float HiveModelScale = 1.45f;
        // Proportioned cleanly to crawl through BOTH the 2.6 cm bottom slot and ~10 cm oval holes while clearly inspectable up close!
        private const float BeeModelScale = 0.032f;

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            EditorApplication.delayCall += TryAutoSyncIfNeeded;
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode || change == PlayModeStateChange.EnteredEditMode)
            {
                TryAutoSyncIfNeeded();
            }
        }

        private static void TryAutoSyncIfNeeded()
        {
            if (Application.isPlaying) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(HiveFbxPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(BeeFbxPath) == null)
            {
                return;
            }

            bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
            if (needsVersionRebuild ||
                AssetDatabase.LoadAssetAtPath<GameObject>(HivePrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(BeePrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<BeehiveAssetConfig>(ConfigAssetPath) == null)
            {
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup New Beehive & Bees Prefabs")]
        public static void BuildAllMenu()
        {
            BuildAll(logAlways: true);
            EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
        }

        public static void BuildAll(bool logAlways)
        {
            GameObject hiveFbx = AssetDatabase.LoadAssetAtPath<GameObject>(HiveFbxPath);
            GameObject beeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BeeFbxPath);
            if (hiveFbx == null || beeFbx == null)
            {
                if (logAlways) Debug.LogError($"[BeehivePrefabSync] Missing FBX: hive={hiveFbx != null}, bee={beeFbx != null}");
                return;
            }

            EnsureFolder(HiveMaterialsFolder);
            EnsureFolder(BeeMaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAlbedoImporter(HiveAlbedoPath, 2048);
            ConfigureNormalImporter(HiveNormalPath, 2048);
            ConfigureIconSpriteImporter(HiveIconPath, 512);
            ConfigureAlbedoImporter(BeeAlbedoPath, 2048);
            ConfigureNormalImporter(BeeNormalPath, 2048);

            GameObject savedBee = BuildBeePrefab(beeFbx);
            GameObject savedHive = BuildHivePrefab(hiveFbx, out Vector3 hiveWorldSize);

            if (savedBee == null || savedHive == null) return;

            BeehiveAssetConfig cfg = AssetDatabase.LoadAssetAtPath<BeehiveAssetConfig>(ConfigAssetPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<BeehiveAssetConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
            }
            cfg.BeehivePrefab = savedHive;
            cfg.BeePrefab = savedBee;
            cfg.BeehiveIcon = AssetDatabase.LoadAssetAtPath<Sprite>(HiveIconPath);
            cfg.WorldSize = hiveWorldSize;
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();

            Debug.Log($"[BeehivePrefabSync] Built {HivePrefabPath} (bounds={hiveWorldSize}) & {BeePrefabPath} (scale={BeeModelScale}) and wired {ConfigAssetPath}.");
        }

        private static GameObject BuildBeePrefab(GameObject beeFbx)
        {
            Dictionary<string, Material> matMap = BuildBeeMaterials();
            GameObject root = new GameObject("bee_custom");
            try
            {
                GameObject visual = Object.Instantiate(beeFbx);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * BeeModelScale;

                // Strictly align upright (+Y) and head-forward (+Z) using Bee landmarks
                AlignVisualByLandmarks(root.transform, visual.transform,
                    "Bee_Bottom", "Bee_Top", "Bee_Front", "Bee_Back");

                Bounds combined = AssignMaterialsAndMeasure(visual, matMap, out bool hasBounds);

                // Seat feet flush on Y = 0 so landing on the flight board / hole rim / flower petals touches cleanly!
                if (hasBounds)
                {
                    Vector3 centerLocal = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-centerLocal.x, -combined.min.y, -centerLocal.z);
                    visual.transform.localPosition += shift;
                }

                root.AddComponent<BeeProceduralAnimator>();
                root.AddComponent<BeeAgentAI>();

                return PrefabUtility.SaveAsPrefabAsset(root, BeePrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildHivePrefab(GameObject hiveFbx, out Vector3 worldSize)
        {
            worldSize = new Vector3(0.77f, 1.12f, 0.82f);
            Dictionary<string, Material> matMap = BuildHiveMaterials();
            GameObject root = new GameObject("beehive_custom");
            try
            {
                GameObject visual = Object.Instantiate(hiveFbx);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * HiveModelScale;

                // Strictly align upright (+Y) and flight-board-forward (+Z)
                AlignVisualByLandmarks(root.transform, visual.transform,
                    "Hive_Bottom", "Hive_Top", "Hive_Front", "Hive_Back");

                Bounds combined = AssignMaterialsAndMeasure(visual, matMap, out bool hasBounds);
                if (hasBounds)
                {
                    Vector3 centerLocal = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-centerLocal.x, -combined.min.y, -centerLocal.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                    worldSize = combined.size;
                }

                // Clean solid BoxCollider for player collision & placement clearance
                BoxCollider col = root.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, worldSize.y * 0.5f, 0f);
                col.size = new Vector3(worldSize.x * 0.96f, worldSize.y, worldSize.z * 0.96f);

                root.AddComponent<BeehiveColonyController>();

                return PrefabUtility.SaveAsPrefabAsset(root, HivePrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, Material> BuildHiveMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(HiveAlbedoPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(HiveNormalPath);

            map["M_Kovan_Cam_Ahsap_govde"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Kovan_Cam_Ahsap_govde", Color.white, albedo, normal, 0.75f, 0.0f, 0.24f, false, false);
            map["M_Kovan_Cam_Ahsap_ayak"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Kovan_Cam_Ahsap_ayak", Color.white, albedo, normal, 0.75f, 0.0f, 0.22f, false, false);
            map["M_Kovan_Galvaniz_Sac"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Kovan_Galvaniz_Sac", Color.white, albedo, normal, 0.55f, 0.82f, 0.52f, false, false);
            map["M_Kovan_Pasli_Civi"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Kovan_Pasli_Civi", LinearToGamma(0.04f, 0.028f, 0.02f), null, null, 1f, 0.78f, 0.42f, false, false);
            map["M_Kovan_Propolis_Balmumu"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Kovan_Propolis_Balmumu", Color.white, albedo, normal, 0.55f, 0.0f, 0.62f, false, false);
            map["M_Petek_Balmumu_Sir"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Petek_Balmumu_Sir", Color.white, albedo, normal, 0.60f, 0.0f, 0.48f, false, false);
            map["M_Petek_Bal_Kehribar"] = SaveLitMat(HiveMaterialsFolder, urpLit, "M_Petek_Bal_Kehribar", LinearToGamma(0.586f, 0.139f, 0.005f), null, null, 1f, 0.0f, 0.90f, false, false);

            return map;
        }

        private static Dictionary<string, Material> BuildBeeMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(BeeAlbedoPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(BeeNormalPath);

            map["M_Ari_Karin_Serit"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_AbdomenStripes", Color.white, albedo, normal, 0.55f, 0.0f, 0.72f, false, false);
            map["M_Ari_Kil_Altin"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_GoldenHair", Color.white, albedo, normal, 0.45f, 0.0f, 0.24f, doubleSided: true, transparent: false);
            map["M_Ari_Gogus_Kitin"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_ThoraxChitin", Color.white, albedo, normal, 0.50f, 0.0f, 0.58f, false, false);
            map["M_Ari_Kafa_Kitin"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_HeadChitin", Color.white, albedo, normal, 0.50f, 0.0f, 0.64f, false, false);
            map["M_Ari_Bacak_Kitin"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_LegsChitin", Color.white, albedo, normal, 0.50f, 0.0f, 0.74f, false, false);
            map["M_Ari_Goz_Bilesik"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_CompoundEyes", LinearToGamma(0.006f, 0.005f, 0.005f), null, normal, 0.40f, 0.0f, 0.84f, false, false);
            map["M_Ari_Kanat_Damar"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_WingVeins", LinearToGamma(0.066f, 0.022f, 0.005f), null, null, 1f, 0.0f, 0.72f, doubleSided: true, transparent: false);
            map["M_Ari_Kanat_Zar"] = SaveLitMat(BeeMaterialsFolder, urpLit, "Mat_Bee_WingMembrane", new Color(0.93f, 0.90f, 0.83f, 0.30f), null, null, 1f, 0.08f, 0.92f, doubleSided: true, transparent: true);

            return map;
        }

        private static void AlignVisualByLandmarks(Transform root, Transform visual, string botName, string topName, string frontName, string backName)
        {
            Vector3? botPos = GetLandmarkCenter(root, visual, botName);
            Vector3? topPos = GetLandmarkCenter(root, visual, topName);
            Vector3? frontPos = GetLandmarkCenter(root, visual, frontName);
            Vector3? backPos = GetLandmarkCenter(root, visual, backName);

            if (botPos.HasValue && topPos.HasValue && frontPos.HasValue && backPos.HasValue)
            {
                Vector3 snappedUp = SnapToCardinalAxis(topPos.Value - botPos.Value);
                Vector3 rawFront = frontPos.Value - backPos.Value;
                rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                {
                    snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                }
                Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                visual.localRotation = Quaternion.Inverse(rawBasis);
            }
        }

        private static Bounds AssignMaterialsAndMeasure(GameObject visual, Dictionary<string, Material> matMap, out bool hasBounds)
        {
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            Bounds combined = new Bounds();
            hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer mr = renderers[i];
                if (mr is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;

                Material[] srcMats = mr.sharedMaterials;
                Material[] dstMats = new Material[srcMats.Length];
                for (int m = 0; m < srcMats.Length; m++)
                {
                    string rawName = srcMats[m] != null ? srcMats[m].name : string.Empty;
                    Material mapped = ResolveMappedMaterial(rawName, matMap);
                    dstMats[m] = mapped != null ? mapped : srcMats[m];
                }
                mr.sharedMaterials = dstMats;

                if (!hasBounds)
                {
                    combined = mr.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(mr.bounds);
                }
            }
            return combined;
        }

        private static Material ResolveMappedMaterial(string rawName, Dictionary<string, Material> map)
        {
            if (string.IsNullOrEmpty(rawName)) return null;
            if (map.TryGetValue(rawName, out Material exact)) return exact;
            foreach (var kv in map)
            {
                if (rawName.StartsWith(kv.Key, System.StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        private static Material SaveLitMat(
            string folder,
            Shader shader,
            string name,
            Color baseCol,
            Texture2D mainTex,
            Texture2D normalTex,
            float bumpScale,
            float metallic,
            float smoothness,
            bool doubleSided,
            bool transparent)
        {
            string path = $"{folder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            else mat.color = baseCol;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalTex);
                if (normalTex != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                }
                else
                {
                    mat.DisableKeyword("_NORMALMAP");
                }
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = 3000;
            }
            else
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = -1;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureAlbedoImporter(string assetPath, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        private static void ConfigureNormalImporter(string assetPath, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        private static void ConfigureIconSpriteImporter(string assetPath, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        private static Vector3 SnapToCardinalAxis(Vector3 v)
        {
            float ax = Mathf.Abs(v.x);
            float ay = Mathf.Abs(v.y);
            float az = Mathf.Abs(v.z);
            if (ax >= ay && ax >= az) return v.x >= 0f ? Vector3.right : Vector3.left;
            if (ay >= ax && ay >= az) return v.y >= 0f ? Vector3.up : Vector3.down;
            return v.z >= 0f ? Vector3.forward : Vector3.back;
        }

        private static Vector3? GetLandmarkCenter(Transform rootSpace, Transform searchRoot, string nameExact)
        {
            Transform[] all = searchRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (!string.Equals(t.name, nameExact, System.StringComparison.OrdinalIgnoreCase)) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r != null) return rootSpace.InverseTransformPoint(r.bounds.center);
                return rootSpace.InverseTransformPoint(t.position);
            }
            return null;
        }

        private static Color LinearToGamma(float r, float g, float b)
        {
            return new Color(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), 1f);
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string parent = Path.GetDirectoryName(assetFolderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private sealed class BeehiveAssetPostprocessor : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                for (int i = 0; i < imported.Length; i++)
                {
                    if ((imported[i].StartsWith(HiveSharedFolder, System.StringComparison.OrdinalIgnoreCase) ||
                         imported[i].StartsWith(BeeSharedFolder, System.StringComparison.OrdinalIgnoreCase)) &&
                        (imported[i].EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) ||
                         imported[i].EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                    {
                        EditorApplication.delayCall += () =>
                        {
                            if (!Application.isPlaying)
                            {
                                BuildAll(logAlways: true);
                                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
                            }
                        };
                        return;
                    }
                }
            }
        }
    }
}
#endif
