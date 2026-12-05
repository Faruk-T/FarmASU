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

        public float SegmentLength => Mathf.Max(0.5f, _segmentLength);
        public bool IsGate => _isGate;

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
        /// while allowing 90-degree corners, T-junctions, and gates right next to fence ends!).
        /// </summary>
        public static bool IsDuplicateSegment(Vector3 centerPos, Vector3 axisXZ)
        {
            Vector3 cXZ = new Vector3(centerPos.x, 0f, centerPos.z);
            Vector3 aNorm = new Vector3(axisXZ.x, 0f, axisXZ.z);
            if (aNorm.sqrMagnitude < 0.001f) aNorm = Vector3.right;
            aNorm.Normalize();

            foreach (FenceSegmentEndpoints seg in ActiveSegments)
            {
                if (seg == null) continue;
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
}
