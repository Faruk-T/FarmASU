#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Environment;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Editor
{
    /// <summary>
    /// Builds URP Lit (+ transparent glass/cracks) materials from the Cycles-baked Harabe Araba atlas,
    /// creates Assets/Prefabs/Environment/harabe_araba.prefab with 0 deg upright alignment, flush wheel grounding,
    /// solid truck body collider, generous interaction trigger, and RuinedCarInteractable, and wires
    /// Assets/Resources/Environment/RuinedCarAssetConfig.asset (with HarabeAraba_Icon.png sprite).
    /// </summary>
    public static class RuinedCarPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/harabe_araba";
        public const string FbxAssetPath = SharedFolder + "/harabe_araba.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string AlbedoAssetPath = TexturesFolder + "/HarabeArabaAtlas_Albedo.png";
        public const string IconAssetPath = TexturesFolder + "/HarabeAraba_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Environment";
        public const string PrefabAssetPath = PrefabFolder + "/harabe_araba.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/RuinedCarAssetConfig.asset";

        private const int PrefabVersion = 1;
        private const string VersionPrefKey = "FarmASU_RuinedCarPrefabVersion";

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            EditorApplication.delayCall += EnsureSyncedIfNeeded;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredEditMode)
            {
                EnsureSyncedIfNeeded();
            }
        }

        private static void EnsureSyncedIfNeeded()
        {
            if (Application.isPlaying) return;
            bool needsRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
            if (needsRebuild ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<RuinedCarAssetConfig>(ConfigAssetPath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath) == null) return;
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup Ruined Car (Harabe Araba) Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll(logAlways: true);
            EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
        }

        public static void BuildAll(bool logAlways)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath);
            if (fbxAsset == null)
            {
                if (logAlways) Debug.LogError($"[RuinedCarPrefabSync] FBX not found at: {FbxAssetPath}");
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAtlasImporter(AlbedoAssetPath, 2048);
            ConfigureIconImporter(IconAssetPath, 512);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("harabe_araba");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Strictly snap orientation to cardinal axes (0 deg tilt!):
                // UP (+Y): Cab_Body_Shell minus Chassis_and_Suspension
                // FRONT (+Z): Front_Bumper_Bent minus Cargo_Bed_Weathered_Wood
                Vector3? cabPos = GetLandmarkCenter(root.transform, visual.transform, "Cab_Body_Shell");
                Vector3? chassisPos = GetLandmarkCenter(root.transform, visual.transform, "Chassis_and_Suspension");
                Vector3? frontPos = GetLandmarkCenter(root.transform, visual.transform, "Front_Bumper_Bent");
                Vector3? cargoPos = GetLandmarkCenter(root.transform, visual.transform, "Cargo_Bed_Weathered_Wood");

                if (cabPos.HasValue && chassisPos.HasValue && frontPos.HasValue && cargoPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(cabPos.Value - chassisPos.Value);
                    Vector3 rawFront = frontPos.Value - cargoPos.Value;
                    rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                    Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                    if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                    {
                        snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                    }

                    Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }

                // Assign URP Lit materials & gather combined bounds
                MeshRenderer[] renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                Bounds combined = new Bounds();
                bool hasBounds = false;

                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    Material[] srcMats = mr.sharedMaterials;
                    Material[] dstMats = new Material[srcMats.Length];
                    for (int m = 0; m < srcMats.Length; m++)
                    {
                        string rawName = srcMats[m] != null ? srcMats[m].name : string.Empty;
                        Material mapped = ResolveMappedMaterial(rawName, matMap);
                        dstMats[m] = mapped != null ? mapped : srcMats[m];
                    }
                    mr.sharedMaterials = dstMats;

                    if (!hasBounds) { combined = mr.bounds; hasBounds = true; }
                    else combined.Encapsulate(mr.bounds);
                }

                // Ground tires flush at Y = -0.02f and center on X/Z
                if (hasBounds)
                {
                    Vector3 localCtr = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-localCtr.x, -combined.min.y - 0.02f, -localCtr.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                Vector3 worldSize = hasBounds ? combined.size : new Vector3(2.12f, 1.98f, 4.78f);

                // Solid truck chassis/body collider so player cannot walk through the vehicle
                BoxCollider bodyCol = root.AddComponent<BoxCollider>();
                bodyCol.center = new Vector3(0f, worldSize.y * 0.48f, 0f);
                bodyCol.size = new Vector3(Mathf.Max(1.9f, worldSize.x * 0.94f), Mathf.Max(1.6f, worldSize.y * 0.92f), Mathf.Max(4.4f, worldSize.z * 0.96f));
                bodyCol.isTrigger = false;

                // Generous interaction trigger around the truck for smooth [E] detection from any side
                GameObject trigGo = new GameObject("CarInteractTrigger");
                trigGo.transform.SetParent(root.transform, false);
                BoxCollider trigCol = trigGo.AddComponent<BoxCollider>();
                trigCol.isTrigger = true;
                trigCol.center = new Vector3(0f, worldSize.y * 0.55f, 0f);
                trigCol.size = new Vector3(worldSize.x + 1.6f, worldSize.y + 0.8f, worldSize.z + 1.6f);

                // Attach RuinedCarInteractable on root
                root.AddComponent<RuinedCarInteractable>();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[RuinedCarPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                RuinedCarAssetConfig cfg = AssetDatabase.LoadAssetAtPath<RuinedCarAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<RuinedCarAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.CarPrefab = savedPrefab;
                cfg.CarIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                cfg.WorldSize = worldSize;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[RuinedCarPrefabSync] Built {PrefabAssetPath} (bounds={worldSize}) and wired {ConfigAssetPath}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Dictionary<string, Material> BuildUrpMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoAssetPath);

            // 5 Cycles-baked procedural materials preserving exact Blender metallic & smoothness
            map["Mat_Vintage_Red_Rust"] = SaveLitMat(urpLit, "Mat_Vintage_Red_Rust", Color.white, atlas, 0.15f, 0.36f);
            map["Mat_Heavy_Rust_Metal"] = SaveLitMat(urpLit, "Mat_Heavy_Rust_Metal", Color.white, atlas, 0.55f, 0.18f);
            map["Mat_Tarnished_Chrome"] = SaveLitMat(urpLit, "Mat_Tarnished_Chrome", Color.white, atlas, 0.88f, 0.58f);
            map["Mat_Weathered_Wood"] = SaveLitMat(urpLit, "Mat_Weathered_Wood", Color.white, atlas, 0.00f, 0.08f);
            map["Mat_Dark_Rubber"] = SaveLitMat(urpLit, "Mat_Dark_Rubber", Color.white, atlas, 0.00f, 0.18f);

            // Interior vinyl & transparent glass / windshield crack lines
            map["Mat_Interior_Vinyl"] = SaveLitMat(urpLit, "Mat_Interior_Vinyl", LinearToGamma(0.14f, 0.08f, 0.05f), null, 0.00f, 0.28f);
            map["Mat_Clear_Dusty_Glass"] = SaveGlassMat(urpLit, "Mat_Clear_Dusty_Glass", new Color(0.78f, 0.86f, 0.85f, 0.24f), 0.92f);
            map["Mat_Glass_Crack_Lines"] = SaveGlassMat(urpLit, "Mat_Glass_Crack_Lines", new Color(0.92f, 0.96f, 0.98f, 0.85f), 0.85f);

            return map;
        }

        private static Material SaveLitMat(Shader shader, string name, Color baseCol, Texture2D mainTex, float metallic, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            else mat.color = baseCol;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveGlassMat(Shader shader, string name, Color col, float smoothness)
        {
            Material mat = SaveLitMat(shader, name, col, null, 0f, smoothness);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureAtlasImporter(string assetPath, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (changed) importer.SaveAndReimport();
        }

        private static void ConfigureIconImporter(string assetPath, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (changed) importer.SaveAndReimport();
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

        private static Vector3 SnapToCardinalAxis(Vector3 v)
        {
            float ax = Mathf.Abs(v.x); float ay = Mathf.Abs(v.y); float az = Mathf.Abs(v.z);
            if (ay >= ax && ay >= az) return v.y >= 0f ? Vector3.up : Vector3.down;
            if (az >= ax && az >= ay) return v.z >= 0f ? Vector3.forward : Vector3.back;
            return v.x >= 0f ? Vector3.right : Vector3.left;
        }

        private static Vector3? GetLandmarkCenter(Transform root, Transform visual, string name)
        {
            Transform t = FindDeepChild(visual, name);
            if (t == null) return null;
            Renderer r = t.GetComponent<Renderer>();
            return root.InverseTransformPoint(r != null ? r.bounds.center : t.position);
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindDeepChild(c, name);
                if (found != null) return found;
            }
            return null;
        }

        private static Color LinearToGamma(float r, float g, float b)
        {
            return new Color(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), 1f);
        }

        private static void EnsureFolder(string assetPath)
        {
            if (Directory.Exists(assetPath)) return;
            Directory.CreateDirectory(assetPath);
            AssetDatabase.Refresh();
        }
    }

    internal sealed class RuinedCarFbxPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets == null) return;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i];
                if (path != null && path.StartsWith(RuinedCarPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                            RuinedCarPrefabSync.BuildAll(logAlways: false);
                    };
                    break;
                }
            }
        }
    }
}
#endif
