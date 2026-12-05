using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Production;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Production Machine modal (Feed Mill, Bakery, Dairy, etc.).
    /// Left: Recipes with ingredient counts pulled from Backpack + Silo + Barn.
    /// Right: Active real-time production queue (with live countdown) + Ready outputs + Slot Unlock.
    /// </summary>
    public class ProductionMachineUI : MonoBehaviour, IModalUI
    {
        public static ProductionMachineUI Instance { get; private set; }

        private ProductionMachine _activeMachine;
        private GameObject _windowRoot;
        private TextMeshProUGUI _titleText;
        private Transform _recipeListContainer;
        private Transform _queueListContainer;
        private TextMeshProUGUI _queueHeaderText;
        private TextMeshProUGUI _readySummaryText;
        private Button _collectButton;
        private Button _unlockSlotButton;
        private TextMeshProUGUI _unlockSlotText;
        private TMP_FontAsset _cachedFont;

        private InventoryController _inventory;
        private FarmStorageManager _storage;
        private float _uiRefreshTimer;

        public string WindowId => "ProductionMachine";
        public bool IsOpen => _windowRoot != null && _windowRoot.activeSelf;

        public static ProductionMachineUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            ProductionMachineUI existing = FindAnyObjectByType<ProductionMachineUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = FindBestHudCanvas();
            if (hostCanvas == null) return null;

            GameObject root = new GameObject("ProductionMachineUI", typeof(RectTransform));
            root.transform.SetParent(hostCanvas.transform, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            ProductionMachineUI ui = root.AddComponent<ProductionMachineUI>();
            ui.BuildRuntimeUI();
            return ui;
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
            UnbindActiveMachine();
        }

        private void Update()
        {
            if (!IsOpen || _activeMachine == null || !_activeMachine.IsWorking) return;

            _uiRefreshTimer += Time.unscaledDeltaTime;
            if (_uiRefreshTimer >= 0.5f)
            {
                _uiRefreshTimer = 0f;
                RefreshQueuePanel();
            }
        }

        public void OpenFor(ProductionMachine machine)
        {
            if (machine == null) return;
            if (_windowRoot == null) BuildRuntimeUI();

            UnbindActiveMachine();
            _activeMachine = machine;
            _activeMachine.OnMachineStateChanged += HandleMachineChanged;

            ResolveRefs();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(this);
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            if (_windowRoot != null) _windowRoot.SetActive(true);
            RefreshAll();
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
        }

        public void RequestClose()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }
        }

        private void UnbindActiveMachine()
        {
            if (_activeMachine != null)
            {
                _activeMachine.OnMachineStateChanged -= HandleMachineChanged;
                _activeMachine = null;
            }
        }

        private void HandleMachineChanged(ProductionMachine m)
        {
            if (IsOpen && m == _activeMachine) RefreshAll();
        }

        private void ResolveRefs()
        {
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryController>();
            if (_storage == null) _storage = FarmStorageManager.EnsureInstance();
        }

        private void RefreshAll()
        {
            if (_activeMachine == null) return;
            ResolveRefs();

            if (_titleText != null)
            {
                _titleText.text = $"{_activeMachine.DisplayName.ToUpperInvariant()}  •  Üretim Kuyruğu";
            }

            RebuildRecipes();
            RefreshQueuePanel();
        }

        private void RebuildRecipes()
        {
            if (_recipeListContainer == null || _activeMachine == null) return;

            for (int i = _recipeListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_recipeListContainer.GetChild(i).gameObject);
            }

            ProductionRecipeDefinition[] recipes = _activeMachine.Recipes;
            for (int i = 0; i < recipes.Length; i++)
            {
                ProductionRecipeDefinition recipe = recipes[i];
                if (recipe == null) continue;
                CreateRecipeCard(recipe);
            }
        }

        private void CreateRecipeCard(ProductionRecipeDefinition recipe)
        {
            GameObject card = new GameObject($"Recipe_{recipe.RecipeId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(_recipeListContainer, false);

            LayoutElement le = card.GetComponent<LayoutElement>();
            le.preferredHeight = 76f;
            le.minHeight = 76f;
            card.GetComponent<Image>().color = new Color32(236, 222, 194, 255);

            string durStr = FarmSoilPlot.FormatRemainingTime(recipe.DurationSeconds);
            TextMeshProUGUI title = CreateText("Title", card.transform, $"{recipe.DisplayName} (x{recipe.OutputQuantity})  •  {durStr}", 17f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
            RectTransform tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0.5f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.offsetMin = new Vector2(14f, 0f);
            tRt.offsetMax = new Vector2(-128f, -4f);

            List<string> ingParts = new List<string>();
            foreach (RecipeIngredient ing in recipe.Ingredients)
            {
                int have = _activeMachine.GetTotalAvailableIngredient(ing.ItemId, _inventory, _storage);
                string hex = (GameTestMode.UnlimitedResources || have >= ing.Quantity) ? "#2F7D32" : "#B73A2F";
                ingParts.Add($"<color={hex}>{ing.DisplayName}: {have}/{ing.Quantity}</color>");
            }

            TextMeshProUGUI sub = CreateText("Ingredients", card.transform, string.Join("   |   ", ingParts), 14f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
            sub.richText = true;
            sub.enableAutoSizing = true;
            sub.fontSizeMin = 11f;
            sub.fontSizeMax = 14f;
            RectTransform sRt = sub.rectTransform;
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0.5f);
            sRt.offsetMin = new Vector2(14f, 6f);
            sRt.offsetMax = new Vector2(-128f, 0f);

            bool canQueue = _activeMachine.CanEnqueue(recipe, _inventory, _storage, out _);
            Color btnCol = canQueue ? new Color32(68, 142, 72, 255) : new Color32(138, 128, 116, 215);
            Button btn = CreateButton("EnqueueBtn", card.transform, "Üret", btnCol, () =>
            {
                if (_activeMachine.TryEnqueueRecipe(recipe, _inventory, _storage, out string reason))
                {
                    ToastNotificationUI.Show($"{recipe.DisplayName} kuyruğa eklendi!", ToastType.Success);
                }
                else if (!string.IsNullOrEmpty(reason))
                {
                    ToastNotificationUI.Show(reason, ToastType.Warning);
                }
            });
            RectTransform bRt = btn.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(-12f, 0f);
            bRt.sizeDelta = new Vector2(104f, 44f);
        }

        private void RefreshQueuePanel()
        {
            if (_activeMachine == null) return;

            if (_queueHeaderText != null)
            {
                _queueHeaderText.text = $"Aktif Kuyruk ({_activeMachine.Queue.Count} / {_activeMachine.UnlockedSlots})";
            }

            if (_queueListContainer != null)
            {
                for (int i = _queueListContainer.childCount - 1; i >= 0; i--)
                {
                    Destroy(_queueListContainer.GetChild(i).gameObject);
                }

                if (_activeMachine.Queue.Count == 0)
                {
                    TextMeshProUGUI idle = CreateText("Idle", _queueListContainer, "Kuyruk boş.\nSoldan bir tarif seçip üretime başla.", 15f, FontStyles.Italic, new Color32(105, 86, 66, 255), TextAlignmentOptions.Center);
                    LayoutElement le = idle.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = 70f;
                }
                else
                {
                    for (int i = 0; i < _activeMachine.Queue.Count; i++)
                    {
                        ProductionJob job = _activeMachine.Queue[i];
                        GameObject row = new GameObject($"Job_{i}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                        row.transform.SetParent(_queueListContainer, false);
                        LayoutElement le = row.GetComponent<LayoutElement>();
                        le.preferredHeight = 46f;
                        row.GetComponent<Image>().color = i == 0 ? new Color32(226, 238, 210, 255) : new Color32(236, 224, 200, 255);

                        string status = i == 0
                            ? $"{FarmSoilPlot.FormatRemainingTime(job.RemainingSeconds)} ({Mathf.RoundToInt(job.Progress01 * 100f)}%)"
                            : "Bekliyor";
                        TextMeshProUGUI txt = CreateText("Txt", row.transform, $"{i + 1}. {job.Recipe.DisplayName}  —  {status}", 15f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
                        RectTransform rt = txt.rectTransform;
                        rt.anchorMin = Vector2.zero;
                        rt.anchorMax = Vector2.one;
                        rt.offsetMin = new Vector2(12f, 2f);
                        rt.offsetMax = new Vector2(-12f, -2f);
                    }
                }
            }

            int readyUnits = 0;
            for (int i = 0; i < _activeMachine.ReadyOutputs.Count; i++)
            {
                readyUnits += _activeMachine.ReadyOutputs[i].Quantity;
            }

            if (_readySummaryText != null)
            {
                _readySummaryText.text = readyUnits > 0 ? $"Hazır Ürün: {readyUnits} adet" : "Hazır Ürün: Yok";
            }

            if (_collectButton != null)
            {
                _collectButton.interactable = readyUnits > 0;
            }

            if (_unlockSlotButton != null && _unlockSlotText != null)
            {
                bool canExpand = _activeMachine.CanUnlockAnotherSlot;
                _unlockSlotButton.gameObject.SetActive(canExpand);
                if (canExpand)
                {
                    _unlockSlotText.text = $"+1 Slot Aç ({_activeMachine.NextSlotGoldCost}g)";
                }
            }
        }

        private void BuildRuntimeUI()
        {
            TextMeshProUGUI anyTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (anyTmp != null) _cachedFont = anyTmp.font;

            _windowRoot = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            _windowRoot.transform.SetParent(transform, false);
            RectTransform bRt = _windowRoot.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            _windowRoot.GetComponent<Image>().color = new Color32(18, 13, 9, 175);

            GameObject panel = new GameObject("MachinePanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_windowRoot.transform, false);
            RectTransform pRt = panel.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(860f, 520f);
            panel.GetComponent<Image>().color = new Color32(84, 56, 36, 255);

            GameObject inner = new GameObject("Inner", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(panel.transform, false);
            RectTransform iRt = inner.GetComponent<RectTransform>();
            iRt.anchorMin = Vector2.zero;
            iRt.anchorMax = Vector2.one;
            iRt.offsetMin = new Vector2(10f, 10f);
            iRt.offsetMax = new Vector2(-10f, -10f);
            inner.GetComponent<Image>().color = new Color32(246, 236, 214, 255);

            // Header
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(inner.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 56f);
            header.GetComponent<Image>().color = new Color32(72, 47, 29, 255);

            _titleText = CreateText("Title", header.transform, "YEM DEĞİRMENİ", 23f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = _titleText.rectTransform;
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(20f, 0f);
            titleRt.offsetMax = new Vector2(-64f, 0f);

            Button closeBtn = CreateButton("CloseBtn", header.transform, "X", new Color32(168, 58, 48, 255), RequestClose);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-12f, 0f);
            cRt.sizeDelta = new Vector2(36f, 36f);

            // Left: Recipes
            GameObject leftCol = new GameObject("RecipesColumn", typeof(RectTransform), typeof(Image));
            leftCol.transform.SetParent(inner.transform, false);
            RectTransform lRt = leftCol.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.58f, 1f);
            lRt.offsetMin = new Vector2(14f, 14f);
            lRt.offsetMax = new Vector2(-6f, -68f);
            leftCol.GetComponent<Image>().color = new Color32(226, 212, 184, 210);

            GameObject recContent = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            recContent.transform.SetParent(leftCol.transform, false);
            RectTransform rcRt = recContent.GetComponent<RectTransform>();
            rcRt.anchorMin = Vector2.zero;
            rcRt.anchorMax = Vector2.one;
            rcRt.offsetMin = new Vector2(8f, 8f);
            rcRt.offsetMax = new Vector2(-8f, -8f);
            VerticalLayoutGroup rVlg = recContent.GetComponent<VerticalLayoutGroup>();
            rVlg.spacing = 8f;
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = true;
            rVlg.childForceExpandWidth = true;
            rVlg.childForceExpandHeight = false;
            _recipeListContainer = recContent.transform;

            // Right: Queue & Collect
            GameObject rightCol = new GameObject("QueueColumn", typeof(RectTransform), typeof(Image));
            rightCol.transform.SetParent(inner.transform, false);
            RectTransform rRt = rightCol.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.58f, 0f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.offsetMin = new Vector2(6f, 14f);
            rRt.offsetMax = new Vector2(-14f, -68f);
            rightCol.GetComponent<Image>().color = new Color32(226, 212, 184, 210);

            _queueHeaderText = CreateText("QueueHeader", rightCol.transform, "Aktif Kuyruk (0/3)", 17f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
            RectTransform qhRt = _queueHeaderText.rectTransform;
            qhRt.anchorMin = new Vector2(0f, 1f);
            qhRt.anchorMax = new Vector2(1f, 1f);
            qhRt.pivot = new Vector2(0.5f, 1f);
            qhRt.anchoredPosition = new Vector2(0f, -8f);
            qhRt.sizeDelta = new Vector2(-20f, 30f);

            GameObject qContent = new GameObject("QueueContent", typeof(RectTransform), typeof(VerticalLayoutGroup));
            qContent.transform.SetParent(rightCol.transform, false);
            RectTransform qcRt = qContent.GetComponent<RectTransform>();
            qcRt.anchorMin = new Vector2(0f, 0f);
            qcRt.anchorMax = new Vector2(1f, 1f);
            qcRt.offsetMin = new Vector2(8f, 118f);
            qcRt.offsetMax = new Vector2(-8f, -44f);
            VerticalLayoutGroup qVlg = qContent.GetComponent<VerticalLayoutGroup>();
            qVlg.spacing = 6f;
            qVlg.childControlWidth = true;
            qVlg.childControlHeight = true;
            qVlg.childForceExpandWidth = true;
            qVlg.childForceExpandHeight = false;
            _queueListContainer = qContent.transform;

            _readySummaryText = CreateText("ReadySummary", rightCol.transform, "Hazır Ürün: Yok", 15f, FontStyles.Bold, UITheme.ToastForestGreen, TextAlignmentOptions.Center);
            RectTransform rsRt = _readySummaryText.rectTransform;
            rsRt.anchorMin = new Vector2(0f, 0f);
            rsRt.anchorMax = new Vector2(1f, 0f);
            rsRt.pivot = new Vector2(0.5f, 0f);
            rsRt.anchoredPosition = new Vector2(0f, 86f);
            rsRt.sizeDelta = new Vector2(-16f, 26f);

            _collectButton = CreateButton("CollectBtn", rightCol.transform, "Hazır Ürünleri Topla", new Color32(62, 138, 68, 255), () =>
            {
                if (_activeMachine != null) _activeMachine.CollectAllReadyOutputs(_inventory);
            });
            RectTransform colRt = _collectButton.GetComponent<RectTransform>();
            colRt.anchorMin = new Vector2(0f, 0f);
            colRt.anchorMax = new Vector2(1f, 0f);
            colRt.pivot = new Vector2(0.5f, 0f);
            colRt.anchoredPosition = new Vector2(0f, 46f);
            colRt.sizeDelta = new Vector2(-18f, 36f);

            _unlockSlotButton = CreateButton("UnlockSlotBtn", rightCol.transform, "+1 Slot Aç", new Color32(168, 118, 42, 255), () =>
            {
                if (_activeMachine == null) return;
                if (_activeMachine.TryUnlockExtraSlot(ClockAndGoldHUD.Instance, out string reason))
                {
                    ToastNotificationUI.Show($"{_activeMachine.DisplayName} yeni üretim slotu açıldı!", ToastType.Success);
                }
                else if (!string.IsNullOrEmpty(reason))
                {
                    ToastNotificationUI.Show(reason, ToastType.Warning);
                }
            });
            _unlockSlotText = _unlockSlotButton.GetComponentInChildren<TextMeshProUGUI>();
            RectTransform usRt = _unlockSlotButton.GetComponent<RectTransform>();
            usRt.anchorMin = new Vector2(0f, 0f);
            usRt.anchorMax = new Vector2(1f, 0f);
            usRt.pivot = new Vector2(0.5f, 0f);
            usRt.anchoredPosition = new Vector2(0f, 8f);
            usRt.sizeDelta = new Vector2(-18f, 32f);

            _windowRoot.SetActive(false);
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (_cachedFont != null) tmp.font = _cachedFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Button CreateButton(string name, Transform parent, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = bgColor;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            TextMeshProUGUI txt = CreateText("Label", go.transform, label, 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 11f;
            txt.fontSizeMax = 15f;
            RectTransform rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 2f);
            rt.offsetMax = new Vector2(-6f, -2f);
            return btn;
        }

        private static Canvas FindBestHudCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay && canvases[i].isRootCanvas)
                {
                    return canvases[i];
                }
            }
            return canvases.Length > 0 ? canvases[0] : null;
        }
    }
}
