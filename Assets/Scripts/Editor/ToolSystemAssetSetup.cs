using System;
using System.Collections.Generic;
using System.IO;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.Tools;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically builds URP Lit materials, game-ready tool prefabs, HandPoseData assets,
    /// and ToolDefinition ScriptableObjects for all 4 custom Blender agricultural tools
    /// (Sickle, Axe, Hoe, Pickaxe) and wires the 5-finger FP_FarmerArms materials.
    /// Runs automatically once on Editor load when assets are missing, or on demand via
    /// Valley of Legacy > Tools > Setup & Validate Custom 4-Tool System.
    /// </summary>
    [InitializeOnLoad]
    public static class ToolSystemAssetSetup
    {
        private const string ToolsRoot = "Assets/Game/Tools";
        private const string PrefabsRoot = "Assets/Game/Prefabs/Tools";
        private const string HandPosesRoot = "Assets/Game/Animations/HandPoses";
        private const string DefinitionsRoot = "Assets/Resources/Game/Tools";

        private static readonly (ToolType type, string folder, string itemId)[] ToolSpecs =
        {
            (ToolType.Sickle,  "Sickle",  "scythe"),
            (ToolType.Axe,     "Axe",     "axe"),
            (ToolType.Hoe,     "Hoe",     "hoe"),
            (ToolType.Pickaxe, "Pickaxe", "pickaxe"),
        };

        static ToolSystemAssetSetup()
        {
            EditorApplication.delayCall += AutoSetupIfMissing;
        }

        private static void AutoSetupIfMissing()
        {
            if (Application.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            bool allExist = true;
            for (int i = 0; i < ToolSpecs.Length; i++)
            {
                string defPath = $"{DefinitionsRoot}/ToolDef_{ToolSpecs[i].folder}.asset";
                string prefPath = $"{PrefabsRoot}/{ToolSpecs[i].folder}.prefab";
                if (!File.Exists(defPath) || !File.Exists(prefPath))
                {
                    allExist = false;
                    break;
                }
            }

            if (!allExist)
            {
                SetupAllTools();
            }
        }

        [MenuItem("Valley of Legacy/Tools/Setup & Validate Custom 4-Tool System")]
        public static void SetupAllTools()
        {
            EnsureFolder(PrefabsRoot);
            EnsureFolder(HandPosesRoot);
            EnsureFolder(DefinitionsRoot);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            ItemDatabase itemDb = Resources.Load<ItemDatabase>("ItemDatabase");

            // 1. Ensure FP_FarmerArms.fbx uses Peasant Man's exact diffuse URP material
            ConfigureFpArmsMaterials(urpLit);

            int builtCount = 0;
            for (int i = 0; i < ToolSpecs.Length; i++)
            {
                var spec = ToolSpecs[i];
                string fbxPath = $"{ToolsRoot}/{spec.folder}/{spec.folder}.fbx";
                GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null)
                {
                    Debug.LogWarning($"[ToolSystemAssetSetup] Missing FBX at {fbxPath}. Skipping {spec.folder}.");
                    continue;
                }

                // 2. Build clean URP Lit materials from baked PBR PNGs in Textures/
                Dictionary<string, Material> matMap = BuildUrpMaterialsForTool(spec.folder, urpLit);

                // 3. Create or update HandPoseData ScriptableObjects (Right + optional Left offhand)
                HandPoseData rightPose = EnsureHandPoseAsset(spec.type, $"{HandPosesRoot}/HandPose_{spec.folder}.asset", isOffhand: false);
                HandPoseData leftPose = spec.type != ToolType.Sickle
                    ? EnsureHandPoseAsset(spec.type, $"{HandPosesRoot}/HandPose_{spec.folder}_Offhand.asset", isOffhand: true)
                    : null;

                // 4. Create or update ToolDefinition ScriptableObject first (will receive Prefab link right after)
                Sprite icon = null;
                if (itemDb != null)
                {
                    ItemDefinition itemDef = itemDb.GetItem(spec.itemId);
                    if (itemDef != null) icon = itemDef.Icon;
                }

                string defPath = $"{DefinitionsRoot}/ToolDef_{spec.folder}.asset";
                ToolDefinition toolDef = AssetDatabase.LoadAssetAtPath<ToolDefinition>(defPath);
                if (toolDef == null)
                {
                    toolDef = ToolDefinition.CreateCalibratedDefault(spec.type, null, icon, rightPose, leftPose);
                    AssetDatabase.CreateAsset(toolDef, defPath);
                }
                else
                {
                    if (toolDef.rightHandPose == null) toolDef.rightHandPose = rightPose;
                    if (toolDef.supportsTwoHandedGrip && toolDef.leftHandPose == null) toolDef.leftHandPose = leftPose;
                    if (toolDef.toolIcon == null && icon != null) toolDef.toolIcon = icon;
                }

                // 5. Build clean Game-Ready Tool Prefab in Assets/Game/Prefabs/Tools/
                GameObject prefab = BuildToolPrefab(spec.folder, fbxAsset, matMap, toolDef);
                if (prefab != null)
                {
                    toolDef.toolPrefab = prefab;
                    EditorUtility.SetDirty(toolDef);
                    builtCount++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[ToolSystemAssetSetup] Successfully built & validated {builtCount}/4 custom tools (Sickle, Axe, Hoe, Pickaxe) with URP materials, prefabs, and 5-finger HandPoseData.");
        }

        [MenuItem("Valley of Legacy/Tools/Spawn 4-Tool Pickup Test Rack In Scene")]
        public static void SpawnPickupTestRack()
        {
            SetupAllTools();

            PlayerController pc = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            Vector3 basePos = pc != null
                ? pc.transform.position + pc.transform.forward * 2.4f + Vector3.up * 0.65f
                : new Vector3(0f, 0.8f, 2.5f);
            Vector3 rightDir = pc != null ? pc.transform.right : Vector3.right;

            GameObject old = GameObject.Find("[ToolTestRack_4Tools]");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            GameObject rack = new GameObject("[ToolTestRack_4Tools]");
            rack.transform.position = basePos;

            for (int i = 0; i < ToolSpecs.Length; i++)
            {
                var spec = ToolSpecs[i];
                ToolDefinition def = AssetDatabase.LoadAssetAtPath<ToolDefinition>($"{DefinitionsRoot}/ToolDef_{spec.folder}.asset");
                if (def == null || def.toolPrefab == null) continue;

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(def.toolPrefab);
                inst.name = $"WorldPickup_{spec.folder}";
                inst.transform.SetParent(rack.transform, true);
                float xOff = (i - 1.5f) * 0.65f;
                inst.transform.position = basePos + rightDir * xOff;
                inst.transform.rotation = Quaternion.Euler(0f, 0f, -12f);

                ToolPickup pickup = inst.GetComponent<ToolPickup>() ?? inst.AddComponent<ToolPickup>();
                pickup.Configure(def, destroyAfterPickup: true);

                ToolController tc = inst.GetComponent<ToolController>();
                if (tc != null) tc.SetEquippedMode(false);
            }

            Selection.activeGameObject = rack;
            Debug.Log("[ToolSystemAssetSetup] Spawned 4-Tool Pickup Test Rack (Sickle, Axe, Hoe, Pickaxe) in front of Player. Enter Play Mode and press [E] to test physical pickup and [V] to toggle FP/TP!");
        }

        private static Dictionary<string, Material> BuildUrpMaterialsForTool(string folder, Shader urpLit)
        {
            string texFolder = $"{ToolsRoot}/{folder}/Textures";
            string matFolder = $"{ToolsRoot}/{folder}/Materials";
            EnsureFolder(matFolder);

            Dictionary<string, Material> map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(texFolder)) return map;

            string[] albedoFiles = Directory.GetFiles(texFolder, "*_Albedo.png");
            for (int i = 0; i < albedoFiles.Length; i++)
            {
                string fileName = Path.GetFileNameWithoutExtension(albedoFiles[i]); // e.g. Axe_Mat_Natural_Walnut_Wood_Albedo
                string prefix = fileName.Substring(0, fileName.Length - "_Albedo".Length);
                string matKey = prefix.StartsWith(folder + "_", StringComparison.OrdinalIgnoreCase)
                    ? prefix.Substring(folder.Length + 1)
                    : prefix;

                string matPath = $"{matFolder}/{matKey}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texFolder}/{prefix}_Albedo.png");
                if (albedo != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                }

                // Calibrate realistic URP PBR metallic/smoothness per material type (Steel, Brass, Leather, Wood)
                string lower = matKey.ToLowerInvariant();
                float metallic = 0.0f;
                float smoothness = 0.35f;
                if (lower.Contains("polished") || lower.Contains("sharpened"))
                {
                    metallic = 0.94f;
                    smoothness = 0.78f;
                }
                else if (lower.Contains("brass"))
                {
                    metallic = 0.88f;
                    smoothness = 0.56f;
                }
                else if (lower.Contains("steel") || lower.Contains("iron"))
                {
                    metallic = 0.80f;
                    smoothness = 0.44f;
                }
                else if (lower.Contains("leather") || lower.Contains("stitch"))
                {
                    metallic = 0.0f;
                    smoothness = 0.28f;
                }
                else if (lower.Contains("wood") || lower.Contains("walnut"))
                {
                    metallic = 0.0f;
                    smoothness = 0.32f;
                }

                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                EditorUtility.SetDirty(mat);

                map[matKey] = mat;
            }

            return map;
        }

        private static GameObject BuildToolPrefab(string folder, GameObject fbxAsset, Dictionary<string, Material> matMap, ToolDefinition toolDef)
        {
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            temp.name = folder;

            // Assign exact URP Lit materials preserving every multi-material slot (e.g. Forged Steel + Polished Edge)
            MeshRenderer[] renderers = temp.GetComponentsInChildren<MeshRenderer>(true);
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;

            for (int r = 0; r < renderers.Length; r++)
            {
                MeshRenderer mr = renderers[r];
                Material[] shared = mr.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < shared.Length; m++)
                {
                    if (shared[m] == null) continue;
                    string cleanName = shared[m].name.Replace(" ", "_");
                    if (matMap.TryGetValue(cleanName, out Material urpMat))
                    {
                        shared[m] = urpMat;
                        changed = true;
                    }
                }
                if (changed) mr.sharedMaterials = shared;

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

            // Add clean BoxCollider for world ToolPickup interaction (auto-disabled when equipped!)
            BoxCollider col = temp.GetComponent<BoxCollider>() ?? temp.AddComponent<BoxCollider>();
            if (hasBounds)
            {
                col.center = temp.transform.InverseTransformPoint(combined.center);
                col.size = Vector3.Max(combined.size, new Vector3(0.08f, 0.25f, 0.08f));
            }

            ToolGripController grip = temp.GetComponent<ToolGripController>() ?? temp.AddComponent<ToolGripController>();
            grip.ConfigureFromDefinition(toolDef);

            ToolController ctrl = temp.GetComponent<ToolController>() ?? temp.AddComponent<ToolController>();
            ctrl.Initialize(toolDef, equippedVisual: false);

            ToolPickup pickup = temp.GetComponent<ToolPickup>() ?? temp.AddComponent<ToolPickup>();
            pickup.Configure(toolDef, destroyAfterPickup: true);

            string prefabPath = $"{PrefabsRoot}/{folder}.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return saved;
        }

        private static HandPoseData EnsureHandPoseAsset(ToolType type, string assetPath, bool isOffhand)
        {
            HandPoseData existing = AssetDatabase.LoadAssetAtPath<HandPoseData>(assetPath);
            if (existing != null) return existing;

            HandPoseData created = HandPoseData.CreatePresetFor(type, isOffhand);
            AssetDatabase.CreateAsset(created, assetPath);
            EditorUtility.SetDirty(created);
            return created;
        }

        private static void ConfigureFpArmsMaterials(Shader urpLit)
        {
            string matDir = "Assets/Game/Characters/Materials";
            EnsureFolder(matDir);
            string matPath = $"{matDir}/M_FP_FarmerArms.mat";

            Material fpMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (fpMat == null)
            {
                fpMat = new Material(urpLit);
                AssetDatabase.CreateAsset(fpMat, matPath);
            }
            else
            {
                fpMat.shader = urpLit;
            }

            Texture2D peasantTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Characters/Textures/Peasant_Man_diffuse.png");
            if (peasantTex != null)
            {
                if (fpMat.HasProperty("_BaseMap")) fpMat.SetTexture("_BaseMap", peasantTex);
                if (fpMat.HasProperty("_BaseColor")) fpMat.SetColor("_BaseColor", Color.white);
            }
            if (fpMat.HasProperty("_Metallic")) fpMat.SetFloat("_Metallic", 0f);
            if (fpMat.HasProperty("_Smoothness")) fpMat.SetFloat("_Smoothness", 0.26f);
            EditorUtility.SetDirty(fpMat);

            string[] fpPaths =
            {
                "Assets/Game/Characters/FP_FarmerArms.fbx",
                "Assets/Resources/Game/Characters/FP_FarmerArms.fbx"
            };
            for (int i = 0; i < fpPaths.Length; i++)
            {
                ModelImporter imp = AssetImporter.GetAtPath(fpPaths[i]) as ModelImporter;
                if (imp == null) continue;
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_FP_FarmerArms"), fpMat);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Mat_FP_FarmerSleeve"), fpMat);
                imp.SaveAndReimport();
            }
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
