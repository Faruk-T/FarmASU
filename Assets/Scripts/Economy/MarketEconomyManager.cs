using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Economy
{
    /// <summary>
    /// Phase 3 Seasonal Economy & Daily Market Fluctuation Engine ("Mevsimsel Pazar Borsası"):
    /// - Computes deterministic daily & seasonal price multipliers for all farm crops, animal goods,
    ///   and processed bakery/dairy/sugar items.
    /// - Highlights 2 Daily Hot Export Products ("Günün Gözde Ürünleri", +32% to +48% price surge!)
    ///   and notifies the player each morning so strategic selling & Farm Truck bulk delivery pay big.
    /// </summary>
    public class MarketEconomyManager : MonoBehaviour
    {
        public static MarketEconomyManager Instance { get; private set; }

        private static readonly string[] TrackedMarketItems =
        {
            "wheat", "barley", "corn", "tomato", "sugarcane", "strawberry",
            "apple", "cherry", "egg", "cow_milk", "wool", "honey",
            "bread", "cornbread", "cookie", "apple_pie",
            "cream", "butter", "cheese", "brown_sugar", "white_sugar", "syrup", "cherry_jam"
        };

        private int _cachedDay = -1;
        private FarmSeason _cachedSeason = FarmSeason.Spring;
        private readonly Dictionary<string, float> _dailyMultipliers = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private string _hotItemA = "wheat";
        private string _hotItemB = "bread";
        private bool _announcedFirstDay;

        public string HotItemA => _hotItemA;
        public string HotItemB => _hotItemB;

        public event Action OnMarketPricesUpdated;

        public static MarketEconomyManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            MarketEconomyManager existing = FindAnyObjectByType<MarketEconomyManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[MarketEconomyManager]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MarketEconomyManager>();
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
            RefreshIfDayChanged(announceToast: false);
        }

        private void Update()
        {
            RefreshIfDayChanged(announceToast: _announcedFirstDay);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void RefreshIfDayChanged(bool announceToast)
        {
            int day = TimeManager.Instance != null ? Mathf.Max(1, TimeManager.Instance.Day) : 1;
            FarmSeason season = SeasonAtmosphereController.Instance != null
                ? SeasonAtmosphereController.Instance.ActiveSeason
                : SeasonAtmosphereController.GetSeasonForDay(day);

            if (day == _cachedDay && season == _cachedSeason && _dailyMultipliers.Count > 0)
            {
                return;
            }

            bool isNewDayTransition = _cachedDay > 0 && day != _cachedDay;
            _cachedDay = day;
            _cachedSeason = season;
            RebuildDailyPrices(day, season);
            OnMarketPricesUpdated?.Invoke();

            if (!_announcedFirstDay)
            {
                _announcedFirstDay = true;
            }
            else if (announceToast && isNewDayTransition)
            {
                ToastNotificationUI.Show($"Pazar Borsası: {GetDailyHotSummaryText()}", ToastType.Info);
            }
        }

        private void RebuildDailyPrices(int day, FarmSeason season)
        {
            _dailyMultipliers.Clear();

            // Deterministic daily RNG so reloading the same day keeps identical fair market rates
            System.Random rng = new System.Random(day * 7919 + ((int)season + 1) * 104729);

            // Pick 2 distinct hot products (favoring seasonal specialties!)
            List<string> seasonalPool = GetSeasonalFavorites(season);
            _hotItemA = seasonalPool[rng.Next(seasonalPool.Count)];
            _hotItemB = TrackedMarketItems[rng.Next(TrackedMarketItems.Length)];
            if (string.Equals(_hotItemA, _hotItemB, StringComparison.OrdinalIgnoreCase))
            {
                _hotItemB = TrackedMarketItems[(Array.IndexOf(TrackedMarketItems, _hotItemA) + 5) % TrackedMarketItems.Length];
            }

            for (int i = 0; i < TrackedMarketItems.Length; i++)
            {
                string id = TrackedMarketItems[i];
                float mult = 0.90f + (float)rng.NextDouble() * 0.24f; // natural 0.90x .. 1.14x wave

                if (IsSeasonalFavorite(id, season))
                {
                    mult += 0.14f;
                }

                if (string.Equals(id, _hotItemA, StringComparison.OrdinalIgnoreCase))
                {
                    mult = 1.36f + (float)rng.NextDouble() * 0.12f; // +36% .. +48%
                }
                else if (string.Equals(id, _hotItemB, StringComparison.OrdinalIgnoreCase))
                {
                    mult = 1.30f + (float)rng.NextDouble() * 0.10f; // +30% .. +40%
                }

                _dailyMultipliers[id] = Mathf.Clamp(mult, 0.85f, 1.50f);
            }
        }

        public static float GetPriceMultiplier(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 1f;
            MarketEconomyManager mgr = Instance != null ? Instance : EnsureInstance();
            if (mgr == null) return 1f;
            mgr.RefreshIfDayChanged(announceToast: false);
            return mgr._dailyMultipliers.TryGetValue(itemId, out float m) ? m : 1f;
        }

        public static int GetDynamicSellPrice(ItemDefinition item)
        {
            if (item == null || item.SellPrice <= 0) return 0;
            return GetDynamicSellPrice(item.Id, item.SellPrice);
        }

        public static int GetDynamicSellPrice(string itemId, int baseSellPrice)
        {
            if (baseSellPrice <= 0) return 0;
            float mult = GetPriceMultiplier(itemId);
            return Mathf.Max(1, Mathf.RoundToInt(baseSellPrice * mult));
        }

        public static bool IsHotProduct(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || Instance == null) return false;
            return string.Equals(itemId, Instance._hotItemA, StringComparison.OrdinalIgnoreCase)
                || string.Equals(itemId, Instance._hotItemB, StringComparison.OrdinalIgnoreCase);
        }

        public static string FormatTrendSuffixRich(string itemId)
        {
            float mult = GetPriceMultiplier(itemId);
            int pct = Mathf.RoundToInt((mult - 1f) * 100f);
            if (pct >= 25) return $" <color=#1C8E34>▲+%{pct}!</color>";
            if (pct >= 5)  return $" <color=#2D7F38>▲+%{pct}</color>";
            if (pct <= -5) return $" <color=#A63A2B>▼-%{Mathf.Abs(pct)}</color>";
            return string.Empty;
        }

        public string GetDailyHotSummaryText()
        {
            RefreshIfDayChanged(announceToast: false);
            ItemDatabase db = FruitTreeCatalog.ResolveItemDatabase();
            string nameA = ResolveDisplayName(db, _hotItemA);
            string nameB = ResolveDisplayName(db, _hotItemB);
            int pctA = Mathf.RoundToInt((GetPriceMultiplier(_hotItemA) - 1f) * 100f);
            int pctB = Mathf.RoundToInt((GetPriceMultiplier(_hotItemB) - 1f) * 100f);
            return $"{GetSeasonTurkishName(_cachedSeason)} Borsası: {nameA} (+%{pctA}) & {nameB} (+%{pctB})";
        }

        private static string ResolveDisplayName(ItemDatabase db, string itemId)
        {
            if (db != null)
            {
                ItemDefinition def = db.GetItem(itemId);
                if (def != null && !string.IsNullOrEmpty(def.DisplayName)) return def.DisplayName;
            }
            return itemId;
        }

        private static List<string> GetSeasonalFavorites(FarmSeason season)
        {
            switch (season)
            {
                case FarmSeason.Summer: return new List<string> { "tomato", "sugarcane", "cherry", "cream", "syrup" };
                case FarmSeason.Autumn: return new List<string> { "corn", "barley", "bread", "cornbread", "cheese", "apple_pie" };
                case FarmSeason.Winter: return new List<string> { "cookie", "butter", "cheese", "bread", "wool", "cherry_jam" };
                default:                return new List<string> { "strawberry", "wheat", "apple", "honey", "egg" };
            }
        }

        private static bool IsSeasonalFavorite(string itemId, FarmSeason season)
        {
            List<string> list = GetSeasonalFavorites(season);
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], itemId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static string GetSeasonTurkishName(FarmSeason season)
        {
            switch (season)
            {
                case FarmSeason.Summer: return "Yaz";
                case FarmSeason.Autumn: return "Sonbahar";
                case FarmSeason.Winter: return "Kış";
                default:                return "Bahar";
            }
        }
    }
}
