using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Phase 5 Top-Center Rustic Compass Ribbon HUD ("Vadi Pusula Şeridi"):
    /// - Smoothly scrolls cardinal headings (K, KD, D, GD, G, GB, B, KB) synced to camera yaw.
    /// - Shows live POI markers with distance for Merchant Shop, Blacksmith Anvil, Repaired Farm Truck,
    ///   Shipping Depot (+35%), and active Festival Bazaar — zero GC per frame!
    /// </summary>
    public class ValleyCompassHUD : MonoBehaviour
    {
        public static ValleyCompassHUD Instance { get; private set; }

        private const float StripWidth = 420f;
        private const float StripHeight = 32f;
        private const float HalfFovDegrees = 78f;

        private static readonly (float deg, string label, bool major)[] Bearings =
        {
            (  0f, "K",  true),
            ( 45f, "KD", false),
            ( 90f, "D",  true),
            (135f, "GD", false),
            (180f, "G",  true),
            (225f, "GB", false),
            (270f, "B",  true),
            (315f, "KB", false)
        };

        private sealed class PoiSlot
        {
            public RectTransform Rect;
            public Image Dot;
            public TextMeshProUGUI Label;
        }

        private GameObject _barRoot;
        private RectTransform _clipRect;
        private TextMeshProUGUI[] _bearingLabels;
        private PoiSlot[] _poiSlots;
        private readonly List<(Vector3 pos, string tag, Color32 color)> _poiBuffer = new List<(Vector3, string, Color32)>(8);
        private Transform _cachedPlayer;
        private Camera _cachedCam;
        private float _nextPoiScanTime;

        public static ValleyCompassHUD EnsureCreated()
        {
            if (Instance != null) return Instance;
            ValleyCompassHUD existing = FindAnyObjectByType<ValleyCompassHUD>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ClockAndGoldHUD.Instance != null
                ? ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>()
                : FindAnyObjectByType<Canvas>();
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("ValleyCompassHUD", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<ValleyCompassHUD>();
            Instance.BuildUI();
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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildUI()
        {
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            TMP_FontAsset font = refTmp != null ? refTmp.font : null;

            _barRoot = gameObject;
            RectTransform rt = GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -10f);
            rt.sizeDelta = new Vector2(StripWidth, StripHeight);

            Image bg = gameObject.AddComponent<Image>();
            bg.color = new Color32(42, 26, 14, 214);
            bg.raycastTarget = false;

            Outline outline = gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(196, 150, 72, 230);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            // Clipped inner ribbon area
            GameObject clip = new GameObject("RibbonClip", typeof(RectTransform), typeof(RectMask2D));
            clip.transform.SetParent(transform, false);
            _clipRect = clip.GetComponent<RectTransform>();
            _clipRect.anchorMin = Vector2.zero;
            _clipRect.anchorMax = Vector2.one;
            _clipRect.offsetMin = new Vector2(8f, 2f);
            _clipRect.offsetMax = new Vector2(-8f, -2f);

            // Center gold needle tick
            GameObject needle = new GameObject("CenterNeedle", typeof(RectTransform), typeof(Image));
            needle.transform.SetParent(transform, false);
            RectTransform nRt = needle.GetComponent<RectTransform>();
            nRt.anchorMin = new Vector2(0.5f, 1f);
            nRt.anchorMax = new Vector2(0.5f, 1f);
            nRt.pivot = new Vector2(0.5f, 1f);
            nRt.anchoredPosition = new Vector2(0f, 2f);
            nRt.sizeDelta = new Vector2(3f, 8f);
            Image nImg = needle.GetComponent<Image>();
            nImg.color = new Color32(252, 218, 108, 255);
            nImg.raycastTarget = false;

            // Cardinal & intercardinal bearing labels
            _bearingLabels = new TextMeshProUGUI[Bearings.Length];
            for (int i = 0; i < Bearings.Length; i++)
            {
                GameObject lblGo = new GameObject($"Bearing_{Bearings[i].label}", typeof(RectTransform));
                lblGo.transform.SetParent(_clipRect, false);
                RectTransform lRt = lblGo.GetComponent<RectTransform>();
                lRt.anchorMin = new Vector2(0.5f, 0.5f);
                lRt.anchorMax = new Vector2(0.5f, 0.5f);
                lRt.sizeDelta = new Vector2(36f, 24f);

                TextMeshProUGUI tmp = lblGo.AddComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.text = Bearings[i].label;
                tmp.fontSize = Bearings[i].major ? 14f : 11f;
                tmp.fontStyle = Bearings[i].major ? FontStyles.Bold : FontStyles.Normal;
                tmp.color = Bearings[i].major ? new Color32(252, 232, 176, 255) : new Color32(198, 178, 144, 210);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
                _bearingLabels[i] = tmp;
            }

            // Pooled POI marker slots (max 6 simultaneous world markers)
            _poiSlots = new PoiSlot[6];
            for (int i = 0; i < _poiSlots.Length; i++)
            {
                GameObject pGo = new GameObject($"PoiMarker_{i}", typeof(RectTransform));
                pGo.transform.SetParent(_clipRect, false);
                RectTransform pRt = pGo.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0.5f, 0.5f);
                pRt.anchorMax = new Vector2(0.5f, 0.5f);
                pRt.sizeDelta = new Vector2(90f, 24f);

                GameObject dotGo = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                dotGo.transform.SetParent(pGo.transform, false);
                RectTransform dRt = dotGo.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0.5f, 1f);
                dRt.anchorMax = new Vector2(0.5f, 1f);
                dRt.pivot = new Vector2(0.5f, 1f);
                dRt.anchoredPosition = new Vector2(0f, -1f);
                dRt.sizeDelta = new Vector2(7f, 7f);
                Image dotImg = dotGo.GetComponent<Image>();
                dotImg.raycastTarget = false;

                GameObject txtGo = new GameObject("Tag", typeof(RectTransform));
                txtGo.transform.SetParent(pGo.transform, false);
                RectTransform tRt = txtGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0f);
                tRt.anchorMax = new Vector2(1f, 0.72f);
                tRt.offsetMin = Vector2.zero;
                tRt.offsetMax = Vector2.zero;
                TextMeshProUGUI tmp = txtGo.AddComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.fontSize = 10f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;

                pGo.SetActive(false);
                _poiSlots[i] = new PoiSlot { Rect = pRt, Dot = dotImg, Label = tmp };
            }
        }

        private void LateUpdate()
        {
            if (_barRoot == null) return;

            bool hide = (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen)
                     || (OpeningStoryIntroController.Instance != null && OpeningStoryIntroController.Instance.IsOpen);
            if (_clipRect != null && _clipRect.gameObject.activeSelf == hide)
            {
                _clipRect.gameObject.SetActive(!hide);
                Image bg = GetComponent<Image>();
                if (bg != null) bg.enabled = !hide;
            }
            if (hide) return;

            if (_cachedCam == null) _cachedCam = Camera.main;
            if (_cachedCam == null) return;

            if (_cachedPlayer == null)
            {
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _cachedPlayer = pc.transform;
            }

            float camYaw = _cachedCam.transform.eulerAngles.y;
            float usableHalfW = (StripWidth - 20f) * 0.5f;

            // 1. Update cardinal bearings along the ribbon
            for (int i = 0; i < Bearings.Length; i++)
            {
                float delta = Mathf.DeltaAngle(camYaw, Bearings[i].deg);
                bool visible = Mathf.Abs(delta) <= HalfFovDegrees;
                _bearingLabels[i].gameObject.SetActive(visible);
                if (visible)
                {
                    float x = (delta / HalfFovDegrees) * usableHalfW;
                    _bearingLabels[i].rectTransform.anchoredPosition = new Vector2(x, -1f);
                }
            }

            // 2. Refresh world POI list every 0.8s (zero GC)
            if (Time.unscaledTime >= _nextPoiScanTime)
            {
                _nextPoiScanTime = Time.unscaledTime + 0.8f;
                RebuildPoiBuffer();
            }

            Vector3 origin = _cachedPlayer != null ? _cachedPlayer.position : _cachedCam.transform.position;
            int shown = 0;
            for (int i = 0; i < _poiBuffer.Count && shown < _poiSlots.Length; i++)
            {
                var poi = _poiBuffer[i];
                Vector3 toPoi = poi.pos - origin;
                toPoi.y = 0f;
                float dist = toPoi.magnitude;
                if (dist < 4.5f) continue;

                float poiYaw = Mathf.Atan2(toPoi.x, toPoi.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(camYaw, poiYaw);
                if (Mathf.Abs(delta) > HalfFovDegrees) continue;

                PoiSlot slot = _poiSlots[shown++];
                slot.Rect.gameObject.SetActive(true);
                slot.Rect.anchoredPosition = new Vector2((delta / HalfFovDegrees) * usableHalfW, 0f);
                slot.Dot.color = poi.color;
                slot.Label.color = poi.color;
                slot.Label.text = $"{poi.tag} {Mathf.RoundToInt(dist)}m";
            }

            for (int i = shown; i < _poiSlots.Length; i++)
            {
                _poiSlots[i].Rect.gameObject.SetActive(false);
            }
        }

        private void RebuildPoiBuffer()
        {
            _poiBuffer.Clear();

            // 1. Blacksmith Anvil Station
            if (BlacksmithAnvilStation.Instance != null)
            {
                _poiBuffer.Add((BlacksmithAnvilStation.Instance.transform.position, "Örs", new Color32(236, 152, 86, 255)));
            }

            // 2. Festival Bazaar (when open!)
            if (FestivalMarketAreaController.IsMarketOpen)
            {
                _poiBuffer.Add((FestivalMarketAreaController.MarketWorldPosition, "Pazar", new Color32(255, 114, 108, 255)));
            }

            // 3. Shipping Depot (+35% Bulk Delivery) — shown whenever Truck is repaired or loaded
            if (TruckCargoDeliveryController.Instance != null &&
                (FarmTruckVehicleController.ActiveTruck != null || TruckCargoDeliveryController.Instance.TotalCargoCount > 0))
            {
                _poiBuffer.Add((TruckCargoDeliveryController.Instance.DepotPosition, "İskele", new Color32(104, 236, 134, 255)));
            }

            // 4. Repaired Farm Truck (when parked & not driving)
            if (FarmTruckVehicleController.ActiveTruck != null && !FarmTruckVehicleController.IsPlayerDrivingAnyTruck)
            {
                _poiBuffer.Add((FarmTruckVehicleController.ActiveTruck.transform.position, "Kamyon", new Color32(252, 198, 86, 255)));
            }
        }
    }
}
