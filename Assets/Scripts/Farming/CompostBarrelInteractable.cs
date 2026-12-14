using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.Farming
{
    /// <summary>
    /// Interactive Compost Barrel ("Gübre Varili"):
    /// - Shows a sleek world-space capacity bar above the barrel whenever the player approaches.
    /// - Accepts organic waste items (extensible list for future waste items) to fill capacity from 0% to 100%.
    /// - At 100% capacity, pressing [E] yields Fertilizer ("Gübre") into the player's inventory and resets to 0%.
    /// </summary>
    public class CompostBarrelInteractable : MonoBehaviour, IInteractable
    {
        public const string FertilizerItemId = "fertilizer";

        [Header("Compost Capacity")]
        [Min(1f)]
        [SerializeField] private float _maxCapacity = 100f;

        [Min(0f)]
        [SerializeField] private float _currentFill = 0f;

        [Min(1f)]
        [SerializeField] private float _fillPerWasteItem = 25f;

        [Min(1)]
        [SerializeField] private int _fertilizerYield = 1;

        [Header("Proximity Capacity Bar")]
        [SerializeField] private float _barShowDistance = 4.2f;
        [SerializeField] private float _barHeightOffset = 1.48f;

        [Header("Accepted Waste Item IDs (Extensible)")]
        [SerializeField] private string[] _acceptedWasteItemIds =
        {
            "compost_waste",
            "organic_waste",
            "waste",
            "rotten_crop",
            "spoiled_crop",
            "animal_manure",
            "manure",
            "straw_waste",
            "weed",
            "wheat",
            "barley",
            "corn",
            "tomato",
            "sugarcane",
            "apple",
            "cherry"
        };

        private static ItemDefinition s_fallbackFertilizerDef;

        private GameObject _barCanvasRoot;
        private TextMeshProUGUI _barTitleText;
        private TextMeshProUGUI _barPercentText;
        private Image _barFillImage;
        private PlayerController _cachedPlayer;

        public float CurrentFill => _currentFill;
        public float FillNormalized => _maxCapacity > 0.01f ? Mathf.Clamp01(_currentFill / _maxCapacity) : 0f;
        public int FillPercent => Mathf.RoundToInt(FillNormalized * 100f);
        public bool IsReadyToCollect => _currentFill >= _maxCapacity - 0.01f;

        public void SetCurrentFill(float fill)
        {
            _currentFill = Mathf.Clamp(fill, 0f, _maxCapacity);
            RefreshWorldBar();
        }

        public string InteractionPrompt
        {
            get
            {
                if (IsReadyToCollect)
                {
                    return "Gübre Varili — Gübre Al (%100 Hazır)";
                }

                return $"Gübre Varili — Kapasite: %{FillPercent}";
            }
        }

        public void AddWaste(float fillAmount)
        {
            if (fillAmount <= 0f) return;
            _currentFill = Mathf.Clamp(_currentFill + fillAmount, 0f, _maxCapacity);
            RefreshWorldBar();
        }

        public void SetFillPercent(float percent0To100)
        {
            _currentFill = Mathf.Clamp01(percent0To100 / 100f) * _maxCapacity;
            RefreshWorldBar();
        }

        private void Start()
        {
            EnsureWorldCapacityBar();
            RefreshWorldBar();
            if (_barCanvasRoot != null)
            {
                _barCanvasRoot.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;

            if (_cachedPlayer == null)
            {
                _cachedPlayer = FindAnyObjectByType<PlayerController>();
            }

            if (_barCanvasRoot == null)
            {
                EnsureWorldCapacityBar();
            }

            if (_barCanvasRoot == null) return;

            bool nearPlayer = false;
            if (_cachedPlayer != null)
            {
                float dist = Vector3.Distance(_cachedPlayer.transform.position, transform.position);
                nearPlayer = dist <= _barShowDistance;
            }

            if (_barCanvasRoot.activeSelf != nearPlayer)
            {
                _barCanvasRoot.SetActive(nearPlayer);
                if (nearPlayer) RefreshWorldBar();
            }

            if (nearPlayer)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 toCam = _barCanvasRoot.transform.position - cam.transform.position;
                    if (toCam.sqrMagnitude > 0.001f)
                    {
                        _barCanvasRoot.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                    }
                }
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            return true;
        }

        public void Interact(GameObject interactor)
        {
            InventoryController inventory = FindAnyObjectByType<InventoryController>();

            if (IsReadyToCollect)
            {
                if (inventory == null)
                {
                    ToastNotificationUI.Show("Envanter bulunamadı!", ToastType.Warning);
                    return;
                }

                ItemDefinition fertDef = ResolveOrCreateFertilizerDefinition();
                int unadded = inventory.TryAddItem(fertDef, _fertilizerYield);
                int added = _fertilizerYield - unadded;
                if (added <= 0)
                {
                    ToastNotificationUI.Show("Çanta dolu! Gübreyi almak için yer açmalısın.", ToastType.Warning);
                    return;
                }

                _currentFill = 0f;
                RefreshWorldBar();
                FarmProgressionManager.EnsureInstance()?.AddXP(5 * added);
                ToastNotificationUI.Show($"Gübre Varilinden +{added} {fertDef.DisplayName} elde edildi!", ToastType.Success, fertDef.Icon);
                return;
            }

            // Try to deposit any accepted organic waste items from the player's backpack
            if (inventory != null && _acceptedWasteItemIds != null && _acceptedWasteItemIds.Length > 0)
            {
                int depositedCount = 0;
                for (int i = 0; i < _acceptedWasteItemIds.Length && !IsReadyToCollect; i++)
                {
                    string wasteId = _acceptedWasteItemIds[i];
                    if (string.IsNullOrEmpty(wasteId)) continue;

                    int have = inventory.CountItem(wasteId);
                    if (have <= 0) continue;

                    float neededFill = Mathf.Max(0f, _maxCapacity - _currentFill);
                    int unitsNeeded = Mathf.CeilToInt(neededFill / Mathf.Max(1f, _fillPerWasteItem));
                    int toUse = Mathf.Min(have, Mathf.Max(1, unitsNeeded));

                    if (toUse > 0 && inventory.RemoveItem(wasteId, toUse))
                    {
                        _currentFill = Mathf.Clamp(_currentFill + toUse * _fillPerWasteItem, 0f, _maxCapacity);
                        depositedCount += toUse;
                    }
                }

                if (depositedCount > 0)
                {
                    RefreshWorldBar();
                    if (IsReadyToCollect)
                    {
                        ToastNotificationUI.Show("Gübre Varili %100 doldu! [E] ile Gübre elde edebilirsin.", ToastType.Success);
                    }
                    else
                    {
                        ToastNotificationUI.Show($"Varile +{depositedCount} atık eklendi. Kapasite: %{FillPercent}", ToastType.Info);
                    }
                    return;
                }
            }

            RefreshWorldBar();
            ToastNotificationUI.Show($"Gübre Varili: %{FillPercent} — Çantandaki fazla mahsulleri (Buğday, Arpa, Mısır vb.) atarak %100'de Gübre üret!", ToastType.Info);
        }

        private void RefreshWorldBar()
        {
            if (_barFillImage != null)
            {
                float norm = FillNormalized;
                _barFillImage.rectTransform.anchorMax = new Vector2(norm, 1f);
                _barFillImage.color = IsReadyToCollect
                    ? new Color32(106, 206, 84, 255)
                    : new Color32(228, 152, 48, 255);
            }

            if (_barTitleText != null)
            {
                _barTitleText.text = IsReadyToCollect ? "GÜBRE HAZIR! [E]" : "GÜBRE VARİLİ";
                _barTitleText.color = IsReadyToCollect
                    ? new Color32(174, 248, 146, 255)
                    : new Color32(248, 228, 190, 255);
            }

            if (_barPercentText != null)
            {
                _barPercentText.text = $"%{FillPercent}";
            }
        }

        private void EnsureWorldCapacityBar()
        {
            if (_barCanvasRoot != null) return;

            TMP_FontAsset font = FindAnyFont();

            _barCanvasRoot = new GameObject("CompostCapacityBarCanvas", typeof(RectTransform), typeof(Canvas));
            _barCanvasRoot.transform.SetParent(transform, false);
            _barCanvasRoot.transform.localPosition = new Vector3(0f, _barHeightOffset, 0f);
            _barCanvasRoot.transform.localScale = Vector3.one * 0.0055f;

            Canvas canvas = _barCanvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 25;

            RectTransform cRt = _barCanvasRoot.GetComponent<RectTransform>();
            cRt.sizeDelta = new Vector2(220f, 66f);

            // Rustic dark wood frame panel
            GameObject bg = new GameObject("PanelBg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(_barCanvasRoot.transform, false);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color32(42, 24, 13, 230);

            // Title text
            _barTitleText = CreateBarText("Title", bg.transform, "GÜBRE VARİLİ", 18f, font, new Color32(248, 228, 190, 255));
            _barTitleText.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            _barTitleText.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            _barTitleText.rectTransform.offsetMin = new Vector2(8f, 0f);
            _barTitleText.rectTransform.offsetMax = new Vector2(-8f, 0f);

            // Progress bar trough
            GameObject barBg = new GameObject("BarTrough", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(bg.transform, false);
            RectTransform barBgRt = barBg.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0f, 0.12f);
            barBgRt.anchorMax = new Vector2(1f, 0.48f);
            barBgRt.offsetMin = new Vector2(12f, 0f);
            barBgRt.offsetMax = new Vector2(-12f, 0f);
            barBg.GetComponent<Image>().color = new Color32(24, 14, 7, 255);

            GameObject barFill = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform barFillRt = barFill.GetComponent<RectTransform>();
            barFillRt.anchorMin = Vector2.zero;
            barFillRt.anchorMax = new Vector2(0f, 1f);
            barFillRt.offsetMin = new Vector2(2f, 2f);
            barFillRt.offsetMax = new Vector2(-2f, -2f);
            _barFillImage = barFill.GetComponent<Image>();
            _barFillImage.color = new Color32(228, 152, 48, 255);

            _barPercentText = CreateBarText("Percent", barBg.transform, "%0", 16f, font, Color.white);
            _barPercentText.rectTransform.anchorMin = Vector2.zero;
            _barPercentText.rectTransform.anchorMax = Vector2.one;
            _barPercentText.rectTransform.offsetMin = Vector2.zero;
            _barPercentText.rectTransform.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI CreateBarText(string name, Transform parent, string text, float size, TMP_FontAsset font, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TMP_FontAsset FindAnyFont()
        {
            TextMeshProUGUI anyTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return anyTmp != null ? anyTmp.font : null;
        }

        private static ItemDefinition ResolveOrCreateFertilizerDefinition()
        {
            ItemDatabase db = Resources.Load<ItemDatabase>("ItemDatabase");
            if (db == null)
            {
                HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
                if (hb != null) db = hb.ItemDatabase;
            }

            if (db != null)
            {
                ItemDefinition existing = db.GetItem(FertilizerItemId);
                if (existing != null) return existing;
            }

            if (s_fallbackFertilizerDef == null)
            {
                s_fallbackFertilizerDef = ScriptableObject.CreateInstance<ItemDefinition>();
                s_fallbackFertilizerDef.name = "Item_fertilizer";
                s_fallbackFertilizerDef.Initialize(
                    id: FertilizerItemId,
                    displayName: "Gübre",
                    maxStack: 99,
                    icon: null,
                    heldPrefab: null,
                    sellPrice: 25,
                    category: ItemCategory.Resource,
                    description: "Gübre varilinde organik atıklardan üretilmiş doğal tarla gübresi.");
            }

            return s_fallbackFertilizerDef;
        }
    }
}
