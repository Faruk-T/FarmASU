using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Economy
{
    public enum VillagerId
    {
        MuhtarKazim = 0,
        FirinciHasan = 1,
        HatceNine = 2,
        PazarciAyse = 3,
        LazTemel = 4,
        PastaciZeynep = 5
    }

    public readonly struct VillagerProfileDef
    {
        public readonly VillagerId Id;
        public readonly string DisplayName;
        public readonly string RoleTitle;
        public readonly string Motto;
        public readonly string PerkName;
        public readonly string PerkDescription;
        public readonly string NextGiftHint;
        public readonly Color32 PortraitBg;
        public readonly Color32 AccentColor;
        public readonly string Initials;
        public readonly string[] RankUpQuotes;

        public VillagerProfileDef(
            VillagerId id,
            string displayName,
            string roleTitle,
            string motto,
            string perkName,
            string perkDescription,
            string nextGiftHint,
            Color32 portraitBg,
            Color32 accentColor,
            string initials,
            string[] rankUpQuotes)
        {
            Id = id;
            DisplayName = displayName;
            RoleTitle = roleTitle;
            Motto = motto;
            PerkName = perkName;
            PerkDescription = perkDescription;
            NextGiftHint = nextGiftHint;
            PortraitBg = portraitBg;
            AccentColor = accentColor;
            Initials = initials;
            RankUpQuotes = rankUpQuotes;
        }
    }

    /// <summary>
    /// Phase 2 Living Village Friendship & Trust System:
    /// - Tracks 5-tier Trust Levels (Seviye 1: Yabancı -> Seviye 5: Köyün Canı) for 6 iconic villagers
    /// - Completing Order Board deliveries (+18 Güven) and Village Visitor sales (+25 Güven) builds trust
    /// - Unlocks real economy perks: Order Gold bonus, Bakery/Dairy/Gourmet bonuses, XP bonus, Shop discount,
    ///   and tangible Rank-Up gifts (Gold, Kalas, Civata) with Turkish dialect celebration banners!
    /// </summary>
    public class VillageRelationshipManager : MonoBehaviour
    {
        private const string PrefsKeyPrefix = "FarmASU_VillageTrust_v1_";
        public static readonly int[] RankThresholds = { 0, 40, 100, 190, 320 }; // Ranks 1..5
        public static readonly string[] RankTitles = { "Yabancı", "Tanıdık", "Ahbap", "Dost", "Köyün Canı" };

        public static VillageRelationshipManager Instance { get; private set; }

        public event Action OnRelationshipsChanged;

        public static readonly VillagerProfileDef[] Profiles =
        {
            new VillagerProfileDef(
                VillagerId.MuhtarKazim,
                "Muhtar Kazım",
                "Köy Muhtarı",
                "\"Resmi mühürlü konuşurum yeğenim, işini düzgün yapanı baş tacı ederiz!\"",
                "Muhtarlık Teşviği",
                "Tüm Sipariş Panosu teslimatlarında ekstra Altın bonusu (+%5 / seviye).",
                "Seviye Hediyesi: +60g → +240g Muhtarlık Ödülü",
                new Color32(142, 74, 42, 255),
                new Color32(246, 206, 98, 255),
                "MK",
                new[]
                {
                    "\"Aferin yeğenim, gözüme girmeye başladın! Muhtarlıktan ufak bir teşvik sana!\"",
                    "\"Helal olsun! Artık köyün en güvenilir çiftçisisin, panodaki ödüllerin arttı!\"",
                    "\"Sen dedenden bile hızlı çıktın be! Köy meclisi adına bu ödül senin hakkın!\"",
                    "\"Vadinin gururusun evlat! Artık bu köyün baş tacı, can dostumuzsun!\""
                }),

            new VillagerProfileDef(
                VillagerId.FirinciHasan,
                "Fırıncı Hasan Usta",
                "Taş Fırın Ustası",
                "\"Sabah ezanıyla fırını yakarım, taze buğdayı kokusundan tanırım!\"",
                "Fırıncı Bereketi",
                "Ekmek, Mısır Ekmeği ve Elmalı Turta satışlarında ekstra Altın (+%7 / seviye).",
                "Seviye Hediyesi: +50g → +200g Fırın Payı",
                new Color32(176, 108, 48, 255),
                new Color32(252, 224, 152, 255),
                "HU",
                new[]
                {
                    "\"Usta işi buğday getiriyorsun! Al bakalım fırının siftahından payın!\"",
                    "\"Senin ürünlerle ekmekler iki kat kabarıyor, bundan sonra ekstra ödeme benden!\"",
                    "\"Taş fırın senin sayende tüm köye nam saldı evlat, helali hoş olsun!\"",
                    "\"Hasan Usta'nın baş kalfası sensin artık, ömürlük bereket seninle olsun!\""
                }),

            new VillagerProfileDef(
                VillagerId.HatceNine,
                "Hatçe Nine",
                "Köyün Bilge Ninesi",
                "\"Ula haylaz, ninenin hayır duasını alanın tarlası hiç kurumaz gari!\"",
                "Ninenin Hayır Duası",
                "Tüm sipariş ve köylü satışlarından ekstra XP kazancı (+%8 / seviye).",
                "Seviye Hediyesi: +25 → +80 Bonus XP & Altın",
                new Color32(118, 72, 114, 255),
                new Color32(242, 202, 232, 255),
                "HN",
                new[]
                {
                    "\"Gözüm tuttu seni evlat! Al şu ninenin harçlığını da yüzün gülsün bakem!\"",
                    "\"Maşallah elin çok bereketliymiş gari, her işinden daha çok tecrübe kaparsın!\"",
                    "\"Senin gibi çalışkan torun her köye lazım, ninenin duası hep arkanda!\"",
                    "\"Öz torunum gibisin artık! Bu vadinin en bilge çiftçisi oldun çıktın!\""
                }),

            new VillagerProfileDef(
                VillagerId.PazarciAyse,
                "Pazarcı Ayşe Teyze",
                "Köy Pazarı & Tüccar",
                "\"Taze mal getirirsen indirim benden, çürük çıkarsa karışmam ha!\"",
                "Esnaf İndirimi",
                "Tüccar Mağazasında tüm tohum ve ürünlerde kalıcı indirim (-%5 / seviye, maks -%20).",
                "Seviye Hediyesi: Kalıcı Mağaza İndirimi + Altın",
                new Color32(52, 134, 152, 255),
                new Color32(186, 240, 248, 255),
                "AT",
                new[]
                {
                    "\"Alışverişimiz daim olsun gari! Mağazada sana özel indirim başlattım!\"",
                    "\"Senin gibi düzenli tedarikçiye can feda, mağaza indirimini artırdım!\"",
                    "\"Köy pazarının yıldızı oldun! Artık maliyetine yakın fiyatla alışveriş yaparsın!\"",
                    "\"Baş tacısın yeğenim! En yüksek esnaf indirimi (-%20) ömür boyu senin!\""
                }),

            new VillagerProfileDef(
                VillagerId.LazTemel,
                "Laz Temel Ağa",
                "Usta Marangoz & Tamirci",
                "\"Uyy uşağum sağlam kalasla civata olmadan bu çiftlik ayakta durur mu daa!\"",
                "Marangoz Desteği",
                "Yumurta, Süt, Peynir ve Yün satışlarında ekstra Altın (+%7 / seviye) + seviye atlayınca Kalas & Civata hediyesi!",
                "Seviye Hediyesi: Ambara +2 Kalas & +2 Civata",
                new Color32(74, 112, 72, 255),
                new Color32(216, 238, 174, 255),
                "LT",
                new[]
                {
                    "\"Uyy uşağum helal olsun! Ambara birkaç sağlam kalasla civata bıraktum daa!\"",
                    "\"Seninle iş yapmak keyiftir! Malzeme stoğunu yine doldurdum, güle güle kullan!\"",
                    "\"Çiftliğin maşallah kale gibi oldu uşağum, benden sana usta hediyesi!\"",
                    "\"Karadeniz'den bu vadiye senin gibisi gelmedi daa! Baş üstünde yerin var!\""
                }),

            new VillagerProfileDef(
                VillagerId.PastaciZeynep,
                "Pastacı Zeynep",
                "Tatlı & Gurme Ustası",
                "\"Taze krema, tereyağı ve kiraz reçeli olmadan o pasta asla kabarmaz!\"",
                "Gurme Ustalığı",
                "Krema, Tereyağı, Şeker, Kurabiye, Şurup ve Kiraz Reçeli satışlarında ekstra Altın (+%8 / seviye).",
                "Seviye Hediyesi: +75g → +280g Gurme Ödülü",
                new Color32(174, 68, 92, 255),
                new Color32(252, 212, 222, 255),
                "PZ",
                new[]
                {
                    "\"Tariflerim senin ürünlerinle şahlandı! Küçük bir teşekkür hediyesi benden!\"",
                    "\"Kasabadan bile tatlılarımı sormaya başladılar, gurme payını yükselttim!\"",
                    "\"Seninle bu vadi tam bir lezzet merkezi oldu, ellerine sağlık!\"",
                    "\"En büyük iş ortağım ve dostumsun! Gurme ürünlerde en yüksek prim artık senin!\""
                })
        };

        private readonly int[] _trustPoints = new int[6];

        public static VillageRelationshipManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            VillageRelationshipManager existing = FindAnyObjectByType<VillageRelationshipManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[VillageRelationshipManager]");
            Instance = go.AddComponent<VillageRelationshipManager>();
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
            LoadFromPrefs();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ResetForNewGame()
        {
            for (int i = 0; i < _trustPoints.Length; i++)
            {
                _trustPoints[i] = 0;
                PlayerPrefs.SetInt(PrefsKeyPrefix + i, 0);
            }
            PlayerPrefs.Save();
            OnRelationshipsChanged?.Invoke();
        }

        public int[] ExportTrustPointsForSave()
        {
            int[] copy = new int[_trustPoints.Length];
            Array.Copy(_trustPoints, copy, _trustPoints.Length);
            return copy;
        }

        public void LoadTrustPointsFromSave(int[] savedPoints)
        {
            for (int i = 0; i < _trustPoints.Length; i++)
            {
                int val = (savedPoints != null && i < savedPoints.Length) ? Mathf.Max(0, savedPoints[i]) : 0;
                _trustPoints[i] = val;
                PlayerPrefs.SetInt(PrefsKeyPrefix + i, val);
            }
            PlayerPrefs.Save();
            OnRelationshipsChanged?.Invoke();
        }

        private void LoadFromPrefs()
        {
            for (int i = 0; i < _trustPoints.Length; i++)
            {
                _trustPoints[i] = Mathf.Max(0, PlayerPrefs.GetInt(PrefsKeyPrefix + i, 0));
            }
        }

        private void SaveVillager(VillagerId id)
        {
            int idx = (int)id;
            PlayerPrefs.SetInt(PrefsKeyPrefix + idx, _trustPoints[idx]);
            PlayerPrefs.Save();
        }

        public int GetTrustPoints(VillagerId id) => _trustPoints[(int)id];

        /// <summary>Returns Rank 1..5.</summary>
        public int GetRank(VillagerId id)
        {
            int pts = _trustPoints[(int)id];
            int rank = 1;
            for (int i = 1; i < RankThresholds.Length; i++)
            {
                if (pts >= RankThresholds[i]) rank = i + 1;
            }
            return rank;
        }

        public string GetRankTitle(VillagerId id)
        {
            return RankTitles[Mathf.Clamp(GetRank(id) - 1, 0, RankTitles.Length - 1)];
        }

        public float GetRankProgress01(VillagerId id, out int curInRank, out int neededForNext)
        {
            int pts = _trustPoints[(int)id];
            int rank = GetRank(id);
            if (rank >= RankThresholds.Length)
            {
                curInRank = pts;
                neededForNext = RankThresholds[RankThresholds.Length - 1];
                return 1f;
            }

            int floor = RankThresholds[rank - 1];
            int ceil = RankThresholds[rank];
            curInRank = pts - floor;
            neededForNext = Mathf.Max(1, ceil - floor);
            return Mathf.Clamp01((float)curInRank / neededForNext);
        }

        /// <summary>
        /// Maps any customer/villager display name from OrderBoardManager or VillageVisitorSystem
        /// to its canonical VillagerId.
        /// </summary>
        public static bool TryResolveVillagerByName(string rawName, out VillagerId id)
        {
            id = VillagerId.MuhtarKazim;
            if (string.IsNullOrEmpty(rawName)) return false;

            string lower = rawName.ToLowerInvariant();
            if (lower.Contains("muhtar") || lower.Contains("kazım") || lower.Contains("kazim")) { id = VillagerId.MuhtarKazim; return true; }
            if (lower.Contains("hasan") || lower.Contains("fırıncı") || lower.Contains("firinci")) { id = VillagerId.FirinciHasan; return true; }
            if (lower.Contains("hatçe") || lower.Contains("hatce") || lower.Contains("nine")) { id = VillagerId.HatceNine; return true; }
            if (lower.Contains("ayşe") || lower.Contains("ayse") || lower.Contains("pazarcı") || lower.Contains("pazarci")) { id = VillagerId.PazarciAyse; return true; }
            if (lower.Contains("temel") || lower.Contains("laz")) { id = VillagerId.LazTemel; return true; }
            if (lower.Contains("zeynep") || lower.Contains("pastacı") || lower.Contains("pastaci")) { id = VillagerId.PastaciZeynep; return true; }

            // Friendly fallback: other village characters (e.g. Trakyalı Recep, Çiftçi Dede) build village-wide trust with Muhtar Kazım
            id = VillagerId.MuhtarKazim;
            return true;
        }

        public void AddTrustByName(string villagerName, int points)
        {
            if (points <= 0) return;
            if (TryResolveVillagerByName(villagerName, out VillagerId id))
            {
                AddTrust(id, points);
            }
        }

        public void AddTrust(VillagerId id, int points)
        {
            if (points <= 0) return;
            int idx = (int)id;
            int oldRank = GetRank(id);
            _trustPoints[idx] += points;
            int newRank = GetRank(id);
            SaveVillager(id);

            if (newRank > oldRank)
            {
                GrantRankUpRewards(id, newRank);
            }

            OnRelationshipsChanged?.Invoke();
        }

        private void GrantRankUpRewards(VillagerId id, int newRank)
        {
            VillagerProfileDef profile = Profiles[(int)id];
            int tierBonus = Mathf.Max(1, newRank - 1); // 1..4
            int goldGift = 45 * tierBonus;
            string extraNote = "";

            if (id == VillagerId.MuhtarKazim)
            {
                goldGift = 60 * tierBonus;
            }
            else if (id == VillagerId.PastaciZeynep)
            {
                goldGift = 70 * tierBonus;
            }
            else if (id == VillagerId.HatceNine)
            {
                int bonusXp = 20 * tierBonus;
                FarmProgressionManager.EnsureInstance()?.AddXP(bonusXp);
                extraNote = $" + {bonusXp} XP";
            }
            else if (id == VillagerId.LazTemel)
            {
                int matCount = 2;
                FarmStorageManager storage = FarmStorageManager.Instance;
                if (storage != null)
                {
                    storage.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.PlankItemId, matCount);
                    storage.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.BoltItemId, matCount);
                    extraNote = $" + {matCount} Kalas & {matCount} Civata (Ambar)";
                }
            }
            else if (id == VillagerId.PazarciAyse)
            {
                int pct = tierBonus * 5;
                extraNote = $" + Mağazada -%{pct} İndirim!";
            }

            if (ClockAndGoldHUD.Instance != null && goldGift > 0)
            {
                ClockAndGoldHUD.Instance.AddGold(goldGift);
            }

            FarmAudioAndVfxFeedback.PlayLevelUpCelebration();

            string rankName = RankTitles[Mathf.Clamp(newRank - 1, 0, RankTitles.Length - 1)];
            ToastNotificationUI.Show(
                $"♥ {profile.DisplayName} ile Güven Seviye {newRank} ({rankName})! Hediye: +{goldGift}g{extraNote}",
                ToastType.Success,
                duration: 5.0f);

            int quoteIdx = Mathf.Clamp(newRank - 2, 0, profile.RankUpQuotes.Length - 1);
            OpeningStoryIntroController.ShowVillageSpeechBanner(
                $"{profile.DisplayName.ToUpperInvariant()} • GÜVEN SV.{newRank}",
                profile.RankUpQuotes[quoteIdx],
                6.0f);
        }

        // =========================================================================
        // ACTIVE GAMEPLAY PERK MULTIPLIERS
        // =========================================================================

        /// <summary>
        /// Total Gold multiplier from villager friendships for a given item ID.
        /// </summary>
        public float GetGoldBonusMultiplier(string itemId)
        {
            float bonus = 0f;

            // Muhtar Kazım: +5% per rank above 1 on all deliveries
            bonus += (GetRank(VillagerId.MuhtarKazim) - 1) * 0.05f;

            if (!string.IsNullOrEmpty(itemId))
            {
                string key = itemId.ToLowerInvariant();
                if (key == "bread" || key == "cornbread" || key == "apple_pie")
                {
                    bonus += (GetRank(VillagerId.FirinciHasan) - 1) * 0.07f;
                }
                else if (key == "egg" || key == "cow_milk" || key == "cheese" || key == "wool")
                {
                    bonus += (GetRank(VillagerId.LazTemel) - 1) * 0.07f;
                }
                else if (key == "cream" || key == "butter" || key == "brown_sugar" || key == "white_sugar" || key == "cookie" || key == "syrup" || key == "cherry_jam")
                {
                    bonus += (GetRank(VillagerId.PastaciZeynep) - 1) * 0.08f;
                }
            }

            return 1f + bonus;
        }

        /// <summary>Hatçe Nine's XP wisdom bonus (+8% per rank above 1).</summary>
        public float GetXpBonusMultiplier()
        {
            return 1f + (GetRank(VillagerId.HatceNine) - 1) * 0.08f;
        }

        /// <summary>Pazarcı Ayşe Teyze's permanent Merchant Shop price multiplier (0.80f .. 1.0f).</summary>
        public float GetShopPriceMultiplier()
        {
            float discount = (GetRank(VillagerId.PazarciAyse) - 1) * 0.05f;
            return Mathf.Clamp(1f - discount, 0.70f, 1.0f);
        }

        public string GetActivePerkSummary(VillagerId id)
        {
            int bonusSteps = GetRank(id) - 1;
            switch (id)
            {
                case VillagerId.MuhtarKazim:
                    return bonusSteps > 0 ? $"Aktif: +%{bonusSteps * 5} Sipariş Altını" : "Sv.2'de açılır: +%5 Sipariş Altını";
                case VillagerId.FirinciHasan:
                    return bonusSteps > 0 ? $"Aktif: +%{bonusSteps * 7} Fırın Ürünleri Altını" : "Sv.2'de açılır: +%7 Fırın Altını";
                case VillagerId.HatceNine:
                    return bonusSteps > 0 ? $"Aktif: +%{bonusSteps * 8} Ekstra XP" : "Sv.2'de açılır: +%8 Ekstra XP";
                case VillagerId.PazarciAyse:
                    return bonusSteps > 0 ? $"Aktif: -%{bonusSteps * 5} Mağaza İndirimi" : "Sv.2'de açılır: -%5 Mağaza İndirimi";
                case VillagerId.LazTemel:
                    return bonusSteps > 0 ? $"Aktif: +%{bonusSteps * 7} Hayvansal Ürün + Malzeme Hediyesi" : "Sv.2'de açılır: +%7 Hayvansal + Kalas/Civata";
                case VillagerId.PastaciZeynep:
                    return bonusSteps > 0 ? $"Aktif: +%{bonusSteps * 8} Gurme Ürün Altını" : "Sv.2'de açılır: +%8 Gurme Altını";
                default:
                    return string.Empty;
            }
        }
    }
}
