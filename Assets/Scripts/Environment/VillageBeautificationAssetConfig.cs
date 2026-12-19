using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores references to all hand-modeled 3D village prefabs (Aletheia FarmPack,
    /// Bizulka props, and custom rustic building props) under Resources/Environment so
    /// both Editor and standalone builds load genuine 3D models with zero primitive placeholders.
    /// </summary>
    [CreateAssetMenu(fileName = "VillageBeautificationAssetConfig", menuName = "Valley of Legacy/Environment/Village Beautification Asset Config")]
    public class VillageBeautificationAssetConfig : ScriptableObject
    {
        public const string ResourcePath = "Environment/VillageBeautificationAssetConfig";

        [Header("Background 3D Village Houses & Windmill")]
        public GameObject House01Prefab;
        public GameObject House02Prefab;
        public GameObject House03Prefab;
        public GameObject Barn01Prefab;
        public GameObject Barn02Prefab;
        public GameObject WindmillTowerPrefab;
        public GameObject WindmillPropellerPrefab;

        [Header("Courtyard Paths, Bridge & Lanterns")]
        public GameObject Path01Prefab;
        public GameObject Path02Prefab;
        public GameObject Path03Prefab;
        public GameObject StonePathTilePrefab;
        public GameObject Bridge01Prefab;
        public GameObject LanternPostIronPrefab;
        public GameObject Fence01Prefab;

        [Header("Roadside & Micro-Detail 3D Props")]
        public GameObject BenchPrefab;
        public GameObject SwingPrefab;
        public GameObject Straw01Prefab;
        public GameObject Straw02Prefab;
        public GameObject CartPrefab;
        public GameObject WheelbarrowPrefab;
        public GameObject VegetableCratePrefab;
        public GameObject SackPrefab;
        public GameObject MilkPailPrefab;
        public GameObject GardenOrnamentPrefab;
        public GameObject RaisedGardenBedPrefab;
        public GameObject ScarecrowPrefab;
        public GameObject FirewoodPrefab;
        public GameObject StonesPrefab;

        private static VillageBeautificationAssetConfig _cached;

        public static VillageBeautificationAssetConfig Load()
        {
            if (_cached == null)
            {
                _cached = Resources.Load<VillageBeautificationAssetConfig>(ResourcePath);
            }
            return _cached;
        }

        public GameObject GetHouseVariant(int index)
        {
            int mod = Mathf.Abs(index) % 3;
            if (mod == 0 && House01Prefab != null) return House01Prefab;
            if (mod == 1 && House02Prefab != null) return House02Prefab;
            if (mod == 2 && House03Prefab != null) return House03Prefab;
            return House01Prefab ?? House02Prefab ?? House03Prefab;
        }

        public GameObject GetPathVariant(int index)
        {
            int mod = Mathf.Abs(index) % 3;
            if (mod == 0 && Path01Prefab != null) return Path01Prefab;
            if (mod == 1 && Path02Prefab != null) return Path02Prefab;
            if (mod == 2 && Path03Prefab != null) return Path03Prefab;
            return StonePathTilePrefab ?? Path01Prefab ?? Path02Prefab ?? Path03Prefab;
        }

        /// <summary>
        /// Instantiates a 3D prefab normalized to an exact target world height (or max horizontal footprint),
        /// grounded flush onto worldPos.y, with optional solid box collider and shadow control.
        /// </summary>
        public static GameObject SpawnNormalizedByHeight(
            GameObject prefab,
            Transform parent,
            string instanceName,
            Vector3 worldPos,
            float yawDegrees,
            float targetHeight,
            bool addBoxCollider = true,
            bool castShadows = true,
            float ySink = 0.02f)
        {
            if (prefab == null) return null;

            GameObject wrapper = new GameObject(instanceName);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = worldPos;
            wrapper.transform.rotation = Quaternion.identity;

            GameObject child = Object.Instantiate(prefab, wrapper.transform);
            child.name = "Model";
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            // Strip any pre-existing colliders on decorative models so we control exact footprint
            Collider[] existingCols = child.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < existingCols.Length; i++)
            {
                if (existingCols[i] != null) Object.Destroy(existingCols[i]);
            }

            Renderer[] rends = child.GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                Bounds b = CalculateCombinedBounds(rends);
                if (b.size.y > 0.001f && targetHeight > 0.01f)
                {
                    float scale = targetHeight / b.size.y;
                    child.transform.localScale = Vector3.one * scale;
                    b = CalculateCombinedBounds(rends);
                }

                // Center horizontally on wrapper and ground bottom flush on terrain while unrotated
                Vector3 localCenter = wrapper.transform.InverseTransformPoint(b.center);
                float bottomDeltaY = (worldPos.y - ySink) - b.min.y;
                child.transform.localPosition += new Vector3(-localCenter.x, bottomDeltaY, -localCenter.z);

                if (!castShadows)
                {
                    for (int i = 0; i < rends.Length; i++)
                    {
                        if (rends[i] != null) rends[i].shadowCastingMode = ShadowCastingMode.Off;
                    }
                }

                if (addBoxCollider)
                {
                    Bounds finalB = CalculateCombinedBounds(rends);
                    BoxCollider box = wrapper.AddComponent<BoxCollider>();
                    box.center = wrapper.transform.InverseTransformPoint(finalB.center);
                    box.size = new Vector3(
                        Mathf.Max(0.25f, finalB.size.x * 0.88f),
                        Mathf.Max(0.25f, finalB.size.y * 0.94f),
                        Mathf.Max(0.25f, finalB.size.z * 0.88f));
                }
            }

            wrapper.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            return wrapper;
        }

        /// <summary>
        /// Instantiates a flat ground/path prefab scaled to an exact target horizontal span (max of X/Z),
        /// grounded flush on terrain with shadow casting disabled and zero trip colliders.
        /// </summary>
        public static GameObject SpawnFlatPropBySpan(
            GameObject prefab,
            Transform parent,
            string instanceName,
            Vector3 worldPos,
            float yawDegrees,
            float targetSpanXZ,
            float heightMultiplier = 0.65f,
            float yOffset = 0.015f)
        {
            if (prefab == null) return null;

            GameObject wrapper = new GameObject(instanceName);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = worldPos;
            wrapper.transform.rotation = Quaternion.identity;

            GameObject child = Object.Instantiate(prefab, wrapper.transform);
            child.name = "Model";
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            Collider[] existingCols = child.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < existingCols.Length; i++)
            {
                if (existingCols[i] != null) Object.Destroy(existingCols[i]);
            }

            Renderer[] rends = child.GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                Bounds b = CalculateCombinedBounds(rends);
                float maxHoriz = Mathf.Max(b.size.x, b.size.z);
                if (maxHoriz > 0.001f && targetSpanXZ > 0.05f)
                {
                    float scale = targetSpanXZ / maxHoriz;
                    child.transform.localScale = new Vector3(scale, scale * heightMultiplier, scale);
                    b = CalculateCombinedBounds(rends);
                }

                Vector3 localCenter = wrapper.transform.InverseTransformPoint(b.center);
                float bottomDeltaY = (worldPos.y + yOffset) - b.min.y;
                child.transform.localPosition += new Vector3(-localCenter.x, bottomDeltaY, -localCenter.z);

                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] != null) rends[i].shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            wrapper.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            return wrapper;
        }

        public static Bounds CalculateCombinedBounds(Renderer[] renderers)
        {
            Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
            bool hasAny = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (!hasAny)
                {
                    combined = r.bounds;
                    hasAny = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            return combined;
        }

        /// <summary>
        /// Checks whether worldPos (XZ) falls inside or too close to ANY building/structure footprint
        /// (Barn, Silo, Cottage, Merchant Shop, Production Machines, Coops, Animal Barns, etc.)
        /// so decorative props and hay bales NEVER spawn inside structures.
        /// </summary>
        public static bool IsPointInsideAnyBuilding(Vector3 worldPos, float padding = 1.0f, GameObject ignoreRoot = null)
        {
            if (IsInsideComponentBounds<FarmASU.Farming.RemovableStructure>(worldPos, padding, ignoreRoot)) return true;
            if (IsInsideComponentBounds<FarmASU.Farming.WorldStationInteractable>(worldPos, padding, ignoreRoot)) return true;
            if (IsInsideComponentBounds<FarmASU.Production.ProductionMachine>(worldPos, padding, ignoreRoot)) return true;

            GameObject cottage = GameObject.Find("Witchs_house");
            if (cottage != null && cottage != ignoreRoot && IsInsideObjectBoundsXZ(cottage, worldPos, padding))
            {
                return true;
            }

            return false;
        }

        public static bool TryGetObjectWorldBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            if (go == null) return false;
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(false);
            if (rends == null || rends.Length == 0) return false;
            bounds = CalculateCombinedBounds(rends);
            return bounds.size.sqrMagnitude > 0.001f;
        }

        private static bool IsInsideComponentBounds<T>(Vector3 worldPos, float padding, GameObject ignoreRoot) where T : Component
        {
            T[] list = Object.FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < list.Length; i++)
            {
                T item = list[i];
                if (item == null) continue;
                GameObject go = item.gameObject;
                if (go == ignoreRoot) continue;
                if (string.Equals(go.name, "Pointer", System.StringComparison.OrdinalIgnoreCase)) continue;
                if (go.name.StartsWith("BuildGhost_")) continue;

                // Ignore tiny fences/paths when checking building interiors
                if (item is FarmASU.Farming.RemovableStructure rem)
                {
                    string id = rem.StructureId;
                    if (id == "wood_fence" || id == "fence_post_single" || id == "corner_post" ||
                        id == "fence_gate_wood" || id == "fence_gate" || id == "stone_path_tile" || id == "stone_path")
                    {
                        continue;
                    }
                }

                if (IsInsideObjectBoundsXZ(go, worldPos, padding))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsInsideObjectBoundsXZ(GameObject go, Vector3 worldPos, float padding)
        {
            if (!TryGetObjectWorldBounds(go, out Bounds b)) return false;
            return worldPos.x >= (b.min.x - padding) && worldPos.x <= (b.max.x + padding) &&
                   worldPos.z >= (b.min.z - padding) && worldPos.z <= (b.max.z + padding);
        }
    }
}
