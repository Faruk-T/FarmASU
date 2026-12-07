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
        public readonly Vector3 Center;
        public readonly Vector2 SizeXZ;
        public readonly Vector3 SignLocalOffset;
        public readonly float SignYaw;
        public readonly int RequiredLevel;
        public readonly int GoldCost;
        public readonly int BonusSoilPlots;
        public readonly string BonusFruitTreeId;

        public LandExpansionZoneDef(
            string zoneId,
            string displayName,
            string description,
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
    /// Physical 3D "SATILIK ARAZİ" wooden signpost standing at the inner edge of a locked expansion zone.
    /// Pressing [E] opens LandExpansionUI for that zone.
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
            if (_floatingMarker != null)
            {
                _bobTime += Time.deltaTime;
                Vector3 lp = _floatingMarker.localPosition;
                _floatingMarker.localPosition = new Vector3(lp.x, 2.38f + Mathf.Sin(_bobTime * 3.0f) * 0.09f, lp.z);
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
    /// Phase 8 Farm Land Expansion Manager:
    /// - Manages 4 named expandable meadow/orchard zones around the central farmyard.
    /// - Locked zones display rustic corner stakes, rope rails, and an interactive "SATILIK ARAZİ" signpost.
    /// - Purchasing a zone removes its ropes/signpost, expands FarmProgressionManager.MaxSoilPlots,
    ///   unlocks building/farming inside the zone, and grants bonus orchard saplings on orchard zones.
    /// - Fully persisted via SaveManager / FarmWorldSaveData.
    /// </summary>
    public class LandExpansionManager : MonoBehaviour
    {
        public static LandExpansionManager Instance { get; private set; }

        private static readonly LandExpansionZoneDef[] Zones =
        {
            new LandExpansionZoneDef(
                zoneId: "east_orchard",
                displayName: "Doğu Meyve Bahçesi",
                description: "Güneş alan bereketli doğu yamacı. Satın alındığında +6 tarla kapasitesi ve 1 ücretsiz Elma Ağacı fidanı kazandırır!",
                center: new Vector3(21.0f, 0f, 4.5f),
                sizeXZ: new Vector2(12.0f, 15.0f),
                signLocalOffset: new Vector3(-6.0f, 0f, 0f),
                signYaw: -90f,
                requiredLevel: 1,
                goldCost: 120,
                bonusSoilPlots: 6,
                bonusFruitTreeId: FruitTreeCatalog.AppleTreeId),

            new LandExpansionZoneDef(
                zoneId: "south_meadow",
                displayName: "Güney Çayırı",
                description: "Geniş düz güney ovası. Büyük ekin tarlaları ve üretim makineleri için +6 ekstra tarla parseli kapasitesi açar.",
                center: new Vector3(0.0f, 0f, -15.0f),
                sizeXZ: new Vector2(15.0f, 12.0f),
                signLocalOffset: new Vector3(0f, 0f, 6.0f),
                signYaw: 0f,
                requiredLevel: 1,
                goldCost: 150,
                bonusSoilPlots: 6),

            new LandExpansionZoneDef(
                zoneId: "west_pasture",
                displayName: "Batı Otlak Alanı",
                description: "Ahırın hemen yanında hayvan barınakları ve ek tarlalar için ideal geniş mera (+6 tarla parseli).",
                center: new Vector3(-24.0f, 0f, 4.5f),
                sizeXZ: new Vector2(12.0f, 15.0f),
                signLocalOffset: new Vector3(6.0f, 0f, 0f),
                signYaw: 90f,
                requiredLevel: 2,
                goldCost: 250,
                bonusSoilPlots: 6),

            new LandExpansionZoneDef(
                zoneId: "north_valley",
                displayName: "Kuzey Vadi Tarlası",
                description: "Dağ manzaralı en verimli vadi parseli! +8 tarla parseli kapasitesi ve 1 ücretsiz Kiraz Ağacı fidanı kazandırır.",
                center: new Vector3(0.0f, 0f, 30.0f),
                sizeXZ: new Vector2(18.0f, 12.0f),
                signLocalOffset: new Vector3(0f, 0f, -6.0f),
                signYaw: 180f,
                requiredLevel: 3,
                goldCost: 380,
                bonusSoilPlots: 8,
                bonusFruitTreeId: FruitTreeCatalog.CherryTreeId)
        };

        private readonly HashSet<string> _unlockedZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _zoneBarrierVisuals = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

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

        /// <summary>
        /// Returns true if the world XZ coordinate falls inside an expansion zone that has NOT been purchased yet.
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

            for (int i = 0; i < Zones.Length; i++)
            {
                LandExpansionZoneDef def = Zones[i];
                if (!_unlockedZones.Contains(def.ZoneId))
                {
                    GameObject barrier = BuildLockedZoneBarrier(def);
                    _zoneBarrierVisuals[def.ZoneId] = barrier;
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

        private GameObject BuildLockedZoneBarrier(LandExpansionZoneDef def)
        {
            GameObject root = new GameObject($"ExpansionZone_{def.ZoneId}");
            root.transform.SetParent(transform, false);

            SoilPlotPlacer.SampleGroundPointAndNormal(def.Center, out Vector3 groundedCenter, out _);
            root.transform.position = groundedCenter;

            Material stakeMat = CreateMat(new Color32(108, 70, 38, 255));
            Material ropeMat = CreateMat(new Color32(214, 186, 126, 255));
            Material signBoardMat = CreateMat(new Color32(186, 142, 82, 255));
            Material goldMarkerMat = CreateMat(new Color32(246, 204, 64, 255));

            float hx = def.SizeXZ.x * 0.5f;
            float hz = def.SizeXZ.y * 0.5f;

            // 4 corner stakes + midpoint stakes
            Vector3[] stakes =
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3( hx, 0f, -hz),
                new Vector3( hx, 0f,  hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( 0f, 0f, -hz),
                new Vector3( 0f, 0f,  hz),
                new Vector3(-hx, 0f,  0f),
                new Vector3( hx, 0f,  0f)
            };

            for (int i = 0; i < stakes.Length; i++)
            {
                AddPart(root.transform, $"Stake_{i}", PrimitiveType.Cylinder,
                    stakes[i] + new Vector3(0f, 0.52f, 0f), new Vector3(0.14f, 0.52f, 0.14f), stakeMat);
            }

            // 4 low boundary ropes framing the purchasable plot
            AddPart(root.transform, "Rope_North", PrimitiveType.Cube, new Vector3(0f, 0.72f,  hz), new Vector3(def.SizeXZ.x, 0.06f, 0.06f), ropeMat);
            AddPart(root.transform, "Rope_South", PrimitiveType.Cube, new Vector3(0f, 0.72f, -hz), new Vector3(def.SizeXZ.x, 0.06f, 0.06f), ropeMat);
            AddPart(root.transform, "Rope_East",  PrimitiveType.Cube, new Vector3( hx, 0.72f, 0f), new Vector3(0.06f, 0.06f, def.SizeXZ.y), ropeMat);
            AddPart(root.transform, "Rope_West",  PrimitiveType.Cube, new Vector3(-hx, 0.72f, 0f), new Vector3(0.06f, 0.06f, def.SizeXZ.y), ropeMat);

            // Interactive "SATILIK ARAZİ" wooden signpost at the inner edge facing the farm
            GameObject signRoot = new GameObject($"Signpost_{def.ZoneId}");
            signRoot.transform.SetParent(root.transform, false);
            signRoot.transform.localPosition = def.SignLocalOffset;
            signRoot.transform.localRotation = Quaternion.Euler(0f, def.SignYaw, 0f);

            AddPart(signRoot.transform, "SignPost", PrimitiveType.Cylinder, new Vector3(0f, 0.85f, 0f), new Vector3(0.14f, 0.85f, 0.14f), stakeMat);
            AddPart(signRoot.transform, "SignFrame", PrimitiveType.Cube, new Vector3(0f, 1.50f, 0f), new Vector3(1.36f, 0.74f, 0.10f), stakeMat);
            AddPart(signRoot.transform, "SignFace", PrimitiveType.Cube, new Vector3(0f, 1.50f, 0.045f), new Vector3(1.20f, 0.58f, 0.04f), signBoardMat);

            // Floating gold diamond beacon above signpost so players spot expandable plots easily
            GameObject marker = AddPart(signRoot.transform, "BeaconMarker", PrimitiveType.Cube,
                new Vector3(0f, 2.38f, 0f), new Vector3(0.28f, 0.28f, 0.28f), goldMarkerMat);
            marker.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);

            // Trigger collider for [E] interaction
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

            int curLevel = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            int curGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            string lvlColor = (curLevel >= def.RequiredLevel || GameTestMode.UnlimitedResources) ? "#2C6B2F" : "#9E2A22";
            string goldColor = (curGold >= def.GoldCost || GameTestMode.UnlimitedResources) ? "#2C6B2F" : "#9E2A22";

            if (_titleText != null) _titleText.text = $"SATILIK ARAZİ — {def.DisplayName}";
            if (_descText != null) _descText.text = def.Description;
            if (_detailsText != null)
            {
                string bonusLine = !string.IsNullOrEmpty(def.BonusFruitTreeId)
                    ? $"\n• Bonus Fidan: <b>1× {FruitTreeCatalog.GetSpec(def.BonusFruitTreeId).DisplayName}</b>"
                    : string.Empty;

                _detailsText.text =
                    $"<b>Gereksinimler:</b>\n" +
                    $"<color={lvlColor}>• Çiftlik Seviyesi: {curLevel}/{def.RequiredLevel}</color>\n" +
                    $"<color={goldColor}>• Fiyat: {def.GoldCost}g (Kasa: {curGold}g)</color>\n\n" +
                    $"<b>Kazanımlar:</b>\n" +
                    $"• Tarla Kapasitesi: <b>+{def.BonusSoilPlots} Parsel</b>\n" +
                    $"• Yeni Geniş İnşa & Tarım Alanı ({def.SizeXZ.x:0}m × {def.SizeXZ.y:0}m){bonusLine}";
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
            cardRt.sizeDelta = new Vector2(540f, 380f);
            card.GetComponent<Image>().color = new Color32(246, 234, 204, 255);
            Outline ol = card.GetComponent<Outline>();
            ol.effectColor = new Color32(94, 58, 28, 255);
            ol.effectDistance = new Vector2(4f, -4f);

            // Header bar
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(card.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 58f);
            header.GetComponent<Image>().color = new Color32(96, 58, 28, 255);

            _titleText = CreateText(header.transform, "Title", 21, FontStyles.Bold, new Color32(255, 240, 200, 255), TextAlignmentOptions.Center);
            Stretch(_titleText.rectTransform, 14f, 6f, 14f, 6f);

            _descText = CreateText(card.transform, "Description", 15, FontStyles.Italic, new Color32(94, 62, 34, 255), TextAlignmentOptions.TopLeft);
            _descText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _descText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _descText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _descText.rectTransform.anchoredPosition = new Vector2(0f, -72f);
            _descText.rectTransform.sizeDelta = new Vector2(-44f, 54f);

            _detailsText = CreateText(card.transform, "Details", 16, FontStyles.Normal, new Color32(58, 38, 20, 255), TextAlignmentOptions.TopLeft);
            _detailsText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _detailsText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _detailsText.rectTransform.offsetMin = new Vector2(24f, 84f);
            _detailsText.rectTransform.offsetMax = new Vector2(-24f, -132f);

            // Action Buttons Row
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
