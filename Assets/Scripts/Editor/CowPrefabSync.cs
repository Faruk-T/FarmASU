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
    /// Builds all URP Lit materials from the Cycles-baked Holstein albedo texture for the custom Cow ("İnek"),
    /// creates the shared prefab (Assets/Prefabs/Animals/cow_custom.prefab) aligned strictly upright and facing +Z
    /// (head-forward for FarmAnimalWanderer) with hooves seated flush at Y = 0, and wires
    /// Assets/Resources/Environment/CowAssetConfig.asset.
    /// </summary>
    public static class CowPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/inek";
        public const string FbxAssetPath = SharedFolder + "/inek.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string AlbedoAssetPath = TexturesFolder + "/Cow_Holstein_Albedo.png";
        public const string IconAssetPath = TexturesFolder + "/Cow_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Animals";
        public const string PrefabAssetPath = PrefabFolder + "/cow_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/CowAssetConfig.asset";
        public const string CowDefinitionPath = "Assets/Data/Farming/Animals/Animal_Cow.asset";

        private const int PrefabVersion = 5;
        private const float CowModelScale = 0.78f;
        private const string VersionPrefKey = "FarmASU_NewCowPrefabVersion";

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
                if (needsVersionRebuild ||
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                    AssetDatabase.LoadAssetAtPath<CowAssetConfig>(ConfigAssetPath) == null)
                {
                    BuildAll(logAlways: true);
                    EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
                }
            };
        }

        [MenuItem("Valley of Legacy/Setup New Cow Prefab")]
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
                    Debug.LogError($"[CowPrefabSync] FBX not found at: {FbxAssetPath}");
                }
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAlbedoImporter(AlbedoAssetPath, 2048);
            ConfigureIconSpriteImporter(IconAssetPath, 512);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("cow_custom");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * CowModelScale;

                // Strictly align to cardinal axes (0 deg tilt):
                // UP (+Y): Ear minus Front Hoof; FORWARD (+Z): Muzzle minus Udder (cow walks head-first!)
                Vector3? hoofPos = GetLandmarkCenter(root.transform, visual.transform, "Cow_Hoof_Leg_Front_Left")
                                   ?? GetLandmarkCenter(root.transform, visual.transform, "Leg_FL_Hoof_0");
                Vector3? earPos = GetLandmarkCenter(root.transform, visual.transform, "Cow_Ear_Left")
                                  ?? GetLandmarkCenter(root.transform, visual.transform, "Cow_Ear_L");
                Vector3? frontPos = GetLandmarkCenter(root.transform, visual.transform, "Cow_Muzzle_Pad")
                                    ?? GetLandmarkCenter(root.transform, visual.transform, "Cow_Nostril_L");
                Vector3? udderPos = GetLandmarkCenter(root.transform, visual.transform, "Cow_Udder");

                if (hoofPos.HasValue && earPos.HasValue && frontPos.HasValue && udderPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(earPos.Value - hoofPos.Value);
                    Vector3 rawFront = frontPos.Value - udderPos.Value;
                    rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                    Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                    if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                    {
                        snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                    }

                    Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }

                // Assign URP Lit materials & compute exact aligned bounds (handles BOTH SkinnedMeshRenderer & MeshRenderer!)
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

                // Seat lowest hoof flush on Y = 0 and center cow cleanly on X/Z
                if (hasBounds)
                {
                    Vector3 centerLocal = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-centerLocal.x, -combined.min.y, -centerLocal.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                // Body collider covers full nose-to-tail length & width so ComputePenetration keeps the entire cow inside walls/stalls
                BoxCollider bodyCol = root.AddComponent<BoxCollider>();
                if (hasBounds)
                {
                    bodyCol.center = new Vector3(0f, combined.size.y * 0.5f, 0f);
                    bodyCol.size = new Vector3(
                        Mathf.Max(0.56f, combined.size.x * 1.04f),
                        Mathf.Max(0.90f, combined.size.y * 0.96f),
                        Mathf.Max(1.65f, combined.size.z * 1.04f));
                }
                else
                {
                    bodyCol.center = new Vector3(0f, 0.58f, 0f);
                    bodyCol.size = new Vector3(0.64f, 1.15f, 2.05f);
                }

                // Attach realistic skeletal walking/grazing animator & interactive CowBarnAI ("Ahıra Gönder" + Milk/Feed menu)
                root.AddComponent<CowProceduralAnimator>();
                root.AddComponent<CowBarnAI>();

                BoxCollider interactTrig = root.AddComponent<BoxCollider>();
                interactTrig.isTrigger = true;
                interactTrig.center = new Vector3(0f, 0.80f, 0f);
                interactTrig.size = new Vector3(1.65f, 1.65f, 2.55f);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[CowPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                CowAssetConfig cfg = AssetDatabase.LoadAssetAtPath<CowAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<CowAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.CowPrefab = savedPrefab;
                cfg.CowIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                cfg.CowDefinition = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(CowDefinitionPath);
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(0.82f, 1.52f, 2.65f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[CowPrefabSync] Built upright baked {PrefabAssetPath} (bounds={cfg.WorldSize}, rot={visual.transform.localEulerAngles}) and wired {ConfigAssetPath}.");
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

            Texture2D holsteinTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoAssetPath);

            // güncelinek.blend Cycles-baked Holstein coat + layered keratin hooves
            Material matCoat = SaveLitMat(urpLit, "Mat_Holstein_Coat", Color.white, holsteinTex, 0.0f, 0.28f);
            map["Mat_Holstein_Coat.001"] = matCoat;
            map["Mat_Holstein_Coat"] = matCoat;
            map["Mat_Holstein_V11"] = matCoat;

            map["Mat_Cow_Hoof"] = SaveLitMat(urpLit, "Mat_Cow_Hoof", Color.white, holsteinTex, 0.0f, 0.55f);
            map["Mat_Cow_Muzzle"] = SaveLitMat(urpLit, "Mat_Cow_Muzzle", LinearToGamma(0.58f, 0.35f, 0.34f), null, 0.0f, 0.70f);
            map["Mat_Cow_Udder"] = SaveLitMat(urpLit, "Mat_Cow_Udder", LinearToGamma(0.78f, 0.57f, 0.53f), null, 0.0f, 0.48f);
            map["Mat_Cow_Eye"] = SaveLitMat(urpLit, "Mat_Cow_Eye", LinearToGamma(0.022f, 0.012f, 0.008f), null, 0.0f, 0.98f);
            map["Mat_Cow_Cream_Hair"] = SaveLitMat(urpLit, "Mat_Cow_Cream_Hair", LinearToGamma(0.82f, 0.79f, 0.74f), null, 0.0f, 0.28f);

            // Legacy fallbacks
            map["Mat_Black_Fur"] = SaveLitMat(urpLit, "Mat_Black_Fur", LinearToGamma(0.015f, 0.015f, 0.018f), null, 0.0f, 0.22f);
            map["Mat_Eye_DarkBrown"] = map["Mat_Cow_Eye"];
            map["Mat_Hoof_Keratin"] = map["Mat_Cow_Hoof"];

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

        private static Material SaveLitMat(Shader shader, string name, Color baseCol, Texture2D mainTex, float metallic, float smoothness)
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

    internal sealed class NewCowFbxPostprocessor : AssetPostprocessor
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
                if (path != null && path.StartsWith(CowPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            CowPrefabSync.BuildAll(logAlways: false);
                        }
                    };
                    break;
                }
            }
        }
    }
}
#endif
