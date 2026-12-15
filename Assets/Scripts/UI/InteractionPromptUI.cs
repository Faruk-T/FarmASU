using System;
using FarmASU.Core;
using FarmASU.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Rustic wooden HUD interaction badge ("[E] Toprağı Sür") with 3D keycap and brass corner brackets.
    /// Responds to PlayerInteractionDetector targets as well as direct mouse click / [E] key in sandbox scenes.
    /// </summary>
    public class InteractionPromptUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public static InteractionPromptUI Instance { get; private set; }

        [Header("References")]
        [SerializeField] private PlayerInteractionDetector _detector;
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private TextMeshProUGUI _actionText;
        [SerializeField] private TextMeshProUGUI _keyBadgeText;
        [SerializeField] private Image _promptBackground;

        private InteractHoldRingView _keyHoldRing;
        private Transform _keyBadgeRoot;

        [Header("Animation")]
        [SerializeField] private float _fadeSpeed = 12.0f;

        private bool _isShowing;
        private string _overridePrompt;
        private Action _overrideAction;
        private float _pressPulseTimer;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
        }

        private void Start()
        {
            if (_detector == null)
            {
                _detector = FindAnyObjectByType<PlayerInteractionDetector>();
            }

            if (_detector != null)
            {
                _detector.OnTargetChanged += OnTargetChanged;
                _detector.OnHoldProgressChanged += OnHoldProgressChanged;
            }

            _keyBadgeRoot = _keyBadgeText != null ? _keyBadgeText.transform.parent : transform;
            if (_keyBadgeRoot != null)
            {
                _keyHoldRing = InteractHoldRingView.InstallOnKeycap(_keyBadgeRoot, _keyBadgeText);
            }

            if (_canvasGroup != null && string.IsNullOrEmpty(_overridePrompt))
            {
                _canvasGroup.alpha = 0f;
            }

            SettingsUI.OnSettingsApplied -= RefreshKeyBadgeLabel;
            SettingsUI.OnSettingsApplied += RefreshKeyBadgeLabel;
        }

        private void RefreshKeyBadgeLabel()
        {
            if (_keyBadgeText != null)
            {
                _keyBadgeText.text = SettingsUI.FormatKeyDisplayName(SettingsUI.InteractKey);
            }
        }

        private void OnDestroy()
        {
            SettingsUI.OnSettingsApplied -= RefreshKeyBadgeLabel;

            if (Instance == this)
            {
                Instance = null;
            }

            if (_detector != null)
            {
                _detector.OnTargetChanged -= OnTargetChanged;
                _detector.OnHoldProgressChanged -= OnHoldProgressChanged;
            }
        }

        private void OnHoldProgressChanged(float progress01)
        {
            if (_keyHoldRing != null)
            {
                _keyHoldRing.SetProgress01(progress01);
            }
        }

        private void Update()
        {
            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            bool buildOpen = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsOpen;
            bool shouldShow = !modalOpen && !buildOpen && (_isShowing || !string.IsNullOrEmpty(_overridePrompt));

            // Keep prompt text live-updated when the player switches Hotbar tools while standing near a target
            if (_isShowing && _detector != null)
            {
                IInteractable liveTarget = _detector.CurrentTarget;
                if (liveTarget != null && (!(liveTarget is UnityEngine.Object uo) || uo != null))
                {
                    string livePrompt = liveTarget.InteractionPrompt;
                    if (!string.IsNullOrEmpty(livePrompt))
                    {
                        ApplyPromptText(livePrompt);
                    }
                }
                else
                {
                    _isShowing = false;
                }
            }

            if (_canvasGroup != null)
            {
                float targetAlpha = shouldShow ? 1.0f : 0.0f;
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * _fadeSpeed);
                _canvasGroup.blocksRaycasts = shouldShow;
            }

            if (_pressPulseTimer > 0f)
            {
                _pressPulseTimer -= Time.unscaledDeltaTime * 6f;
                float s = 1f - 0.06f * Mathf.Sin(Mathf.Clamp01(1f - _pressPulseTimer) * Mathf.PI);
                transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                transform.localScale = Vector3.one;
            }

        }

        /// <summary>
        /// Sets an explicit contextual prompt and callback (used by interactive plot targets or sandbox scenes).
        /// Pass null/empty to clear.
        /// </summary>
        public void SetOverridePrompt(string promptText, Action onTrigger)
        {
            _overridePrompt = promptText;
            _overrideAction = onTrigger;

            if (!string.IsNullOrEmpty(promptText))
            {
                ApplyPromptText(promptText);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (_detector != null)
            {
                _detector.SetPointerInteractHeld(true);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_detector != null)
            {
                _detector.SetPointerInteractHeld(false);
            }

            _pressPulseTimer = 0.35f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_detector != null)
            {
                _detector.SetPointerInteractHeld(false);
            }
        }

        private void OnDisable()
        {
            if (_detector != null)
            {
                _detector.SetPointerInteractHeld(false);
            }
        }

        private void OnTargetChanged(IInteractable target)
        {
            if (target != null && target.CanInteract(gameObject))
            {
                string prompt = target.InteractionPrompt;
                if (!string.IsNullOrEmpty(prompt))
                {
                    ApplyPromptText(prompt);
                    _isShowing = true;
                    return;
                }
            }

            _isShowing = false;
            if (!string.IsNullOrEmpty(_overridePrompt))
            {
                ApplyPromptText(_overridePrompt);
            }
        }

        private void ApplyPromptText(string rawPrompt)
        {
            if (_actionText != null)
            {
                string cleaned = rawPrompt.Replace("[E]", "").Trim();
                _actionText.enableAutoSizing = true;
                _actionText.fontSizeMin = 15f;
                _actionText.fontSizeMax = 24f;
                _actionText.textWrappingMode = TextWrappingModes.NoWrap;
                _actionText.overflowMode = TextOverflowModes.Truncate;
                _actionText.text = cleaned;

                // Dynamically expand wooden plank width to fit longer prompts on a crisp single line
                RectTransform rootRt = transform as RectTransform;
                if (rootRt != null)
                {
                    float prefW = _actionText.GetPreferredValues(cleaned, 1000f, 54f).x;
                    float targetW = Mathf.Clamp(prefW + 104f, 268f, 540f);
                    if (Mathf.Abs(rootRt.sizeDelta.x - targetW) > 1f)
                    {
                        rootRt.sizeDelta = new Vector2(targetW, rootRt.sizeDelta.y);
                    }
                }
            }

            if (_keyBadgeText != null)
            {
                _keyBadgeText.text = SettingsUI.FormatKeyDisplayName(SettingsUI.InteractKey);
            }
        }
    }
}
