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
    /// Unified world square-grid math (1.50m x 1.50m cells matching FarmSoilPlot.PlotGridStep):
    /// - Cells (soil plots & stone paths) sit at integer centers: (ix * 1.5, iz * 1.5)
    /// - Edges (fences & fence gates) sit on the exact borders between cells:
    ///     * Horizontal edge (along X): (ix * 1.5, (iz + 0.5) * 1.5)
    ///     * Vertical edge   (along Z): ((ix + 0.5) * 1.5, iz * 1.5)
    /// - Corners (single fence posts) sit on exact square vertices: ((ix + 0.5) * 1.5, (iz + 0.5) * 1.5)
    /// Guarantees 0.00m alignment between soil plots, stone paths, fences, 90-degree corners, and fence gates!
    /// </summary>
    public static class WorldSquareGrid
    {
        public const float CellSize = FarmSoilPlot.PlotGridStep; // 1.50m
        public const float HalfCell = CellSize * 0.5f;           // 0.75m

        public static Vector3 SnapToCellCenter(Vector3 worldPos)
        {
            float sx = Mathf.Round(worldPos.x / CellSize) * CellSize;
            float sz = Mathf.Round(worldPos.z / CellSize) * CellSize;
            return new Vector3(sx, worldPos.y, sz);
        }

        public static Vector3 SnapToCornerVertex(Vector3 worldPos)
        {
            int cx = Mathf.RoundToInt((worldPos.x - HalfCell) / CellSize);
            int cz = Mathf.RoundToInt((worldPos.z - HalfCell) / CellSize);
            return new Vector3((cx + 0.5f) * CellSize, worldPos.y, (cz + 0.5f) * CellSize);
        }

        /// <summary>
        /// Snaps worldPos to the nearest 1.50m square edge (the exact border of a FarmSoilPlot square).
        /// orientationOverride: 0 = auto nearest edge, 1 = force horizontal (X) edge, 2 = force vertical (Z) edge.
        /// </summary>
        public static void SnapToNearestEdge(
            Vector3 worldPos,
            bool spansLocalX,
            out Vector3 edgeCenter,
            out float edgeYawDegrees,
            out bool isHorizontalEdge,
            int orientationOverride = 0)
        {
            int ix = Mathf.RoundToInt(worldPos.x / CellSize);
            int iz = Mathf.RoundToInt(worldPos.z / CellSize);
            float cx = ix * CellSize;
            float cz = iz * CellSize;
            float lx = worldPos.x - cx;
            float lz = worldPos.z - cz;

            if (orientationOverride == 1)
            {
                isHorizontalEdge = true;
            }
            else if (orientationOverride == 2)
            {
                isHorizontalEdge = false;
            }
            else
            {
                isHorizontalEdge = Mathf.Abs(lz) >= Mathf.Abs(lx);
            }

            if (isHorizontalEdge)
            {
                int edgeZIdx = Mathf.RoundToInt((worldPos.z - HalfCell) / CellSize);
                float edgeZ = (edgeZIdx + 0.5f) * CellSize;
                edgeCenter = new Vector3(cx, worldPos.y, edgeZ);
                edgeYawDegrees = spansLocalX ? 0f : 90f;
            }
            else
            {
                int edgeXIdx = Mathf.RoundToInt((worldPos.x - HalfCell) / CellSize);
                float edgeX = (edgeXIdx + 0.5f) * CellSize;
                edgeCenter = new Vector3(edgeX, worldPos.y, cz);
                edgeYawDegrees = spansLocalX ? 90f : 0f;
            }
        }

        /// <summary>
        /// Builds a straight row of consecutive 1.50m square-edge centers from startEdgeCenter toward cursorWorldPos.
        /// Supports dragging straight along the starting border OR turning 90 degrees cleanly at the corner vertex!
        /// </summary>
        public static List<Vector3> BuildEdgeRow(
            Vector3 startEdgeCenter,
            bool startIsHorizontal,
            Vector3 cursorWorldPos,
            int maxLength,
            out bool rowIsHorizontal)
        {
            List<Vector3> pts = new List<Vector3>();
            int limit = Mathf.Clamp(maxLength, 1, 24);

            float dx = cursorWorldPos.x - startEdgeCenter.x;
            float dz = cursorWorldPos.z - startEdgeCenter.z;

            // Stay along starting edge axis unless cursor clearly pulls perpendicular past half a cell
            if (startIsHorizontal)
            {
                if (Mathf.Abs(dz) > Mathf.Abs(dx) + HalfCell * 0.85f)
                {
                    // Pivot 90 deg at the nearest corner vertex of the starting horizontal edge!
                    rowIsHorizontal = false;
                    float cornerX = startEdgeCenter.x + (dx >= 0f ? HalfCell : -HalfCell);
                    float cornerZ = startEdgeCenter.z;
                    float stepZ = dz >= 0f ? CellSize : -CellSize;
                    int count = Mathf.Clamp(Mathf.FloorToInt(Mathf.Abs(dz) / CellSize) + 1, 1, limit);
                    for (int i = 0; i < count; i++)
                    {
                        pts.Add(new Vector3(cornerX, startEdgeCenter.y, cornerZ + stepZ * (i + 0.5f)));
                    }
                    return pts;
                }

                rowIsHorizontal = true;
                int steps = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(dx) / CellSize), 0, limit - 1);
                float dir = dx >= 0f ? 1f : -1f;
                for (int i = 0; i <= steps; i++)
                {
                    pts.Add(new Vector3(startEdgeCenter.x + dir * i * CellSize, startEdgeCenter.y, startEdgeCenter.z));
                }
                return pts;
            }
            else
            {
                if (Mathf.Abs(dx) > Mathf.Abs(dz) + HalfCell * 0.85f)
                {
                    // Pivot 90 deg at the nearest corner vertex of the starting vertical edge!
                    rowIsHorizontal = true;
                    float cornerX = startEdgeCenter.x;
                    float cornerZ = startEdgeCenter.z + (dz >= 0f ? HalfCell : -HalfCell);
                    float stepX = dx >= 0f ? CellSize : -CellSize;
                    int count = Mathf.Clamp(Mathf.FloorToInt(Mathf.Abs(dx) / CellSize) + 1, 1, limit);
                    for (int i = 0; i < count; i++)
                    {
                        pts.Add(new Vector3(cornerX + stepX * (i + 0.5f), startEdgeCenter.y, cornerZ));
                    }
                    return pts;
                }

                rowIsHorizontal = false;
                int steps = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(dz) / CellSize), 0, limit - 1);
                float dir = dz >= 0f ? 1f : -1f;
                for (int i = 0; i <= steps; i++)
                {
                    pts.Add(new Vector3(startEdgeCenter.x, startEdgeCenter.y, startEdgeCenter.z + dir * i * CellSize));
                }
                return pts;
            }
        }
    }

    /// <summary>
    /// Lightweight spatial registry for 1.50m unified world square-grid items (stone paths on cells,
    /// single fence posts on square corners) to prevent overlapping duplicates.
    /// </summary>
    public class ModularGridOccupant : MonoBehaviour
    {
        public const float ModularGridStep = WorldSquareGrid.CellSize; // 1.50m (exact match with FarmSoilPlot!)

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

        public static Vector2Int WorldToGridForLayer(ModularGridLayer layer, Vector3 worldPos)
        {
            if (layer == ModularGridLayer.Fence)
            {
                return new Vector2Int(
                    Mathf.RoundToInt((worldPos.x - WorldSquareGrid.HalfCell) / ModularGridStep),
                    Mathf.RoundToInt((worldPos.z - WorldSquareGrid.HalfCell) / ModularGridStep));
            }
            return WorldToGrid(worldPos);
        }

        public static Vector3 GridToWorld(Vector2Int coord, float y = 0f)
        {
            return new Vector3(coord.x * ModularGridStep, y, coord.y * ModularGridStep);
        }

        public static bool IsCellOccupied(ModularGridLayer layer, Vector3 worldPos)
        {
            Vector2Int target = WorldToGridForLayer(layer, worldPos);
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
            _gridCoord = WorldToGridForLayer(layer, transform.position);
        }

        private void OnEnable()
        {
            _gridCoord = WorldToGridForLayer(_layer, transform.position);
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
        [SerializeField] private bool _isGateCornerConnector;
        [SerializeField] private Vector2Int _gridCoord;

        private readonly GameObject[] _armObjects = new GameObject[4];
        private Material _woodRailMaterial;

        public bool IsGate => _isGate;
        public bool IsGateCornerConnector => _isGateCornerConnector;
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
            _isGateCornerConnector = false;
            _gridCoord = ModularGridOccupant.WorldToGridForLayer(ModularGridLayer.Fence, transform.position);
            EnsureOccupantComponent();
            RefreshSelfAndNeighbors();
        }

        public void ConfigureAsGateCorner(Vector2Int cornerCoord)
        {
            _isGate = false;
            _isGateCornerConnector = true;
            _gridCoord = cornerCoord;
            RefreshSelfAndNeighbors();
        }

        private void OnEnable()
        {
            if (!_isGateCornerConnector)
            {
                _gridCoord = ModularGridOccupant.WorldToGridForLayer(ModularGridLayer.Fence, transform.position);
                EnsureOccupantComponent();
            }
            ActiveNodes.Add(this);
            RefreshSelfAndNeighbors();
        }

        private void Start()
        {
            if (!_isGateCornerConnector)
            {
                _gridCoord = ModularGridOccupant.WorldToGridForLayer(ModularGridLayer.Fence, transform.position);
            }
            RefreshSelfAndNeighbors();
        }

        private void OnDisable()
        {
            ActiveNodes.Remove(this);
            RefreshAllActiveNodes();
        }

        public static void RefreshAllActiveNodes()
        {
            foreach (ModularFenceNode node in ActiveNodes)
            {
                if (node != null)
                {
                    node.RefreshOwnRails();
                }
            }
        }

        /// <summary>
        /// Attaches two scale-compensated corner connector nodes directly to a 1.50m fence gate's left & right
        /// wooden posts so adjacent single fence posts ('fence_post_single') connect seamlessly on ALL outer sides
        /// while the doorway between the gate's two posts ALWAYS remains 100% open (zero floating half-rails!).
        /// </summary>
        public static void AttachGateCornerConnectors(GameObject gateRoot, FenceSegmentEndpoints gateSeg)
        {
            if (gateRoot == null || gateSeg == null) return;

            Vector3 cornerA = WorldSquareGrid.SnapToCornerVertex(gateSeg.CenterXZ - gateSeg.SpanAxisXZ * WorldSquareGrid.HalfCell);
            Vector3 cornerB = WorldSquareGrid.SnapToCornerVertex(gateSeg.CenterXZ + gateSeg.SpanAxisXZ * WorldSquareGrid.HalfCell);
            cornerA.y = gateRoot.transform.position.y;
            cornerB.y = gateRoot.transform.position.y;

            Vector2Int coordA = ModularGridOccupant.WorldToGridForLayer(ModularGridLayer.Fence, cornerA);
            Vector2Int coordB = ModularGridOccupant.WorldToGridForLayer(ModularGridLayer.Fence, cornerB);
            gateSeg.SetGateCornerCoords(coordA, coordB);

            SpawnOrUpdateGateCornerChild(gateRoot, "GateCornerConnector_A", cornerA, coordA);
            SpawnOrUpdateGateCornerChild(gateRoot, "GateCornerConnector_B", cornerB, coordB);

            RefreshAllActiveNodes();
        }

        private static void SpawnOrUpdateGateCornerChild(GameObject gateRoot, string childName, Vector3 worldCornerPos, Vector2Int cornerCoord)
        {
            Transform existing = gateRoot.transform.Find(childName);
            GameObject child = existing != null ? existing.gameObject : new GameObject(childName);
            child.transform.SetParent(gateRoot.transform, false);
            child.transform.position = worldCornerPos;
            child.transform.localRotation = Quaternion.identity;

            // Compensate parent localScale along parent's own axes so lossyScale is exact (1, 1, 1) at ANY gate yaw (0° or 90°)!
            Vector3 pScale = gateRoot.transform.localScale;
            child.transform.localScale = new Vector3(
                Mathf.Abs(pScale.x) > 0.001f ? 1f / pScale.x : 1f,
                Mathf.Abs(pScale.y) > 0.001f ? 1f / pScale.y : 1f,
                Mathf.Abs(pScale.z) > 0.001f ? 1f / pScale.z : 1f);

            ModularFenceNode node = child.GetComponent<ModularFenceNode>();
            if (node == null) node = child.AddComponent<ModularFenceNode>();
            node.ConfigureAsGateCorner(cornerCoord);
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
            // Legacy center gate nodes never draw arms
            if (_isGate)
            {
                HideAllArms();
                return;
            }

            // If a standalone single fence post already occupies this gate's corner vertex, let the post draw the rails
            // (prevents duplicate overlapping rails while waking up automatically if the post is later removed!).
            if (_isGateCornerConnector && HasStandalonePostAt(_gridCoord))
            {
                HideAllArms();
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector2Int dir = CardinalDirs[i];
                Vector2Int targetCoord = _gridCoord + dir;

                // Never draw a rail across ANY fence gate doorway!
                if (FenceSegmentEndpoints.IsEdgeBlockedByAnyGate(_gridCoord, targetCoord))
                {
                    if (_armObjects[i] != null) _armObjects[i].SetActive(false);
                    continue;
                }

                ModularFenceNode neighbor = FindNodeAt(targetCoord);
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

        private void HideAllArms()
        {
            for (int i = 0; i < 4; i++)
            {
                if (_armObjects[i] != null) _armObjects[i].SetActive(false);
            }
        }

        private static bool HasStandalonePostAt(Vector2Int coord)
        {
            foreach (ModularFenceNode node in ActiveNodes)
            {
                if (node != null && !node._isGate && !node._isGateCornerConnector && node._gridCoord == coord)
                {
                    return true;
                }
            }
            return false;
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

            // Borrow the exact wood texture material from the fence post (or parent gate) mesh itself for seamless visual matching!
            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            if ((rends == null || rends.Length == 0) && transform.parent != null)
            {
                rends = transform.parent.GetComponentsInChildren<Renderer>(true);
            }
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

            int dx = Mathf.RoundToInt((endWorldPos.x - startWorldPos.x) / step);
            int dz = Mathf.RoundToInt((endWorldPos.z - startWorldPos.z) / step);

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
                float wx = startWorldPos.x + (stepX * i) * step;
                float wz = startWorldPos.z + (stepZ * i) * step;
                points.Add(new Vector3(wx, startWorldPos.y, wz));
            }

            return points;
        }
    }

    /// <summary>
    /// Tracks the two world-space horizontal endpoints (EndpointA, EndpointB) of any placed
    /// multi-post fence panel ('wood_fence') or hinged fence gate ('fence_gate_wood').
    /// Enables exact magnetic endpoint snapping for:
    /// - Straight end-to-end fence rows (0.00m gap)
    /// - 90-degree vertical/horizontal L-corners and T-junctions
    /// - Seamless Fence <-> Fence Gate <-> Fence connections!
    /// </summary>
    public class FenceSegmentEndpoints : MonoBehaviour
    {
        private static readonly HashSet<FenceSegmentEndpoints> ActiveSegments = new HashSet<FenceSegmentEndpoints>();

        [SerializeField] private float _segmentLength = 2.0f;
        [SerializeField] private bool _spansLocalX = true;
        [SerializeField] private bool _isGate;
        [SerializeField] private Vector3 _localBoundsCenterXZ = Vector3.zero;
        [SerializeField] private bool _hasSliceBounds;
        [SerializeField] private float _sliceLocalMin;
        [SerializeField] private float _sliceLocalMax;

        public bool HasGateCorners { get; private set; }
        public Vector2Int GateCornerA { get; private set; }
        public Vector2Int GateCornerB { get; private set; }

        public float SegmentLength => Mathf.Max(0.5f, _segmentLength);
        public bool SpansLocalX => _spansLocalX;
        public bool IsGate => _isGate;
        public bool HasSliceBounds => _hasSliceBounds;
        public float SliceLocalMin => _sliceLocalMin;
        public float SliceLocalMax => _sliceLocalMax;

        public void SetGateCornerCoords(Vector2Int cornerA, Vector2Int cornerB)
        {
            HasGateCorners = true;
            GateCornerA = cornerA;
            GateCornerB = cornerB;
        }

        public static bool IsEdgeBlockedByAnyGate(Vector2Int c1, Vector2Int c2)
        {
            foreach (FenceSegmentEndpoints seg in ActiveSegments)
            {
                if (seg == null || !seg._isGate || !seg.HasGateCorners) continue;
                if ((seg.GateCornerA == c1 && seg.GateCornerB == c2) ||
                    (seg.GateCornerA == c2 && seg.GateCornerB == c1))
                {
                    return true;
                }
            }
            return false;
        }

        public void SetSliceMetadata(float localMin, float localMax)
        {
            _hasSliceBounds = true;
            _sliceLocalMin = localMin;
            _sliceLocalMax = localMax;
        }

        public Vector3 SpanAxisXZ
        {
            get
            {
                Vector3 raw = _spansLocalX ? transform.right : transform.forward;
                raw.y = 0f;
                return raw.sqrMagnitude > 0.001f ? raw.normalized : Vector3.right;
            }
        }

        public Vector3 CenterXZ
        {
            get
            {
                Vector3 worldCenter = transform.TransformPoint(_localBoundsCenterXZ);
                return new Vector3(worldCenter.x, 0f, worldCenter.z);
            }
        }

        // Inset by 0.04m on each end so corner posts visibly interlock with zero grass gap
        private float EffectiveHalfLength => Mathf.Max(0.2f, SegmentLength * 0.5f - 0.04f);

        public Vector3 EndpointA => CenterXZ - SpanAxisXZ * EffectiveHalfLength;
        public Vector3 EndpointB => CenterXZ + SpanAxisXZ * EffectiveHalfLength;

        public void Configure(float segmentLength, bool spansLocalX, bool isGate)
        {
            _segmentLength = Mathf.Max(0.5f, segmentLength);
            _spansLocalX = spansLocalX;
            _isGate = isGate;
            _localBoundsCenterXZ = Vector3.zero;
        }

        public void AutoMeasureFromRenderers(bool isGate)
        {
            _isGate = isGate;
            _localBoundsCenterXZ = Vector3.zero;
            Quaternion savedRot = transform.rotation;
            transform.rotation = Quaternion.identity;

            Renderer[] rends = GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                {
                    if (rends[i] != null) b.Encapsulate(rends[i].bounds);
                }

                float sx = b.size.x;
                float sz = b.size.z;
                _spansLocalX = sx >= sz;
                _segmentLength = Mathf.Max(0.5f, Mathf.Max(sx, sz));
                Vector3 localCenter = transform.InverseTransformPoint(b.center);
                _localBoundsCenterXZ = new Vector3(localCenter.x, 0f, localCenter.z);
            }

            transform.rotation = savedRot;
        }

        private void OnEnable()
        {
            ActiveSegments.Add(this);
        }

        private void OnDisable()
        {
            ActiveSegments.Remove(this);
            if (_isGate)
            {
                ModularFenceNode.RefreshAllActiveNodes();
            }
        }

        /// <summary>
        /// Magnetically snaps a candidate fence panel or fence gate (centered at rawHitPos with ghostAxisXZ and ghostLength)
        /// onto the nearest endpoint of any existing fence panel or gate within magnetRadius.
        /// Works seamlessly for straight continuations, 90-degree L-corners, and Gate <-> Fence joins!
        /// </summary>
        public static bool TrySnapToNearestEndpoint(
            Vector3 rawHitPos,
            Vector3 ghostAxisXZ,
            float ghostLength,
            float magnetRadius,
            out Vector3 snappedCenter,
            out Vector3 matchedAnchorEndpoint)
        {
            snappedCenter = rawHitPos;
            matchedAnchorEndpoint = Vector3.zero;

            Vector3 axis = new Vector3(ghostAxisXZ.x, 0f, ghostAxisXZ.z);
            if (axis.sqrMagnitude < 0.001f) axis = Vector3.right;
            axis.Normalize();

            float halfL = Mathf.Max(0.2f, ghostLength * 0.5f - 0.04f);
            Vector3 rawXZ = new Vector3(rawHitPos.x, 0f, rawHitPos.z);
            Vector3 gA = rawXZ - axis * halfL;
            Vector3 gB = rawXZ + axis * halfL;

            float bestDist = magnetRadius;
            bool found = false;
            Vector3 bestCenter = rawXZ;
            Vector3 bestAnchor = Vector3.zero;

            foreach (FenceSegmentEndpoints seg in ActiveSegments)
            {
                if (seg == null) continue;

                Vector3 tA = seg.EndpointA;
                Vector3 tB = seg.EndpointB;

                // Test all 4 endpoint-to-endpoint pairings (straight OR 90-degree corner!)
                EvaluatePair(gA, tA, +1f, axis, halfL, ref bestDist, ref found, ref bestCenter, ref bestAnchor);
                EvaluatePair(gA, tB, +1f, axis, halfL, ref bestDist, ref found, ref bestCenter, ref bestAnchor);
                EvaluatePair(gB, tA, -1f, axis, halfL, ref bestDist, ref found, ref bestCenter, ref bestAnchor);
                EvaluatePair(gB, tB, -1f, axis, halfL, ref bestDist, ref found, ref bestCenter, ref bestAnchor);
            }

            if (found)
            {
                snappedCenter = new Vector3(bestCenter.x, rawHitPos.y, bestCenter.z);
                matchedAnchorEndpoint = new Vector3(bestAnchor.x, rawHitPos.y, bestAnchor.z);
            }
            return found;
        }

        private static void EvaluatePair(
            Vector3 ghostEnd,
            Vector3 targetEnd,
            float centerDirSign,
            Vector3 ghostAxis,
            float ghostHalfLen,
            ref float bestDist,
            ref bool found,
            ref Vector3 bestCenter,
            ref Vector3 bestAnchor)
        {
            float d = Vector3.Distance(ghostEnd, targetEnd);
            if (d < bestDist)
            {
                bestDist = d;
                found = true;
                bestAnchor = targetEnd;
                bestCenter = targetEnd + ghostAxis * (centerDirSign * ghostHalfLen);
            }
        }

        /// <summary>
        /// Checks if another segment already occupies the exact same center and orientation (prevents duplicate stacking,
        /// while allowing 90-degree corners, T-junctions, gates right next to fence ends, AND gates placed inline onto an existing fence!).
        /// </summary>
        public static bool IsDuplicateSegment(Vector3 centerPos, Vector3 axisXZ, bool isGateCandidate = false)
        {
            Vector3 cXZ = new Vector3(centerPos.x, 0f, centerPos.z);
            Vector3 aNorm = new Vector3(axisXZ.x, 0f, axisXZ.z);
            if (aNorm.sqrMagnitude < 0.001f) aNorm = Vector3.right;
            aNorm.Normalize();

            foreach (FenceSegmentEndpoints seg in ActiveSegments)
            {
                if (seg == null) continue;
                // A gate may be placed directly onto an existing fence (it will carve a doorway automatically!);
                // only block placing a gate directly on top of another gate.
                if (isGateCandidate && !seg.IsGate) continue;

                float dist = Vector3.Distance(cXZ, seg.CenterXZ);
                float parallelDot = Mathf.Abs(Vector3.Dot(aNorm, seg.SpanAxisXZ));
                if (dist < 0.45f && parallelDot > 0.85f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// When aiming a fence gate onto any existing fence panel, snaps the gate smoothly onto that fence's
        /// centerline and auto-aligns its yaw parallel to the fence so the player can cut a doorway anywhere!
        /// </summary>
        public static bool TrySnapGateInline(
            Vector3 rawHitPos,
            bool gateSpansLocalX,
            float maxPerpDist,
            out Vector3 snappedCenter,
            out float alignedYawDegrees)
        {
            snappedCenter = rawHitPos;
            alignedYawDegrees = 0f;

            Vector3 rawXZ = new Vector3(rawHitPos.x, 0f, rawHitPos.z);
            float bestPerp = maxPerpDist;
            FenceSegmentEndpoints bestSeg = null;
            Vector3 bestProjXZ = rawXZ;

            foreach (FenceSegmentEndpoints seg in ActiveSegments)
            {
                if (seg == null || seg.IsGate) continue;

                Vector3 c = seg.CenterXZ;
                Vector3 u = seg.SpanAxisXZ;
                Vector3 d = rawXZ - c;
                float along = Vector3.Dot(d, u);
                float halfL = seg.SegmentLength * 0.5f;

                if (Mathf.Abs(along) > halfL + 0.08f) continue;

                Vector3 proj = c + u * Mathf.Clamp(along, -halfL, halfL);
                float perpDist = Vector3.Distance(rawXZ, proj);
                if (perpDist < bestPerp)
                {
                    bestPerp = perpDist;
                    bestSeg = seg;
                    bestProjXZ = proj;
                }
            }

            if (bestSeg == null) return false;

            snappedCenter = new Vector3(bestProjXZ.x, rawHitPos.y, bestProjXZ.z);
            Vector3 axis = bestSeg.SpanAxisXZ;
            float yaw = gateSpansLocalX
                ? Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg
                : Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
            yaw = Mathf.Repeat(yaw, 360f);
            // Keep clean 90-degree increments when the fence is cardinal
            float nearest90 = Mathf.Round(yaw / 90f) * 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, nearest90)) < 2f)
            {
                yaw = Mathf.Repeat(nearest90, 360f);
            }
            alignedYawDegrees = yaw;
            return true;
        }

        /// <summary>
        /// Automatically carves an exact walkable doorway opening through any overlapping wood_fence panels
        /// (splitting them cleanly into left/right pieces right at the gate posts!) and removes any single
        /// ModularFenceNode posts obstructing the gate doorway.
        /// </summary>
        public static int CarveOpeningForGate(FenceSegmentEndpoints gateSeg)
        {
            if (gateSeg == null) return 0;

            Vector3 gateC = gateSeg.CenterXZ;
            Vector3 gateU = gateSeg.SpanAxisXZ;
            // Cut right to the center of the gate's left/right wooden posts so rails plug cleanly into the posts
            // with zero gap and a 100% open walkable doorway in between.
            float cutHalf = Mathf.Max(0.45f, gateSeg.SegmentLength * 0.5f - 0.08f);
            const float minPieceLength = 0.22f;

            int carvedCount = 0;
            List<FenceSegmentEndpoints> snapshot = new List<FenceSegmentEndpoints>(ActiveSegments);

            for (int i = 0; i < snapshot.Count; i++)
            {
                FenceSegmentEndpoints seg = snapshot[i];
                if (seg == null || seg == gateSeg || seg.IsGate) continue;

                if (Mathf.Abs(Vector3.Dot(seg.SpanAxisXZ, gateU)) < 0.85f) continue;

                Vector3 delta = seg.CenterXZ - gateC;
                float alongC = Vector3.Dot(delta, gateU);
                Vector3 perp = delta - gateU * alongC;
                if (perp.magnitude > 0.70f) continue;

                float segHalf = seg.SegmentLength * 0.5f;
                float segMin = alongC - segHalf;
                float segMax = alongC + segHalf;

                // Does this fence panel overlap the gate's doorway opening?
                if (segMax <= -cutHalf + 0.04f || segMin >= cutHalf - 0.04f) continue;

                carvedCount++;

                float leftMin = segMin;
                float leftMax = Mathf.Min(segMax, -cutHalf);
                if (leftMax - leftMin >= minPieceLength)
                {
                    SpawnSlicedFencePiece(seg, gateC, gateU, leftMin, leftMax, "_Left");
                }

                float rightMin = Mathf.Max(segMin, cutHalf);
                float rightMax = segMax;
                if (rightMax - rightMin >= minPieceLength)
                {
                    SpawnSlicedFencePiece(seg, gateC, gateU, rightMin, rightMax, "_Right");
                }

                // Disable immediately so ActiveSegments updates this frame before Destroy completes
                seg.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(seg.gameObject);
                else DestroyImmediate(seg.gameObject);
            }

            // Only clear standalone single-post ModularFenceNode pieces strictly INSIDE the gate doorway
            // (NEVER remove corner posts sitting at the gate's left/right jamb corners ±0.75m, nor gate connectors!).
            float innerClearHalf = Mathf.Max(0.15f, WorldSquareGrid.HalfCell - 0.22f);
            ModularFenceNode[] allPosts = FindObjectsByType<ModularFenceNode>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allPosts.Length; i++)
            {
                ModularFenceNode post = allPosts[i];
                if (post == null || post.gameObject == gateSeg.gameObject || post.IsGate || post.IsGateCornerConnector) continue;
                if (post.transform.IsChildOf(gateSeg.transform)) continue;

                Vector3 pXZ = new Vector3(post.transform.position.x, 0f, post.transform.position.z);
                Vector3 d = pXZ - gateC;
                float along = Vector3.Dot(d, gateU);
                Vector3 perp = d - gateU * along;
                if (Mathf.Abs(along) <= innerClearHalf && perp.magnitude <= 0.70f)
                {
                    carvedCount++;
                    post.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(post.gameObject);
                    else DestroyImmediate(post.gameObject);
                }
            }

            // Refresh all modular fence rails so any rail crossing this gate's doorway retracts immediately
            // and both gate corner posts connect cleanly to all surrounding single fence posts!
            ModularFenceNode.RefreshAllActiveNodes();

            return carvedCount;
        }

        private static void SpawnSlicedFencePiece(
            FenceSegmentEndpoints source,
            Vector3 gateCenter,
            Vector3 gateAxis,
            float worldStartT,
            float worldEndT,
            string suffix)
        {
            Vector3 p1 = new Vector3(
                gateCenter.x + gateAxis.x * worldStartT,
                source.transform.position.y,
                gateCenter.z + gateAxis.z * worldStartT);
            Vector3 p2 = new Vector3(
                gateCenter.x + gateAxis.x * worldEndT,
                source.transform.position.y,
                gateCenter.z + gateAxis.z * worldEndT);

            Vector3 l1 = source.transform.InverseTransformPoint(p1);
            Vector3 l2 = source.transform.InverseTransformPoint(p2);
            float c1 = source.SpansLocalX ? l1.x : l1.z;
            float c2 = source.SpansLocalX ? l2.x : l2.z;
            float localMin = Mathf.Min(c1, c2);
            float localMax = Mathf.Max(c1, c2);

            GameObject clone = Instantiate(source.gameObject, source.transform.position, source.transform.rotation, source.transform.parent);
            clone.name = source.gameObject.name.Contains(suffix) ? source.gameObject.name : (source.gameObject.name + suffix);
            clone.transform.localScale = source.transform.localScale;
            clone.SetActive(true);

            ApplySliceToFenceInstance(clone, source.SpansLocalX, localMin, localMax);
        }

        /// <summary>
        /// Slices a fence GameObject's mesh & collider to the exact local span interval [localMin, localMax]
        /// and updates its FenceSegmentEndpoints metadata (used both during live gate carving AND Save/Load restore!).
        /// </summary>
        public static void ApplySliceToFenceInstance(GameObject fenceObj, bool spansLocalX, float localMin, float localMax)
        {
            if (fenceObj == null) return;

            FenceMeshSlicer.SliceObjectAlongLocalAxis(fenceObj, spansLocalX, localMin, localMax);

            FenceSegmentEndpoints seg = fenceObj.GetComponent<FenceSegmentEndpoints>();
            if (seg == null) seg = fenceObj.AddComponent<FenceSegmentEndpoints>();
            seg.AutoMeasureFromRenderers(isGate: false);
            seg.SetSliceMetadata(localMin, localMax);
        }

        /// <summary>
        /// Builds a straight cardinal row starting from startCenter (or anchored to startEndpoint if dragging
        /// a 90-degree corner off an existing fence!) stepping by exact stepLength.
        /// </summary>
        public static List<Vector3> BuildRelativeCardinalRow(
            Vector3 startCenter,
            bool hasAnchorEndpoint,
            Vector3 anchorEndpoint,
            Vector3 endTargetPos,
            float segmentLength,
            int maxLength,
            out Vector3 rowAxisXZ)
        {
            List<Vector3> pts = new List<Vector3>();
            float effSpan = Mathf.Max(0.4f, segmentLength - 0.08f);
            float halfEff = effSpan * 0.5f;
            int limit = Mathf.Clamp(maxLength, 1, 24);

            Vector3 origin = hasAnchorEndpoint ? anchorEndpoint : startCenter;
            Vector3 delta = new Vector3(endTargetPos.x - origin.x, 0f, endTargetPos.z - origin.z);

            if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.z))
            {
                rowAxisXZ = delta.x >= 0f ? Vector3.right : Vector3.left;
            }
            else
            {
                rowAxisXZ = delta.z >= 0f ? Vector3.forward : Vector3.back;
            }

            float projectedDist = Vector3.Dot(delta, rowAxisXZ);
            int count;
            Vector3 firstCenter;

            if (hasAnchorEndpoint)
            {
                firstCenter = new Vector3(anchorEndpoint.x, startCenter.y, anchorEndpoint.z) + rowAxisXZ * halfEff;
                count = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0f, projectedDist) / effSpan) + 1, 1, limit);
            }
            else
            {
                firstCenter = startCenter;
                count = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, projectedDist) / effSpan) + 1, 1, limit);
            }

            for (int i = 0; i < count; i++)
            {
                pts.Add(firstCenter + rowAxisXZ * (i * effSpan));
            }

            return pts;
        }
    }

    /// <summary>
    /// Exact 3D Sutherland-Hodgman mesh clipper along local X or Z axis.
    /// Splits multi-post picket fences cleanly when placing a fence gate anywhere in the middle of a fence,
    /// keeping pickets completely undistorted with crisp UVs and tight walkable BoxColliders!
    /// </summary>
    public static class FenceMeshSlicer
    {
        private struct ClipVert
        {
            public Vector3 Pos;
            public Vector3 Norm;
            public Vector2 Uv;
        }

        public static bool SliceObjectAlongLocalAxis(GameObject root, bool spansLocalX, float rootLocalMin, float rootLocalMax)
        {
            if (root == null || rootLocalMax <= rootLocalMin + 0.02f) return false;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool anyMeshSliced = false;
            bool anyUnreadable = false;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Mesh src = mf.sharedMesh;
                if (!src.isReadable)
                {
                    anyUnreadable = true;
                    continue;
                }

                // Convert root-local clip plane coords into this MeshFilter's local coordinate space
                Vector3 pMinRoot = spansLocalX ? new Vector3(rootLocalMin, 0f, 0f) : new Vector3(0f, 0f, rootLocalMin);
                Vector3 pMaxRoot = spansLocalX ? new Vector3(rootLocalMax, 0f, 0f) : new Vector3(0f, 0f, rootLocalMax);
                Vector3 pMinMesh = mf.transform == root.transform
                    ? pMinRoot
                    : mf.transform.InverseTransformPoint(root.transform.TransformPoint(pMinRoot));
                Vector3 pMaxMesh = mf.transform == root.transform
                    ? pMaxRoot
                    : mf.transform.InverseTransformPoint(root.transform.TransformPoint(pMaxRoot));

                float meshMin = spansLocalX ? Mathf.Min(pMinMesh.x, pMaxMesh.x) : Mathf.Min(pMinMesh.z, pMaxMesh.z);
                float meshMax = spansLocalX ? Mathf.Max(pMinMesh.x, pMaxMesh.x) : Mathf.Max(pMinMesh.z, pMaxMesh.z);

                Mesh sliced = ClipMeshInterval(src, spansLocalX, meshMin, meshMax);
                if (sliced != null)
                {
                    mf.sharedMesh = sliced;
                    anyMeshSliced = true;
                }
            }

            // Graceful fallback if a third-party mesh is marked non-readable
            if (!anyMeshSliced && anyUnreadable)
            {
                ApplyProportionalScaleFallback(root, spansLocalX, rootLocalMin, rootLocalMax);
            }

            RebuildTightBoxCollider(root);
            return anyMeshSliced || anyUnreadable;
        }

        /// <summary>
        /// Shifts mesh vertices horizontally so the object's local bounds center sits at (0, y, 0)
        /// (guarantees exact symmetry around edge centers when placing 1.50m fence templates!).
        /// </summary>
        public static void RecenterMeshBoundsXZ(GameObject root)
        {
            if (root == null) return;
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;

            Quaternion savedRot = root.transform.rotation;
            Vector3 savedPos = root.transform.position;
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            }

            Vector3 offsetXZ = new Vector3(b.center.x, 0f, b.center.z);
            if (offsetXZ.sqrMagnitude > 0.0001f)
            {
                MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
                for (int i = 0; i < filters.Length; i++)
                {
                    MeshFilter mf = filters[i];
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

                    Mesh copy = UnityEngine.Object.Instantiate(mf.sharedMesh);
                    Vector3 localOff = mf.transform.InverseTransformVector(offsetXZ);
                    Vector3[] verts = copy.vertices;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        verts[v] -= localOff;
                    }
                    copy.SetVertices(verts);
                    copy.RecalculateBounds();
                    mf.sharedMesh = copy;
                }
            }

            root.transform.position = savedPos;
            root.transform.rotation = savedRot;
            RebuildTightBoxCollider(root);
        }

        private static void ApplyProportionalScaleFallback(GameObject root, bool spansLocalX, float rootLocalMin, float rootLocalMax)
        {
            Quaternion savedRot = root.transform.rotation;
            root.transform.rotation = Quaternion.identity;

            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                {
                    if (rends[i] != null) b.Encapsulate(rends[i].bounds);
                }

                Vector3 bMinLocal = root.transform.InverseTransformPoint(b.min);
                Vector3 bMaxLocal = root.transform.InverseTransformPoint(b.max);
                float fullSpan = spansLocalX ? Mathf.Abs(bMaxLocal.x - bMinLocal.x) : Mathf.Abs(bMaxLocal.z - bMinLocal.z);
                float targetSpan = Mathf.Max(0.2f, rootLocalMax - rootLocalMin);
                float ratio = fullSpan > 0.05f ? Mathf.Clamp(targetSpan / fullSpan, 0.05f, 1.0f) : 1.0f;
                float oldMid = spansLocalX ? 0.5f * (bMinLocal.x + bMaxLocal.x) : 0.5f * (bMinLocal.z + bMaxLocal.z);
                float newMid = 0.5f * (rootLocalMin + rootLocalMax);

                Vector3 sc = root.transform.localScale;
                if (spansLocalX) sc.x *= ratio;
                else sc.z *= ratio;
                root.transform.localScale = sc;

                Vector3 localShift = spansLocalX
                    ? new Vector3(newMid - oldMid * ratio, 0f, 0f)
                    : new Vector3(0f, 0f, newMid - oldMid * ratio);
                root.transform.rotation = savedRot;
                root.transform.position += savedRot * Vector3.Scale(localShift, Vector3.one);
                return;
            }

            root.transform.rotation = savedRot;
        }

        private static void RebuildTightBoxCollider(GameObject root)
        {
            Collider[] oldCols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < oldCols.Length; i++)
            {
                if (oldCols[i] == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(oldCols[i]);
                else UnityEngine.Object.DestroyImmediate(oldCols[i]);
            }

            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return;

            Quaternion savedRot = root.transform.rotation;
            root.transform.rotation = Quaternion.identity;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                if (rends[i] != null) b.Encapsulate(rends[i].bounds);
            }

            Vector3 lossy = root.transform.lossyScale;
            float sx = Mathf.Max(0.001f, Mathf.Abs(lossy.x));
            float sy = Mathf.Max(0.001f, Mathf.Abs(lossy.y));
            float sz = Mathf.Max(0.001f, Mathf.Abs(lossy.z));

            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.center = root.transform.InverseTransformPoint(b.center);
            bc.size = new Vector3(
                Mathf.Max(0.12f, b.size.x / sx),
                Mathf.Max(0.12f, b.size.y / sy),
                Mathf.Max(0.12f, b.size.z / sz));

            root.transform.rotation = savedRot;
        }

        public static Mesh ClipMeshInterval(Mesh src, bool spansLocalX, float minCoord, float maxCoord)
        {
            Vector3[] srcVerts = src.vertices;
            if (srcVerts == null || srcVerts.Length == 0) return null;

            Vector3[] srcNorms = src.normals;
            bool hasNorms = srcNorms != null && srcNorms.Length == srcVerts.Length;
            Vector2[] srcUvs = src.uv;
            bool hasUvs = srcUvs != null && srcUvs.Length == srcVerts.Length;

            List<Vector3> outVerts = new List<Vector3>(srcVerts.Length);
            List<Vector3> outNorms = new List<Vector3>(srcVerts.Length);
            List<Vector2> outUvs = new List<Vector2>(srcVerts.Length);

            int subMeshCount = Mathf.Max(1, src.subMeshCount);
            List<int>[] outSubTris = new List<int>[subMeshCount];

            List<ClipVert> polyA = new List<ClipVert>(8);
            List<ClipVert> polyB = new List<ClipVert>(8);

            for (int sm = 0; sm < subMeshCount; sm++)
            {
                int[] tris = src.GetTriangles(sm);
                List<int> smTris = new List<int>(tris.Length);
                outSubTris[sm] = smTris;

                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    polyA.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        int idx = tris[t + k];
                        polyA.Add(new ClipVert
                        {
                            Pos = srcVerts[idx],
                            Norm = hasNorms ? srcNorms[idx] : Vector3.up,
                            Uv = hasUvs ? srcUvs[idx] : Vector2.zero
                        });
                    }

                    // Clip against coord >= minCoord
                    ClipPolygonAgainstPlane(polyA, polyB, spansLocalX, minCoord, keepGreater: true);
                    if (polyB.Count < 3) continue;

                    // Clip against coord <= maxCoord
                    ClipPolygonAgainstPlane(polyB, polyA, spansLocalX, maxCoord, keepGreater: false);
                    if (polyA.Count < 3) continue;

                    int baseIdx = outVerts.Count;
                    for (int v = 0; v < polyA.Count; v++)
                    {
                        outVerts.Add(polyA[v].Pos);
                        outNorms.Add(polyA[v].Norm);
                        outUvs.Add(polyA[v].Uv);
                    }

                    // Fan triangulate clipped convex polygon
                    for (int v = 1; v + 1 < polyA.Count; v++)
                    {
                        smTris.Add(baseIdx);
                        smTris.Add(baseIdx + v);
                        smTris.Add(baseIdx + v + 1);
                    }
                }
            }

            if (outVerts.Count < 3) return null;

            Mesh dst = new Mesh();
            dst.name = src.name + "_Sliced";
            if (outVerts.Count > 65000) dst.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            dst.SetVertices(outVerts);
            if (hasNorms) dst.SetNormals(outNorms);
            if (hasUvs) dst.SetUVs(0, outUvs);
            dst.subMeshCount = subMeshCount;
            for (int sm = 0; sm < subMeshCount; sm++)
            {
                dst.SetTriangles(outSubTris[sm], sm);
            }
            if (!hasNorms) dst.RecalculateNormals();
            dst.RecalculateBounds();
            return dst;
        }

        private static void ClipPolygonAgainstPlane(
            List<ClipVert> input,
            List<ClipVert> output,
            bool spansLocalX,
            float planeCoord,
            bool keepGreater)
        {
            output.Clear();
            int count = input.Count;
            if (count == 0) return;

            ClipVert prev = input[count - 1];
            float prevD = SignedDist(prev.Pos, spansLocalX, planeCoord, keepGreater);
            bool prevIn = prevD >= -0.0001f;

            for (int i = 0; i < count; i++)
            {
                ClipVert curr = input[i];
                float currD = SignedDist(curr.Pos, spansLocalX, planeCoord, keepGreater);
                bool currIn = currD >= -0.0001f;

                if (currIn)
                {
                    if (!prevIn)
                    {
                        output.Add(Intersect(prev, curr, prevD, currD));
                    }
                    output.Add(curr);
                }
                else if (prevIn)
                {
                    output.Add(Intersect(prev, curr, prevD, currD));
                }

                prev = curr;
                prevD = currD;
                prevIn = currIn;
            }
        }

        private static float SignedDist(Vector3 pos, bool spansLocalX, float planeCoord, bool keepGreater)
        {
            float c = spansLocalX ? pos.x : pos.z;
            return keepGreater ? (c - planeCoord) : (planeCoord - c);
        }

        private static ClipVert Intersect(ClipVert a, ClipVert b, float dA, float dB)
        {
            float denom = dA - dB;
            float t = Mathf.Abs(denom) > 0.00001f ? Mathf.Clamp01(dA / denom) : 0.5f;
            Vector3 n = Vector3.Lerp(a.Norm, b.Norm, t);
            if (n.sqrMagnitude > 0.0001f) n.Normalize();
            return new ClipVert
            {
                Pos = Vector3.Lerp(a.Pos, b.Pos, t),
                Norm = n,
                Uv = Vector2.Lerp(a.Uv, b.Uv, t)
            };
        }
    }
}
