using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.Environment
{
    public readonly struct LandExpansionZoneDef
    {
        public readonly string ZoneId;
        public readonly string DisplayName;
        public readonly string Description;
        public readonly int GridX;
        public readonly int GridZ;
        public readonly int Ring; // 1..4 (96 total contiguous 15m x 15m squares)
        public readonly Vector3 Center;
        public readonly Vector2 SizeXZ;
        public readonly Vector3 SignLocalOffset;
        public readonly float SignYaw;
        public readonly int RequiredLevel;
        public readonly int GoldCost;
        public readonly int BonusSoilPlots;
        public readonly string BonusFruitTreeId;

        public Vector3 SignWorldPosition => Center + SignLocalOffset;

        public LandExpansionZoneDef(
            string zoneId,
            string displayName,
            string description,
            int gridX,
            int gridZ,
            int ring,
            Vector3 center,
            Vector2 sizeXZ,
            Vector3 signLocalOffset,
            float signYaw,
            int requiredLevel,
            int goldCost,
            int bonusSoilPlots,
            string bonusFruitTreeId = null)
        {
            ZoneId = zoneId;
            DisplayName = displayName;
            Description = description;
            GridX = gridX;
            GridZ = gridZ;
            Ring = ring;
            Center = center;
            SizeXZ = sizeXZ;
            SignLocalOffset = signLocalOffset;
            SignYaw = signYaw;
            RequiredLevel = Mathf.Max(1, requiredLevel);
            GoldCost = Mathf.Max(0, goldCost);
            BonusSoilPlots = Mathf.Max(0, bonusSoilPlots);
            BonusFruitTreeId = bonusFruitTreeId;
        }

        public bool ContainsWorldXZ(Vector3 worldPos)
        {
            float halfX = SizeXZ.x * 0.5f;
            float halfZ = SizeXZ.y * 0.5f;
            return worldPos.x >= Center.x - halfX && worldPos.x <= Center.x + halfX &&
                   worldPos.z >= Center.z - halfZ && worldPos.z <= Center.z + halfZ;
        }
    }

    /// <summary>
    /// Physical 3D "SATILIK ARAZİ" wooden signpost standing at the inner edge of a locked expansion square.
    /// Pressing [E] opens LandExpansionUI for that square.
    /// </summary>
    public class LandExpansionSignInteractable : MonoBehaviour, IInteractable
    {
        public string ZoneId { get; private set; }
        private Transform _floatingMarker;
        private float _bobTime;

        public string InteractionPrompt
        {
            get
            {
                if (LandExpansionManager.TryGetDefinition(ZoneId, out LandExpansionZoneDef def))
                {
                    LandExpansionManager mgr = LandExpansionManager.Instance;
                    if (mgr != null && !mgr.IsAdjacentToUnlockedLand(def))
                    {
                        return $"{def.DisplayName} — Önce Bitişik Parseli Aç";
                    }
                    return $"Satılık Arazi: {def.DisplayName} ({def.GoldCost}g · +{def.BonusSoilPlots} Parsel)";
                }
                return "Satılık Arazi İncele";
            }
        }

        public void Configure(string zoneId, Transform floatingMarker)
        {
            ZoneId = zoneId;
            _floatingMarker = floatingMarker;
        }

        private void Update()
        {
            if (_floatingMarker != null && _floatingMarker.gameObject.activeSelf)
            {
                _bobTime += Time.deltaTime;
                Vector3 lp = _floatingMarker.localPosition;
                _floatingMarker.localPosition = new Vector3(lp.x, 2.34f + Mathf.Sin(_bobTime * 3.0f) * 0.09f, lp.z);
                _floatingMarker.Rotate(0f, 70f * Time.deltaTime, 0f);
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            LandExpansionManager mgr = LandExpansionManager.Instance;
            return mgr == null || !mgr.IsZoneUnlocked(ZoneId);
        }

        public void Interact(GameObject interactor)
        {
            LandExpansionUI ui = LandExpansionUI.EnsureCreated();
            if (ui != null)
            {
                ui.OpenForZone(ZoneId);
            }
        }
    }

    /// <summary>
    /// Phase 8+ Farm Land Expansion Manager (4 Progressive Rings = 96 Contiguous 15m x 15m Squares):
    /// - Central 2x2 starter village (30m x 30m, x in [-18..+12], z in [-9..+21], center (-3, +6)) is unlocked from Day 1.
    /// - Ring 1 (12 squares), Ring 2 (20 squares), Ring 3 (28 squares), Ring 4 (36 squares) = 96 squares (150m x 150m).
    /// - Every 15m square aligns cleanly to 10x10 cells of the 1.50m WorldSquareGrid.
    /// - Lazy Progressive Frontier Visuals: ONLY locked squares currently bordering unlocked land spawn/show their
    ///   ropes, corner stakes, and "SATILIK ARAZİ" signpost! Unlocking 1st reveals 2nd, 2nd reveals 3rd, 3rd reveals 4th.
    /// - Wild trees & boulders inside any locked square cannot be chopped/mined until that square is unlocked.
    /// </summary>
    public class LandExpansionManager : MonoBehaviour
    {
        public const float TileSize = 15.0f;           // 10 x 1.50m WorldSquareGrid cells
        public const float OriginTileCenterX = -10.5f; // gx=0 -> [-18..-3], gx=1 -> [-3..+12]
        public const float OriginTileCenterZ = -1.5f;  // gz=0 -> [-9..+6],  gz=1 -> [+6..+21]
        public const int MaxRingCount = 4;             // 4 rings around 2x2 starter -> 10x10 minus 2x2 = 96 squares
        public const int GridMin = 0 - MaxRingCount;   // -4 (left edge = -78m)
        public const int GridMax = 1 + MaxRingCount;   // +5 (right edge = +72m)
        public const float VillageCenterX = -3.0f;
        public const float VillageCenterZ = 6.0f;
        public const float OuterHalfExtent = TileSize * (1 + MaxRingCount); // 75.0m from village center (-3, +6)

        public static LandExpansionManager Instance { get; private set; }

        private static readonly LandExpansionZoneDef[] Zones = BuildProgressiveRingZones();

        private readonly HashSet<string> _unlockedZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _zoneBarrierVisuals = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

        private Material _sharedStakeMat;
        private Material _sharedRopeMat;
        private Material _sharedSignBoardMat;
        private Material _sharedGoldMarkerMat;

        public int UnlockedZoneCount => _unlockedZones.Count;
        public int TotalZoneCount => Zones.Length;

        public int TotalBonusSoilPlots
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Zones.Length; i++)
                {
                    if (_unlockedZones.Contains(Zones[i].ZoneId))
                    {
                        total += Zones[i].BonusSoilPlots;
                    }
                }
                return total;
            }
        }

        public event Action<string> OnZoneUnlocked;

        private static LandExpansionZoneDef[] BuildProgressiveRingZones()
        {
            List<LandExpansionZoneDef> list = new List<LandExpansionZoneDef>(96);

            for (int gz = GridMin; gz <= GridMax; gz++)
            {
                for (int gx = GridMin; gx <= GridMax; gx++)
                {
                    if (IsStarterCenterTile(gx, gz)) continue;

                    int dx = gx < 0 ? -gx : (gx > 1 ? gx - 1 : 0);
                    int dz = gz < 0 ? -gz : (gz > 1 ? gz - 1 : 0);
                    int ring = Mathf.Max(dx, dz); // 1, 2, 3, or 4
                    bool isCorner = dx == ring && dz == ring;

                    Vector3 center = new Vector3(
                        OriginTileCenterX + gx * TileSize,
                        0f,
                        OriginTileCenterZ + gz * TileSize);

                    // Place signpost on the inner edge facing toward the village center (-3, 0, +6)
                    Vector3 toCenter = new Vector3(VillageCenterX - center.x, 0f, VillageCenterZ - center.z);
                    Vector3 signOffset;
                    float signYaw;
                    float edgeDist = TileSize * 0.5f - 0.65f;
                    if (Mathf.Abs(toCenter.x) >= Mathf.Abs(toCenter.z))
                    {
                        float sx = Mathf.Sign(toCenter.x);
                        signOffset = new Vector3(sx * edgeDist, 0f, 0f);
                        signYaw = sx < 0f ? -90f : 90f;
                    }
                    else
                    {
                        float sz = Mathf.Sign(toCenter.z);
                        signOffset = new Vector3(0f, 0f, sz * edgeDist);
                        signYaw = sz < 0f ? 180f : 0f;
                    }

                    string dirName = GetCompassRegionName(gx, gz);
                    string zoneId = GetStableZoneId(gx, gz);
                    string displayName;
                    string description;
                    int reqLevel;
                    int goldCost;
                    int bonusPlots;
                    string bonusTree = null;

                    if (zoneId == "east_orchard")
                    {
                        displayName = "Doğu Meyve Bahçesi";
                        description = "Güneş alan bereketli doğu parseli. Açıldığında +5 tarla kapasitesi ve 1 ücretsiz Elma Ağacı fidanı kazandırır!";
                        reqLevel = 2;
                        goldCost = 120;
                        bonusPlots = 5;
                        bonusTree = FruitTreeCatalog.AppleTreeId;
                    }
                    else if (gx == 1 && gz == 2)
                    {
                        displayName = "Kuzey Kiraz Bahçesi";
                        description = "Dağ manzaralı verimli kuzey yamacı. +6 tarla kapasitesi ve 1 ücretsiz Kiraz Ağacı fidanı kazandırır!";
                        reqLevel = 4;
                        goldCost = 220;
                        bonusPlots = 6;
                        bonusTree = FruitTreeCatalog.CherryTreeId;
                    }
                    else
                    {
                        switch (ring)
                        {
                            case 1:
                                displayName = $"{dirName} Parseli";
                                description = "Köyün hemen bitişiğinde verimli genişleme alanı. Açtıktan sonra ağaç ve kayaları Balta/Kazma ile temizleyebilirsin.";
                                reqLevel = isCorner ? 3 : 2;
                                goldCost = isCorner ? 180 : 140;
                                bonusPlots = 5;
                                break;
                            case 2:
                                displayName = $"Orta {dirName} Ormanı";
                                description = "İkinci halka ormanlık arazi. Açıldığında arkasındaki 3. halka parseller de görünür olur!";
                                reqLevel = 4;
                                goldCost = isCorner ? 300 : 240;
                                bonusPlots = 6;
                                break;
                            case 3:
                                displayName = $"Geniş {dirName} Korusu";
                                description = "Üçüncü halka büyük vadi korusu. Açıldığında dağ eteklerindeki 4. halka parseller açılır!";
                                reqLevel = 5;
                                goldCost = isCorner ? 440 : 360;
                                bonusPlots = 7;
                                break;
                            default: // Ring 4
                                displayName = $"Dağ Eteği {dirName} Ovası";
                                description = "Vadi dağlarının hemen dibindeki en geniş uç parsel! Büyük meyve bahçeleri ve çiftlik yapıları için ideal.";
                                reqLevel = 6;
                                goldCost = isCorner ? 600 : 500;
                                bonusPlots = 8;
                                if (gx == 5 && gz == 0) bonusTree = FruitTreeCatalog.AppleTreeId;
                                else if (gx == -4 && gz == 1) bonusTree = FruitTreeCatalog.CherryTreeId;
                                break;
                        }
                    }

                    list.Add(new LandExpansionZoneDef(
                        zoneId,
                        displayName,
                        description,
                        gx,
                        gz,
                        ring,
                        center,
                        new Vector2(TileSize, TileSize),
                        signOffset,
                        signYaw,
                        reqLevel,
                        goldCost,
                        bonusPlots,
                        bonusTree));
                }
            }

            return list.ToArray();
        }

        public static bool IsStarterCenterTile(int gx, int gz)
        {
            return gx >= 0 && gx <= 1 && gz >= 0 && gz <= 1;
        }

        public static bool IsInsideStarterVillageBounds(Vector3 worldPos)
        {
            return worldPos.x >= -18.0f && worldPos.x <= 12.0f &&
                   worldPos.z >= -9.0f && worldPos.z <= 21.0f;
        }

        public static bool IsInsideExpansionGridBounds(Vector3 worldPos)
        {
            return Mathf.Abs(worldPos.x - VillageCenterX) <= OuterHalfExtent &&
                   Mathf.Abs(worldPos.z - VillageCenterZ) <= OuterHalfExtent;
        }

        private static string GetStableZoneId(int gx, int gz)
        {
            if (gx == 2 && gz == 0) return "east_orchard";
            if (gx == 0 && gz == -1) return "south_meadow";
            if (gx == -1 && gz == 0) return "west_pasture";
            if (gx == 0 && gz == 2) return "north_valley";
            return $"tile_{gx}_{gz}";
        }

        private static string GetCompassRegionName(int gx, int gz)
        {
            string ns = gz >= 2 ? "Kuzey" : (gz <= -1 ? "Güney" : string.Empty);
            string ew = gx >= 2 ? "Doğu" : (gx <= -1 ? "Batı" : string.Empty);
            if (!string.IsNullOrEmpty(ns) && !string.IsNullOrEmpty(ew)) return $"{ns}{ew.ToLowerInvariant()}";
            if (!string.IsNullOrEmpty(ns)) return ns;
            if (!string.IsNullOrEmpty(ew)) return ew;
            return "Merkez";
        }

        public static LandExpansionZoneDef[] GetAllDefinitions() => Zones;

        public static bool TryGetDefinition(string zoneId, out LandExpansionZoneDef def)
        {
            for (int i = 0; i < Zones.Length; i++)
            {
                if (string.Equals(Zones[i].ZoneId, zoneId, StringComparison.OrdinalIgnoreCase))
                {
                    def = Zones[i];
                    return true;
                }
            }
            def = default;
            return false;
        }

        public static LandExpansionManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            LandExpansionManager existing = FindAnyObjectByType<LandExpansionManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[LandExpansionManager]");
            Instance = go.AddComponent<LandExpansionManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            RebuildAllZoneVisuals();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool IsZoneUnlocked(string zoneId)
        {
            return !string.IsNullOrEmpty(zoneId) && _unlockedZones.Contains(zoneId);
        }

        public bool IsTileUnlocked(int gx, int gz)
        {
            if (IsStarterCenterTile(gx, gz)) return true;
            return _unlockedZones.Contains(GetStableZoneId(gx, gz));
        }

        /// <summary>
        /// Ring 1 tiles surround the starter village and are immediately visible/purchasable.
        /// Ring 2, 3, and 4 tiles become visible and purchasable as soon as ANY orthogonally adjacent tile is unlocked!
        /// </summary>
        public bool IsAdjacentToUnlockedLand(LandExpansionZoneDef def)
        {
            if (def.Ring <= 1) return true;
            return IsTileUnlocked(def.GridX + 1, def.GridZ) ||
                   IsTileUnlocked(def.GridX - 1, def.GridZ) ||
                   IsTileUnlocked(def.GridX, def.GridZ + 1) ||
                   IsTileUnlocked(def.GridX, def.GridZ - 1);
        }

        public bool IsBarrierCurrentlyVisible(string zoneId)
        {
            return _zoneBarrierVisuals.TryGetValue(zoneId, out GameObject go) && go != null && go.activeSelf;
        }

        /// <summary>
        /// Returns true if the world XZ coordinate falls inside an expansion square that has NOT been purchased yet.
        /// Works for ALL locked rings (even outer hidden ones).
        /// </summary>
        public bool IsPositionInLockedZone(Vector3 worldPos, out LandExpansionZoneDef lockedZone)
        {
            for (int i = 0; i < Zones.Length; i++)
            {
                if (!_unlockedZones.Contains(Zones[i].ZoneId) && Zones[i].ContainsWorldXZ(worldPos))
                {
                    lockedZone = Zones[i];
                    return true;
                }
            }

            lockedZone = default;
            return false;
        }

        public static bool IsPositionBlockedByLockedZone(Vector3 worldPos, out LandExpansionZoneDef lockedZone)
        {
            if (Instance != null)
            {
                return Instance.IsPositionInLockedZone(worldPos, out lockedZone);
            }
            lockedZone = default;
            return false;
        }

        public bool CanPurchaseZone(string zoneId, out string blockReason)
        {
            blockReason = string.Empty;
            if (!TryGetDefinition(zoneId, out LandExpansionZoneDef def))
            {
                blockReason = "Geçersiz arazi bölgesi.";
                return false;
            }

            if (_unlockedZones.Contains(def.ZoneId))
            {
                blockReason = "Bu arazi zaten açılmış.";
                return false;
            }

            if (!GameTestMode.UnlimitedResources && !IsAdjacentToUnlockedLand(def))
            {
                blockReason = "Önce bu alana bitişik bir iç parseli satın almalısın.";
                return false;
            }

            int level = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            if (!GameTestMode.UnlimitedResources && level < def.RequiredLevel)
            {
                blockReason = $"Seviye {def.RequiredLevel} gerekli (Mevcut: Seviye {level}).";
                return false;
            }

            int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null && gold < def.GoldCost)
            {
                blockReason = $"{def.GoldCost}g Altın gerekli (Mevcut: {gold}g).";
                return false;
            }

            return true;
        }

        public bool TryPurchaseZone(string zoneId, bool spawnBonusTree = true)
        {
            if (!TryGetDefinition(zoneId, out LandExpansionZoneDef def)) return false;
            if (!CanPurchaseZone(zoneId, out string reason))
            {
                if (!string.IsNullOrEmpty(reason))
                {
                    ToastNotificationUI.Show(reason, ToastType.Warning);
                }
                return false;
            }

            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null && def.GoldCost > 0)
            {
                if (ClockAndGoldHUD.Instance.CurrentGold < def.GoldCost)
                {
                    return false;
                }
                ClockAndGoldHUD.Instance.AddGold(-def.GoldCost);
            }

            _unlockedZones.Add(def.ZoneId);
            RemoveZoneBarrierVisual(def.ZoneId);
            SyncVisibleFrontierBarriers();

            if (spawnBonusTree && !string.IsNullOrEmpty(def.BonusFruitTreeId))
            {
                SpawnBonusOrchardTree(def);
            }

            FarmAudioAndVfxFeedback.PlayCoinReward();
            FarmProgressionManager.Instance?.AddXP(15);

            string treeBonusText = !string.IsNullOrEmpty(def.BonusFruitTreeId)
                ? $" + 1 ücretsiz {FruitTreeCatalog.GetSpec(def.BonusFruitTreeId).DisplayName}!"
                : "!";

            ToastNotificationUI.Show(
                $"{def.DisplayName} açıldı! +{def.BonusSoilPlots} Tarla Parseli kapasitesi{treeBonusText}",
                ToastType.Success);

            StarterQuestManager.Instance?.NotifyLandExpanded();
            OnZoneUnlocked?.Invoke(def.ZoneId);
            return true;
        }

        public void ResetForNewGame()
        {
            _unlockedZones.Clear();
            RebuildAllZoneVisuals();
        }

        public void LoadUnlockedZones(string[] zoneIds)
        {
            _unlockedZones.Clear();
            if (zoneIds != null)
            {
                for (int i = 0; i < zoneIds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(zoneIds[i]) && TryGetDefinition(zoneIds[i], out LandExpansionZoneDef def))
                    {
                        _unlockedZones.Add(def.ZoneId);
                    }
                }
            }
            RebuildAllZoneVisuals();
        }

        public string[] ExportUnlockedZones()
        {
            string[] arr = new string[_unlockedZones.Count];
            _unlockedZones.CopyTo(arr);
            return arr;
        }

        public void RebuildAllZoneVisuals()
        {
            foreach (KeyValuePair<string, GameObject> kvp in _zoneBarrierVisuals)
            {
                if (kvp.Value != null)
                {
                    if (Application.isPlaying) Destroy(kvp.Value);
                    else DestroyImmediate(kvp.Value);
                }
            }
            _zoneBarrierVisuals.Clear();

            SyncVisibleFrontierBarriers();
        }

        /// <summary>
        /// Spawns barrier visuals lazily ONLY for locked squares currently bordering unlocked land!
        /// Outer rings stay completely hidden (no ropes, stakes, or signposts) until the square in front is purchased.
        /// </summary>
        private void SyncVisibleFrontierBarriers()
        {
            EnsureSharedMaterials();

            for (int i = 0; i < Zones.Length; i++)
            {
                LandExpansionZoneDef def = Zones[i];
                bool shouldShow = !_unlockedZones.Contains(def.ZoneId) && IsAdjacentToUnlockedLand(def);

                if (shouldShow)
                {
                    if (!_zoneBarrierVisuals.TryGetValue(def.ZoneId, out GameObject existing) || existing == null)
                    {
                        _zoneBarrierVisuals[def.ZoneId] = BuildLockedZoneBarrier(def);
                    }
                    else if (!existing.activeSelf)
                    {
                        existing.SetActive(true);
                    }
                }
                else
                {
                    RemoveZoneBarrierVisual(def.ZoneId);
                }
            }
        }

        private void RemoveZoneBarrierVisual(string zoneId)
        {
            if (_zoneBarrierVisuals.TryGetValue(zoneId, out GameObject go) && go != null)
            {
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            _zoneBarrierVisuals.Remove(zoneId);
        }

        private void SpawnBonusOrchardTree(LandExpansionZoneDef def)
        {
            BuildMenuUI buildMenu = BuildMenuUI.Instance != null
                ? BuildMenuUI.Instance
                : FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
            if (buildMenu == null) return;

            Vector3 snapped = WorldSquareGrid.SnapToCellCenter(def.Center);
            SoilPlotPlacer.SampleGroundPointAndNormal(snapped, out Vector3 grounded, out _);
            buildMenu.SpawnSavedStructure(def.BonusFruitTreeId, grounded, 0f);
        }

        private void EnsureSharedMaterials()
        {
            if (_sharedStakeMat == null) _sharedStakeMat = CreateMat(new Color32(108, 70, 38, 255));
            if (_sharedRopeMat == null) _sharedRopeMat = CreateMat(new Color32(214, 186, 126, 255));
            if (_sharedSignBoardMat == null) _sharedSignBoardMat = CreateMat(new Color32(186, 142, 82, 255));
            if (_sharedGoldMarkerMat == null) _sharedGoldMarkerMat = CreateMat(new Color32(246, 204, 64, 255));
        }

        private GameObject BuildLockedZoneBarrier(LandExpansionZoneDef def)
        {
            GameObject root = new GameObject($"ExpansionZone_{def.ZoneId}");
            root.transform.SetParent(transform, false);

            SoilPlotPlacer.SampleGroundPointAndNormal(def.Center, out Vector3 groundedCenter, out _);
            root.transform.position = groundedCenter;

            float hx = def.SizeXZ.x * 0.5f;
            float hz = def.SizeXZ.y * 0.5f;

            Vector3[] stakes =
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3( hx, 0f, -hz),
                new Vector3( hx, 0f,  hz),
                new Vector3(-hx, 0f,  hz)
            };

            for (int i = 0; i < stakes.Length; i++)
            {
                AddPart(root.transform, $"Stake_{i}", PrimitiveType.Cylinder,
                    stakes[i] + new Vector3(0f, 0.50f, 0f), new Vector3(0.14f, 0.50f, 0.14f), _sharedStakeMat);
            }

            AddPart(root.transform, "Rope_North", PrimitiveType.Cube, new Vector3(0f, 0.68f,  hz), new Vector3(def.SizeXZ.x, 0.055f, 0.055f), _sharedRopeMat);
            AddPart(root.transform, "Rope_South", PrimitiveType.Cube, new Vector3(0f, 0.68f, -hz), new Vector3(def.SizeXZ.x, 0.055f, 0.055f), _sharedRopeMat);
            AddPart(root.transform, "Rope_East",  PrimitiveType.Cube, new Vector3( hx, 0.68f, 0f), new Vector3(0.055f, 0.055f, def.SizeXZ.y), _sharedRopeMat);
            AddPart(root.transform, "Rope_West",  PrimitiveType.Cube, new Vector3(-hx, 0.68f, 0f), new Vector3(0.055f, 0.055f, def.SizeXZ.y), _sharedRopeMat);

            GameObject signRoot = new GameObject($"Signpost_{def.ZoneId}");
            signRoot.transform.SetParent(root.transform, false);
            signRoot.transform.localPosition = def.SignLocalOffset;
            signRoot.transform.localRotation = Quaternion.Euler(0f, def.SignYaw, 0f);

            AddPart(signRoot.transform, "SignPost", PrimitiveType.Cylinder, new Vector3(0f, 0.85f, 0f), new Vector3(0.14f, 0.85f, 0.14f), _sharedStakeMat);
            AddPart(signRoot.transform, "SignFrame", PrimitiveType.Cube, new Vector3(0f, 1.50f, 0f), new Vector3(1.36f, 0.74f, 0.10f), _sharedStakeMat);
            AddPart(signRoot.transform, "SignFace", PrimitiveType.Cube, new Vector3(0f, 1.50f, 0.045f), new Vector3(1.20f, 0.58f, 0.04f), _sharedSignBoardMat);

            GameObject marker = AddPart(signRoot.transform, "BeaconMarker", PrimitiveType.Cube,
                new Vector3(0f, 2.34f, 0f), new Vector3(0.26f, 0.26f, 0.26f), _sharedGoldMarkerMat);
            marker.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);

            BoxCollider trigger = signRoot.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.15f, 0.35f);
            trigger.size = new Vector3(2.2f, 2.2f, 2.2f);

            LandExpansionSignInteractable interactable = signRoot.AddComponent<LandExpansionSignInteractable>();
            interactable.Configure(def.ZoneId, marker.transform);

            return root;
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Material CreateMat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.enableInstancing = true;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            return mat;
        }
    }

    /// <summary>
    /// Cozy Rustic purchase confirmation modal opened when pressing [E] at a locked Land Expansion signpost.
    /// </summary>
    public class LandExpansionUI : MonoBehaviour, IModalUI
    {
        public static LandExpansionUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _descText;
        private TextMeshProUGUI _detailsText;
        private Button _buyButton;
        private Image _buyButtonBg;
        private TextMeshProUGUI _buyButtonLabel;

        private string _activeZoneId;
        private bool _isOpen;

        public string WindowId => "LandExpansionUI";
        public bool IsOpen => _isOpen;

        public static LandExpansionUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            LandExpansionUI existing = FindAnyObjectByType<LandExpansionUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ClockAndGoldHUD.Instance != null
                ? ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>()
                : FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude);
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("LandExpansionUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<LandExpansionUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenForZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return;
            _activeZoneId = zoneId;
            RefreshView();

            if (UIManager.Instance != null) UIManager.Instance.OpenModal(this);
            else Open();
        }

        public void Open()
        {
            _isOpen = true;
            if (_modalRoot != null)
            {
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);
            }
        }

        public void Close()
        {
            _isOpen = false;
            _activeZoneId = null;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void RefreshView()
        {
            if (!LandExpansionManager.TryGetDefinition(_activeZoneId, out LandExpansionZoneDef def)) return;

            LandExpansionManager mgr = LandExpansionManager.EnsureInstance();
            bool canBuy = mgr.CanPurchaseZone(def.ZoneId, out string blockReason);
            bool adjacentOk = mgr.IsAdjacentToUnlockedLand(def) || GameTestMode.UnlimitedResources;

            int curLevel = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            int curGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            string adjColor = adjacentOk ? "#2C6B2F" : "#9E2A22";
            string lvlColor = (curLevel >= def.RequiredLevel || GameTestMode.UnlimitedResources) ? "#2C6B2F" : "#9E2A22";
            string goldColor = (curGold >= def.GoldCost || GameTestMode.UnlimitedResources) ? "#2C6B2F" : "#9E2A22";

            if (_titleText != null) _titleText.text = $"SATILIK ARAZİ — {def.DisplayName}";
            if (_descText != null) _descText.text = def.Description;
            if (_detailsText != null)
            {
                string bonusLine = !string.IsNullOrEmpty(def.BonusFruitTreeId)
                    ? $"\n• Bonus Fidan: <b>1× {FruitTreeCatalog.GetSpec(def.BonusFruitTreeId).DisplayName}</b>"
                    : string.Empty;
                string adjLine = def.Ring > 1
                    ? $"<color={adjColor}>• Bitişik Parsel: {(adjacentOk ? "Açık ✓" : "Önce bitişik iç parseli aç")}</color>\n"
                    : string.Empty;

                _detailsText.text =
                    $"<b>Gereksinimler (Halka {def.Ring}/{LandExpansionManager.MaxRingCount}):</b>\n" +
                    adjLine +
                    $"<color={lvlColor}>• Çiftlik Seviyesi: {curLevel}/{def.RequiredLevel}</color>\n" +
                    $"<color={goldColor}>• Fiyat: {def.GoldCost}g (Kasa: {curGold}g)</color>\n\n" +
                    $"<b>Kazanımlar:</b>\n" +
                    $"• Tarla Kapasitesi: <b>+{def.BonusSoilPlots} Parsel</b>\n" +
                    $"• {def.SizeXZ.x:0}m × {def.SizeXZ.y:0}m İnşa & Tarım Alanı (+ ağaç/kaya temizleme izni){bonusLine}";
            }

            if (_buyButton != null) _buyButton.interactable = canBuy;
            if (_buyButtonBg != null) _buyButtonBg.color = canBuy ? new Color32(58, 140, 56, 255) : new Color32(138, 126, 108, 235);
            if (_buyButtonLabel != null)
            {
                _buyButtonLabel.text = canBuy
                    ? $"ARAZİYİ SATIN AL ({def.GoldCost}g)"
                    : (string.IsNullOrEmpty(blockReason) ? "KİLİTLİ" : "KOŞULLAR EKSİK");
            }
        }

        private void BuildUI()
        {
            RectTransform rt = GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _modalRoot = new GameObject("LandExpansionModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            RectTransform rootRt = _modalRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            _modalRoot.GetComponent<Image>().color = new Color32(18, 14, 10, 155);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
            card.transform.SetParent(_modalRoot.transform, false);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(560f, 400f);
            card.GetComponent<Image>().color = new Color32(246, 234, 204, 255);
            Outline ol = card.GetComponent<Outline>();
            ol.effectColor = new Color32(94, 58, 28, 255);
            ol.effectDistance = new Vector2(4f, -4f);

            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(card.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 58f);
            header.GetComponent<Image>().color = new Color32(96, 58, 28, 255);

            _titleText = CreateText(header.transform, "Title", 20, FontStyles.Bold, new Color32(255, 240, 200, 255), TextAlignmentOptions.Center);
            Stretch(_titleText.rectTransform, 14f, 6f, 14f, 6f);

            _descText = CreateText(card.transform, "Description", 14.5f, FontStyles.Italic, new Color32(94, 62, 34, 255), TextAlignmentOptions.TopLeft);
            _descText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _descText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _descText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _descText.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            _descText.rectTransform.sizeDelta = new Vector2(-44f, 58f);

            _detailsText = CreateText(card.transform, "Details", 15.5f, FontStyles.Normal, new Color32(58, 38, 20, 255), TextAlignmentOptions.TopLeft);
            _detailsText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _detailsText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _detailsText.rectTransform.offsetMin = new Vector2(24f, 84f);
            _detailsText.rectTransform.offsetMax = new Vector2(-24f, -134f);

            GameObject buyGo = new GameObject("BuyBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            buyGo.transform.SetParent(card.transform, false);
            RectTransform bRt = buyGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(0.66f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.offsetMin = new Vector2(22f, 20f);
            bRt.offsetMax = new Vector2(-8f, 68f);
            _buyButtonBg = buyGo.GetComponent<Image>();
            _buyButton = buyGo.GetComponent<Button>();
            _buyButtonLabel = CreateText(buyGo.transform, "Label", 16, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(_buyButtonLabel.rectTransform, 4f, 4f, 4f, 4f);
            _buyButton.onClick.AddListener(() =>
            {
                if (!string.IsNullOrEmpty(_activeZoneId) && LandExpansionManager.EnsureInstance().TryPurchaseZone(_activeZoneId))
                {
                    if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                    else Close();
                }
                else
                {
                    RefreshView();
                }
            });

            GameObject closeGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(card.transform, false);
            RectTransform cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.66f, 0f);
            cRt.anchorMax = new Vector2(1f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.offsetMin = new Vector2(8f, 20f);
            cRt.offsetMax = new Vector2(-22f, 68f);
            closeGo.GetComponent<Image>().color = new Color32(142, 74, 52, 255);
            TextMeshProUGUI closeLabel = CreateText(closeGo.transform, "Label", 16, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            closeLabel.text = "KAPAT";
            Stretch(closeLabel.rectTransform, 4f, 4f, 4f, 4f);
            closeGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
