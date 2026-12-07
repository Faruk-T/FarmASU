using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.Environment
{
    public enum VisitorState
    {
        Arriving = 0,
        WaitingWithOffer = 1,
        Leaving = 2
    }

    /// <summary>
    /// Phase 9 Friendly Village Visitor NPC who walks up to your farm entrance to buy fresh crops
    /// or processed goods directly for 1.40x Gold + XP (Hay Day style!).
    /// </summary>
    public class VillageVisitorNPC : MonoBehaviour, IInteractable
    {
        public string VillagerName { get; private set; }
        public string GreetingLine { get; private set; }
        public string WantedItemId { get; private set; }
        public string WantedDisplayName { get; private set; }
        public int WantedQuantity { get; private set; }
        public int OfferGold { get; private set; }
        public int OfferXP { get; private set; }
        public VisitorState State { get; private set; }

        private Vector3 _spawnPos;
        private Vector3 _waitPos;
        private Transform _visualRoot;
        private Transform _offerMarker;
        private float _walkSpeed = 2.15f;
        private float _bobTime;

        public string InteractionPrompt
        {
            get
            {
                if (State == VisitorState.WaitingWithOffer)
                {
                    return $"{VillagerName} ({WantedQuantity}× {WantedDisplayName} → +{OfferGold}g)";
                }
                return $"{VillagerName} ile Konuş";
            }
        }

        public void Initialize(
            string villagerName,
            string greeting,
            Color tunicColor,
            Color hatColor,
            Vector3 spawnPos,
            Vector3 waitPos,
            string wantedItemId,
            string wantedDisplayName,
            int wantedQty,
            int offerGold,
            int offerXP)
        {
            VillagerName = villagerName;
            GreetingLine = greeting;
            _spawnPos = spawnPos;
            _waitPos = waitPos;
            WantedItemId = wantedItemId;
            WantedDisplayName = wantedDisplayName;
            WantedQuantity = Mathf.Max(1, wantedQty);
            OfferGold = Mathf.Max(15, offerGold);
            OfferXP = Mathf.Max(5, offerXP);
            State = VisitorState.Arriving;

            transform.position = spawnPos;
            BuildCozyVillagerVisual(tunicColor, hatColor);

            BoxCollider trigger = gameObject.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.0f, 0f);
            trigger.size = new Vector3(1.5f, 2.1f, 1.5f);
        }

        private void Update()
        {
            if (State == VisitorState.Arriving)
            {
                MoveToward(_waitPos, onArrived: () =>
                {
                    State = VisitorState.WaitingWithOffer;
                    if (_offerMarker != null) _offerMarker.gameObject.SetActive(true);
                });
            }
            else if (State == VisitorState.Leaving)
            {
                MoveToward(_spawnPos, onArrived: () =>
                {
                    Destroy(gameObject);
                });
            }
            else if (State == VisitorState.WaitingWithOffer)
            {
                // Face gently toward the player while waiting
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    Vector3 look = player.transform.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.05f)
                    {
                        Quaternion target = Quaternion.LookRotation(look.normalized, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * 4f);
                    }
                }

                if (_offerMarker != null)
                {
                    _bobTime += Time.deltaTime;
                    _offerMarker.localPosition = new Vector3(0f, 2.28f + Mathf.Sin(_bobTime * 3.4f) * 0.10f, 0f);
                    _offerMarker.Rotate(0f, 85f * Time.deltaTime, 0f);
                }
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            return State != VisitorState.Leaving;
        }

        public void Interact(GameObject interactor)
        {
            if (State == VisitorState.Arriving)
            {
                ToastNotificationUI.Show($"{VillagerName}: \"Merhaba çiftçi! Bir saniye, yanına geliyorum!\"", ToastType.Info);
                return;
            }

            if (State == VisitorState.WaitingWithOffer)
            {
                VillageVisitorOfferUI ui = VillageVisitorOfferUI.EnsureCreated();
                if (ui != null)
                {
                    ui.OpenForVisitor(this);
                }
            }
        }

        public bool CanPlayerFulfill()
        {
            if (State != VisitorState.WaitingWithOffer) return false;
            if (GameTestMode.UnlimitedResources) return true;
            OrderBoardManager mgr = OrderBoardManager.EnsureInstance();
            return mgr != null && mgr.GetTotalOwnedCount(WantedItemId) >= WantedQuantity;
        }

        public bool TryAcceptSale()
        {
            if (!CanPlayerFulfill())
            {
                ToastNotificationUI.Show($"Yeterli {WantedDisplayName} yok!", ToastType.Warning);
                return false;
            }

            if (!GameTestMode.UnlimitedResources)
            {
                ConsumeWantedItems(WantedItemId, WantedQuantity);
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.AddGold(OfferGold);
            }
            FarmProgressionManager.EnsureInstance()?.AddXP(OfferXP);
            FarmAudioAndVfxFeedback.PlayCoinReward();
            FarmJournalAndAchievementsManager.EnsureInstance()?.RecordVillagerSale(OfferGold);

            ToastNotificationUI.Show(
                $"{VillagerName} çok mutlu oldu! (+{OfferGold}g, +{OfferXP} XP)",
                ToastType.Success);

            SendHome();
            return true;
        }

        public void DeclineOffer()
        {
            ToastNotificationUI.Show($"{VillagerName}: \"Sorun değil, başka zaman uğrarım!\"", ToastType.Info);
            SendHome();
        }

        public void SendHome()
        {
            State = VisitorState.Leaving;
            if (_offerMarker != null) _offerMarker.gameObject.SetActive(false);
        }

        private void ConsumeWantedItems(string itemId, int amount)
        {
            int remaining = amount;
            InventoryController inv = FindAnyObjectByType<InventoryController>(FindObjectsInactive.Include);
            if (inv != null && remaining > 0)
            {
                int take = Mathf.Min(inv.CountItem(itemId), remaining);
                if (take > 0 && inv.RemoveItem(itemId, take)) remaining -= take;
            }

            FarmStorageManager storage = FarmStorageManager.Instance;
            if (storage != null && remaining > 0)
            {
                int takeSilo = Mathf.Min(storage.GetItemCount(FarmStorageKind.Silo, itemId), remaining);
                if (takeSilo > 0) remaining -= storage.TryWithdraw(FarmStorageKind.Silo, itemId, takeSilo);
            }
            if (storage != null && remaining > 0)
            {
                int takeBarn = Mathf.Min(storage.GetItemCount(FarmStorageKind.Barn, itemId), remaining);
                if (takeBarn > 0) remaining -= storage.TryWithdraw(FarmStorageKind.Barn, itemId, takeBarn);
            }
        }

        private void MoveToward(Vector3 targetPos, System.Action onArrived)
        {
            Vector3 curr = transform.position;
            Vector3 flatDelta = new Vector3(targetPos.x - curr.x, 0f, targetPos.z - curr.z);
            float dist = flatDelta.magnitude;

            if (dist <= 0.15f)
            {
                SoilPlotPlacer.SampleGroundPointAndNormal(targetPos, out Vector3 groundedEnd, out _);
                transform.position = groundedEnd;
                if (_visualRoot != null) _visualRoot.localPosition = Vector3.zero;
                onArrived?.Invoke();
                return;
            }

            Vector3 dir = flatDelta / dist;
            Vector3 next = curr + dir * (_walkSpeed * Time.deltaTime);
            SoilPlotPlacer.SampleGroundPointAndNormal(next, out Vector3 grounded, out _);
            transform.position = grounded;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 6f);

            _bobTime += Time.deltaTime * 8.5f;
            if (_visualRoot != null)
            {
                _visualRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_bobTime)) * 0.08f, 0f);
            }
        }

        private void BuildCozyVillagerVisual(Color tunicColor, Color hatColor)
        {
            GameObject vis = new GameObject("VillagerVisual");
            vis.transform.SetParent(transform, false);
            _visualRoot = vis.transform;

            Material skin = MakeMat(new Color32(236, 198, 166, 255));
            Material tunic = MakeMat(tunicColor);
            Material pants = MakeMat(new Color32(72, 62, 54, 255));
            Material hat = MakeMat(hatColor);
            Material goldMarker = MakeMat(new Color32(252, 206, 62, 255));

            // Boots/legs, Torso tunic, Arms, Head & Cozy Hat
            MakePart(vis.transform, PrimitiveType.Capsule, "Legs", new Vector3(0f, 0.42f, 0f), new Vector3(0.42f, 0.42f, 0.36f), pants);
            MakePart(vis.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.02f, 0f), new Vector3(0.56f, 0.46f, 0.44f), tunic);
            MakePart(vis.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.58f, 0f), new Vector3(0.44f, 0.46f, 0.44f), skin);
            MakePart(vis.transform, PrimitiveType.Cylinder, "HatBrim", new Vector3(0f, 1.79f, 0f), new Vector3(0.68f, 0.04f, 0.68f), hat);
            MakePart(vis.transform, PrimitiveType.Cylinder, "HatCrown", new Vector3(0f, 1.92f, 0f), new Vector3(0.40f, 0.14f, 0.40f), hat);

            // Floating golden diamond offer marker above head (visible when waiting with an offer)
            GameObject marker = MakePart(transform, PrimitiveType.Cube, "OfferMarker", new Vector3(0f, 2.28f, 0f), new Vector3(0.24f, 0.24f, 0.24f), goldMarker);
            marker.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            marker.SetActive(false);
            _offerMarker = marker.transform;
        }

        private static GameObject MakePart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Material MakeMat(Color c)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
            return m;
        }
    }

    /// <summary>
    /// Spawns and manages friendly roaming village visitors who stroll up to the farmstead to buy produce.
    /// </summary>
    public class VillageVisitorManager : MonoBehaviour
    {
        public static VillageVisitorManager Instance { get; private set; }

        private const int MaxActiveVisitors = 2;
        private const float RespawnDelaySeconds = 22f;

        private static readonly (string Name, string Greeting, Color Tunic, Color Hat)[] Cast =
        {
            ("Fırıncı Hasan",  "Günaydın komşu! Fırın için taze ürünün var mı?",       new Color32(184, 108, 62, 255), new Color32(236, 224, 198, 255)),
            ("Pazarcı Ayşe",   "Selam çiftçi! Köy pazarına taze mahsul arıyorum.",      new Color32(66, 132, 152, 255), new Color32(216, 174, 82, 255)),
            ("Pastacı Zeynep", "Harika bir tarif deniyorum, bana yardım eder misin?",   new Color32(168, 76, 114, 255), new Color32(240, 210, 140, 255)),
            ("Çiftçi Dede",    "Ellerine sağlık evlat! Çiftlik çok güzel görünüyor.",   new Color32(82, 126, 68, 255),  new Color32(126, 86, 48, 255))
        };

        private static readonly Vector3[] WaitSpots =
        {
            new Vector3(4.6f, 0f, -0.6f),
            new Vector3(2.2f, 0f, -1.6f)
        };

        private readonly VillageVisitorNPC[] _slotVisitors = new VillageVisitorNPC[MaxActiveVisitors];
        private readonly float[] _slotTimers = { 3.5f, 16.0f };
        private int _castCursor;

        public static VillageVisitorManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            VillageVisitorManager existing = FindAnyObjectByType<VillageVisitorManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[VillageVisitorManager]");
            Instance = go.AddComponent<VillageVisitorManager>();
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
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            for (int i = 0; i < MaxActiveVisitors; i++)
            {
                if (_slotVisitors[i] != null) continue;

                _slotTimers[i] -= Time.deltaTime;
                if (_slotTimers[i] <= 0f)
                {
                    _slotVisitors[i] = SpawnVisitorForSlot(i);
                    _slotTimers[i] = RespawnDelaySeconds;
                }
            }
        }

        public VillageVisitorNPC SpawnVisitorForSlot(int slotIndex)
        {
            int idx = Mathf.Clamp(slotIndex, 0, WaitSpots.Length - 1);
            var person = Cast[_castCursor++ % Cast.Length];

            // Pick a level-appropriate item to buy
            int level = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            (string itemId, string dispName, int unitVal, int minQ, int maxQ) offer = PickOfferForLevel(level);
            int qty = UnityEngine.Random.Range(offer.minQ, offer.maxQ + 1);
            int gold = Mathf.Max(22, Mathf.RoundToInt(offer.unitVal * qty * 1.40f));
            int xp = Mathf.Max(8, Mathf.RoundToInt(qty * 4 + offer.unitVal * 0.15f));

            Vector3 spawnPos = new Vector3(16.5f + idx * 2.5f, 0f, -12.0f + idx * 3.0f);
            SoilPlotPlacer.SampleGroundPointAndNormal(spawnPos, out spawnPos, out _);
            Vector3 waitPos = WaitSpots[idx];
            SoilPlotPlacer.SampleGroundPointAndNormal(waitPos, out waitPos, out _);

            GameObject go = new GameObject($"VillageVisitor_{person.Name}");
            go.transform.SetParent(transform, false);
            VillageVisitorNPC npc = go.AddComponent<VillageVisitorNPC>();
            npc.Initialize(
                person.Name,
                person.Greeting,
                person.Tunic,
                person.Hat,
                spawnPos,
                waitPos,
                offer.itemId,
                offer.dispName,
                qty,
                gold,
                xp);
            return npc;
        }

        private static (string, string, int, int, int) PickOfferForLevel(int level)
        {
            List<(string, string, int, int, int)> pool = new List<(string, string, int, int, int)>
            {
                ("wheat", "Buğday", 14, 2, 4),
                ("barley", "Arpa", 16, 2, 3)
            };

            if (level >= 2)
            {
                pool.Add(("corn", "Mısır", 22, 2, 3));
                pool.Add(("egg", "Yumurta", 24, 2, 3));
                pool.Add(("bread", "Ekmek", 34, 1, 2));
                pool.Add(("apple", "Elma", 22, 2, 3));
                pool.Add(("apple_pie", "Elmalı Turta", 118, 1, 1));
            }
            if (level >= 3)
            {
                pool.Add(("tomato", "Domates", 28, 2, 3));
                pool.Add(("cow_milk", "İnek Sütü", 38, 1, 2));
                pool.Add(("cream", "Krema", 60, 1, 2));
                pool.Add(("cherry", "Kiraz", 30, 2, 3));
                pool.Add(("cherry_jam", "Kiraz Reçeli", 150, 1, 1));
            }
            if (level >= 4)
            {
                pool.Add(("cheese", "Peynir", 148, 1, 1));
                pool.Add(("butter", "Tereyağı", 102, 1, 2));
                pool.Add(("cookie", "Kurabiye", 105, 1, 2));
            }

            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }
    }

    /// <summary>
    /// Compact Cozy Rustic offer dialog when pressing [E] on a waiting Village Visitor NPC.
    /// </summary>
    public class VillageVisitorOfferUI : MonoBehaviour, IModalUI
    {
        public static VillageVisitorOfferUI Instance { get; private set; }

        private GameObject _modalRoot;
        private TextMeshProUGUI _nameText;
        private TextMeshProUGUI _greetingText;
        private TextMeshProUGUI _offerText;
        private Button _sellButton;
        private Image _sellBg;
        private TextMeshProUGUI _sellLabel;

        private VillageVisitorNPC _activeVisitor;
        private bool _isOpen;

        public string WindowId => "VillageVisitorOfferUI";
        public bool IsOpen => _isOpen;

        public static VillageVisitorOfferUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            VillageVisitorOfferUI existing = FindAnyObjectByType<VillageVisitorOfferUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ClockAndGoldHUD.Instance != null
                ? ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>()
                : FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude);
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("VillageVisitorOfferUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<VillageVisitorOfferUI>();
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
            BuildUI();
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void OpenForVisitor(VillageVisitorNPC visitor)
        {
            if (visitor == null) return;
            _activeVisitor = visitor;
            RefreshDialog();

            if (UIManager.Instance != null) UIManager.Instance.OpenModal(this);
            else Open();
        }

        public void Open()
        {
            _isOpen = true;
            if (_modalRoot != null)
            {
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);
            }
        }

        public void Close()
        {
            _isOpen = false;
            _activeVisitor = null;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void RefreshDialog()
        {
            if (_activeVisitor == null) return;

            int owned = OrderBoardManager.EnsureInstance().GetTotalOwnedCount(_activeVisitor.WantedItemId);
            bool canSell = _activeVisitor.CanPlayerFulfill();

            if (_nameText != null) _nameText.text = _activeVisitor.VillagerName;
            if (_greetingText != null) _greetingText.text = $"\"{_activeVisitor.GreetingLine}\"";
            if (_offerText != null)
            {
                string stockHex = canSell ? "#2C6B2F" : "#9E2A22";
                _offerText.text =
                    $"İstediği Ürün:  <b>{_activeVisitor.WantedQuantity}× {_activeVisitor.WantedDisplayName}</b>\n" +
                    $"<color={stockHex}>Elindeki Toplam Stok: {owned}/{_activeVisitor.WantedQuantity}</color>\n\n" +
                    $"<b>Teklif:  +{_activeVisitor.OfferGold}g   •   +{_activeVisitor.OfferXP} XP</b>";
            }

            if (_sellButton != null) _sellButton.interactable = canSell;
            if (_sellBg != null) _sellBg.color = canSell ? new Color32(62, 138, 58, 255) : new Color32(138, 126, 108, 235);
            if (_sellLabel != null) _sellLabel.text = canSell ? $"SAT (+{_activeVisitor.OfferGold}g)" : "EKSİK ÜRÜN";
        }

        private void BuildUI()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            TMP_FontAsset font = refTmp != null ? refTmp.font : TMP_Settings.defaultFontAsset;

            _modalRoot = new GameObject("VisitorOfferModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            RectTransform bgRt = _modalRoot.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _modalRoot.GetComponent<Image>().color = new Color32(14, 10, 7, 168);

            GameObject card = new GameObject("OfferCard", typeof(RectTransform), typeof(Image), typeof(Outline));
            card.transform.SetParent(_modalRoot.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(470f, 300f);
            card.GetComponent<Image>().color = new Color32(248, 236, 206, 255);
            Outline outline = card.GetComponent<Outline>();
            outline.effectColor = new Color32(232, 184, 82, 255);
            outline.effectDistance = new Vector2(3f, -3f);

            // Header bar
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(card.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = Vector2.zero;
            hRt.sizeDelta = new Vector2(0f, 44f);
            header.GetComponent<Image>().color = new Color32(84, 52, 26, 255);

            _nameText = MakeText(header.transform, "Name", font, 20f, FontStyles.Bold, new Color32(252, 224, 134, 255), TextAlignmentOptions.Center);
            Stretch(_nameText.rectTransform, 10f, 0f, 10f, 0f);

            _greetingText = MakeText(card.transform, "Greeting", font, 14.5f, FontStyles.Italic, new Color32(96, 64, 34, 255), TextAlignmentOptions.Center);
            _greetingText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform gRt = _greetingText.rectTransform;
            gRt.anchorMin = new Vector2(0f, 1f);
            gRt.anchorMax = new Vector2(1f, 1f);
            gRt.pivot = new Vector2(0.5f, 1f);
            gRt.anchoredPosition = new Vector2(0f, -54f);
            gRt.sizeDelta = new Vector2(-36f, 42f);

            _offerText = MakeText(card.transform, "OfferDetails", font, 16f, FontStyles.Normal, new Color32(52, 32, 16, 255), TextAlignmentOptions.Center);
            _offerText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform oRt = _offerText.rectTransform;
            oRt.anchorMin = new Vector2(0f, 1f);
            oRt.anchorMax = new Vector2(1f, 1f);
            oRt.pivot = new Vector2(0.5f, 1f);
            oRt.anchoredPosition = new Vector2(0f, -106f);
            oRt.sizeDelta = new Vector2(-36f, 108f);

            // Buttons row
            _sellButton = MakeBtn(card.transform, "SellBtn", "SAT", font, 15.5f, new Color32(62, 138, 58, 255), out _sellBg, out _sellLabel);
            RectTransform sRt = _sellButton.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.52f, 0f);
            sRt.pivot = new Vector2(0f, 0f);
            sRt.anchoredPosition = new Vector2(18f, 18f);
            sRt.sizeDelta = new Vector2(-24f, 44f);
            _sellButton.onClick.AddListener(() =>
            {
                if (_activeVisitor != null && _activeVisitor.TryAcceptSale())
                {
                    if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                    else Close();
                }
            });

            Button declineBtn = MakeBtn(card.transform, "DeclineBtn", "ÜZGÜNÜM, YOK", font, 14f, new Color32(156, 62, 46, 255), out _, out _);
            RectTransform dRt = declineBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.52f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.anchoredPosition = new Vector2(6f, 18f);
            dRt.sizeDelta = new Vector2(-24f, 44f);
            declineBtn.onClick.AddListener(() =>
            {
                _activeVisitor?.DeclineOffer();
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });
        }

        private static Button MakeBtn(Transform parent, string name, string label, TMP_FontAsset font, float size, Color bgColor, out Image bgImg, out TextMeshProUGUI tmp)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.color = bgColor;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            tmp = MakeText(go.transform, "Label", font, size, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(tmp.rectTransform, 6f, 2f, 6f, 2f);
            tmp.text = label;
            return btn;
        }

        private static TextMeshProUGUI MakeText(Transform parent, string name, TMP_FontAsset font, float size, FontStyles style, Color col, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }
    }
}
