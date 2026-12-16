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
    /// Builds all URP Lit materials from the Cycles-baked wool/face/hoof albedo & tangent-normal atlas
    /// for the custom Blender Sheep ("Koyun"), creates the shared prefab (Assets/Prefabs/Animals/sheep_custom.prefab)
    /// aligned strictly upright and facing +Z (head-forward for FarmAnimalWanderer) with hooves seated flush at Y = 0,
    /// and wires Assets/Resources/Environment/SheepAssetConfig.asset.
    /// </summary>
    public static class SheepPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/koyun";
        public const string FbxAssetPath = SharedFolder + "/koyun.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string AlbedoAssetPath = TexturesFolder + "/Sheep_Atlas_Albedo.png";
        public const string NormalAssetPath = TexturesFolder + "/Sheep_Atlas_Normal.png";
        public const string IconAssetPath = TexturesFolder + "/Sheep_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Animals";
        public const string PrefabAssetPath = PrefabFolder + "/sheep_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/SheepAssetConfig.asset";
        public const string SheepDefinitionPath = "Assets/Data/Farming/Animals/Animal_Sheep.asset";

        private const int PrefabVersion = 1;
        private const float SheepModelScale = 0.96f;
        private const string VersionPrefKey = "FarmASU_CustomSheepPrefabVersion";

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
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath) == null) return;

            bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
            if (needsVersionRebuild ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<SheepAssetConfig>(ConfigAssetPath) == null)
            {
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup New Sheep Prefab")]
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
                    Debug.LogError($"[SheepPrefabSync] FBX not found at: {FbxAssetPath}");
                }
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAlbedoImporter(AlbedoAssetPath, 2048);
            ConfigureNormalImporter(NormalAssetPath, 2048);
            ConfigureIconSpriteImporter(IconAssetPath, 512);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("sheep_custom");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * SheepModelScale;

                // Strictly align to cardinal axes (0 deg tilt):
                // UP (+Y): Ear minus Front Hoof; FORWARD (+Z): Nose minus Tail (sheep walks head-first!)
                Vector3? hoofPos = GetLandmarkCenter(root.transform, visual.transform, "Sheep_Hoof_FL")
                                   ?? GetLandmarkCenter(root.transform, visual.transform, "Leg_FL_Lower");
                Vector3? earPos = GetLandmarkCenter(root.transform, visual.transform, "Sheep_Ear_L")
                                  ?? GetLandmarkCenter(root.transform, visual.transform, "Ear_L");
                Vector3? frontPos = GetLandmarkCenter(root.transform, visual.transform, "Sheep_Nose")
                                    ?? GetLandmarkCenter(root.transform, visual.transform, "Head");
                Vector3? backPos = GetLandmarkCenter(root.transform, visual.transform, "Sheep_Tail")
                                   ?? GetLandmarkCenter(root.transform, visual.transform, "Tail_Upper");

                if (hoofPos.HasValue && earPos.HasValue && frontPos.HasValue && backPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(earPos.Value - hoofPos.Value);
                    Vector3 rawFront = frontPos.Value - backPos.Value;
                    rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                    Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                    if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                    {
                        snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                    }

                    Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }

                // Assign URP Lit materials & compute exact aligned bounds (handles SkinnedMeshRenderer & MeshRenderer)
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

                // Seat lowest hoof flush on Y = 0 and center sheep cleanly on X/Z
                if (hasBounds)
                {
                    Vector3 centerLocal = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-centerLocal.x, -combined.min.y, -centerLocal.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                // Body collider covers full nose-to-tail length & width
                BoxCollider bodyCol = root.AddComponent<BoxCollider>();
                if (hasBounds)
                {
                    bodyCol.center = new Vector3(0f, combined.size.y * 0.5f, 0f);
                    bodyCol.size = new Vector3(
                        Mathf.Max(0.48f, combined.size.x * 1.04f),
                        Mathf.Max(0.75f, combined.size.y * 0.96f),
                        Mathf.Max(1.15f, combined.size.z * 1.04f));
                }
                else
                {
                    bodyCol.center = new Vector3(0f, 0.52f, 0f);
                    bodyCol.size = new Vector3(0.58f, 1.04f, 1.38f);
                }

                // Attach realistic skeletal walking/grazing animator (tuned for sheep) & interactive Barn/Wool AI
                CowProceduralAnimator anim = root.AddComponent<CowProceduralAnimator>();
                anim.ConfigureForSheep();

                CowBarnAI barnAi = root.AddComponent<CowBarnAI>();
                barnAi.ConfigureAsSheep();

                BoxCollider interactTrig = root.AddComponent<BoxCollider>();
                interactTrig.isTrigger = true;
                interactTrig.center = new Vector3(0f, 0.65f, 0f);
                interactTrig.size = new Vector3(1.35f, 1.35f, 1.95f);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[SheepPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                SheepAssetConfig cfg = AssetDatabase.LoadAssetAtPath<SheepAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<SheepAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.SheepPrefab = savedPrefab;
                cfg.SheepIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                cfg.SheepDefinition = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(SheepDefinitionPath);
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(0.57f, 1.07f, 1.41f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[SheepPrefabSync] Built upright baked {PrefabAssetPath} (bounds={cfg.WorldSize}, rot={visual.transform.localEulerAngles}) and wired {ConfigAssetPath}.");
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

            Texture2D albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoAssetPath);
            Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalAssetPath);

            // Fluffy wool fleece (matte roughness ~0.93 -> smoothness ~0.08) + baked bump normal
            Material matWool = SaveLitMat(urpLit, "M_Koyun_Yun_Gercekci", Color.white, albedoTex, normalTex, 0.72f, 0.0f, 0.08f);
            map["M_Koyun_Yun_Gercekci"] = matWool;

            // Warm cream head & outer ear fur (roughness ~0.72 -> smoothness ~0.26)
            Material matHead = SaveLitMat(urpLit, "Mat_Koyun_Kafa_Gercekci", Color.white, albedoTex, normalTex, 0.45f, 0.0f, 0.26f);
            map["Mat_Koyun_Kafa_Gercekci"] = matHead;

            // Striated dark hooves (roughness ~0.36 -> smoothness ~0.58)
            Material matHoof = SaveLitMat(urpLit, "Mat_Koyun_Toynak_Detay", Color.white, albedoTex, normalTex, 0.55f, 0.0f, 0.58f);
            map["Mat_Koyun_Toynak_Detay"] = matHoof;

            // Glossy dark warm-brown sheep eyes (exact Blender linear color 0.2, 0.12, 0.05 -> gamma)
            Material matEye = SaveLitMat(urpLit, "Mat_Koyun_Goz_Gercekci", LinearToGamma(0.20f, 0.12f, 0.05f), null, null, 1f, 0.0f, 0.96f);
            map["Mat_Koyun_Goz_Gercekci"] = matEye;

            // Dark nostril & smile detail (exact Blender linear color 0.14, 0.10, 0.09 -> gamma)
            Material matDarkDetail = SaveLitMat(urpLit, "Mat_Koyun_KoyuDetay_Gercekci", LinearToGamma(0.14f, 0.10f, 0.09f), null, null, 1f, 0.0f, 0.54f);
            map["Mat_Koyun_KoyuDetay_Gercekci"] = matDarkDetail;

            // Warm rose-pink inner ear (exact Blender linear color 0.52, 0.34, 0.32 -> gamma)
            Material matInnerEar = SaveLitMat(urpLit, "Mat_Koyun_KulakIci_Gercekci", LinearToGamma(0.52f, 0.34f, 0.32f), null, null, 1f, 0.0f, 0.42f);
            map["Mat_Koyun_KulakIci_Gercekci"] = matInnerEar;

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

        private static Material SaveLitMat(
            Shader shader,
            string name,
            Color baseCol,
            Texture2D mainTex,
            Texture2D normalTex,
            float bumpScale,
            float metallic,
            float smoothness)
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

        private sealed class SheepAssetPostprocessor : AssetPostprocessor
        {
            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                for (int i = 0; i < imported.Length; i++)
                {
                    if (imported[i].StartsWith(SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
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
