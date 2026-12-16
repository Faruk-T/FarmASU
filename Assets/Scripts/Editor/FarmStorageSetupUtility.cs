using System.Collections.Generic;
using System.IO;
using FarmASU.Farming;
using FarmASU.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 2 Editor Setup Utility:
    /// 1) Creates & registers the 5 Silo/Barn Upgrade Material ItemDefinitions (Çivi, Vida, Kalas, Cıvata, Bant) in ItemDatabase.
    /// 2) Places physical 3D Silo (WorldStationKind.FarmSilo) & Ambar/Barn (WorldStationKind.FarmBarn) buildings
    ///    next to the farmstead in the active scene so players walk up and press [E] to access them.
    /// </summary>
    public static class FarmStorageSetupUtility
    {
        private const string ItemsDir = "Assets/Data/Items";
        private const string ItemDatabasePath = "Assets/Resources/ItemDatabase.asset";
        private const string CustomBarnPrefabPath = "Assets/Prefabs/Buildings/barn_custom.prefab";
        private const string LegacyBarnPrefabPath = "Assets/Aletheia/Prefabs/barn_01.prefab";
        private const string CustomSiloPrefabPath = "Assets/Prefabs/Buildings/silo.prefab";

        [MenuItem("Valley of Legacy/Farming/Faz 2 - Silo ve Ambar Kur", false, 1)]
        public static void SetupSiloAndBarnInActiveScene()
        {
            EnsureDir(ItemsDir);

            ItemDefinition nail = CreateOrUpdateMaterial(
                FarmStorageManager.NailItemId, "Çivi",
                "Silo kapasitesini yükseltmek için kullanılan sağlam demir çivi. Hasatta bonus olarak düşer.", 35);
            ItemDefinition screw = CreateOrUpdateMaterial(
                FarmStorageManager.ScrewItemId, "Vida",
                "Silo duvarlarını güçlendirmek için kullanılan vida. Hasatta bonus olarak düşer.", 35);
            ItemDefinition plank = CreateOrUpdateMaterial(
                FarmStorageManager.PlankItemId, "Kalas",
                "Ambar kapasitesini genişletmek için kullanılan meşe kalas. Hasatta bonus olarak düşer.", 40);
            ItemDefinition bolt = CreateOrUpdateMaterial(
                FarmStorageManager.BoltItemId, "Cıvata",
                "Ambar kapısı ve kirişleri için cıvata. Hasatta bonus olarak düşer.", 40);
            ItemDefinition tape = CreateOrUpdateMaterial(
                FarmStorageManager.TapeItemId, "Bant",
                "Ambar sandıklarını sağlamlaştırmak için koli bandı. Hasatta bonus olarak düşer.", 40);

            RegisterInItemDatabase(new[] { nail, screw, plank, bolt, tape });

            // Place physical 3D Silo & Ambar near the farmstead with clean flat-world spacing
            Vector3 anchor = FindFarmsteadAnchor();
            PlacePhysicalBarn(anchor + new Vector3(-13f, 0f, -6f));
            PlacePhysicalSilo(anchor + new Vector3(-20f, 0f, -6f));

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[FarmStorageSetup] Faz 2 kuruldu: 5 yükseltme malzemesi ItemDatabase'e eklendi, fiziksel 3D Silo ve Ambar sahneye yerleştirildi!");
        }

        private static ItemDefinition CreateOrUpdateMaterial(string id, string displayName, string description, int sellPrice)
        {
            string path = $"{ItemsDir}/Item_{id}.asset";
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }

            def.Initialize(id, displayName, 99, def.Icon, def.HeldPrefab, ItemCategory.UpgradeMaterial, description, sellPrice);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static void RegisterInItemDatabase(ItemDefinition[] defs)
        {
            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabasePath);
            if (db == null)
            {
                Debug.LogWarning("[FarmStorageSetup] ItemDatabase not found at Assets/Resources/ItemDatabase.asset");
                return;
            }

            SerializedObject so = new SerializedObject(db);
            SerializedProperty prop = so.FindProperty("_items");
            List<ItemDefinition> all = new List<ItemDefinition>();

            for (int i = 0; i < prop.arraySize; i++)
            {
                ItemDefinition existing = prop.GetArrayElementAtIndex(i).objectReferenceValue as ItemDefinition;
                if (existing != null && !all.Contains(existing))
                {
                    all.Add(existing);
                }
            }

            foreach (ItemDefinition d in defs)
            {
                if (d != null && !all.Contains(d))
                {
                    all.Add(d);
                }
            }

            prop.arraySize = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(db);
        }

        private static Vector3 FindFarmsteadAnchor()
        {
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null) return farmstead.transform.position;

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) return player.transform.position;

            return Vector3.zero;
        }

        private static void PlacePhysicalBarn(Vector3 targetPos)
        {
            GameObject existing = GameObject.Find("Farm_Ambar_Station");
            if (existing != null) Object.DestroyImmediate(existing);

            Vector3 grounded = SampleGround(targetPos);
            GameObject customBarn = AssetDatabase.LoadAssetAtPath<GameObject>(CustomBarnPrefabPath);
            GameObject legacyBarn = AssetDatabase.LoadAssetAtPath<GameObject>(LegacyBarnPrefabPath);
            GameObject root;

            if (customBarn != null)
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(customBarn);
                root.name = "Farm_Ambar_Station";
                root.transform.position = grounded;
                root.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
                SeatBottomOnGround(root, grounded);

                // Dedicated interior/side storage desk trigger so hinged front doors AND Barn Storage UI both work cleanly
                GameObject storageDesk = new GameObject("AmbarDepoEtkilesim");
                storageDesk.transform.SetParent(root.transform, false);
                storageDesk.transform.localPosition = new Vector3(0f, 1.2f, -1.2f);
                BoxCollider deskTrigger = storageDesk.AddComponent<BoxCollider>();
                deskTrigger.isTrigger = true;
                deskTrigger.size = new Vector3(3.4f, 2.4f, 2.6f);
                WorldStationInteractable deskStation = storageDesk.AddComponent<WorldStationInteractable>();
                deskStation.Configure(WorldStationKind.FarmBarn);
                return;
            }

            if (legacyBarn != null)
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(legacyBarn);
                root.name = "Farm_Ambar_Station";
                root.transform.position = grounded;
                root.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
                SeatBottomOnGround(root, grounded);
            }
            else
            {
                root = new GameObject("Farm_Ambar_Station");
                root.transform.position = grounded;
                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = new Vector3(4.5f, 3.2f, 5.5f);
                body.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                ApplyColor(body, new Color32(142, 46, 38, 255));
            }

            EnsureCollider(root);
            WorldStationInteractable station = root.GetComponent<WorldStationInteractable>();
            if (station == null) station = root.AddComponent<WorldStationInteractable>();
            station.Configure(WorldStationKind.FarmBarn);
        }

        private static void PlacePhysicalSilo(Vector3 targetPos)
        {
            GameObject existing = GameObject.Find("Farm_Silo_Station");
            if (existing != null) Object.DestroyImmediate(existing);

            Vector3 grounded = SampleGround(targetPos);
            GameObject customSilo = AssetDatabase.LoadAssetAtPath<GameObject>(CustomSiloPrefabPath);
            GameObject root;

            if (customSilo != null)
            {
                root = (GameObject)PrefabUtility.InstantiatePrefab(customSilo);
                root.name = "Farm_Silo_Station";
                root.transform.position = grounded;
                root.transform.rotation = Quaternion.Euler(0f, 15f, 0f);
                SeatBottomOnGround(root, grounded);

                GameObject triggerObj = new GameObject("SiloInteractTrigger");
                triggerObj.transform.SetParent(root.transform, false);
                triggerObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                BoxCollider triggerCol = triggerObj.AddComponent<BoxCollider>();
                triggerCol.isTrigger = true;
                triggerCol.size = new Vector3(4.4f, 3.6f, 4.4f);

                WorldStationInteractable siloStation = root.GetComponent<WorldStationInteractable>();
                if (siloStation == null) siloStation = root.AddComponent<WorldStationInteractable>();
                siloStation.Configure(WorldStationKind.FarmSilo);
                return;
            }

            root = new GameObject("Farm_Silo_Station");
            root.transform.position = grounded;

            GameObject baseCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseCyl.name = "SiloBase";
            baseCyl.transform.SetParent(root.transform, false);
            baseCyl.transform.localScale = new Vector3(3.1f, 0.45f, 3.1f);
            baseCyl.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            ApplyColor(baseCyl, new Color32(118, 112, 104, 255));

            GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tower.name = "SiloTower";
            tower.transform.SetParent(root.transform, false);
            tower.transform.localScale = new Vector3(2.8f, 2.8f, 2.8f);
            tower.transform.localPosition = new Vector3(0f, 3.4f, 0f);
            ApplyColor(tower, new Color32(168, 72, 48, 255));

            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SiloDome";
            dome.transform.SetParent(root.transform, false);
            dome.transform.localScale = new Vector3(2.95f, 1.8f, 2.95f);
            dome.transform.localPosition = new Vector3(0f, 6.2f, 0f);
            ApplyColor(dome, new Color32(168, 174, 180, 255));

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2.5f, 0f);
            col.size = new Vector3(3.4f, 5.0f, 3.4f);

            WorldStationInteractable station = root.AddComponent<WorldStationInteractable>();
            station.Configure(WorldStationKind.FarmSilo);
        }

        private static Vector3 SampleGround(Vector3 pos)
        {
            Terrain t = Terrain.activeTerrain != null ? Terrain.activeTerrain : Object.FindAnyObjectByType<Terrain>();
            if (t != null)
            {
                float y = t.SampleHeight(pos) + t.transform.position.y;
                return new Vector3(pos.x, y, pos.z);
            }
            return new Vector3(pos.x, 0f, pos.z);
        }

        private static void SeatBottomOnGround(GameObject go, Vector3 targetPos)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            float deltaY = (targetPos.y - 0.12f) - b.min.y;
            go.transform.position += new Vector3(0f, deltaY, 0f);
        }

        private static void EnsureCollider(GameObject go)
        {
            if (go.GetComponentInChildren<Collider>() != null) return;
            Renderer[] rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(b.center);
            Vector3 lossy = go.transform.lossyScale;
            box.size = new Vector3(
                b.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                b.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)),
                b.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)));
        }

        private static void ApplyColor(GameObject go, Color color)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(urpLit);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            r.sharedMaterial = mat;
        }

        private static void EnsureDir(string dir)
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
    }
}
