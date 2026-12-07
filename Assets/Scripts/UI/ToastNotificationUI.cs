using System.Collections;
using System.Collections.Generic;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    public enum ToastType
    {
        Info,
        Success,
        Warning,
        Gold,
        Water
    }

    /// <summary>
    /// Top-left stacked parchment banner notification system with vertical wooden clasp and brass rivets.
    /// Automatically listens to InventoryController item additions and full-inventory rejections,
    /// displaying up to 3 stacked banners simultaneously ("+2 Buğday", "Envanter Dolu!").
    /// </summary>
    public class ToastNotificationUI : MonoBehaviour
    {
        public static ToastNotificationUI Instance { get; private set; }

        [System.Serializable]
        public class BannerSlotRefs
        {
            public GameObject Root;
            public CanvasGroup CanvasGroup;
            public RectTransform RectTransform;
            public Image IconImage;
            public TextMeshProUGUI MessageText;
            public Button DismissButton;
            [HideInInspector] public bool InUse;
            [HideInInspector] public bool DismissRequested;
        }

        private struct ToastRequest
        {
            public string Message;
            public ToastType Type;
            public Sprite CustomIcon;
            public float Duration;
        }

        [Header("Banner Pool (Stacked Top-to-Bottom)")]
        [SerializeField] private BannerSlotRefs[] _bannerSlots;

        [Header("Default Icons")]
        [SerializeField] private Sprite _defaultSuccessIcon;
        [SerializeField] private Sprite _warningExclamationIcon;
        [SerializeField] private Sprite _goldCoinIcon;
        [SerializeField] private Sprite _waterDropIcon;

        [Header("Inventory Auto-Hook")]
        [SerializeField] private InventoryController _inventory;
        [SerializeField] private bool _listenToInventoryEvents = true;

        [Header("Animation")]
        [SerializeField] private float _defaultDuration = 2.6f;
        [SerializeField] private float _slideDistance = 48f;
        [SerializeField] private float _transitionDuration = 0.22f;

        private readonly Queue<ToastRequest> _pendingQueue = new Queue<ToastRequest>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            InitializeBannerSlots();
            PlaceBelowXPBar();
        }

        private void PlaceBelowXPBar()
        {
            RectTransform rt = transform as RectTransform;
            if (rt == null) return;

            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(440f, 260f);

            float targetX = 20f;
            float targetY = -210f;

            ClockAndGoldHUD hud = ClockAndGoldHUD.Instance != null
                ? ClockAndGoldHUD.Instance
                : FindAnyObjectByType<ClockAndGoldHUD>(FindObjectsInactive.Include);

            if (hud != null)
            {
                RectTransform hudRt = hud.transform as RectTransform;
                if (hudRt != null && hudRt.parent == rt.parent &&
                    hudRt.rect.height > 20f && hudRt.anchorMax.y >= 0.99f && hudRt.anchorMin.x <= 0.01f)
                {
                    float hudLeftX = hudRt.anchoredPosition.x - hudRt.rect.width * hudRt.pivot.x;
                    float hudBottomY = hudRt.anchoredPosition.y - hudRt.rect.height * hudRt.pivot.y;
                    // FarmLevelXPBar sits 16px below ClockAndGoldHUD with height 30px -> leave 12px cozy gap below XP bar
                    targetX = Mathf.Max(14f, hudLeftX);
                    targetY = hudBottomY - 58f;
                }
            }

            rt.anchoredPosition = new Vector2(targetX, targetY);

            VerticalLayoutGroup vlg = GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.childAlignment = TextAnchor.UpperLeft;
                vlg.spacing = 8f;
                vlg.reverseArrangement = false;
            }
        }

        private void Start()
        {
            PlaceBelowXPBar();

            if (_listenToInventoryEvents)
            {
                if (_inventory == null)
                {
                    _inventory = FindAnyObjectByType<InventoryController>();
                }

                if (_inventory != null)
                {
                    _inventory.OnItemAddAttempted += HandleItemAddAttempted;
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_inventory != null)
            {
                _inventory.OnItemAddAttempted -= HandleItemAddAttempted;
            }
        }

        private void InitializeBannerSlots()
        {
            if (_bannerSlots == null) return;

            for (int i = 0; i < _bannerSlots.Length; i++)
            {
                int captured = i;
                BannerSlotRefs slot = _bannerSlots[i];
                if (slot == null || slot.Root == null) continue;

                slot.InUse = false;
                slot.DismissRequested = false;
                if (slot.CanvasGroup != null) slot.CanvasGroup.alpha = 0f;
                slot.Root.SetActive(false);

                if (slot.DismissButton != null)
                {
                    slot.DismissButton.onClick.RemoveAllListeners();
                    slot.DismissButton.onClick.AddListener(() =>
                    {
                        if (_bannerSlots[captured] != null)
                        {
                            _bannerSlots[captured].DismissRequested = true;
                        }
                    });
                }
            }
        }

        private void HandleItemAddAttempted(ItemDefinition item, int added, int unadded)
        {
            if (item != null && added > 0)
            {
                ShowToast($"+{added} {item.DisplayName}", ToastType.Success, item.Icon);
            }

            if (unadded > 0)
            {
                ShowToast("Envanter Dolu!", ToastType.Warning, _warningExclamationIcon);
            }
        }

        public static void Show(string message, ToastType type = ToastType.Info, Sprite customIcon = null, float duration = -1f)
        {
            if (Instance != null)
            {
                Instance.ShowToast(message, type, customIcon, duration);
            }
        }

        public void ShowToast(string message, ToastType type = ToastType.Info, Sprite customIcon = null, float duration = -1f)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            _pendingQueue.Enqueue(new ToastRequest
            {
                Message = message,
                Type = type,
                CustomIcon = customIcon,
                Duration = duration > 0f ? duration : _defaultDuration
            });

            TryDispatchPending();
        }

        private void TryDispatchPending()
        {
            if (_bannerSlots == null || _pendingQueue.Count == 0) return;

            for (int i = 0; i < _bannerSlots.Length && _pendingQueue.Count > 0; i++)
            {
                BannerSlotRefs slot = _bannerSlots[i];
                if (slot != null && slot.Root != null && !slot.InUse)
                {
                    ToastRequest req = _pendingQueue.Dequeue();
                    StartCoroutine(RunBannerRoutine(slot, req));
                }
            }
        }

        private IEnumerator RunBannerRoutine(BannerSlotRefs slot, ToastRequest req)
        {
            slot.InUse = true;
            slot.DismissRequested = false;
            slot.Root.SetActive(true);
            slot.Root.transform.SetAsLastSibling();

            ApplyBannerVisuals(slot, req);

            yield return AnimateBanner(slot, 0f, 1f, -_slideDistance, 0f);

            float timer = 0f;
            while (timer < req.Duration && !slot.DismissRequested)
            {
                timer += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return AnimateBanner(slot, 1f, 0f, 0f, -_slideDistance);

            slot.Root.SetActive(false);
            slot.InUse = false;
            TryDispatchPending();
        }

        private void ApplyBannerVisuals(BannerSlotRefs slot, ToastRequest req)
        {
            if (slot.MessageText != null)
            {
                slot.MessageText.enableAutoSizing = true;
                slot.MessageText.fontSizeMin = 13f;
                slot.MessageText.fontSizeMax = 21f;
                slot.MessageText.textWrappingMode = TextWrappingModes.Normal;
                slot.MessageText.overflowMode = TextOverflowModes.Truncate;
                slot.MessageText.text = req.Message;
                slot.MessageText.color = GetTextColor(req.Type);

                // Dynamically expand banner width & height for longer messages so text never spills outside parchment
                if (slot.Root != null)
                {
                    RectTransform holderRt = slot.Root.GetComponent<RectTransform>();
                    if (holderRt != null)
                    {
                        bool isLong = !string.IsNullOrEmpty(req.Message) && req.Message.Length > 28;
                        holderRt.sizeDelta = new Vector2(isLong ? 520f : 400f, isLong ? 76f : 68f);

                        Transform strip = slot.RectTransform != null ? slot.RectTransform.Find("ParchmentStrip") : null;
                        if (strip != null)
                        {
                            RectTransform stripRt = strip.GetComponent<RectTransform>();
                            if (stripRt != null)
                            {
                                stripRt.sizeDelta = new Vector2(-16f, isLong ? 68f : 58f);
                            }
                        }
                    }
                }
            }

            if (slot.IconImage != null)
            {
                Sprite icon = req.CustomIcon != null ? req.CustomIcon : GetDefaultIcon(req.Type);
                if (icon != null)
                {
                    slot.IconImage.gameObject.SetActive(true);
                    slot.IconImage.sprite = icon;
                    slot.IconImage.color = Color.white;
                }
                else
                {
                    slot.IconImage.gameObject.SetActive(false);
                }
            }
        }

        private IEnumerator AnimateBanner(BannerSlotRefs slot, float fromAlpha, float toAlpha, float fromOffsetX, float toOffsetX)
        {
            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, _transitionDuration);

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));

                if (slot.CanvasGroup != null)
                {
                    slot.CanvasGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, t);
                }

                if (slot.RectTransform != null)
                {
                    Vector2 pos = slot.RectTransform.anchoredPosition;
                    pos.x = Mathf.Lerp(fromOffsetX, toOffsetX, t);
                    slot.RectTransform.anchoredPosition = pos;
                }

                yield return null;
            }

            if (slot.CanvasGroup != null)
            {
                slot.CanvasGroup.alpha = toAlpha;
            }
        }

        private Sprite GetDefaultIcon(ToastType type)
        {
            switch (type)
            {
                case ToastType.Warning: return _warningExclamationIcon;
                case ToastType.Gold: return _goldCoinIcon;
                case ToastType.Water: return _waterDropIcon;
                default: return _defaultSuccessIcon;
            }
        }

        private static Color GetTextColor(ToastType type)
        {
            switch (type)
            {
                case ToastType.Warning: return UITheme.ToastCrimsonRed;
                case ToastType.Water: return UITheme.WaterBlue;
                case ToastType.Gold: return new Color32(145, 96, 18, 255);
                default: return UITheme.ToastForestGreen;
            }
        }
    }
}
