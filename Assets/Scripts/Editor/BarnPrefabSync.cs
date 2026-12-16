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
    /// Builds all URP Lit materials from the Cycles-baked Blender albedo atlases,
    /// creates the shared prefab (Assets/Prefabs/Buildings/barn_custom.prefab) with exact
    /// cardinal-axis upright alignment (0 deg tilt, flush stone grounding),
    /// and wires Assets/Resources/Environment/BarnAssetConfig.asset.
    /// </summary>
    public static class BarnPrefabSync
    {
        public const string SharedFolder = "Assets/ortak asset/yeni_ambar";
        public const string FbxAssetPath = SharedFolder + "/yeni_ambar.fbx";
        public const string TexturesFolder = SharedFolder + "/Textures";
        public const string MaterialsFolder = SharedFolder + "/Materials";
        public const string PrefabFolder = "Assets/Prefabs/Buildings";
        public const string PrefabAssetPath = PrefabFolder + "/barn_custom.prefab";
        public const string ConfigFolder = "Assets/Resources/Environment";
        public const string ConfigAssetPath = ConfigFolder + "/BarnAssetConfig.asset";

        private const int PrefabVersion = 4;
        private const string VersionPrefKey = "FarmASU_NewBarnPrefabVersion";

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
            bool needsVersionRebuild = EditorPrefs.GetInt(VersionPrefKey, 0) < PrefabVersion;
            if (needsVersionRebuild ||
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<BarnAssetConfig>(ConfigAssetPath) == null)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxAssetPath) == null) return;
                BuildAll(logAlways: true);
                EditorPrefs.SetInt(VersionPrefKey, PrefabVersion);
            }
        }

        [MenuItem("Valley of Legacy/Setup New Barn Prefab")]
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
                    Debug.LogError($"[BarnPrefabSync] FBX not found at: {FbxAssetPath}");
                }
                return;
            }

            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(ConfigFolder);

            ConfigureAtlasImporter(TexturesFolder + "/BarnAtlas_Wood.png", 2048);
            ConfigureAtlasImporter(TexturesFolder + "/BarnAtlas_Shell.png", 1024);
            ConfigureAtlasImporter(TexturesFolder + "/BarnAtlas_Props.png", 1024);
            ConfigureAtlasImporter(TexturesFolder + "/BarnAtlas_Hay.png", 1024);

            Dictionary<string, Material> matMap = BuildUrpMaterials();

            GameObject root = new GameObject("barn_custom");
            try
            {
                GameObject visual = Object.Instantiate(fbxAsset);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Snap orientation strictly to pure cardinal axes (0.0 deg pitch/roll tilt!)
                // using roof vs stone for UP (+Y) and front burlap vs back bottle_glass for FRONT (+Z)
                Vector3? stonePos = GetLandmarkCenter(root.transform, visual.transform, "stone");
                Vector3? roofPos = GetLandmarkCenter(root.transform, visual.transform, "roof");
                Vector3? frontPos = GetLandmarkCenter(root.transform, visual.transform, "burlap");
                Vector3? backPos = GetLandmarkCenter(root.transform, visual.transform, "bottle_glass");

                if (stonePos.HasValue && roofPos.HasValue && frontPos.HasValue && backPos.HasValue)
                {
                    Vector3 snappedUp = SnapToCardinalAxis(roofPos.Value - stonePos.Value);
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

                // Assign all baked URP Lit materials to every MeshRenderer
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

                    if (mr.name == "stone")
                    {
                        stoneMinY = Mathf.Min(stoneMinY, mr.bounds.min.y);
                    }

                    if (mr.name == "wood_x" || mr.name == "roof")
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

                // Seat stone foundation firmly flush on Y = 0 (with tiny -0.02m ground embed) and center main body on X/Z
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

                // Warm interior barn lamp Point Light right at 'lamp' mesh
                Transform lampTf = FindDeepChild(visual.transform, "lamp");
                if (lampTf != null)
                {
                    Renderer lampRend = lampTf.GetComponent<Renderer>();
                    GameObject lampLightGo = new GameObject("BarnInteriorWarmLight");
                    lampLightGo.transform.SetParent(root.transform, false);
                    lampLightGo.transform.position = lampRend != null ? lampRend.bounds.center : lampTf.position;
                    Light l = lampLightGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(1.00f, 0.72f, 0.34f, 1f);
                    l.intensity = 2.6f;
                    l.range = 8.5f;
                    l.shadows = LightShadows.None;
                }

                // Walkable interior floor (solid into ground so player never clips underneath), perimeter walls & entrance ramp
                AddBoxCol(root, "FloorCol", new Vector3(0f, 0.06f, 0f), new Vector3(6.24f, 0.90f, 8.24f), isTrigger: false);
                AddBoxCol(root, "BackWallCol", new Vector3(0f, 2.75f, -4.05f), new Vector3(6.20f, 5.50f, 0.28f), isTrigger: false);
                AddBoxCol(root, "LeftWallCol", new Vector3(-3.02f, 2.75f, 0f), new Vector3(0.28f, 5.50f, 8.20f), isTrigger: false);
                AddBoxCol(root, "RightWallCol", new Vector3(3.02f, 2.75f, 0f), new Vector3(0.28f, 5.50f, 8.20f), isTrigger: false);
                AddBoxCol(root, "FrontWallLeftCol", new Vector3(-2.16f, 2.75f, 4.02f), new Vector3(1.80f, 5.50f, 0.30f), isTrigger: false);
                AddBoxCol(root, "FrontWallRightCol", new Vector3(2.16f, 2.75f, 4.02f), new Vector3(1.80f, 5.50f, 0.30f), isTrigger: false);

                AddSlopedRampCollider(root, "EntranceRampCol", width: 2.65f, yTop: 0.51f, zTop: 3.95f, zBottom: 6.45f);

                // Wire smooth HingedDoorInteractable animation on DoorInteractTrigger child (not root!)
                // so side/back walls & interior resolve to FarmBarn storage while the doorway opens/closes doors.
                var leaves = new List<HingedDoorInteractable.DoorLeaf>();
                TryBuildDoorLeafHinge(root.transform, visual.transform, "DoorLeaf_Left", "Hinge_DoorLeft", leaves);
                TryBuildDoorLeafHinge(root.transform, visual.transform, "DoorLeaf_Right", "Hinge_DoorRight", leaves);

                if (leaves.Count > 0)
                {
                    BoxCollider doorBlocker = AddBoxCol(root, "DoorBlocker", new Vector3(0f, 1.65f, 4.02f), new Vector3(2.42f, 2.30f, 0.28f), isTrigger: false);
                    BoxCollider doorTrig = AddBoxCol(root, "DoorInteractTrigger", new Vector3(0f, 1.55f, 4.45f), new Vector3(2.75f, 2.50f, 1.85f), isTrigger: true);
                    HingedDoorInteractable doorCtrl = doorTrig.gameObject.AddComponent<HingedDoorInteractable>();
                    doorCtrl.Configure("Ambar Kapısını Aç", "Ambar Kapısını Kapat", leaves.ToArray(), new Collider[] { doorBlocker }, startOpen: false);
                }

                WorldStationInteractable rootBarnStation = root.AddComponent<WorldStationInteractable>();
                rootBarnStation.Configure(WorldStationKind.FarmBarn);

                // Generous FarmBarn storage interaction triggers (interior + side & back walls; front ramp reserved for door open/close)
                AddBarnTriggerZone(root, "AmbarDepoEtkilesim", new Vector3(0f, 1.80f, -0.35f), new Vector3(5.40f, 3.60f, 6.20f));
                AddBarnTriggerZone(root, "AmbarDepoYanSol", new Vector3(-3.60f, 1.60f, 0f), new Vector3(1.30f, 3.20f, 7.60f));
                AddBarnTriggerZone(root, "AmbarDepoYanSag", new Vector3(3.60f, 1.60f, 0f), new Vector3(1.30f, 3.20f, 7.60f));
                AddBarnTriggerZone(root, "AmbarDepoArka", new Vector3(0f, 1.60f, -4.60f), new Vector3(5.80f, 3.20f, 1.30f));

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabAssetPath);
                if (savedPrefab == null)
                {
                    Debug.LogError($"[BarnPrefabSync] Failed to save prefab at {PrefabAssetPath}");
                    return;
                }

                BarnAssetConfig cfg = AssetDatabase.LoadAssetAtPath<BarnAssetConfig>(ConfigAssetPath);
                if (cfg == null)
                {
                    cfg = ScriptableObject.CreateInstance<BarnAssetConfig>();
                    AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                }
                cfg.BarnPrefab = savedPrefab;
                cfg.WorldSize = hasBounds ? combined.size : new Vector3(7.25f, 6.45f, 11.30f);
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();

                Debug.Log($"[BarnPrefabSync] Built upright baked {PrefabAssetPath} (bounds={cfg.WorldSize}, rot={visual.transform.localEulerAngles}) and wired {ConfigAssetPath}.");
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

            Texture2D atlasWood = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/BarnAtlas_Wood.png");
            Texture2D atlasShell = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/BarnAtlas_Shell.png");
            Texture2D atlasProps = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/BarnAtlas_Props.png");
            Texture2D atlasHay = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/BarnAtlas_Hay.png");

            // Wood structure (2048x2048 exact Blender per-plank honey/oak albedo)
            Material matWood = SaveLitMat(urpLit, "M_wood", Color.white, atlasWood, 0.0f, 0.25f);
            map["M_wood_x"] = matWood;
            map["M_wood_y"] = matWood;
            map["M_wood_z"] = matWood;

            Material matBeam = SaveLitMat(urpLit, "M_beam", Color.white, atlasWood, 0.0f, 0.25f);
            map["M_beam_x"] = matBeam;
            map["M_beam_y"] = matBeam;
            map["M_beam_z"] = matBeam;

            map["M_floor_y"] = SaveLitMat(urpLit, "M_floor_y", Color.white, atlasWood, 0.0f, 0.16f);

            // Shell: Rust-red corrugated roof, natural cool stone foundation, dark forged metal
            map["M_roof"] = SaveLitMat(urpLit, "M_roof", Color.white, atlasShell, 0.45f, 0.45f);
            map["M_stone"] = SaveLitMat(urpLit, "M_stone", Color.white, atlasShell, 0.0f, 0.08f);
            map["M_metal"] = SaveLitMat(urpLit, "M_metal", Color.white, atlasShell, 0.85f, 0.58f);

            // Interior & porch props (barrels, baskets, burlap sacks, crates, milk, cloth, rope)
            Material matCrate = SaveLitMat(urpLit, "M_crate", Color.white, atlasProps, 0.0f, 0.12f);
            map["M_crate_x"] = matCrate;
            map["M_crate_y"] = matCrate;
            map["M_crate_z"] = matCrate;
            map["M_barrel"] = SaveLitMat(urpLit, "M_barrel", Color.white, atlasProps, 0.0f, 0.28f);
            map["M_basket"] = SaveLitMat(urpLit, "M_basket", Color.white, atlasProps, 0.0f, 0.10f);
            map["M_burlap"] = SaveLitMat(urpLit, "M_burlap", Color.white, atlasProps, 0.0f, 0.05f);
            map["M_burlap_dark"] = SaveLitMat(urpLit, "M_burlap_dark", Color.white, atlasProps, 0.0f, 0.05f);
            map["M_cloth"] = SaveLitMat(urpLit, "M_cloth", Color.white, atlasProps, 0.0f, 0.05f);
            map["M_lid"] = SaveLitMat(urpLit, "M_lid", Color.white, atlasProps, 0.0f, 0.40f);
            map["M_milk"] = SaveLitMat(urpLit, "M_milk", Color.white, atlasProps, 0.0f, 0.84f);
            map["M_rope"] = SaveLitMat(urpLit, "M_rope", Color.white, atlasProps, 0.0f, 0.06f);
            map["M_dark"] = SaveLitMat(urpLit, "M_dark", Color.white, atlasProps, 0.0f, 0.05f);

            // Golden hay bales & twine (includes Blender AO baking!)
            Material matHay = SaveLitMat(urpLit, "M_hay", Color.white, atlasHay, 0.0f, 0.08f);
            map["M_hay"] = matHay;
            map["M_hay_core"] = matHay;
            map["M_twine"] = matHay;

            // Emissive warm interior barn lamp + transparent window & bottle glass
            map["M_lamp"] = SaveEmissiveMat(urpLit, "M_lamp", LinearToGamma(1.0f, 0.459f, 0.06f), 3.4f);
            map["M_glass"] = SaveGlassMat(urpLit, "M_glass", new Color(0.82f, 0.92f, 0.90f, 0.26f), 0.96f);
            map["M_bottle_glass"] = SaveGlassMat(urpLit, "M_bottle_glass", new Color(0.86f, 0.95f, 0.93f, 0.24f), 0.96f);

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

        private static Material SaveGlassMat(Shader shader, string name, Color glassCol, float smoothness)
        {
            Material mat = SaveLitMat(shader, name, glassCol, null, 0f, smoothness);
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

        private static void TryBuildDoorLeafHinge(
            Transform root,
            Transform visual,
            string leafName,
            string hingeName,
            List<HingedDoorInteractable.DoorLeaf> outLeaves)
        {
            Transform leaf = FindDeepChild(visual, leafName);
            if (leaf == null) return;

            Renderer rend = leaf.GetComponent<Renderer>();
            Vector3 hingeWorldPos = leaf.position;
            Vector3 openDir = rend != null ? (rend.bounds.center - hingeWorldPos) : Vector3.forward;
            openDir.y = 0f;
            if (openDir.sqrMagnitude < 1e-5f) openDir = Vector3.forward;
            openDir.Normalize();

            // Left hinge (x < 0) closes toward +X; Right hinge (x >= 0) closes toward -X so both leaves meet flush at x = 0
            Vector3 hingeLocal = root.InverseTransformPoint(hingeWorldPos);
            Vector3 closedDir = hingeLocal.x < 0f ? Vector3.right : Vector3.left;
            float closedYaw = Vector3.SignedAngle(openDir, closedDir, Vector3.up);

            GameObject hingeGo = new GameObject(hingeName);
            hingeGo.transform.SetParent(root, false);
            hingeGo.transform.position = hingeWorldPos;
            hingeGo.transform.rotation = root.rotation;

            leaf.SetParent(hingeGo.transform, worldPositionStays: true);

            outLeaves.Add(new HingedDoorInteractable.DoorLeaf
            {
                Hinge = hingeGo.transform,
                ClosedEuler = new Vector3(0f, closedYaw, 0f),
                OpenEuler = Vector3.zero
            });
        }

        private static void AddSlopedRampCollider(GameObject parent, string name, float width, float yTop, float zTop, float zBottom)
        {
            Vector3 topPt = new Vector3(0f, yTop, zTop);
            Vector3 botPt = new Vector3(0f, -0.05f, zBottom);
            Vector3 dir = botPt - topPt;
            float len = dir.magnitude;
            if (len < 0.05f) return;

            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            float thickness = 0.45f;
            Vector3 mid = 0.5f * (topPt + botPt) - (rot * Vector3.up) * (thickness * 0.5f);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = mid;
            go.transform.localRotation = rot;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, thickness, len);
        }

        private static void AddBarnTriggerZone(GameObject parent, string name, Vector3 localPos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            WorldStationInteractable st = go.AddComponent<WorldStationInteractable>();
            st.Configure(WorldStationKind.FarmBarn);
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

    internal sealed class NewBarnFbxPostprocessor : AssetPostprocessor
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
                if (path != null && path.StartsWith(BarnPrefabSync.SharedFolder, System.StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)))
                {
                    EditorApplication.delayCall += () =>
                    {
                        if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                        {
                            BarnPrefabSync.BuildAll(logAlways: false);
                        }
                    };
                    break;
                }
            }
        }
    }
}
#endif
