#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Environment;
using FarmASU.Farming;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Editor
{
    /// <summary>
    /// Builds all URP Lit materials, the shared prefab (Assets/Prefabs/Buildings/order_board.prefab),
    /// and the Resources config (Assets/Resources/Environment/OrderBoardAssetConfig.asset) from
    /// Assets/ortak asset/siparis_panosu/siparis_panosu.fbx.
    /// </summary>
    public static class OrderBoardPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/siparis_panosu";
        public const string FbxAssetPath = SharedFolder + "/siparis_panosu.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string PrefabFolder = "Assets/Prefabs/Buildings";
        public const string PrefabAssetPath = PrefabFolder + "/order_board.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/OrderBoardAssetConfig.asset";

        private const int PrefabVersion = 2;
        private const string VersionPrefKey = "FarmASU_OrderBoardPrefabVersion";

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
                if (needsVersionRebuild ||
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                    AssetDatabase.LoadAssetAtPath<OrderBoardAssetConfig>(ConfigAssetPath) == null)
                {
                    BuildAll(logAlways: true);
                    EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
                }
            };
        }

        [MenuItem("Valley of Legacy/Setup Order Board Prefab")]
        public static void BuildAllMenu()
        {
            BuildAll(logAlways: true);
        }

        // Entry point for Unity -batchmode -executeMethod FarmASU.Editor.OrderBoardPrefabSync.BuildAllNow
        public static void BuildAllNow()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            BuildAll(logAlways: true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildAll(bool logAlways)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath);
            if (fbxAsset == null)
            {
                if (logAlways)
                {
                    Debug.LogError($"[OrderBoardPrefabSync] FBX not found at: {FbxAssetPath}");
                }
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            // Build prefab hierarchy in a temporary scene root
            GameObject root = new GameObject("OrderBoard_3D");
            try
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Mathematically align Visual so:
                //   - (Roof - Pedestal Base) points strictly along local +Y (upright!)
                //   - (Front LED/Cork - Back Board) points strictly along local +Z (faces player!)
                Vector3? basePos = GetLandmarkCenter(root.transform, visual.transform, "Kaide_Sol", "Kaide_Sag");
                Vector3? roofPos = GetLandmarkCenter(root.transform, visual.transform, "Cati_Mahya_Kapagi", "LED_Govde");
                Vector3? frontPos = GetLandmarkCenter(root.transform, visual.transform, "LED_Isik_Cubugu", "Kagit_5_SagUst");
                Vector3? backPos = GetLandmarkCenter(root.transform, visual.transform, "Pano_Arka_Govde", "Pano_Mantar_Yuzey");

                if (basePos.HasValue && roofPos.HasValue && frontPos.HasValue && backPos.HasValue)
                {
                    Vector3 rawUp = (roofPos.Value - basePos.Value).normalized;
                    Vector3 rawFront = frontPos.Value - backPos.Value;
                    rawFront -= Vector3.Dot(rawFront, rawUp) * rawUp;
                    if (rawFront.sqrMagnitude < 1e-5f)
                    {
                        rawFront = Vector3.Cross(rawUp, Vector3.right);
                        if (rawFront.sqrMagnitude < 1e-5f) rawFront = Vector3.Cross(rawUp, Vector3.forward);
                    }
                    rawFront.Normalize();

                    Quaternion rawBasis = Quaternion.LookRotation(rawFront, rawUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }
                else
                {
                    // Fallback: standard Blender Z-up -> Unity Y-up standing upright
                    visual.transform.localRotation = Quaternion.Euler(-90f, 180f, 0f);
                }

                // Assign exact URP materials to every MeshRenderer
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

                // Seat the stone pedestals flush at local Y = 0 and center horizontally on X/Z
                if (hasBounds)
                {
                    Vector3 localMin = root.transform.InverseTransformPoint(combined.min);
                    Vector3 localCenterXZ = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-localCenterXZ.x, -localMin.y, -localCenterXZ.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                // Add subtle warm Unity Point Lights matching the Blender Lantern & LED Bar
                Transform lanternBulb = FindDeepChild(visual.transform, "Fener_Ampul");
                if (lanternBulb != null)
                {
                    Renderer bulbRend = lanternBulb.GetComponent<Renderer>();
                    GameObject lanternLightGo = new GameObject("LanternWarmLight");
                    lanternLightGo.transform.SetParent(root.transform, false);
                    lanternLightGo.transform.position = bulbRend != null ? bulbRend.bounds.center : lanternBulb.position;
                    Light l = lanternLightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.00f, 0.78f, 0.44f, 1f);
                    l.intensity = 1.6f;
                    l.range = 4.2f;
                    l.shadows = LightShadows.None;
                }

                Transform ledBar = FindDeepChild(visual.transform, "LED_Isik_Cubugu");
                if (ledBar != null)
                {
                    Renderer ledRend = ledBar.GetComponent<Renderer>();
                    Vector3 ledPos = ledRend != null ? ledRend.bounds.center : ledBar.position;
                    GameObject ledLightGo = new GameObject("BoardLedWarmLight");
                    ledLightGo.transform.SetParent(root.transform, false);
                    ledLightGo.transform.position = ledPos + new Vector3(0f, -0.06f, 0.06f);
                    Light l = ledLightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.00f, 0.74f, 0.36f, 1f);
                    l.intensity = 1.2f;
                    l.range = 2.8f;
                    l.shadows = LightShadows.None;
                }

                // Solid collider fitted to model bounds
                BoxCollider solid = root.AddComponent<BoxCollider>();
                if (hasBounds)
                {
                    Vector3 localCenter = root.transform.InverseTransformPoint(combined.center);
                    solid.center = localCenter;
                    solid.size = new Vector3(
                        Mathf.Max(1.6f, combined.size.x * 0.88f),
                        Mathf.Max(2.0f, combined.size.y),
                        Mathf.Max(0.45f, combined.size.z * 0.65f));
                }
                else
                {
                    solid.center = new Vector3(0f, 1.2f, 0f);
                    solid.size = new Vector3(2.4f, 2.4f, 0.7f);
                }

                // Generous front interaction trigger
                GameObject triggerGo = new GameObject("OrderBoardInteractTrigger");
                triggerGo.transform.SetParent(root.transform, false);
                BoxCollider trigger = triggerGo.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, 1.15f, 0.58f);
                trigger.size = new Vector3(2.9f, 2.35f, 1.95f);

                // World station interaction component
                WorldStationInteractable station = root.AddComponent<WorldStationInteractable>();
                station.Configure(WorldStationKind.OrderBoard);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[OrderBoardPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                // Sync Resources/Environment/OrderBoardAssetConfig.asset
                OrderBoardAssetConfig cfg = AssetDatabase.LoadAssetAtPath<OrderBoardAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<OrderBoardAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.OrderBoardPrefab = savedPrefab;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[OrderBoardPrefabSync] Built {PrefabAssetPath} (bounds={combined.size}, minY={combined.min.y:F3}) and wired {ConfigAssetPath}.");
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

            Texture2D texWarmOak = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_WarmOak.png");
            Texture2D texDarkWood = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_DarkWoodFrame.png");
            Texture2D texCork = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_CorkBoard.png");
            Texture2D texStone = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/Tex_StoneBase.png");

            // Exact Linear-to-Gamma color conversions from Blender Principled BSDF nodes
            map["Mat_WarmOak"] = SaveLitMat(urpLit, "Mat_WarmOak", Color.white, texWarmOak, 0.0f, 0.42f);
            map["Mat_DarkWoodFrame"] = SaveLitMat(urpLit, "Mat_DarkWoodFrame", Color.white, texDarkWood, 0.0f, 0.52f);
            map["Mat_CorkBoard"] = SaveLitMat(urpLit, "Mat_CorkBoard", Color.white, texCork, 0.0f, 0.12f);
            map["Mat_StoneBase"] = SaveLitMat(urpLit, "Mat_StoneBase", Color.white, texStone, 0.0f, 0.15f);

            map["Mat_BlackSteel"] = SaveLitMat(urpLit, "Mat_BlackSteel", LinearToGamma(0.04f, 0.04f, 0.045f), null, 0.88f, 0.65f);
            map["Mat_BrassPin"] = SaveLitMat(urpLit, "Mat_BrassPin", LinearToGamma(0.78f, 0.58f, 0.20f), null, 0.95f, 0.78f);
            map["Mat_RoofCharcoal"] = SaveLitMat(urpLit, "Mat_RoofCharcoal", LinearToGamma(0.09f, 0.095f, 0.105f), null, 0.82f, 0.60f);
            map["Mat_PaperCream"] = SaveLitMat(urpLit, "Mat_PaperCream", LinearToGamma(0.86f, 0.80f, 0.66f), null, 0.0f, 0.18f);
            map["Mat_PaperTan"] = SaveLitMat(urpLit, "Mat_PaperTan", LinearToGamma(0.64f, 0.48f, 0.27f), null, 0.0f, 0.18f);
            map["Mat_PaperInk"] = SaveLitMat(urpLit, "Mat_PaperInk", LinearToGamma(0.36f, 0.27f, 0.17f), null, 0.0f, 0.18f);

            map["Mat_LanternBulb"] = SaveEmissiveMat(urpLit, "Mat_LanternBulb", LinearToGamma(1.0f, 0.78f, 0.42f), 3.2f);
            map["Mat_WarmLED"] = SaveEmissiveMat(urpLit, "Mat_WarmLED", LinearToGamma(1.0f, 0.68f, 0.28f), 2.8f);
            map["Mat_LanternGlass"] = SaveGlassMat(urpLit, "Mat_LanternGlass", new Color(0.95f, 0.97f, 1.0f, 0.22f), 0.94f);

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

        private static Material SaveEmissiveMat(Shader shader, string name, Color baseCol, float emissionMultiplier)
        {
            Material mat = SaveLitMat(shader, name, baseCol, null, 0f, 0.8f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", baseCol * emissionMultiplier);
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveGlassMat(Shader shader, string name, Color glassCol, float smoothness)
        {
            Material mat = SaveLitMat(shader, name, glassCol, null, 0f, smoothness);
            // Configure URP Lit transparent surface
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

        private static Color LinearToGamma(float r, float g, float b)
        {
            return new Color(
                Mathf.LinearToGammaSpace(r),
                Mathf.LinearToGammaSpace(g),
                Mathf.LinearToGammaSpace(b),
                1f);
        }

        private static Vector3? GetLandmarkCenter(Transform root, Transform visual, string nameA, string nameB)
        {
            Transform ta = FindDeepChild(visual, nameA);
            Transform tb = FindDeepChild(visual, nameB);
            Vector3 sum = Vector3.zero;
            int count = 0;
            if (ta != null)
            {
                Renderer r = ta.GetComponent<Renderer>();
                sum += root.InverseTransformPoint(r != null ? r.bounds.center : ta.position);
                count++;
            }
            if (tb != null && tb != ta && (nameA == "Kaide_Sol" || count == 0))
            {
                Renderer r = tb.GetComponent<Renderer>();
                sum += root.InverseTransformPoint(r != null ? r.bounds.center : tb.position);
                count++;
            }
            return count > 0 ? sum / count : (Vector3?)null;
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

        private static void EnsureFolder(string assetPath)
        {
            if (Directory.Exists(assetPath)) return;
            Directory.CreateDirectory(assetPath);
            AssetDatabase.Refresh();
        }
    }

    /// <summary>
    /// Automatically builds/updates the Order Board prefab whenever siparis_panosu.fbx or its textures are imported.
    /// </summary>
    internal sealed class OrderBoardFbxPostprocessor : AssetPostprocessor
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
                if (path != null && path.StartsWith(OrderBoardPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            OrderBoardPrefabSync.BuildAll(logAlways: false);
                        }
                    };
                    break;
                }
            }
        }
    }
}
#endif
