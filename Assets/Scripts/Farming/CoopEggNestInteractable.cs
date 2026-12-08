using FarmASU.Core;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Attached to the rear/side nesting box ("folluk kapısı") of chicken_coop_custom.
    /// Delegates egg production (1 egg per paired chicken every 10 in-game hours while Feed & Water > 0)
    /// to ChickenCoopController on the parent coop root, auto-registers the "egg" ItemDefinition if missing,
    /// and lets the player collect eggs with [E].
    /// </summary>
    public class CoopEggNestInteractable : MonoBehaviour, IInteractable
    {
        public const string EggItemId = "egg";

        private static ItemDefinition s_runtimeEggItem;
        private static Sprite s_runtimeEggIcon;

        private ChickenCoopController _coop;

        public int EffectiveChickenCount => EnsureCoop() != null ? _coop.PairedChickenCount : 0;
        public int PendingEggs => EnsureCoop() != null ? _coop.PendingEggs : 0;

        public string InteractionPrompt
        {
            get
            {
                ChickenCoopController coop = EnsureCoop();
                if (coop == null) return "Folluk — Yumurtaları Topla";

                int chickens = coop.PairedChickenCount;
                int feedPct = Mathf.RoundToInt(coop.FeedLevel * 100f);
                int waterPct = Mathf.RoundToInt(coop.WaterLevel * 100f);

                if (chickens <= 0)
                {
                    return "Folluk — Tavuk Yok (Kümese Tavuk Ekle)";
                }

                if (coop.PendingEggs > 0)
                {
                    return $"Folluk — {coop.PendingEggs} Yumurta Topla ({chickens} Tavuk • Yem %{feedPct} • Su %{waterPct})";
                }

                if (!coop.HasFeedAndWater)
                {
                    string missing = (feedPct <= 0 && waterPct <= 0) ? "Yem ve Su Bitti!" : (feedPct <= 0 ? "Yem Bitti!" : "Su Bitti!");
                    return $"Folluk — {missing} (Önce Kümes İçinden Doldur)";
                }

                float remHours = coop.HoursUntilNextEgg;
                string remLabel = remHours >= 1f
                    ? $"{remHours:0.0} sa"
                    : $"{Mathf.Max(1, Mathf.RoundToInt(remHours * 60f))} dk";
                return $"Folluk — {chickens} Tavuk Üretiyor ({remLabel} kaldı • Yem %{feedPct} • Su %{waterPct})";
            }
        }

        private void Awake()
        {
            EnsureEggItemRegistered();
            EnsureCoop();
        }

        private void Start()
        {
            EnsureEggItemRegistered();
            EnsureCoop();
        }

        private ChickenCoopController EnsureCoop()
        {
            if (_coop != null) return _coop;
            Transform coopRoot = transform.parent != null ? transform.parent : transform;
            _coop = coopRoot.GetComponent<ChickenCoopController>();
            if (_coop == null && Application.isPlaying)
            {
                _coop = coopRoot.gameObject.AddComponent<ChickenCoopController>();
            }
            return _coop;
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            ChickenCoopController coop = EnsureCoop();
            if (coop == null) return;

            int chickens = coop.PairedChickenCount;
            if (chickens <= 0)
            {
                ToastNotificationUI.Show("Bu kümese bağlı tavuk yok! HAYVANLAR menüsünden tavuk yerleştir.", ToastType.Warning);
                return;
            }

            if (coop.PendingEggs <= 0)
            {
                if (!coop.HasFeedAndWater)
                {
                    ToastNotificationUI.Show("Kümesin yemi veya suyu bitmiş! Yumurta üretimi için içerideki yemlik ve suluğu doldur.", ToastType.Warning);
                }
                else
                {
                    ToastNotificationUI.Show($"Henüz toplanacak yumurta yok ({chickens} tavuk üretiyor, ~{coop.HoursUntilNextEgg:0.0} oyun saati kaldı).", ToastType.Info);
                }
                return;
            }

            InventoryController inventory = FindAnyObjectByType<InventoryController>();
            if (inventory == null)
            {
                ToastNotificationUI.Show("Envanter bulunamadı!", ToastType.Warning);
                return;
            }

            ItemDefinition eggDef = EnsureEggItemRegistered();
            if (eggDef == null)
            {
                ToastNotificationUI.Show("Yumurta eşya tanımı (egg) oluşturulamadı!", ToastType.Warning);
                return;
            }

            int available = coop.PendingEggs;
            int unadded = inventory.TryAddItem(eggDef, available);
            int collected = available - unadded;
            if (collected <= 0)
            {
                ToastNotificationUI.Show("Çanta dolu! Önce çantanda yer açmalısın.", ToastType.Warning);
                return;
            }

            coop.CollectPendingEggs(collected);
            FarmProgressionManager.EnsureInstance()?.AddXP(collected * 2);
            StarterQuestManager.Instance?.NotifyAnimalProductCollected(EggItemId);
            ToastNotificationUI.Show($"Folluktan +{collected} {eggDef.DisplayName} toplandı!", ToastType.Success, eggDef.Icon);
        }

        /// <summary>
        /// Guarantees that the "egg" ("Yumurta") ItemDefinition exists and is registered in ItemDatabase
        /// with a crisp egg icon sprite so collecting, inventory, barn storage, and selling always work.
        /// </summary>
        public static ItemDefinition EnsureEggItemRegistered()
        {
            ItemDatabase db = ResolveDatabase();
            if (db != null)
            {
                ItemDefinition existing = db.GetItem(EggItemId);
                if (existing != null)
                {
                    return existing;
                }
            }

            if (s_runtimeEggItem == null)
            {
                s_runtimeEggItem = ScriptableObject.CreateInstance<ItemDefinition>();
                s_runtimeEggItem.name = "Item_egg";
                s_runtimeEggItem.Initialize(
                    EggItemId,
                    "Yumurta",
                    99,
                    GetOrCreateEggIcon(),
                    null,
                    ItemCategory.AnimalProduct,
                    "Tavuk kümesinden toplanmış taze köy yumurtası.",
                    22);
            }

            if (db != null)
            {
                db.RegisterRuntimeItem(s_runtimeEggItem);
            }

            return s_runtimeEggItem;
        }

        private static ItemDatabase ResolveDatabase()
        {
            ItemDatabase db = Resources.Load<ItemDatabase>("ItemDatabase");
            if (db != null) return db;

            HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
            if (hb != null && hb.ItemDatabase != null) return hb.ItemDatabase;

            ItemDatabase[] all = Resources.FindObjectsOfTypeAll<ItemDatabase>();
            return all != null && all.Length > 0 ? all[0] : null;
        }

        private static Sprite GetOrCreateEggIcon()
        {
            if (s_runtimeEggIcon != null) return s_runtimeEggIcon;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color shellLight = new Color(0.99f, 0.96f, 0.88f, 1f);
            Color shellBase = new Color(0.93f, 0.86f, 0.74f, 1f);
            Color shellShade = new Color(0.76f, 0.65f, 0.50f, 1f);
            Color outline = new Color(0.45f, 0.34f, 0.22f, 1f);

            float cx = size * 0.5f;
            float cy = size * 0.48f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float ny = (y - cy) / (size * 0.38f); // -1 bottom .. +1 top
                    // Taper narrower toward the top (+ny) for authentic ovoid egg silhouette
                    float taper = Mathf.Lerp(1.06f, 0.72f, (ny + 1f) * 0.5f);
                    float nx = (x - cx) / (size * 0.28f * taper);
                    float r2 = nx * nx + ny * ny;

                    if (r2 > 1.08f)
                    {
                        tex.SetPixel(x, y, clear);
                    }
                    else if (r2 > 0.92f)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else
                    {
                        float shadeT = Mathf.Clamp01((nx * 0.45f - ny * 0.35f + 0.5f));
                        Color col = Color.Lerp(shellBase, shellShade, shadeT * 0.65f);
                        // Soft glossy top-left highlight
                        float hx = (nx + 0.32f);
                        float hy = (ny - 0.30f);
                        float hl = Mathf.Exp(-(hx * hx + hy * hy) * 5.5f);
                        col = Color.Lerp(col, shellLight, hl * 0.85f);
                        tex.SetPixel(x, y, col);
                    }
                }
            }

            tex.Apply();
            s_runtimeEggIcon = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            s_runtimeEggIcon.name = "Icon_egg";
            return s_runtimeEggIcon;
        }
    }
}
