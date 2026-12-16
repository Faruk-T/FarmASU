using System;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.Farming.Animals
{
    public enum AnimalShelterKind
    {
        Coop = 0, // Tavuk Kümesi (chicken_coop_custom) -> Tavuk & Horoz
        Barn = 1  // Hayvan Ahırı (animal_barn_custom)  -> İnek & Koyun
    }

    public readonly struct ShelterUpgradeCost
    {
        public readonly int Gold;
        public readonly int Planks;
        public readonly int Bolts;
        public readonly int NextCapacity;
        public readonly int RewardXP;

        public ShelterUpgradeCost(int gold, int planks, int bolts, int nextCapacity, int rewardXP)
        {
            Gold = gold;
            Planks = planks;
            Bolts = bolts;
            NextCapacity = nextCapacity;
            RewardXP = rewardXP;
        }
    }

    /// <summary>
    /// Tracks Tier 1-3 capacity and upgrades for placed Chicken Coops and Animal Barns:
    /// - Coop (Tavuk Kümesi): Tier 1 = 3, Tier 2 = 6, Tier 3 = 10 poultry (Tavuk / Horoz)
    /// - Barn (Hayvan Ahırı): Tier 1 = 2, Tier 2 = 4, Tier 3 = 6 livestock (İnek / Koyun)
    /// Spawns a compact rustic upgrade signpost at the front corner of the building so players
    /// can press [E] to upgrade using Gold + Kalas + Cıvata without conflicting with doors or troughs.
    /// </summary>
    public class AnimalShelterCapacity : MonoBehaviour
    {
        public const int MaxTier = 3;

        [SerializeField] private AnimalShelterKind _kind = AnimalShelterKind.Coop;
        [SerializeField] private int _tier = 1;

        private GameObject _upgradeSignRoot;
        private GameObject _herdBellRoot;
        private static AudioClip s_bellClip;

        public AnimalShelterKind Kind => _kind;
        public int Tier => Mathf.Clamp(_tier, 1, MaxTier);
        public bool IsMaxTier => Tier >= MaxTier;
        public int Capacity => GetCapacityForTier(_kind, Tier);
        public string ShelterDisplayName => _kind == AnimalShelterKind.Coop ? "Tavuk Kümesi" : "Hayvan Ahırı";
        public string StructureId => _kind == AnimalShelterKind.Coop ? "chicken_coop_custom" : "animal_barn_custom";

        public void Configure(AnimalShelterKind kind, int initialTier = 1)
        {
            _kind = kind;
            _tier = Mathf.Clamp(initialTier, 1, MaxTier);
            EnsureUpgradeSignpost();
            EnsureHerdCallBell();
        }

        public void SetTierFromSave(int savedTier)
        {
            _tier = Mathf.Clamp(savedTier, 1, MaxTier);
            EnsureUpgradeSignpost();
            EnsureHerdCallBell();
        }

        private void Start()
        {
            EnsureUpgradeSignpost();
            EnsureHerdCallBell();
        }

        public static int GetCapacityForTier(AnimalShelterKind kind, int tier)
        {
            int clamped = Mathf.Clamp(tier, 1, MaxTier);
            if (kind == AnimalShelterKind.Coop)
            {
                return clamped == 1 ? 3 : (clamped == 2 ? 6 : 10);
            }
            return clamped == 1 ? 2 : (clamped == 2 ? 4 : 6);
        }

        public static ShelterUpgradeCost GetNextUpgradeCost(AnimalShelterKind kind, int currentTier)
        {
            if (kind == AnimalShelterKind.Coop)
            {
                if (currentTier <= 1) return new ShelterUpgradeCost(gold: 300, planks: 6, bolts: 3, nextCapacity: 6, rewardXP: 35);
                return new ShelterUpgradeCost(gold: 650, planks: 10, bolts: 6, nextCapacity: 10, rewardXP: 65);
            }

            if (currentTier <= 1) return new ShelterUpgradeCost(gold: 500, planks: 8, bolts: 5, nextCapacity: 4, rewardXP: 45);
            return new ShelterUpgradeCost(gold: 1000, planks: 14, bolts: 10, nextCapacity: 6, rewardXP: 85);
        }

        public bool TryUpgrade()
        {
            if (IsMaxTier)
            {
                ToastNotificationUI.Show($"{ShelterDisplayName} zaten maksimum seviyede (Sv.{MaxTier} · {Capacity} kapasite)!", ToastType.Info);
                return false;
            }

            ShelterUpgradeCost cost = GetNextUpgradeCost(_kind, Tier);
            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;

            if (!GameTestMode.FreeBuildAndCraftMaterials)
            {
                int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
                int planks = CountCombined(inv, storage, FarmStorageManager.PlankItemId);
                int bolts = CountCombined(inv, storage, FarmStorageManager.BoltItemId);

                if (gold < cost.Gold || planks < cost.Planks || bolts < cost.Bolts)
                {
                    ToastNotificationUI.Show(
                        $"Yükseltme için eksik kaynak! Gerekli: {cost.Gold}g, {cost.Planks} Kalas (var: {planks}), {cost.Bolts} Cıvata (var: {bolts}).",
                        ToastType.Warning);
                    return false;
                }

                if (cost.Gold > 0) ClockAndGoldHUD.Instance?.AddGold(-cost.Gold);
                ConsumeCombined(inv, storage, FarmStorageManager.PlankItemId, cost.Planks);
                ConsumeCombined(inv, storage, FarmStorageManager.BoltItemId, cost.Bolts);
            }

            _tier = Mathf.Clamp(_tier + 1, 1, MaxTier);
            FarmProgressionManager.Instance?.AddXP(cost.RewardXP);
            PlayerActionAnimationController.Play(PlayerActionKind.RepairWork);
            FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.4f);

            int used = CountPlacedAnimals(_kind);
            int totalCap = GetTotalCapacity(_kind);
            ToastNotificationUI.Show(
                $"{ShelterDisplayName} Sv.{_tier} oldu! Kapasite: {Capacity} (Toplam: {used}/{totalCap}) · +{cost.RewardXP} XP",
                ToastType.Success);
            return true;
        }

        public static int GetTotalCapacity(AnimalShelterKind kind)
        {
            int total = 0;
            AnimalShelterCapacity[] comps = FindObjectsByType<AnimalShelterCapacity>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < comps.Length; i++)
            {
                if (comps[i] != null && comps[i].Kind == kind)
                {
                    total += comps[i].Capacity;
                }
            }

            // Fallback for legacy placed shelters that didn't attach AnimalShelterCapacity yet
            string targetId = kind == AnimalShelterKind.Coop ? "chicken_coop_custom" : "animal_barn_custom";
            RemovableStructure[] removables = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < removables.Length; i++)
            {
                RemovableStructure r = removables[i];
                if (r == null || !string.Equals(r.StructureId, targetId, StringComparison.OrdinalIgnoreCase)) continue;
                if (r.GetComponent<AnimalShelterCapacity>() == null)
                {
                    AnimalShelterCapacity attached = r.gameObject.AddComponent<AnimalShelterCapacity>();
                    attached.Configure(kind, 1);
                    total += attached.Capacity;
                }
            }

            if (total == 0 && kind == AnimalShelterKind.Coop)
            {
                ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < coops.Length; i++)
                {
                    if (coops[i] != null && coops[i].GetComponent<AnimalShelterCapacity>() == null)
                    {
                        AnimalShelterCapacity attached = coops[i].gameObject.AddComponent<AnimalShelterCapacity>();
                        attached.Configure(AnimalShelterKind.Coop, 1);
                        total += attached.Capacity;
                    }
                }
            }

            return total;
        }

        public static int CountPlacedAnimals(AnimalShelterKind kind)
        {
            int count = 0;
            RemovableStructure[] removables = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < removables.Length; i++)
            {
                RemovableStructure r = removables[i];
                if (r == null || string.IsNullOrEmpty(r.StructureId)) continue;
                if (kind == AnimalShelterKind.Coop)
                {
                    if (string.Equals(r.StructureId, "farm_chicken", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.StructureId, "farm_rooster", StringComparison.OrdinalIgnoreCase))
                    {
                        count++;
                    }
                }
                else
                {
                    if (string.Equals(r.StructureId, "farm_cow", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(r.StructureId, "farm_sheep", StringComparison.OrdinalIgnoreCase))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private void EnsureUpgradeSignpost()
        {
            if (!Application.isPlaying || _upgradeSignRoot != null) return;
            Transform existing = transform.Find("ShelterUpgradeSign");
            if (existing != null)
            {
                _upgradeSignRoot = existing.gameObject;
                return;
            }

            // Compute a neat front-right local offset outside the building perimeter
            Vector3 localPos = _kind == AnimalShelterKind.Coop
                ? new Vector3(1.65f, 0f, 1.45f)
                : new Vector3(3.15f, 0f, 2.55f);

            GameObject signRoot = new GameObject("ShelterUpgradeSign");
            signRoot.transform.SetParent(transform, false);
            signRoot.transform.localPosition = localPos;
            _upgradeSignRoot = signRoot;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = new Material(sh) { color = new Color(0.42f, 0.27f, 0.14f, 1f) };
            Material boardMat = new Material(sh) { color = new Color(0.76f, 0.58f, 0.30f, 1f) };

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(signRoot.transform, false);
            post.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            post.transform.localScale = new Vector3(0.11f, 1.04f, 0.11f);
            post.GetComponent<Renderer>().sharedMaterial = woodMat;
            Destroy(post.GetComponent<Collider>());

            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board";
            board.transform.SetParent(signRoot.transform, false);
            board.transform.localPosition = new Vector3(0f, 0.94f, 0f);
            board.transform.localScale = new Vector3(0.58f, 0.34f, 0.07f);
            board.GetComponent<Renderer>().sharedMaterial = boardMat;
            Destroy(board.GetComponent<Collider>());

            BoxCollider trigger = signRoot.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.72f, 0f);
            trigger.size = new Vector3(1.1f, 1.5f, 1.1f);

            ShelterUpgradeSignInteractable interactable = signRoot.AddComponent<ShelterUpgradeSignInteractable>();
            interactable.Bind(this);
        }

        private void EnsureHerdCallBell()
        {
            if (!Application.isPlaying || _herdBellRoot != null) return;
            Transform existing = transform.Find("ShelterHerdCallBell");
            if (existing != null)
            {
                _herdBellRoot = existing.gameObject;
                return;
            }

            // Place the call bell neatly on the front-left corner (opposite the upgrade signpost)
            Vector3 localPos = _kind == AnimalShelterKind.Coop
                ? new Vector3(-1.65f, 0f, 1.45f)
                : new Vector3(-3.15f, 0f, 2.55f);

            GameObject bellRoot = new GameObject("ShelterHerdCallBell");
            bellRoot.transform.SetParent(transform, false);
            bellRoot.transform.localPosition = localPos;
            _herdBellRoot = bellRoot;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = new Material(sh) { color = new Color(0.38f, 0.24f, 0.13f, 1f) };
            Material brassMat = new Material(sh) { color = new Color(0.86f, 0.68f, 0.24f, 1f) };
            if (brassMat.HasProperty("_Metallic")) brassMat.SetFloat("_Metallic", 0.72f);
            if (brassMat.HasProperty("_Smoothness")) brassMat.SetFloat("_Smoothness", 0.68f);

            GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "BellPost";
            post.transform.SetParent(bellRoot.transform, false);
            post.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            post.transform.localScale = new Vector3(0.11f, 1.44f, 0.11f);
            post.GetComponent<Renderer>().sharedMaterial = woodMat;
            Destroy(post.GetComponent<Collider>());

            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arm.name = "BellArm";
            arm.transform.SetParent(bellRoot.transform, false);
            arm.transform.localPosition = new Vector3(0.18f, 1.38f, 0f);
            arm.transform.localScale = new Vector3(0.42f, 0.08f, 0.08f);
            arm.GetComponent<Renderer>().sharedMaterial = woodMat;
            Destroy(arm.GetComponent<Collider>());

            GameObject bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bell.name = "BrassBell";
            bell.transform.SetParent(bellRoot.transform, false);
            bell.transform.localPosition = new Vector3(0.30f, 1.20f, 0f);
            bell.transform.localScale = new Vector3(0.22f, 0.14f, 0.22f);
            bell.GetComponent<Renderer>().sharedMaterial = brassMat;
            Destroy(bell.GetComponent<Collider>());

            BoxCollider trigger = bellRoot.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0.1f, 0.85f, 0f);
            trigger.size = new Vector3(1.15f, 1.6f, 1.15f);

            ShelterHerdBellInteractable bellInteractable = bellRoot.AddComponent<ShelterHerdBellInteractable>();
            bellInteractable.Bind(this, bell.transform);
        }

        public static void PlayFarmBellSound(Vector3 worldPos)
        {
            if (s_bellClip == null)
            {
                const int sr = 22050;
                const float dur = 1.15f;
                int samples = Mathf.RoundToInt(sr * dur);
                float[] data = new float[samples];
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (float)sr;
                    float env = Mathf.Exp(-t * 4.2f) * Mathf.Clamp01(t * 140f);
                    float s = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.55f
                            + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.25f
                            + Mathf.Sin(2f * Mathf.PI * 1995f * t) * 0.14f;
                    data[i] = Mathf.Clamp(s * env * 0.6f, -1f, 1f);
                }
                s_bellClip = AudioClip.Create("FarmShelterBrassBell", samples, 1, sr, false);
                s_bellClip.SetData(data, 0);
            }
            AudioSource.PlayClipAtPoint(s_bellClip, worldPos, 0.72f);
        }

        private static int CountCombined(InventoryController inv, FarmStorageManager storage, string itemId)
        {
            int total = 0;
            if (inv != null) total += inv.CountItem(itemId);
            if (storage != null) total += storage.GetItemCount(FarmStorageKind.Barn, itemId);
            return total;
        }

        private static void ConsumeCombined(InventoryController inv, FarmStorageManager storage, string itemId, int amount)
        {
            int remaining = amount;
            if (inv != null && remaining > 0)
            {
                int has = inv.CountItem(itemId);
                if (has > 0)
                {
                    int take = Mathf.Min(has, remaining);
                    if (inv.RemoveItem(itemId, take)) remaining -= take;
                }
            }
            if (storage != null && remaining > 0)
            {
                storage.TryWithdraw(FarmStorageKind.Barn, itemId, remaining);
            }
        }
    }

    public class ShelterUpgradeSignInteractable : MonoBehaviour, IInteractable
    {
        private AnimalShelterCapacity _shelter;

        public void Bind(AnimalShelterCapacity shelter)
        {
            _shelter = shelter;
        }

        public string InteractionPrompt
        {
            get
            {
                if (_shelter == null) return "Barınak Yükselt";
                int used = AnimalShelterCapacity.CountPlacedAnimals(_shelter.Kind);
                int totalCap = AnimalShelterCapacity.GetTotalCapacity(_shelter.Kind);
                if (_shelter.IsMaxTier)
                {
                    return $"{_shelter.ShelterDisplayName} [Sv.{_shelter.Tier} MAX · Toplam {used}/{totalCap}]";
                }

                ShelterUpgradeCost cost = AnimalShelterCapacity.GetNextUpgradeCost(_shelter.Kind, _shelter.Tier);
                return $"{_shelter.ShelterDisplayName} [Sv.{_shelter.Tier} · {used}/{totalCap}] — Sv.{_shelter.Tier + 1} Yükselt ({cost.Gold}g · {cost.Planks} Kalas · {cost.Bolts} Cıvata)";
            }
        }

        public bool CanInteract(GameObject interactor) => _shelter != null;

        public void Interact(GameObject interactor)
        {
            _shelter?.TryUpgrade();
        }
    }

    public class ShelterHerdBellInteractable : MonoBehaviour, IInteractable
    {
        private AnimalShelterCapacity _shelter;
        private Transform _bellVisual;
        private float _ringTimer;

        public void Bind(AnimalShelterCapacity shelter, Transform bellVisual)
        {
            _shelter = shelter;
            _bellVisual = bellVisual;
        }

        private void Update()
        {
            if (_ringTimer > 0f && _bellVisual != null)
            {
                _ringTimer = Mathf.Max(0f, _ringTimer - Time.deltaTime);
                float swing = Mathf.Sin(_ringTimer * 28f) * 26f * (_ringTimer / 0.85f);
                _bellVisual.localRotation = Quaternion.Euler(0f, 0f, swing);
            }
        }

        private bool ShouldCallInside()
        {
            if (_shelter == null) return true;
            if (_shelter.Kind == AnimalShelterKind.Barn)
            {
                CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < cows.Length; i++)
                {
                    if (cows[i] != null && !cows[i].IsInsideBarn && !cows[i].IsMovingToBarn) return true;
                }
                return false;
            }
            else
            {
                ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < chickens.Length; i++)
                {
                    if (chickens[i] != null && !chickens[i].IsShelteredInsideCoop) return true;
                }
                return false;
            }
        }

        public string InteractionPrompt
        {
            get
            {
                if (_shelter == null) return "Çiftlik Çanı";
                bool callIn = ShouldCallInside();
                if (_shelter.Kind == AnimalShelterKind.Barn)
                {
                    return callIn ? "Ahır Çanı — Tüm Hayvanları İçeri Çağır" : "Ahır Çanı — Hayvanları Otlak Alanına Sal";
                }
                return callIn ? "Kümes Çanı — Tavukları Kümese Çağır" : "Kümes Çanı — Tavukları Bahçeye Sal";
            }
        }

        public bool CanInteract(GameObject interactor) => _shelter != null;

        public void Interact(GameObject interactor)
        {
            if (_shelter == null) return;

            _ringTimer = 0.85f;
            AnimalShelterCapacity.PlayFarmBellSound(transform.position);
            PlayerActionAnimationController.Play(PlayerActionKind.RingBell);

            bool callIn = ShouldCallInside();
            if (callIn)
            {
                if (_shelter.Kind == AnimalShelterKind.Barn) HerdAllBarnAnimals(callIn: true);
                else HerdAllCoopAnimals(callIn: true);
            }
            else
            {
                if (_shelter.Kind == AnimalShelterKind.Barn) HerdAllBarnAnimals(callIn: false);
                else HerdAllCoopAnimals(callIn: false);
            }
        }

        public static bool HasAnyOutdoorBarnAnimal()
        {
            CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cows.Length; i++)
            {
                if (cows[i] != null && !cows[i].IsInsideBarn && !cows[i].IsMovingToBarn) return true;
            }
            return false;
        }

        public static bool HasAnyOutdoorCoopAnimal()
        {
            ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] != null && !chickens[i].IsShelteredInsideCoop) return true;
            }
            return false;
        }

        public static void HerdAllBarnAnimals(bool callIn)
        {
            CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cows.Length; i++)
            {
                if (cows[i] == null) continue;
                if (callIn)
                {
                    if (!cows[i].IsInsideBarn && !cows[i].IsMovingToBarn) cows[i].CommandSendToBarn(silent: true);
                }
                else
                {
                    if (cows[i].IsInsideBarn) cows[i].CommandExitBarn();
                }
            }
        }

        public static void HerdAllCoopAnimals(bool callIn)
        {
            ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] == null) continue;
                if (callIn) chickens[i].CommandCallToCoop();
                else chickens[i].CommandReleaseToYard();
            }
        }
    }

    /// <summary>
    /// Direct single-key [H] herd call prompt whenever the player walks near ANY Animal Barn or Chicken Coop.
    /// Eliminates hunting for a small corner post — just walk near the Barn/Coop and tap [H]!
    /// </summary>
    public class ShelterProximityHerdController : MonoBehaviour
    {
        public static ShelterProximityHerdController Instance { get; private set; }

        private GameObject _promptRoot;
        private TextMeshProUGUI _promptText;
        private Transform _playerTransform;
        private float _nextScanTime;
        private float _nextShelterEnsureTime;

        private bool _nearShelter;
        private AnimalShelterKind _nearKind;
        private Vector3 _nearShelterPos;

        public static ShelterProximityHerdController EnsureInstance()
        {
            if (Instance != null) return Instance;

            ShelterProximityHerdController existing = FindAnyObjectByType<ShelterProximityHerdController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ShelterProximityHerdController]");
            Instance = go.AddComponent<ShelterProximityHerdController>();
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
            BuildPromptUI();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (Time.unscaledTime >= _nextShelterEnsureTime)
            {
                _nextShelterEnsureTime = Time.unscaledTime + 3.0f;
                EnsureAllSheltersHaveCapacityComponent();
            }

            bool blocked = (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) ||
                           FarmTruckVehicleController.IsPlayerDrivingAnyTruck;
            if (blocked)
            {
                SetPromptVisible(false);
                return;
            }

            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + 0.25f;
                RefreshNearestShelter();
            }

            if (!_nearShelter)
            {
                SetPromptVisible(false);
                return;
            }

            bool hasAnyAnimals = _nearKind == AnimalShelterKind.Barn
                ? FindAnyObjectByType<CowBarnAI>(FindObjectsInactive.Exclude) != null
                : FindAnyObjectByType<ChickenCoopAI>(FindObjectsInactive.Exclude) != null;

            if (!hasAnyAnimals)
            {
                SetPromptVisible(false);
                return;
            }

            bool callIn = _nearKind == AnimalShelterKind.Barn
                ? ShelterHerdBellInteractable.HasAnyOutdoorBarnAnimal()
                : ShelterHerdBellInteractable.HasAnyOutdoorCoopAnimal();

            if (_promptText != null)
            {
                if (_nearKind == AnimalShelterKind.Barn)
                {
                    _promptText.text = callIn
                        ? "[H] Tüm Hayvanları Ahıra Çağır"
                        : "[H] Hayvanları Otlak Alanına Sal";
                }
                else
                {
                    _promptText.text = callIn
                        ? "[H] Tüm Tavukları Kümese Çağır"
                        : "[H] Tavukları Bahçeye Sal";
                }
            }
            SetPromptVisible(true);

            if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            {
                AnimalShelterCapacity.PlayFarmBellSound(_nearShelterPos);
                PlayerActionAnimationController.Play(PlayerActionKind.RingBell);
                if (_nearKind == AnimalShelterKind.Barn)
                {
                    ShelterHerdBellInteractable.HerdAllBarnAnimals(callIn);
                }
                else
                {
                    ShelterHerdBellInteractable.HerdAllCoopAnimals(callIn);
                }
            }
        }

        private static void EnsureAllSheltersHaveCapacityComponent()
        {
            AnimalBarnController[] barns = FindObjectsByType<AnimalBarnController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < barns.Length; i++)
            {
                if (barns[i] != null && barns[i].GetComponent<AnimalShelterCapacity>() == null)
                {
                    AnimalShelterCapacity cap = barns[i].gameObject.AddComponent<AnimalShelterCapacity>();
                    cap.Configure(AnimalShelterKind.Barn, 1);
                }
            }

            ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < coops.Length; i++)
            {
                if (coops[i] != null && coops[i].GetComponent<AnimalShelterCapacity>() == null)
                {
                    AnimalShelterCapacity cap = coops[i].gameObject.AddComponent<AnimalShelterCapacity>();
                    cap.Configure(AnimalShelterKind.Coop, 1);
                }
            }
        }

        private void RefreshNearestShelter()
        {
            if (_playerTransform == null)
            {
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _playerTransform = pc.transform;
            }
            if (_playerTransform == null)
            {
                _nearShelter = false;
                return;
            }

            Vector3 pPos = _playerTransform.position;
            float bestDistSq = 9.0f * 9.0f;
            bool found = false;
            AnimalShelterKind bestKind = AnimalShelterKind.Barn;
            Vector3 bestPos = Vector3.zero;

            AnimalBarnController[] barns = FindObjectsByType<AnimalBarnController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < barns.Length; i++)
            {
                if (barns[i] == null) continue;
                float dSq = (barns[i].transform.position - pPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestKind = AnimalShelterKind.Barn;
                    bestPos = barns[i].transform.position;
                    found = true;
                }
            }

            ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < coops.Length; i++)
            {
                if (coops[i] == null) continue;
                float dSq = (coops[i].transform.position - pPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestKind = AnimalShelterKind.Coop;
                    bestPos = coops[i].transform.position;
                    found = true;
                }
            }

            _nearShelter = found;
            _nearKind = bestKind;
            _nearShelterPos = bestPos;
        }

        private void SetPromptVisible(bool visible)
        {
            if (_promptRoot != null && _promptRoot.activeSelf != visible)
            {
                _promptRoot.SetActive(visible);
            }
        }

        private void BuildPromptUI()
        {
            GameObject canvasGo = new GameObject("ShelterQuickCallCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 55;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject pill = new GameObject("QuickCallPill", typeof(RectTransform), typeof(Image));
            pill.transform.SetParent(canvasGo.transform, false);
            _promptRoot = pill;

            RectTransform rt = pill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 162f);
            rt.sizeDelta = new Vector2(360f, 38f);

            Image bg = pill.GetComponent<Image>();
            bg.color = new Color32(42, 28, 17, 232);
            bg.raycastTarget = false;

            Outline ol = pill.AddComponent<Outline>();
            ol.effectColor = new Color32(196, 146, 68, 240);
            ol.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(pill.transform, false);
            RectTransform tr = txtGo.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(10f, 2f);
            tr.offsetMax = new Vector2(-10f, -2f);

            _promptText = txtGo.GetComponent<TextMeshProUGUI>();
            _promptText.alignment = TextAlignmentOptions.Center;
            _promptText.fontSize = 16f;
            _promptText.fontStyle = FontStyles.Bold;
            _promptText.color = new Color32(255, 242, 206, 255);
            _promptText.raycastTarget = false;

            pill.SetActive(false);
        }
    }
}
