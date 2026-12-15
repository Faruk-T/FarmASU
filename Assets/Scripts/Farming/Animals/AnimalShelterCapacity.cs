using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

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
        }

        public void SetTierFromSave(int savedTier)
        {
            _tier = Mathf.Clamp(savedTier, 1, MaxTier);
            EnsureUpgradeSignpost();
        }

        private void Start()
        {
            EnsureUpgradeSignpost();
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
}
