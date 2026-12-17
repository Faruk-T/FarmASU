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
    /// Builds all URP Lit materials from the Cycles-baked Rooster ("Horoz") albedo & tangent-normal atlas
    /// (preserving every feather card double-sided with iridescent emerald sickle tail sheen, scaly legs, glossy amber eyes),
    /// creates Assets/Prefabs/Animals/rooster_custom.prefab aligned strictly upright and facing +Z (beak-forward)
    /// with ChickenProceduralAnimator & ChickenCoopAI, and wires Assets/Resources/Environment/RoosterAssetConfig.asset.
    /// </summary>
    public static class RoosterPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/horoz";
        public const string FbxAssetPath = SharedFolder + "/horoz.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string AlbedoAssetPath = TexturesFolder + "/Rooster_Albedo.png";
        public const string NormalAssetPath = TexturesFolder + "/Rooster_Normal.png";
        public const string IconAssetPath = TexturesFolder + "/Rooster_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Animals";
        public const string PrefabAssetPath = PrefabFolder + "/rooster_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/RoosterAssetConfig.asset";
        public const string ChickenDefinitionPath = "Assets/Data/Farming/Animals/Animal_Chicken.asset";

        private const int PrefabVersion = 1;
        private const string VersionPrefKey = "FarmASU_CustomRoosterPrefabVersion";
        private const float RoosterModelScale = 1.10f;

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
                AssetDatabase.LoadAssetAtPath<RoosterAssetConfig>(ConfigAssetPath) == null)
            {
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup New Rooster Prefab")]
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
                    Debug.LogError($"[RoosterPrefabSync] FBX not found at: {FbxAssetPath}");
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

            GameObject root = new GameObject("rooster_custom");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * RoosterModelScale;

                // Strictly align to cardinal axes (0 deg tilt):
                // UP (+Y): Comb minus Claws; FORWARD (+Z): Upper Beak minus Tail Tip (walks beak-first!)
                Vector3? clawsPos = GetLandmarkCenter(root.transform, visual.transform, "Rooster_Claws_L")
                                    ?? GetLandmarkCenter(root.transform, visual.transform, "Leg_L");
                Vector3? combPos = GetLandmarkCenter(root.transform, visual.transform, "Rooster_Comb")
                                   ?? GetLandmarkCenter(root.transform, visual.transform, "Head");
                Vector3? beakPos = GetLandmarkCenter(root.transform, visual.transform, "Rooster_Beak_Upper")
                                   ?? GetLandmarkCenter(root.transform, visual.transform, "Beak_Lower");
                Vector3? tailPos = GetLandmarkCenter(root.transform, visual.transform, "Rooster_Tail_Tip")
                                   ?? GetLandmarkCenter(root.transform, visual.transform, "Tail");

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

                // Assign URP Lit materials to SkinnedMeshRenderer & MeshRenderer and compute exact bounds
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

                // Seat claws flush on Y = 0 and center X/Z cleanly
                if (hasBounds)
                {
                    Vector3 centerLocal = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-centerLocal.x, -combined.min.y, -centerLocal.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                // Full-body BoxCollider so FarmAnimalWanderer keeps rooster strictly inside coops/fences
                BoxCollider bodyCol = root.AddComponent<BoxCollider>();
                if (hasBounds)
                {
                    bodyCol.center = new Vector3(0f, combined.size.y * 0.5f, 0f);
                    bodyCol.size = new Vector3(
                        Mathf.Max(0.32f, combined.size.x * 1.04f),
                        Mathf.Max(0.55f, combined.size.y * 0.96f),
                        Mathf.Max(0.58f, combined.size.z * 1.04f));
                }
                else
                {
                    bodyCol.center = new Vector3(0f, 0.34f, 0f);
                    bodyCol.size = new Vector3(0.36f, 0.67f, 0.76f);
                }

                // Attach realistic walking + wing flapping + ground pecking animator & coop roosting AI
                root.AddComponent<ChickenProceduralAnimator>();
                root.AddComponent<ChickenCoopAI>();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[RoosterPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                RoosterAssetConfig cfg = AssetDatabase.LoadAssetAtPath<RoosterAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<RoosterAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.RoosterPrefab = savedPrefab;
                cfg.RoosterIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                cfg.RoosterDefinition = AssetDatabase.LoadAssetAtPath<AnimalDefinition>(ChickenDefinitionPath);
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(0.36f, 0.67f, 0.76f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[RoosterPrefabSync] Built upright baked {PrefabAssetPath} (bounds={cfg.WorldSize}, rot={visual.transform.localEulerAngles}) and wired {ConfigAssetPath}.");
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

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoAssetPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalAssetPath);

            // Layered feather cards (Double-Sided _Cull = 0 so every feather looks lush from all angles!)
            Material matFeathers = SaveLitMat(urpLit, "Mat_Rooster_Feathers", Color.white, albedo, normal, 0.65f, 0.02f, 0.46f, doubleSided: true);
            map["Mat_Tuy_Boyun_Yele"] = matFeathers;
            map["Mat_Tuy_But"] = matFeathers;
            map["Mat_Tuy_Gogus_Karin"] = matFeathers;
            map["Mat_Tuy_Kanat_Bandi"] = matFeathers;
            map["Mat_Tuy_Kanat_Omuz"] = matFeathers;
            map["Mat_Tuy_Kanat_Ucus"] = matFeathers;
            map["Mat_Tuy_Kuyruk_Dibi_Hav"] = matFeathers;
            map["Mat_Tuy_Sirt_Eyer"] = matFeathers;

            // Iridescent emerald-teal sickle tail feathers (subtle metallic sheen + high smoothness)
            Material matTailIridescent = SaveLitMat(urpLit, "Mat_Rooster_Tail_Iridescent", Color.white, albedo, normal, 0.65f, 0.24f, 0.72f, doubleSided: true);
            map["Mat_Tuy_Kuyruk_Yanardoner"] = matTailIridescent;

            // Under-layer body plumage
            map["Mat_Govde_Alt_Tabaka"] = SaveLitMat(urpLit, "Mat_Rooster_UnderBody", Color.white, albedo, normal, 0.35f, 0.0f, 0.14f, doubleSided: false);

            // Red comb, wattles, eyelids & earlobes
            Material matComb = SaveLitMat(urpLit, "Mat_Rooster_Comb_Wattle", Color.white, albedo, normal, 0.55f, 0.0f, 0.62f, doubleSided: false);
            map["Mat_Ibik_Gerdan"] = matComb;
            map["Mat_Kulak_Lobu"] = matComb;

            // Beak, scaly legs, claws & spurs
            map["Mat_Gaga"] = SaveLitMat(urpLit, "Mat_Rooster_Beak", Color.white, albedo, normal, 0.45f, 0.0f, 0.68f, doubleSided: false);
            map["Mat_Bacak_Pul"] = SaveLitMat(urpLit, "Mat_Rooster_Leg_Scales", Color.white, albedo, normal, 0.65f, 0.0f, 0.50f, doubleSided: false);
            map["Mat_Tirnak_Mahmuz"] = SaveLitMat(urpLit, "Mat_Rooster_Claws_Spurs", Color.white, albedo, null, 1.0f, 0.0f, 0.64f, doubleSided: false);

            // Glossy amber-iris eye with dark pupil baked cleanly into Rooster_Albedo
            map["Mat_Goz"] = SaveLitMat(urpLit, "Mat_Rooster_Eye", Color.white, albedo, null, 1.0f, 0.0f, 0.95f, doubleSided: false);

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
            float smoothness,
            bool doubleSided)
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

        private sealed class RoosterAssetPostprocessor : AssetPostprocessor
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
