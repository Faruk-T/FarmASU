using FarmASU.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Phase 3 HUD Polish:
    /// Adds two cozy carved-wood shortcut tiles ([M] Harita & [N] Köy) right next to the bottom-left
    /// [Tab], [C], [B] icons on the main HUD canvas so players can easily discover and click
    /// the Valley Map and Village Relations & Festival Book.
    /// Highlights [N] with a warm golden trim whenever a Village Festival is active!
    /// </summary>
    public class MapAndVillageShortcutButtons : MonoBehaviour
    {
        public static MapAndVillageShortcutButtons Instance { get; private set; }

        private Outline _villageBtnOutline;
        private float _pulseTime;

        public static MapAndVillageShortcutButtons EnsureCreated()
        {
            if (Instance != null) return Instance;

            MapAndVillageShortcutButtons existing = FindAnyObjectByType<MapAndVillageShortcutButtons>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = null;
            if (ClockAndGoldHUD.Instance != null)
            {
                hostCanvas = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
            }
            if (hostCanvas == null)
            {
                hostCanvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude);
            }
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("MapAndVillageShortcuts", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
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
            BuildShortcutButtons();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_villageBtnOutline == null) return;
            bool festActive = VillageEventManager.Instance != null &&
                              VillageEventManager.Instance.ActiveFestival != VillageFestivalKind.None;

            if (festActive)
            {
                _pulseTime += Time.unscaledDeltaTime * 3.4f;
                float g = 0.65f + Mathf.Sin(_pulseTime) * 0.35f;
                _villageBtnOutline.effectColor = new Color(1.0f, 0.84f * g + 0.16f, 0.25f, 1f);
            }
            else
            {
                _villageBtnOutline.effectColor = new Color32(216, 174, 82, 230);
            }
        }

        private void BuildShortcutButtons()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0f, 0f);
            rootRt.anchorMax = new Vector2(0f, 0f);
            rootRt.pivot = new Vector2(0f, 0f);
            // Sits neatly right beside the bottom-left [Tab], [C], [B] shortcut bar
            rootRt.anchoredPosition = new Vector2(216f, 18f);
            rootRt.sizeDelta = new Vector2(142f, 64f);

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font == null)
            {
                TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                if (existing != null) font = existing.font;
            }

            CreateTile(rootRt, "MapShortcutTile", 0f, "M", "HARİTA", new Color32(84, 118, 62, 255), font, out _, () =>
            {
                ValleyMapUI map = ValleyMapUI.EnsureCreated();
                if (map == null) return;
                if (UIManager.Instance != null) UIManager.Instance.ToggleModal(map);
                else if (map.IsOpen) map.Close();
                else map.Open();
            });

            CreateTile(rootRt, "VillageShortcutTile", 74f, "N", "KÖY", new Color32(146, 76, 46, 255), font, out _villageBtnOutline, () =>
            {
                VillageRelationsUI rel = VillageRelationsUI.EnsureCreated();
                if (rel == null) return;
                if (UIManager.Instance != null) UIManager.Instance.ToggleModal(rel);
                else if (rel.IsOpen) rel.Close();
                else rel.Open();
            });
        }

        private static void CreateTile(
            Transform parent,
            string name,
            float xOffset,
            string keyCap,
            string label,
            Color32 innerTint,
            TMP_FontAsset font,
            out Outline frameOutline,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(xOffset, 0f);
            rt.sizeDelta = new Vector2(64f, 64f);

            Image outerImg = go.GetComponent<Image>();
            outerImg.color = new Color32(74, 46, 22, 245);
            frameOutline = go.AddComponent<Outline>();
            frameOutline.effectColor = new Color32(216, 174, 82, 230);
            frameOutline.effectDistance = new Vector2(2f, -2f);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = outerImg;
            btn.onClick.AddListener(onClick);

            // Inner tinted panel
            GameObject inner = new GameObject("Inner", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(go.transform, false);
            RectTransform irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(5f, 5f);
            irt.offsetMax = new Vector2(-5f, -5f);
            Image innerImg = inner.GetComponent<Image>();
            innerImg.color = innerTint;
            innerImg.raycastTarget = false;

            // Top-left cream keycap badge (matching [Tab] / [C] / [B])
            GameObject keyBadge = new GameObject("KeyBadge", typeof(RectTransform), typeof(Image));
            keyBadge.transform.SetParent(go.transform, false);
            RectTransform krt = keyBadge.GetComponent<RectTransform>();
            krt.anchorMin = new Vector2(0f, 1f);
            krt.anchorMax = new Vector2(0f, 1f);
            krt.pivot = new Vector2(0f, 1f);
            krt.anchoredPosition = new Vector2(-3f, 3f);
            krt.sizeDelta = new Vector2(22f, 20f);
            Image kbImg = keyBadge.GetComponent<Image>();
            kbImg.color = new Color32(246, 236, 208, 255);
            kbImg.raycastTarget = false;

            TextMeshProUGUI keyTxt = CreateTMP("KeyTxt", keyBadge.transform, keyCap, 13f, FontStyles.Bold, new Color32(48, 24, 10, 255), font);
            Stretch(keyTxt.rectTransform);

            // Center label
            TextMeshProUGUI lblTxt = CreateTMP("LblTxt", inner.transform, label, 13f, FontStyles.Bold, new Color32(255, 246, 224, 255), font);
            Stretch(lblTxt.rectTransform);
            lblTxt.rectTransform.offsetMax = new Vector2(0f, -8f);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color32 color, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
