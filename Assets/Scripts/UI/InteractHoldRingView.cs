using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Procedural gold hold ring + dark keycap for [E] interact affordance.
    /// </summary>
    [DisallowMultipleComponent]
    public class InteractHoldRingView : MonoBehaviour
    {
        private static readonly Color32 KeyWood = new Color32(42, 30, 23, 255);
        private static readonly Color32 KeyLabel = new Color32(245, 235, 210, 255);
        private static readonly Color32 TrackColor = new Color32(255, 255, 255, 51);
        private static readonly Color32 FillColor = new Color32(255, 204, 51, 255);

        private const float RingSize = 44f;
        private const float KeySize = 36f;

        [SerializeField] private Image _trackRing;
        [SerializeField] private Image _fillRing;
        [SerializeField] private RectTransform _keyPulseRoot;
        [SerializeField] private TextMeshProUGUI _keyLabel;

        private float _targetProgress;
        private float _displayProgress;

        public static InteractHoldRingView InstallOnKeycap(Transform keycapHost, TextMeshProUGUI existingLabel)
        {
            if (keycapHost == null) return null;

            CleanupLegacyChildren(keycapHost);

            InteractHoldRingView view = keycapHost.GetComponent<InteractHoldRingView>();
            if (view == null)
            {
                view = keycapHost.gameObject.AddComponent<InteractHoldRingView>();
            }

            view.BuildHierarchy(keycapHost, existingLabel);
            return view;
        }

        public static InteractHoldRingView InstallOnPlank(Transform plankRoot, TextMeshProUGUI label)
        {
            if (plankRoot == null) return null;

            Transform host = plankRoot.Find("InteractKeyVisual");
            if (host == null)
            {
                GameObject go = new GameObject("InteractKeyVisual", typeof(RectTransform), typeof(InteractHoldRingView));
                host = go.transform;
                host.SetParent(plankRoot, false);

                RectTransform hostRt = (RectTransform)host;
                hostRt.anchorMin = new Vector2(0f, 0.5f);
                hostRt.anchorMax = new Vector2(0f, 0.5f);
                hostRt.pivot = new Vector2(0f, 0.5f);
                hostRt.anchoredPosition = new Vector2(8f, 0f);
                hostRt.sizeDelta = new Vector2(RingSize, RingSize);

                if (label != null)
                {
                    label.transform.SetParent(host, false);
                    StretchLabel(label.rectTransform);
                }
            }

            CleanupLegacyChildren(host);
            InteractHoldRingView view = host.GetComponent<InteractHoldRingView>();
            view.BuildHierarchy(host, label);
            return view;
        }

        private static void CleanupLegacyChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name == "InteractHoldRing" || child.name == "Fill")
                {
                    Destroy(child.gameObject);
                }
            }
        }

        private void BuildHierarchy(Transform host, TextMeshProUGUI existingLabel)
        {
            Image hostImage = host.GetComponent<Image>();
            if (hostImage != null)
            {
                hostImage.sprite = null;
                hostImage.color = new Color(0f, 0f, 0f, 0f);
            }

            RectTransform hostRt = (RectTransform)host;
            if (hostRt.sizeDelta.x < RingSize - 1f || hostRt.sizeDelta.y < RingSize - 1f)
            {
                hostRt.sizeDelta = new Vector2(Mathf.Max(hostRt.sizeDelta.x, RingSize), Mathf.Max(hostRt.sizeDelta.y, RingSize));
            }

            _trackRing = EnsureRingImage(host, "TrackRing", TrackColor, filled: false);
            _fillRing = EnsureRingImage(host, "FillRing", FillColor, filled: true);
            _fillRing.fillAmount = 0f;

            _keyPulseRoot = EnsureKeyPulseRoot(host);
            Image keyBg = EnsureKeyBackground(_keyPulseRoot);
            keyBg.color = KeyWood;

            _keyLabel = existingLabel;
            if (_keyLabel == null)
            {
                _keyLabel = CreateKeyLabel(_keyPulseRoot);
            }
            else
            {
                _keyLabel.transform.SetParent(_keyPulseRoot, false);
                StretchLabel(_keyLabel.rectTransform);
                StyleKeyLabel(_keyLabel);
            }

            SetProgress01(0f);
        }

        private static RectTransform EnsureKeyPulseRoot(Transform host)
        {
            Transform existing = host.Find("KeyPulseRoot");
            if (existing != null)
            {
                return (RectTransform)existing;
            }

            GameObject pulse = new GameObject("KeyPulseRoot", typeof(RectTransform));
            RectTransform rt = pulse.GetComponent<RectTransform>();
            rt.SetParent(host, false);
            CenterRect(rt, KeySize, KeySize);
            return rt;
        }

        private static Image EnsureKeyBackground(RectTransform parent)
        {
            Transform t = parent.Find("KeyBackground");
            if (t != null && t.TryGetComponent(out Image existing))
            {
                existing.sprite = ProceduralRingSprite.SharedCircle;
                existing.type = Image.Type.Simple;
                return existing;
            }

            GameObject go = new GameObject("KeyBackground", typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            StretchLabel(rt);

            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralRingSprite.SharedCircle;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        private static Image EnsureRingImage(Transform host, string name, Color32 color, bool filled)
        {
            Transform existing = host.Find(name);
            if (existing != null)
            {
                Destroy(existing.gameObject);
            }

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(host, false);
            CenterRect(rt, RingSize, RingSize);

            Image img = go.GetComponent<Image>();
            img.sprite = ProceduralRingSprite.SharedRing;
            img.type = filled ? Image.Type.Filled : Image.Type.Simple;
            if (filled)
            {
                img.fillMethod = Image.FillMethod.Radial360;
                img.fillOrigin = (int)Image.Origin360.Top;
                img.fillClockwise = true;
                img.fillAmount = 0f;
            }

            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        private static TextMeshProUGUI CreateKeyLabel(RectTransform parent)
        {
            GameObject go = new GameObject("KeyLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.rectTransform.SetParent(parent, false);
            StretchLabel(tmp.rectTransform);
            tmp.text = "E";
            StyleKeyLabel(tmp);
            return tmp;
        }

        private static void StyleKeyLabel(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;
            tmp.color = KeyLabel;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.raycastTarget = false;
        }

        private static void CenterRect(RectTransform rt, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void StretchLabel(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        private void Update()
        {
            float speed = _targetProgress > _displayProgress ? 10f : 18f;
            _displayProgress = Mathf.MoveTowards(_displayProgress, _targetProgress, Time.unscaledDeltaTime * speed);

            if (_fillRing != null)
            {
                _fillRing.fillAmount = _displayProgress;
                _fillRing.enabled = _displayProgress > 0.001f;
            }

            if (_trackRing != null)
            {
                _trackRing.enabled = true;
            }

            if (_keyPulseRoot != null)
            {
                float scale = _targetProgress > 0.01f
                    ? Mathf.Lerp(1f, 0.92f, _displayProgress)
                    : 1f;
                _keyPulseRoot.localScale = Vector3.one * scale;
            }
        }

        public void SetProgress01(float progress)
        {
            _targetProgress = Mathf.Clamp01(progress);
            if (_targetProgress <= 0.001f)
            {
                _displayProgress = 0f;
                if (_fillRing != null)
                {
                    _fillRing.fillAmount = 0f;
                    _fillRing.enabled = false;
                }

                if (_keyPulseRoot != null)
                {
                    _keyPulseRoot.localScale = Vector3.one;
                }
            }
        }
    }
}