using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Uses the parchment inventory painting as the window and parks real slots on its buttons.
    /// </summary>
    public static class InventoryScreenLayout
    {
        private const float BoardWidth = 1024f;
        private const float BoardHeight = 764f;

        private static readonly Color GridNormal = new Color32(36, 27, 20, 255);
        private static readonly Color GridHover = new Color32(64, 46, 32, 255);
        private static readonly Color GridSelected = new Color32(96, 68, 40, 255);
        private static readonly Color HotbarNormal = new Color32(89, 52, 33, 255);
        private static readonly Color HotbarHover = new Color32(120, 74, 44, 255);
        private static readonly Color HotbarSelected = new Color32(150, 96, 48, 255);

        private static readonly Rect[] BackpackSlots =
        {
            new Rect(284f, 444f, 72f, 72f), new Rect(361f, 444f, 72f, 72f), new Rect(439f, 444f, 72f, 72f),
            new Rect(516f, 444f, 72f, 72f), new Rect(593f, 444f, 72f, 72f), new Rect(671f, 444f, 72f, 72f),
            new Rect(284f, 523f, 72f, 72f), new Rect(361f, 523f, 72f, 72f), new Rect(439f, 523f, 72f, 72f),
            new Rect(516f, 523f, 72f, 72f), new Rect(593f, 523f, 72f, 72f), new Rect(671f, 523f, 72f, 72f),
        };

        private static readonly Rect[] HotbarSlots =
        {
            new Rect(200f, 652f, 69f, 62f), new Rect(280f, 652f, 69f, 62f), new Rect(359f, 652f, 69f, 62f),
            new Rect(439f, 652f, 69f, 62f), new Rect(519f, 652f, 69f, 62f), new Rect(598f, 652f, 69f, 62f),
            new Rect(677f, 652f, 69f, 62f), new Rect(757f, 652f, 69f, 62f),
        };

        private static readonly Rect[] EquipSlots =
        {
            new Rect(313f, 120f, 70f, 64f),
            new Rect(313f, 193f, 70f, 64f),
            new Rect(313f, 266f, 70f, 65f),
            new Rect(313f, 339f, 70f, 64f),
        };

        private static readonly Rect BagSlot = new Rect(630f, 334f, 73f, 69f);
        private static readonly Rect PageBarRect = new Rect(334f, 603f, 360f, 32f);

        public static void Apply(Transform inventoryRoot, int backpackPage = 0)
        {
            if (inventoryRoot == null) return;

            RectTransform backdrop = FindRect(inventoryRoot, "WindowBackdrop");
            if (backdrop != null) StretchFull(backdrop);

            RectTransform frame = FindRect(inventoryRoot, "WindowBackdrop/MainWoodFrame");
            if (frame == null) return;

            frame.anchorMin = new Vector2(0.5f, 0.5f);
            frame.anchorMax = new Vector2(0.5f, 0.5f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = new Vector2(980f, 980f * BoardHeight / BoardWidth);
            frame.localScale = Vector3.one;

            DisableLayoutDrivers(frame);
            ShowBoardPainting(frame);
            RemoveGeneratedChrome(frame);

            HideChild(frame, "HeaderSign_Canta");
            HideChild(frame, "Tab_Envanter");
            HideChild(frame, "Tab_Ekipman");
            HideChild(frame, "RightDetailParchment");

            ParkInventorySlots(frame);
            ParkHotbarSlots(frame);
            SetBackpackPage(inventoryRoot, backpackPage);
            BuildArtButtons(frame);
            BuildPageSwitcherBar(frame);
            LayoutCornerButton(frame, "CloseButton", 36f);
        }

        public static void SetBackpackPage(Transform inventoryRoot, int page)
        {
            RectTransform frame = FindRect(inventoryRoot, "WindowBackdrop/MainWoodFrame");
            if (frame == null) frame = inventoryRoot as RectTransform;
            if (frame == null) return;

            int safePage = page <= 0 ? 0 : 1;
            for (int i = 0; i < BackpackSlots.Length; i++)
            {
                Transform first = frame.Find("GridSlot_" + (8 + i).ToString("00"));
                Transform second = frame.Find("GridSlot_" + (20 + i).ToString("00"));
                if (first != null) first.gameObject.SetActive(safePage == 0);
                if (second != null) second.gameObject.SetActive(safePage == 1);
            }
        }

        public static void UpdatePageIndicator(Transform inventoryRoot, int page, int page1OccupiedSlots, int page2OccupiedSlots)
        {
            RectTransform frame = FindRect(inventoryRoot, "WindowBackdrop/MainWoodFrame");
            if (frame == null) frame = inventoryRoot as RectTransform;
            if (frame == null) return;

            Transform bar = frame.Find("BackpackPageBar");
            if (bar == null) return;

            Transform lblTr = bar.Find("PageLabel");
            TextMeshProUGUI label = lblTr != null ? lblTr.GetComponent<TextMeshProUGUI>() : null;
            if (label == null) return;

            int safePage = page <= 0 ? 0 : 1;
            int otherOccupied = safePage == 0 ? page2OccupiedSlots : page1OccupiedSlots;
            int otherPageNum = safePage == 0 ? 2 : 1;

            if (otherOccupied > 0)
            {
                label.text = $"Sayfa {safePage + 1} / 2   •   <color=#FFE082>{otherPageNum}. Sayfada {otherOccupied} eşya</color>";
            }
            else
            {
                label.text = $"Çanta Sayfa {safePage + 1} / 2";
            }
        }

        private static void ShowBoardPainting(RectTransform frame)
        {
            Image oldFrame = frame.GetComponent<Image>();
            if (oldFrame != null) oldFrame.enabled = false;

            Transform existing = frame.Find("BoardPainting");
            RectTransform paintRect = existing as RectTransform;
            RawImage raw;
            if (paintRect == null)
            {
                GameObject go = new GameObject("BoardPainting", typeof(RectTransform), typeof(RawImage));
                go.transform.SetParent(frame, false);
                paintRect = go.GetComponent<RectTransform>();
                raw = go.GetComponent<RawImage>();
            }
            else
            {
                raw = paintRect.GetComponent<RawImage>();
            }

            paintRect.SetAsFirstSibling();
            StretchFull(paintRect);
            raw.texture = Resources.Load<Texture2D>("UI/InventoryBoard");
            raw.color = Color.white;
            raw.raycastTarget = true;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);
        }

        private static void RemoveGeneratedChrome(RectTransform frame)
        {
            DestroyChild(frame, "ParchmentFill");
            DestroyChild(frame, "ParchmentTitle");
            DestroyChild(frame, "PortraitChrome");
        }

        private static void ParkInventorySlots(RectTransform frame)
        {
            for (int i = 0; i < 8; i++)
            {
                Transform hotbarCopy = FindDeep(frame, "GridSlot_" + i.ToString("00"));
                if (hotbarCopy != null) hotbarCopy.gameObject.SetActive(false);
            }

            for (int i = 0; i < BackpackSlots.Length; i++)
            {
                PlaceNamedSlot(frame, "GridSlot_" + (8 + i).ToString("00"), BackpackSlots[i], false);
                PlaceNamedSlot(frame, "GridSlot_" + (20 + i).ToString("00"), BackpackSlots[i], false);
            }

            HideChild(frame, "LeftGridParchment");
        }

        private static void ParkHotbarSlots(RectTransform frame)
        {
            for (int i = 0; i < HotbarSlots.Length; i++)
            {
                PlaceNamedSlot(frame, "QuickSlot_" + i.ToString("00"), HotbarSlots[i], true);
            }

            HideChild(frame, "QuickAccessDock");
        }

        private static void PlaceNamedSlot(RectTransform frame, string slotName, Rect boardRect, bool hotbar)
        {
            Transform slot = FindDeep(frame, slotName);
            if (slot is not RectTransform rect) return;

            rect.SetParent(frame, false);
            rect.gameObject.SetActive(true);
            PlaceOnBoard(rect, boardRect);
            rect.SetAsLastSibling();

            InventorySlotUI ui = rect.GetComponent<InventorySlotUI>();
            if (ui == null) return;
            if (hotbar) ui.PrepareBoardHit(HotbarNormal, HotbarHover, HotbarSelected);
            else ui.PrepareBoardHit(GridNormal, GridHover, GridSelected);
        }

        private static void BuildArtButtons(RectTransform frame)
        {
            for (int i = 0; i < EquipSlots.Length; i++)
            {
                Button button = EnsureHitButton(frame, "EquipHit_" + i);
                PlaceOnBoard(button.GetComponent<RectTransform>(), EquipSlots[i]);
                button.onClick.RemoveAllListeners();
            }

            Button bag = EnsureHitButton(frame, "BagHit");
            PlaceOnBoard(bag.GetComponent<RectTransform>(), BagSlot);
            bag.onClick.RemoveAllListeners();
            bag.onClick.AddListener(() =>
            {
                InventoryScreenUI screen = frame.GetComponentInParent<InventoryScreenUI>();
                if (screen != null) screen.ToggleBackpackPage();
            });
        }

        private static void BuildPageSwitcherBar(RectTransform frame)
        {
            Transform existing = frame.Find("BackpackPageBar");
            RectTransform barRt;
            if (existing == null)
            {
                GameObject barGo = new GameObject("BackpackPageBar", typeof(RectTransform), typeof(Image), typeof(Outline));
                barGo.transform.SetParent(frame, false);
                barRt = barGo.GetComponent<RectTransform>();

                Image barBg = barGo.GetComponent<Image>();
                barBg.color = new Color32(58, 36, 20, 238);
                barBg.raycastTarget = true;

                Outline border = barGo.GetComponent<Outline>();
                border.effectColor = new Color32(196, 152, 82, 230);
                border.effectDistance = new Vector2(1.5f, -1.5f);

                TMP_FontAsset font = FindAnyFont(frame);

                Button prevBtn = CreatePageArrowButton(barGo.transform, "PrevPageBtn", "<", true, font);
                Button nextBtn = CreatePageArrowButton(barGo.transform, "NextPageBtn", ">", false, font);

                GameObject centerBtnGo = new GameObject("PageLabel", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Button));
                centerBtnGo.transform.SetParent(barGo.transform, false);
                RectTransform lblRt = centerBtnGo.GetComponent<RectTransform>();
                lblRt.anchorMin = new Vector2(0f, 0f);
                lblRt.anchorMax = new Vector2(1f, 1f);
                lblRt.offsetMin = new Vector2(44f, 0f);
                lblRt.offsetMax = new Vector2(-44f, 0f);

                TextMeshProUGUI tmp = centerBtnGo.GetComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.text = "Çanta Sayfa 1 / 2";
                tmp.fontSize = 13.5f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.richText = true;
                tmp.color = new Color32(246, 232, 204, 255);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.raycastTarget = true;

                Button centerBtn = centerBtnGo.GetComponent<Button>();
                centerBtn.targetGraphic = tmp;
                centerBtn.onClick.AddListener(() =>
                {
                    InventoryScreenUI screen = frame.GetComponentInParent<InventoryScreenUI>();
                    if (screen != null) screen.ToggleBackpackPage();
                });

                prevBtn.onClick.AddListener(() =>
                {
                    InventoryScreenUI screen = frame.GetComponentInParent<InventoryScreenUI>();
                    if (screen != null) screen.ToggleBackpackPage();
                });

                nextBtn.onClick.AddListener(() =>
                {
                    InventoryScreenUI screen = frame.GetComponentInParent<InventoryScreenUI>();
                    if (screen != null) screen.ToggleBackpackPage();
                });
            }
            else
            {
                barRt = existing as RectTransform;
            }

            if (barRt != null)
            {
                PlaceOnBoard(barRt, PageBarRect);
                barRt.SetAsLastSibling();
            }
        }

        private static Button CreatePageArrowButton(Transform parent, string name, string glyph, bool isLeft, TMP_FontAsset font)
        {
            GameObject btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = isLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
            rt.anchorMax = isLeft ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            rt.pivot = isLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            rt.anchoredPosition = isLeft ? new Vector2(3f, 0f) : new Vector2(-3f, 0f);
            rt.sizeDelta = new Vector2(36f, -6f);

            Image bg = btnGo.GetComponent<Image>();
            bg.color = new Color32(126, 82, 42, 255);

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = bg;

            GameObject txtGo = new GameObject("Glyph", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = glyph;
            tmp.fontSize = 16f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color32(255, 238, 196, 255);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btn;
        }

        private static TMP_FontAsset FindAnyFont(Transform root)
        {
            if (root != null)
            {
                TextMeshProUGUI childTmp = root.GetComponentInChildren<TextMeshProUGUI>(true);
                if (childTmp != null && childTmp.font != null) return childTmp.font;
            }
            TextMeshProUGUI anyTmp = Object.FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return anyTmp != null ? anyTmp.font : null;
        }

        private static Button EnsureHitButton(RectTransform frame, string name)
        {
            Transform existing = frame.Find(name);
            if (existing != null) return existing.GetComponent<Button>();

            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(frame, false);
            Image image = go.GetComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0f);
            image.raycastTarget = true;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.16f);
            colors.pressedColor = new Color(1f, 1f, 1f, 0.28f);
            colors.selectedColor = new Color(1f, 1f, 1f, 0.1f);
            colors.disabledColor = new Color(1f, 1f, 1f, 0f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            return button;
        }

        private static void PlaceOnBoard(RectTransform rect, Rect boardRect)
        {
            float x = boardRect.x / BoardWidth;
            float y = 1f - (boardRect.y + boardRect.height) / BoardHeight;
            float w = boardRect.width / BoardWidth;
            float h = boardRect.height / BoardHeight;
            rect.anchorMin = new Vector2(x, y);
            rect.anchorMax = new Vector2(x + w, y + h);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }

        private static void DisableLayoutDrivers(RectTransform frame)
        {
            GridLayoutGroup[] grids = frame.GetComponentsInChildren<GridLayoutGroup>(true);
            for (int i = 0; i < grids.Length; i++) grids[i].enabled = false;

            HorizontalLayoutGroup[] rows = frame.GetComponentsInChildren<HorizontalLayoutGroup>(true);
            for (int i = 0; i < rows.Length; i++) rows[i].enabled = false;

            VerticalLayoutGroup[] columns = frame.GetComponentsInChildren<VerticalLayoutGroup>(true);
            for (int i = 0; i < columns.Length; i++) columns[i].enabled = false;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }

            return null;
        }

        private static void DestroyChild(RectTransform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null) Object.Destroy(child.gameObject);
        }

        private static void HideChild(RectTransform parent, string childName)
        {
            if (parent == null) return;
            Transform child = parent.Find(childName);
            if (child != null) child.gameObject.SetActive(false);
        }

        private static void LayoutCornerButton(RectTransform parent, string childName, float size)
        {
            Transform child = parent.Find(childName);
            if (child is not RectTransform rect) return;

            rect.SetAsLastSibling();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-18f, -16f);
            rect.sizeDelta = new Vector2(size, size);
            rect.localScale = Vector3.one;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private static RectTransform FindRect(Transform root, string path)
        {
            Transform t = string.IsNullOrEmpty(path) ? root : root.Find(path);
            return t as RectTransform;
        }
    }
}
