using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Attached to the rear/side nesting box ("folluk kapısı") of chicken_coop_custom.
    /// Provides ONLY egg collection interaction — never adds chickens on approach.
    /// Egg production rate scales proportionally with the number of chickens inside the coop;
    /// if there are 0 chickens inside, no eggs are produced or collected.
    /// </summary>
    public class CoopEggNestInteractable : MonoBehaviour, IInteractable
    {
        public const string EggItemId = "egg";

        [Header("Coop Egg Production")]
        [Tooltip("Number of chickens currently assigned to this coop (0 = no egg production).")]
        [Min(0)]
        [SerializeField] private int _chickenCount = 0;

        [Tooltip("Real-time seconds required for 1 chicken to lay 1 egg. Multiple chickens scale linearly.")]
        [Min(5f)]
        [SerializeField] private float _secondsPerEggPerChicken = 60f;

        [Tooltip("Maximum eggs stored per chicken before collection is required.")]
        [Min(1)]
        [SerializeField] private int _maxStoredEggsPerChicken = 6;

        [Header("Interior Chicken Detection (Relative to Coop Root)")]
        [SerializeField] private Vector3 _coopInteriorCenterLocal = new Vector3(0f, 1.0f, -0.55f);
        [SerializeField] private Vector3 _coopInteriorHalfExtents = new Vector3(3.10f, 1.60f, 1.75f);

        private int _pendingEggs;
        private float _eggProgress;
        private int _detectedPhysicalChickens;
        private float _scanCooldown;
        private bool _subscribedToTick;

        public int EffectiveChickenCount => Mathf.Max(_chickenCount, _detectedPhysicalChickens);
        public int PendingEggs => _pendingEggs;

        public string InteractionPrompt
        {
            get
            {
                int chickens = EffectiveChickenCount;
                if (chickens <= 0)
                {
                    return "Folluk — Yumurtaları Topla (Tavuk Yok)";
                }

                if (_pendingEggs > 0)
                {
                    return $"Folluk — Yumurtaları Topla ({_pendingEggs} Yumurta)";
                }

                return $"Folluk — Yumurtaları Topla ({chickens} Tavuk Üretiyor)";
            }
        }

        public void SetChickenCount(int count)
        {
            _chickenCount = Mathf.Max(0, count);
            if (EffectiveChickenCount <= 0)
            {
                _eggProgress = 0f;
            }
        }

        public void AddChickens(int delta)
        {
            SetChickenCount(_chickenCount + delta);
        }

        private void OnEnable()
        {
            SubscribeTick();
        }

        private void Start()
        {
            SubscribeTick();
            RefreshDetectedChickens();
        }

        private void OnDisable()
        {
            UnsubscribeTick();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            _scanCooldown -= Time.deltaTime;
            if (_scanCooldown <= 0f)
            {
                _scanCooldown = 1.0f;
                RefreshDetectedChickens();
            }

            if (!_subscribedToTick)
            {
                AdvanceProduction(Time.deltaTime);
            }
        }

        private void SubscribeTick()
        {
            if (!Application.isPlaying || _subscribedToTick) return;
            FarmTickManager tick = FarmTickManager.EnsureInstance();
            if (tick != null)
            {
                tick.OnFarmTick -= HandleFarmTick;
                tick.OnFarmTick += HandleFarmTick;
                _subscribedToTick = true;
            }
        }

        private void UnsubscribeTick()
        {
            if (!_subscribedToTick) return;
            FarmTickManager tick = FarmTickManager.Instance;
            if (tick != null)
            {
                tick.OnFarmTick -= HandleFarmTick;
            }
            _subscribedToTick = false;
        }

        private void HandleFarmTick(float deltaSeconds)
        {
            AdvanceProduction(deltaSeconds);
        }

        private void AdvanceProduction(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;

            int chickens = EffectiveChickenCount;
            if (chickens <= 0)
            {
                _eggProgress = 0f;
                return;
            }

            int maxEggs = Mathf.Max(1, chickens * Mathf.Max(1, _maxStoredEggsPerChicken));
            if (_pendingEggs >= maxEggs)
            {
                _eggProgress = 0f;
                return;
            }

            float eggsPerSecond = chickens / Mathf.Max(5f, _secondsPerEggPerChicken);
            _eggProgress += deltaSeconds * eggsPerSecond;

            while (_eggProgress >= 1f && _pendingEggs < maxEggs)
            {
                _eggProgress -= 1f;
                _pendingEggs++;
            }
        }

        private void RefreshDetectedChickens()
        {
            Transform coopRoot = transform.parent != null ? transform.parent : transform;
            Vector3 worldCenter = coopRoot.TransformPoint(_coopInteriorCenterLocal);
            Vector3 lossy = coopRoot.lossyScale;
            Vector3 worldHalf = new Vector3(
                _coopInteriorHalfExtents.x * Mathf.Abs(lossy.x),
                _coopInteriorHalfExtents.y * Mathf.Abs(lossy.y),
                _coopInteriorHalfExtents.z * Mathf.Abs(lossy.z));

            Collider[] hits = Physics.OverlapBox(worldCenter, worldHalf, coopRoot.rotation, ~0, QueryTriggerInteraction.Collide);
            var countedRoots = new HashSet<Transform>();
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i];
                if (col == null) continue;
                if (col.transform == coopRoot || col.transform.IsChildOf(coopRoot))
                {
                    // Only count explicit chicken children, not coop walls/doors/triggers
                    if (!IsChickenObject(col.gameObject)) continue;
                }

                FarmAnimalWanderer wanderer = col.GetComponentInParent<FarmAnimalWanderer>();
                if (wanderer != null)
                {
                    if (IsChickenName(wanderer.gameObject.name))
                    {
                        countedRoots.Add(wanderer.transform);
                    }
                    continue;
                }

                if (IsChickenObject(col.gameObject))
                {
                    countedRoots.Add(col.transform.root);
                }
            }

            _detectedPhysicalChickens = countedRoots.Count;
        }

        private static bool IsChickenObject(GameObject go)
        {
            if (go == null) return false;
            string n = go.name;
            if (n.IndexOf("coop", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("kumes", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("kümes", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("nest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("folluk", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            return IsChickenName(n);
        }

        private static bool IsChickenName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("chicken", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("tavuk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("hen", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public bool CanInteract(GameObject interactor)
        {
            return true;
        }

        public void Interact(GameObject interactor)
        {
            RefreshDetectedChickens();

            int chickens = EffectiveChickenCount;
            if (chickens <= 0)
            {
                ToastNotificationUI.Show("Kümeste tavuk yok! Tavuk olmadan yumurta toplanamaz.", ToastType.Warning);
                return;
            }

            if (_pendingEggs <= 0)
            {
                ToastNotificationUI.Show($"Henüz toplanacak yumurta yok ({chickens} tavuk üretiyor).", ToastType.Info);
                return;
            }

            InventoryController inventory = FindAnyObjectByType<InventoryController>();
            if (inventory == null)
            {
                ToastNotificationUI.Show("Envanter bulunamadı!", ToastType.Warning);
                return;
            }

            ItemDefinition eggDef = ResolveEggDefinition();
            if (eggDef == null)
            {
                ToastNotificationUI.Show("Yumurta eşya tanımı (egg) bulunamadı!", ToastType.Warning);
                return;
            }

            int unadded = inventory.TryAddItem(eggDef, _pendingEggs);
            int collected = _pendingEggs - unadded;
            if (collected <= 0)
            {
                ToastNotificationUI.Show("Çanta dolu! Önce çantanda yer açmalısın.", ToastType.Warning);
                return;
            }

            _pendingEggs -= collected;
            FarmProgressionManager.EnsureInstance()?.AddXP(collected * 2);
            ToastNotificationUI.Show($"Folluktan +{collected} {eggDef.DisplayName} toplandı!", ToastType.Success, eggDef.Icon);
        }

        private static ItemDefinition ResolveEggDefinition()
        {
            ItemDatabase db = Resources.Load<ItemDatabase>("ItemDatabase");
            if (db == null)
            {
                HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
                if (hb != null) db = hb.ItemDatabase;
            }

            return db != null ? db.GetItem(EggItemId) : null;
        }
    }
}
