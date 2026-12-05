using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarmASU.Farming
{
    public enum ModularGridLayer
    {
        Fence = 0,
        Path = 1
    }

    /// <summary>
    /// Lightweight spatial registry for 2.0m modular grid items (stone paths & fences)
    /// to prevent overlapping duplicates on the same grid cell.
    /// </summary>
    public class ModularGridOccupant : MonoBehaviour
    {
        public const float ModularGridStep = 2.0f;

        private static readonly HashSet<ModularGridOccupant> ActiveOccupants = new HashSet<ModularGridOccupant>();

        [SerializeField] private ModularGridLayer _layer = ModularGridLayer.Path;
        [SerializeField] private Vector2Int _gridCoord;

        public ModularGridLayer Layer => _layer;
        public Vector2Int GridCoord => _gridCoord;

        public static Vector2Int WorldToGrid(Vector3 worldPos)
        {
            return new Vector2Int(
                Mathf.RoundToInt(worldPos.x / ModularGridStep),
                Mathf.RoundToInt(worldPos.z / ModularGridStep));
        }

        public static Vector3 GridToWorld(Vector2Int coord, float y = 0f)
        {
            return new Vector3(coord.x * ModularGridStep, y, coord.y * ModularGridStep);
        }

        public static bool IsCellOccupied(ModularGridLayer layer, Vector3 worldPos)
        {
            Vector2Int target = WorldToGrid(worldPos);
            foreach (ModularGridOccupant occ in ActiveOccupants)
            {
                if (occ != null && occ._layer == layer && occ._gridCoord == target)
                {
                    return true;
                }
            }
            return false;
        }

        public void Configure(ModularGridLayer layer)
        {
            _layer = layer;
            _gridCoord = WorldToGrid(transform.position);
        }

        private void OnEnable()
        {
            _gridCoord = WorldToGrid(transform.position);
            ActiveOccupants.Add(this);
        }

        private void OnDisable()
        {
            ActiveOccupants.Remove(this);
        }
    }

    /// <summary>
    /// Professional 4-way auto-connecting modular fence node on a 2.0m world grid.
    /// - Fence posts ('fence_post_single') automatically extend matching 1.0m rustic wooden half-rails
    ///   toward every adjacent North/South/East/West fence post or aligned fence gate, forming seamless
    ///   straight rows, 90° L-corners, T-junctions, and + intersections with zero gaps or overlap.
    /// - Fence gates ('fence_gate_wood') connect along their hinge axis (X or Z) without blocking the doorway.
    /// - When a post is removed ([X]), neighboring posts immediately retract their connecting rails.
    /// </summary>
    public class ModularFenceNode : MonoBehaviour
    {
        public const float GridStep = ModularGridOccupant.ModularGridStep; // 2.0m

        private static readonly HashSet<ModularFenceNode> ActiveNodes = new HashSet<ModularFenceNode>();
        private static readonly Vector2Int[] CardinalDirs =
        {
            new Vector2Int(0, 1),   // 0: North (+Z)
            new Vector2Int(0, -1),  // 1: South (-Z)
            new Vector2Int(1, 0),   // 2: East (+X)
            new Vector2Int(-1, 0)   // 3: West (-X)
        };

        [SerializeField] private bool _isGate;
        [SerializeField] private Vector2Int _gridCoord;

        private readonly GameObject[] _armObjects = new GameObject[4];
        private Material _woodRailMaterial;

        public bool IsGate => _isGate;
        public Vector2Int GridCoord => _gridCoord;

        public bool HasConnection(int dirIndex)
        {
            if (dirIndex < 0 || dirIndex >= 4) return false;
            return _armObjects[dirIndex] != null && _armObjects[dirIndex].activeSelf;
        }

        public int ActiveConnectionCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (HasConnection(i)) count++;
                }
                return count;
            }
        }

        public void Configure(bool isGate)
        {
            _isGate = isGate;
            _gridCoord = ModularGridOccupant.WorldToGrid(transform.position);
            EnsureOccupantComponent();
            RefreshSelfAndNeighbors();
        }

        private void OnEnable()
        {
            _gridCoord = ModularGridOccupant.WorldToGrid(transform.position);
            EnsureOccupantComponent();
            ActiveNodes.Add(this);
            RefreshSelfAndNeighbors();
        }

        private void Start()
        {
            _gridCoord = ModularGridOccupant.WorldToGrid(transform.position);
            RefreshSelfAndNeighbors();
        }

        private void OnDisable()
        {
            ActiveNodes.Remove(this);
            RefreshCardinalNeighborsOnly();
        }

        private void EnsureOccupantComponent()
        {
            ModularGridOccupant occ = GetComponent<ModularGridOccupant>();
            if (occ == null) occ = gameObject.AddComponent<ModularGridOccupant>();
            occ.Configure(ModularGridLayer.Fence);
        }

        /// <summary>
        /// Checks whether this node allows a rail connection arriving from the given world direction vector.
        /// Posts connect on all 4 sides; Gates connect only along their frame's left/right axis (never across doorway).
        /// </summary>
        public bool AcceptsConnectionFromDirection(Vector2Int incomingStep)
        {
            if (!_isGate) return true;

            // Gate model spans along its local X axis (width = 2.0m).
            // Determine whether its local X axis aligns closer to World X (East/West) or World Z (North/South).
            Vector3 right = transform.right;
            bool gateRunsEastWest = Mathf.Abs(right.x) >= Mathf.Abs(right.z);
            return gateRunsEastWest ? incomingStep.x != 0 : incomingStep.y != 0;
        }

        public void RefreshSelfAndNeighbors()
        {
            RefreshOwnRails();
            RefreshCardinalNeighborsOnly();
        }

        private void RefreshCardinalNeighborsOnly()
        {
            for (int i = 0; i < 4; i++)
            {
                ModularFenceNode neighbor = FindNodeAt(_gridCoord + CardinalDirs[i]);
                if (neighbor != null)
                {
                    neighbor.RefreshOwnRails();
                }
            }
        }

        public void RefreshOwnRails()
        {
            // Gates have their own 2.0m frame & hinged doors; posts extend 1.0m half-rails to meet them!
            if (_isGate)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (_armObjects[i] != null) _armObjects[i].SetActive(false);
                }
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector2Int dir = CardinalDirs[i];
                ModularFenceNode neighbor = FindNodeAt(_gridCoord + dir);
                bool shouldConnect = neighbor != null && neighbor.AcceptsConnectionFromDirection(-dir);

                if (shouldConnect)
                {
                    EnsureArmBuilt(i, dir);
                    if (_armObjects[i] != null) _armObjects[i].SetActive(true);
                }
                else if (_armObjects[i] != null)
                {
                    _armObjects[i].SetActive(false);
                }
            }
        }

        private void EnsureArmBuilt(int dirIndex, Vector2Int worldDir)
        {
            if (_armObjects[dirIndex] != null) return;

            ResolveRailMaterial();

            GameObject arm = new GameObject($"FenceRailArm_{dirIndex}");
            arm.transform.SetParent(transform, false);

            // Place arm in world cardinal direction regardless of post's local Y rotation
            Vector3 worldForward = new Vector3(worldDir.x, 0f, worldDir.y).normalized;
            Vector3 localForward = transform.InverseTransformDirection(worldForward);
            arm.transform.localPosition = Vector3.zero;
            arm.transform.localRotation = Quaternion.LookRotation(localForward, Vector3.up);

            float halfSpan = GridStep * 0.5f; // 1.0m -> meets adjacent post's 1.0m arm or gate edge cleanly!

            // Two horizontal wooden rails matching the 1.24m rustic post height (upper & lower rail)
            CreateRailPlank(arm.transform, "TopRail", new Vector3(0f, 0.92f, halfSpan * 0.5f), new Vector3(0.09f, 0.13f, halfSpan + 0.04f));
            CreateRailPlank(arm.transform, "BottomRail", new Vector3(0f, 0.44f, halfSpan * 0.5f), new Vector3(0.09f, 0.13f, halfSpan + 0.04f));

            // Solid fence barrier collider along this half-segment
            BoxCollider col = arm.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, halfSpan * 0.5f);
            col.size = new Vector3(0.22f, 1.24f, halfSpan);

            _armObjects[dirIndex] = arm;
        }

        private void CreateRailPlank(Transform parent, string name, Vector3 localPos, Vector3 localScale)
        {
            GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plank.name = name;
            plank.transform.SetParent(parent, false);
            plank.transform.localPosition = localPos;
            plank.transform.localScale = localScale;

            Collider primCol = plank.GetComponent<Collider>();
            if (primCol != null)
            {
                if (Application.isPlaying) Destroy(primCol);
                else DestroyImmediate(primCol);
            }

            Renderer r = plank.GetComponent<Renderer>();
            if (r != null && _woodRailMaterial != null)
            {
                r.sharedMaterial = _woodRailMaterial;
            }
        }

        private void ResolveRailMaterial()
        {
            if (_woodRailMaterial != null) return;

            // Borrow the exact wood texture material from the fence post mesh itself for seamless visual matching!
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null || rends[i].sharedMaterial == null) continue;
                if (rends[i].gameObject.name.Contains("Rail")) continue;
                _woodRailMaterial = rends[i].sharedMaterial;
                return;
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _woodRailMaterial = new Material(urpLit);
            Color woodFallback = new Color32(126, 86, 52, 255);
            if (_woodRailMaterial.HasProperty("_BaseColor")) _woodRailMaterial.SetColor("_BaseColor", woodFallback);
            else _woodRailMaterial.color = woodFallback;
        }

        private static ModularFenceNode FindNodeAt(Vector2Int coord)
        {
            foreach (ModularFenceNode node in ActiveNodes)
            {
                if (node != null && node._gridCoord == coord)
                {
                    return node;
                }
            }
            return null;
        }

        /// <summary>
        /// Computes a clean straight cardinal line of snapped grid positions from startPos to endPos
        /// (locks to X or Z axis, capped at maxLength tiles) for Click-and-Drag row placement.
        /// </summary>
        public static List<Vector3> BuildCardinalGridLine(Vector3 startWorldPos, Vector3 endWorldPos, float gridStep, int maxLength = 16)
        {
            List<Vector3> points = new List<Vector3>();
            float step = Mathf.Max(0.25f, gridStep);
            int limit = Mathf.Clamp(maxLength, 1, 32);

            int sx = Mathf.RoundToInt(startWorldPos.x / step);
            int sz = Mathf.RoundToInt(startWorldPos.z / step);
            int ex = Mathf.RoundToInt(endWorldPos.x / step);
            int ez = Mathf.RoundToInt(endWorldPos.z / step);

            int dx = ex - sx;
            int dz = ez - sz;

            int stepX = 0;
            int stepZ = 0;
            int count;

            if (Mathf.Abs(dx) >= Mathf.Abs(dz))
            {
                stepX = dx >= 0 ? 1 : -1;
                count = Mathf.Min(Mathf.Abs(dx) + 1, limit);
            }
            else
            {
                stepZ = dz >= 0 ? 1 : -1;
                count = Mathf.Min(Mathf.Abs(dz) + 1, limit);
            }

            for (int i = 0; i < count; i++)
            {
                float wx = (sx + stepX * i) * step;
                float wz = (sz + stepZ * i) * step;
                points.Add(new Vector3(wx, startWorldPos.y, wz));
            }

            return points;
        }
    }
}
