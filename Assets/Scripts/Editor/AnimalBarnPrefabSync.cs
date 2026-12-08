#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Editor
{
    /// <summary>
    /// Builds all URP Lit materials from the Cycles-baked Blender albedo atlases for the custom Animal Barn
    /// ("Hayvan Ahırı"), creates the shared prefab (Assets/Prefabs/Buildings/animal_barn_custom.prefab) with
    /// exact cardinal-axis upright alignment (0 deg tilt, flush stone grounding), hinged front & back double doors
    /// (HingedDoorInteractable), warm lantern lights, and walkable colliders, and wires
    /// Assets/Resources/Environment/AnimalBarnAssetConfig.asset.
    /// </summary>
    public static class AnimalBarnPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/hayvan_ahiri";
        public const string FbxAssetPath = SharedFolder + "/hayvan_ahiri.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string PrefabFolder = "Assets/Prefabs/Buildings";
        public const string PrefabAssetPath = PrefabFolder + "/animal_barn_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/AnimalBarnAssetConfig.asset";

        private const int PrefabVersion = 3;
        private const string VersionPrefKey = "FarmASU_NewAnimalBarnPrefabVersion";

        private static readonly string[] LanternMeshNames =
        {
            "Dis_On_Sol_Fener",
            "Dis_On_Sag_Fener",
            "Dis_Arka_Sag_Fener",
            "Ic_Sol_On_Fener",
            "Ic_Sag_On_Fener",
            "Ic_Sol_Arka_Fener",
            "Ic_Sag_Arka_Fener"
        };

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
                if (needsVersionRebuild ||
                    AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                    AssetDatabase.LoadAssetAtPath<AnimalBarnAssetConfig>(ConfigAssetPath) == null)
                {
                    BuildAll(logAlways: true);
                    EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
                }
            };
        }

        [MenuItem("FarmASU/Setup New Animal Barn Prefab")]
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
                    Debug.LogError($"[AnimalBarnPrefabSync] FBX not found at: {FbxAssetPath}");
                }
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAtlasImporter(TexturesFolder + "/AnimalBarnAtlas_Wood.png", 2048);
            ConfigureAtlasImporter(TexturesFolder + "/AnimalBarnAtlas_Shell.png", 1024);
            ConfigureAtlasImporter(TexturesFolder + "/AnimalBarnAtlas_Props.png", 1024);
            ConfigureAtlasImporter(TexturesFolder + "/AnimalBarnAtlas_Hay.png", 1024);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("animal_barn_custom");
            try
            {
                // Use Object.Instantiate (not PrefabUtility.InstantiatePrefab) so door leaves can be reparented to hinges cleanly
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Strictly snap orientation to pure cardinal axes (0.000 deg pitch/roll tilt!)
                // UP (+Y): Cupola minus Stone foundation; FRONT (+Z): Entrance ramp minus Back door rail
                Vector3? stonePos = GetLandmarkCenter(root.transform, visual.transform, "Kesme_Tas_Temel");
                Vector3? cupolaPos = GetLandmarkCenter(root.transform, visual.transform, "Merkezi_Havalandirma_Kupolasi");
                Vector3? rampPos = GetLandmarkCenter(root.transform, visual.transform, "On_Giris_Rampasi");
                Vector3? backRailPos = GetLandmarkCenter(root.transform, visual.transform, "Arka_Kapi_Rayi");

                if (stonePos.HasValue && cupolaPos.HasValue && rampPos.HasValue && backRailPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(cupolaPos.Value - stonePos.Value);
                    Vector3 rawFront = rampPos.Value - backRailPos.Value;
                    rawFront -= Vector3.Dot(rawFront, snappedUp) * snappedUp;
                    Vector3 snappedFront = SnapToCardinalAxis(rawFront);
                    if (Mathf.Abs(Vector3.Dot(snappedFront, snappedUp)) > 0.5f)
                    {
                        snappedFront = snappedUp != Vector3.forward && snappedUp != Vector3.back ? Vector3.forward : Vector3.right;
                    }

                    Quaternion rawBasis = Quaternion.LookRotation(snappedFront, snappedUp);
                    visual.transform.localRotation = Quaternion.Inverse(rawBasis);
                }

                // Assign all Cycles-baked URP Lit materials & gather exact bounds
                MeshRenderer[] renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                Bounds combined = new Bounds();
                bool hasBounds = false;
                Bounds mainBodyBounds = new Bounds();
                bool hasBodyBounds = false;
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

                    if (!hasBounds)
                    {
                        combined = mr.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        combined.Encapsulate(mr.bounds);
                    }

                    if (mr.name == "Kesme_Tas_Temel")
                    {
                        stoneMinY = Mathf.Min(stoneMinY, mr.bounds.min.y);
                    }

                    if (mr.name == "Dis_Duvar_Kalaslari")
                    {
                        if (!hasBodyBounds)
                        {
                            mainBodyBounds = mr.bounds;
                            hasBodyBounds = true;
                        }
                        else
                        {
                            mainBodyBounds.Encapsulate(mr.bounds);
                        }
                    }
                }

                // Seat stone foundation firmly flush on Y = 0 (tiny -0.02m ground embed) and center main barn body on X/Z
                if (hasBounds)
                {
                    float groundRefY = stoneMinY < float.MaxValue ? stoneMinY : combined.min.y;
                    Vector3 bodyCenter = hasBodyBounds
                        ? root.transform.InverseTransformPoint(mainBodyBounds.center)
                        : root.transform.InverseTransformPoint(combined.center);
                    Vector3 shift = new Vector3(-bodyCenter.x, -groundRefY - 0.02f, -bodyCenter.z);
                    visual.transform.localPosition += shift;
                    combined.center += shift;
                    if (hasBodyBounds) mainBodyBounds.center += shift;
                }

                // Warm lantern point lights right at the 7 lantern meshes
                for (int i = 0; i < LanternMeshNames.Length; i++)
                {
                    Transform lanternTf = FindDeepChild(visual.transform, LanternMeshNames[i]);
                    if (lanternTf == null) continue;
                    Renderer lanternRend = lanternTf.GetComponent<Renderer>();
                    GameObject lightGo = new GameObject(LanternMeshNames[i] + "_Light");
                    lightGo.transform.SetParent(root.transform, false);
                    lightGo.transform.position = lanternRend != null ? lanternRend.bounds.center : lanternTf.position;
                    Light l = lightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.00f, 0.72f, 0.34f, 1f);
                    l.intensity = LanternMeshNames[i].StartsWith("Ic_") ? 1.8f : 1.5f;
                    l.range = 6.5f;
                    l.shadows = LightShadows.None;
                }

                // Walkable interior wooden floor, perimeter walls with clear front & back doorways, and entrance ramp
                AddBoxCol(root, "FloorCol", new Vector3(0f, 0.28f, 0f), new Vector3(6.20f, 0.56f, 9.06f), isTrigger: false);
                AddBoxCol(root, "LeftWallCol", new Vector3(-3.20f, 2.75f, 0f), new Vector3(0.26f, 5.50f, 8.90f), isTrigger: false);
                AddBoxCol(root, "RightWallCol", new Vector3(3.20f, 2.75f, 0f), new Vector3(0.26f, 5.50f, 8.90f), isTrigger: false);
                AddBoxCol(root, "FrontWallLeftCol", new Vector3(-2.28f, 2.75f, 4.43f), new Vector3(1.96f, 5.50f, 0.26f), isTrigger: false);
                AddBoxCol(root, "FrontWallRightCol", new Vector3(2.28f, 2.75f, 4.43f), new Vector3(1.96f, 5.50f, 0.26f), isTrigger: false);
                AddBoxCol(root, "BackWallLeftCol", new Vector3(-2.28f, 2.75f, -4.43f), new Vector3(1.96f, 5.50f, 0.26f), isTrigger: false);
                AddBoxCol(root, "BackWallRightCol", new Vector3(2.28f, 2.75f, -4.43f), new Vector3(1.96f, 5.50f, 0.26f), isTrigger: false);

                // Built-in sloped entrance ramp (front +Z) & smooth back exit ramp (-Z)
                AddSlopedRampCollider(root, "EntranceRampCol", width: 2.60f, yTop: 0.56f, zTop: 4.43f, zBottom: 6.18f);
                AddSlopedRampCollider(root, "BackExitRampCol", width: 2.55f, yTop: 0.56f, zTop: -4.43f, zBottom: -5.35f);

                // Outdoor paddock wooden fence colliders derived directly from aligned mesh bounds
                Transform padoTf = FindDeepChild(visual.transform, "Dis_Pado_Ahsap_Citi");
                if (padoTf != null)
                {
                    Renderer padoRend = padoTf.GetComponent<Renderer>();
                    if (padoRend != null)
                    {
                        Vector3 pMin = root.transform.InverseTransformPoint(padoRend.bounds.min);
                        Vector3 pMax = root.transform.InverseTransformPoint(padoRend.bounds.max);
                        float minX = Mathf.Min(pMin.x, pMax.x);
                        float maxX = Mathf.Max(pMin.x, pMax.x);
                        float minZ = Mathf.Min(pMin.z, pMax.z);
                        float maxZ = Mathf.Max(pMin.z, pMax.z);
                        float outerX = Mathf.Abs(maxX) > Mathf.Abs(minX) ? maxX - 0.10f : minX + 0.10f;
                        float cx = 0.5f * (minX + maxX);
                        float cz = 0.5f * (minZ + maxZ);
                        float wX = Mathf.Max(0.4f, maxX - minX);
                        float wZ = Mathf.Max(0.4f, maxZ - minZ);
                        AddBoxCol(root, "PaddockOuterFenceCol", new Vector3(outerX, 0.58f, cz), new Vector3(0.22f, 1.16f, wZ), isTrigger: false);
                        AddBoxCol(root, "PaddockFrontFenceCol", new Vector3(cx, 0.58f, maxZ - 0.10f), new Vector3(wX, 1.16f, 0.22f), isTrigger: false);
                        AddBoxCol(root, "PaddockBackFenceCol", new Vector3(cx, 0.58f, minZ + 0.10f), new Vector3(wX, 1.16f, 0.22f), isTrigger: false);
                    }
                }

                // Wire smooth HingedDoorInteractable on Front Double Doors (root) -> swings outward 86 deg cleanly inside ramp rails
                var frontLeaves = new List<HingedDoorInteractable.DoorLeaf>();
                TryBuildClosedDoorLeafHinge(root.transform, visual.transform, "On_Sol_Surme_Kapi", "Hinge_FrontDoorLeft", 86f, frontLeaves);
                TryBuildClosedDoorLeafHinge(root.transform, visual.transform, "On_Sag_Surme_Kapi", "Hinge_FrontDoorRight", 86f, frontLeaves);

                if (frontLeaves.Count > 0)
                {
                    BoxCollider frontBlocker = AddBoxCol(root, "FrontDoorBlocker", new Vector3(0f, 1.85f, 4.48f), new Vector3(2.58f, 2.60f, 0.28f), isTrigger: false);
                    AddBoxCol(root, "FrontDoorInteractTrigger", new Vector3(0f, 1.70f, 4.90f), new Vector3(2.85f, 2.75f, 1.95f), isTrigger: true);
                    HingedDoorInteractable frontDoorCtrl = root.AddComponent<HingedDoorInteractable>();
                    frontDoorCtrl.Configure("Ahır Kapısını Aç", "Ahır Kapısını Kapat", frontLeaves.ToArray(), new Collider[] { frontBlocker }, startOpen: false);
                }

                // Wire smooth HingedDoorInteractable on Back Double Doors (dedicated child) -> swings outward 115 deg
                var backLeaves = new List<HingedDoorInteractable.DoorLeaf>();
                TryBuildClosedDoorLeafHinge(root.transform, visual.transform, "Arka_Sol_Surme_Kapi", "Hinge_BackDoorLeft", 115f, backLeaves);
                TryBuildClosedDoorLeafHinge(root.transform, visual.transform, "Arka_Sag_Surme_Kapi", "Hinge_BackDoorRight", 115f, backLeaves);

                if (backLeaves.Count > 0)
                {
                    GameObject backDoorZone = new GameObject("BackDoorInteract");
                    backDoorZone.transform.SetParent(root.transform, false);
                    backDoorZone.transform.localPosition = new Vector3(0f, 1.70f, -4.85f);
                    BoxCollider backTrigger = backDoorZone.AddComponent<BoxCollider>();
                    backTrigger.isTrigger = true;
                    backTrigger.size = new Vector3(2.85f, 2.75f, 1.95f);

                    BoxCollider backBlocker = AddBoxCol(root, "BackDoorBlocker", new Vector3(0f, 1.85f, -4.48f), new Vector3(2.58f, 2.60f, 0.28f), isTrigger: false);
                    HingedDoorInteractable backDoorCtrl = backDoorZone.AddComponent<HingedDoorInteractable>();
                    backDoorCtrl.Configure("Arka Ahır Kapısını Aç", "Arka Ahır Kapısını Kapat", backLeaves.ToArray(), new Collider[] { backBlocker }, startOpen: false);
                }

                // Wire all 6 interior animal stall gates (Sol_Bolme_Kapi_1..3 & Sag_Bolme_Kapi_1..3) + stall divider walls
                int stallGateCount = 0;
                string[] sides = { "Sol", "Sag" };
                for (int s = 0; s < sides.Length; s++)
                {
                    for (int idx = 1; idx <= 3; idx++)
                    {
                        string stallName = $"{sides[s]}_Hayvan_Bolmesi_{idx}";
                        string gateName = $"{sides[s]}_Bolme_Kapi_{idx}";
                        if (TryBuildInteriorStallGateAndWalls(root, visual.transform, stallName, gateName, $"{sides[s]}_{idx}"))
                        {
                            stallGateCount++;
                        }
                    }
                }

                // Attach AnimalBarnController so outdoor cows can find this barn and check open stall gates
                root.AddComponent<AnimalBarnController>();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[AnimalBarnPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                AnimalBarnAssetConfig cfg = AssetDatabase.LoadAssetAtPath<AnimalBarnAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<AnimalBarnAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.AnimalBarnPrefab = savedPrefab;
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(10.35f, 7.05f, 10.95f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[AnimalBarnPrefabSync] Built upright baked {PrefabAssetPath} (bounds={cfg.WorldSize}, rot={visual.transform.localEulerAngles}, frontDoors={frontLeaves.Count}, backDoors={backLeaves.Count}, stallGates={stallGateCount}) and wired {ConfigAssetPath}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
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

        private static void ConfigureAtlasImporter(string assetPath, int maxSize)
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
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static Dictionary<string, Material> BuildUrpMaterials()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var map = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

            Texture2D atlasWood = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/AnimalBarnAtlas_Wood.png");
            Texture2D atlasShell = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/AnimalBarnAtlas_Shell.png");
            Texture2D atlasProps = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/AnimalBarnAtlas_Props.png");
            Texture2D atlasHay = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/AnimalBarnAtlas_Hay.png");

            // Wood structure (2048x2048 Cycles-baked warm planks, timber frame, loft, floor, stalls, fence)
            Material matPlank = SaveLitMat(urpLit, "M_plank", Color.white, atlasWood, 0.0f, 0.30f);
            map["M_plank_v"] = matPlank;
            map["M_plank_h"] = matPlank;
            map["M_plank_y"] = matPlank;

            Material matTimber = SaveLitMat(urpLit, "M_timber", Color.white, atlasWood, 0.0f, 0.34f);
            map["M_timber_x"] = matTimber;
            map["M_timber_y"] = matTimber;
            map["M_timber_z"] = matTimber;

            map["M_floor"] = SaveLitMat(urpLit, "M_floor", Color.white, atlasWood, 0.0f, 0.22f);

            // Shell: Standing-seam copper roof, cut-stone foundation, dark forged iron hardware
            map["M_copper"] = SaveLitMat(urpLit, "M_copper", Color.white, atlasShell, 0.68f, 0.54f);
            map["M_stone"] = SaveLitMat(urpLit, "M_stone", Color.white, atlasShell, 0.0f, 0.12f);
            map["M_iron"] = SaveLitMat(urpLit, "M_iron", Color.white, atlasShell, 0.88f, 0.58f);

            // Props: Oak barrels/buckets & hemp hoist rope
            map["M_barrel"] = SaveLitMat(urpLit, "M_barrel", Color.white, atlasProps, 0.0f, 0.32f);
            map["M_rope"] = SaveLitMat(urpLit, "M_rope", Color.white, atlasProps, 0.0f, 0.08f);

            // Hay bales, loose straw piles & bale twine
            Material matHay = SaveLitMat(urpLit, "M_hay", Color.white, atlasHay, 0.0f, 0.08f);
            map["M_hay"] = matHay;
            map["M_hay_core"] = matHay;
            map["M_twine"] = matHay;

            // Emissive warm lantern core, transparent window glass & paddock trough water
            map["M_lantern_glow"] = SaveEmissiveMat(urpLit, "M_lantern_glow", LinearToGamma(1.0f, 0.488f, 0.072f), 3.6f);
            map["M_glass"] = SaveTransparentMat(urpLit, "M_glass", new Color(0.80f, 0.92f, 0.91f, 0.26f), 0.96f);
            map["M_water"] = SaveTransparentMat(urpLit, "M_water", new Color(0.10f, 0.36f, 0.46f, 0.72f), 0.94f);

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
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveEmissiveMat(Shader shader, string name, Color baseCol, float emissionMultiplier)
        {
            Material mat = SaveLitMat(shader, name, baseCol, null, 0f, 0.6f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", baseCol * emissionMultiplier);
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveTransparentMat(Shader shader, string name, Color col, float smoothness)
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

        /// <summary>
        /// Reparents a door leaf that is exported in its CLOSED pose (with its origin right on its outer hinge edge)
        /// into a clean hinge pivot whose OpenEuler swings OUTWARD away from the barn by openAngleDegrees.
        /// </summary>
        private static void TryBuildClosedDoorLeafHinge(
            Transform root,
            Transform visual,
            string leafName,
            string hingeName,
            float openAngleDegrees,
            List<HingedDoorInteractable.DoorLeaf> outLeaves)
        {
            Transform leaf = FindDeepChild(visual, leafName);
            if (leaf == null) return;

            Renderer rend = leaf.GetComponent<Renderer>();
            Vector3 hingeWorldPos = leaf.position;
            Vector3 hingeLocal = root.InverseTransformPoint(hingeWorldPos);

            // Direction the leaf currently extends from its hinge when CLOSED (in root-local XZ plane)
            Vector3 closedDir = rend != null
                ? root.InverseTransformPoint(rend.bounds.center) - hingeLocal
                : (hingeLocal.x < 0f ? Vector3.right : Vector3.left);
            closedDir.y = 0f;
            if (closedDir.sqrMagnitude < 1e-5f)
            {
                closedDir = hingeLocal.x < 0f ? Vector3.right : Vector3.left;
            }
            closedDir.Normalize();

            // Outward direction: front doorway (+Z) swings toward +Z; back doorway (-Z) swings toward -Z
            Vector3 outwardDir = hingeLocal.z >= 0f ? Vector3.forward : Vector3.back;
            float signedToOutward = Vector3.SignedAngle(closedDir, outwardDir, Vector3.up);
            float sign = signedToOutward >= 0f ? 1f : -1f;
            float openYaw = sign * Mathf.Abs(openAngleDegrees);

            GameObject hingeGo = new GameObject(hingeName);
            hingeGo.transform.SetParent(root, false);
            hingeGo.transform.position = hingeWorldPos;
            hingeGo.transform.rotation = root.rotation;

            leaf.SetParent(hingeGo.transform, worldPositionStays: true);

            outLeaves.Add(new HingedDoorInteractable.DoorLeaf
            {
                Hinge = hingeGo.transform,
                ClosedEuler = Vector3.zero,
                OpenEuler = new Vector3(0f, openYaw, 0f)
            });
        }

        /// <summary>
        /// Sets up solid divider/half-wall colliders for an interior stall AND wires its swinging wooden gate
        /// with HingedDoorInteractable (swings 95 deg outward into the central aisle so a cow can be placed inside and enclosed!).
        /// </summary>
        private static bool TryBuildInteriorStallGateAndWalls(
            GameObject root,
            Transform visual,
            string stallMeshName,
            string gateMeshName,
            string tag)
        {
            Transform gateLeaf = FindDeepChild(visual, gateMeshName);
            if (gateLeaf == null) return false;

            Renderer gateRend = gateLeaf.GetComponent<Renderer>();
            if (gateRend == null) return false;

            Vector3 hingeWorldPos = gateLeaf.position;
            Vector3 hingeLocal = root.transform.InverseTransformPoint(hingeWorldPos);
            Vector3 gateCenterLocal = root.transform.InverseTransformPoint(gateRend.bounds.center);
            Vector3 gMin = root.transform.InverseTransformPoint(gateRend.bounds.min);
            Vector3 gMax = root.transform.InverseTransformPoint(gateRend.bounds.max);
            float gateMinZ = Mathf.Min(gMin.z, gMax.z);
            float gateMaxZ = Mathf.Max(gMin.z, gMax.z);
            float gateSpanZ = Mathf.Max(0.85f, gateMaxZ - gateMinZ);

            // Closed direction extends along Z from hinge toward latch; outward swings into the central aisle (toward X = 0)
            Vector3 closedDir = gateCenterLocal - hingeLocal;
            closedDir.y = 0f;
            if (closedDir.sqrMagnitude < 1e-5f) closedDir = Vector3.forward;
            closedDir.Normalize();

            Vector3 intoAisleDir = hingeLocal.x < 0f ? Vector3.right : Vector3.left;
            float signedToAisle = Vector3.SignedAngle(closedDir, intoAisleDir, Vector3.up);
            float openYaw = (signedToAisle >= 0f ? 1f : -1f) * 95f;

            // Add solid divider wall & fixed aisle half-wall colliders from the stall's aligned mesh bounds
            Transform stallTf = FindDeepChild(visual, stallMeshName);
            if (stallTf != null)
            {
                Renderer stallRend = stallTf.GetComponent<Renderer>();
                if (stallRend != null)
                {
                    Vector3 sMin = root.transform.InverseTransformPoint(stallRend.bounds.min);
                    Vector3 sMax = root.transform.InverseTransformPoint(stallRend.bounds.max);
                    float minX = Mathf.Min(sMin.x, sMax.x);
                    float maxX = Mathf.Max(sMin.x, sMax.x);
                    float minZ = Mathf.Min(sMin.z, sMax.z);
                    float maxZ = Mathf.Max(sMin.z, sMax.z);
                    float stallMidX = 0.5f * (minX + maxX);
                    float stallWidthX = Mathf.Max(1.0f, maxX - minX);

                    // Divider wall sits at the hinge Z end of the stall (separating consecutive stalls)
                    float dividerZ = Mathf.Abs(hingeLocal.z - minZ) < Mathf.Abs(hingeLocal.z - maxZ) ? minZ : maxZ;
                    AddBoxCol(root, $"StallDividerCol_{tag}", new Vector3(stallMidX, 1.28f, dividerZ), new Vector3(stallWidthX, 1.48f, 0.16f), isTrigger: false);

                    // Fixed aisle half-wall occupies the OTHER Z half along the aisle (opposite the gate opening)
                    float fixedStartZ = Mathf.Abs(hingeLocal.z - minZ) < Mathf.Abs(hingeLocal.z - maxZ) ? gateMaxZ : minZ;
                    float fixedEndZ = Mathf.Abs(hingeLocal.z - minZ) < Mathf.Abs(hingeLocal.z - maxZ) ? maxZ : gateMinZ;
                    float fixedSpanZ = Mathf.Abs(fixedEndZ - fixedStartZ);
                    if (fixedSpanZ > 0.35f)
                    {
                        float fixedMidZ = 0.5f * (fixedStartZ + fixedEndZ);
                        AddBoxCol(root, $"StallHalfWallCol_{tag}", new Vector3(hingeLocal.x, 1.28f, fixedMidZ), new Vector3(0.18f, 1.48f, fixedSpanZ), isTrigger: false);
                    }
                }
            }

            // Build hinge pivot & reparent gate mesh cleanly
            GameObject hingeGo = new GameObject($"Hinge_StallGate_{tag}");
            hingeGo.transform.SetParent(root.transform, false);
            hingeGo.transform.position = hingeWorldPos;
            hingeGo.transform.rotation = root.transform.rotation;
            gateLeaf.SetParent(hingeGo.transform, worldPositionStays: true);

            // Solid gate blocker (seals stall when gate is closed; disables when gate opens!)
            BoxCollider gateBlocker = AddBoxCol(
                root,
                $"StallGateBlocker_{tag}",
                new Vector3(gateCenterLocal.x, 1.25f, gateCenterLocal.z),
                new Vector3(0.22f, 1.45f, gateSpanZ + 0.06f),
                isTrigger: false);

            // Dedicated [E] interaction zone right at this stall gate (works from aisle OR inside stall)
            GameObject interactGo = new GameObject($"StallGateInteract_{tag}");
            interactGo.transform.SetParent(root.transform, false);
            interactGo.transform.localPosition = new Vector3(gateCenterLocal.x, 1.25f, gateCenterLocal.z);
            BoxCollider trig = interactGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(1.55f, 1.80f, gateSpanZ + 0.35f);

            HingedDoorInteractable doorCtrl = interactGo.AddComponent<HingedDoorInteractable>();
            var leaf = new HingedDoorInteractable.DoorLeaf
            {
                Hinge = hingeGo.transform,
                ClosedEuler = Vector3.zero,
                OpenEuler = new Vector3(0f, openYaw, 0f)
            };
            doorCtrl.Configure("Bölme Kapısını Aç", "Bölme Kapısını Kapat", new[] { leaf }, new Collider[] { gateBlocker }, startOpen: false);
            return true;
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

        private static void AddSlopedRampCollider(GameObject parent, string name, float width, float yTop, float zTop, float zBottom)
        {
            Vector3 topPt = new Vector3(0f, yTop, zTop);
            Vector3 botPt = new Vector3(0f, 0f, zBottom);
            Vector3 dir = botPt - topPt;
            float len = dir.magnitude;
            if (len < 0.05f) return;

            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float thickness = 0.14f;
            Vector3 mid = 0.5f * (topPt + botPt) - (rot * Vector3.up) * (thickness * 0.5f);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = mid;
            go.transform.localRotation = rot;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, thickness, len);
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

    internal sealed class NewAnimalBarnFbxPostprocessor : AssetPostprocessor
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
                if (path != null && path.StartsWith(AnimalBarnPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            AnimalBarnPrefabSync.BuildAll(logAlways: false);
                        }
                    };
                    break;
                }
            }
        }
    }
}
#endif
