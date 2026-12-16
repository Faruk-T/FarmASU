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
    /// Builds all URP Lit materials from the Cycles-baked Chicken albedo atlas, creates the shared rigged prefab
    /// (Assets/Prefabs/Animals/chicken_custom.prefab) aligned upright facing +Z (beak-forward for FarmAnimalWanderer)
    /// with ChickenProceduralAnimator (walking, wing flapping, ground pecking), and wires
    /// Assets/Resources/Environment/ChickenAssetConfig.asset.
    /// </summary>
    public static class ChickenPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/tavuk";
        public const string FbxAssetPath = SharedFolder + "/tavuk.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string AlbedoAssetPath = TexturesFolder + "/Chicken_Albedo.png";
        public const string IconAssetPath = TexturesFolder + "/Chicken_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Animals";
        public const string PrefabAssetPath = PrefabFolder + "/chicken_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/ChickenAssetConfig.asset";
        public const string ChickenDefinitionPath = "Assets/Data/Farming/Animals/Animal_Chicken.asset";

        private const int PrefabVersion = 2;
        private const string VersionPrefKey = "FarmASU_NewChickenPrefabVersion";
        private const float ChickenModelScale = 1.12f;

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
                if (needsVersionRebuild ||
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                    AssetDatabase.LoadAssetAtPath<ChickenAssetConfig>(ConfigAssetPath) == null)
                {
                    BuildAll(logAlways: true);
                    EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
                }
            };
        }

        [MenuItem("Valley of Legacy/Setup New Chicken Prefab")]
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
                if (logAlways)
                {
                    Debug.LogError($"[ChickenPrefabSync] FBX not found at: {FbxAssetPath}");
                }
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAlbedoImporter(AlbedoAssetPath, 2048);
            ConfigureIconSpriteImporter(IconAssetPath, 512);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("chicken_custom");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * ChickenModelScale;

                // Strictly align to cardinal axes (0 deg tilt):
                // UP (+Y): Comb minus Claws; FORWARD (+Z): Upper Beak minus Tail Fan (walks beak-first!)
                Vector3? clawsPos = GetLandmarkCenter(root.transform, visual.transform, "Chicken_Claws_L");
                Vector3? combPos = GetLandmarkCenter(root.transform, visual.transform, "Chicken_Comb");
                Vector3? beakPos = GetLandmarkCenter(root.transform, visual.transform, "Chicken_Beak_Upper");
                Vector3? tailPos = GetLandmarkCenter(root.transform, visual.transform, "Feathers_Tail_Fan");

                if (clawsPos.HasValue && combPos.HasValue && beakPos.HasValue && tailPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(combPos.Value - clawsPos.Value);
                    Vector3 rawFront = beakPos.Value - tailPos.Value;
                    rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                    Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                    if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                    {
                        snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                    }

                    Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }

                // Assign URP Lit materials to both SkinnedMeshRenderer & MeshRenderer and compute exact bounds
                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                Bounds combined = new Bounds();
                bool hasBounds = false;

                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer mr = renderers[i];
                    if (mr is SkinnedMeshRenderer smr)
                    {
                        smr.updateWhenOffscreen = true;
                    }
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

                // Seat claws flush on Y = 0 and center X/Z
                if (hasBounds)
                {
                    Vector3 centerLocal = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-centerLocal.x, -combined.min.y, -centerLocal.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                // Full-body BoxCollider so FarmAnimalWanderer keeps chicken strictly inside coops/fences
                BoxCollider bodyCol = root.AddComponent<BoxCollider>();
                if (hasBounds)
                {
                    bodyCol.center = new Vector3(0f, combined.size.y * 0.5f, 0f);
                    bodyCol.size = new Vector3(
                        Mathf.Max(0.28f, combined.size.x * 1.04f),
                        Mathf.Max(0.45f, combined.size.y * 0.96f),
                        Mathf.Max(0.48f, combined.size.z * 1.04f));
                }
                else
                {
                    bodyCol.center = new Vector3(0f, 0.29f, 0f);
                    bodyCol.size = new Vector3(0.32f, 0.58f, 0.56f);
                }

                // Attach realistic walking + wing flapping + ground pecking animator & automatic coop pairing/roosting AI
                root.AddComponent<ChickenProceduralAnimator>();
                root.AddComponent<ChickenCoopAI>();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[ChickenPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                ChickenAssetConfig cfg = AssetDatabase.LoadAssetAtPath<ChickenAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<ChickenAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.ChickenPrefab = savedPrefab;
                cfg.ChickenIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                cfg.ChickenDefinition = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(ChickenDefinitionPath);
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(0.32f, 0.58f, 0.56f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[ChickenPrefabSync] Built upright baked {PrefabAssetPath} (bounds={cfg.WorldSize}, rot={visual.transform.localEulerAngles}) and wired {ConfigAssetPath}.");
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

            // Feathers (double-sided _Cull = 0 so thin individual feather cards look lush from every angle!)
            Material matFeather = SaveLitMat(urpLit, "Mat_Chicken_Feathers", Color.white, atlas, 0.0f, 0.34f, doubleSided: true);
            map["Mat_Feather_Base"] = matFeather;
            map["Mat_Feather_Back"] = matFeather;
            map["Mat_Feather_Breast"] = matFeather;
            map["Mat_Feather_Hackle"] = matFeather;
            map["Mat_Feather_Primary"] = matFeather;
            map["Mat_Feather_Tail"] = matFeather;

            // Comb, wattles, earlobes, beak, claws, scaly legs (all baked into Chicken_Albedo atlas)
            Material matComb = SaveLitMat(urpLit, "Mat_Comb_Wattle", Color.white, atlas, 0.0f, 0.58f, doubleSided: false);
            map["Mat_Comb_Wattle"] = matComb;
            map["Mat_Earlobe"] = matComb;

            Material matBeak = SaveLitMat(urpLit, "Mat_Beak_Claw", Color.white, atlas, 0.0f, 0.56f, doubleSided: false);
            map["Mat_Beak"] = matBeak;
            map["Mat_Claw"] = matBeak;

            map["Mat_Leg_Scales"] = SaveLitMat(urpLit, "Mat_Leg_Scales", Color.white, atlas, 0.0f, 0.48f, doubleSided: false);

            // Glossy dark eye & warm eyelid
            map["Mat_Eye"] = SaveLitMat(urpLit, "Mat_Eye", LinearToGamma(0.015f, 0.008f, 0.005f), null, 0.0f, 0.96f, doubleSided: false);
            map["Mat_Eyelid"] = SaveLitMat(urpLit, "Mat_Eyelid", LinearToGamma(0.36f, 0.11f, 0.09f), null, 0.0f, 0.52f, doubleSided: false);

            return map;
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

        private static Material SaveLitMat(Shader shader, string name, Color baseCol, Texture2D mainTex, float metallic, float smoothness, bool doubleSided)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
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
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (doubleSided && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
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
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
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
            return new Color(
                Mathf.LinearToGammaSpace(r),
                Mathf.LinearToGammaSpace(g),
                Mathf.LinearToGammaSpace(b),
                1f);
        }

        private static void EnsureFolder(string assetPath)
        {
            if (Directory.Exists(assetPath)) return;
            Directory.CreateDirectory(assetPath);
            AssetDatabase.Refresh();
        }
    }

    internal sealed class NewChickenFbxPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (importedAssets == null) return;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i];
                if (path != null && path.StartsWith(ChickenPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            ChickenPrefabSync.BuildAll(logAlways: false);
                        }
                    };
                    break;
                }
            }
        }
    }
}
#endif
