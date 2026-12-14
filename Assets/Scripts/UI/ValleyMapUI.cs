using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Player;
using FarmASU.Production;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Press [M] anytime to open the Rustic Parchment Valley Map ("Vadi Haritası"):
    /// - Shows all 10x10 valley parcels (Starter 2x2 village, unlocked parcels, purchasable frontier, outer fog)
    /// - Click any frontier parcel to inspect its name, required level, gold cost, and bonus soil plots
    /// - Live world markers: Player directional arrow, Structures/Machines, Coops/Barns/Beehives,
    ///   Villagers, and Farm Truck (read-only tracking)
    /// </summary>
    public class ValleyMapUI : MonoBehaviour, IModalUI
    {
        public static ValleyMapUI Instance { get; private set; }

        public string WindowId => "ValleyMap";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private const int GridCount = 10; // GridMin (-4) .. GridMax (+5)
        private const float MapAreaSize = 620f;
        private const float CellGap = 3f;

        private static readonly string[] SeasonNames = { "BAHAR", "YAZ", "GÜZ", "KIŞ" };
        private static readonly Color32 InkEspresso = new Color32(46, 24, 10, 255);
        private static readonly Color32 InkWarm = new Color32(94, 58, 28, 255);

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TMP_FontAsset _font;

        private RectTransform _mapGridRoot;
        private RectTransform _markersRoot;
        private RectTransform _playerArrowRect;

        private TextMeshProUGUI _headerSubText;
        private TextMeshProUGUI _parcelStatsText;
        private TextMeshProUGUI _selectedInfoTitle;
        private TextMeshProUGUI _selectedInfoBody;

        private readonly Dictionary<string, Image> _zoneTileImages = new Dictionary<string, Image>();
        private readonly List<GameObject> _dynamicMarkers = new List<GameObject>();

        private float _nextLiveRefreshTime;

        public static ValleyMapUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            ValleyMapUI existing = FindAnyObjectByType<ValleyMapUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ValleyMapUI]");
            Instance = go.AddComponent<ValleyMapUI>();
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
            ResolveFont();
            BuildMapCanvas();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
            {
                // Don't hijack [M] while rebinding keys or during intro/milestone cinematics
                if ((SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) ||
                    (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind) ||
                    (OpeningStoryIntroController.Instance != null && OpeningStoryIntroController.Instance.IsOpen) ||
                    (StoryMilestoneCinematicController.Instance != null && StoryMilestoneCinematicController.Instance.IsOpen))
                {
                    return;
                }

                if (UIManager.Instance != null)
                {
                    if (IsOpen)
                    {
                        UIManager.Instance.CloseModal(this);
                    }
                    else if (!UIManager.Instance.IsAnyModalOpen)
                    {
                        UIManager.Instance.OpenModal(this);
                    }
                }
                else
                {
                    if (IsOpen) Close();
                    else Open();
                }
            }

            if (IsOpen && Time.unscaledTime >= _nextLiveRefreshTime)
            {
                _nextLiveRefreshTime = Time.unscaledTime + 0.20f;
                RefreshPlayerArrow();
            }
        }

        public void Open()
        {
            if (_panelRoot == null) return;
            _panelRoot.SetActive(true);
            RefreshAllMapData();
        }

        public void Close()
        {
            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        private void CloseViaManager()
        {
            if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
            else Close();
        }

        // =========================================================================
        // LIVE DATA REFRESH
        // =========================================================================

        private void RefreshAllMapData()
        {
            RefreshHeaderAndStats();
            RefreshZoneColors();
            RebuildDynamicWorldMarkers();
            RefreshPlayerArrow();
        }

        private void RefreshHeaderAndStats()
        {
            TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            int day = tm != null ? tm.Day : 1;
            int seasonIdx = ((Mathf.Max(1, day) - 1) / 28) % 4;
            int dayOfSeason = ((Mathf.Max(1, day) - 1) % 28) + 1;
            string timeStr = tm != null ? $"{tm.Hour:00}:{tm.Minute:00}" : "06:00";

            if (_headerSubText != null)
            {
                _headerSubText.text = $"{SeasonNames[seasonIdx]} • {dayOfSeason}. GÜN • {timeStr}";
            }

            LandExpansionManager mgr = LandExpansionManager.Instance;
            int unlocked = mgr != null ? mgr.UnlockedZoneCount : 0;
            int total = mgr != null ? mgr.TotalZoneCount : 96;
            if (_parcelStatsText != null)
            {
                _parcelStatsText.text = $"Açık Genişleme Parseli: <b>{unlocked} / {total}</b>";
            }
        }

        private void RefreshZoneColors()
        {
            LandExpansionManager mgr = LandExpansionManager.Instance;
            LandExpansionZoneDef[] defs = LandExpansionManager.GetAllDefinitions();

            for (int i = 0; i < defs.Length; i++)
            {
                LandExpansionZoneDef def = defs[i];
                if (!_zoneTileImages.TryGetValue(def.ZoneId, out Image img) || img == null) continue;

                bool unlocked = mgr != null && mgr.IsZoneUnlocked(def.ZoneId);
                bool adjacent = !unlocked && mgr != null && mgr.IsAdjacentToUnlockedLand(def);

                if (unlocked)
                {
                    img.color = new Color32(126, 176, 86, 255); // Lush unlocked meadow
                }
                else if (adjacent)
                {
                    img.color = new Color32(214, 152, 86, 240); // Warm purchasable frontier
                }
                else
                {
                    img.color = new Color32(138, 126, 108, 175); // Foggy outer locked zone
                }
            }
        }

        private void RebuildDynamicWorldMarkers()
        {
            for (int i = 0; i < _dynamicMarkers.Count; i++)
            {
                if (_dynamicMarkers[i] != null) Destroy(_dynamicMarkers[i]);
            }
            _dynamicMarkers.Clear();

            if (_markersRoot == null) return;

            // 1. Starter Cottage
            GameObject cottage = GameObject.Find("Witchs_house");
            if (cottage != null)
            {
                SpawnMarker(cottage.transform.position, new Color32(242, 186, 68, 255), 14f, "Ev");
            }

            // 2. World Stations (Merchant, Order Board, Silo, Barn)
            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                WorldStationInteractable st = stations[i];
                if (st == null || !st.enabled) continue;

                switch (st.StationKind)
                {
                    case WorldStationKind.MerchantShop:
                        SpawnMarker(st.transform.position, new Color32(52, 168, 214, 255), 13f, "Tüccar");
                        break;
                    case WorldStationKind.OrderBoard:
                        SpawnMarker(st.transform.position, new Color32(236, 146, 48, 255), 12f, "Pano");
                        break;
                    case WorldStationKind.FarmSilo:
                    case WorldStationKind.FarmBarn:
                        SpawnMarker(st.transform.position, new Color32(166, 104, 56, 255), 11f, null);
                        break;
                }
            }

            // 3. Production Machines (Bakery, Dairy, Sugar Mill, Feed Mill)
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                if (machines[i] != null)
                {
                    SpawnMarker(machines[i].transform.position, new Color32(214, 96, 42, 255), 11f, null);
                }
            }

            // 4. Animal Shelters & Beehives
            ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < coops.Length; i++)
            {
                if (coops[i] != null) SpawnMarker(coops[i].transform.position, new Color32(246, 224, 112, 255), 10f, null);
            }
            AnimalBarnController[] barns = FindObjectsByType<AnimalBarnController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < barns.Length; i++)
            {
                if (barns[i] != null) SpawnMarker(barns[i].transform.position, new Color32(184, 72, 58, 255), 12f, null);
            }
            BeehiveColonyController[] hives = FindObjectsByType<BeehiveColonyController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < hives.Length; i++)
            {
                if (hives[i] != null) SpawnMarker(hives[i].transform.position, new Color32(248, 196, 42, 255), 9f, null);
            }

            // 5. Village Visitors
            VillageVisitorNPC[] visitors = FindObjectsByType<VillageVisitorNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < visitors.Length; i++)
            {
                if (visitors[i] != null) SpawnMarker(visitors[i].transform.position, new Color32(72, 198, 232, 255), 9f, null);
            }

            // 6. Farm Truck (Restored or Ruined — read-only)
            if (FarmTruckVehicleController.ActiveTruck != null)
            {
                SpawnMarker(FarmTruckVehicleController.ActiveTruck.transform.position, new Color32(226, 48, 42, 255), 13f, "Kamyonet");
            }
            else
            {
                RuinedCarInteractable ruined = FindAnyObjectByType<RuinedCarInteractable>(FindObjectsInactive.Exclude);
                if (ruined != null)
                {
                    SpawnMarker(ruined.transform.position, new Color32(198, 66, 52, 255), 12f, "Eski Kamyonet");
                }
            }

            // 7. Faraway Festival Bazaar (only visible on active festival days!)
            if (FestivalMarketAreaController.IsMarketOpen)
            {
                SpawnMarker(FestivalMarketAreaController.MarketWorldPosition, new Color32(252, 198, 42, 255), 16f, "★ Festival Pazarı");
            }
        }

        private void RefreshPlayerArrow()
        {
            if (_playerArrowRect == null) return;

            Transform target = null;
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
            {
                target = FarmTruckVehicleController.ActiveTruck.transform;
            }
            else
            {
                PlayerController pc = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Exclude);
                if (pc != null) target = pc.transform;
            }

            if (target == null) return;

            Vector2 uv = WorldToMapUV(target.position);
            _playerArrowRect.anchoredPosition = new Vector2((uv.x - 0.5f) * MapAreaSize, (uv.y - 0.5f) * MapAreaSize);
            _playerArrowRect.localRotation = Quaternion.Euler(0f, 0f, -target.eulerAngles.y);
            _playerArrowRect.SetAsLastSibling();
        }

        private static Vector2 WorldToMapUV(Vector3 worldPos)
        {
            float half = LandExpansionManager.OuterHalfExtent;
            float minX = LandExpansionManager.VillageCenterX - half;
            float minZ = LandExpansionManager.VillageCenterZ - half;
            float span = half * 2f;

            float u = Mathf.Clamp01((worldPos.x - minX) / span);
            float v = Mathf.Clamp01((worldPos.z - minZ) / span);
            return new Vector2(u, v);
        }

        private void SpawnMarker(Vector3 worldPos, Color32 color, float size, string shortLabel)
        {
            Vector2 uv = WorldToMapUV(worldPos);
            GameObject dot = new GameObject("MapMarker", typeof(RectTransform), typeof(Image));
            dot.transform.SetParent(_markersRoot, false);
            RectTransform rt = dot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((uv.x - 0.5f) * MapAreaSize, (uv.y - 0.5f) * MapAreaSize);
            rt.sizeDelta = new Vector2(size, size);

            Image img = dot.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;

            Outline outline = dot.AddComponent<Outline>();
            outline.effectColor = new Color32(28, 16, 8, 220);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            if (!string.IsNullOrEmpty(shortLabel))
            {
                TextMeshProUGUI lbl = CreateTMP("Label", dot.transform, shortLabel, 12f, FontStyles.Bold, new Color32(34, 18, 6, 255), TextAlignmentOptions.Center);
                RectTransform lrt = lbl.rectTransform;
                lrt.anchorMin = new Vector2(0.5f, 1f);
                lrt.anchorMax = new Vector2(0.5f, 1f);
                lrt.pivot = new Vector2(0.5f, 0f);
                lrt.anchoredPosition = new Vector2(0f, 3f);
                lrt.sizeDelta = new Vector2(96f, 18f);
            }

            _dynamicMarkers.Add(dot);
        }

        private void OnParcelClicked(LandExpansionZoneDef def)
        {
            if (_selectedInfoTitle == null || _selectedInfoBody == null) return;

            LandExpansionManager mgr = LandExpansionManager.Instance;
            bool unlocked = mgr != null && mgr.IsZoneUnlocked(def.ZoneId);
            bool adjacent = !unlocked && mgr != null && mgr.IsAdjacentToUnlockedLand(def);

            _selectedInfoTitle.text = def.DisplayName;
            if (unlocked)
            {
                _selectedInfoBody.text =
                    $"<color=#2C6A2E><b>AÇIK ARAZİ</b></color>\n\n" +
                    $"Bu parsel çiftliğine dahil. (+{def.BonusSoilPlots} Tarla Parseli)\n" +
                    $"İstediğin yapıyı kurabilir veya ağaç/kayaları temizleyebilirsin.";
            }
            else if (adjacent)
            {
                _selectedInfoBody.text =
                    $"<color=#A85418><b>SATIN ALINABİLİR SINIR PARSELİ</b></color>\n\n" +
                    $"• Gerekli Seviye: <b>Sv.{def.RequiredLevel}</b>\n" +
                    $"• Fiyat: <b>{def.GoldCost}g</b>\n" +
                    $"• Bonus: <b>+{def.BonusSoilPlots} Tarla Parseli</b>\n\n" +
                    $"<i>Kırmızı sınır çizgisine yaklaşıp [E] ile açabilirsin.</i>";
            }
            else
            {
                _selectedInfoBody.text =
                    $"<color=#6A5A4A><b>KİLİTLİ DIŞ PARSEL (Halka {def.Ring})</b></color>\n\n" +
                    $"• Gerekli Seviye: <b>Sv.{def.RequiredLevel}</b>\n" +
                    $"• Fiyat: <b>{def.GoldCost}g</b>\n\n" +
                    $"<i>Bu alana ulaşmak için önce bitişiğindeki parseli açmalısın.</i>";
            }
        }

        // =========================================================================
        // UI CONSTRUCTION
        // =========================================================================

        private void BuildMapCanvas()
        {
            GameObject canvasGo = new GameObject("ValleyMapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 220;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Dimmed backdrop
            _panelRoot = CreateUIObject("ValleyMapBackdrop", canvasGo.transform);
            StretchFull(_panelRoot.GetComponent<RectTransform>());
            Image bgImg = _panelRoot.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.03f, 0.02f, 0.78f);

            // Outer carved walnut frame
            GameObject frame = CreateUIObject("MapWoodFrame", _panelRoot.transform);
            RectTransform frameRt = frame.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.sizeDelta = new Vector2(1060f, 760f);
            Image frameImg = frame.AddComponent<Image>();
            frameImg.color = new Color32(78, 48, 24, 255);
            Outline frameOut = frame.AddComponent<Outline>();
            frameOut.effectColor = new Color32(218, 174, 78, 235);
            frameOut.effectDistance = new Vector2(3f, -3f);

            // Inner parchment sheet
            GameObject sheet = CreateUIObject("MapParchment", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 20f, 20f, 20f, 74f);
            Image sheetImg = sheet.AddComponent<Image>();
            sheetImg.color = new Color32(239, 226, 196, 255);

            // Header bar
            TextMeshProUGUI title = CreateTMP("Title", frame.transform, "VADİ HARİTASI", 30f, FontStyles.Bold, new Color32(252, 224, 146, 255), TextAlignmentOptions.Left);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(28f, -14f);
            title.rectTransform.sizeDelta = new Vector2(360f, 44f);
            title.characterSpacing = 3f;

            _headerSubText = CreateTMP("HeaderSub", frame.transform, "BAHAR • 1. GÜN", 19f, FontStyles.Bold, new Color32(244, 232, 204, 230), TextAlignmentOptions.Center);
            _headerSubText.rectTransform.anchorMin = new Vector2(0.32f, 1f);
            _headerSubText.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            _headerSubText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _headerSubText.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            _headerSubText.rectTransform.sizeDelta = new Vector2(0f, 36f);

            // Close button [M / Esc]
            GameObject closeGo = CreateUIObject("CloseButton", frame.transform);
            RectTransform cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-20f, -15f);
            cRt.sizeDelta = new Vector2(138f, 42f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = new Color32(158, 46, 36, 255);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(CloseViaManager);
            TextMeshProUGUI cTxt = CreateTMP("CloseTxt", closeGo.transform, "Kapat [M]", 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(cTxt.rectTransform);

            // Left side: 10x10 Valley Map Grid Container
            GameObject mapBox = CreateUIObject("MapGridContainer", sheet.transform);
            _mapGridRoot = mapBox.GetComponent<RectTransform>();
            _mapGridRoot.anchorMin = new Vector2(0f, 0.5f);
            _mapGridRoot.anchorMax = new Vector2(0f, 0.5f);
            _mapGridRoot.pivot = new Vector2(0f, 0.5f);
            _mapGridRoot.anchoredPosition = new Vector2(24f, 0f);
            _mapGridRoot.sizeDelta = new Vector2(MapAreaSize, MapAreaSize);

            Image mapBg = mapBox.AddComponent<Image>();
            mapBg.color = new Color32(84, 62, 38, 255);

            BuildParcelGridCells();

            // Dynamic markers layer on top of the grid
            GameObject markersGo = CreateUIObject("MarkersLayer", mapBox.transform);
            _markersRoot = markersGo.GetComponent<RectTransform>();
            StretchFull(_markersRoot);

            // Player directional golden marker
            GameObject pGo = CreateUIObject("PlayerArrow", mapBox.transform);
            _playerArrowRect = pGo.GetComponent<RectTransform>();
            _playerArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _playerArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _playerArrowRect.pivot = new Vector2(0.5f, 0.5f);
            _playerArrowRect.sizeDelta = new Vector2(18f, 18f);
            Image pImg = pGo.AddComponent<Image>();
            pImg.color = new Color32(255, 224, 56, 255);
            pImg.raycastTarget = false;
            Outline pOut = pGo.AddComponent<Outline>();
            pOut.effectColor = Color.black;
            pOut.effectDistance = new Vector2(2f, -2f);
            TextMeshProUGUI pArrow = CreateTMP("Arrow", pGo.transform, "▲", 16f, FontStyles.Bold, new Color32(34, 18, 6, 255), TextAlignmentOptions.Center);
            StretchFull(pArrow.rectTransform);

            // Compass labels (K / G / D / B)
            AddCompassLabel(mapBox.transform, "K", new Vector2(0.5f, 1f), new Vector2(0f, -12f));
            AddCompassLabel(mapBox.transform, "G", new Vector2(0.5f, 0f), new Vector2(0f, 12f));
            AddCompassLabel(mapBox.transform, "D", new Vector2(1f, 0.5f), new Vector2(-12f, 0f));
            AddCompassLabel(mapBox.transform, "B", new Vector2(0f, 0.5f), new Vector2(12f, 0f));

            // Right side: Stats, Selected Parcel Card & Legend
            BuildRightSidePanel(sheet.transform);

            _panelRoot.SetActive(false);
        }

        private void BuildParcelGridCells()
        {
            float cellSize = (MapAreaSize - CellGap * (GridCount + 1)) / GridCount;

            // Starter 2x2 center village tiles (gx in 0..1, gz in 0..1)
            for (int gz = 0; gz <= 1; gz++)
            {
                for (int gx = 0; gx <= 1; gx++)
                {
                    GameObject tile = CreateGridCell(gx, gz, cellSize, new Color32(104, 168, 72, 255));
                    Button btn = tile.AddComponent<Button>();
                    btn.onClick.AddListener(() =>
                    {
                        if (_selectedInfoTitle != null) _selectedInfoTitle.text = "Miras Çiftlik Merkezi";
                        if (_selectedInfoBody != null)
                        {
                            _selectedInfoBody.text =
                                "<color=#2C6A2E><b>BAŞLANGIÇ KÖYÜ (2×2)</b></color>\n\n" +
                                "Dedenden miras kalan merkez çiftlik alanı. Kulübe, Silo, Ambar, Tüccar Mağazası ve Sipariş Panosu burada yer alır.";
                        }
                    });
                }
            }

            // 96 expansion parcels
            LandExpansionZoneDef[] defs = LandExpansionManager.GetAllDefinitions();
            for (int i = 0; i < defs.Length; i++)
            {
                LandExpansionZoneDef def = defs[i];
                GameObject tile = CreateGridCell(def.GridX, def.GridZ, cellSize, new Color32(138, 126, 108, 175));
                _zoneTileImages[def.ZoneId] = tile.GetComponent<Image>();

                Button btn = tile.AddComponent<Button>();
                LandExpansionZoneDef captured = def;
                btn.onClick.AddListener(() => OnParcelClicked(captured));
            }
        }

        private GameObject CreateGridCell(int gx, int gz, float cellSize, Color32 initialColor)
        {
            int col = gx - LandExpansionManager.GridMin; // 0..9
            int row = gz - LandExpansionManager.GridMin; // 0..9

            GameObject go = CreateUIObject($"Tile_{gx}_{gz}", _mapGridRoot);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(
                CellGap + col * (cellSize + CellGap),
                CellGap + row * (cellSize + CellGap));
            rt.sizeDelta = new Vector2(cellSize, cellSize);

            Image img = go.AddComponent<Image>();
            img.color = initialColor;
            return go;
        }

        private void BuildRightSidePanel(Transform sheet)
        {
            GameObject side = CreateUIObject("RightInfoPanel", sheet);
            RectTransform sRt = side.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0.5f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.pivot = new Vector2(1f, 0.5f);
            sRt.anchoredPosition = new Vector2(-24f, 0f);
            sRt.sizeDelta = new Vector2(332f, MapAreaSize);

            VerticalLayoutGroup vlg = side.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;

            // 1. Parcel Stats Box
            GameObject statCard = CreateBox(side.transform, 58f, new Color32(226, 208, 172, 255));
            _parcelStatsText = CreateTMP("Stats", statCard.transform, "Açık Genişleme Parseli: 0 / 96", 18f, FontStyles.Normal, InkEspresso, TextAlignmentOptions.Center);
            StretchFull(_parcelStatsText.rectTransform, 10f, 6f, 10f, 6f);

            // 2. Selected Parcel Details Box
            GameObject infoCard = CreateBox(side.transform, 248f, new Color32(248, 240, 218, 255));
            _selectedInfoTitle = CreateTMP("InfoTitle", infoCard.transform, "Bir Parsel Seç", 21f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Left);
            _selectedInfoTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            _selectedInfoTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            _selectedInfoTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            _selectedInfoTitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            _selectedInfoTitle.rectTransform.sizeDelta = new Vector2(-28f, 34f);

            _selectedInfoBody = CreateTMP(
                "InfoBody",
                infoCard.transform,
                "Haritadaki herhangi bir kareye tıklayarak o arazinin adını, gerekli seviyesini ve altın maliyetini görebilirsin.",
                17f,
                FontStyles.Normal,
                InkWarm,
                TextAlignmentOptions.TopLeft);
            _selectedInfoBody.rectTransform.anchorMin = Vector2.zero;
            _selectedInfoBody.rectTransform.anchorMax = Vector2.one;
            _selectedInfoBody.rectTransform.offsetMin = new Vector2(14f, 12f);
            _selectedInfoBody.rectTransform.offsetMax = new Vector2(-14f, -52f);

            // 3. Legend Card
            GameObject legendCard = CreateBox(side.transform, 286f, new Color32(226, 208, 172, 255));
            VerticalLayoutGroup lg = legendCard.AddComponent<VerticalLayoutGroup>();
            lg.padding = new RectOffset(14, 14, 12, 12);
            lg.spacing = 8f;
            lg.childControlWidth = true;
            lg.childControlHeight = false;

            TextMeshProUGUI legTitle = CreateTMP("LegendTitle", legendCard.transform, "HARİTA ANAHTARI", 17f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Left);
            legTitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            AddLegendRow(legendCard.transform, new Color32(255, 224, 56, 255), "Senin Konumun (▲)");
            AddLegendRow(legendCard.transform, new Color32(126, 176, 86, 255), "Açık Çiftlik Arazisi");
            AddLegendRow(legendCard.transform, new Color32(214, 152, 86, 255), "Satın Alınabilir Sınır");
            AddLegendRow(legendCard.transform, new Color32(138, 126, 108, 255), "Kilitli Dış Parsel");
            AddLegendRow(legendCard.transform, new Color32(52, 168, 214, 255), "Tüccar & Köy Ziyaretçileri");
            AddLegendRow(legendCard.transform, new Color32(214, 96, 42, 255), "Üretim & Hayvancılık Yapıları");
            AddLegendRow(legendCard.transform, new Color32(226, 48, 42, 255), "Çiftlik Kamyoneti");
        }

        private void AddLegendRow(Transform parent, Color32 swatchColor, string label)
        {
            GameObject row = CreateUIObject("LegendRow", parent);
            row.AddComponent<LayoutElement>().preferredHeight = 24f;
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            GameObject sw = CreateUIObject("Swatch", row.transform);
            sw.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 18f);
            sw.AddComponent<Image>().color = swatchColor;

            TextMeshProUGUI txt = CreateTMP("Text", row.transform, label, 16f, FontStyles.Normal, InkEspresso, TextAlignmentOptions.Left);
            txt.rectTransform.sizeDelta = new Vector2(260f, 22f);
        }

        private void AddCompassLabel(Transform parent, string letter, Vector2 anchor, Vector2 offset)
        {
            TextMeshProUGUI txt = CreateTMP($"Compass_{letter}", parent, letter, 18f, FontStyles.Bold, new Color32(252, 232, 174, 240), TextAlignmentOptions.Center);
            RectTransform rt = txt.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(26f, 26f);
        }

        private static GameObject CreateBox(Transform parent, float height, Color32 bgColor)
        {
            GameObject go = CreateUIObject("CardBox", parent);
            go.AddComponent<LayoutElement>().preferredHeight = height;
            go.AddComponent<Image>().color = bgColor;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color32(118, 84, 48, 200);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            return go;
        }

        private void ResolveFont()
        {
            if (TMP_Settings.defaultFontAsset != null) { _font = TMP_Settings.defaultFontAsset; return; }
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (existing != null && existing.font != null) _font = existing.font;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color32 color, TextAlignmentOptions align)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
