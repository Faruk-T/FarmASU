using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Phase 3 Farm Truck Bulk Cargo & Valley Shipping Depot ("Kamyonet Kasası & Vadi Sevkiyat İskelesi"):
    /// - Lets the player load up to 40 sellable farm goods from Inventory/Silo/Barn into the repaired Farm Truck bed
    ///   with visible 3D wooden crates filling the rear flatbed!
    /// - Spawns a 3D Shipping & Export Depot at the South-East valley road (+46, -44) offering a massive
    ///   +35% Bulk Delivery Bonus on top of daily seasonal market prices + bonus XP!
    /// </summary>
    public class TruckCargoDeliveryController : MonoBehaviour
    {
        public static TruckCargoDeliveryController Instance { get; private set; }

        public const int MaxCargoItems = 40;
        public const float BulkDeliveryBonusMultiplier = 1.35f; // +35% profit bonus for hauling by truck!
        public const float DepotDeliveryRadius = 11.5f;
        public static readonly Vector3 DepotWorldXZ = new Vector3(46f, 0f, -44f);

        private readonly Dictionary<string, int> _cargoItems = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private Transform _depotRoot;
        private FarmTruckVehicleController _attachedTruck;
        private readonly List<GameObject> _bedCrateVisuals = new List<GameObject>();
        private float _nextTruckBindCheck;

        public Vector3 DepotPosition => _depotRoot != null ? _depotRoot.position : DepotWorldXZ;
        public IReadOnlyDictionary<string, int> CargoItems => _cargoItems;

        public int TotalCargoCount
        {
            get
            {
                int total = 0;
                foreach (var kv in _cargoItems)
                {
                    if (kv.Value > 0) total += kv.Value;
                }
                return total;
            }
        }

        public event Action OnCargoChanged;

        public static TruckCargoDeliveryController EnsureInstance()
        {
            if (Instance != null) return Instance;
            TruckCargoDeliveryController existing = FindAnyObjectByType<TruckCargoDeliveryController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[TruckCargoDeliveryController]");
            Instance = go.AddComponent<TruckCargoDeliveryController>();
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

        private void Start()
        {
            if (!Application.isPlaying) return;
            BuildShippingDepot();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (Time.unscaledTime >= _nextTruckBindCheck)
            {
                _nextTruckBindCheck = Time.unscaledTime + 1.0f;
                TryBindTailgateToActiveTruck();
            }

            // Quick [K] hotkey to open Truck Cargo UI while near or driving the repaired truck
            if (Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame)
            {
                if (UIManager.Instance == null || !UIManager.Instance.IsAnyModalOpen)
                {
                    if (IsPlayerNearTruckOrDepot())
                    {
                        OpenDeliveryModal(isAtDepot: IsTruckOrPlayerAtDepot());
                    }
                }
            }
        }

        public bool IsTruckAtDepot()
        {
            FarmTruckVehicleController truck = FarmTruckVehicleController.ActiveTruck;
            if (truck == null) return false;
            Vector3 diff = truck.transform.position - DepotPosition;
            diff.y = 0f;
            return diff.sqrMagnitude <= DepotDeliveryRadius * DepotDeliveryRadius;
        }

        public bool IsTruckOrPlayerAtDepot()
        {
            if (IsTruckAtDepot()) return true;
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return false;
            Vector3 diff = pc.transform.position - DepotPosition;
            diff.y = 0f;
            return diff.sqrMagnitude <= DepotDeliveryRadius * DepotDeliveryRadius;
        }

        private bool IsPlayerNearTruckOrDepot()
        {
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck) return true;
            if (IsTruckOrPlayerAtDepot()) return true;
            FarmTruckVehicleController truck = FarmTruckVehicleController.ActiveTruck;
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (truck == null || pc == null) return false;
            Vector3 diff = pc.transform.position - truck.transform.position;
            diff.y = 0f;
            return diff.sqrMagnitude <= 7.5f * 7.5f;
        }

        public static void OpenDeliveryModal(bool isAtDepot)
        {
            TruckDeliveryUI ui = TruckDeliveryUI.EnsureCreated();
            if (ui == null) return;
            ui.SetDepotContext(isAtDepot);
            if (UIManager.Instance != null) UIManager.Instance.OpenModal(ui);
            else ui.Open();
        }

        // =========================================================================
        // CARGO LOADING, UNLOADING & BULK DELIVERY PAYOUT
        // =========================================================================

        public bool TryLoadFromPlayerSources(string itemId, int requestedQty, out int loadedQty)
        {
            loadedQty = 0;
            if (string.IsNullOrEmpty(itemId) || requestedQty <= 0) return false;

            int free = Mathf.Max(0, MaxCargoItems - TotalCargoCount);
            if (free <= 0)
            {
                ToastNotificationUI.Show($"Kamyonet kasası dolu! ({MaxCargoItems}/{MaxCargoItems})", ToastType.Warning);
                return false;
            }

            int toTake = Mathf.Min(requestedQty, free);
            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;

            int remaining = toTake;
            if (inv != null && remaining > 0)
            {
                int inBag = Mathf.Min(remaining, inv.CountItem(itemId));
                if (inBag > 0 && inv.RemoveItem(itemId, inBag))
                {
                    remaining -= inBag;
                }
            }
            if (storage != null && remaining > 0)
            {
                int fromSilo = storage.TryWithdraw(FarmStorageKind.Silo, itemId, remaining);
                remaining -= fromSilo;
            }
            if (storage != null && remaining > 0)
            {
                int fromBarn = storage.TryWithdraw(FarmStorageKind.Barn, itemId, remaining);
                remaining -= fromBarn;
            }

            loadedQty = toTake - remaining;
            if (loadedQty <= 0) return false;

            _cargoItems[itemId] = (_cargoItems.TryGetValue(itemId, out int cur) ? cur : 0) + loadedQty;
            RefreshBedCrateVisuals();
            OnCargoChanged?.Invoke();
            return true;
        }

        public bool TryUnloadToPlayer(string itemId, int requestedQty)
        {
            if (string.IsNullOrEmpty(itemId) || requestedQty <= 0) return false;
            if (!_cargoItems.TryGetValue(itemId, out int have) || have <= 0) return false;

            int toReturn = Mathf.Min(have, requestedQty);
            ItemDatabase db = FruitTreeCatalog.ResolveItemDatabase();
            ItemDefinition def = db != null ? db.GetItem(itemId) : null;
            if (def == null) return false;

            int rem = toReturn;
            InventoryController inv = FindAnyObjectByType<InventoryController>();
            if (inv != null) rem = inv.TryAddItem(def, rem);

            FarmStorageManager storage = FarmStorageManager.Instance;
            if (rem > 0 && storage != null)
            {
                FarmStorageKind kind = (def.Category == ItemCategory.Crop || def.Category == ItemCategory.Seed)
                    ? FarmStorageKind.Silo
                    : FarmStorageKind.Barn;
                rem = storage.TryDeposit(kind, itemId, rem);
            }

            int returned = toReturn - rem;
            if (returned <= 0)
            {
                ToastNotificationUI.Show("Çanta ve depolar dolu! Kasa boşaltılamadı.", ToastType.Warning);
                return false;
            }

            int left = have - returned;
            if (left <= 0) _cargoItems.Remove(itemId);
            else _cargoItems[itemId] = left;

            RefreshBedCrateVisuals();
            OnCargoChanged?.Invoke();
            return true;
        }

        public int CalculateCargoExportTotalGold(out int baseMarketTotal)
        {
            baseMarketTotal = 0;
            ItemDatabase db = FruitTreeCatalog.ResolveItemDatabase();
            if (db == null) return 0;

            foreach (var kv in _cargoItems)
            {
                if (kv.Value <= 0) continue;
                ItemDefinition def = db.GetItem(kv.Key);
                if (def == null || def.SellPrice <= 0) continue;
                int unitPrice = MarketEconomyManager.GetDynamicSellPrice(def);
                baseMarketTotal += unitPrice * kv.Value;
            }

            return Mathf.RoundToInt(baseMarketTotal * BulkDeliveryBonusMultiplier);
        }

        public bool TryDeliverAllCargoAtDepot(out int paidGold, out int earnedXp, out int deliveredUnits)
        {
            paidGold = 0;
            earnedXp = 0;
            deliveredUnits = TotalCargoCount;

            if (deliveredUnits <= 0)
            {
                ToastNotificationUI.Show("Kamyonet kasası boş! Önce kasa yüklemelisin.", ToastType.Warning);
                return false;
            }

            if (!IsTruckAtDepot() && !GameTestMode.UnlimitedResources)
            {
                ToastNotificationUI.Show("Toplu teslimat için Kamyoneti Sevkiyat İskelesi'nin yeşil alanına park et!", ToastType.Warning);
                return false;
            }

            paidGold = CalculateCargoExportTotalGold(out _);
            earnedXp = Mathf.Max(8, paidGold / 15);

            _cargoItems.Clear();
            RefreshBedCrateVisuals();

            if (ClockAndGoldHUD.Instance != null && paidGold > 0)
            {
                ClockAndGoldHUD.Instance.AddGold(paidGold);
            }
            FarmProgressionManager.EnsureInstance()?.AddXP(earnedXp);
            FarmAudioAndVfxFeedback.PlayCoinReward();

            OnCargoChanged?.Invoke();
            ToastNotificationUI.Show(
                $"Sevkiyat Teslim Edildi! {deliveredUnits} ürün (+%35 Kamyonet Bonusu) → +{paidGold}$ · +{earnedXp} XP!",
                ToastType.Success);
            return true;
        }

        public InventorySlotSaveData[] ExportCargoSaveData()
        {
            List<InventorySlotSaveData> list = new List<InventorySlotSaveData>(_cargoItems.Count);
            foreach (var kv in _cargoItems)
            {
                if (!string.IsNullOrEmpty(kv.Key) && kv.Value > 0)
                {
                    list.Add(new InventorySlotSaveData(kv.Key, kv.Value));
                }
            }
            return list.ToArray();
        }

        public void LoadCargoSaveData(InventorySlotSaveData[] saved)
        {
            _cargoItems.Clear();
            if (saved != null)
            {
                for (int i = 0; i < saved.Length; i++)
                {
                    if (saved[i] != null && !string.IsNullOrEmpty(saved[i].ItemId) && saved[i].Quantity > 0)
                    {
                        _cargoItems[saved[i].ItemId] = saved[i].Quantity;
                    }
                }
            }
            RefreshBedCrateVisuals();
            OnCargoChanged?.Invoke();
        }

        public void ResetForNewGame()
        {
            _cargoItems.Clear();
            RefreshBedCrateVisuals();
            OnCargoChanged?.Invoke();
        }

        // =========================================================================
        // TRUCK REAR BED TAILGATE TRIGGER & 3D VISUAL CARGO CRATES
        // =========================================================================

        private void TryBindTailgateToActiveTruck()
        {
            FarmTruckVehicleController truck = FarmTruckVehicleController.ActiveTruck;
            if (truck == null || truck == _attachedTruck) return;
            _attachedTruck = truck;
            _bedCrateVisuals.Clear();

            // Rear tailgate interaction trigger (distinct from cab door so driving stays effortless!)
            Transform existingTailgate = truck.transform.Find("TruckCargoTailgateTrigger");
            if (existingTailgate == null)
            {
                GameObject trigGo = new GameObject("TruckCargoTailgateTrigger");
                trigGo.transform.SetParent(truck.transform, false);
                trigGo.transform.localPosition = new Vector3(0f, 1.0f, -2.55f);
                BoxCollider col = trigGo.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = new Vector3(2.15f, 1.85f, 1.45f);
                trigGo.AddComponent<TruckCargoTailgateInteractable>();
            }

            // Spawn 6 visual cargo crates inside the truck flatbed (activated dynamically as cargo count grows)
            Transform bedRoot = truck.transform.Find("TruckBedCargoCrates");
            if (bedRoot == null)
            {
                GameObject rootGo = new GameObject("TruckBedCargoCrates");
                rootGo.transform.SetParent(truck.transform, false);
                rootGo.transform.localPosition = Vector3.zero;
                bedRoot = rootGo.transform;

                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material crateWood = new Material(sh) { color = new Color(0.62f, 0.42f, 0.20f, 1f) };
                Material strapMat = new Material(sh) { color = new Color(0.30f, 0.19f, 0.09f, 1f) };

                Vector3[] cratePositions =
                {
                    new Vector3(-0.42f, 1.12f, -1.05f),
                    new Vector3( 0.42f, 1.12f, -1.05f),
                    new Vector3(-0.42f, 1.12f, -1.78f),
                    new Vector3( 0.42f, 1.12f, -1.78f),
                    new Vector3(-0.22f, 1.66f, -1.35f),
                    new Vector3( 0.34f, 1.66f, -1.48f)
                };

                for (int i = 0; i < cratePositions.Length; i++)
                {
                    GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    crate.name = $"BedCrate_{i}";
                    Destroy(crate.GetComponent<Collider>());
                    crate.transform.SetParent(bedRoot, false);
                    crate.transform.localPosition = cratePositions[i];
                    crate.transform.localScale = new Vector3(0.66f, 0.50f, 0.62f);
                    crate.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 4f : -6f), 0f);
                    Renderer r = crate.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.sharedMaterial = crateWood;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(band.GetComponent<Collider>());
                    band.transform.SetParent(crate.transform, false);
                    band.transform.localPosition = Vector3.zero;
                    band.transform.localScale = new Vector3(1.03f, 0.22f, 1.03f);
                    Renderer br = band.GetComponent<Renderer>();
                    if (br != null)
                    {
                        br.sharedMaterial = strapMat;
                        br.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    crate.SetActive(false);
                    _bedCrateVisuals.Add(crate);
                }
            }

            RefreshBedCrateVisuals();
        }

        private void RefreshBedCrateVisuals()
        {
            int count = TotalCargoCount;
            int visibleCrates = count <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(count / 6.5f), 1, _bedCrateVisuals.Count);
            for (int i = 0; i < _bedCrateVisuals.Count; i++)
            {
                if (_bedCrateVisuals[i] != null)
                {
                    _bedCrateVisuals[i].SetActive(i < visibleCrates);
                }
            }
        }

        // =========================================================================
        // 3D VALLEY SHIPPING & EXPORT DEPOT (+46, -44)
        // =========================================================================

        private void BuildShippingDepot()
        {
            SoilPlotPlacer.SampleGroundPointAndNormal(new Vector3(DepotWorldXZ.x, 30f, DepotWorldXZ.z), out Vector3 grounded, out _);
            GameObject root = new GameObject("ValleyShippingDepot_3D");
            root.transform.SetParent(transform, false);
            root.transform.position = grounded;
            root.transform.rotation = Quaternion.Euler(0f, -45f, 0f);
            _depotRoot = root.transform;

            InteractiveGrassSystem.RegisterStaticGrassExclusion(grounded, 8.5f);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodDark = MakeMat(sh, new Color(0.28f, 0.17f, 0.09f, 1f), 0.16f);
            Material woodWarm = MakeMat(sh, new Color(0.56f, 0.36f, 0.18f, 1f), 0.18f);
            Material roofMat  = MakeMat(sh, new Color(0.22f, 0.36f, 0.28f, 1f), 0.16f);
            Material stoneMat = MakeMat(sh, new Color(0.50f, 0.49f, 0.46f, 1f), 0.14f);
            Material bayMat   = MakeMat(sh, new Color(0.24f, 0.72f, 0.34f, 1f), 0.25f);
            Material glowMat  = MakeMat(sh, new Color(1.0f, 0.86f, 0.46f, 1f), 0.35f);
            if (glowMat.HasProperty("_EmissionColor"))
            {
                glowMat.EnableKeyword("_EMISSION");
                glowMat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.34f) * 1.6f);
            }

            // 1. Stone dock foundation + bright emerald-gold Truck Parking Bay markings
            MakeDepotPart(root.transform, PrimitiveType.Cube, "DockFloor", new Vector3(0f, 0.06f, 0f), new Vector3(11.5f, 0.12f, 8.2f), stoneMat, solid: false);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "BayLineL", new Vector3(-2.6f, 0.13f, 2.2f), new Vector3(0.22f, 0.04f, 5.2f), bayMat, solid: false);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "BayLineR", new Vector3( 2.6f, 0.13f, 2.2f), new Vector3(0.22f, 0.04f, 5.2f), bayMat, solid: false);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "BayLineF", new Vector3(0f, 0.13f, -0.35f), new Vector3(5.4f, 0.04f, 0.22f), bayMat, solid: false);

            // 2. Timber loading canopy & warehouse shelter behind parking bay
            MakeDepotPart(root.transform, PrimitiveType.Cube, "BackPlatform", new Vector3(0f, 0.45f, -2.55f), new Vector3(9.6f, 0.80f, 3.0f), woodWarm, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "PostL", new Vector3(-4.4f, 2.2f, -3.7f), new Vector3(0.30f, 4.4f, 0.30f), woodDark, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "PostR", new Vector3( 4.4f, 2.2f, -3.7f), new Vector3(0.30f, 4.4f, 0.30f), woodDark, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "PostFL", new Vector3(-4.4f, 2.1f, -1.2f), new Vector3(0.26f, 4.2f, 0.26f), woodDark, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "PostFR", new Vector3( 4.4f, 2.1f, -1.2f), new Vector3(0.26f, 4.2f, 0.26f), woodDark, solid: true);
            Transform roof = MakeDepotPart(root.transform, PrimitiveType.Cube, "CanopyRoof", new Vector3(0f, 4.35f, -2.45f), new Vector3(10.4f, 0.22f, 3.9f), roofMat, solid: false);
            roof.localRotation = Quaternion.Euler(8f, 0f, 0f);

            // 3. Stacked wooden export crates & glowing dock lanterns
            MakeDepotPart(root.transform, PrimitiveType.Cube, "DockCrateA", new Vector3(-3.1f, 1.25f, -2.6f), new Vector3(1.1f, 0.88f, 1.0f), woodWarm, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "DockCrateB", new Vector3(-2.1f, 1.20f, -2.9f), new Vector3(0.95f, 0.78f, 0.95f), woodDark, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "DockCrateC", new Vector3( 3.0f, 1.25f, -2.5f), new Vector3(1.1f, 0.88f, 1.0f), woodWarm, solid: true);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "LanternL", new Vector3(-4.4f, 3.55f, -0.95f), new Vector3(0.32f, 0.42f, 0.32f), glowMat, solid: false);
            MakeDepotPart(root.transform, PrimitiveType.Cube, "LanternR", new Vector3( 4.4f, 3.55f, -0.95f), new Vector3(0.32f, 0.42f, 0.32f), glowMat, solid: false);

            // 4. Overhead "VADİ SEVKİYAT İSKELESİ (+%35 BONUS)" Signboard
            MakeDepotPart(root.transform, PrimitiveType.Cube, "SignBoard", new Vector3(0f, 3.72f, -1.10f), new Vector3(5.8f, 0.88f, 0.14f), woodDark, solid: false);
            GameObject signTxtGo = new GameObject("DepotSignText");
            signTxtGo.transform.SetParent(root.transform, false);
            signTxtGo.transform.localPosition = new Vector3(0f, 3.72f, -1.00f);
            signTxtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMeshPro tmp = signTxtGo.AddComponent<TextMeshPro>();
            tmp.text = "SEVKİYAT İSKELESİ  •  +%35 BONUS";
            tmp.fontSize = 3.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1.0f, 0.92f, 0.64f, 1f);
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color(0.14f, 0.08f, 0.03f, 1f);
            tmp.rectTransform.sizeDelta = new Vector2(5.6f, 0.80f);

            // 5. Delivery Desk Interactable Trigger
            GameObject deskGo = new GameObject("ShippingDeskInteract");
            deskGo.transform.SetParent(root.transform, false);
            deskGo.transform.localPosition = new Vector3(0f, 0.95f, -0.85f);
            BoxCollider trig = deskGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(6.2f, 2.6f, 4.8f);
            deskGo.AddComponent<ShippingDepotInteractable>();
        }

        private static Transform MakeDepotPart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!solid)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                if (!solid) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go.transform;
        }

        private static Material MakeMat(Shader sh, Color col, float smoothness)
        {
            Material m = new Material(sh);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }

    public class TruckCargoTailgateInteractable : MonoBehaviour, IInteractable
    {
        public string InteractionPrompt
        {
            get
            {
                int count = TruckCargoDeliveryController.Instance != null ? TruckCargoDeliveryController.Instance.TotalCargoCount : 0;
                return $"Kamyonet Kasası ({count}/{TruckCargoDeliveryController.MaxCargoItems}) — Yükle / Yönet";
            }
        }

        public bool CanInteract(GameObject interactor) => !FarmTruckVehicleController.IsPlayerDrivingAnyTruck;

        public void Interact(GameObject interactor)
        {
            bool atDepot = TruckCargoDeliveryController.Instance != null && TruckCargoDeliveryController.Instance.IsTruckOrPlayerAtDepot();
            TruckCargoDeliveryController.OpenDeliveryModal(isAtDepot: atDepot);
        }
    }

    public class ShippingDepotInteractable : MonoBehaviour, IInteractable
    {
        public string InteractionPrompt
        {
            get
            {
                int count = TruckCargoDeliveryController.Instance != null ? TruckCargoDeliveryController.Instance.TotalCargoCount : 0;
                return count > 0
                    ? $"Sevkiyat İskelesi — {count} Ürünü Teslim Et (+%35 Bonus)"
                    : "Sevkiyat İskelesi — Pazar Borsası & Sevkiyat";
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            TruckCargoDeliveryController.OpenDeliveryModal(isAtDepot: true);
        }
    }
}
