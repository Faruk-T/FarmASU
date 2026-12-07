using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    public enum CoopSupplyKind
    {
        Feed = 0,
        Water = 1
    }

    /// <summary>
    /// Interactive Feed ("Kümes Yemliği") or Water ("Kümes Suluğu") trough inside/beside a Chicken Coop.
    /// Player presses [E] to refill feed (Tavuk Yemi / wheat / corn) or water (100%).
    /// </summary>
    public class CoopSupplyTroughInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private ChickenCoopController _coop;
        [SerializeField] private CoopSupplyKind _kind;

        public void Configure(ChickenCoopController coop, CoopSupplyKind kind)
        {
            _coop = coop;
            _kind = kind;
        }

        public string InteractionPrompt
        {
            get
            {
                if (_coop == null) return _kind == CoopSupplyKind.Feed ? "Kümes Yemliği" : "Kümes Suluğu";
                int pct = Mathf.RoundToInt((_kind == CoopSupplyKind.Feed ? _coop.FeedLevel : _coop.WaterLevel) * 100f);
                if (_kind == CoopSupplyKind.Feed)
                {
                    return pct <= 0
                        ? "Kümes Yemliği — YEM BİTTİ! Yem Doldur"
                        : (pct >= 98 ? $"Kümes Yemliği — Dolu (%{pct})" : $"Kümes Yemliği — Yem Doldur (%{pct})");
                }

                return pct <= 0
                    ? "Kümes Suluğu — SU BİTTİ! Su Doldur"
                    : (pct >= 98 ? $"Kümes Suluğu — Dolu (%{pct})" : $"Kümes Suluğu — Su Doldur (%{pct})");
            }
        }

        public bool CanInteract(GameObject interactor) => _coop != null;

        public void Interact(GameObject interactor)
        {
            if (_coop == null) return;
            if (_kind == CoopSupplyKind.Feed)
            {
                _coop.TryRefillFeed();
            }
            else
            {
                _coop.TryRefillWater();
            }
        }
    }

    /// <summary>
    /// Central controller for a Chicken Coop ("Tavuk Kümesi"):
    /// - Pairs nearby chickens (up to MaxChickens) automatically.
    /// - Tracks Feed (0..1) and Water (0..1) levels that deplete over in-game hours based on paired chicken count.
    /// - Produces 1 egg per paired chicken every 10 in-game hours (using TimeManager) while both Feed & Water > 0.
    /// - Builds wooden interior roosting perches ("Tünekler"), Feed & Water troughs with live level visuals,
    ///   and 3D nest eggs so paired chickens automatically enter the coop at dusk and roost on perches until dawn.
    /// </summary>
    public class ChickenCoopController : MonoBehaviour
    {
        public static readonly List<ChickenCoopController> ActiveCoops = new List<ChickenCoopController>();

        public const float HoursPerEggPerChicken = 10f;
        public const float DuskRoostStartHour = 18.5f; // 18:30
        public const float DawnRoostEndHour = 6.0f;    // 06:00

        [Header("Coop Capacity & Rates")]
        [SerializeField] private int _maxChickens = 8;
        [SerializeField] private int _maxStoredEggsPerChicken = 6;

        [Tooltip("Fraction of Feed (0..1) consumed per paired chicken per in-game hour.")]
        [SerializeField] private float _feedDrainPerChickenPerGameHour = 0.035f;

        [Tooltip("Fraction of Water (0..1) consumed per paired chicken per in-game hour.")]
        [SerializeField] private float _waterDrainPerChickenPerGameHour = 0.040f;

        [Header("Runtime State")]
        [Range(0f, 1f)] [SerializeField] private float _feedLevel = 1.0f;
        [Range(0f, 1f)] [SerializeField] private float _waterLevel = 1.0f;
        [SerializeField] private int _pendingEggs = 0;
        [SerializeField] private float _eggHourAccumulator = 0f;

        private readonly List<ChickenCoopAI> _pairedChickens = new List<ChickenCoopAI>();
        private readonly List<Transform> _perchSlots = new List<Transform>();
        private readonly List<GameObject> _eggVisuals = new List<GameObject>();

        private Transform _feedFillVisual;
        private Transform _waterFillVisual;
        private Vector3 _feedFullScale = Vector3.one;
        private Vector3 _waterFullScale = Vector3.one;
        private float _feedBaseY;
        private float _waterBaseY;

        private bool _propsBuilt;
        private bool _hasLastClockHours;
        private double _lastTotalGameHours;
        private HingedDoorInteractable _coopDoor;

        public int MaxChickens => _maxChickens;
        public bool IsDoorOpen
        {
            get
            {
                if (_coopDoor == null) _coopDoor = GetComponent<HingedDoorInteractable>();
                return _coopDoor != null && _coopDoor.IsOpen;
            }
        }
        public int PairedChickenCount
        {
            get
            {
                PruneDeadChickens();
                return _pairedChickens.Count;
            }
        }
        public float FeedLevel => _feedLevel;
        public float WaterLevel => _waterLevel;
        public bool HasFeedAndWater => _feedLevel > 0.001f && _waterLevel > 0.001f;
        public int PendingEggs => _pendingEggs;

        public float HoursUntilNextEgg
        {
            get
            {
                int c = PairedChickenCount;
                if (c <= 0 || !HasFeedAndWater) return HoursPerEggPerChicken;
                float remChickenHours = Mathf.Max(0f, HoursPerEggPerChicken - _eggHourAccumulator);
                return remChickenHours / c;
            }
        }

        public Vector3 DoorOutsideWorldPos => transform.TransformPoint(new Vector3(1.50f, 0.05f, 2.05f));
        public Vector3 DoorInsideWorldPos => transform.TransformPoint(new Vector3(1.50f, 0.22f, -0.20f));
        public Vector3 YardForageCenterWorldPos => transform.TransformPoint(new Vector3(1.20f, 0.05f, 3.80f));
        public Vector3 FeedTroughStandWorldPos => transform.TransformPoint(new Vector3(-1.25f, 0.22f, -0.45f));
        public Vector3 WaterTroughStandWorldPos => transform.TransformPoint(new Vector3(0.10f, 0.22f, -0.45f));
        public Vector3 FeedTroughLookWorldPos => transform.TransformPoint(new Vector3(-1.25f, 0.36f, 0.15f));
        public Vector3 WaterTroughLookWorldPos => transform.TransformPoint(new Vector3(0.10f, 0.36f, 0.15f));

        public bool IsPointInsideCoop(Vector3 worldPos)
        {
            Vector3 lp = transform.InverseTransformPoint(worldPos);
            return lp.x > -2.75f && lp.x < 3.35f && lp.z > -2.10f && lp.z < 0.80f;
        }

        public Vector3 GetDoorWaitWorldPos(int slotIndex)
        {
            int idx = Mathf.Abs(slotIndex) % 8;
            float offsetX = ((idx % 4) - 1.5f) * 0.55f;
            float offsetZ = (idx / 4) * 0.55f;
            return transform.TransformPoint(new Vector3(1.50f + offsetX, 0.05f, 1.85f + offsetZ));
        }

        public Vector3 GetYardForageSpotWorldPos(int slotIndex)
        {
            int idx = Mathf.Abs(slotIndex) % 8;
            float angle = (idx / 8f) * Mathf.PI * 1.15f - Mathf.PI * 0.575f;
            float dist = 3.2f + (idx % 3) * 0.85f;
            return transform.TransformPoint(new Vector3(1.25f + Mathf.Sin(angle) * dist, 0.05f, 1.85f + Mathf.Cos(angle) * dist));
        }

        public static bool IsNightRoostTime()
        {
            TimeManager tm = TimeManager.Instance;
            if (tm != null)
            {
                float h = tm.Hour + tm.Minute / 60f;
                return h >= DuskRoostStartHour || h < DawnRoostEndHour;
            }

            if (DayNightAtmosphereController.Instance != null)
            {
                return DayNightAtmosphereController.Instance.IsNightOrDusk;
            }

            return false;
        }

        public static ChickenCoopController FindNearestAvailableCoop(Vector3 worldPos, float maxRadius = 28f)
        {
            ChickenCoopController best = null;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = ActiveCoops.Count - 1; i >= 0; i--)
            {
                ChickenCoopController c = ActiveCoops[i];
                if (c == null || !c.isActiveAndEnabled)
                {
                    ActiveCoops.RemoveAt(i);
                    continue;
                }
                if (c.PairedChickenCount >= c.MaxChickens) continue;

                float dSq = (c.transform.position - worldPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = c;
                }
            }
            return best;
        }

        private void OnEnable()
        {
            if (!ActiveCoops.Contains(this)) ActiveCoops.Add(this);
            EnsureCoopPropsBuilt();
            SyncClockBaseline();
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnMinuteChanged -= HandleGameMinuteChanged;
                TimeManager.Instance.OnMinuteChanged += HandleGameMinuteChanged;
                TimeManager.Instance.OnDayChanged -= HandleGameDayChanged;
                TimeManager.Instance.OnDayChanged += HandleGameDayChanged;
            }
        }

        private void Start()
        {
            CoopEggNestInteractable.EnsureEggItemRegistered();
            EnsureCoopPropsBuilt();
            SyncClockBaseline();
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnMinuteChanged -= HandleGameMinuteChanged;
                TimeManager.Instance.OnMinuteChanged += HandleGameMinuteChanged;
                TimeManager.Instance.OnDayChanged -= HandleGameDayChanged;
                TimeManager.Instance.OnDayChanged += HandleGameDayChanged;
            }
            RefreshSupplyAndEggVisuals();
        }

        private void OnDisable()
        {
            ActiveCoops.Remove(this);
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnMinuteChanged -= HandleGameMinuteChanged;
                TimeManager.Instance.OnDayChanged -= HandleGameDayChanged;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            // Catch any direct TimeManager.SetState or fast-forward jumps seamlessly
            if (TimeManager.Instance != null)
            {
                double nowHours = GetCurrentTotalGameHours();
                if (!_hasLastClockHours)
                {
                    _lastTotalGameHours = nowHours;
                    _hasLastClockHours = true;
                }
                else if (nowHours > _lastTotalGameHours + 0.0001)
                {
                    float deltaHours = (float)(nowHours - _lastTotalGameHours);
                    _lastTotalGameHours = nowHours;
                    AdvanceGameHours(deltaHours);
                }
            }
        }

        private void HandleGameMinuteChanged(int minute, int hour)
        {
            double nowHours = GetCurrentTotalGameHours();
            if (!_hasLastClockHours)
            {
                _lastTotalGameHours = nowHours;
                _hasLastClockHours = true;
                return;
            }

            if (nowHours > _lastTotalGameHours)
            {
                float deltaHours = (float)(nowHours - _lastTotalGameHours);
                _lastTotalGameHours = nowHours;
                AdvanceGameHours(deltaHours);
            }
        }

        private void HandleGameDayChanged(int newDay)
        {
            HandleGameMinuteChanged(0, 6);
        }

        private void SyncClockBaseline()
        {
            if (TimeManager.Instance != null)
            {
                _lastTotalGameHours = GetCurrentTotalGameHours();
                _hasLastClockHours = true;
            }
        }

        private static double GetCurrentTotalGameHours()
        {
            TimeManager tm = TimeManager.Instance;
            if (tm == null) return 0.0;
            return (tm.Day - 1) * 24.0 + tm.Hour + (tm.Minute / 60.0);
        }

        /// <summary>
        /// Advances egg production (1 egg per chicken every 10 game hours while Feed & Water > 0)
        /// and depletes Feed & Water proportionally to paired chicken count.
        /// </summary>
        public void AdvanceGameHours(float deltaGameHours)
        {
            if (deltaGameHours <= 0f) return;

            int chickens = PairedChickenCount;
            if (chickens <= 0) return;

            // Process in fine substeps (<= 0.25h) so if Feed or Water runs dry partway through a sleep/skip,
            // egg laying stops accurately at the exact hour supplies ran out!
            float remaining = Mathf.Min(deltaGameHours, 72f);
            while (remaining > 0.0001f)
            {
                float step = Mathf.Min(remaining, 0.25f);
                remaining -= step;

                if (_feedLevel > 0.001f && _waterLevel > 0.001f)
                {
                    int maxEggs = Mathf.Max(6, chickens * Mathf.Max(1, _maxStoredEggsPerChicken));
                    if (_pendingEggs < maxEggs)
                    {
                        _eggHourAccumulator += step * chickens;
                        while (_eggHourAccumulator >= HoursPerEggPerChicken && _pendingEggs < maxEggs)
                        {
                            _eggHourAccumulator -= HoursPerEggPerChicken;
                            _pendingEggs++;
                        }
                    }

                    // Deplete feed & water based on active chickens
                    if (!GameTestMode.UnlimitedResources)
                    {
                        _feedLevel = Mathf.Max(0f, _feedLevel - step * chickens * _feedDrainPerChickenPerGameHour);
                        _waterLevel = Mathf.Max(0f, _waterLevel - step * chickens * _waterDrainPerChickenPerGameHour);
                    }
                }
                else
                {
                    break;
                }
            }

            RefreshSupplyAndEggVisuals();
        }

        public bool RegisterChicken(ChickenCoopAI chicken, out int assignedPerchIndex)
        {
            assignedPerchIndex = 0;
            if (chicken == null) return false;
            PruneDeadChickens();

            int existingIdx = _pairedChickens.IndexOf(chicken);
            if (existingIdx >= 0)
            {
                assignedPerchIndex = existingIdx;
                return true;
            }

            if (_pairedChickens.Count >= _maxChickens) return false;
            _pairedChickens.Add(chicken);
            assignedPerchIndex = _pairedChickens.Count - 1;
            return true;
        }

        public void UnregisterChicken(ChickenCoopAI chicken)
        {
            if (chicken == null) return;
            _pairedChickens.Remove(chicken);
        }

        public bool GetPerchSlotWorldPose(int slotIndex, out Vector3 worldPos, out Quaternion worldRot)
        {
            EnsureCoopPropsBuilt();
            if (_perchSlots.Count == 0)
            {
                worldPos = DoorInsideWorldPos;
                worldRot = transform.rotation;
                return false;
            }

            int idx = Mathf.Abs(slotIndex) % _perchSlots.Count;
            Transform slot = _perchSlots[idx];
            worldPos = slot.position;
            worldRot = slot.rotation;
            return true;
        }

        public bool TryRefillFeed()
        {
            if (_feedLevel >= 0.99f)
            {
                ToastNotificationUI.Show("Kümes yemliği zaten tamamen dolu!", ToastType.Info);
                return false;
            }

            bool consumed = GameTestMode.UnlimitedResources;
            if (!consumed)
            {
                InventoryController inv = FindAnyObjectByType<InventoryController>();
                FarmStorageManager storage = FarmStorageManager.EnsureInstance();
                string[] acceptedFeedIds = { "feed_chicken", "wheat", "corn", "barley" };
                for (int i = 0; i < acceptedFeedIds.Length; i++)
                {
                    string id = acceptedFeedIds[i];
                    if (inv != null && inv.RemoveItem(id, 1))
                    {
                        consumed = true;
                        break;
                    }
                    if (storage != null && storage.TryWithdraw(FarmStorageKind.Barn, id, 1) > 0)
                    {
                        consumed = true;
                        break;
                    }
                }
            }

            if (!consumed)
            {
                ToastNotificationUI.Show("Yem doldurmak için Tavuk Yemi (veya Buğday/Mısır) gerekli!", ToastType.Warning);
                return false;
            }

            _feedLevel = 1.0f;
            RefreshSupplyAndEggVisuals();
            ToastNotificationUI.Show("Kümes yemliği dolduruldu (%100)!", ToastType.Success);
            return true;
        }

        public bool TryRefillWater()
        {
            if (_waterLevel >= 0.99f)
            {
                ToastNotificationUI.Show("Kümes suluğu zaten tamamen dolu!", ToastType.Info);
                return false;
            }

            // If player has a WateringCanState with water, spend 1 sip nicely; otherwise allow fresh bucket fill!
            WateringCanState can = FindAnyObjectByType<WateringCanState>();
            if (can != null && can.CurrentWater > 0 && !GameTestMode.UnlimitedResources)
            {
                can.TryConsumeWater(1);
            }

            _waterLevel = 1.0f;
            RefreshSupplyAndEggVisuals();
            ToastNotificationUI.Show("Kümes suluğu taze suyla dolduruldu (%100)!", ToastType.Success);
            return true;
        }

        public int CollectPendingEggs(int maxToCollect)
        {
            int take = Mathf.Clamp(maxToCollect, 0, _pendingEggs);
            if (take <= 0) return 0;
            _pendingEggs -= take;
            RefreshSupplyAndEggVisuals();
            return take;
        }

        private void PruneDeadChickens()
        {
            for (int i = _pairedChickens.Count - 1; i >= 0; i--)
            {
                if (_pairedChickens[i] == null)
                {
                    _pairedChickens.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Builds the interior wooden roosting perches (2 tiered bars = 8 perch slots),
        /// the interactive Feed Trough & Water Trough with dynamic fill levels, and nest box 3D egg visuals.
        /// </summary>
        public void EnsureCoopPropsBuilt()
        {
            if (_propsBuilt) return;
            _propsBuilt = true;

            Transform existingProps = transform.Find("CoopInteractiveProps");
            if (existingProps != null)
            {
                Destroy(existingProps.gameObject);
            }

            GameObject propsRoot = new GameObject("CoopInteractiveProps");
            propsRoot.transform.SetParent(transform, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodMat = CreateMat(lit, new Color(0.46f, 0.30f, 0.17f, 1f), 0.18f);
            Material darkWoodMat = CreateMat(lit, new Color(0.34f, 0.21f, 0.12f, 1f), 0.14f);
            Material grainMat = CreateMat(lit, new Color(0.86f, 0.68f, 0.24f, 1f), 0.12f);
            Material waterMat = CreateMat(lit, new Color(0.18f, 0.62f, 0.84f, 0.85f), 0.90f);
            Material eggMat = CreateMat(lit, new Color(0.96f, 0.92f, 0.82f, 1f), 0.35f);

            // 1. Two-tier wooden Roosting Perches ("Tünekler") along interior back wall (Z = -1.35 & -1.72)
            BuildPerches(propsRoot.transform, woodMat, darkWoodMat);

            // 2. Interactive Feed Trough ("Kümes Yemliği") cleanly inside the -2.55 wire wall
            BuildSupplyTrough(
                propsRoot.transform,
                "CoopFeedTrough",
                new Vector3(-1.25f, 0.20f, 0.15f),
                CoopSupplyKind.Feed,
                darkWoodMat,
                grainMat,
                out _feedFillVisual,
                out _feedFullScale,
                out _feedBaseY);

            // 3. Interactive Water Trough ("Kümes Suluğu") beside feed trough
            BuildSupplyTrough(
                propsRoot.transform,
                "CoopWaterTrough",
                new Vector3(0.10f, 0.20f, 0.15f),
                CoopSupplyKind.Water,
                darkWoodMat,
                waterMat,
                out _waterFillVisual,
                out _waterFullScale,
                out _waterBaseY);

            // 4. Visible 3D eggs resting inside the raised red-lidded Nest Box cubbies (measured shelf Y=1.43..1.48, X=-3.05)
            BuildNestEggVisuals(propsRoot.transform, eggMat);

            RefreshSupplyAndEggVisuals();
        }

        private void BuildPerches(Transform parent, Material woodMat, Material darkWoodMat)
        {
            _perchSlots.Clear();
            GameObject perchRoot = new GameObject("RoostingPerches");
            perchRoot.transform.SetParent(parent, false);

            // Lower perch bar (Y=0.68, Z=-1.35) & Upper perch bar (Y=1.02, Z=-1.72), X from -0.95 to +1.45 (cleanly inside!)
            float barCenterX = 0.25f;
            float barLen = 2.40f;
            float[] barYs = { 0.68f, 1.02f };
            float[] barZs = { -1.35f, -1.72f };

            for (int row = 0; row < 2; row++)
            {
                GameObject bar = CreateVisualPrimitive(PrimitiveType.Cube, $"PerchBar_{row}", perchRoot.transform,
                    new Vector3(barCenterX, barYs[row], barZs[row]),
                    new Vector3(barLen, 0.06f, 0.07f), woodMat);

                // 4 cozy perch seats per bar = 8 total slots facing forward (+Z) into the coop!
                for (int s = 0; s < 4; s++)
                {
                    float sx = Mathf.Lerp(barCenterX - 0.95f, barCenterX + 0.95f, s / 3f);
                    GameObject slotGo = new GameObject($"PerchSlot_{row}_{s}");
                    slotGo.transform.SetParent(perchRoot.transform, false);
                    slotGo.transform.localPosition = new Vector3(sx, barYs[row] + 0.03f, barZs[row]);
                    slotGo.transform.localRotation = Quaternion.identity; // Faces +Z into coop
                    _perchSlots.Add(slotGo.transform);
                }
            }

            // Two slanted side A-frame support rails connecting floor -> lower perch -> upper perch
            float[] railXs = { barCenterX - 1.12f, barCenterX + 1.12f };
            for (int r = 0; r < railXs.Length; r++)
            {
                GameObject rail = CreateVisualPrimitive(PrimitiveType.Cube, $"PerchRail_{r}", perchRoot.transform,
                    new Vector3(railXs[r], 0.68f, -1.45f),
                    new Vector3(0.08f, 1.28f, 0.08f), darkWoodMat);
                rail.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            }
        }

        private void BuildSupplyTrough(
            Transform parent,
            string objName,
            Vector3 localPos,
            CoopSupplyKind kind,
            Material frameMat,
            Material fillMat,
            out Transform fillTf,
            out Vector3 fullScale,
            out float baseY)
        {
            GameObject trough = new GameObject(objName);
            trough.transform.SetParent(parent, false);
            trough.transform.localPosition = localPos;

            // Wooden box frame (1.10m wide x 0.26m tall x 0.44m deep)
            CreateVisualPrimitive(PrimitiveType.Cube, "Base", trough.transform, new Vector3(0f, 0.04f, 0f), new Vector3(1.10f, 0.08f, 0.44f), frameMat);
            CreateVisualPrimitive(PrimitiveType.Cube, "WallF", trough.transform, new Vector3(0f, 0.14f, 0.19f), new Vector3(1.10f, 0.22f, 0.06f), frameMat);
            CreateVisualPrimitive(PrimitiveType.Cube, "WallB", trough.transform, new Vector3(0f, 0.14f, -0.19f), new Vector3(1.10f, 0.22f, 0.06f), frameMat);
            CreateVisualPrimitive(PrimitiveType.Cube, "WallL", trough.transform, new Vector3(-0.52f, 0.14f, 0f), new Vector3(0.06f, 0.22f, 0.44f), frameMat);
            CreateVisualPrimitive(PrimitiveType.Cube, "WallR", trough.transform, new Vector3(0.52f, 0.14f, 0f), new Vector3(0.06f, 0.22f, 0.44f), frameMat);

            // Dynamic fill bar (grain pile or water surface)
            GameObject fillGo = CreateVisualPrimitive(PrimitiveType.Cube, "Fill", trough.transform,
                new Vector3(0f, 0.15f, 0f), new Vector3(0.98f, 0.14f, 0.32f), fillMat);
            fillTf = fillGo.transform;
            fullScale = fillTf.localScale;
            baseY = 0.08f;

            // Generous [E] interactable trigger
            BoxCollider trig = trough.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.55f, 0f);
            trig.size = new Vector3(1.25f, 1.35f, 1.15f);

            CoopSupplyTroughInteractable interactable = trough.AddComponent<CoopSupplyTroughInteractable>();
            interactable.Configure(this, kind);
        }

        private void BuildNestEggVisuals(Transform parent, Material eggMat)
        {
            _eggVisuals.Clear();
            GameObject nestEggRoot = new GameObject("NestEggsVisual");
            nestEggRoot.transform.SetParent(parent, false);
            // Exact measured raised nest box straw shelf under the red lid (X: -3.19..-2.92, Y: 1.43..1.48, Z: -1.54..+0.19)
            nestEggRoot.transform.localPosition = new Vector3(-3.04f, 1.50f, -0.68f);

            for (int i = 0; i < 8; i++)
            {
                int row = i / 4;
                int col = i % 4;
                Vector3 pos = new Vector3((row - 0.5f) * 0.14f, 0f, (col - 1.5f) * 0.36f);
                GameObject egg = CreateVisualPrimitive(PrimitiveType.Sphere, $"NestEgg_{i}", nestEggRoot.transform,
                    pos, new Vector3(0.085f, 0.115f, 0.085f), eggMat);
                egg.SetActive(false);
                _eggVisuals.Add(egg);
            }
        }

        private void RefreshSupplyAndEggVisuals()
        {
            if (_feedFillVisual != null)
            {
                bool hasFeed = _feedLevel > 0.01f;
                _feedFillVisual.gameObject.SetActive(hasFeed);
                if (hasFeed)
                {
                    float h = _feedFullScale.y * Mathf.Clamp01(_feedLevel);
                    _feedFillVisual.localScale = new Vector3(_feedFullScale.x, h, _feedFullScale.z);
                    _feedFillVisual.localPosition = new Vector3(0f, _feedBaseY + h * 0.5f, 0f);
                }
            }

            if (_waterFillVisual != null)
            {
                bool hasWater = _waterLevel > 0.01f;
                _waterFillVisual.gameObject.SetActive(hasWater);
                if (hasWater)
                {
                    float h = _waterFullScale.y * Mathf.Clamp01(_waterLevel);
                    _waterFillVisual.localScale = new Vector3(_waterFullScale.x, h, _waterFullScale.z);
                    _waterFillVisual.localPosition = new Vector3(0f, _waterBaseY + h * 0.5f, 0f);
                }
            }

            for (int i = 0; i < _eggVisuals.Count; i++)
            {
                if (_eggVisuals[i] != null)
                {
                    _eggVisuals[i].SetActive(i < _pendingEggs);
                }
            }
        }

        private static GameObject CreateVisualPrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Material CreateMat(Shader shader, Color col, float smoothness)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }
    }
}
