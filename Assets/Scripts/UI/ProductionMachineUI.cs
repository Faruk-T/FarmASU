using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Production;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Carved-Wood & Cream-Parchment Production Machine Modal
    /// (Yem Değirmeni, Şeker Değirmeni, Mandıra, Fırın):
    /// - Carved wooden outer frame & header bar with golden flourishes, wheat sprigs & glossy red [X] close button
    /// - Left column: Recessed cream-tan recipe deck with elevated recipe cards, bespoke product icons,
    ///   duration clock icons, mini ingredient icons with live green/red counts, and beveled green "Üret" buttons
    /// - Right column: "Aktif Kuyruk (X / Y)" live queue with dashed empty slot boxes, live progress bar,
    ///   "Hazır Ürünleri Topla" button, and golden coin "+1 Slot Aç (Xg)" expansion button.
    /// </summary>
    public class ProductionMachineUI : MonoBehaviour, IModalUI
    {
        public static ProductionMachineUI Instance { get; private set; }

        private static readonly Color32 InkTitleWhite = new Color32(255, 251, 242, 255);
        private static readonly Color32 InkDarkBrown = new Color32(59, 34, 16, 255);
        private static readonly Color32 InkMidBrown = new Color32(102, 72, 46, 255);
        private static readonly Color32 InkMutedItalic = new Color32(108, 79, 53, 255);
        private static readonly Color32 TitleOutline = new Color32(58, 30, 12, 200);
        private static readonly Color32 BtnTextOutline = new Color32(28, 18, 8, 185);

        private const string ReadyGreenHex = "#2E7433";
        private const string MissingRedHex = "#9E2B25";
        private const string ProductionUiResourceRoot = "UI/Production/";

        private ProductionMachine _activeMachine;
        private GameObject _windowRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _panelRt;

        private TextMeshProUGUI _titleText;
        private Transform _recipeListContainer;
        private Transform _queueListContainer;
        private TextMeshProUGUI _queueHeaderText;
        private TextMeshProUGUI _readySummaryText;
        private Button _collectButton;
        private Image _collectButtonBg;
        private Button _unlockSlotButton;
        private TextMeshProUGUI _unlockSlotText;
        private TMP_FontAsset _cachedFont;

        private InventoryController _inventory;
        private FarmStorageManager _storage;
        private float _uiRefreshTimer;
        private float _openAnimTime;

        public string WindowId => "ProductionMachine";
        public bool IsOpen => _windowRoot != null && _windowRoot.activeSelf;

        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials =
            new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached UI chrome sprites (high-res Resources/UI/Production with procedural fallback)
        private static Sprite s_shadowSprite;
        private static Sprite s_cardFrameSprite;
        private static Sprite s_headerWoodSprite;
        private static Sprite s_closeRedSprite;
        private static Sprite s_wheatLeftSprite;
        private static Sprite s_wheatRightSprite;
        private static Sprite s_recessedLeftSprite;
        private static Sprite s_recessedRightSprite;
        private static Sprite s_recipeCardSprite;
        private static Sprite s_iconBoxSprite;
        private static Sprite s_dashedSlotSprite;
        private static Sprite s_activeJobCardSprite;
        private static Sprite s_waitingJobCardSprite;
        private static Sprite s_progressTrackSprite;
        private static Sprite s_progressFillSprite;
        private static Sprite s_btnGreenSprite;
        private static Sprite s_btnGreenSoftSprite;
        private static Sprite s_btnCollectIdleSprite;
        private static Sprite s_btnAmberSprite;
        private static Sprite s_clockIcon;
        private static Sprite s_craftArrowIcon;
        private static Sprite s_queueListIcon;
        private static Sprite s_goldCoinIcon;

        // Cached product & ingredient icon sprites
        private static readonly Dictionary<string, Sprite> s_productIcons =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> s_ingredientIcons =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCachesForPlayMode()
        {
            Instance = null;
            s_boldMaterials.Clear();
            s_shadowSprite = null;
            s_cardFrameSprite = null;
            s_headerWoodSprite = null;
            s_closeRedSprite = null;
            s_wheatLeftSprite = null;
            s_wheatRightSprite = null;
            s_recessedLeftSprite = null;
            s_recessedRightSprite = null;
            s_recipeCardSprite = null;
            s_iconBoxSprite = null;
            s_dashedSlotSprite = null;
            s_activeJobCardSprite = null;
            s_waitingJobCardSprite = null;
            s_progressTrackSprite = null;
            s_progressFillSprite = null;
            s_btnGreenSprite = null;
            s_btnGreenSoftSprite = null;
            s_btnCollectIdleSprite = null;
            s_btnAmberSprite = null;
            s_clockIcon = null;
            s_craftArrowIcon = null;
            s_queueListIcon = null;
            s_goldCoinIcon = null;
            s_productIcons.Clear();
            s_ingredientIcons.Clear();
        }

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
            Stretch(root.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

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
            if (!IsOpen) return;

            _openAnimTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_openAnimTime / 0.16f);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);
            if (_canvasGroup != null) _canvasGroup.alpha = ease;
            if (_panelRt != null)
            {
                float s = Mathf.Lerp(0.95f, 1f, ease);
                _panelRt.localScale = new Vector3(s, s, 1f);
            }

            if (_activeMachine == null || !_activeMachine.IsWorking) return;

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

            if (UIManager.Instance != null) UIManager.Instance.OpenModal(this);
            else Open();
        }

        public void Open()
        {
            EnsureActiveHostCanvas();
            _openAnimTime = 0f;
            _uiRefreshTimer = 0f;
            if (_windowRoot != null)
            {
                transform.SetAsLastSibling();
                _windowRoot.SetActive(true);
                if (_canvasGroup != null) _canvasGroup.alpha = 0f;
                if (_panelRt != null) _panelRt.localScale = new Vector3(0.95f, 0.95f, 1f);
            }
            RefreshAll();
        }

        private void EnsureActiveHostCanvas()
        {
            Canvas currentCanvas = GetComponentInParent<Canvas>(true);
            if (currentCanvas != null && currentCanvas.gameObject.activeInHierarchy && currentCanvas.enabled)
            {
                return;
            }

            Canvas activeHud = FindBestHudCanvas();
            if (activeHud != null && activeHud != currentCanvas)
            {
                transform.SetParent(activeHud.transform, false);
                RectTransform rt = GetComponent<RectTransform>();
                if (rt != null) Stretch(rt, 0f, 0f, 0f, 0f);
            }
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
        }

        public void RequestClose()
        {
            if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
            else Close();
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
                string upperName = ToTurkishUpper(_activeMachine.DisplayName);
                _titleText.text = $"{upperName}  •  Üretim Kuyruğu";
            }

            RebuildRecipes();
            RefreshQueuePanel();
        }

        private static string ToTurkishUpper(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();
        }

        // =========================================================================
        // LEFT COLUMN: RECIPE CARDS
        // =========================================================================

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
            GameObject card = new GameObject($"Recipe_{recipe.RecipeId}",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(_recipeListContainer, false);

            LayoutElement le = card.GetComponent<LayoutElement>();
            le.preferredHeight = 106f;
            le.minHeight = 106f;

            Image cardBg = card.GetComponent<Image>();
            cardBg.sprite = s_recipeCardSprite;
            cardBg.type = Image.Type.Sliced;
            cardBg.color = Color.white;

            // Left Icon Square Container (66x66)
            GameObject iconBox = new GameObject("IconBox", typeof(RectTransform), typeof(Image));
            iconBox.transform.SetParent(card.transform, false);
            RectTransform ibRt = iconBox.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0f, 0.5f);
            ibRt.anchorMax = new Vector2(0f, 0.5f);
            ibRt.pivot = new Vector2(0f, 0.5f);
            ibRt.anchoredPosition = new Vector2(15f, 2f);
            ibRt.sizeDelta = new Vector2(66f, 66f);
            Image ibImg = iconBox.GetComponent<Image>();
            ibImg.sprite = s_iconBoxSprite;
            ibImg.type = Image.Type.Sliced;
            ibImg.raycastTarget = false;

            GameObject prodIconGo = new GameObject("ProductIcon", typeof(RectTransform), typeof(Image));
            prodIconGo.transform.SetParent(iconBox.transform, false);
            Stretch(prodIconGo.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
            Image prodIconImg = prodIconGo.GetComponent<Image>();
            prodIconImg.sprite = GetOrCreateProductIcon(recipe);
            prodIconImg.preserveAspect = true;
            prodIconImg.raycastTarget = false;

            // Middle Info Column (anchored between iconBox and Üret button)
            GameObject infoCol = new GameObject("InfoCol", typeof(RectTransform), typeof(VerticalLayoutGroup));
            infoCol.transform.SetParent(card.transform, false);
            RectTransform icRt = infoCol.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0f);
            icRt.anchorMax = new Vector2(1f, 1f);
            icRt.offsetMin = new Vector2(93f, 14f);
            icRt.offsetMax = new Vector2(-138f, -12f);

            VerticalLayoutGroup icVlg = infoCol.GetComponent<VerticalLayoutGroup>();
            icVlg.spacing = 7f;
            icVlg.childAlignment = TextAnchor.MiddleLeft;
            icVlg.childControlWidth = true;
            icVlg.childControlHeight = true;
            icVlg.childForceExpandWidth = true;
            icVlg.childForceExpandHeight = false;

            // Row 1: Recipe Name (xQty) • [Clock] 03:00
            GameObject topRow = new GameObject("TopRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            topRow.transform.SetParent(infoCol.transform, false);
            HorizontalLayoutGroup topHlg = topRow.GetComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 6f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = false;

            TextMeshProUGUI nameTmp = CreateText("Title", topRow.transform,
                $"{recipe.DisplayName} (x{recipe.OutputQuantity})  •", 20f, FontStyles.Bold,
                InkDarkBrown, TextAlignmentOptions.MidlineLeft, 0.08f);
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;

            CreateFixedIcon(topRow.transform, "ClockIcon", s_clockIcon, 17f, 17f);

            string durStr = FarmSoilPlot.FormatRemainingTime(recipe.DurationSeconds);
            TextMeshProUGUI durTmp = CreateText("Duration", topRow.transform,
                durStr, 18.5f, FontStyles.Bold, InkMidBrown, TextAlignmentOptions.MidlineLeft, 0.04f);
            durTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Row 2: Mini Ingredient Icons + Counts (separated by thin vertical | dividers)
            GameObject ingRow = new GameObject("IngredientsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            ingRow.transform.SetParent(infoCol.transform, false);
            HorizontalLayoutGroup ingHlg = ingRow.GetComponent<HorizontalLayoutGroup>();
            ingHlg.spacing = 6f;
            ingHlg.childAlignment = TextAnchor.MiddleLeft;
            ingHlg.childControlWidth = true;
            ingHlg.childControlHeight = true;
            ingHlg.childForceExpandWidth = false;
            ingHlg.childForceExpandHeight = false;

            IReadOnlyList<RecipeIngredient> ingredients = recipe.Ingredients;
            bool compactIng = ingredients.Count >= 3;
            ingHlg.spacing = compactIng ? 3.5f : 6f;
            float ingIconSz = compactIng ? 16.5f : 19f;
            float ingFontSz = compactIng ? 13.8f : 15.8f;

            for (int idx = 0; idx < ingredients.Count; idx++)
            {
                if (idx > 0)
                {
                    TextMeshProUGUI sep = CreateText("Sep", ingRow.transform, "|", ingFontSz, FontStyles.Normal,
                        new Color32(190, 166, 132, 255), TextAlignmentOptions.Center, 0f);
                    sep.textWrappingMode = TextWrappingModes.NoWrap;
                    LayoutElement sepLe = sep.gameObject.AddComponent<LayoutElement>();
                    sepLe.preferredWidth = compactIng ? 7f : 10f;
                }

                RecipeIngredient ing = ingredients[idx];
                int have = _activeMachine.GetTotalAvailableIngredient(ing.ItemId, _inventory, _storage);
                bool hasEnough = GameTestMode.UnlimitedResources || have >= ing.Quantity;
                string hex = hasEnough ? ReadyGreenHex : MissingRedHex;

                CreateFixedIcon(ingRow.transform, $"IngIcon_{idx}", GetOrCreateIngredientIcon(ing.ItemId), ingIconSz, ingIconSz);

                TextMeshProUGUI ingTmp = CreateText($"IngText_{idx}", ingRow.transform,
                    $"{ing.DisplayName}: <color={hex}><b>{have}/{ing.Quantity}</b></color>",
                    ingFontSz, FontStyles.Normal, InkMidBrown, TextAlignmentOptions.MidlineLeft, 0f);
                ingTmp.richText = true;
                ingTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // Right Action Button: Glossy Beveled Green "↗ Üret" Button
            bool queueFull = _activeMachine.Queue.Count >= _activeMachine.UnlockedSlots;
            Sprite btnSpr = !queueFull ? s_btnGreenSprite : s_btnGreenSoftSprite;

            GameObject btnGo = new GameObject("EnqueueBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(card.transform, false);
            RectTransform bRt = btnGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(1f, 0.5f);
            bRt.anchorMax = new Vector2(1f, 0.5f);
            bRt.pivot = new Vector2(1f, 0.5f);
            bRt.anchoredPosition = new Vector2(-16f, 2f);
            bRt.sizeDelta = new Vector2(116f, 48f);

            Image btnBg = btnGo.GetComponent<Image>();
            btnBg.sprite = btnSpr;
            btnBg.type = Image.Type.Sliced;
            btnBg.color = Color.white;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = btnBg;
            ApplyButtonTint(btn);

            GameObject btnInner = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            btnInner.transform.SetParent(btnGo.transform, false);
            Stretch(btnInner.GetComponent<RectTransform>(), 8f, 6f, 8f, 3f);
            HorizontalLayoutGroup bHlg = btnInner.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 6f;
            bHlg.childAlignment = TextAnchor.MiddleCenter;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = false;
            bHlg.childForceExpandHeight = false;

            CreateFixedIcon(btnInner.transform, "CraftIcon", s_craftArrowIcon, 19f, 19f);

            TextMeshProUGUI btnLbl = CreateText("Label", btnInner.transform, "Üret", 19f, FontStyles.Bold,
                InkTitleWhite, TextAlignmentOptions.Center, 0.08f);
            btnLbl.textWrappingMode = TextWrappingModes.NoWrap;
            btnLbl.outlineWidth = 0.10f;
            btnLbl.outlineColor = BtnTextOutline;

            ProductionRecipeDefinition captured = recipe;
            btn.onClick.AddListener(() =>
            {
                if (_activeMachine.TryEnqueueRecipe(captured, _inventory, _storage, out string reason))
                {
                    ToastNotificationUI.Show($"{captured.DisplayName} kuyruğa eklendi!", ToastType.Success);
                }
                else if (!string.IsNullOrEmpty(reason))
                {
                    ToastNotificationUI.Show(reason, ToastType.Warning);
                }
            });
        }

        // =========================================================================
        // RIGHT COLUMN: QUEUE & COLLECTION PANEL
        // =========================================================================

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

                int qCount = _activeMachine.Queue.Count;
                int unlocked = Mathf.Max(1, _activeMachine.UnlockedSlots);

                if (qCount == 0)
                {
                    // Primary dashed empty slot box with italic instruction prompt
                    CreateDashedQueuePlaceholder(
                        "Kuyruk boş.\nSoldan bir tarif seçip üretime başla.",
                        preferredHeight: 104f);

                    // Subtle empty dashed boxes for remaining unlocked slots (up to 2 extra to stay crisp)
                    int extraSlots = Mathf.Min(unlocked - 1, 2);
                    for (int s = 0; s < extraSlots; s++)
                    {
                        CreateDashedQueuePlaceholder(string.Empty, preferredHeight: 84f);
                    }
                }
                else
                {
                    for (int i = 0; i < qCount; i++)
                    {
                        CreateActiveJobCard(_activeMachine.Queue[i], i);
                    }

                    int openSlots = Mathf.Min(unlocked - qCount, 2);
                    for (int s = 0; s < openSlots; s++)
                    {
                        CreateDashedQueuePlaceholder("Boş Üretim Slotu", preferredHeight: 54f);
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
                if (readyUnits > 0)
                {
                    _readySummaryText.text = $"Hazır Ürün: <color={ReadyGreenHex}><b>{readyUnits} adet</b></color>";
                }
                else
                {
                    _readySummaryText.text = "Hazır Ürün: Yok";
                }
            }

            if (_collectButton != null)
            {
                _collectButton.interactable = readyUnits > 0;
            }

            if (_collectButtonBg != null)
            {
                _collectButtonBg.sprite = readyUnits > 0 ? s_btnGreenSprite : s_btnCollectIdleSprite;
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

        private void CreateDashedQueuePlaceholder(string message, float preferredHeight)
        {
            GameObject box = new GameObject("EmptyQueueSlot",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            box.transform.SetParent(_queueListContainer, false);

            LayoutElement le = box.GetComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            le.minHeight = preferredHeight;

            Image img = box.GetComponent<Image>();
            img.sprite = s_dashedSlotSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;

            if (!string.IsNullOrEmpty(message))
            {
                TextMeshProUGUI tmp = CreateText("Hint", box.transform, message, 16.5f, FontStyles.Italic,
                    InkMutedItalic, TextAlignmentOptions.Center, 0f);
                tmp.lineSpacing = 4f;
                Stretch(tmp.rectTransform, 14f, 8f, 14f, 8f);
            }
        }

        private void CreateActiveJobCard(ProductionJob job, int index)
        {
            bool isCurrent = index == 0;
            GameObject row = new GameObject($"Job_{index}",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(_queueListContainer, false);

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = isCurrent ? 74f : 56f;
            le.minHeight = le.preferredHeight;

            Image bg = row.GetComponent<Image>();
            bg.sprite = isCurrent ? s_activeJobCardSprite : s_waitingJobCardSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            // Product icon on left
            GameObject iconBox = new GameObject("IconBox", typeof(RectTransform), typeof(Image));
            iconBox.transform.SetParent(row.transform, false);
            RectTransform ibRt = iconBox.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0f, 0.5f);
            ibRt.anchorMax = new Vector2(0f, 0.5f);
            ibRt.pivot = new Vector2(0f, 0.5f);
            ibRt.anchoredPosition = new Vector2(10f, 0f);
            float sz = isCurrent ? 48f : 38f;
            ibRt.sizeDelta = new Vector2(sz, sz);
            Image ibImg = iconBox.GetComponent<Image>();
            ibImg.sprite = s_iconBoxSprite;
            ibImg.type = Image.Type.Sliced;

            GameObject pGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            pGo.transform.SetParent(iconBox.transform, false);
            Stretch(pGo.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
            Image pImg = pGo.GetComponent<Image>();
            pImg.sprite = GetOrCreateProductIcon(job.Recipe);
            pImg.preserveAspect = true;

            float textLeft = sz + 20f;
            if (isCurrent)
            {
                string timeStr = FarmSoilPlot.FormatRemainingTime(job.RemainingSeconds);
                int pct = Mathf.RoundToInt(job.Progress01 * 100f);

                TextMeshProUGUI nameTmp = CreateText("JobName", row.transform,
                    $"{job.Recipe.DisplayName} (x{job.Recipe.OutputQuantity})",
                    17f, FontStyles.Bold, InkDarkBrown, TextAlignmentOptions.MidlineLeft, 0.08f);
                RectTransform nRt = nameTmp.rectTransform;
                nRt.anchorMin = new Vector2(0f, 0.5f);
                nRt.anchorMax = new Vector2(1f, 1f);
                nRt.offsetMin = new Vector2(textLeft, 2f);
                nRt.offsetMax = new Vector2(-92f, -6f);

                TextMeshProUGUI remTmp = CreateText("Remaining", row.transform,
                    $"{timeStr} · {pct}%", 15f, FontStyles.Bold, new Color32(46, 114, 51, 255),
                    TextAlignmentOptions.MidlineRight, 0.06f);
                RectTransform rRt = remTmp.rectTransform;
                rRt.anchorMin = new Vector2(1f, 0.5f);
                rRt.anchorMax = new Vector2(1f, 1f);
                rRt.pivot = new Vector2(1f, 0.5f);
                rRt.anchoredPosition = new Vector2(-12f, -2f);
                rRt.sizeDelta = new Vector2(104f, 24f);

                // Live Progress Bar
                GameObject trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
                trackGo.transform.SetParent(row.transform, false);
                RectTransform trRt = trackGo.GetComponent<RectTransform>();
                trRt.anchorMin = new Vector2(0f, 0f);
                trRt.anchorMax = new Vector2(1f, 0f);
                trRt.pivot = new Vector2(0.5f, 0f);
                trRt.offsetMin = new Vector2(textLeft, 12f);
                trRt.offsetMax = new Vector2(-12f, 26f);
                Image trImg = trackGo.GetComponent<Image>();
                trImg.sprite = s_progressTrackSprite;
                trImg.type = Image.Type.Sliced;

                GameObject fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(trackGo.transform, false);
                RectTransform fRt = fillGo.GetComponent<RectTransform>();
                fRt.anchorMin = Vector2.zero;
                fRt.anchorMax = new Vector2(Mathf.Clamp(job.Progress01, 0.04f, 1f), 1f);
                fRt.offsetMin = new Vector2(2f, 2f);
                fRt.offsetMax = new Vector2(-2f, -2f);
                Image fImg = fillGo.GetComponent<Image>();
                fImg.sprite = s_progressFillSprite;
                fImg.type = Image.Type.Sliced;
            }
            else
            {
                TextMeshProUGUI txt = CreateText("JobName", row.transform,
                    $"{index + 1}. {job.Recipe.DisplayName} (x{job.Recipe.OutputQuantity})",
                    16f, FontStyles.Bold, InkDarkBrown, TextAlignmentOptions.MidlineLeft, 0.06f);
                RectTransform nRt = txt.rectTransform;
                nRt.anchorMin = Vector2.zero;
                nRt.anchorMax = Vector2.one;
                nRt.offsetMin = new Vector2(textLeft, 2f);
                nRt.offsetMax = new Vector2(-84f, -2f);

                TextMeshProUGUI waitTmp = CreateText("Waiting", row.transform,
                    "Sırada", 14.5f, FontStyles.Italic, InkMutedItalic, TextAlignmentOptions.MidlineRight, 0f);
                RectTransform wRt = waitTmp.rectTransform;
                wRt.anchorMin = new Vector2(1f, 0f);
                wRt.anchorMax = new Vector2(1f, 1f);
                wRt.offsetMin = new Vector2(-82f, 2f);
                wRt.offsetMax = new Vector2(-12f, -2f);
            }
        }

        // =========================================================================
        // MAIN MODAL SHELL BUILDER
        // =========================================================================

        private void BuildRuntimeUI()
        {
            EnsureSpritesBuilt();
            TextMeshProUGUI anyTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (anyTmp != null) _cachedFont = anyTmp.font;
            else _cachedFont = TMP_Settings.defaultFontAsset;

            // Dim clickable backdrop
            _windowRoot = new GameObject("ProductionModalBackdrop",
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            _windowRoot.transform.SetParent(transform, false);
            Stretch(_windowRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _windowRoot.GetComponent<Image>().color = new Color32(14, 10, 6, 98);
            Button bdBtn = _windowRoot.GetComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(RequestClose);
            _canvasGroup = _windowRoot.GetComponent<CanvasGroup>();

            // Centered Main Card Container (1050 x 616)
            GameObject panelRoot = new GameObject("MachineCardRoot", typeof(RectTransform));
            panelRoot.transform.SetParent(_windowRoot.transform, false);
            _panelRt = panelRoot.GetComponent<RectTransform>();
            _panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRt.pivot = new Vector2(0.5f, 0.5f);
            _panelRt.sizeDelta = new Vector2(1050f, 616f);

            // Soft drop shadow behind wooden board
            GameObject shadowGo = new GameObject("DropShadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(panelRoot.transform, false);
            Stretch(shadowGo.GetComponent<RectTransform>(), -24f, -28f, -24f, -16f);
            Image shImg = shadowGo.GetComponent<Image>();
            shImg.sprite = s_shadowSprite;
            shImg.type = Image.Type.Sliced;
            shImg.raycastTarget = false;

            // Main Carved-Wood Outer Frame + Cream Parchment Surface
            GameObject frameGo = new GameObject("WoodParchmentFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(panelRoot.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = s_cardFrameSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.raycastTarget = true;

            // Carved-Wood Top Header Bar
            GameObject headerGo = new GameObject("WoodHeader", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(frameGo.transform, false);
            RectTransform hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 80f);
            hRt.anchoredPosition = Vector2.zero;
            Image hImg = headerGo.GetComponent<Image>();
            hImg.sprite = s_headerWoodSprite;
            hImg.type = Image.Type.Sliced;
            hImg.raycastTarget = true;

            // Centered Header Title Row: [WheatLeft] MACHINE • Üretim Kuyruğu [WheatRight]
            GameObject titleRow = new GameObject("TitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            titleRow.transform.SetParent(headerGo.transform, false);
            Stretch(titleRow.GetComponent<RectTransform>(), 72f, 10f, 72f, 6f);
            HorizontalLayoutGroup tHlg = titleRow.GetComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 14f;
            tHlg.childAlignment = TextAnchor.MiddleCenter;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = false;
            tHlg.childForceExpandHeight = false;

            CreateFixedIcon(titleRow.transform, "WheatLeft", s_wheatLeftSprite, 44f, 25f);

            _titleText = CreateText("Title", titleRow.transform, "FIRIN  •  Üretim Kuyruğu",
                29.5f, FontStyles.Bold, InkTitleWhite, TextAlignmentOptions.Center, 0.10f);
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.outlineWidth = 0.10f;
            _titleText.outlineColor = TitleOutline;
            Shadow titleSh = _titleText.gameObject.AddComponent<Shadow>();
            titleSh.effectColor = new Color32(42, 20, 6, 175);
            titleSh.effectDistance = new Vector2(0f, -2f);

            CreateFixedIcon(titleRow.transform, "WheatRight", s_wheatRightSprite, 44f, 25f);

            // Top-Right Red Rounded Square [X] Close Button
            GameObject closeXGo = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeXGo.transform.SetParent(headerGo.transform, false);
            RectTransform xRt = closeXGo.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 0.5f);
            xRt.anchorMax = new Vector2(1f, 0.5f);
            xRt.pivot = new Vector2(1f, 0.5f);
            xRt.anchoredPosition = new Vector2(-22f, 3f);
            xRt.sizeDelta = new Vector2(44f, 44f);
            Image xImg = closeXGo.GetComponent<Image>();
            xImg.sprite = s_closeRedSprite;
            Button xBtn = closeXGo.GetComponent<Button>();
            xBtn.targetGraphic = xImg;
            ApplyButtonTint(xBtn);
            xBtn.onClick.AddListener(RequestClose);

            // -----------------------------------------------------------------
            // LEFT COLUMN: Recessed Cream-Tan Recipes Panel (Scrollable)
            // -----------------------------------------------------------------
            GameObject leftPanel = new GameObject("RecipesPanel", typeof(RectTransform), typeof(Image));
            leftPanel.transform.SetParent(frameGo.transform, false);
            RectTransform lRt = leftPanel.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.602f, 1f);
            lRt.offsetMin = new Vector2(28f, 26f);
            lRt.offsetMax = new Vector2(-7f, -92f);
            Image leftBg = leftPanel.GetComponent<Image>();
            leftBg.sprite = s_recessedLeftSprite;
            leftBg.type = Image.Type.Sliced;

            GameObject scrollGo = new GameObject("RecipesScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(leftPanel.transform, false);
            Stretch(scrollGo.GetComponent<RectTransform>(), 10f, 10f, 10f, 10f);

            GameObject recContent = new GameObject("Content",
                typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            recContent.transform.SetParent(scrollGo.transform, false);
            RectTransform rcRt = recContent.GetComponent<RectTransform>();
            rcRt.anchorMin = new Vector2(0f, 1f);
            rcRt.anchorMax = new Vector2(1f, 1f);
            rcRt.pivot = new Vector2(0.5f, 1f);
            rcRt.anchoredPosition = Vector2.zero;
            rcRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup rVlg = recContent.GetComponent<VerticalLayoutGroup>();
            rVlg.spacing = 10f;
            rVlg.padding = new RectOffset(2, 2, 2, 2);
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = true;
            rVlg.childForceExpandWidth = true;
            rVlg.childForceExpandHeight = false;

            ContentSizeFitter rCsf = recContent.GetComponent<ContentSizeFitter>();
            rCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            rCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = scrollGo.GetComponent<RectTransform>();
            sr.content = rcRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;
            sr.movementType = ScrollRect.MovementType.Clamped;

            _recipeListContainer = recContent.transform;

            // -----------------------------------------------------------------
            // RIGHT COLUMN: Active Queue & Collection Footer
            // -----------------------------------------------------------------
            GameObject rightPanel = new GameObject("QueuePanel", typeof(RectTransform), typeof(Image));
            rightPanel.transform.SetParent(frameGo.transform, false);
            RectTransform rRt = rightPanel.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.602f, 0f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.offsetMin = new Vector2(7f, 26f);
            rRt.offsetMax = new Vector2(-28f, -92f);
            Image rightBg = rightPanel.GetComponent<Image>();
            rightBg.sprite = s_recessedRightSprite;
            rightBg.type = Image.Type.Sliced;
            rightBg.color = Color.white;

            // Queue Header Row: [ClipboardIcon] Aktif Kuyruk (0 / 2)
            GameObject qHeadRow = new GameObject("QueueHeaderRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            qHeadRow.transform.SetParent(rightPanel.transform, false);
            RectTransform qhRt = qHeadRow.GetComponent<RectTransform>();
            qhRt.anchorMin = new Vector2(0f, 1f);
            qhRt.anchorMax = new Vector2(1f, 1f);
            qhRt.pivot = new Vector2(0.5f, 1f);
            qhRt.anchoredPosition = new Vector2(0f, -15f);
            qhRt.sizeDelta = new Vector2(-32f, 34f);

            HorizontalLayoutGroup qhHlg = qHeadRow.GetComponent<HorizontalLayoutGroup>();
            qhHlg.spacing = 9f;
            qhHlg.childAlignment = TextAnchor.MiddleLeft;
            qhHlg.childControlWidth = true;
            qhHlg.childControlHeight = true;
            qhHlg.childForceExpandWidth = false;
            qhHlg.childForceExpandHeight = false;

            CreateFixedIcon(qHeadRow.transform, "ListIcon", s_queueListIcon, 23f, 23f);
            _queueHeaderText = CreateText("QueueHeader", qHeadRow.transform, "Aktif Kuyruk (0 / 2)",
                21.5f, FontStyles.Bold, InkDarkBrown, TextAlignmentOptions.MidlineLeft, 0.08f);
            _queueHeaderText.textWrappingMode = TextWrappingModes.NoWrap;

            // Queue Slots List Container
            GameObject qContent = new GameObject("QueueContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(RectMask2D));
            qContent.transform.SetParent(rightPanel.transform, false);
            RectTransform qcRt = qContent.GetComponent<RectTransform>();
            qcRt.anchorMin = new Vector2(0f, 0f);
            qcRt.anchorMax = new Vector2(1f, 1f);
            qcRt.offsetMin = new Vector2(16f, 166f);
            qcRt.offsetMax = new Vector2(-16f, -58f);
            VerticalLayoutGroup qVlg = qContent.GetComponent<VerticalLayoutGroup>();
            qVlg.spacing = 12f;
            qVlg.childAlignment = TextAnchor.UpperCenter;
            qVlg.childControlWidth = true;
            qVlg.childControlHeight = true;
            qVlg.childForceExpandWidth = true;
            qVlg.childForceExpandHeight = false;
            _queueListContainer = qContent.transform;

            // Subtle horizontal divider above footer
            GameObject divGo = new GameObject("FooterDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(rightPanel.transform, false);
            RectTransform divRt = divGo.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0f, 0f);
            divRt.anchorMax = new Vector2(1f, 0f);
            divRt.pivot = new Vector2(0.5f, 0f);
            divRt.anchoredPosition = new Vector2(0f, 158f);
            divRt.sizeDelta = new Vector2(-32f, 2f);
            divGo.GetComponent<Image>().color = new Color32(214, 194, 160, 200);

            // Footer: Hazır Ürün summary text
            _readySummaryText = CreateText("ReadySummary", rightPanel.transform, "Hazır Ürün: Yok",
                18.5f, FontStyles.Bold, InkDarkBrown, TextAlignmentOptions.Center, 0.05f);
            _readySummaryText.richText = true;
            RectTransform rsRt = _readySummaryText.rectTransform;
            rsRt.anchorMin = new Vector2(0f, 0f);
            rsRt.anchorMax = new Vector2(1f, 0f);
            rsRt.pivot = new Vector2(0.5f, 0f);
            rsRt.anchoredPosition = new Vector2(0f, 124f);
            rsRt.sizeDelta = new Vector2(-24f, 28f);

            // Footer Button 1: Hazır Ürünleri Topla
            _collectButton = CreateFooterButton(rightPanel.transform, "CollectBtn",
                s_btnCollectIdleSprite, null, "Hazır Ürünleri Topla", 68f, 50f,
                out _collectButtonBg, out _, () =>
                {
                    if (_activeMachine != null) _activeMachine.CollectAllReadyOutputs(_inventory);
                });

            // Footer Button 2: [Coin] +1 Slot Aç (Xg)
            _unlockSlotButton = CreateFooterButton(rightPanel.transform, "UnlockSlotBtn",
                s_btnAmberSprite, s_goldCoinIcon, "+1 Slot Aç (300g)", 12f, 50f,
                out _, out _unlockSlotText, () =>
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

            _windowRoot.SetActive(false);
        }

        private Button CreateFooterButton(
            Transform parent,
            string name,
            Sprite bgSprite,
            Sprite iconSprite,
            string label,
            float bottomOffset,
            float height,
            out Image bgImg,
            out TextMeshProUGUI labelTmp,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, bottomOffset);
            rt.sizeDelta = new Vector2(-32f, height);

            bgImg = go.GetComponent<Image>();
            bgImg.sprite = bgSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Color.white;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ApplyButtonTint(btn);
            btn.onClick.AddListener(onClick);

            GameObject inner = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            inner.transform.SetParent(go.transform, false);
            Stretch(inner.GetComponent<RectTransform>(), 12f, 5f, 12f, 3f);
            HorizontalLayoutGroup hlg = inner.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 9f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            if (iconSprite != null)
            {
                CreateFixedIcon(inner.transform, "Icon", iconSprite, 24f, 24f);
            }

            labelTmp = CreateText("Label", inner.transform, label, 18.5f, FontStyles.Bold,
                InkTitleWhite, TextAlignmentOptions.Center, 0.08f);
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.outlineWidth = 0.09f;
            labelTmp.outlineColor = BtnTextOutline;

            return btn;
        }

        private static void ApplyButtonTint(Button btn)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.07f, 1.07f, 1.03f, 1f);
            cb.pressedColor = new Color(0.87f, 0.87f, 0.87f, 1f);
            cb.disabledColor = Color.white;
            btn.colors = cb;
        }

        private static Image CreateFixedIcon(Transform parent, string name, Sprite sprite, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minWidth = w;
            le.preferredWidth = w;
            le.minHeight = h;
            le.preferredHeight = h;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size,
            FontStyles style, Color color, TextAlignmentOptions align, float faceDilate)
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

            if (faceDilate > 0.001f && tmp.font != null && tmp.font.material != null)
            {
                int bucket = Mathf.RoundToInt(faceDilate * 100f);
                var key = (tmp.font, bucket);
                if (!s_boldMaterials.TryGetValue(key, out Material mat) || mat == null)
                {
                    mat = new Material(tmp.font.material) { name = $"{tmp.font.name}_ProdBold_{bucket}" };
                    if (mat.HasProperty(ShaderUtilities.ID_FaceDilate)) mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
                    s_boldMaterials[key] = mat;
                }
                tmp.fontSharedMaterial = mat;
            }
            return tmp;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static Canvas FindBestHudCanvas()
        {
            if (ClockAndGoldHUD.Instance != null)
            {
                Canvas hudCanvas = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
                if (hudCanvas != null && hudCanvas.gameObject.activeInHierarchy && hudCanvas.enabled && hudCanvas.renderMode != RenderMode.WorldSpace)
                {
                    return hudCanvas;
                }
            }

            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas cand = canvases[i];
                if (cand == null || !cand.isRootCanvas || !cand.enabled || !cand.gameObject.activeInHierarchy) continue;
                if (cand.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (cand.name.Contains("Cinematic") || cand.name.Contains("Intro")) continue;
                return cand;
            }

            GameObject canvasGo = new GameObject("ProductionMachineCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 140;
            CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<StandaloneInputModule>();
            }
            return c;
        }

        // =========================================================================
        // PROCEDURAL COZY RUSTIC UI CHROME & BESPOKE RECIPE/INGREDIENT ICONS
        // =========================================================================

        private static Sprite LoadResourceSprite(string resourceName, Vector4 border = default)
        {
            Texture2D tex = Resources.Load<Texture2D>(ProductionUiResourceRoot + resourceName);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, border);
        }

        private static void EnsureSpritesBuilt()
        {
            if (s_cardFrameSprite != null) return;

            s_shadowSprite = CreateSoftShadowSprite(128, 128, 34);
            s_cardFrameSprite = LoadResourceSprite("card_frame", new Vector4(56, 56, 56, 56))
                ?? CreateWoodParchmentCardSprite(240, 240, 44);
            s_headerWoodSprite = LoadResourceSprite("header_wood", new Vector4(126, 26, 126, 30))
                ?? CreateWoodHeaderSprite(260, 82, 44);
            s_closeRedSprite = LoadResourceSprite("close_red")
                ?? CreateRedCloseSquareSprite(64);
            s_wheatLeftSprite = LoadResourceSprite("wheat_left")
                ?? CreateWheatSprigSprite(76, 48, flipRight: false);
            s_wheatRightSprite = LoadResourceSprite("wheat_right")
                ?? CreateWheatSprigSprite(76, 48, flipRight: true);

            s_recessedLeftSprite = LoadResourceSprite("recessed_left", new Vector4(24, 24, 24, 24))
                ?? CreateRoundedCardSprite(96, 96, 18,
                    new Color32(236, 217, 185, 255), new Color32(206, 181, 141, 255), hasShadow: false, hasInnerCurl: false);
            s_recessedRightSprite = LoadResourceSprite("recessed_right", new Vector4(24, 24, 24, 24))
                ?? CreateRoundedCardSprite(96, 96, 18,
                    new Color32(247, 232, 206, 255), new Color32(214, 190, 152, 255), hasShadow: false, hasInnerCurl: false);
            s_recipeCardSprite = LoadResourceSprite("recipe_card", new Vector4(42, 34, 42, 34))
                ?? CreateRoundedCardSprite(128, 96, 22,
                    new Color32(252, 245, 227, 255), new Color32(204, 178, 138, 255), hasShadow: true, hasInnerCurl: true);
            s_iconBoxSprite = LoadResourceSprite("icon_box", new Vector4(20, 20, 20, 20))
                ?? CreateRoundedCardSprite(64, 64, 12,
                    new Color32(235, 219, 186, 255), new Color32(202, 177, 138, 255), hasShadow: false, hasInnerCurl: false);
            s_dashedSlotSprite = LoadResourceSprite("dashed_slot", new Vector4(28, 26, 28, 26))
                ?? CreateDashedSlotSprite(128, 84, 20);
            s_activeJobCardSprite = CreateRoundedCardSprite(112, 72, 16,
                new Color32(236, 244, 224, 255), new Color32(154, 188, 132, 255), hasShadow: true, hasInnerCurl: false);
            s_waitingJobCardSprite = CreateRoundedCardSprite(112, 60, 16,
                new Color32(248, 241, 226, 255), new Color32(214, 194, 160, 255), hasShadow: false, hasInnerCurl: false);

            s_progressTrackSprite = CreateRoundedCardSprite(64, 20, 8,
                new Color32(212, 198, 170, 255), new Color32(178, 160, 130, 255), hasShadow: false, hasInnerCurl: false);
            s_progressFillSprite = CreateRoundedCardSprite(64, 16, 6,
                new Color32(94, 168, 76, 255), new Color32(62, 126, 52, 255), hasShadow: false, hasInnerCurl: false);

            s_btnGreenSprite = LoadResourceSprite("btn_green", new Vector4(28, 22, 28, 22))
                ?? CreateBeveledButtonSprite(144, 58, 18,
                    new Color32(128, 186, 106, 255),
                    new Color32(50, 112, 43, 255),
                    new Color32(170, 218, 144, 255),
                    new Color32(36, 86, 32, 255),
                    new Color32(32, 68, 28, 255));

            s_btnGreenSoftSprite = LoadResourceSprite("btn_green_soft", new Vector4(28, 22, 28, 22))
                ?? CreateBeveledButtonSprite(144, 58, 18,
                    new Color32(136, 184, 114, 255),
                    new Color32(60, 116, 54, 255),
                    new Color32(176, 214, 154, 255),
                    new Color32(46, 90, 42, 255),
                    new Color32(42, 76, 38, 255));

            s_btnCollectIdleSprite = LoadResourceSprite("btn_collect_idle", new Vector4(28, 22, 28, 22))
                ?? CreateBeveledButtonSprite(144, 58, 18,
                    new Color32(174, 166, 150, 255),
                    new Color32(132, 120, 105, 255),
                    new Color32(210, 202, 186, 255),
                    new Color32(92, 82, 70, 255),
                    new Color32(76, 68, 58, 255));

            s_btnAmberSprite = LoadResourceSprite("btn_amber", new Vector4(28, 22, 28, 22))
                ?? CreateBeveledButtonSprite(144, 58, 18,
                    new Color32(246, 198, 80, 255),
                    new Color32(190, 122, 26, 255),
                    new Color32(252, 218, 126, 255),
                    new Color32(148, 92, 18, 255),
                    new Color32(108, 66, 16, 255));

            s_clockIcon = LoadResourceSprite("icon_clock") ?? CreateClockIconSprite(40);
            s_craftArrowIcon = LoadResourceSprite("icon_arrow_craft") ?? CreateCraftArrowIconSprite(40);
            s_queueListIcon = LoadResourceSprite("icon_clipboard") ?? CreateQueueListIconSprite(40);
            s_goldCoinIcon = LoadResourceSprite("icon_gold_coin") ?? CreateGoldCoinSprite(48);
        }

        private static Sprite GetOrCreateProductIcon(ProductionRecipeDefinition recipe)
        {
            if (recipe == null) return s_goldCoinIcon;
            string key = !string.IsNullOrEmpty(recipe.RecipeId) ? recipe.RecipeId : recipe.DisplayName;
            if (s_productIcons.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            Sprite spr = BuildProductIconSprite(recipe);
            s_productIcons[key] = spr;
            return spr;
        }

        private static Sprite GetOrCreateIngredientIcon(string itemId)
        {
            string key = string.IsNullOrEmpty(itemId) ? "default" : itemId;
            if (s_ingredientIcons.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            Sprite spr = BuildIngredientIconSprite(key);
            s_ingredientIcons[key] = spr;
            return spr;
        }

        private static Sprite BuildProductIconSprite(ProductionRecipeDefinition recipe)
        {
            string id = (recipe.RecipeId ?? string.Empty).ToLowerInvariant();
            string outId = recipe.OutputItem != null ? (recipe.OutputItem.Id ?? string.Empty).ToLowerInvariant() : string.Empty;

            if (id.Contains("chicken") || outId.Contains("chicken_feed")) return CreateFeedSackProductSprite(64, 0);
            if (id.Contains("cow") || outId.Contains("cow_feed")) return CreateFeedSackProductSprite(64, 1);
            if (id.Contains("sheep") || outId.Contains("sheep_feed")) return CreateFeedSackProductSprite(64, 2);

            if (id.Contains("brown") || outId.Contains("brown_sugar")) return CreateSugarBowlProductSprite(64, isBrown: true);
            if (id.Contains("white") || outId.Contains("white_sugar")) return CreateSugarBowlProductSprite(64, isBrown: false);
            if (id.Contains("syrup") || outId.Contains("syrup")) return CreateSyrupBottleProductSprite(64);
            if (id.Contains("jam") || id.Contains("cherry") || outId.Contains("jam")) return CreateCherryJamJarProductSprite(64);

            if (id.Contains("butter") || outId.Contains("butter")) return CreateButterBoardProductSprite(64);
            if (id.Contains("cream") || outId.Contains("cream")) return CreateCreamBowlProductSprite(64);
            if (id.Contains("cheese") || outId.Contains("cheese")) return CreateCheeseBoardProductSprite(64);

            if (id.Contains("pie") || outId.Contains("pie"))
                return LoadResourceSprite("prod_apple_pie") ?? CreateApplePieProductSprite(64);
            if (id.Contains("cookie") || outId.Contains("cookie"))
                return LoadResourceSprite("prod_cookie") ?? CreateCookieProductSprite(64);
            if (id.Contains("cornbread") || outId.Contains("cornbread"))
                return LoadResourceSprite("prod_cornbread") ?? CreateBreadProductSprite(64, isCorn: true);
            if (id.Contains("bread") || outId.Contains("bread"))
                return LoadResourceSprite("prod_bread") ?? CreateBreadProductSprite(64, isCorn: false);

            if (recipe.OutputItem != null && recipe.OutputItem.Icon != null) return recipe.OutputItem.Icon;
            return CreateFeedSackProductSprite(64, 0);
        }

        private static Sprite BuildIngredientIconSprite(string itemId)
        {
            string id = itemId.ToLowerInvariant();
            if (id.Contains("wheat")) return LoadResourceSprite("ing_wheat") ?? CreateMiniGrainSprite(40, isBarley: false);
            if (id.Contains("barley")) return CreateMiniGrainSprite(40, isBarley: true);
            if (id.Contains("corn")) return LoadResourceSprite("ing_corn") ?? CreateMiniCornSprite(40);
            if (id.Contains("sugar_cane") || id.Contains("sugarcane")) return CreateMiniSugarcaneSprite(40);
            if (id.Contains("cherry")) return CreateMiniCherrySprite(40);
            if (id.Contains("sugar"))
            {
                if (id.Contains("brown")) return LoadResourceSprite("ing_brown_sugar") ?? CreateMiniSugarCubeSprite(40, true);
                return CreateMiniSugarCubeSprite(40, false);
            }
            if (id.Contains("milk")) return CreateMiniMilkBottleSprite(40);
            if (id.Contains("egg")) return LoadResourceSprite("ing_egg") ?? CreateMiniEggSprite(40);
            if (id.Contains("apple")) return LoadResourceSprite("ing_apple") ?? CreateMiniAppleSprite(40);
            return LoadResourceSprite("ing_wheat") ?? CreateMiniGrainSprite(40, isBarley: false);
        }

        // --- Surface & Button Builders ---

        private static Texture2D CreateTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

        private static float SdfRoundedBox(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                   + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static Sprite CreateSoftShadowSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float hw = w * 0.5f - 22f, hh = h * 0.5f - 22f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, hw, hh, 16f);
                    float a = sd <= 0f ? 0.44f : Mathf.Clamp01(1f - sd / 22f);
                    px[y * w + x] = new Color32(10, 6, 3, (byte)Mathf.RoundToInt(a * a * 0.44f * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateWoodParchmentCardSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float outHW = w * 0.5f - 1.5f, outHH = h * 0.5f - 1.5f;
            float inHW = outHW - 12.0f, inHH = outHH - 12.0f;
            float hairHW = inHW - 7.5f, hairHH = inHH - 7.5f;

            Color outline = new Color32(74, 40, 18, 255);
            Color woodLight = new Color32(180, 124, 76, 255);
            Color woodMid = new Color32(150, 95, 53, 255);
            Color woodDark = new Color32(114, 68, 35, 255);
            Color parchCenter = new Color32(252, 248, 238, 255);
            Color parchEdge = new Color32(241, 231, 210, 255);
            Color hairline = new Color32(215, 195, 162, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float sdOut = SdfRoundedBox(dx, dy, outHW, outHH, 15f);
                    if (sdOut > 1.0f) { px[y * w + x] = default; continue; }

                    float alpha = Mathf.Clamp01(0.5f - sdOut);
                    float sdIn = SdfRoundedBox(dx, dy, inHW, inHH, 9f);
                    Color col;
                    if (sdOut > -2.5f) col = outline;
                    else if (sdIn > 0f)
                    {
                        bool horiz = Mathf.Abs(dy) > inHH - 2f;
                        float g = Mathf.Sin((horiz ? y : x) * 0.6f + Mathf.Sin((horiz ? x : y) * 0.14f) * 1.5f) * 0.5f + 0.5f;
                        col = Color.Lerp(woodDark, woodMid, 0.35f + g * 0.65f);
                        if (sdOut > -5.0f) col = Color.Lerp(col, woodLight, 0.42f);
                        if (sdIn < 2.2f) col = Color.Lerp(outline, col, sdIn / 2.2f);
                    }
                    else
                    {
                        float ew = Mathf.Clamp01((-sdIn) / 16f);
                        col = Color.Lerp(parchEdge, parchCenter, ew);
                        float sdHair = SdfRoundedBox(dx, dy, hairHW, hairHH, 7f);
                        if (Mathf.Abs(sdHair) < 1.15f)
                            col = Color.Lerp(col, hairline, (1f - Mathf.Abs(sdHair) / 1.15f) * 0.85f);
                        if (y < 32)
                        {
                            float lx = x < w * 0.5f ? (x - 19f) : ((w - 1 - x) - 19f);
                            float ly = y - 19f;
                            if (lx >= -1f && lx <= 12f && ly >= -1f && ly <= 12f)
                            {
                                float dCurl = Mathf.Abs(Vector2.Distance(new Vector2(lx, ly), new Vector2(5.5f, 5.5f)) - 4.2f);
                                if (dCurl < 1.1f) col = Color.Lerp(col, hairline, 0.78f);
                            }
                        }
                    }

                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateWoodHeaderSprite(int w, int h, int borderX)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            int padBot = 5;
            float cx = (w - 1) * 0.5f;
            float cy = padBot + (h - padBot - 1) * 0.5f;
            float hw = w * 0.5f - 1.5f;
            float hh = (h - padBot) * 0.5f - 1.2f;

            Color outline = new Color32(72, 38, 16, 255);
            Color woodTop = new Color32(174, 114, 66, 255);
            Color woodBot = new Color32(130, 76, 38, 255);
            Color woodRim = new Color32(204, 146, 94, 255);
            Color woodDeep = new Color32(94, 52, 24, 255);
            Color goldAccent = new Color32(232, 184, 108, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float r = dy > 0f ? 14f : 4f;
                    float sd = SdfRoundedBox(dx, dy, hw, hh, r);
                    if (sd > 1.0f)
                    {
                        if (y < padBot + 4 && Mathf.Abs(dx) < hw - 2f)
                        {
                            float sa = Mathf.Clamp01(y / (float)(padBot + 3));
                            px[y * w + x] = new Color32(34, 18, 6, (byte)Mathf.RoundToInt(sa * 78f));
                        }
                        else px[y * w + x] = default;
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;
                    if (sd > -2.5f) col = outline;
                    else
                    {
                        float ny = Mathf.Clamp01((y - padBot) / (float)(h - padBot));
                        float grain = Mathf.Sin(y * 0.58f + Mathf.Sin(x * 0.07f) * 2.4f) * 0.5f + 0.5f;
                        col = Color.Lerp(woodBot, woodTop, ny * 0.65f + grain * 0.35f);
                        if (sd > -5.2f && dy > 0f) col = Color.Lerp(col, woodRim, 0.42f);
                        if (y < padBot + 5) col = Color.Lerp(woodDeep, col, (y - padBot) / 5f);

                        if (y > h - 28)
                        {
                            float lx = x < w * 0.5f ? (x - 8f) : ((w - 1 - x) - 8f);
                            float ly = (h - 1 - y) - 8f;
                            if (lx >= 0f && lx <= 16f && ly >= 0f && ly <= 16f)
                            {
                                float d1 = Mathf.Abs(Vector2.Distance(new Vector2(lx, ly), new Vector2(12f, 12f)) - 10.5f);
                                float d2 = Vector2.Distance(new Vector2(lx, ly), new Vector2(4.5f, 4.5f));
                                if (d1 < 1.3f || d2 < 2.1f) col = Color.Lerp(col, goldAccent, 0.72f);
                            }
                        }
                    }
                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(borderX, 24, borderX, 28));
        }

        private static Sprite CreateRedCloseSquareSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            float c = (s - 1) * 0.5f, hw = s * 0.44f;
            Color outline = new Color32(98, 28, 20, 255);
            Color topCol = new Color32(226, 84, 68, 255);
            Color botCol = new Color32(174, 44, 34, 255);
            Color rimHi = new Color32(246, 134, 118, 255);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c, dy = y - c;
                    float sd = SdfRoundedBox(dx, dy, hw, hw, 10f);
                    if (sd > 1.0f) { px[y * s + x] = default; continue; }
                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col = sd > -2.6f ? outline : (sd > -5.0f && dy > 0f ? rimHi : Color.Lerp(botCol, topCol, Mathf.Clamp01((y - 6f) / (s - 12f))));
                    col.a = alpha;
                    px[y * s + x] = (Color32)col;
                }
            }
            Color32 white = new Color32(255, 250, 245, 255);
            DrawThickSegment(px, s, s, new Vector2(21f, 21f), new Vector2(43f, 43f), 3.3f, white);
            DrawThickSegment(px, s, s, new Vector2(43f, 21f), new Vector2(21f, 43f), 3.3f, white);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateWheatSprigSprite(int w, int h, bool flipRight)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            Color32 stem = new Color32(218, 162, 78, 255);
            Color32 light = new Color32(248, 214, 134, 255);
            Color32 dark = new Color32(204, 148, 66, 255);
            Color32 outline = new Color32(98, 56, 20, 215);

            for (float t = 0f; t <= 1f; t += 0.015f)
            {
                float sx = Mathf.Lerp(68f, 14f, t);
                float sy = Mathf.Lerp(12f, 34f, t) - Mathf.Sin(t * Mathf.PI) * 4.5f;
                DrawAACircle(px, w, h, sx, sy, 1.7f, stem);
            }
            for (int i = 0; i < 4; i++)
            {
                float t = 0.22f + i * 0.21f;
                float bx = Mathf.Lerp(68f, 14f, t);
                float by = Mathf.Lerp(12f, 34f, t) - Mathf.Sin(t * Mathf.PI) * 4.5f;
                DrawKernel(px, w, h, bx - 1.5f, by + 5.8f, 6.4f, 2.9f, 122f, outline, light, dark);
                DrawKernel(px, w, h, bx - 5.8f, by - 3.6f, 6.4f, 2.9f, 188f, outline, light, dark);
            }
            DrawKernel(px, w, h, 11f, 35f, 6.8f, 2.9f, 152f, outline, light, dark);

            if (flipRight) FlipHorizontal(px, w, h);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateRoundedCardSprite(int w, int h, int border, Color32 fill, Color32 rim, bool hasShadow, bool hasInnerCurl)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            int padBot = hasShadow ? 4 : 1;
            float cx = (w - 1) * 0.5f;
            float cy = padBot + (h - padBot - 1) * 0.5f;
            float hw = w * 0.5f - 2f;
            float hh = (h - padBot) * 0.5f - 1.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float sd = SdfRoundedBox(dx, dy, hw, hh, 10f);
                    if (sd > 0.8f)
                    {
                        if (hasShadow)
                        {
                            float sdS = SdfRoundedBox(dx, dy + 2.5f, hw - 1f, hh, 10f);
                            if (sdS < 3.0f && y < cy)
                            {
                                float sa = Mathf.Clamp01(1f - (sdS + 0.5f) / 3.5f);
                                px[y * w + x] = new Color32(58, 36, 16, (byte)Mathf.RoundToInt(sa * sa * 52f));
                            }
                        }
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col = sd > -1.8f ? (Color)rim : (Color)fill;
                    if (hasInnerCurl && sd < -4.0f)
                    {
                        float sdIn = SdfRoundedBox(dx, dy, hw - 5.5f, hh - 5.5f, 6f);
                        if (Mathf.Abs(sdIn) < 0.9f)
                        {
                            col = Color.Lerp(col, rim, 0.45f);
                        }
                    }
                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateDashedSlotSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float hw = w * 0.5f - 2f, hh = h * 0.5f - 2f;

            Color fill = new Color32(246, 237, 219, 240);
            Color dashCol = new Color32(198, 178, 144, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float sd = SdfRoundedBox(dx, dy, hw, hh, 10f);
                    if (sd > 0.8f) { px[y * w + x] = default; continue; }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col = fill;
                    if (sd > -2.2f)
                    {
                        bool horiz = Mathf.Abs(dy) > hh - 10f;
                        bool vert = Mathf.Abs(dx) > hw - 10f;
                        int phase = (horiz && !vert) ? (x / 7) : ((vert && !horiz) ? (y / 7) : ((x + y) / 7));
                        if (phase % 2 == 0) col = dashCol;
                    }
                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateBeveledButtonSprite(int w, int h, int border,
            Color32 topFill, Color32 botFill, Color32 topRim, Color32 botBevel, Color32 outline)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            int padBot = 4;
            float cx = (w - 1) * 0.5f;
            float cy = padBot + (h - padBot - 1) * 0.5f;
            float hw = w * 0.5f - 2f;
            float hh = (h - padBot) * 0.5f - 1.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float sd = SdfRoundedBox(dx, dy, hw, hh, 9.5f);
                    if (sd > 1.0f)
                    {
                        float sdS = SdfRoundedBox(dx, dy + 2.8f, hw - 1f, hh, 9.5f);
                        if (sdS < 2.8f && y < cy)
                        {
                            float sa = Mathf.Clamp01(1f - (sdS + 0.5f) / 3.4f);
                            px[y * w + x] = new Color32(28, 16, 8, (byte)Mathf.RoundToInt(sa * sa * 85f));
                        }
                        else px[y * w + x] = default;
                        continue;
                    }
                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;
                    if (sd > -2.2f) col = outline;
                    else if (sd > -4.4f && dy > 0f) col = topRim;
                    else if (sd > -5.8f && dy < -hh + 7f) col = botBevel;
                    else col = Color.Lerp(botFill, topFill, Mathf.Clamp01((y - padBot) / (float)(h - padBot)));
                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // --- Small UI Utility Icons ---

        private static Sprite CreateClockIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            float c = (s - 1) * 0.5f, r = s * 0.42f;
            Color32 rim = new Color32(106, 72, 42, 255);
            Color32 face = new Color32(248, 240, 222, 255);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d <= r + 0.5f) px[y * s + x] = d > r - 2.6f ? rim : face;
                }
            DrawThickSegment(px, s, s, new Vector2(c, c), new Vector2(c, c + r * 0.55f), 1.6f, rim);
            DrawThickSegment(px, s, s, new Vector2(c, c), new Vector2(c + r * 0.42f, c - r * 0.12f), 1.6f, rim);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCraftArrowIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 white = new Color32(255, 253, 248, 255);
            // Crisp diagonal up-right arrow (↗)
            DrawThickSegment(px, s, s, new Vector2(10f, 10f), new Vector2(30f, 30f), 2.6f, white);
            DrawThickSegment(px, s, s, new Vector2(16f, 30f), new Vector2(30f, 30f), 2.6f, white);
            DrawThickSegment(px, s, s, new Vector2(30f, 16f), new Vector2(30f, 30f), 2.6f, white);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateQueueListIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 ink = new Color32(118, 86, 56, 255);
            for (int row = 0; row < 3; row++)
            {
                float y = 10f + row * 10f;
                DrawAACircle(px, s, s, 9f, y, 2.5f, ink);
                DrawThickSegment(px, s, s, new Vector2(16f, y), new Vector2(33f, y), 2.0f, ink);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateGoldCoinSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            float c = (s - 1) * 0.5f, r = s * 0.43f;
            Color outline = new Color32(118, 72, 16, 255);
            Color rimDark = new Color32(208, 146, 32, 255);
            Color faceHi = new Color32(255, 236, 124, 255);
            Color faceMid = new Color32(246, 198, 64, 255);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c, dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r + 0.8f) continue;
                    Color col = d > r - 2.4f ? outline : (Mathf.Abs(d - (r - 6f)) < 1.2f ? rimDark : Color.Lerp(rimDark, faceMid, Mathf.Clamp01((-dx * 0.4f + dy * 0.6f) / r + 0.5f)));
                    if (Vector2.Distance(new Vector2(dx, dy), new Vector2(-5f, 6f)) < 5.5f && d < r - 3f)
                        col = Color.Lerp(col, faceHi, 0.6f);
                    col.a = Mathf.Clamp01(r + 0.5f - d);
                    px[y * s + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        // --- Bespoke Illustrated Product Icons (64x64) ---

        // emblemKind: 0 = chicken, 1 = cow, 2 = sheep
        private static Sprite CreateFeedSackProductSprite(int s, int emblemKind)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(76, 48, 22, 255);
            Color32 bagLight = new Color32(228, 198, 146, 255);
            Color32 bagMid = new Color32(204, 170, 118, 255);
            Color32 emblem = new Color32(84, 52, 26, 255);

            // Top tied ears
            FillRoundedRect(px, s, s, 14f, 44f, 50f, 56f, 6f, bagMid, outline, 2.2f);
            // Main rectangular plump burlap sack
            FillRoundedRect(px, s, s, 12f, 8f, 52f, 48f, 9f, bagLight, outline, 2.3f);
            // Top crimp line
            DrawThickSegment(px, s, s, new Vector2(18f, 47f), new Vector2(46f, 47f), 1.8f, outline);

            if (emblemKind == 0)
            {
                // Chicken silhouette
                DrawAACircle(px, s, s, 32f, 25f, 8.5f, emblem);
                DrawAACircle(px, s, s, 26f, 34f, 5.2f, emblem);
                DrawThickSegment(px, s, s, new Vector2(36f, 27f), new Vector2(43f, 34f), 3.0f, emblem);
                DrawThickSegment(px, s, s, new Vector2(21f, 34f), new Vector2(18f, 33f), 1.6f, emblem);
            }
            else if (emblemKind == 1)
            {
                // Cow face silhouette
                FillRoundedRect(px, s, s, 23f, 17f, 41f, 35f, 6f, emblem, emblem, 0f);
                DrawThickSegment(px, s, s, new Vector2(17f, 33f), new Vector2(24f, 32f), 2.5f, emblem);
                DrawThickSegment(px, s, s, new Vector2(47f, 33f), new Vector2(40f, 32f), 2.5f, emblem);
                DrawThickSegment(px, s, s, new Vector2(22f, 37f), new Vector2(25f, 34f), 1.8f, emblem);
                DrawThickSegment(px, s, s, new Vector2(42f, 37f), new Vector2(39f, 34f), 1.8f, emblem);
            }
            else
            {
                // Fluffy sheep face silhouette
                DrawAACircle(px, s, s, 32f, 26f, 9.0f, emblem);
                DrawAACircle(px, s, s, 25f, 33f, 5.0f, emblem);
                DrawAACircle(px, s, s, 39f, 33f, 5.0f, emblem);
                DrawAACircle(px, s, s, 32f, 35f, 5.5f, emblem);
                DrawAACircle(px, s, s, 28f, 27f, 1.8f, bagLight);
                DrawAACircle(px, s, s, 36f, 27f, 1.8f, bagLight);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSugarBowlProductSprite(int s, bool isBrown)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(82, 54, 30, 255);
            Color32 bowlCol = isBrown ? new Color32(198, 146, 86, 255) : new Color32(228, 234, 240, 255);
            Color32 bowlShade = isBrown ? new Color32(162, 112, 58, 255) : new Color32(188, 198, 210, 255);
            Color32 sugarFill = isBrown ? new Color32(216, 162, 92, 255) : new Color32(252, 252, 254, 255);
            Color32 cubeCol = isBrown ? new Color32(192, 134, 68, 255) : new Color32(246, 248, 252, 255);

            // Mound of sugar rising from bowl
            for (int y = 30; y <= 50; y++)
            {
                float t = (y - 30f) / 20f;
                int span = Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) * 18f);
                FillBox(px, s, s, 29 - span, y, 29 + span, y, sugarFill);
            }
            // Bowl semicircle
            for (int y = 13; y <= 35; y++)
            {
                float t = (35f - y) / 22f;
                int span = Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * 0.85f)) * 20f);
                Color32 c = y < 22 ? bowlShade : bowlCol;
                FillBox(px, s, s, 29 - span, y, 29 + span, y, c);
            }
            // Sugar cube beside bowl at bottom-right
            FillRoundedRect(px, s, s, 39f, 10f, 54f, 25f, 3f, cubeCol, outline, 2.0f);

            ApplyOuterOutline(px, s, s, outline, 2);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateSyrupBottleProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(84, 48, 20, 255);
            Color32 amberLight = new Color32(236, 152, 46, 255);
            Color32 amberDark = new Color32(186, 98, 22, 255);
            Color32 glass = new Color32(234, 240, 244, 255);
            Color32 cork = new Color32(174, 122, 70, 255);
            Color32 label = new Color32(252, 244, 224, 255);

            // Handle loop ring on right (transparent center)
            for (int y = 33; y <= 49; y++)
                for (int x = 35; x <= 51; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(43f, 41f));
                    if (d >= 3.6f && d <= 6.5f) px[y * s + x] = outline;
                }
            // Bottle neck & cork
            FillRoundedRect(px, s, s, 26f, 40f, 38f, 52f, 2f, glass, outline, 2.0f);
            FillRoundedRect(px, s, s, 27f, 51f, 37f, 58f, 2f, cork, outline, 1.8f);
            // Plump bottle body filled with golden syrup
            FillRoundedRect(px, s, s, 18f, 9f, 46f, 42f, 11f, amberLight, outline, 2.2f);
            FillRoundedRect(px, s, s, 20f, 10f, 44f, 20f, 7f, amberDark, amberDark, 0f);
            // Cream front label + droplet
            FillRoundedRect(px, s, s, 24f, 18f, 40f, 33f, 4f, label, outline, 1.5f);
            DrawAACircle(px, s, s, 32f, 24f, 4.0f, amberDark);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCherryJamJarProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(84, 34, 32, 255);
            Color32 jamRed = new Color32(196, 44, 62, 255);
            Color32 jamDark = new Color32(148, 26, 44, 255);
            Color32 lidCloth = new Color32(226, 74, 78, 255);
            Color32 label = new Color32(252, 244, 228, 255);

            // Jar body
            FillRoundedRect(px, s, s, 16f, 10f, 48f, 44f, 9f, jamRed, outline, 2.2f);
            FillRoundedRect(px, s, s, 18f, 11f, 46f, 21f, 6f, jamDark, jamDark, 0f);
            // Gingham cloth lid
            FillRoundedRect(px, s, s, 15f, 43f, 49f, 54f, 6f, lidCloth, outline, 2.2f);
            // Cream label with twin cherries
            FillRoundedRect(px, s, s, 20f, 18f, 44f, 36f, 4f, label, outline, 1.5f);
            DrawAACircle(px, s, s, 28f, 24f, 3.8f, jamRed);
            DrawAACircle(px, s, s, 36f, 24f, 3.8f, jamRed);
            DrawThickSegment(px, s, s, new Vector2(28f, 27f), new Vector2(32f, 33f), 1.1f, new Color32(66, 126, 46, 255));
            DrawThickSegment(px, s, s, new Vector2(36f, 27f), new Vector2(32f, 33f), 1.1f, new Color32(66, 126, 46, 255));

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateButterBoardProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(84, 52, 24, 255);
            Color32 board = new Color32(188, 134, 78, 255);
            Color32 boardDark = new Color32(146, 96, 48, 255);
            Color32 butterTop = new Color32(254, 238, 152, 255);
            Color32 butterSide = new Color32(242, 210, 96, 255);

            // Wooden cutting board base (isometric slab)
            for (int y = 10; y <= 34; y++)
                for (int x = 8; x <= 56; x++)
                {
                    float d = Mathf.Abs(x - 32f) / 24f + Mathf.Abs(y - 22f) / 11f;
                    if (d <= 1.0f) px[y * s + x] = d > 0.84f ? outline : (y < 20 ? boardDark : board);
                }

            // Butter block sitting on board
            FillRoundedRect(px, s, s, 19f, 22f, 45f, 41f, 4f, butterSide, outline, 2.0f);
            FillRoundedRect(px, s, s, 21f, 32f, 44f, 41f, 3f, butterTop, outline, 1.5f);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCreamBowlProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(82, 74, 66, 255);
            Color32 bowl = new Color32(228, 232, 236, 255);
            Color32 bowlShade = new Color32(190, 198, 206, 255);
            Color32 cream = new Color32(254, 252, 244, 255);
            Color32 spoon = new Color32(174, 184, 194, 255);

            // Silver spoon sticking out top-right
            DrawThickSegment(px, s, s, new Vector2(36f, 38f), new Vector2(52f, 52f), 2.8f, outline);
            DrawThickSegment(px, s, s, new Vector2(36f, 38f), new Vector2(52f, 52f), 1.6f, spoon);
            // Bowl body
            for (int y = 14; y <= 38; y++)
            {
                float t = (38f - y) / 24f;
                int span = Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * 0.85f)) * 21f);
                FillBox(px, s, s, 30 - span, y, 30 + span, y, y < 23 ? bowlShade : bowl);
            }
            // Rich cream swirl on top
            FillRoundedRect(px, s, s, 12f, 33f, 48f, 45f, 8f, cream, outline, 1.8f);
            ApplyOuterOutline(px, s, s, outline, 2);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCheeseBoardProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(84, 52, 24, 255);
            Color32 board = new Color32(182, 126, 70, 255);
            Color32 cheeseTop = new Color32(252, 218, 92, 255);
            Color32 cheeseSide = new Color32(232, 180, 48, 255);
            Color32 hole = new Color32(186, 134, 28, 255);

            for (int y = 10; y <= 33; y++)
                for (int x = 8; x <= 56; x++)
                {
                    float d = Mathf.Abs(x - 32f) / 24f + Mathf.Abs(y - 21f) / 11f;
                    if (d <= 1.0f) px[y * s + x] = d > 0.84f ? outline : board;
                }

            // Cheese wedge front & top
            for (int y = 21; y <= 46; y++)
            {
                float t = (y - 21f) / 25f;
                int xL = Mathf.RoundToInt(Mathf.Lerp(17f, 24f, t));
                int xR = Mathf.RoundToInt(Mathf.Lerp(47f, 40f, t));
                FillBox(px, s, s, xL, y, xR, y, y > 35 ? cheeseTop : cheeseSide);
            }
            DrawAACircle(px, s, s, 27f, 29f, 3.2f, hole);
            DrawAACircle(px, s, s, 38f, 27f, 2.5f, hole);
            DrawAACircle(px, s, s, 33f, 37f, 2.4f, hole);

            ApplyOuterOutline(px, s, s, outline, 2);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateBreadProductSprite(int s, bool isCorn)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(84, 48, 20, 255);
            Color32 crust = isCorn ? new Color32(236, 186, 62, 255) : new Color32(214, 146, 70, 255);
            Color32 score = isCorn ? new Color32(186, 134, 34, 255) : new Color32(158, 94, 38, 255);
            FillRoundedRect(px, s, s, 11f, 16f, 53f, 46f, 15f, crust, outline, 2.2f);
            DrawThickSegment(px, s, s, new Vector2(21f, 36f), new Vector2(28f, 26f), 1.8f, score);
            DrawThickSegment(px, s, s, new Vector2(31f, 38f), new Vector2(38f, 28f), 1.8f, score);
            DrawThickSegment(px, s, s, new Vector2(40f, 36f), new Vector2(46f, 27f), 1.8f, score);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCookieProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(86, 50, 22, 255);
            Color32 dough = new Color32(220, 164, 92, 255);
            Color32 chip = new Color32(78, 44, 20, 255);
            DrawAACircle(px, s, s, 32f, 32f, 21f, dough);
            DrawAACircle(px, s, s, 24f, 38f, 3.2f, chip);
            DrawAACircle(px, s, s, 39f, 36f, 3.0f, chip);
            DrawAACircle(px, s, s, 31f, 26f, 3.4f, chip);
            DrawAACircle(px, s, s, 22f, 25f, 2.5f, chip);
            DrawAACircle(px, s, s, 41f, 24f, 2.8f, chip);
            ApplyOuterOutline(px, s, s, outline, 2);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateApplePieProductSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(84, 48, 22, 255);
            Color32 crust = new Color32(226, 166, 86, 255);
            Color32 filling = new Color32(198, 72, 46, 255);
            Color32 tin = new Color32(174, 182, 190, 255);
            FillRoundedRect(px, s, s, 12f, 16f, 52f, 30f, 6f, tin, outline, 2.0f);
            FillRoundedRect(px, s, s, 10f, 26f, 54f, 44f, 10f, crust, outline, 2.0f);
            FillRoundedRect(px, s, s, 16f, 30f, 48f, 40f, 6f, filling, crust, 1.5f);
            DrawThickSegment(px, s, s, new Vector2(18f, 35f), new Vector2(46f, 35f), 2.0f, crust);
            DrawThickSegment(px, s, s, new Vector2(26f, 30f), new Vector2(26f, 40f), 2.0f, crust);
            DrawThickSegment(px, s, s, new Vector2(38f, 30f), new Vector2(38f, 40f), 2.0f, crust);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        // --- Mini Ingredient Icons (40x40) ---

        private static Sprite CreateMiniGrainSprite(int s, bool isBarley)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(94, 58, 18, 255);
            Color32 light = isBarley ? new Color32(236, 186, 92, 255) : new Color32(252, 214, 96, 255);
            Color32 dark = isBarley ? new Color32(176, 122, 44, 255) : new Color32(204, 148, 42, 255);
            DrawThickSegment(px, s, s, new Vector2(7f, 7f), new Vector2(31f, 31f), 1.5f, outline);
            for (int k = 0; k < 4; k++)
            {
                float t = 0.28f + k * 0.18f;
                float bx = Mathf.Lerp(7f, 31f, t), by = Mathf.Lerp(7f, 31f, t);
                DrawKernel(px, s, s, bx - 3.0f, by + 3.4f, 4.2f, 2.0f, 70f, outline, light, dark);
                DrawKernel(px, s, s, bx + 3.4f, by - 3.0f, 4.2f, 2.0f, 20f, outline, light, dark);
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniCornSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(68, 56, 20, 255);
            Color32 yellow = new Color32(248, 204, 54, 255);
            Color32 leaf = new Color32(92, 164, 58, 255);
            DrawThickSegment(px, s, s, new Vector2(14f, 12f), new Vector2(28f, 30f), 6.2f, yellow);
            DrawThickSegment(px, s, s, new Vector2(10f, 16f), new Vector2(16f, 8f), 3.6f, leaf);
            DrawThickSegment(px, s, s, new Vector2(24f, 12f), new Vector2(15f, 8f), 3.6f, leaf);
            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniSugarcaneSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 86, 30, 255);
            Color32 cane = new Color32(134, 192, 74, 255);
            Color32 node = new Color32(92, 144, 46, 255);
            DrawThickSegment(px, s, s, new Vector2(10f, 8f), new Vector2(29f, 31f), 3.4f, cane);
            DrawThickSegment(px, s, s, new Vector2(14f, 16f), new Vector2(20f, 12f), 1.4f, node);
            DrawThickSegment(px, s, s, new Vector2(20f, 23f), new Vector2(26f, 19f), 1.4f, node);
            DrawThickSegment(px, s, s, new Vector2(17f, 22f), new Vector2(10f, 29f), 2.0f, cane);
            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniCherrySprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(92, 22, 26, 255);
            Color32 red = new Color32(216, 44, 56, 255);
            Color32 stem = new Color32(72, 138, 48, 255);
            DrawThickSegment(px, s, s, new Vector2(13f, 16f), new Vector2(22f, 32f), 1.4f, stem);
            DrawThickSegment(px, s, s, new Vector2(27f, 14f), new Vector2(22f, 32f), 1.4f, stem);
            DrawAACircle(px, s, s, 13f, 14f, 6.2f, red);
            DrawAACircle(px, s, s, 27f, 13f, 6.2f, red);
            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniSugarCubeSprite(int s, bool isBrown)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(118, 126, 138, 255);
            Color32 fill = isBrown ? new Color32(214, 158, 86, 255) : new Color32(246, 250, 255, 255);
            FillRoundedRect(px, s, s, 9f, 9f, 31f, 31f, 4f, fill, outline, 2.0f);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniMilkBottleSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(82, 108, 132, 255);
            Color32 milk = new Color32(248, 252, 255, 255);
            Color32 cap = new Color32(146, 186, 224, 255);
            FillRoundedRect(px, s, s, 12f, 6f, 28f, 26f, 5f, milk, outline, 1.8f);
            FillRoundedRect(px, s, s, 15f, 25f, 25f, 33f, 2f, milk, outline, 1.6f);
            FillRoundedRect(px, s, s, 14f, 31f, 26f, 36f, 2f, cap, outline, 1.4f);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniEggSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(112, 86, 56, 255);
            Color32 egg = new Color32(250, 240, 218, 255);
            DrawAACircle(px, s, s, 20f, 17f, 9.5f, egg);
            DrawAACircle(px, s, s, 20f, 25f, 7.2f, egg);
            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniAppleSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(98, 26, 22, 255);
            Color32 red = new Color32(218, 52, 46, 255);
            Color32 leaf = new Color32(84, 156, 54, 255);
            DrawAACircle(px, s, s, 17f, 18f, 9.0f, red);
            DrawAACircle(px, s, s, 23f, 18f, 9.0f, red);
            DrawThickSegment(px, s, s, new Vector2(20f, 26f), new Vector2(24f, 33f), 1.8f, leaf);
            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        // --- Pixel Helpers ---

        private static void FillBox(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color32 col)
        {
            x0 = Mathf.Clamp(x0, 0, w - 1); x1 = Mathf.Clamp(x1, 0, w - 1);
            y0 = Mathf.Clamp(y0, 0, h - 1); y1 = Mathf.Clamp(y1, 0, h - 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    px[y * w + x] = col;
        }

        private static void FillRoundedRect(Color32[] px, int w, int h,
            float x0, float y0, float x1, float y1, float r, Color32 fill, Color32 outline, float outW)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float hw = (x1 - x0) * 0.5f, hh = (y1 - y0) * 0.5f;
            int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0 - 2)), ix1 = Mathf.Min(w - 1, Mathf.CeilToInt(x1 + 2));
            int iy0 = Mathf.Max(0, Mathf.FloorToInt(y0 - 2)), iy1 = Mathf.Min(h - 1, Mathf.CeilToInt(y1 + 2));
            for (int y = iy0; y <= iy1; y++)
                for (int x = ix0; x <= ix1; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, hw, hh, r);
                    if (sd <= 0.5f) px[y * w + x] = (outW > 0f && sd > -outW) ? outline : fill;
                }
        }

        private static void DrawAACircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1.5f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1.5f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1.5f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1.5f));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float a = Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)));
                    if (a > 0.01f) BlendPixel(px, y * w + x, col, a);
                }
        }

        private static void DrawKernel(Color32[] px, int w, int h,
            float cx, float cy, float rx, float ry, float deg, Color32 outline, Color32 lightCol, Color32 darkCol)
        {
            float rad = -deg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            int pad = Mathf.CeilToInt(Mathf.Max(rx, ry) + 2f);
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - pad)); y <= Mathf.Min(h - 1, Mathf.CeilToInt(cy + pad)); y++)
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - pad)); x <= Mathf.Min(w - 1, Mathf.CeilToInt(cx + pad)); x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float lx = dx * cos - dy * sin;
                    float ly = dx * sin + dy * cos;
                    float d = (lx * lx) / (rx * rx) + (ly * ly) / (ry * ry);
                    if (d <= 1.32f)
                    {
                        Color32 c = d > 0.80f ? outline : (Color32)Color.Lerp(darkCol, lightCol, Mathf.Clamp01(0.55f + (ly / ry) * 0.45f));
                        BlendPixel(px, y * w + x, c, Mathf.Clamp01((1.32f - d) * 5f));
                    }
                }
        }

        private static void DrawThickSegment(Color32[] px, int w, int h, Vector2 a, Vector2 b, float r, Color32 col)
        {
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(1e-5f, Vector2.Dot(ab, ab));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1.5f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1.5f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1.5f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1.5f));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, y) - a, ab) / lenSq);
                    float alpha = Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x, y), a + ab * t));
                    if (alpha > 0.01f) BlendPixel(px, y * w + x, col, alpha);
                }
        }

        private static void ApplyOuterOutline(Color32[] px, int w, int h, Color32 outlineCol, int thickness)
        {
            Color32[] src = (Color32[])px.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a > 30) continue;
                    bool near = false;
                    for (int oy = -thickness; oy <= thickness && !near; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= h) continue;
                        for (int ox = -thickness; ox <= thickness; ox++)
                        {
                            int nx = x + ox;
                            if (nx < 0 || nx >= w) continue;
                            if (ox * ox + oy * oy <= thickness * thickness + 1 && src[ny * w + nx].a > 120)
                            {
                                near = true;
                                break;
                            }
                        }
                    }
                    if (near) px[y * w + x] = outlineCol;
                }
            }
        }

        private static void FlipHorizontal(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w / 2; x++)
                {
                    Color32 tmp = px[row + x];
                    px[row + x] = px[row + (w - 1 - x)];
                    px[row + (w - 1 - x)] = tmp;
                }
            }
        }

        private static void BlendPixel(Color32[] px, int idx, Color32 src, float scale)
        {
            float sa = (src.a / 255f) * scale;
            if (sa <= 0.001f) return;
            Color32 dst = px[idx];
            float da = dst.a / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.001f) return;
            px[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.r * sa + dst.r * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.g * sa + dst.g * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.b * sa + dst.b * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
        }
    }
}
