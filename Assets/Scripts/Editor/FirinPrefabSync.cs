#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Environment;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Builds all URP Lit materials from the Cycles-baked Fırın (Wood-Fired Stone Bakery Oven) albedo & fire atlases,
    /// creates the shared cohesive prefab (Assets/Prefabs/Buildings/firin_custom.prefab) with 0 deg upright alignment,
    /// flush stone grounding, solid oven/shelf/chimney colliders, warm glowing hearth Point Light, and wires
    /// Assets/Resources/Environment/FirinAssetConfig.asset (with Firin_Icon.png sprite).
    /// </summary>
    public static class FirinPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/firin";
        public const string FbxAssetPath = SharedFolder + "/firin.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string AlbedoAssetPath = TexturesFolder + "/FirinAtlas_Albedo.png";
        public const string FireAssetPath = TexturesFolder + "/FirinAtlas_Fire.png";
        public const string IconAssetPath = TexturesFolder + "/Firin_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Buildings";
        public const string PrefabAssetPath = PrefabFolder + "/firin_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/FirinAssetConfig.asset";

        private const int PrefabVersion = 2;
        private const string VersionPrefKey = "FarmASU_NewFirinPrefabVersion";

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
                AssetDatabase.LoadAssetAtPath<ProductionBuildingAssetConfig>(ConfigAssetPath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath) == null) return;
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup New Firin Prefab")]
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
                if (logAlways) Debug.LogError($"[FirinPrefabSync] FBX not found at: {FbxAssetPath}");
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAtlasImporter(AlbedoAssetPath, 2048);
            ConfigureAtlasImporter(FireAssetPath, 512);
            ConfigureIconImporter(IconAssetPath, 512);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("firin_custom");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Strictly snap orientation to cardinal axes (0 deg tilt!):
                // UP (+Y): Chimney Cap minus Stone Base; FRONT (+Z): Hearth Sill Stone minus Chimney Body
                Vector3? basePos = GetLandmarkCenter(root.transform, visual.transform, "Alt_Tas_Kaide_Bloklar");
                Vector3? capPos = GetLandmarkCenter(root.transform, visual.transform, "Baca_Sac_Sapka");
                Vector3? sillPos = GetLandmarkCenter(root.transform, visual.transform, "Kemer_Onu_Esik_Tasi");
                Vector3? chimneyPos = GetLandmarkCenter(root.transform, visual.transform, "Baca_Tugla_Govde");

                if (basePos.HasValue && capPos.HasValue && sillPos.HasValue && chimneyPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(capPos.Value - basePos.Value);
                    Vector3 rawFront = sillPos.Value - chimneyPos.Value;
                    rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                    Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                    if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                    {
                        snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                    }

                    Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }

                // Assign URP Lit materials & measure bounds
                MeshRenderer[] renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                Bounds combined = new Bounds();
                bool hasBounds = false;
                Bounds baseBounds = new Bounds();
                bool hasBaseBounds = false;
                float stoneMinY = float.MaxValue;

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

                    if (mr.name == "Alt_Tas_Kaide_Bloklar" || mr.name == "Yakacak_Odun_Istifleri")
                    {
                        stoneMinY = Mathf.Min(stoneMinY, mr.bounds.min.y);
                    }

                    if (mr.name == "Alt_Tas_Kaide_Bloklar" || mr.name == "Tas_Tezgah_Tablasi")
                    {
                        if (!hasBaseBounds) { baseBounds = mr.bounds; hasBaseBounds = true; }
                        else baseBounds.Encapsulate(mr.bounds);
                    }
                }

                // Seat stone base firmly flush on Y = -0.02f and center main oven body on X/Z
                if (hasBounds)
                {
                    float groundRefY = stoneMinY < float.MaxValue ? stoneMinY : combined.min.y;
                    Vector3 bodyCenter = hasBaseBounds
                        ? root.transform.InverseTransformPoint(baseBounds.center)
                        : root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-bodyCenter.x, -groundRefY - 0.02f, -bodyCenter.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                    if (hasBaseBounds) baseBounds.center += shift;
                }

                // Warm glowing oven fire Point Light right inside the brick hearth arch
                Transform flameTf = FindDeepChild(visual.transform, "Ic_Alev_Dilleri");
                Vector3 firePos = flameTf != null
                    ? root.transform.InverseTransformPoint(flameTf.GetComponent<Renderer>() != null ? flameTf.GetComponent<Renderer>().bounds.center : flameTf.position)
                    : new Vector3(0f, 1.15f, 0.45f);
                GameObject fireLightGo = new GameObject("BakeryFireLight");
                fireLightGo.transform.SetParent(root.transform, false);
                fireLightGo.transform.localPosition = firePos + new Vector3(0f, 0.05f, 0.25f);
                Light fl = fireLightGo.AddComponent<Light>();
                fl.type = LightType.Point;
                fl.color = new Color(1.00f, 0.56f, 0.16f, 1f);
                fl.intensity = 2.8f;
                fl.range = 6.5f;
                fl.shadows = LightShadows.None;

                // Solid cohesive colliders (no walking through stone oven, wooden bread shelf, or brick chimney!)
                AddBoxCol(root, "OvenBodyCol", new Vector3(0f, 0.98f, 0.04f), new Vector3(2.60f, 1.96f, 2.02f), isTrigger: false);
                AddBoundBoxColliderFromMesh(root, visual.transform, "Sol_Ahsap_Raf_Bos", "SideShelfCol", minHeight: 0.45f, padXZ: 0.03f);
                AddBoundBoxColliderFromMesh(root, visual.transform, "Baca_Tugla_Govde", "ChimneyCol", minHeight: 0.90f, padXZ: 0.02f);

                // Generous front [E] interaction trigger for opening the Fırın production UI
                AddBoxCol(root, "BakeryInteractTrigger", new Vector3(0f, 1.15f, 0.55f), new Vector3(3.40f, 2.30f, 2.80f), isTrigger: true);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[FirinPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                ProductionBuildingAssetConfig cfg = AssetDatabase.LoadAssetAtPath<ProductionBuildingAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<ProductionBuildingAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.BuildingPrefab = savedPrefab;
                cfg.BuildingIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(3.42f, 2.69f, 2.26f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[FirinPrefabSync] Built solid baked {PrefabAssetPath} (bounds={cfg.WorldSize}) and wired {ConfigAssetPath}.");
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
            Texture2D fireAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(FireAssetPath);

            // Stone, brick, aged wood, dark hearth stone, firewood bark & cut ends
            map["Mat_RusticStone"] = SaveLitMat(urpLit, "Mat_RusticStone", Color.white, atlas, 0.0f, 0.14f);
            map["Mat_TerracottaBrick"] = SaveLitMat(urpLit, "Mat_TerracottaBrick", Color.white, atlas, 0.0f, 0.18f);
            map["Mat_AgedWood"] = SaveLitMat(urpLit, "Mat_AgedWood", Color.white, atlas, 0.0f, 0.24f);
            map["Mat_DarkHearthStone"] = SaveLitMat(urpLit, "Mat_DarkHearthStone", Color.white, atlas, 0.0f, 0.16f);
            map["Mat_FirewoodBark"] = SaveLitMat(urpLit, "Mat_FirewoodBark", Color.white, atlas, 0.0f, 0.14f);
            map["Mat_FirewoodCut"] = SaveLitMat(urpLit, "Mat_FirewoodCut", Color.white, atlas, 0.0f, 0.18f);

            // Dark metallic chimney cap
            map["Mat_ChimneyMetal"] = SaveLitMat(urpLit, "Mat_ChimneyMetal", LinearToGamma(0.28f, 0.22f, 0.18f), null, 0.85f, 0.56f);

            // Glowing HDR oven flames & ember bed
            map["Mat_FireFlame"] = SaveEmissiveTexMat(urpLit, "Mat_FireFlame", fireAtlas, new Color(1.0f, 0.62f, 0.18f, 1f), 3.8f);
            map["Mat_EmberGlow"] = SaveEmissiveTexMat(urpLit, "Mat_EmberGlow", fireAtlas, new Color(1.0f, 0.34f, 0.06f, 1f), 2.8f);

            return map;
        }

        private static void AddBoundBoxColliderFromMesh(GameObject root, Transform visual, string meshName, string colName, float minHeight, float padXZ)
        {
            Transform tf = FindDeepChild(visual, meshName);
            if (tf == null) return;
            Renderer r = tf.GetComponent<Renderer>();
            if (r == null) return;
            Vector3 mn = root.transform.InverseTransformPoint(r.bounds.min);
            Vector3 mx = root.transform.InverseTransformPoint(r.bounds.max);
            Vector3 lo = Vector3.Min(mn, mx);
            Vector3 hi = Vector3.Max(mn, mx);
            Vector3 sz = hi - lo;
            sz.x = Mathf.Max(0.20f, sz.x + padXZ * 2f);
            sz.y = Mathf.Max(minHeight, sz.y);
            sz.z = Mathf.Max(0.20f, sz.z + padXZ * 2f);
            Vector3 center = new Vector3(0.5f * (lo.x + hi.x), 0.5f * (lo.y + hi.y), 0.5f * (lo.z + hi.z));
            AddBoxCol(root, colName, center, sz, isTrigger: false);
        }

        private static BoxCollider AddBoxCol(GameObject parent, string name, Vector3 center, Vector3 size, bool isTrigger)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = isTrigger;
            return bc;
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

        private static Material SaveEmissiveTexMat(Shader shader, string name, Texture2D tex, Color fallbackTint, float emissionStrength)
        {
            Material mat = SaveLitMat(shader, name, tex != null ? Color.white : fallbackTint, tex, 0f, 0.35f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            if (mat.HasProperty("_EmissionColor"))
            {
                Color ec = (tex != null ? Color.white : fallbackTint) * emissionStrength;
                mat.SetColor("_EmissionColor", ec);
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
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

    internal sealed class NewFirinFbxPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets == null) return;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i];
                if (path != null && path.StartsWith(FirinPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                            FirinPrefabSync.BuildAll(logAlways: false);
                    };
                    break;
                }
            }
        }
    }
}
#endif
