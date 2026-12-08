using System.Collections.Generic;
using UnityEngine;

namespace FarmASU.Production
{
    /// <summary>
    /// Animates the big vertical wooden paddle wheel ("Buyuk_Degirmen_Carki") on the Sugar Mill (Şeker Değirmeni).
    /// Cleanly separates the rotating circular wheel assembly (rims, hub, spokes, paddles & iron brackets)
    /// from the stationary wooden support posts, feet, and connecting drive shaft that share the same FBX mesh,
    /// recenters the wheel around its exact axle hub, and spins it smoothly (gentle idle speed, faster when producing).
    /// </summary>
    public class SugarMillWheelAnimator : MonoBehaviour
    {
        public const string WheelMeshObjectName = "Buyuk_Degirmen_Carki";

        // Axial Y-band in Buyuk_Degirmen_Carki mesh local space that isolates all 43 rotating wheel islands
        // (Y in [1.110..1.590]) cleanly from the stationary posts (Y <= 1.065 or Y >= 1.630) and drive shaft.
        private const float WheelBandMinY = 1.095f;
        private const float WheelBandMaxY = 1.605f;

        [Header("Spin Speeds (deg/sec)")]
        [SerializeField] private float _idleDegreesPerSecond = 28f;
        [SerializeField] private float _workingDegreesPerSecond = 82f;
        [SerializeField] private float _acceleration = 65f;

        private Transform _wheelRotor;
        private ProductionMachine _ownerMachine;
        private float _currentSpeed;
        private bool _initialized;

        // Shared cached split meshes per source Mesh so multiple Sugar Mills reuse memory cleanly
        private struct SplitWheelCache
        {
            public Mesh StationaryMesh;
            public Mesh RotatingMesh;
            public Vector3 HubLocalCenter;
        }

        private static readonly Dictionary<Mesh, SplitWheelCache> s_splitCache =
            new Dictionary<Mesh, SplitWheelCache>();

        public static void AttachIfSugarMill(ProductionMachine machine)
        {
            if (machine == null || machine.MachineId != ProductionMachineCatalog.SugarMillId) return;

            Transform wheelTf = FindDeepChild(machine.transform, WheelMeshObjectName);
            if (wheelTf == null) return;

            SugarMillWheelAnimator anim = wheelTf.GetComponent<SugarMillWheelAnimator>();
            if (anim == null)
            {
                anim = wheelTf.gameObject.AddComponent<SugarMillWheelAnimator>();
            }
            anim._ownerMachine = machine;
        }

        private void Start()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            if (!_initialized) EnsureInitialized();
            if (_wheelRotor == null) return;

            bool isWorking = _ownerMachine != null && _ownerMachine.IsWorking;
            float targetSpeed = isWorking ? _workingDegreesPerSecond : _idleDegreesPerSecond;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, _acceleration * Time.deltaTime);

            // In Buyuk_Degirmen_Carki mesh local space, the wheel's axle is local +Y (which maps to horizontal world Z)
            _wheelRotor.Rotate(Vector3.up, _currentSpeed * Time.deltaTime, Space.Self);
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (_ownerMachine == null)
            {
                _ownerMachine = GetComponentInParent<ProductionMachine>();
            }

            // Reuse existing WheelRotor child if already created
            Transform existingRotor = transform.Find("WheelRotor");
            if (existingRotor != null)
            {
                _wheelRotor = existingRotor;
                _currentSpeed = _idleDegreesPerSecond;
                return;
            }

            MeshFilter mf = GetComponent<MeshFilter>();
            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;

            Mesh srcMesh = mf.sharedMesh;
            if (!srcMesh.isReadable)
            {
                Debug.LogWarning("[SugarMillWheelAnimator] Buyuk_Degirmen_Carki mesh is not readable; enable Read/Write on seker_degirmeni.fbx.");
                return;
            }

            if (!s_splitCache.TryGetValue(srcMesh, out SplitWheelCache split) ||
                split.RotatingMesh == null || split.StationaryMesh == null)
            {
                if (!TrySplitWheelAndStand(srcMesh, out split))
                {
                    return;
                }
                s_splitCache[srcMesh] = split;
            }

            // Keep stationary wooden stand posts, base feet & drive shaft on this GameObject
            mf.sharedMesh = split.StationaryMesh;

            // Create centered rotating wheel child at the exact axle hub center
            GameObject rotorGo = new GameObject("WheelRotor");
            rotorGo.transform.SetParent(transform, false);
            rotorGo.transform.localPosition = split.HubLocalCenter;
            rotorGo.transform.localRotation = Quaternion.identity;
            rotorGo.transform.localScale = Vector3.one;

            MeshFilter rotorMf = rotorGo.AddComponent<MeshFilter>();
            rotorMf.sharedMesh = split.RotatingMesh;

            MeshRenderer rotorMr = rotorGo.AddComponent<MeshRenderer>();
            rotorMr.sharedMaterials = mr.sharedMaterials;
            rotorMr.shadowCastingMode = mr.shadowCastingMode;
            rotorMr.receiveShadows = mr.receiveShadows;

            _wheelRotor = rotorGo.transform;
            _currentSpeed = _idleDegreesPerSecond;
        }

        private static bool TrySplitWheelAndStand(Mesh src, out SplitWheelCache result)
        {
            result = default;
            Vector3[] verts = src.vertices;
            if (verts == null || verts.Length == 0) return false;

            Vector3[] normals = src.normals;
            Vector4[] tangents = src.tangents;
            Vector2[] uv0 = src.uv;
            Vector2[] uv1 = src.uv2;
            Color[] colors = src.colors;

            bool hasNormals = normals != null && normals.Length == verts.Length;
            bool hasTangents = tangents != null && tangents.Length == verts.Length;
            bool hasUv0 = uv0 != null && uv0.Length == verts.Length;
            bool hasUv1 = uv1 != null && uv1.Length == verts.Length;
            bool hasColors = colors != null && colors.Length == verts.Length;

            int subCount = src.subMeshCount;
            var wheelSubTris = new List<int>[subCount];
            var statSubTris = new List<int>[subCount];

            // Remap tables from source vertex index -> compact vertex index
            var wheelVertMap = new Dictionary<int, int>(verts.Length);
            var statVertMap = new Dictionary<int, int>(verts.Length);

            var wheelVerts = new List<Vector3>(verts.Length);
            var wheelNormals = hasNormals ? new List<Vector3>(verts.Length) : null;
            var wheelTangents = hasTangents ? new List<Vector4>(verts.Length) : null;
            var wheelUv0 = hasUv0 ? new List<Vector2>(verts.Length) : null;
            var wheelUv1 = hasUv1 ? new List<Vector2>(verts.Length) : null;
            var wheelColors = hasColors ? new List<Color>(verts.Length) : null;

            var statVerts = new List<Vector3>(verts.Length);
            var statNormals = hasNormals ? new List<Vector3>(verts.Length) : null;
            var statTangents = hasTangents ? new List<Vector4>(verts.Length) : null;
            var statUv0 = hasUv0 ? new List<Vector2>(verts.Length) : null;
            var statUv1 = hasUv1 ? new List<Vector2>(verts.Length) : null;
            var statColors = hasColors ? new List<Color>(verts.Length) : null;

            int MapVert(int srcIdx, Dictionary<int, int> map,
                List<Vector3> dstV, List<Vector3> dstN, List<Vector4> dstT,
                List<Vector2> dstU0, List<Vector2> dstU1, List<Color> dstC)
            {
                if (map.TryGetValue(srcIdx, out int existing)) return existing;
                int ni = dstV.Count;
                map[srcIdx] = ni;
                dstV.Add(verts[srcIdx]);
                if (hasNormals) dstN.Add(normals[srcIdx]);
                if (hasTangents) dstT.Add(tangents[srcIdx]);
                if (hasUv0) dstU0.Add(uv0[srcIdx]);
                if (hasUv1) dstU1.Add(uv1[srcIdx]);
                if (hasColors) dstC.Add(colors[srcIdx]);
                return ni;
            }

            Vector3 wMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 wMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int s = 0; s < subCount; s++)
            {
                wheelSubTris[s] = new List<int>();
                statSubTris[s] = new List<int>();

                int[] tris = src.GetTriangles(s);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int i0 = tris[i];
                    int i1 = tris[i + 1];
                    int i2 = tris[i + 2];

                    bool isWheelTri =
                        InWheelBand(verts[i0].y) &&
                        InWheelBand(verts[i1].y) &&
                        InWheelBand(verts[i2].y);

                    if (isWheelTri)
                    {
                        wMin = Vector3.Min(wMin, Vector3.Min(verts[i0], Vector3.Min(verts[i1], verts[i2])));
                        wMax = Vector3.Max(wMax, Vector3.Max(verts[i0], Vector3.Max(verts[i1], verts[i2])));

                        wheelSubTris[s].Add(MapVert(i0, wheelVertMap, wheelVerts, wheelNormals, wheelTangents, wheelUv0, wheelUv1, wheelColors));
                        wheelSubTris[s].Add(MapVert(i1, wheelVertMap, wheelVerts, wheelNormals, wheelTangents, wheelUv0, wheelUv1, wheelColors));
                        wheelSubTris[s].Add(MapVert(i2, wheelVertMap, wheelVerts, wheelNormals, wheelTangents, wheelUv0, wheelUv1, wheelColors));
                    }
                    else
                    {
                        statSubTris[s].Add(MapVert(i0, statVertMap, statVerts, statNormals, statTangents, statUv0, statUv1, statColors));
                        statSubTris[s].Add(MapVert(i1, statVertMap, statVerts, statNormals, statTangents, statUv0, statUv1, statColors));
                        statSubTris[s].Add(MapVert(i2, statVertMap, statVerts, statNormals, statTangents, statUv0, statUv1, statColors));
                    }
                }
            }

            if (wheelVerts.Count == 0) return false;

            // Recenter rotating wheel vertices cleanly around the exact circular hub center
            Vector3 hubCenter = (wMin + wMax) * 0.5f;
            for (int i = 0; i < wheelVerts.Count; i++)
            {
                wheelVerts[i] -= hubCenter;
            }

            Mesh rotMesh = BuildMesh($"{src.name}_WheelRotor", wheelVerts, wheelNormals, wheelTangents, wheelUv0, wheelUv1, wheelColors, wheelSubTris);
            Mesh stMesh = BuildMesh($"{src.name}_StandFrame", statVerts, statNormals, statTangents, statUv0, statUv1, statColors, statSubTris);

            result = new SplitWheelCache
            {
                RotatingMesh = rotMesh,
                StationaryMesh = stMesh,
                HubLocalCenter = hubCenter
            };
            return true;
        }

        private static bool InWheelBand(float y) => y >= WheelBandMinY && y <= WheelBandMaxY;

        private static Mesh BuildMesh(
            string meshName,
            List<Vector3> verts,
            List<Vector3> normals,
            List<Vector4> tangents,
            List<Vector2> uv0,
            List<Vector2> uv1,
            List<Color> colors,
            List<int>[] subTris)
        {
            Mesh m = new Mesh { name = meshName };
            m.SetVertices(verts);
            if (normals != null) m.SetNormals(normals);
            if (tangents != null) m.SetTangents(tangents);
            if (uv0 != null) m.SetUVs(0, uv0);
            if (uv1 != null) m.SetUVs(1, uv1);
            if (colors != null) m.SetColors(colors);

            m.subMeshCount = subTris.Length;
            for (int s = 0; s < subTris.Length; s++)
            {
                m.SetTriangles(subTris[s], s);
            }
            m.RecalculateBounds();
            return m;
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
    }
}
