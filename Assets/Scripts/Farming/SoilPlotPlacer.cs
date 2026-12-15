using System;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FarmASU.Farming
{
    /// <summary>
    /// Allows the player to place bought Dry Soil ("soil_untilled") directly onto the valley ground
    /// when selected in the Hotbar (Left-Click to place on a clean 1.6m farm grid).
    /// Also provides SpawnSoilPlotAt() for BuildMenuUI integration.
    /// </summary>
    public class SoilPlotPlacer : MonoBehaviour
    {
        public const string DrySoilItemId = "soil_untilled";
        private const float GridStep = 1.50f;

        public static SoilPlotPlacer Instance { get; private set; }

        [Header("Prefab Reference")]
        [SerializeField] private GameObject _soilPlotPrefab;

        [Header("Placement Tuning")]
        [SerializeField] private float _forwardPlacementDist = 2.4f;

        private HotbarController _hotbar;
        private InventoryController _inventory;
        private GameObject _ghostObj;
        private Renderer _ghostRenderer;
        private Transform _plotsRoot;

        public GameObject SoilPlotPrefab => _soilPlotPrefab;
        public bool IsPlacementPreviewActive => _ghostObj != null && _ghostObj.activeSelf;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyGhost();
        }

        public void SetSoilPlotPrefab(GameObject prefab)
        {
            _soilPlotPrefab = prefab;
        }

        private void Update()
        {
            ResolveRefs();

            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            bool holdingSoil = !modalOpen && !FarmTruckVehicleController.IsPlayerDrivingAnyTruck && IsHoldingDrySoil();

            if (!holdingSoil)
            {
                if (_ghostObj != null && _ghostObj.activeSelf)
                {
                    _ghostObj.SetActive(false);
                }
                return;
            }

            EnsureGhost();
            if (!_ghostObj.activeSelf)
            {
                _ghostObj.SetActive(true);
            }

            Vector3 snapPos = CalculateSnappedGroundPosition(out Vector3 groundNormal);
            bool blocked = IsSpotOccupied(snapPos) || LandExpansionManager.IsPositionBlockedByLockedZone(snapPos, out _);

            Quaternion surfaceRot = AlignRotationToSurface(groundNormal, 0f);
            _ghostObj.transform.position = snapPos + groundNormal * 0.04f;
            _ghostObj.transform.rotation = surfaceRot;
            UpdateGhostColor(!blocked);

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                {
                    return;
                }

                if (blocked)
                {
                    ToastNotificationUI.Show("Bu noktada zaten başka bir parsel veya engel var!", ToastType.Warning);
                    return;
                }

                if (LandExpansionManager.IsPositionBlockedByLockedZone(snapPos, out LandExpansionZoneDef lockedZone))
                {
                    ToastNotificationUI.Show(
                        $"Bu bölge kilitli ({lockedZone.DisplayName})! Satılık tabelasına [E] ile basıp araziyi açabilirsin.",
                        ToastType.Warning);
                    return;
                }

                FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
                if (prog != null && !prog.CanPlaceSoilPlot(FarmSoilPlot.ActivePlotCount))
                {
                    ToastNotificationUI.Show(
                        $"Tarla limitine ulaştın ({FarmSoilPlot.ActivePlotCount}/{prog.MaxSoilPlots})! Seviye atlayarak yeni parseller aç.",
                        ToastType.Warning);
                    return;
                }

                if (TryConsumeDrySoilAndSpawn(snapPos, Quaternion.identity))
                {
                    ToastNotificationUI.Show("Toprak yerleştirildi! Önce Çapa ile çapala, tohum ek ve sula.", ToastType.Success);
                }
                else
                {
                    ToastNotificationUI.Show("Envanterde yerleştirilecek toprak yok!", ToastType.Warning);
                }
            }
        }

        public static bool IsPlacementBlocked(Vector3 groundedWorldPos)
        {
            if (FarmSoilPlot.IsGridCellOccupied(groundedWorldPos))
            {
                return true;
            }

            return IsPhysicsSpotBlocked(groundedWorldPos);
        }

        /// <summary>Spawns one plot after removing one dry-soil stack from inventory (always required).</summary>
        public bool TryConsumeDrySoilAndSpawn(Vector3 worldPos, Quaternion rotation)
        {
            ResolveRefs();

            if (_soilPlotPrefab == null) return false;
            if (IsPlacementBlocked(worldPos)) return false;

            if (_inventory == null || !_inventory.RemoveItem(DrySoilItemId, 1))
            {
                return false;
            }

            SpawnSoilPlotInstance(worldPos, rotation);
            return true;
        }

        public GameObject SpawnSoilPlotInstance(Vector3 worldPos, Quaternion rotation)
        {
            if (_soilPlotPrefab == null) return null;

            if (_plotsRoot == null)
            {
                GameObject existing = GameObject.Find("[FarmPlots]");
                if (existing == null) existing = new GameObject("[FarmPlots]");
                _plotsRoot = existing.transform;
            }

            SampleGroundPointAndNormal(worldPos, out Vector3 groundedPos, out Vector3 normal);
            float yaw = rotation.eulerAngles.y;
            Quaternion slopeAlignedRot = AlignRotationToSurface(normal, yaw);

            // Seat slightly (-0.02m along normal) so sloped edges never float above grass
            Vector3 seatedPos = groundedPos - normal * 0.02f;
            GameObject plot = Instantiate(_soilPlotPrefab, seatedPos, slopeAlignedRot, _plotsRoot);
            plot.name = $"FarmSoilPlot_{Mathf.RoundToInt(groundedPos.x)}_{Mathf.RoundToInt(groundedPos.z)}";
            InteractiveGrassSystem.NotifyObstaclesChanged();
            return plot;
        }

        public static Vector3 SampleGroundHeight(Vector3 pos)
        {
            SampleGroundPointAndNormal(pos, out Vector3 pt, out _);
            return pt;
        }

        public static void SampleGroundPointAndNormal(Vector3 pos, out Vector3 groundPoint, out Vector3 surfaceNormal)
        {
            Terrain t = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindAnyObjectByType<Terrain>();
            if (t != null && t.terrainData != null)
            {
                TerrainData td = t.terrainData;
                Vector3 tPos = t.transform.position;
                float y = t.SampleHeight(pos) + tPos.y;
                groundPoint = new Vector3(pos.x, y, pos.z);

                float normX = Mathf.Clamp01((pos.x - tPos.x) / Mathf.Max(0.001f, td.size.x));
                float normZ = Mathf.Clamp01((pos.z - tPos.z) / Mathf.Max(0.001f, td.size.z));
                surfaceNormal = td.GetInterpolatedNormal(normX, normZ).normalized;
                if (surfaceNormal.sqrMagnitude < 0.001f) surfaceNormal = Vector3.up;
                return;
            }

            groundPoint = new Vector3(pos.x, 0f, pos.z);
            surfaceNormal = Vector3.up;
        }

        public static Quaternion AlignRotationToSurface(Vector3 surfaceNormal, float yawDegrees)
        {
            Vector3 n = surfaceNormal.sqrMagnitude > 0.001f ? surfaceNormal.normalized : Vector3.up;
            return Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yawDegrees, 0f);
        }

        private Vector3 CalculateSnappedGroundPosition(out Vector3 groundNormal)
        {
            Vector3 raw = transform.position + transform.forward * _forwardPlacementDist;

            // Aim directly at the ground point under the center crosshair dot (clamped to comfortable reach)
            Camera cam = Camera.main;
            if (cam != null)
            {
                Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                Terrain terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindAnyObjectByType<Terrain>();
                bool hitGround = false;
                Vector3 hitPoint = raw;

                if (terrain != null)
                {
                    TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
                    if (tc != null && tc.Raycast(ray, out RaycastHit tHit, 30f))
                    {
                        hitPoint = tHit.point;
                        hitGround = true;
                    }
                }

                if (!hitGround)
                {
                    Plane groundPlane = new Plane(Vector3.up, new Vector3(0f, transform.position.y, 0f));
                    if (groundPlane.Raycast(ray, out float enter) && enter > 0f && enter < 30f)
                    {
                        hitPoint = ray.GetPoint(enter);
                        hitGround = true;
                    }
                }

                if (hitGround)
                {
                    Vector3 offsetXZ = new Vector3(hitPoint.x - transform.position.x, 0f, hitPoint.z - transform.position.z);
                    float maxReach = PlacementReach.MaxMeters;
                    if (offsetXZ.magnitude > maxReach)
                    {
                        offsetXZ = offsetXZ.normalized * maxReach;
                    }
                    raw = new Vector3(transform.position.x + offsetXZ.x, hitPoint.y, transform.position.z + offsetXZ.z);
                }
            }

            float sx = Mathf.Round(raw.x / GridStep) * GridStep;
            float sz = Mathf.Round(raw.z / GridStep) * GridStep;
            SampleGroundPointAndNormal(new Vector3(sx, raw.y, sz), out Vector3 pt, out groundNormal);
            return pt;
        }

        private static bool IsSpotOccupied(Vector3 center)
        {
            if (FarmSoilPlot.IsGridCellOccupied(center))
            {
                return true;
            }

            return IsPhysicsSpotBlocked(center);
        }

        private static bool IsPhysicsSpotBlocked(Vector3 center)
        {
            Collider[] hits = Physics.OverlapBox(center + Vector3.up * 0.25f, new Vector3(0.65f, 0.35f, 0.65f));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null) continue;
                if (c.GetComponentInParent<Terrain>() != null) continue;
                if (c.GetComponentInParent<PlayerController>() != null) continue;
                if (c.GetComponentInParent<FarmSoilPlot>() != null) return true;
                if (!c.isTrigger) return true;
            }

            return false;
        }

        private bool IsHoldingDrySoil()
        {
            if (_hotbar == null) return false;
            var (slot, def) = _hotbar.GetSelectedItem();
            return !slot.IsEmpty && def != null && string.Equals(def.Id, DrySoilItemId, StringComparison.OrdinalIgnoreCase);
        }

        private void EnsureGhost()
        {
            if (_ghostObj != null) return;

            _ghostObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ghostObj.name = "DrySoil_PlacementGhost";
            _ghostObj.transform.localScale = new Vector3(1.5f, 0.08f, 1.5f);

            Collider col = _ghostObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _ghostRenderer = _ghostObj.GetComponent<Renderer>();
            if (_ghostRenderer != null && _ghostRenderer.sharedMaterial != null)
            {
                Material mat = new Material(_ghostRenderer.sharedMaterial);
                _ghostRenderer.sharedMaterial = mat;
            }
        }

        private void UpdateGhostColor(bool valid)
        {
            if (_ghostRenderer == null || _ghostRenderer.sharedMaterial == null) return;
            Color c = valid ? new Color(0.35f, 0.85f, 0.38f, 0.65f) : new Color(0.88f, 0.28f, 0.22f, 0.65f);
            _ghostRenderer.sharedMaterial.color = c;
            if (_ghostRenderer.sharedMaterial.HasProperty("_BaseColor"))
            {
                _ghostRenderer.sharedMaterial.SetColor("_BaseColor", c);
            }
        }

        private void DestroyGhost()
        {
            if (_ghostObj != null)
            {
                Destroy(_ghostObj);
                _ghostObj = null;
                _ghostRenderer = null;
            }
        }

        private void ResolveRefs()
        {
            if (_hotbar == null) _hotbar = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryController>();
        }
    }
}
