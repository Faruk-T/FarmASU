#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FarmASU.Farming;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automated verification tests for modular 2.0m Fence 4-way auto-connection (straight, L-corner,
    /// T-junction, axis-aware gate, auto-disconnect on remove) and straight Click-Drag grid line math.
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Modular Fence & Path Tests
    /// </summary>
    public static class ModularFenceAndPathTests
    {
        [MenuItem("Valley of Legacy/Tests/Run Modular Fence & Path Tests")]
        public static void RunAll()
        {
            int passed = 0;
            int failed = 0;

            Run("Fence Auto-Connect Straight, L-Corner, T-Junction & Auto-Disconnect", TestFenceConnections, ref passed, ref failed);
            Run("Fence Gate Connects Only Along Hinge Axis (Never Blocks Doorway)", TestFenceGateAxis, ref passed, ref failed);
            Run("Cardinal Grid Line Builder (2.0m Straight Rows)", TestCardinalGridLine, ref passed, ref failed);
            Run("Magnetic 90-Degree Panel Corner & Fence-to-Gate Snapping", TestMagneticCornerAndGateSnap, ref passed, ref failed);
            Run("Inline Gate Alignment & Automatic Fence Opening Carving", TestInlineGateCarving, ref passed, ref failed);
            Run("Unified 1.5m World Square Grid (Soil Cells + Exact Border Edges + Corners)", TestWorldSquareGridCellAndEdgeAlignment, ref passed, ref failed);
            Run("Gate Corner Connectors Seamlessly Join Single Fence Posts Without Floating Rails", TestGateCornerConnectorSeamlessRails, ref passed, ref failed);

            Debug.Log($"[ModularFenceAndPathTests] Completed: {passed} passed, {failed} failed.");
        }

        private static void Run(string name, Action test, ref int passed, ref int failed)
        {
            try
            {
                test();
                passed++;
                Debug.Log($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void TestFenceConnections()
        {
            GameObject pCenter = new GameObject("Post_Center");
            GameObject pEast = new GameObject("Post_East");
            GameObject pNorth = new GameObject("Post_North");
            GameObject pWest = new GameObject("Post_West");

            try
            {
                float g = WorldSquareGrid.CellSize; // 1.50m
                Vector3 c0 = WorldSquareGrid.SnapToCornerVertex(new Vector3(99.8f, 0f, 99.8f));
                pCenter.transform.position = c0;
                pEast.transform.position = c0 + new Vector3(g, 0f, 0f);
                pNorth.transform.position = c0 + new Vector3(0f, 0f, g);
                pWest.transform.position = c0 + new Vector3(-g, 0f, 0f);

                ModularFenceNode nCenter = pCenter.AddComponent<ModularFenceNode>();
                nCenter.Configure(isGate: false);
                AssertTrue(nCenter.ActiveConnectionCount == 0, "Isolated post should have 0 rails.");

                ModularFenceNode nEast = pEast.AddComponent<ModularFenceNode>();
                nEast.Configure(isGate: false);
                AssertTrue(nCenter.ActiveConnectionCount == 1 && nEast.ActiveConnectionCount == 1, "Adjacent posts (2m) must auto-connect.");

                ModularFenceNode nNorth = pNorth.AddComponent<ModularFenceNode>();
                nNorth.Configure(isGate: false);
                AssertTrue(nCenter.ActiveConnectionCount == 2, "Adding North post must form 90° L-corner (2 rails).");

                ModularFenceNode nWest = pWest.AddComponent<ModularFenceNode>();
                nWest.Configure(isGate: false);
                AssertTrue(nCenter.ActiveConnectionCount == 3, "Adding West post must form T-junction (3 rails).");

                // Removing East post must automatically retract Center's East rail
                UnityEngine.Object.DestroyImmediate(pEast);
                pEast = null;
                AssertTrue(nCenter.ActiveConnectionCount == 2, "Removing East post must auto-retract Center's East rail.");
            }
            finally
            {
                if (pCenter != null) UnityEngine.Object.DestroyImmediate(pCenter);
                if (pEast != null) UnityEngine.Object.DestroyImmediate(pEast);
                if (pNorth != null) UnityEngine.Object.DestroyImmediate(pNorth);
                if (pWest != null) UnityEngine.Object.DestroyImmediate(pWest);
            }
        }

        private static void TestFenceGateAxis()
        {
            GameObject gateObj = new GameObject("Gate_EW");
            GameObject postWest = new GameObject("Post_W");
            GameObject postNorth = new GameObject("Post_N");

            try
            {
                float g = WorldSquareGrid.CellSize; // 1.50m
                Vector3 g0 = WorldSquareGrid.SnapToCornerVertex(new Vector3(199.8f, 0f, 199.8f));
                gateObj.transform.position = g0;
                gateObj.transform.rotation = Quaternion.identity; // Spans East/West (+X/-X)
                postWest.transform.position = g0 + new Vector3(-g, 0f, 0f);
                postNorth.transform.position = g0 + new Vector3(0f, 0f, g);

                ModularFenceNode gate = gateObj.AddComponent<ModularFenceNode>();
                gate.Configure(isGate: true);

                ModularFenceNode west = postWest.AddComponent<ModularFenceNode>();
                west.Configure(isGate: false);

                ModularFenceNode north = postNorth.AddComponent<ModularFenceNode>();
                north.Configure(isGate: false);

                AssertTrue(west.ActiveConnectionCount == 1, "Post on gate's hinge side (West) must connect cleanly to gate.");
                AssertTrue(north.ActiveConnectionCount == 0, "Post in front of gate doorway (North) must NOT connect across doorway.");
                AssertTrue(gate.ActiveConnectionCount == 0, "Gate itself must not spawn blocking rails.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gateObj);
                UnityEngine.Object.DestroyImmediate(postWest);
                UnityEngine.Object.DestroyImmediate(postNorth);
            }
        }

        private static void TestCardinalGridLine()
        {
            List<Vector3> row = ModularFenceNode.BuildCardinalGridLine(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 1.5f), 2.0f, 16);
            AssertTrue(row.Count == 6, $"Expected 6 tiles from 0 to 10 at 2m step, got {row.Count}.");
            AssertTrue(Mathf.Abs(row[0].x - 0f) < 0.01f && Mathf.Abs(row[5].x - 10f) < 0.01f, "Row endpoints must match exact 2m steps.");
            AssertTrue(Mathf.Abs(row[5].z - 0f) < 0.01f, "Row must lock cleanly to dominant X axis.");
        }

        private static void TestMagneticCornerAndGateSnap()
        {
            GameObject horizontalPanel = new GameObject("Panel_H");
            try
            {
                // Horizontal 4.0m fence panel centered at (300, 0, 300) -> endpoints at ~298.04 and ~301.96
                horizontalPanel.transform.position = new Vector3(300f, 0f, 300f);
                horizontalPanel.transform.rotation = Quaternion.identity;
                FenceSegmentEndpoints segH = horizontalPanel.AddComponent<FenceSegmentEndpoints>();
                segH.Configure(segmentLength: 4.0f, spansLocalX: true, isGate: false);

                Vector3 rightEnd = segH.EndpointB;

                // 1. Vertical 90-degree 4.0m panel aimed near rightEnd must snap its bottom endpoint onto rightEnd!
                bool snappedCorner = FenceSegmentEndpoints.TrySnapToNearestEndpoint(
                    rawHitPos: rightEnd + new Vector3(0.3f, 0f, 2.2f),
                    ghostAxisXZ: Vector3.forward,
                    ghostLength: 4.0f,
                    magnetRadius: 1.65f,
                    out Vector3 cornerCenter,
                    out Vector3 cornerAnchor);

                AssertTrue(snappedCorner, "90-degree vertical fence panel must magnetically snap to horizontal panel endpoint.");
                AssertTrue(Vector3.Distance(cornerAnchor, rightEnd) < 0.01f, "Anchor must match exact horizontal endpoint.");
                AssertTrue(Mathf.Abs(cornerCenter.x - rightEnd.x) < 0.01f, "Vertical panel X must align cleanly with corner endpoint X.");

                // 2. 2.0m Fence Gate aimed near rightEnd must snap its left jamb right onto rightEnd!
                bool snappedGate = FenceSegmentEndpoints.TrySnapToNearestEndpoint(
                    rawHitPos: rightEnd + new Vector3(1.1f, 0f, 0.2f),
                    ghostAxisXZ: Vector3.right,
                    ghostLength: 2.0f,
                    magnetRadius: 1.65f,
                    out Vector3 gateCenter,
                    out Vector3 gateAnchor);

                AssertTrue(snappedGate, "Fence Gate must magnetically snap to wood_fence endpoint.");
                AssertTrue(Vector3.Distance(gateAnchor, rightEnd) < 0.01f, "Gate must anchor onto fence endpoint.");
                AssertTrue(Mathf.Abs(gateCenter.z - rightEnd.z) < 0.01f, "Gate Z must align cleanly with fence row.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(horizontalPanel);
            }
        }

        private static void TestInlineGateCarving()
        {
            GameObject fencePanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fencePanel.name = "TestFencePanel_5m";
            GameObject gateObj = new GameObject("TestFenceGate_2m");

            try
            {
                // 5.0m horizontal fence along X centered at (400, 0.5, 400) -> local mesh spans [-0.5, 0.5] scaled by 5 = 5m
                fencePanel.transform.position = new Vector3(400f, 0.5f, 400f);
                fencePanel.transform.localScale = new Vector3(5.0f, 1.0f, 0.2f);
                FenceSegmentEndpoints fenceSeg = fencePanel.AddComponent<FenceSegmentEndpoints>();
                fenceSeg.AutoMeasureFromRenderers(isGate: false);

                // 1. Aiming a gate near the middle of the fence must snap inline & align yaw = 0 deg
                bool inlineSnap = FenceSegmentEndpoints.TrySnapGateInline(
                    rawHitPos: new Vector3(400.2f, 0f, 400.55f),
                    gateSpansLocalX: true,
                    maxPerpDist: 1.25f,
                    out Vector3 gateSnappedPos,
                    out float alignedYaw);

                AssertTrue(inlineSnap, "Gate aimed at middle of fence must snap inline onto fence centerline.");
                AssertTrue(Mathf.Abs(gateSnappedPos.z - 400f) < 0.01f, "Inline gate Z must project directly onto fence centerline.");
                AssertTrue(Mathf.Abs(Mathf.DeltaAngle(alignedYaw, 0f)) < 1f, $"Expected aligned yaw ~0°, got {alignedYaw}°.");

                // 2. Place a 2.0m gate at the center (400, 0, 400) and carve an opening through the 5.0m fence!
                gateObj.transform.position = new Vector3(400f, 0f, 400f);
                gateObj.transform.rotation = Quaternion.Euler(0f, alignedYaw, 0f);
                FenceSegmentEndpoints gateSeg = gateObj.AddComponent<FenceSegmentEndpoints>();
                gateSeg.Configure(segmentLength: 2.0f, spansLocalX: true, isGate: true);

                int carved = FenceSegmentEndpoints.CarveOpeningForGate(gateSeg);
                AssertTrue(carved == 1, $"Expected 1 overlapping fence panel carved, got {carved}.");

                // Verify the single 5m panel was split into TWO pieces (left + right) with clear doorway gap in the middle!
                FenceSegmentEndpoints[] allSegs = UnityEngine.Object.FindObjectsByType<FenceSegmentEndpoints>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                List<FenceSegmentEndpoints> splitPieces = new List<FenceSegmentEndpoints>();
                for (int i = 0; i < allSegs.Length; i++)
                {
                    if (allSegs[i] != null && !allSegs[i].IsGate && allSegs[i].gameObject.name.StartsWith("TestFencePanel_5m"))
                    {
                        splitPieces.Add(allSegs[i]);
                    }
                }

                AssertTrue(splitPieces.Count == 2, $"Expected 2 split fence pieces (left & right), got {splitPieces.Count}.");
                for (int i = 0; i < splitPieces.Count; i++)
                {
                    AssertTrue(splitPieces[i].HasSliceBounds, "Split fence piece must store SliceBounds for Save/Load persistence.");
                    AssertTrue(splitPieces[i].SegmentLength < 2.2f && splitPieces[i].SegmentLength > 1.0f,
                        $"Expected each split piece ~1.58m long, got {splitPieces[i].SegmentLength:F2}m.");
                    UnityEngine.Object.DestroyImmediate(splitPieces[i].gameObject);
                }
            }
            finally
            {
                if (fencePanel != null) UnityEngine.Object.DestroyImmediate(fencePanel);
                if (gateObj != null) UnityEngine.Object.DestroyImmediate(gateObj);
            }
        }

        private static void TestWorldSquareGridCellAndEdgeAlignment()
        {
            // Soil cell (0, 0) spans [-0.75, +0.75] in both X and Z
            Vector3 soilCell = WorldSquareGrid.SnapToCellCenter(new Vector3(0.2f, 0f, -0.3f));
            AssertTrue(Mathf.Abs(soilCell.x) < 0.001f && Mathf.Abs(soilCell.z) < 0.001f, "Soil cell (0,0) must snap to (0,0).");

            // Aiming near the North border of soil cell (0,0) must snap onto z = +0.75 (horizontal edge)
            WorldSquareGrid.SnapToNearestEdge(new Vector3(0.15f, 0f, 0.65f), spansLocalX: true, out Vector3 northEdge, out float northYaw, out bool northIsHoriz);
            AssertTrue(northIsHoriz, "North border of soil square must snap as horizontal edge.");
            AssertTrue(Mathf.Abs(northEdge.x - 0f) < 0.001f && Mathf.Abs(northEdge.z - 0.75f) < 0.001f, $"Expected North edge (0, 0.75), got {northEdge}.");
            AssertTrue(Mathf.Abs(northYaw - 0f) < 0.01f, "Horizontal edge yaw must be 0 deg.");

            // Aiming near the East border of soil cell (0,0) must snap onto x = +0.75 (vertical edge)
            WorldSquareGrid.SnapToNearestEdge(new Vector3(0.68f, 0f, -0.10f), spansLocalX: true, out Vector3 eastEdge, out float eastYaw, out bool eastIsHoriz);
            AssertTrue(!eastIsHoriz, "East border of soil square must snap as vertical edge.");
            AssertTrue(Mathf.Abs(eastEdge.x - 0.75f) < 0.001f && Mathf.Abs(eastEdge.z - 0f) < 0.001f, $"Expected East edge (0.75, 0), got {eastEdge}.");
            AssertTrue(Mathf.Abs(eastYaw - 90f) < 0.01f, "Vertical edge yaw must be 90 deg.");

            // North edge right endpoint (+0.75, +0.75) and East edge top endpoint (+0.75, +0.75) meet at EXACT corner vertex!
            Vector3 northRightEnd = northEdge + new Vector3(WorldSquareGrid.HalfCell, 0f, 0f);
            Vector3 eastTopEnd = eastEdge + new Vector3(0f, 0f, WorldSquareGrid.HalfCell);
            AssertTrue(Vector3.Distance(northRightEnd, eastTopEnd) < 0.001f, "North and East soil border fences must meet at exact corner vertex (+0.75, +0.75).");

            // Dragging 3 cells East along the North border produces 3 consecutive exact border segments
            List<Vector3> borderRow = WorldSquareGrid.BuildEdgeRow(northEdge, startIsHorizontal: true, new Vector3(3.1f, 0f, 0.8f), 16, out bool rowHoriz);
            AssertTrue(rowHoriz && borderRow.Count == 3, $"Expected 3 horizontal edge segments, got {borderRow.Count}.");
            AssertTrue(Mathf.Abs(borderRow[2].x - 3.0f) < 0.001f && Mathf.Abs(borderRow[2].z - 0.75f) < 0.001f, "Dragged border row must stay exactly on z = +0.75.");
        }

        private static void TestGateCornerConnectorSeamlessRails()
        {
            GameObject gateObj = new GameObject("TestGate_150");
            GameObject postFarEast = new GameObject("TestPost_FarEast");
            GameObject postNorthOfLeft = new GameObject("TestPost_NorthLeft");

            try
            {
                // Place a 1.50m horizontal gate centered on edge (x = 501.0, z = 500.25) -> corners at 500.25 and 501.75
                float g = WorldSquareGrid.CellSize; // 1.50m
                Vector3 cornerA = WorldSquareGrid.SnapToCornerVertex(new Vector3(500.0f, 0f, 500.0f));
                Vector3 cornerB = cornerA + new Vector3(g, 0f, 0f);
                Vector3 gateMid = 0.5f * (cornerA + cornerB);

                gateObj.transform.position = gateMid;
                gateObj.transform.rotation = Quaternion.identity;
                gateObj.transform.localScale = new Vector3(0.757f, 0.90f, 0.85f);
                FenceSegmentEndpoints gateSeg = gateObj.AddComponent<FenceSegmentEndpoints>();
                gateSeg.Configure(segmentLength: 1.52f, spansLocalX: true, isGate: true);
                ModularFenceNode.AttachGateCornerConnectors(gateObj, gateSeg);

                // Place a single fence post 1.50m East of gate's right post (cornerB + g)
                postFarEast.transform.position = cornerB + new Vector3(g, 0f, 0f);
                ModularFenceNode nEast = postFarEast.AddComponent<ModularFenceNode>();
                nEast.Configure(isGate: false);

                // Place a single fence post 1.50m North of gate's left post (cornerA + g in Z)
                postNorthOfLeft.transform.position = cornerA + new Vector3(0f, 0f, g);
                ModularFenceNode nNorth = postNorthOfLeft.AddComponent<ModularFenceNode>();
                nNorth.Configure(isGate: false);

                ModularFenceNode connA = gateObj.transform.Find("GateCornerConnector_A")?.GetComponent<ModularFenceNode>();
                ModularFenceNode connB = gateObj.transform.Find("GateCornerConnector_B")?.GetComponent<ModularFenceNode>();

                AssertTrue(connA != null && connB != null, "Gate must spawn both A and B corner connectors.");
                AssertTrue(nEast.ActiveConnectionCount == 1, "Single post East of gate must connect to gate's right post.");
                AssertTrue(connB.ActiveConnectionCount == 1, "Gate's right post connector must extend matching half-rail East (zero floating half-rail!).");
                AssertTrue(nNorth.ActiveConnectionCount == 1 && connA.ActiveConnectionCount == 1,
                    "Gate's left post connector must form a seamless 90° L-corner with the North post while doorway stays 100% open!");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gateObj);
                UnityEngine.Object.DestroyImmediate(postFarEast);
                UnityEngine.Object.DestroyImmediate(postNorthOfLeft);
            }
        }
    }
}
#endif
