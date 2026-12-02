using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FarmSim.CornModels.Editor
{
    public static class CornThreeMfImporterEditor
    {
        private const string ThreeMfAssetPath = "Assets/CornModels/Source/00_Tum_4_Evre_Renkli_Tek_Tablada_Baski.3mf";
        private const string MaterialsFolder = "Assets/CornModels/Materials";
        private const string MeshesFolder = "Assets/CornModels/Meshes";
        private const string PrefabsFolder = "Assets/CornModels/Prefabs";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        // 1 cm in 3MF -> 0.30 m in Unity (3.4 cm soil pad -> 1.02 m x 1.02 m tile; 8.03 cm mature corn -> 2.41 m real height)
        private const float ScaleCmToMeters = 0.30f;

        // Exact X centers of the 4 soil pads in 3MF (in cm)
        private static readonly float[] StageCentersCm = { 0.0f, 4.8f, 9.6f, 14.4f };

        private static readonly string[] StageNames =
        {
            "Misir_Evre_1_Tohum_ve_Filiz",
            "Misir_Evre_2_Genc_Fide",
            "Misir_Evre_3_Ciceklenme_Yesil_Kocan",
            "Misir_Evre_4_Olgun_Hasat"
        };

        private struct BaseMatDef
        {
            public int index;
            public string name;
            public string hexColor;
            public float smoothness;
            public bool doubleSided;
        }

        private class RawMeshObject
        {
            public int objectId;
            public int materialIndex;
            public List<Vector3> verts3mf = new List<Vector3>();
            public List<int> tris3mf = new List<int>();
            public Vector3 min3mf;
            public Vector3 max3mf;
            public Vector3 center3mf => 0.5f * (min3mf + max3mf);

            public void RecalcBounds()
            {
                if (verts3mf.Count == 0) return;
                Vector3 mn = verts3mf[0];
                Vector3 mx = verts3mf[0];
                for (int i = 1; i < verts3mf.Count; i++)
                {
                    mn = Vector3.Min(mn, verts3mf[i]);
                    mx = Vector3.Max(mx, verts3mf[i]);
                }
                min3mf = mn;
                max3mf = mx;
            }
        }

        [MenuItem("Tools/3MF Mısır 4 Evre Modelini Sahneye Kur", priority = 10)]
        public static void MenuImportFourStages()
        {
            string res = ImportFourStagesIntoScene();
            Debug.Log(res);
        }

        public static string ImportFourStagesIntoScene()
        {
            EnsureFolders();

            string fullPath = Path.GetFullPath(ThreeMfAssetPath);
            if (!File.Exists(fullPath))
                throw new FileNotFoundException($"3MF dosyası bulunamadı: {fullPath}");

            // 1. Parse 100% of vertices, triangles, objects, and base materials from 3MF
            List<RawMeshObject> allObjects = ParseThreeMf(fullPath, out List<BaseMatDef> matDefs);

            // 2. Create exact 17 URP Lit Materials matching the 3MF base materials
            Material[] urpMaterials = CreateOrUpdateMaterials(matDefs);

            // 3. Split Object 3 (Toprak_Koyu_Kahve) into its 4 disconnected soil pads (1 per stage)
            RawMeshObject soilCombined = allObjects.First(o => o.objectId == 3);
            List<RawMeshObject> soilPads = SplitConnectedComponents(soilCombined)
                .OrderBy(p => p.center3mf.x)
                .ToList();

            // 4. Bucket every single mesh object into its stage (0..3) without skipping a single vertex or triangle
            List<RawMeshObject>[] stageBuckets =
            {
                new List<RawMeshObject>(),
                new List<RawMeshObject>(),
                new List<RawMeshObject>(),
                new List<RawMeshObject>()
            };

            for (int s = 0; s < 4; s++)
            {
                if (s < soilPads.Count)
                    stageBuckets[s].Add(soilPads[s]);
            }

            foreach (RawMeshObject obj in allObjects)
            {
                if (obj.objectId == 3)
                    continue;
                int st = FindNearestStage(obj.center3mf.x);
                stageBuckets[st].Add(obj);
            }

            // 5. Build 4 completely separate Stage Prefabs (each centered at its own soil pad origin (0,0,0))
            GameObject[] stagePrefabs = new GameObject[4];
            int totalSourceTris = 0;
            int totalBuiltTris = 0;

            for (int s = 0; s < 4; s++)
            {
                float padCenterCm = StageCentersCm[s];
                string stageName = StageNames[s];
                GameObject stageRoot = new GameObject(stageName);

                var byMaterial = stageBuckets[s]
                    .GroupBy(o => o.materialIndex)
                    .OrderBy(g => g.Key);

                foreach (var group in byMaterial)
                {
                    int mIdx = group.Key;
                    List<RawMeshObject> pieces = group.ToList();
                    foreach (var p in pieces)
                        totalSourceTris += p.tris3mf.Count / 3;

                    string matName = mIdx < matDefs.Count ? matDefs[mIdx].name : $"Mat_{mIdx}";
                    string meshName = $"Evre{s + 1}_{matName}";

                    Mesh organMesh = BuildCreasedStageMesh(pieces, padCenterCm, 60f, meshName);
                    totalBuiltTris += organMesh.triangles.Length / 3;

                    string meshAssetPath = $"{MeshesFolder}/{meshName}.asset";
                    SaveOrReplaceMeshAsset(organMesh, meshAssetPath);
                    Mesh savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);

                    GameObject partGo = new GameObject(matName);
                    partGo.transform.SetParent(stageRoot.transform, false);
                    partGo.transform.localPosition = Vector3.zero;
                    partGo.transform.localRotation = Quaternion.identity;
                    partGo.transform.localScale = Vector3.one;

                    MeshFilter mf = partGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = savedMesh;

                    MeshRenderer mr = partGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = urpMaterials[mIdx];
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }

                string prefabPath = $"{PrefabsFolder}/{stageName}.prefab";
                stagePrefabs[s] = PrefabUtility.SaveAsPrefabAsset(stageRoot, prefabPath);
                UnityEngine.Object.DestroyImmediate(stageRoot);
            }

            AssetDatabase.SaveAssets();

            // 6. Place the 4 separate Prefab instances side-by-side in SampleScene (clean, static, zero animations)
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (StageNames.Contains(rootGo.name))
                {
                    UnityEngine.Object.DestroyImmediate(rootGo);
                }
            }

            // Exact 3MF 4.8cm spacing * 0.30 = 1.44m spacing, centered symmetrically at X = -2.16, -0.72, +0.72, +2.16
            float stepX = 4.8f * ScaleCmToMeters; // 1.44m
            float startX = -1.5f * stepX;         // -2.16m

            for (int s = 0; s < 4; s++)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(stagePrefabs[s], scene);
                instance.name = StageNames[s];
                instance.transform.position = new Vector3(startX + s * stepX, 0f, 0f);
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
            }

            // Frame Main Camera cleanly so all 4 separate models are clearly visible side-by-side
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.nearClipPlane = 0.03f;
                mainCam.farClipPlane = 100f;
                mainCam.fieldOfView = 42f;
                Vector3 lookTarget = new Vector3(0.15f, 1.02f, 0f);
                Vector3 camPos = new Vector3(0.15f, 2.05f, -5.25f);
                mainCam.transform.position = camPos;
                mainCam.transform.rotation = Quaternion.LookRotation(lookTarget - camPos, Vector3.up);

                UniversalAdditionalCameraData urpCam = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (urpCam != null)
                {
                    urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                }
            }

            Light dirLight = UnityEngine.Object.FindAnyObjectByType<Light>();
            if (dirLight != null && dirLight.type == LightType.Directional)
            {
                dirLight.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
                dirLight.shadows = LightShadows.Soft;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"[CornThreeMfImporter] Tamamlandı: {allObjects.Count} 3MF objesi, {urpMaterials.Length} materyal, kaynak üçgen={totalSourceTris}, sahne üçgen={totalBuiltTris} (100% birebir), 4 ayrı model SampleScene içine yerleştirildi.";
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/CornModels",
                "Assets/CornModels/Source",
                MaterialsFolder,
                MeshesFolder,
                PrefabsFolder
            };
            foreach (string d in dirs)
            {
                if (!AssetDatabase.IsValidFolder(d))
                {
                    string parent = Path.GetDirectoryName(d)?.Replace('\\', '/') ?? "Assets";
                    string name = Path.GetFileName(d);
                    AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        private static List<RawMeshObject> ParseThreeMf(string zipPath, out List<BaseMatDef> materials)
        {
            materials = new List<BaseMatDef>();
            List<RawMeshObject> objects = new List<RawMeshObject>(1800);
            CultureInfo inv = CultureInfo.InvariantCulture;

            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                ZipArchiveEntry modelEntry = zip.GetEntry("3D/3dmodel.model")
                    ?? zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase));

                if (modelEntry == null)
                    throw new InvalidDataException("3MF içinde 3D/3dmodel.model bulunamadı.");

                using (Stream stream = modelEntry.Open())
                using (XmlReader reader = XmlReader.Create(stream))
                {
                    RawMeshObject currentObj = null;
                    bool inMesh = false;

                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.Element)
                        {
                            string local = reader.LocalName;
                            if (local == "base")
                            {
                                int idx = materials.Count;
                                string mName = reader.GetAttribute("name") ?? $"Mat_{idx}";
                                string hex = reader.GetAttribute("displaycolor") ?? "#FFFFFFFF";
                                GetSurfaceProperties(mName, out float smoothness, out bool doubleSided);
                                materials.Add(new BaseMatDef
                                {
                                    index = idx,
                                    name = mName,
                                    hexColor = hex,
                                    smoothness = smoothness,
                                    doubleSided = doubleSided
                                });
                            }
                            else if (local == "object")
                            {
                                string idStr = reader.GetAttribute("id");
                                string pidxStr = reader.GetAttribute("pindex");
                                currentObj = new RawMeshObject
                                {
                                    objectId = int.TryParse(idStr, NumberStyles.Integer, inv, out int oid) ? oid : 0,
                                    materialIndex = int.TryParse(pidxStr, NumberStyles.Integer, inv, out int pidx) ? pidx : 0
                                };
                                inMesh = false;
                            }
                            else if (local == "mesh" && currentObj != null)
                            {
                                inMesh = true;
                            }
                            else if (inMesh && local == "vertex" && currentObj != null)
                            {
                                float x = float.Parse(reader.GetAttribute("x") ?? "0", inv);
                                float y = float.Parse(reader.GetAttribute("y") ?? "0", inv);
                                float z = float.Parse(reader.GetAttribute("z") ?? "0", inv);
                                currentObj.verts3mf.Add(new Vector3(x, y, z));
                            }
                            else if (inMesh && local == "triangle" && currentObj != null)
                            {
                                int v1 = int.Parse(reader.GetAttribute("v1") ?? "0", inv);
                                int v2 = int.Parse(reader.GetAttribute("v2") ?? "0", inv);
                                int v3 = int.Parse(reader.GetAttribute("v3") ?? "0", inv);
                                currentObj.tris3mf.Add(v1);
                                currentObj.tris3mf.Add(v2);
                                currentObj.tris3mf.Add(v3);
                            }
                        }
                        else if (reader.NodeType == XmlNodeType.EndElement)
                        {
                            if (reader.LocalName == "object" && currentObj != null)
                            {
                                if (currentObj.verts3mf.Count > 0 && currentObj.tris3mf.Count > 0)
                                {
                                    currentObj.RecalcBounds();
                                    objects.Add(currentObj);
                                }
                                currentObj = null;
                                inMesh = false;
                            }
                        }
                    }
                }
            }

            return objects;
        }

        private static void GetSurfaceProperties(string matName, out float smoothness, out bool doubleSided)
        {
            doubleSided = false;
            smoothness = 0.25f;

            if (matName.Contains("Toprak"))
            {
                smoothness = 0.14f;
                doubleSided = false;
            }
            else if (matName.Contains("Taneleri") || matName.Contains("Tohum"))
            {
                smoothness = 0.68f;
                doubleSided = false;
            }
            else if (matName.Contains("Yaprak") || matName.Contains("Kabuk") || matName.Contains("Filiz"))
            {
                smoothness = matName.Contains("Kuru") || matName.Contains("Saman") ? 0.18f : 0.40f;
                doubleSided = true;
            }
            else if (matName.Contains("Puskul") || matName.Contains("Cicegi"))
            {
                smoothness = 0.30f;
                doubleSided = true;
            }
            else if (matName.Contains("Govde"))
            {
                smoothness = matName.Contains("Olgun") ? 0.24f : 0.36f;
                doubleSided = false;
            }
            else if (matName.Contains("Koku") || matName.Contains("Kocan_Ici"))
            {
                smoothness = 0.24f;
                doubleSided = false;
            }
        }

        private static int FindNearestStage(float xCm)
        {
            int best = 0;
            float bestDist = Mathf.Abs(xCm - StageCentersCm[0]);
            for (int i = 1; i < StageCentersCm.Length; i++)
            {
                float d = Mathf.Abs(xCm - StageCentersCm[i]);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = i;
                }
            }
            return best;
        }

        private static Vector3 ToUnityLocal(Vector3 v3mf, float padCenterXCm)
        {
            return new Vector3(
                (v3mf.x - padCenterXCm) * ScaleCmToMeters,
                v3mf.z * ScaleCmToMeters,
                v3mf.y * ScaleCmToMeters);
        }

        private static Mesh BuildCreasedStageMesh(List<RawMeshObject> pieces, float padCenterXCm, float creaseAngleDeg, string meshName)
        {
            float cosThreshold = Mathf.Cos(creaseAngleDeg * Mathf.Deg2Rad);

            int estVerts = 0;
            int estTris = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                estVerts += pieces[i].verts3mf.Count;
                estTris += pieces[i].tris3mf.Count;
            }

            List<Vector3> outVerts = new List<Vector3>(estVerts + estVerts / 4);
            List<Vector3> outNormals = new List<Vector3>(estVerts + estVerts / 4);
            List<int> outTris = new List<int>(estTris);

            for (int p = 0; p < pieces.Count; p++)
            {
                RawMeshObject src = pieces[p];
                int vCount = src.verts3mf.Count;
                int triCount = src.tris3mf.Count / 3;

                Vector3[] unityPos = new Vector3[vCount];
                List<int>[] vertAdjTris = new List<int>[vCount];
                for (int v = 0; v < vCount; v++)
                {
                    unityPos[v] = ToUnityLocal(src.verts3mf[v], padCenterXCm);
                    vertAdjTris[v] = new List<int>(6);
                }

                Vector3[] faceAreaNormals = new Vector3[triCount];
                Vector3[] faceUnitNormals = new Vector3[triCount];

                for (int t = 0; t < triCount; t++)
                {
                    int i1 = src.tris3mf[t * 3];
                    int i2 = src.tris3mf[t * 3 + 1];
                    int i3 = src.tris3mf[t * 3 + 2];

                    // Reversed winding (i1, i3, i2) converts RH Z-up to Unity LH Y-up with outward normals
                    vertAdjTris[i1].Add(t);
                    vertAdjTris[i3].Add(t);
                    vertAdjTris[i2].Add(t);

                    Vector3 areaN = Vector3.Cross(unityPos[i3] - unityPos[i1], unityPos[i2] - unityPos[i1]);
                    faceAreaNormals[t] = areaN;
                    float mag = areaN.magnitude;
                    faceUnitNormals[t] = mag > 1e-12f ? (areaN / mag) : Vector3.up;
                }

                // Fast check per source vertex: if all incident faces are within creaseAngle, share 1 smooth vertex!
                int[] smoothSharedIdx = new int[vCount];
                for (int v = 0; v < vCount; v++)
                {
                    List<int> adj = vertAdjTris[v];
                    if (adj.Count == 0)
                    {
                        smoothSharedIdx[v] = -1;
                        continue;
                    }

                    bool allSmooth = true;
                    Vector3 refN = faceUnitNormals[adj[0]];
                    for (int a = 1; a < adj.Count; a++)
                    {
                        if (Vector3.Dot(refN, faceUnitNormals[adj[a]]) < cosThreshold)
                        {
                            allSmooth = false;
                            break;
                        }
                    }

                    if (allSmooth)
                    {
                        // Also verify pairwise if adj has > 2 faces so transitive drift doesn't blur sharp corners
                        for (int a = 1; a < adj.Count && allSmooth; a++)
                        {
                            for (int b = a + 1; b < adj.Count; b++)
                            {
                                if (Vector3.Dot(faceUnitNormals[adj[a]], faceUnitNormals[adj[b]]) < cosThreshold)
                                {
                                    allSmooth = false;
                                    break;
                                }
                            }
                        }
                    }

                    if (allSmooth)
                    {
                        Vector3 sumN = Vector3.zero;
                        for (int a = 0; a < adj.Count; a++)
                            sumN += faceAreaNormals[adj[a]];
                        int idx = outVerts.Count;
                        outVerts.Add(unityPos[v]);
                        outNormals.Add(sumN.sqrMagnitude > 1e-20f ? sumN.normalized : refN);
                        smoothSharedIdx[v] = idx;
                    }
                    else
                    {
                        smoothSharedIdx[v] = -1;
                    }
                }

                for (int t = 0; t < triCount; t++)
                {
                    int i1 = src.tris3mf[t * 3];
                    int i3 = src.tris3mf[t * 3 + 2];
                    int i2 = src.tris3mf[t * 3 + 1];

                    outTris.Add(EmitCornerVertex(i1, t, unityPos, vertAdjTris, faceUnitNormals, faceAreaNormals, cosThreshold, smoothSharedIdx, outVerts, outNormals));
                    outTris.Add(EmitCornerVertex(i3, t, unityPos, vertAdjTris, faceUnitNormals, faceAreaNormals, cosThreshold, smoothSharedIdx, outVerts, outNormals));
                    outTris.Add(EmitCornerVertex(i2, t, unityPos, vertAdjTris, faceUnitNormals, faceAreaNormals, cosThreshold, smoothSharedIdx, outVerts, outNormals));
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            if (outVerts.Count > 60000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(outVerts);
            mesh.SetNormals(outNormals);
            mesh.SetTriangles(outTris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int EmitCornerVertex(
            int srcV,
            int triIdx,
            Vector3[] unityPos,
            List<int>[] vertAdjTris,
            Vector3[] faceUnitNormals,
            Vector3[] faceAreaNormals,
            float cosThreshold,
            int[] smoothSharedIdx,
            List<Vector3> outVerts,
            List<Vector3> outNormals)
        {
            if (smoothSharedIdx[srcV] >= 0)
                return smoothSharedIdx[srcV];

            Vector3 myUnit = faceUnitNormals[triIdx];
            Vector3 sumN = Vector3.zero;
            List<int> adj = vertAdjTris[srcV];
            for (int a = 0; a < adj.Count; a++)
            {
                int otherT = adj[a];
                if (otherT == triIdx || Vector3.Dot(myUnit, faceUnitNormals[otherT]) >= cosThreshold)
                {
                    sumN += faceAreaNormals[otherT];
                }
            }

            int idx = outVerts.Count;
            outVerts.Add(unityPos[srcV]);
            outNormals.Add(sumN.sqrMagnitude > 1e-20f ? sumN.normalized : myUnit);
            return idx;
        }

        private static List<RawMeshObject> SplitConnectedComponents(RawMeshObject src)
        {
            int vCount = src.verts3mf.Count;
            int triCount = src.tris3mf.Count / 3;
            List<int>[] vertToTris = new List<int>[vCount];
            for (int i = 0; i < vCount; i++)
                vertToTris[i] = new List<int>(6);

            for (int t = 0; t < triCount; t++)
            {
                vertToTris[src.tris3mf[t * 3]].Add(t);
                vertToTris[src.tris3mf[t * 3 + 1]].Add(t);
                vertToTris[src.tris3mf[t * 3 + 2]].Add(t);
            }

            bool[] visitedVert = new bool[vCount];
            bool[] usedTri = new bool[triCount];
            List<RawMeshObject> parts = new List<RawMeshObject>();
            Queue<int> queue = new Queue<int>();
            int[] remap = new int[vCount];
            for (int i = 0; i < vCount; i++) remap[i] = -1;

            for (int startV = 0; startV < vCount; startV++)
            {
                if (visitedVert[startV] || vertToTris[startV].Count == 0)
                    continue;

                RawMeshObject sub = new RawMeshObject
                {
                    objectId = src.objectId,
                    materialIndex = src.materialIndex
                };

                visitedVert[startV] = true;
                queue.Enqueue(startV);
                List<int> touchedVerts = new List<int>();

                while (queue.Count > 0)
                {
                    int v = queue.Dequeue();
                    remap[v] = sub.verts3mf.Count;
                    sub.verts3mf.Add(src.verts3mf[v]);
                    touchedVerts.Add(v);

                    foreach (int tIdx in vertToTris[v])
                    {
                        int a = src.tris3mf[tIdx * 3];
                        int b = src.tris3mf[tIdx * 3 + 1];
                        int c = src.tris3mf[tIdx * 3 + 2];
                        if (!visitedVert[a]) { visitedVert[a] = true; queue.Enqueue(a); }
                        if (!visitedVert[b]) { visitedVert[b] = true; queue.Enqueue(b); }
                        if (!visitedVert[c]) { visitedVert[c] = true; queue.Enqueue(c); }
                    }
                }

                foreach (int v in touchedVerts)
                {
                    foreach (int tIdx in vertToTris[v])
                    {
                        if (usedTri[tIdx]) continue;
                        usedTri[tIdx] = true;
                        sub.tris3mf.Add(remap[src.tris3mf[tIdx * 3]]);
                        sub.tris3mf.Add(remap[src.tris3mf[tIdx * 3 + 1]]);
                        sub.tris3mf.Add(remap[src.tris3mf[tIdx * 3 + 2]]);
                    }
                }

                foreach (int v in touchedVerts)
                    remap[v] = -1;

                sub.RecalcBounds();
                parts.Add(sub);
            }

            return parts;
        }

        private static Material[] CreateOrUpdateMaterials(List<BaseMatDef> defs)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material[] mats = new Material[defs.Count];

            for (int i = 0; i < defs.Count; i++)
            {
                BaseMatDef d = defs[i];
                if (!ColorUtility.TryParseHtmlString(d.hexColor, out Color col))
                    col = Color.white;

                string path = $"{MaterialsFolder}/Mat_{i:00}_{d.name}.mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(urpLit) { name = $"Mat_{i:00}_{d.name}" };
                    AssetDatabase.CreateAsset(mat, path);
                }
                else
                {
                    mat.shader = urpLit;
                }

                mat.SetColor("_BaseColor", col);
                mat.color = col;
                mat.SetFloat("_Smoothness", d.smoothness);
                mat.SetFloat("_Metallic", d.name.Contains("Taneleri") ? 0.03f : 0.0f);
                mat.SetFloat("_Cull", d.doubleSided ? 0f : 2f);
                EditorUtility.SetDirty(mat);
                mats[i] = mat;
            }

            return mats;
        }

        private static void SaveOrReplaceMeshAsset(Mesh newMesh, string assetPath)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(newMesh, existing);
                existing.name = newMesh.name;
                UnityEngine.Object.DestroyImmediate(newMesh);
            }
            else
            {
                AssetDatabase.CreateAsset(newMesh, assetPath);
            }
        }
    }
}
