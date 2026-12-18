using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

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
                    return $"Satılık Arazi: {def.DisplayName} ({def.GoldCost}$ · +{def.BonusSoilPlots} Parsel)";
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
        private Material _sharedSignBoardMat;
        private Material _sharedBoundaryCurtainMat;

        private Transform _cachedPlayerTransform;
        private float _curInnerRadius = 3.5f;
        private float _curOuterRadius = 9.0f;
        private float _curIntensity = 1.0f;

        private static readonly int BoundaryFocusPosId = Shader.PropertyToID("_BoundaryFocusPos");
        private static readonly int BoundaryRevealParamsId = Shader.PropertyToID("_BoundaryRevealParams");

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
                    else if (zoneId == RuinedCarInteractable.TargetZoneId)
                    {
                        displayName = "Terk Edilmiş Koru (Kuzeydoğu)";
                        description = "Ana üsten uzakta, çalıların arasında yıllardır terk edilmiş klasik bir çiftlik kamyoneti yatıyor! Bu araziyi açtığında kamyoneti tamir edebilirsin.";
                        reqLevel = 5;
                        goldCost = 400;
                        bonusPlots = 7;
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
            // Require true orthogonal adjacency to unlocked land (so diagonal Ring-1 corner tiles
            // appear with a real red border & [E] trigger once either adjacent Ring-1 edge tile is unlocked).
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

            if (!IsInsideExpansionGridBounds(worldPos))
            {
                lockedZone = new LandExpansionZoneDef(
                    "outer_valley_rim", "Vadi Sınırı", "Bu alan çiftlik sınırlarının dışındadır.",
                    0, 0, 5, worldPos, Vector2.zero, Vector3.zero, 0f, 1, 0, 0, null);
                return true;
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
            if (!IsInsideExpansionGridBounds(worldPos))
            {
                lockedZone = new LandExpansionZoneDef(
                    "outer_valley_rim", "Vadi Sınırı", "Bu alan çiftlik sınırlarının dışındadır.",
                    0, 0, 5, worldPos, Vector2.zero, Vector3.zero, 0f, 1, 0, 0, null);
                return true;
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
                blockReason = $"{def.GoldCost}$ Altın gerekli (Mevcut: {gold}$).";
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
            RebuildAllZoneVisuals();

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
                    DestroyProceduralBarrierMeshes(kvp.Value);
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
                DestroyProceduralBarrierMeshes(go);
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
            _zoneBarrierVisuals.Remove(zoneId);
        }

        private static void DestroyProceduralBarrierMeshes(GameObject barrierRoot)
        {
            if (barrierRoot == null) return;
            MeshFilter[] filters = barrierRoot.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                Mesh m = filters[i] != null ? filters[i].sharedMesh : null;
                if (m != null && string.IsNullOrEmpty(m.name) == false && m.name.StartsWith("Boundary"))
                {
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            }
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

        private void Update()
        {
            UpdateBoundaryShaderProximity();
        }

        private void UpdateBoundaryShaderProximity()
        {
            Vector3 focusPos = Vector3.zero;
            bool hasFocus = false;

            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
            {
                focusPos = FarmTruckVehicleController.ActiveTruck.transform.position;
                hasFocus = true;
            }
            else
            {
                if (_cachedPlayerTransform == null)
                {
                    PlayerController pc = FindAnyObjectByType<PlayerController>();
                    if (pc != null) _cachedPlayerTransform = pc.transform;
                }

                if (_cachedPlayerTransform != null)
                {
                    focusPos = _cachedPlayerTransform.position;
                    hasFocus = true;
                }
            }

            bool buildModeActive = BuildMenuUI.Instance != null &&
                                   (BuildMenuUI.Instance.IsOpen || BuildMenuUI.Instance.IsPlacing);

            float targetInner = buildModeActive ? 6.5f : 3.5f;
            float targetOuter = buildModeActive ? 15.5f : 9.0f;
            float targetIntensity = hasFocus ? (buildModeActive ? 1.22f : 1.0f) : 0.0f;

            float blend = 1f - Mathf.Exp(-7.5f * Time.unscaledDeltaTime);
            _curInnerRadius = Mathf.Lerp(_curInnerRadius, targetInner, blend);
            _curOuterRadius = Mathf.Lerp(_curOuterRadius, targetOuter, blend);
            _curIntensity = Mathf.Lerp(_curIntensity, targetIntensity, blend);

            Shader.SetGlobalVector(BoundaryFocusPosId, new Vector4(focusPos.x, focusPos.y, focusPos.z, 1f));
            Shader.SetGlobalVector(BoundaryRevealParamsId, new Vector4(_curInnerRadius, _curOuterRadius, _curIntensity, Time.time));
        }

        private void EnsureSharedMaterials()
        {
            if (_sharedStakeMat == null) _sharedStakeMat = CreateMat(new Color32(104, 66, 36, 255));
            if (_sharedSignBoardMat == null) _sharedSignBoardMat = CreateMat(new Color32(186, 142, 82, 255));
            if (_sharedBoundaryCurtainMat == null)
            {
                Shader boundaryShader = Shader.Find("FarmASU/LockedLandBoundary")
                    ?? Resources.Load<Shader>("Shaders/LockedLandBoundary");
                if (boundaryShader != null)
                {
                    _sharedBoundaryCurtainMat = new Material(boundaryShader);
                }
                else
                {
                    _sharedBoundaryCurtainMat = CreateMat(new Color(0.95f, 0.18f, 0.14f, 0.45f));
                }
            }
        }

        private GameObject BuildLockedZoneBarrier(LandExpansionZoneDef def)
        {
            GameObject root = new GameObject($"ExpansionZone_{def.ZoneId}");
            root.transform.SetParent(transform, false);

            SoilPlotPlacer.SampleGroundPointAndNormal(def.Center, out Vector3 groundedCenter, out _);
            root.transform.position = groundedCenter;

            // 1. Proximity-fading soft red terrain-conforming boundary curtain + start/end parcel divider ticks
            //    + full-edge [E] interaction triggers on EVERY unlocked-facing edge!
            BuildTerrainBoundaryRibbon(root.transform, def);

            return root;
        }

        private void BuildTerrainBoundaryRibbon(Transform parent, LandExpansionZoneDef def)
        {
            float hx = def.SizeXZ.x * 0.5f;
            float hz = def.SizeXZ.y * 0.5f;
            const float ribbonHeight = 1.38f;
            const float dividerHeight = 1.72f;
            const float dividerInwardLen = 1.55f;
            const float groundOffset = 0.04f;
            const int segmentsPerEdge = 10;

            List<Vector3> verts = new List<Vector3>(192);
            List<Vector2> uvs = new List<Vector2>(192);
            List<int> tris = new List<int>(384);

            // Generate edges + full-edge [E] triggers + start/end corner divider ticks on EVERY unlocked-facing edge
            if (IsTileUnlockedByCoords(def.GridX, def.GridZ + 1))
            {
                Vector3 a = def.Center + new Vector3(-hx, 0f, hz);
                Vector3 b = def.Center + new Vector3( hx, 0f, hz);
                Vector3 inward = new Vector3(0f, 0f, -1f);
                AppendBoundaryEdge(parent, a, b, segmentsPerEdge, ribbonHeight, groundOffset, verts, uvs, tris);
                AppendCornerDividers(parent, a, b, inward, dividerInwardLen, dividerHeight, groundOffset, verts, uvs, tris);
                AddEdgeInteractTrigger(parent, def.ZoneId, "North", (a + b) * 0.5f, new Vector3(def.SizeXZ.x - 0.35f, 2.6f, 2.8f));
            }
            if (IsTileUnlockedByCoords(def.GridX, def.GridZ - 1))
            {
                Vector3 a = def.Center + new Vector3( hx, 0f, -hz);
                Vector3 b = def.Center + new Vector3(-hx, 0f, -hz);
                Vector3 inward = new Vector3(0f, 0f, 1f);
                AppendBoundaryEdge(parent, a, b, segmentsPerEdge, ribbonHeight, groundOffset, verts, uvs, tris);
                AppendCornerDividers(parent, a, b, inward, dividerInwardLen, dividerHeight, groundOffset, verts, uvs, tris);
                AddEdgeInteractTrigger(parent, def.ZoneId, "South", (a + b) * 0.5f, new Vector3(def.SizeXZ.x - 0.35f, 2.6f, 2.8f));
            }
            if (IsTileUnlockedByCoords(def.GridX + 1, def.GridZ))
            {
                Vector3 a = def.Center + new Vector3(hx, 0f,  hz);
                Vector3 b = def.Center + new Vector3(hx, 0f, -hz);
                Vector3 inward = new Vector3(-1f, 0f, 0f);
                AppendBoundaryEdge(parent, a, b, segmentsPerEdge, ribbonHeight, groundOffset, verts, uvs, tris);
                AppendCornerDividers(parent, a, b, inward, dividerInwardLen, dividerHeight, groundOffset, verts, uvs, tris);
                AddEdgeInteractTrigger(parent, def.ZoneId, "East", (a + b) * 0.5f, new Vector3(2.8f, 2.6f, def.SizeXZ.y - 0.35f));
            }
            if (IsTileUnlockedByCoords(def.GridX - 1, def.GridZ))
            {
                Vector3 a = def.Center + new Vector3(-hx, 0f, -hz);
                Vector3 b = def.Center + new Vector3(-hx, 0f,  hz);
                Vector3 inward = new Vector3(1f, 0f, 0f);
                AppendBoundaryEdge(parent, a, b, segmentsPerEdge, ribbonHeight, groundOffset, verts, uvs, tris);
                AppendCornerDividers(parent, a, b, inward, dividerInwardLen, dividerHeight, groundOffset, verts, uvs, tris);
                AddEdgeInteractTrigger(parent, def.ZoneId, "West", (a + b) * 0.5f, new Vector3(2.8f, 2.6f, def.SizeXZ.y - 0.35f));
            }

            if (verts.Count == 0) return;

            GameObject ribbonGo = new GameObject($"RedBoundaryRibbon_{def.ZoneId}");
            ribbonGo.transform.SetParent(parent, false);
            ribbonGo.transform.localPosition = Vector3.zero;
            ribbonGo.transform.localRotation = Quaternion.identity;

            Mesh mesh = new Mesh { name = $"BoundaryRibbon_{def.ZoneId}" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            MeshFilter mf = ribbonGo.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = ribbonGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _sharedBoundaryCurtainMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static void AppendCornerDividers(
            Transform parent,
            Vector3 cornerA,
            Vector3 cornerB,
            Vector3 inwardDir,
            float inwardLen,
            float height,
            float groundOffset,
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris)
        {
            // Short perpendicular divider ticks at the start and end of each parcel edge
            // so the player can clearly distinguish where the left parcel ends and the right parcel begins.
            AppendBoundaryEdge(parent, cornerA, cornerA + inwardDir * inwardLen, 2, height, groundOffset, verts, uvs, tris);
            AppendBoundaryEdge(parent, cornerB, cornerB + inwardDir * inwardLen, 2, height, groundOffset, verts, uvs, tris);
        }

        private static void AddEdgeInteractTrigger(Transform parent, string zoneId, string edgeTag, Vector3 worldCenter, Vector3 boxSize)
        {
            SoilPlotPlacer.SampleGroundPointAndNormal(worldCenter, out Vector3 grounded, out _);

            GameObject triggerGo = new GameObject($"BorderTrigger_{zoneId}_{edgeTag}");
            triggerGo.transform.SetParent(parent, false);
            triggerGo.transform.position = grounded;
            triggerGo.transform.rotation = Quaternion.identity;

            BoxCollider trigger = triggerGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, boxSize.y * 0.5f, 0f);
            trigger.size = boxSize;

            LandExpansionSignInteractable interactable = triggerGo.AddComponent<LandExpansionSignInteractable>();
            interactable.Configure(zoneId, null);
        }

        private bool IsTileUnlockedByCoords(int gx, int gz)
        {
            if (IsStarterCenterTile(gx, gz)) return true;
            if (gx < GridMin || gx > GridMax || gz < GridMin || gz > GridMax) return false;
            return _unlockedZones.Contains(GetStableZoneId(gx, gz));
        }

        private static void AppendBoundaryEdge(
            Transform parent,
            Vector3 worldStart,
            Vector3 worldEnd,
            int segments,
            float height,
            float groundOffset,
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris)
        {
            int baseIndex = verts.Count;
            float edgeLen = Vector3.Distance(worldStart, worldEnd);

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 wp = Vector3.Lerp(worldStart, worldEnd, t);
                SoilPlotPlacer.SampleGroundPointAndNormal(wp, out Vector3 grounded, out _);

                Vector3 localBottom = parent.InverseTransformPoint(grounded + Vector3.up * groundOffset);
                Vector3 localTop = parent.InverseTransformPoint(grounded + Vector3.up * (groundOffset + height));

                verts.Add(localBottom);
                verts.Add(localTop);

                float u = t * edgeLen;
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));

                if (i < segments)
                {
                    int v0 = baseIndex + i * 2;
                    int v1 = v0 + 1;
                    int v2 = v0 + 2;
                    int v3 = v0 + 3;

                    tris.Add(v0);
                    tris.Add(v1);
                    tris.Add(v2);

                    tris.Add(v2);
                    tris.Add(v1);
                    tris.Add(v3);
                }
            }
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
}
