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
    /// Press [M] anytime to open the 1:1 Carved-Walnut & Antique-Parchment Valley Map ("VADİ HARİTASI"):
    /// - 10x10 interactive valley parcels with padlock (locked), red flag (expandable), and meadow (unlocked) tiles
    /// - Carved wooden compass bezel (K / G / B / D) + illustrated POI icons (Ev, Tüccar, Kamyonet, Player pin)
    /// - Right column: Open Expansion Parcels progress card (with shovel icon), Selected Parcel inspector, and Legend
    /// </summary>
    public class ValleyMapUI : MonoBehaviour, IModalUI
    {
        public static ValleyMapUI Instance { get; private set; }

        public string WindowId => "ValleyMap";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private const int GridCount = 10; // GridMin (-4) .. GridMax (+5)
        private const float MapFrameSize = 628f;
        private const float MapBezelPad = 24f;
        private const float MapAreaSize = MapFrameSize - MapBezelPad * 2f; // 580f
        private const float CellGap = 2.5f;
        private const string ResourceFolder = "UI/VillageRelations/";

        private static readonly string[] SeasonNames = { "BAHAR", "YAZ", "GÜZ", "KIŞ" };
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        // 1:1 Carved Walnut & Antique Parchment Palette
        private static readonly Color32 WoodOuterBg       = new Color32(91, 56, 32, 255);
        private static readonly Color32 WoodBezelBg       = new Color32(107, 70, 38, 255);
        private static readonly Color32 WoodPlaqueBg      = new Color32(82, 50, 26, 255);
        private static readonly Color32 GoldBorder        = new Color32(216, 173, 86, 255);
        private static readonly Color32 GoldTitle         = new Color32(246, 216, 140, 255);
        private static readonly Color32 ParchmentPage     = new Color32(244, 232, 205, 255);
        private static readonly Color32 ParchmentHairline = new Color32(204, 180, 138, 255);
        private static readonly Color32 CardCream         = new Color32(251, 244, 228, 255);
        private static readonly Color32 CardBorderOuter   = new Color32(194, 166, 119, 255);
        private static readonly Color32 CardBorderInner   = new Color32(219, 200, 160, 255);
        private static readonly Color32 CardPinDot        = new Color32(166, 134, 86, 255);
        private static readonly Color32 CloseBtnBg        = new Color32(158, 53, 42, 255);
        private static readonly Color32 InkEspresso       = new Color32(43, 24, 10, 255);
        private static readonly Color32 InkWarm           = new Color32(94, 58, 28, 255);

        // Tile state colors matching Image 2
        private static readonly Color32 TileUnlockedColor = new Color32(115, 166, 80, 255);
        private static readonly Color32 TileStarterColor  = new Color32(106, 160, 74, 255);
        private static readonly Color32 TileFrontierColor = new Color32(208, 168, 114, 255);
        private static readonly Color32 TileLockedColor   = new Color32(118, 109, 97, 242);

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TMP_FontAsset _font;

        private RectTransform _mapGridRoot;
        private RectTransform _markersRoot;
        private RectTransform _playerArrowRect;

        private TextMeshProUGUI _headerSubText;
        private TextMeshProUGUI _parcelBigCounter;
        private Image _parcelProgressFill;
        private TextMeshProUGUI _parcelStatsText;
        private TextMeshProUGUI _selectedInfoTitle;
        private TextMeshProUGUI _selectedInfoBody;

        private sealed class TileCellWidgets
        {
            public Image TileBg;
            public Image OverlayIcon;
        }

        private readonly Dictionary<string, TileCellWidgets> _zoneTiles = new Dictionary<string, TileCellWidgets>();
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
            RefreshZoneTiles();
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
            int total = mgr != null ? Mathf.Max(1, mgr.TotalZoneCount) : 96;

            if (_parcelBigCounter != null)
            {
                _parcelBigCounter.text = $"{unlocked} / {total}";
            }

            if (_parcelProgressFill != null)
            {
                float ratio = Mathf.Clamp01((float)unlocked / total);
                float visualFill = unlocked > 0 ? Mathf.Max(0.04f, ratio) : 0f;
                _parcelProgressFill.rectTransform.anchorMin = Vector2.zero;
                _parcelProgressFill.rectTransform.anchorMax = new Vector2(visualFill, 1f);
                _parcelProgressFill.rectTransform.offsetMin = Vector2.zero;
                _parcelProgressFill.rectTransform.offsetMax = Vector2.zero;
            }

            if (_parcelStatsText != null)
            {
                _parcelStatsText.text = $"Açık Genişleme Parseli: {unlocked} / {total}";
            }
        }

        private void RefreshZoneTiles()
        {
            LandExpansionManager mgr = LandExpansionManager.Instance;
            LandExpansionZoneDef[] defs = LandExpansionManager.GetAllDefinitions();
            Sprite lockSprite = LoadResourceSprite("Icon_Map_Lock");
            Sprite flagSprite = LoadResourceSprite("Icon_Map_Flag");

            for (int i = 0; i < defs.Length; i++)
            {
                LandExpansionZoneDef def = defs[i];
                if (!_zoneTiles.TryGetValue(def.ZoneId, out TileCellWidgets cell) || cell == null) continue;

                bool unlocked = mgr != null && mgr.IsZoneUnlocked(def.ZoneId);
                bool adjacent = !unlocked && mgr != null && mgr.IsAdjacentToUnlockedLand(def);

                if (unlocked)
                {
                    cell.TileBg.color = TileUnlockedColor;
                    if (cell.OverlayIcon != null) cell.OverlayIcon.gameObject.SetActive(false);
                }
                else if (adjacent)
                {
                    cell.TileBg.color = TileFrontierColor;
                    if (cell.OverlayIcon != null)
                    {
                        if (flagSprite != null)
                        {
                            cell.OverlayIcon.sprite = flagSprite;
                            cell.OverlayIcon.color = Color.white;
                            cell.OverlayIcon.rectTransform.sizeDelta = new Vector2(28f, 28f);
                            cell.OverlayIcon.gameObject.SetActive(true);
                        }
                        else
                        {
                            cell.OverlayIcon.gameObject.SetActive(false);
                        }
                    }
                }
                else
                {
                    cell.TileBg.color = TileLockedColor;
                    if (cell.OverlayIcon != null)
                    {
                        if (lockSprite != null)
                        {
                            cell.OverlayIcon.sprite = lockSprite;
                            cell.OverlayIcon.color = new Color32(235, 224, 206, 210);
                            cell.OverlayIcon.rectTransform.sizeDelta = new Vector2(18f, 22f);
                            cell.OverlayIcon.gameObject.SetActive(true);
                        }
                        else
                        {
                            cell.OverlayIcon.gameObject.SetActive(false);
                        }
                    }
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

            Sprite houseSpr    = LoadResourceSprite("Icon_Map_House");
            Sprite merchantSpr = LoadResourceSprite("Icon_Map_Merchant");
            Sprite truckSpr    = LoadResourceSprite("Icon_Map_Truck");

            // 1. Starter Cottage
            GameObject cottage = GameObject.Find("Witchs_house");
            if (cottage != null)
            {
                SpawnMarker(cottage.transform.position, new Color32(242, 186, 68, 255), 28f, "Ev", houseSpr);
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
                        SpawnMarker(st.transform.position, new Color32(52, 168, 214, 255), 28f, "Tüccar", merchantSpr);
                        break;
                    case WorldStationKind.OrderBoard:
                        SpawnMarker(st.transform.position, new Color32(236, 146, 48, 255), 11f, "Pano", null);
                        break;
                    case WorldStationKind.FarmSilo:
                    case WorldStationKind.FarmBarn:
                        SpawnMarker(st.transform.position, new Color32(166, 104, 56, 255), 10f, null, null);
                        break;
                }
            }

            // 3. Production Machines
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                if (machines[i] != null)
                {
                    SpawnMarker(machines[i].transform.position, new Color32(214, 96, 42, 255), 10f, null, null);
                }
            }

            // 4. Animal Shelters & Beehives
            ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < coops.Length; i++)
            {
                if (coops[i] != null) SpawnMarker(coops[i].transform.position, new Color32(246, 224, 112, 255), 9f, null, null);
            }
            AnimalBarnController[] barns = FindObjectsByType<AnimalBarnController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < barns.Length; i++)
            {
                if (barns[i] != null) SpawnMarker(barns[i].transform.position, new Color32(184, 72, 58, 255), 11f, null, null);
            }
            BeehiveColonyController[] hives = FindObjectsByType<BeehiveColonyController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < hives.Length; i++)
            {
                if (hives[i] != null) SpawnMarker(hives[i].transform.position, new Color32(248, 196, 42, 255), 8f, null, null);
            }

            // 5. Village Visitors
            VillageVisitorNPC[] visitors = FindObjectsByType<VillageVisitorNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < visitors.Length; i++)
            {
                if (visitors[i] != null) SpawnMarker(visitors[i].transform.position, new Color32(72, 198, 232, 255), 8f, null, null);
            }

            // 6. Farm Truck (Restored or Ruined)
            if (FarmTruckVehicleController.ActiveTruck != null)
            {
                SpawnMarker(FarmTruckVehicleController.ActiveTruck.transform.position, new Color32(226, 48, 42, 255), 32f, "Kamyonet", truckSpr);
            }
            else
            {
                RuinedCarInteractable ruined = FindAnyObjectByType<RuinedCarInteractable>(FindObjectsInactive.Exclude);
                if (ruined != null)
                {
                    SpawnMarker(ruined.transform.position, new Color32(198, 66, 52, 255), 32f, "Eski Kamyonet", truckSpr);
                }
            }

            // 7. Faraway Festival Bazaar (only visible on active festival days!)
            if (FestivalMarketAreaController.IsMarketOpen)
            {
                SpawnMarker(FestivalMarketAreaController.MarketWorldPosition, new Color32(252, 198, 42, 255), 16f, "★ Festival Pazarı", null);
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

        private void SpawnMarker(Vector3 worldPos, Color32 color, float size, string shortLabel, Sprite iconSprite)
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
            img.raycastTarget = false;

            if (iconSprite != null)
            {
                img.sprite = iconSprite;
                img.preserveAspect = true;
                img.color = Color.white;
            }
            else
            {
                img.color = color;
                Outline outline = dot.AddComponent<Outline>();
                outline.effectColor = new Color32(28, 16, 8, 220);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            if (!string.IsNullOrEmpty(shortLabel))
            {
                GameObject pill = CreateUIObject("LabelPill", dot.transform);
                RectTransform prt = pill.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 1f);
                prt.anchorMax = new Vector2(0.5f, 1f);
                prt.pivot = new Vector2(0.5f, 0f);
                prt.anchoredPosition = new Vector2(0f, 2f);
                prt.sizeDelta = new Vector2(Mathf.Max(46f, shortLabel.Length * 8.2f + 12f), 17f);
                Image pBg = pill.AddComponent<Image>();
                pBg.color = new Color32(252, 244, 222, 225);
                pBg.raycastTarget = false;
                Outline pOut = pill.AddComponent<Outline>();
                pOut.effectColor = new Color32(92, 58, 28, 200);
                pOut.effectDistance = new Vector2(1f, -1f);

                TextMeshProUGUI lbl = CreateTMP("Label", pill.transform, shortLabel, 11.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
                StretchFull(lbl.rectTransform);
            }

            _dynamicMarkers.Add(dot);
        }

        private void OnParcelClicked(LandExpansionZoneDef def)
        {
            if (_selectedInfoTitle == null || _selectedInfoBody == null) return;

            LandExpansionManager mgr = LandExpansionManager.Instance;
            bool unlocked = mgr != null && mgr.IsZoneUnlocked(def.ZoneId);
            bool adjacent = !unlocked && mgr != null && mgr.IsAdjacentToUnlockedLand(def);

            _selectedInfoTitle.text = def.DisplayName.ToUpperInvariant();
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
        // 1:1 CARVED-WALNUT & PARCHMENT UI CONSTRUCTION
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

            // Dimmed fullscreen backdrop
            _panelRoot = CreateUIObject("ValleyMapBackdrop", canvasGo.transform);
            StretchFull(_panelRoot.GetComponent<RectTransform>());
            Image bgImg = _panelRoot.AddComponent<Image>();
            bgImg.color = new Color32(16, 10, 6, 182);

            Button backdropBtn = _panelRoot.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(CloseViaManager);

            // Outer Carved Walnut Book Frame (1120 x 756)
            GameObject frame = CreateUIObject("MapWoodFrame", _panelRoot.transform);
            RectTransform frameRt = frame.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.sizeDelta = new Vector2(1120f, 756f);

            Image frameImg = frame.AddComponent<Image>();
            frameImg.color = WoodOuterBg;
            frameImg.raycastTarget = true;

            Shadow outerShadow = frame.AddComponent<Shadow>();
            outerShadow.effectColor = new Color32(10, 5, 2, 200);
            outerShadow.effectDistance = new Vector2(0f, -8f);

            Outline frameOut = frame.AddComponent<Outline>();
            frameOut.effectColor = GoldBorder;
            frameOut.effectDistance = new Vector2(3f, -3f);

            // Corner brass accents
            CreateCornerBrass(frame.transform, new Vector2(0f, 1f), new Vector2(10f, -10f));
            CreateCornerBrass(frame.transform, new Vector2(1f, 1f), new Vector2(-10f, -10f));
            CreateCornerBrass(frame.transform, new Vector2(0f, 0f), new Vector2(10f, 10f));
            CreateCornerBrass(frame.transform, new Vector2(1f, 0f), new Vector2(-10f, 10f));

            // Header bar (height 74px)
            TextMeshProUGUI title = CreateTMP("Title", frame.transform, "VADİ HARİTASI", 29f, FontStyles.Bold, GoldTitle, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(30f, -12f);
            title.rectTransform.sizeDelta = new Vector2(320f, 48f);
            title.characterSpacing = 1.5f;
            Shadow titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color32(34, 18, 6, 220);
            titleShadow.effectDistance = new Vector2(1.5f, -2f);

            // Center Carved-Wood Season/Day/Time Plaque
            GameObject plaque = CreateUIObject("TimePlaque", frame.transform);
            RectTransform plRt = plaque.GetComponent<RectTransform>();
            plRt.anchorMin = new Vector2(0.5f, 1f);
            plRt.anchorMax = new Vector2(0.5f, 1f);
            plRt.pivot = new Vector2(0.5f, 1f);
            plRt.anchoredPosition = new Vector2(-20f, -14f);
            plRt.sizeDelta = new Vector2(356f, 44f);
            Image plImg = plaque.AddComponent<Image>();
            plImg.color = WoodPlaqueBg;
            Outline plOut = plaque.AddComponent<Outline>();
            plOut.effectColor = GoldBorder;
            plOut.effectDistance = new Vector2(1.8f, -1.8f);

            HorizontalLayoutGroup plHlg = plaque.AddComponent<HorizontalLayoutGroup>();
            plHlg.childAlignment = TextAnchor.MiddleCenter;
            plHlg.spacing = 10f;
            plHlg.childControlWidth = false;
            plHlg.childControlHeight = false;

            Sprite sunSprite = LoadResourceSprite("Icon_Map_Sun");
            if (sunSprite != null)
            {
                GameObject sunGo = CreateUIObject("SunIcon", plaque.transform);
                Image sunImg = sunGo.AddComponent<Image>();
                sunImg.sprite = sunSprite;
                sunImg.preserveAspect = true;
                sunImg.raycastTarget = false;
                sunGo.GetComponent<RectTransform>().sizeDelta = new Vector2(24f, 24f);
            }

            _headerSubText = CreateTMP("HeaderSub", plaque.transform, "BAHAR • 1. GÜN • 06:00", 17.5f, FontStyles.Bold, new Color32(252, 238, 206, 255), TextAlignmentOptions.MidlineLeft);
            _headerSubText.textWrappingMode = TextWrappingModes.NoWrap;
            ContentSizeFitter plCsf = _headerSubText.gameObject.AddComponent<ContentSizeFitter>();
            plCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            plCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Right Crimson-Wood "Kapat [M]" Button
            GameObject closeGo = CreateUIObject("CloseButton", frame.transform);
            RectTransform cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-24f, -15f);
            cRt.sizeDelta = new Vector2(138f, 44f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = CloseBtnBg;
            Outline cOut = closeGo.AddComponent<Outline>();
            cOut.effectColor = GoldBorder;
            cOut.effectDistance = new Vector2(2f, -2f);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(CloseViaManager);
            TextMeshProUGUI cTxt = CreateTMP("CloseTxt", closeGo.transform, "Kapat [M]", 18f, FontStyles.Bold, new Color32(255, 244, 222, 255), TextAlignmentOptions.Center);
            StretchFull(cTxt.rectTransform);

            // Inner Antique Parchment Page
            GameObject sheet = CreateUIObject("MapParchment", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 22f, 22f, 22f, 74f);
            Image sheetImg = sheet.AddComponent<Image>();
            sheetImg.color = ParchmentPage;
            Outline sheetOut = sheet.AddComponent<Outline>();
            sheetOut.effectColor = new Color32(142, 104, 62, 220);
            sheetOut.effectDistance = new Vector2(2f, -2f);

            // Subtle inner page hairline frame
            GameObject pageHl = CreateUIObject("PageHairline", sheet.transform);
            StretchFull(pageHl.GetComponent<RectTransform>(), 7f, 7f, 7f, 7f);
            Image phImg = pageHl.AddComponent<Image>();
            phImg.color = new Color32(0, 0, 0, 0);
            phImg.raycastTarget = false;
            Outline phOut = pageHl.AddComponent<Outline>();
            phOut.effectColor = ParchmentHairline;
            phOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Left Side: Carved Wooden Bezel around the 10x10 Map Grid
            GameObject mapBezel = CreateUIObject("MapWoodBezel", sheet.transform);
            RectTransform bezelRt = mapBezel.GetComponent<RectTransform>();
            bezelRt.anchorMin = new Vector2(0f, 0.5f);
            bezelRt.anchorMax = new Vector2(0f, 0.5f);
            bezelRt.pivot = new Vector2(0f, 0.5f);
            bezelRt.anchoredPosition = new Vector2(22f, 0f);
            bezelRt.sizeDelta = new Vector2(MapFrameSize, MapFrameSize);

            Image bezelImg = mapBezel.AddComponent<Image>();
            bezelImg.color = WoodBezelBg;
            Outline bezelOut = mapBezel.AddComponent<Outline>();
            bezelOut.effectColor = new Color32(62, 36, 16, 255);
            bezelOut.effectDistance = new Vector2(2.5f, -2.5f);

            // Brass corner squares on the map bezel
            CreateCornerBrass(mapBezel.transform, new Vector2(0f, 1f), new Vector2(8f, -8f));
            CreateCornerBrass(mapBezel.transform, new Vector2(1f, 1f), new Vector2(-8f, -8f));
            CreateCornerBrass(mapBezel.transform, new Vector2(0f, 0f), new Vector2(8f, 8f));
            CreateCornerBrass(mapBezel.transform, new Vector2(1f, 0f), new Vector2(-8f, 8f));

            // Compass Letters embedded cleanly in the wooden bezel (K / G / D / B)
            AddCompassLabel(mapBezel.transform, "K", new Vector2(0.5f, 1f), new Vector2(0f, -12f));
            AddCompassLabel(mapBezel.transform, "G", new Vector2(0.5f, 0f), new Vector2(0f, 12f));
            AddCompassLabel(mapBezel.transform, "D", new Vector2(1f, 0.5f), new Vector2(-12f, 0f));
            AddCompassLabel(mapBezel.transform, "B", new Vector2(0f, 0.5f), new Vector2(12f, 0f));

            // Inner 10x10 Grid Container
            GameObject mapBox = CreateUIObject("MapGridContainer", mapBezel.transform);
            _mapGridRoot = mapBox.GetComponent<RectTransform>();
            _mapGridRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _mapGridRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _mapGridRoot.pivot = new Vector2(0.5f, 0.5f);
            _mapGridRoot.sizeDelta = new Vector2(MapAreaSize, MapAreaSize);

            Image mapBg = mapBox.AddComponent<Image>();
            mapBg.color = new Color32(72, 54, 34, 255);

            BuildParcelGridCells();

            // Dynamic markers layer
            GameObject markersGo = CreateUIObject("MarkersLayer", mapBox.transform);
            _markersRoot = markersGo.GetComponent<RectTransform>();
            StretchFull(_markersRoot);

            // Player location pin (extracted 1:1 golden teardrop or arrow fallback)
            GameObject pGo = CreateUIObject("PlayerPin", mapBox.transform);
            _playerArrowRect = pGo.GetComponent<RectTransform>();
            _playerArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            _playerArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            _playerArrowRect.pivot = new Vector2(0.5f, 0.25f);

            Image pImg = pGo.AddComponent<Image>();
            pImg.raycastTarget = false;
            Sprite pinSprite = LoadResourceSprite("Icon_Map_PlayerPin");
            if (pinSprite != null)
            {
                pImg.sprite = pinSprite;
                pImg.preserveAspect = true;
                pImg.color = Color.white;
                _playerArrowRect.sizeDelta = new Vector2(24f, 34f);
            }
            else
            {
                _playerArrowRect.sizeDelta = new Vector2(18f, 18f);
                pImg.color = new Color32(255, 224, 56, 255);
                Outline pOut = pGo.AddComponent<Outline>();
                pOut.effectColor = Color.black;
                pOut.effectDistance = new Vector2(2f, -2f);
                TextMeshProUGUI pArrow = CreateTMP("Arrow", pGo.transform, "▲", 15f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
                StretchFull(pArrow.rectTransform);
            }

            // Right Side Column (3 Antique Parchment Cards matching Image 2)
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
                    GameObject tile = CreateGridCell(gx, gz, cellSize, TileStarterColor, out _);
                    Button btn = tile.AddComponent<Button>();
                    btn.onClick.AddListener(() =>
                    {
                        if (_selectedInfoTitle != null) _selectedInfoTitle.text = "MİRAS ÇİFTLİK MERKEZİ";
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
                GameObject tile = CreateGridCell(def.GridX, def.GridZ, cellSize, TileLockedColor, out Image overlayIcon);
                _zoneTiles[def.ZoneId] = new TileCellWidgets
                {
                    TileBg = tile.GetComponent<Image>(),
                    OverlayIcon = overlayIcon
                };

                Button btn = tile.AddComponent<Button>();
                LandExpansionZoneDef captured = def;
                btn.onClick.AddListener(() => OnParcelClicked(captured));
            }
        }

        private GameObject CreateGridCell(int gx, int gz, float cellSize, Color32 initialColor, out Image overlayIcon)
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

            // Centered overlay icon (padlock for locked, red flag for expandable)
            GameObject iconGo = CreateUIObject("StateIcon", go.transform);
            RectTransform iRt = iconGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.pivot = new Vector2(0.5f, 0.5f);
            iRt.sizeDelta = new Vector2(22f, 22f);
            overlayIcon = iconGo.AddComponent<Image>();
            overlayIcon.preserveAspect = true;
            overlayIcon.raycastTarget = false;
            iconGo.SetActive(false);

            return go;
        }

        private void BuildRightSidePanel(Transform sheet)
        {
            GameObject side = CreateUIObject("RightInfoPanel", sheet);
            RectTransform sRt = side.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(1f, 0.5f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.pivot = new Vector2(1f, 0.5f);
            sRt.anchoredPosition = new Vector2(-22f, 0f);
            sRt.sizeDelta = new Vector2(382f, MapFrameSize);

            VerticalLayoutGroup vlg = side.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 1. Open Expansion Parcels Card (with big counter + progress bar + shovel icon)
            GameObject statCard = CreateAntiqueCard("ParcelStatsCard", side.transform, 166f);

            TextMeshProUGUI statHeader = CreateTMP("Header", statCard.transform, "AÇIK GENİŞLEME PARSELİ", 17.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
            SetTopStretch(statHeader.rectTransform, 14f, -14f, 24f);

            _parcelBigCounter = CreateTMP("BigCounter", statCard.transform, "0 / 96", 36f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
            SetTopStretch(_parcelBigCounter.rectTransform, 14f, -42f, 44f);

            // Progress bar track
            GameObject barTrack = CreateUIObject("ProgressTrack", statCard.transform);
            RectTransform btRt = barTrack.GetComponent<RectTransform>();
            btRt.anchorMin = new Vector2(0f, 1f);
            btRt.anchorMax = new Vector2(1f, 1f);
            btRt.pivot = new Vector2(0.5f, 1f);
            btRt.offsetMin = new Vector2(26f, -118f);
            btRt.offsetMax = new Vector2(-38f, -98f);
            Image btImg = barTrack.AddComponent<Image>();
            btImg.color = new Color32(226, 212, 178, 255);
            Outline btOut = barTrack.AddComponent<Outline>();
            btOut.effectColor = new Color32(138, 102, 54, 255);
            btOut.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject barFillGo = CreateUIObject("Fill", barTrack.transform);
            RectTransform fillRt = barFillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0.125f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _parcelProgressFill = barFillGo.AddComponent<Image>();
            _parcelProgressFill.color = new Color32(114, 168, 74, 255);
            _parcelProgressFill.raycastTarget = false;

            // Golden shovel icon overlapping the right edge of the progress bar
            Sprite shovelSprite = LoadResourceSprite("Icon_Map_Shovel");
            if (shovelSprite != null)
            {
                GameObject shGo = CreateUIObject("ShovelIcon", statCard.transform);
                RectTransform shRt = shGo.GetComponent<RectTransform>();
                shRt.anchorMin = new Vector2(1f, 1f);
                shRt.anchorMax = new Vector2(1f, 1f);
                shRt.pivot = new Vector2(1f, 0.5f);
                shRt.anchoredPosition = new Vector2(-14f, -108f);
                shRt.sizeDelta = new Vector2(38f, 34f);
                Image shImg = shGo.AddComponent<Image>();
                shImg.sprite = shovelSprite;
                shImg.preserveAspect = true;
                shImg.raycastTarget = false;
            }

            _parcelStatsText = CreateTMP("StatsCaption", statCard.transform, "Açık Genişleme Parseli: 0 / 96", 14.5f, FontStyles.Normal, InkWarm, TextAlignmentOptions.Center);
            SetTopStretch(_parcelStatsText.rectTransform, 14f, -128f, 24f);

            // 2. Selected Parcel Details Card
            GameObject infoCard = CreateAntiqueCard("SelectedParcelCard", side.transform, 192f);
            _selectedInfoTitle = CreateTMP("InfoTitle", infoCard.transform, "BİR PARSEL SEÇ", 19f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.TopLeft);
            SetTopStretch(_selectedInfoTitle.rectTransform, 18f, -16f, 28f);

            _selectedInfoBody = CreateTMP(
                "InfoBody", infoCard.transform,
                "Haritadaki herhangi bir kareye tıklayarak o arazinin adını, gerekli seviyesini ve altın maliyetini görebilirsin.",
                14.5f, FontStyles.Normal, InkEspresso, TextAlignmentOptions.TopLeft);
            RectTransform bodyRt = _selectedInfoBody.rectTransform;
            bodyRt.anchorMin = Vector2.zero;
            bodyRt.anchorMax = Vector2.one;
            bodyRt.offsetMin = new Vector2(18f, 14f);
            bodyRt.offsetMax = new Vector2(-18f, -50f);

            // 3. Map Legend Card ("HARİTA ANAHTARI")
            GameObject legendCard = CreateAntiqueCard("LegendCard", side.transform, 242f);
            TextMeshProUGUI legTitle = CreateTMP("LegendTitle", legendCard.transform, "HARİTA ANAHTARI", 18.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.TopLeft);
            SetTopStretch(legTitle.rectTransform, 18f, -16f, 26f);

            GameObject legList = CreateUIObject("LegendList", legendCard.transform);
            RectTransform llRt = legList.GetComponent<RectTransform>();
            llRt.anchorMin = Vector2.zero;
            llRt.anchorMax = Vector2.one;
            llRt.offsetMin = new Vector2(18f, 14f);
            llRt.offsetMax = new Vector2(-18f, -48f);

            VerticalLayoutGroup lvlg = legList.AddComponent<VerticalLayoutGroup>();
            lvlg.spacing = 8f;
            lvlg.childControlWidth = true;
            lvlg.childControlHeight = true;
            lvlg.childForceExpandWidth = true;
            lvlg.childForceExpandHeight = false;

            AddLegendRow(legList.transform, new Color32(252, 212, 62, 255), "▲", null, "Senin Konumun (▲)");
            AddLegendRow(legList.transform, TileUnlockedColor, null, null, "Açık Çiftlik Arazisi");
            AddLegendRow(legList.transform, TileFrontierColor, null, null, "Genişletilebilir Arazi");
            AddLegendRow(legList.transform, TileLockedColor, null, LoadResourceSprite("Icon_Map_Lock"), "Kilitli / Keşfedilmemiş");
            AddLegendRow(legList.transform, new Color32(0, 0, 0, 0), null, LoadResourceSprite("Icon_Map_LegendPOI"), "Önemli Noktalar (Ev, Tüccar, Kamyonet)");
        }

        private void AddLegendRow(Transform parent, Color32 swatchColor, string symbol, Sprite iconSprite, string label)
        {
            GameObject row = CreateUIObject("LegendRow", parent);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 30f);
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.minHeight = 30f;
            le.preferredHeight = 30f;
            le.flexibleHeight = 0f;

            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            GameObject swatch = CreateUIObject("Swatch", row.transform);
            swatch.GetComponent<RectTransform>().sizeDelta = new Vector2(26f, 26f);
            Image sImg = swatch.AddComponent<Image>();

            if (iconSprite != null && swatchColor.a == 0)
            {
                sImg.sprite = iconSprite;
                sImg.preserveAspect = true;
                sImg.color = Color.white;
            }
            else
            {
                sImg.color = swatchColor;
                Outline sOut = swatch.AddComponent<Outline>();
                sOut.effectColor = new Color32(72, 46, 22, 220);
                sOut.effectDistance = new Vector2(1.2f, -1.2f);

                if (iconSprite != null)
                {
                    GameObject inner = CreateUIObject("Icon", swatch.transform);
                    RectTransform iRt = inner.GetComponent<RectTransform>();
                    iRt.anchorMin = new Vector2(0.5f, 0.5f);
                    iRt.anchorMax = new Vector2(0.5f, 0.5f);
                    iRt.sizeDelta = new Vector2(14f, 16f);
                    Image iImg = inner.AddComponent<Image>();
                    iImg.sprite = iconSprite;
                    iImg.preserveAspect = true;
                }
                else if (!string.IsNullOrEmpty(symbol))
                {
                    TextMeshProUGUI sym = CreateTMP("Sym", swatch.transform, symbol, 13f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
                    StretchFull(sym.rectTransform);
                }
            }

            TextMeshProUGUI txt = CreateTMP("Label", row.transform, label, 14.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.MidlineLeft);
            txt.rectTransform.sizeDelta = new Vector2(304f, 26f);
        }

        // =========================================================================
        // UI & SPRITE HELPERS
        // =========================================================================

        private static GameObject CreateAntiqueCard(string name, Transform parent, float height)
        {
            GameObject card = CreateUIObject(name, parent);
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, height);
            LayoutElement le = card.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleHeight = 0f;

            Image bg = card.AddComponent<Image>();
            bg.color = CardCream;

            Outline outer = card.AddComponent<Outline>();
            outer.effectColor = CardBorderOuter;
            outer.effectDistance = new Vector2(1.8f, -1.8f);

            GameObject inner = CreateUIObject("InnerHairline", card.transform);
            StretchFull(inner.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
            Image iImg = inner.AddComponent<Image>();
            iImg.color = new Color32(0, 0, 0, 0);
            iImg.raycastTarget = false;
            Outline innerOut = inner.AddComponent<Outline>();
            innerOut.effectColor = CardBorderInner;
            innerOut.effectDistance = new Vector2(1f, -1f);

            CreatePinDot(card.transform, new Vector2(0f, 1f), new Vector2(6f, -6f));
            CreatePinDot(card.transform, new Vector2(1f, 1f), new Vector2(-6f, -6f));
            CreatePinDot(card.transform, new Vector2(0f, 0f), new Vector2(6f, 6f));
            CreatePinDot(card.transform, new Vector2(1f, 0f), new Vector2(-6f, 6f));

            return card;
        }

        private static void CreatePinDot(Transform parent, Vector2 anchor, Vector2 offset)
        {
            GameObject dot = CreateUIObject("PinDot", parent);
            Image img = dot.AddComponent<Image>();
            img.color = CardPinDot;
            img.raycastTarget = false;
            RectTransform rt = dot.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(4f, 4f);
        }

        private static void CreateCornerBrass(Transform parent, Vector2 anchor, Vector2 offset)
        {
            GameObject br = CreateUIObject("CornerBrass", parent);
            Image img = br.AddComponent<Image>();
            img.color = GoldBorder;
            img.raycastTarget = false;
            RectTransform rt = br.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(9f, 9f);
        }

        private void AddCompassLabel(Transform parent, string letter, Vector2 anchor, Vector2 offset)
        {
            TextMeshProUGUI lbl = CreateTMP($"Compass_{letter}", parent, letter, 15.5f, FontStyles.Bold, GoldTitle, TextAlignmentOptions.Center);
            RectTransform rt = lbl.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(24f, 22f);
        }

        private static Sprite LoadResourceSprite(string fileNameWithoutExt)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExt)) return null;
            if (SpriteCache.TryGetValue(fileNameWithoutExt, out Sprite cached) && cached != null)
            {
                return cached;
            }

            string path = ResourceFolder + fileNameWithoutExt;
            Sprite s = Resources.Load<Sprite>(path);
            if (s == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(path);
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    s = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }

            if (s != null) SpriteCache[fileNameWithoutExt] = s;
            return s;
        }

        private void ResolveFont()
        {
            _font = TMP_Settings.defaultFontAsset;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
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

        private static void StretchFull(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void SetTopStretch(RectTransform rt, float sidePad, float topY, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(sidePad, topY - height);
            rt.offsetMax = new Vector2(-sidePad, topY);
        }
    }
}
