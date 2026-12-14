using FarmASU.Core;
using FarmASU.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Bottom-left quick-access HUD buttons ([M] HARİTA and [N] KÖY).
    /// Renders the exact 1:1 illustrated rustic carved-wood button artwork and dynamically snaps
    /// immediately to the right of ControlsHintHUD's [B] button so they NEVER overlap [Tab]/[C]/[B]
    /// at any resolution or aspect ratio.
    /// </summary>
    public class MapAndVillageShortcutButtons : MonoBehaviour
    {
        private const string MapSpriteResourcePath     = "UI/VillageRelations/Btn_Map_M";
        private const string VillageSpriteResourcePath = "UI/VillageRelations/Btn_Village_N";
        private const float ButtonAspectRatio          = 436f / 450f;
        private const float ButtonGapPx                = 10f;
        private const float GapFromBuildButtonPx       = 12f;

        public static MapAndVillageShortcutButtons Instance { get; private set; }

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RectTransform _rootRt;
        private RectTransform _mapBtnRt;
        private RectTransform _villageBtnRt;
        private Image _villageGlowImg;

        private ControlsHintHUD _cachedControlsHud;
        private readonly Vector3[] _worldCorners = new Vector3[4];
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;
        private bool _hasAlignedToBuildButton;
        private float _nextAlignCheckTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureCreated();
        }

        public static MapAndVillageShortcutButtons EnsureCreated()
        {
            if (Instance != null) return Instance;

            MapAndVillageShortcutButtons existing = FindAnyObjectByType<MapAndVillageShortcutButtons>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[MapAndVillageShortcutButtons]");
            Instance = go.AddComponent<MapAndVillageShortcutButtons>();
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
            BuildHUD();
        }

        private void Start()
        {
            TryAlignNextToBuildButton();
        }

        private void LateUpdate()
        {
            // Keep aligned on resolution changes or if ControlsHintHUD initialized a frame later
            if (!_hasAlignedToBuildButton ||
                Screen.width != _lastScreenWidth ||
                Screen.height != _lastScreenHeight ||
                Time.unscaledTime >= _nextAlignCheckTime)
            {
                TryAlignNextToBuildButton();
                _nextAlignCheckTime = Time.unscaledTime + 1.0f;
            }

            // Subtle golden glow pulse on [N] KÖY when a Village Festival is active today
            if (_villageGlowImg != null)
            {
                bool festivalToday = VillageEventManager.Instance != null &&
                                     VillageEventManager.Instance.ActiveFestival != VillageFestivalKind.None;
                if (festivalToday)
                {
                    if (!_villageGlowImg.gameObject.activeSelf)
                    {
                        _villageGlowImg.gameObject.SetActive(true);
                    }
                    float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.8f);
                    _villageGlowImg.color = new Color(1f, 0.82f, 0.28f, 0.40f + 0.40f * pulse);
                }
                else if (_villageGlowImg.gameObject.activeSelf)
                {
                    _villageGlowImg.gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void BuildHUD()
        {
            GameObject canvasGo = new GameObject("MapVillageShortcutsCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 18;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            GameObject root = new GameObject("ShortcutRow");
            root.transform.SetParent(canvasGo.transform, false);
            _rootRt = root.AddComponent<RectTransform>();
            _rootRt.anchorMin = new Vector2(0f, 0f);
            _rootRt.anchorMax = new Vector2(0f, 0f);
            _rootRt.pivot = new Vector2(0f, 0f);
            // Safe non-overlapping fallback position (to the right of [Tab], [C], [B])
            _rootRt.anchoredPosition = new Vector2(304f, 18f);
            _rootRt.sizeDelta = new Vector2(162f, 76f);

            // [M] HARİTA button
            _mapBtnRt = CreateIllustratedShortcutButton(
                root.transform,
                "MapShortcutBtn",
                MapSpriteResourcePath,
                "M",
                "HARİTA",
                new Color32(78, 114, 58, 255),
                () =>
                {
                    ValleyMapUI map = ValleyMapUI.EnsureCreated();
                    if (map == null) return;
                    if (UIManager.Instance != null) UIManager.Instance.ToggleModal(map);
                    else if (map.IsOpen) map.Close();
                    else map.Open();
                },
                out _);

            // [N] KÖY button (with optional golden glow behind it during active festivals)
            _villageBtnRt = CreateIllustratedShortcutButton(
                root.transform,
                "VillageShortcutBtn",
                VillageSpriteResourcePath,
                "N",
                "KÖY",
                new Color32(146, 76, 46, 255),
                () =>
                {
                    VillageRelationsUI rel = VillageRelationsUI.EnsureCreated();
                    if (rel != null) rel.Toggle();
                },
                out _villageGlowImg);

            ApplyButtonSizes(76f);
        }

        private RectTransform CreateIllustratedShortcutButton(
            Transform parent,
            string name,
            string spriteResourcePath,
            string fallbackKey,
            string fallbackLabel,
            Color32 fallbackBgColor,
            UnityEngine.Events.UnityAction onClick,
            out Image glowBehind)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);

            // Optional festival glow frame behind button
            GameObject glowGo = new GameObject("FestivalGlow");
            glowGo.transform.SetParent(go.transform, false);
            RectTransform gRt = glowGo.AddComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(-4f, -4f);
            gRt.offsetMax = new Vector2(4f, 4f);
            glowBehind = glowGo.AddComponent<Image>();
            glowBehind.color = new Color(1f, 0.84f, 0.30f, 0.65f);
            glowBehind.raycastTarget = false;
            glowGo.SetActive(false);

            // Main button graphic
            GameObject artGo = new GameObject("Art");
            artGo.transform.SetParent(go.transform, false);
            RectTransform artRt = artGo.AddComponent<RectTransform>();
            artRt.anchorMin = Vector2.zero;
            artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;

            Image artImg = artGo.AddComponent<Image>();
            Sprite artSprite = LoadResourceSprite(spriteResourcePath);

            if (artSprite != null)
            {
                artImg.sprite = artSprite;
                artImg.preserveAspect = true;
                artImg.color = Color.white;

                Shadow dropShadow = artGo.AddComponent<Shadow>();
                dropShadow.effectColor = new Color32(10, 6, 2, 165);
                dropShadow.effectDistance = new Vector2(0f, -3f);
            }
            else
            {
                // Crisp fallback if sprite asset is unavailable
                artImg.color = fallbackBgColor;
                Outline outline = artGo.AddComponent<Outline>();
                outline.effectColor = new Color32(168, 126, 62, 255);
                outline.effectDistance = new Vector2(2f, -2f);

                GameObject badgeGo = new GameObject("KeyBadge");
                badgeGo.transform.SetParent(artGo.transform, false);
                RectTransform bRt = badgeGo.AddComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 1f);
                bRt.anchorMax = new Vector2(0f, 1f);
                bRt.pivot = new Vector2(0f, 1f);
                bRt.anchoredPosition = new Vector2(-2f, 2f);
                bRt.sizeDelta = new Vector2(24f, 22f);
                badgeGo.AddComponent<Image>().color = new Color32(244, 232, 206, 255);

                TextMeshProUGUI keyTmp = CreateTmp(badgeGo.transform, fallbackKey, 13f, new Color32(52, 32, 16, 255));
                TextMeshProUGUI lblTmp = CreateTmp(artGo.transform, fallbackLabel, 12f, new Color32(252, 240, 212, 255));
                lblTmp.rectTransform.offsetMax = new Vector2(0f, -14f);
            }

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = artImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 248, 226, 255);
            cb.pressedColor = new Color32(215, 204, 184, 255);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            return rt;
        }

        private void ApplyButtonSizes(float heightPx)
        {
            float clampedH = Mathf.Clamp(heightPx, 62f, 94f);
            float btnW = Mathf.Round(clampedH * ButtonAspectRatio);

            if (_mapBtnRt != null)
            {
                _mapBtnRt.anchoredPosition = Vector2.zero;
                _mapBtnRt.sizeDelta = new Vector2(btnW, clampedH);
            }

            if (_villageBtnRt != null)
            {
                _villageBtnRt.anchoredPosition = new Vector2(btnW + ButtonGapPx, 0f);
                _villageBtnRt.sizeDelta = new Vector2(btnW, clampedH);
            }

            if (_rootRt != null)
            {
                _rootRt.sizeDelta = new Vector2(btnW * 2f + ButtonGapPx, clampedH);
            }
        }

        private void TryAlignNextToBuildButton()
        {
            if (_canvasRect == null || _rootRt == null) return;

            if (_cachedControlsHud == null)
            {
                _cachedControlsHud = FindAnyObjectByType<ControlsHintHUD>(FindObjectsInactive.Include);
            }

            RectTransform buildRt = _cachedControlsHud != null ? _cachedControlsHud.BuildPlankRect : null;
            if (buildRt == null || !buildRt.gameObject.activeInHierarchy) return;

            buildRt.GetWorldCorners(_worldCorners);
            // Check that layout has been computed (non-zero rect)
            float screenWidth = _worldCorners[2].x - _worldCorners[0].x;
            float screenHeight = _worldCorners[2].y - _worldCorners[0].y;
            if (screenWidth < 10f || screenHeight < 10f) return;

            Canvas buildCanvas = buildRt.GetComponentInParent<Canvas>();
            Camera buildCam = (buildCanvas != null && buildCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? buildCanvas.worldCamera
                : null;

            Vector2 screenBL = RectTransformUtility.WorldToScreenPoint(buildCam, _worldCorners[0]);
            Vector2 screenTR = RectTransformUtility.WorldToScreenPoint(buildCam, _worldCorners[2]);

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenBL, null, out Vector2 localBL)) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenTR, null, out Vector2 localTR)) return;

            // Convert from canvas-center local coords to bottom-left anchored coords
            Vector2 halfCanvas = _canvasRect.rect.size * 0.5f;
            float buildRightX  = localTR.x + halfCanvas.x;
            float buildBottomY = localBL.y + halfCanvas.y;
            float buildHeight  = localTR.y - localBL.y;

            ApplyButtonSizes(buildHeight);
            _rootRt.anchoredPosition = new Vector2(buildRightX + GapFromBuildButtonPx, buildBottomY);

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _hasAlignedToBuildButton = true;
        }

        private static Sprite LoadResourceSprite(string resourcePath)
        {
            Sprite s = Resources.Load<Sprite>(resourcePath);
            if (s != null) return s;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;

            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        private static TextMeshProUGUI CreateTmp(Transform parent, string text, float size, Color32 color)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
