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
    /// Builds URP Lit (+ crystal-clear transparent glass so the seated driver is visible from outside!)
    /// materials from tamirli_araba.fbx, creates Assets/Prefabs/Environment/tamirli_araba.prefab with
    /// 0 deg upright alignment, flush wheel grounding, axis-aligned wheel steer/spin pivots (FL/FR/RL/RR),
    /// DriverSeatAnchor behind the steering wheel, left/right exit anchors, dusk/night spot headlights,
    /// solid body collider, generous interaction trigger, and FarmTruckVehicleController, then wires it into
    /// Assets/Resources/Environment/RuinedCarAssetConfig.asset.
    /// </summary>
    public static class RepairedCarPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/tamirli_araba";
        public const string FbxAssetPath = SharedFolder + "/tamirli_araba.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string WoodAlbedoAssetPath = TexturesFolder + "/TamirliArabaWood_Albedo.png";
        public const string IconAssetPath = TexturesFolder + "/TamirliAraba_Icon.png";
        public const string PrefabFolder = "Assets/Prefabs/Environment";
        public const string PrefabAssetPath = PrefabFolder + "/tamirli_araba.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/RuinedCarAssetConfig.asset";

        private const int PrefabVersion = 3;
        private const string VersionPrefKey = "FarmASU_RepairedCarPrefabVersion";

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
            RuinedCarAssetConfig existingCfg = AssetDatabase.LoadAssetAtPath<RuinedCarAssetConfig>(ConfigAssetPath);
            bool needsRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
            if (needsRebuild ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                existingCfg == null ||
                existingCfg.RepairedCarPrefab == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath) == null) return;
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup Repaired Car (Tamirli Araba) Prefab")]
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
                if (logAlways) Debug.LogError($"[RepairedCarPrefabSync] FBX not found at: {FbxAssetPath}");
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAtlasImporter(WoodAlbedoAssetPath, 1024);
            ConfigureIconImporter(IconAssetPath, 512);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("tamirli_araba");
            try
            {
                GameObject bodyVisual = new GameObject("BodyVisual");
                bodyVisual.transform.SetParent(root.transform, false);

                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(bodyVisual.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Strictly snap orientation to cardinal axes (0 deg tilt!):
                // UP (+Y): Cab_Body_Shell minus Chassis_and_Suspension
                // FRONT (+Z): Front_Bumper_Restored minus Cargo_Bed_Restored_Wood
                Vector3? cabPos = GetLandmarkCenter(root.transform, visual.transform, "Cab_Body_Shell");
                Vector3? chassisPos = GetLandmarkCenter(root.transform, visual.transform, "Chassis_and_Suspension");
                Vector3? frontPos = GetLandmarkCenter(root.transform, visual.transform, "Front_Bumper_Restored");
                Vector3? cargoPos = GetLandmarkCenter(root.transform, visual.transform, "Cargo_Bed_Restored_Wood");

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

                // Assign URP Lit materials & compute combined bounds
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

                    // Glass windows should never cast opaque shadows over the driver inside!
                    if (mr.name == "Cab_Windshield_and_Windows")
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    if (!hasBounds) { combined = mr.bounds; hasBounds = true; }
                    else combined.Encapsulate(mr.bounds);
                }

                // Ground tires flush at Y = 0.00f and center X/Z
                if (hasBounds)
                {
                    Vector3 localCtr = root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-localCtr.x, -combined.min.y, -localCtr.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                }

                // Create axis-aligned wheel steer & spin pivots directly under root so wheels stay grounded
                // while BodyVisual subtly pitches/rolls on suspension!
                Transform steerFL = WrapWheelPivot(root.transform, visual.transform, "Wheel_FL", "WheelSteer_FL", "WheelSpin_FL", out Transform spinFL);
                Transform steerFR = WrapWheelPivot(root.transform, visual.transform, "Wheel_FR", "WheelSteer_FR", "WheelSpin_FR", out Transform spinFR);
                WrapWheelPivot(root.transform, visual.transform, "Wheel_RL", null, "WheelSpin_RL", out Transform spinRL);
                WrapWheelPivot(root.transform, visual.transform, "Wheel_RR", null, "WheelSpin_RR", out Transform spinRR);

                // Determine exact steering-wheel side from Wheel_FL local X (matches Blender STEERING_WHEEL_BLENDER_X = +0.323 on FL side!)
                float driverSideSign = (steerFL != null && Mathf.Abs(steerFL.localPosition.x) > 0.1f)
                    ? Mathf.Sign(steerFL.localPosition.x)
                    : -1f;

                // Measure cab glass height for accurate driver head visibility framing
                float glassMinY = 1.31f;
                float glassMaxY = 1.77f;
                float cabCenterZ = 0.04f;
                Transform glassTf = FindDeepChild(visual.transform, "Cab_Windshield_and_Windows");
                if (glassTf != null && glassTf.TryGetComponent<Renderer>(out Renderer glassRend))
                {
                    Vector3 gMin = root.transform.InverseTransformPoint(glassRend.bounds.min);
                    Vector3 gMax = root.transform.InverseTransformPoint(glassRend.bounds.max);
                    glassMinY = Mathf.Min(gMin.y, gMax.y);
                    glassMaxY = Mathf.Max(gMin.y, gMax.y);
                    cabCenterZ = 0.5f * (gMin.z + gMax.z);
                }

                // Exact SteeringWheelAnchor derived directly from tamirliaraba.blend Cab_Interior Island 4:
                // Blender center = (0.360, -0.160, 1.360), radius = 0.185m, tilt = 22.5 deg toward driver!
                GameObject wheelAnchorGo = new GameObject("SteeringWheelAnchor");
                wheelAnchorGo.transform.SetParent(bodyVisual.transform, false);
                wheelAnchorGo.transform.localPosition = new Vector3(driverSideSign * 0.360f, 1.369f, 0.180f);
                wheelAnchorGo.transform.localRotation = Quaternion.Euler(22.5f, 0f, 0f);

                // DriverSeatAnchor aligned dead-center behind SteeringWheelAnchor on the leather bench seat (Z = -0.18m, backrest at -0.22m)
                GameObject seatGo = new GameObject("DriverSeatAnchor");
                seatGo.transform.SetParent(bodyVisual.transform, false);
                seatGo.transform.localPosition = new Vector3(driverSideSign * 0.360f, 0.74f, -0.18f);
                seatGo.transform.localRotation = Quaternion.identity;

                // Left & Right safe exit anchors outside cab doors
                GameObject exitLeft = new GameObject("ExitPoint_Left");
                exitLeft.transform.SetParent(root.transform, false);
                exitLeft.transform.localPosition = new Vector3(driverSideSign * 1.65f, 0.05f, cabCenterZ);

                GameObject exitRight = new GameObject("ExitPoint_Right");
                exitRight.transform.SetParent(root.transform, false);
                exitRight.transform.localPosition = new Vector3(-driverSideSign * 1.65f, 0.05f, cabCenterZ);

                // Warm halogen headlights (automatically toggled on at dusk/night by FarmTruckVehicleController)
                Light hlLeft = CreateHeadlight(bodyVisual.transform, "Headlight_L", new Vector3(-0.74f, 0.92f, 2.26f));
                Light hlRight = CreateHeadlight(bodyVisual.transform, "Headlight_R", new Vector3(0.74f, 0.92f, 2.26f));

                Vector3 worldSize = hasBounds ? combined.size : new Vector3(2.14f, 1.98f, 4.76f);

                // Solid truck body collider (prevents walking through truck & handles building/tree collisions)
                BoxCollider bodyCol = root.AddComponent<BoxCollider>();
                bodyCol.center = new Vector3(0f, worldSize.y * 0.50f, 0f);
                bodyCol.size = new Vector3(Mathf.Max(1.92f, worldSize.x * 0.92f), Mathf.Max(1.68f, worldSize.y * 0.88f), Mathf.Max(4.50f, worldSize.z * 0.95f));
                bodyCol.isTrigger = false;

                // Generous interaction trigger around truck so [E] to enter works smoothly from both sides
                GameObject trigGo = new GameObject("TruckInteractTrigger");
                trigGo.transform.SetParent(root.transform, false);
                BoxCollider trigCol = trigGo.AddComponent<BoxCollider>();
                trigCol.isTrigger = true;
                trigCol.center = new Vector3(0f, worldSize.y * 0.55f, 0f);
                trigCol.size = new Vector3(worldSize.x + 1.8f, worldSize.y + 0.8f, worldSize.z + 1.6f);

                // Wire FarmTruckVehicleController with all references pre-linked!
                FarmTruckVehicleController ctrl = root.AddComponent<FarmTruckVehicleController>();
                ctrl.ConfigureRigReferences(
                    bodyVisual.transform,
                    seatGo.transform,
                    wheelAnchorGo.transform,
                    0.185f,
                    exitLeft.transform,
                    exitRight.transform,
                    steerFL,
                    steerFR,
                    new[] { spinFL, spinFR, spinRL, spinRR },
                    new[] { hlLeft, hlRight },
                    glassMinY,
                    glassMaxY);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[RepairedCarPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                RuinedCarAssetConfig cfg = AssetDatabase.LoadAssetAtPath<RuinedCarAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<RuinedCarAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.RepairedCarPrefab = savedPrefab;
                cfg.RepairedCarIcon = AssetDatabase.LoadAssetAtPath<Sprite>(IconAssetPath);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[RepairedCarPrefabSync] Built drivable {PrefabAssetPath} (bounds={worldSize}, driverSideX={driverSideSign}, glassY={glassMinY:F2}..{glassMaxY:F2}) and wired {ConfigAssetPath}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Transform WrapWheelPivot(
            Transform root,
            Transform visual,
            string wheelMeshName,
            string steerPivotName,
            string spinPivotName,
            out Transform spinPivotOut)
        {
            spinPivotOut = null;
            Transform wheelTf = FindDeepChild(visual, wheelMeshName);
            if (wheelTf == null) return null;

            Renderer r = wheelTf.GetComponent<Renderer>();
            Vector3 worldHub = r != null ? r.bounds.center : wheelTf.position;

            Transform parentForSpin = root;
            Transform steerPivot = null;
            if (!string.IsNullOrEmpty(steerPivotName))
            {
                GameObject steerGo = new GameObject(steerPivotName);
                steerGo.transform.SetParent(root, false);
                steerGo.transform.position = worldHub;
                steerGo.transform.rotation = root.rotation;
                steerPivot = steerGo.transform;
                parentForSpin = steerPivot;
            }

            GameObject spinGo = new GameObject(spinPivotName);
            spinGo.transform.SetParent(parentForSpin, false);
            spinGo.transform.position = worldHub;
            spinGo.transform.rotation = root.rotation;
            spinPivotOut = spinGo.transform;

            wheelTf.SetParent(spinPivotOut, worldPositionStays: true);
            return steerPivot;
        }

        private static Light CreateHeadlight(Transform parent, string name, Vector3 localPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(1.00f, 0.93f, 0.78f, 1f);
            l.intensity = 18f;
            l.range = 24f;
            l.spotAngle = 62f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        private static Dictionary<string, Material> BuildUrpMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

            Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodAlbedoAssetPath);

            // Glossy restored vintage red paint, chrome, cream rims, rubber, chassis, leather & varnished oak bed
            map["Mat_Restored_Vintage_Red"] = SaveLitMat(urpLit, "Mat_Restored_Vintage_Red", LinearToGamma(0.58f, 0.045f, 0.032f), null, 0.25f, 0.84f);
            map["Mat_Polished_Chrome"] = SaveLitMat(urpLit, "Mat_Polished_Chrome", LinearToGamma(0.92f, 0.93f, 0.95f), null, 1.00f, 0.94f);
            map["Mat_Vintage_Cream_Rim"] = SaveLitMat(urpLit, "Mat_Vintage_Cream_Rim", LinearToGamma(0.86f, 0.82f, 0.72f), null, 0.10f, 0.78f);
            map["Mat_Fresh_Rubber"] = SaveLitMat(urpLit, "Mat_Fresh_Rubber", LinearToGamma(0.022f, 0.022f, 0.024f), null, 0.00f, 0.32f);
            map["Mat_Clean_Chassis_Steel"] = SaveLitMat(urpLit, "Mat_Clean_Chassis_Steel", LinearToGamma(0.040f, 0.042f, 0.045f), null, 0.65f, 0.62f);
            map["Mat_Restored_Leather"] = SaveLitMat(urpLit, "Mat_Restored_Leather", LinearToGamma(0.28f, 0.14f, 0.075f), null, 0.00f, 0.55f);
            map["Mat_Varnished_Oak_Wood"] = SaveLitMat(urpLit, "Mat_Varnished_Oak_Wood", Color.white, woodTex, 0.00f, 0.66f);

            // Ultra-clear low-glare transparent cab glass so the seated driver & steering hands are 100% clearly visible from outside!
            map["Mat_Clean_Glass"] = SaveGlassMat(urpLit, "Mat_Clean_Glass", new Color(0.86f, 0.94f, 0.98f, 0.09f), 0.72f);
            map["Mat_Headlight_Glass"] = SaveGlassMat(urpLit, "Mat_Headlight_Glass", new Color(0.98f, 0.96f, 0.88f, 0.76f), 0.95f);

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
            mat.SetOverrideTag("RenderType", "Transparent");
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

    internal sealed class RepairedCarFbxPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets == null) return;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i];
                if (path != null && path.StartsWith(RepairedCarPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                            RepairedCarPrefabSync.BuildAll(logAlways: false);
                    };
                    break;
                }
            }
        }
    }
}
#endif
