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
    /// Builds URP Lit (+ Alpha-Clipped Cutout & GPU-Instanced) materials and 0 deg upright grounded prefabs
    /// for the 3 custom Blender trees:
    ///   - Akasya (Assets/Prefabs/Environment/tree_akasya.prefab)
    ///   - Meşe Ağacı (Assets/Prefabs/Environment/tree_mese.prefab)
    ///   - Ladin Ağacı (Assets/Prefabs/Environment/tree_ladin.prefab)
    /// and syncs them into Resources/Environment/ValleyTreeAssetConfig.asset so LivingWorldNatureSpawner
    /// randomly distributes all 3 trees abundantly across the entire valley and surrounding hills.
    /// </summary>
    public static class CustomTreesPrefabSync
    {
        public const string SharedRoot = "Assets/ortak asset/agaclar";
        public const string PrefabFolder = "Assets/Prefabs/Environment";

        public const string AkasyaFbxPath = SharedRoot + "/akasya/akasya.fbx";
        public const string AkasyaBarkPath = SharedRoot + "/akasya/Textures/AkasyaBark_Albedo.png";
        public const string AkasyaFrondPath = SharedRoot + "/akasya/Textures/AkasyaFrond_Alpha.png";
        public const string AkasyaMatFolder = SharedRoot + "/akasya/Materials";
        public const string AkasyaPrefabPath = PrefabFolder + "/tree_akasya.prefab";

        public const string MeseFbxPath = SharedRoot + "/mese/mese_agaci.fbx";
        public const string MeseBarkPath = SharedRoot + "/mese/Textures/MeseBark_Albedo.png";
        public const string MeseLeafPath = SharedRoot + "/mese/Textures/MeseLeaf_Alpha.png";
        public const string MeseMatFolder = SharedRoot + "/mese/Materials";
        public const string MesePrefabPath = PrefabFolder + "/tree_mese.prefab";

        public const string LadinFbxPath = SharedRoot + "/ladin/ladin_agaci.fbx";
        public const string LadinAtlasPath = SharedRoot + "/ladin/Textures/LadinAtlas_Albedo.png";
        public const string LadinMatFolder = SharedRoot + "/ladin/Materials";
        public const string LadinPrefabPath = PrefabFolder + "/tree_ladin.prefab";

        private const int PrefabVersion = 1;
        private const string VersionPrefKey = "FarmASU_CustomBlenderTreesVersion";

        public static readonly string[] CustomTreePrefabPaths =
        {
            AkasyaPrefabPath,
            MesePrefabPath,
            LadinPrefabPath
        };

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
                AssetDatabase.LoadAssetAtPath<GameObject>(AkasyaPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(MesePrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(LadinPrefabPath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(AkasyaFbxPath) == null &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(MeseFbxPath) == null &&
                    AssetDatabase.LoadAssetAtPath<GameObject>(LadinFbxPath) == null)
                {
                    return;
                }

                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup Custom Trees (Akasya, Mese, Ladin)")]
        public static void BuildAllMenu()
        {
            BuildAll(logAlways: true);
            EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
        }

        public static void BuildAll(bool logAlways)
        {
            EnsureFolder(PrefabFolder);

            int built = 0;
            if (BuildAkasya(logAlways)) built++;
            if (BuildMese(logAlways)) built++;
            if (BuildLadin(logAlways)) built++;

            if (built > 0)
            {
                AssetDatabase.SaveAssets();
                ValleyTreeAssetSync.SyncConfig(logIfUnchanged: true);
            }
        }

        private static bool BuildAkasya(bool logAlways)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(AkasyaFbxPath);
            if (fbx == null)
            {
                if (logAlways) Debug.LogWarning($"[CustomTreesPrefabSync] Missing FBX: {AkasyaFbxPath}");
                return false;
            }

            EnsureFolder(AkasyaMatFolder);
            ConfigureTextureImporter(AkasyaBarkPath, 1024, alphaCutout: false);
            ConfigureTextureImporter(AkasyaFrondPath, 512, alphaCutout: true);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Texture2D barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AkasyaBarkPath);
            Texture2D frondTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AkasyaFrondPath);

            var mats = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase)
            {
                ["Bark"] = SaveLitMat(urpLit, AkasyaMatFolder, "Akasya_Bark", Color.white, barkTex, 0.0f, 0.08f, doubleSided: false),
                ["Akasya_Frond"] = SaveCutoutMat(urpLit, AkasyaMatFolder, "Akasya_Frond", Color.white, frondTex, 0.42f, 0.32f)
            };

            return BuildUprightTreePrefab(
                fbx,
                "tree_akasya",
                AkasyaPrefabPath,
                trunkName: "Akasya_Govde",
                canopyName: "Akasya_Yapraklar",
                mats);
        }

        private static bool BuildMese(bool logAlways)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(MeseFbxPath);
            if (fbx == null)
            {
                if (logAlways) Debug.LogWarning($"[CustomTreesPrefabSync] Missing FBX: {MeseFbxPath}");
                return false;
            }

            EnsureFolder(MeseMatFolder);
            ConfigureTextureImporter(MeseBarkPath, 1024, alphaCutout: false);
            ConfigureTextureImporter(MeseLeafPath, 256, alphaCutout: true);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Texture2D barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MeseBarkPath);
            Texture2D leafTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MeseLeafPath);

            var mats = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase)
            {
                ["Govde"] = SaveLitMat(urpLit, MeseMatFolder, "Mese_Govde", Color.white, barkTex, 0.0f, 0.10f, doubleSided: false),
                ["Tac_Ic"] = SaveLitMat(urpLit, MeseMatFolder, "Mese_TacIc", LinearToGamma(0.006f, 0.040f, 0.004f), null, 0.0f, 0.10f, doubleSided: false),
                ["Yaprak_Acik"] = SaveCutoutMat(urpLit, MeseMatFolder, "Mese_YaprakAcik", LinearToGamma(0.263f, 0.477f, 0.022f), leafTex, 0.45f, 0.25f),
                ["Yaprak_Orta1"] = SaveCutoutMat(urpLit, MeseMatFolder, "Mese_YaprakOrta1", LinearToGamma(0.119f, 0.319f, 0.015f), leafTex, 0.45f, 0.25f),
                ["Yaprak_Orta2"] = SaveCutoutMat(urpLit, MeseMatFolder, "Mese_YaprakOrta2", LinearToGamma(0.040f, 0.171f, 0.010f), leafTex, 0.45f, 0.22f),
                ["Yaprak_Koyu"] = SaveCutoutMat(urpLit, MeseMatFolder, "Mese_YaprakKoyu", LinearToGamma(0.009f, 0.064f, 0.006f), leafTex, 0.45f, 0.20f)
            };

            return BuildUprightTreePrefab(
                fbx,
                "tree_mese",
                MesePrefabPath,
                trunkName: "Mese_Govde",
                canopyName: "Mese_Yapraklar",
                mats);
        }

        private static bool BuildLadin(bool logAlways)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(LadinFbxPath);
            if (fbx == null)
            {
                if (logAlways) Debug.LogWarning($"[CustomTreesPrefabSync] Missing FBX: {LadinFbxPath}");
                return false;
            }

            EnsureFolder(LadinMatFolder);
            ConfigureTextureImporter(LadinAtlasPath, 2048, alphaCutout: false);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(LadinAtlasPath);

            var mats = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase)
            {
                ["Govde_Kabuk"] = SaveLitMat(urpLit, LadinMatFolder, "Ladin_GovdeKabuk", Color.white, atlas, 0.0f, 0.10f, doubleSided: false),
                ["Dal_Kahve"] = SaveLitMat(urpLit, LadinMatFolder, "Ladin_DalKahve", Color.white, atlas, 0.0f, 0.15f, doubleSided: true),
                ["Yaprak_Koyu"] = SaveLitMat(urpLit, LadinMatFolder, "Ladin_YaprakKoyu", Color.white, atlas, 0.0f, 0.25f, doubleSided: true),
                ["Yaprak_Orta"] = SaveLitMat(urpLit, LadinMatFolder, "Ladin_YaprakOrta", Color.white, atlas, 0.0f, 0.30f, doubleSided: true),
                ["Yaprak_Acik"] = SaveLitMat(urpLit, LadinMatFolder, "Ladin_YaprakAcik", Color.white, atlas, 0.0f, 0.35f, doubleSided: true)
            };

            return BuildUprightTreePrefab(
                fbx,
                "tree_ladin",
                LadinPrefabPath,
                trunkName: "Ladin_Govde",
                canopyName: "Ladin_Yapraklar",
                mats);
        }

        private static bool BuildUprightTreePrefab(
            GameObject fbxAsset,
            string prefabName,
            string prefabAssetPath,
            string trunkName,
            string canopyName,
            Dictionary<string, Material> matMap)
        {
            GameObject root = new GameObject(prefabName);
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Strictly snap upright (+Y = canopy - trunk) to cardinal axis (0 deg tilt!)
                Vector3? trunkPos = GetLandmarkCenter(root.transform, visual.transform, trunkName);
                Vector3? canopyPos = GetLandmarkCenter(root.transform, visual.transform, canopyName);
                if (trunkPos.HasValue && canopyPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(canopyPos.Value - trunkPos.Value);
                    if (snappedUp != Vector3.up)
                    {
                        visual.transform.localRotation = Quaternion.FromToRotation(snappedUp, Vector3.up);
                    }
                }

                MeshRenderer[] renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                Bounds combined = new Bounds();
                bool hasBounds = false;
                Bounds trunkBounds = new Bounds();
                bool hasTrunkBounds = false;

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

                    if (mr.name == trunkName)
                    {
                        trunkBounds = mr.bounds;
                        hasTrunkBounds = true;
                    }
                }

                // Ground bottom flush at Y = 0 and center trunk base at X = 0, Z = 0
                if (hasBounds)
                {
                    Vector3 trunkCtr = hasTrunkBounds
                        ? root.transform.InverseTransformPoint(trunkBounds.center)
                        : root.transform.InverseTransformPoint(combined.center);
                    float minY = hasTrunkBounds ? Mathf.Min(trunkBounds.min.y, combined.min.y) : combined.min.y;
                    Vector3 shift = new Vector3(-trunkCtr.x, -minY, -trunkCtr.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabAssetPath);
                if (saved == null)
                {
                    Debug.LogError($"[CustomTreesPrefabSync] Failed to save prefab: {prefabAssetPath}");
                    return false;
                }

                Debug.Log($"[CustomTreesPrefabSync] Built {prefabAssetPath} (bounds={combined.size}).");
                return true;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Material SaveLitMat(Shader shader, string folder, string name, Color baseCol, Texture2D mainTex, float metallic, float smoothness, bool doubleSided)
        {
            string path = $"{folder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            else mat.color = baseCol;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = -1;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveCutoutMat(Shader shader, string folder, string name, Color baseCol, Texture2D alphaTex, float cutoff, float smoothness)
        {
            string path = $"{folder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            else mat.color = baseCol;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alphaTex);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", cutoff);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided foliage!
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureTextureImporter(string assetPath, int maxSize, bool alphaCutout)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (alphaCutout)
            {
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; changed = true; }
                if (!importer.mipMapsPreserveCoverage) { importer.mipMapsPreserveCoverage = true; changed = true; }
            }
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

    internal sealed class CustomTreesFbxPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets == null) return;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i];
                if (path != null && path.StartsWith(CustomTreesPrefabSync.SharedRoot, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                            CustomTreesPrefabSync.BuildAll(logAlways: false);
                    };
                    break;
                }
            }
        }
    }
}
#endif
