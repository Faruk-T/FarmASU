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
        public string ArrivingLine { get; private set; }
        public string AcceptLine { get; private set; }
        public string DeclineLine { get; private set; }
        public string NoStockLine { get; private set; }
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
            int offerXP,
            string arrivingLine = null,
            string acceptLine = null,
            string declineLine = null,
            string noStockLine = null)
        {
            VillagerName = villagerName;
            GreetingLine = greeting;
            ArrivingLine = string.IsNullOrEmpty(arrivingLine)
                ? "Dur bi nefes alayım yeğenim, uçarak mı gelek? Geliyoz işte!"
                : arrivingLine;
            AcceptLine = string.IsNullOrEmpty(acceptLine)
                ? "Hah şöyle yola gel! Al altınlarını, boş durma!"
                : acceptLine;
            DeclineLine = string.IsNullOrEmpty(declineLine)
                ? "Yokmuş! Koskoca çiftlikte bi ürün bulunmaz mı be? Başka zaman uğrarım!"
                : declineLine;
            NoStockLine = string.IsNullOrEmpty(noStockLine)
                ? $"Elin boş kalmış! Önce {wantedDisplayName} topla da öyle gel karşıma!"
                : noStockLine;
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
            FarmASU.Player.PlayerActionAnimationController.Play(FarmASU.Player.PlayerActionKind.Talking);
            if (State == VisitorState.Arriving)
            {
                ToastNotificationUI.Show($"{VillagerName}: \"{ArrivingLine}\"", ToastType.Info, duration: 3.4f);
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
                ToastNotificationUI.Show($"{VillagerName}: \"{NoStockLine}\"", ToastType.Warning, duration: 3.4f);
                return false;
            }

            if (!GameTestMode.UnlimitedResources)
            {
                ConsumeWantedItems(WantedItemId, WantedQuantity);
            }

            float goldMult = 1f;
            float xpMult = 1f;
            VillageRelationshipManager rel = VillageRelationshipManager.EnsureInstance();
            if (rel != null)
            {
                goldMult *= rel.GetGoldBonusMultiplier(WantedItemId);
                xpMult *= rel.GetXpBonusMultiplier();
            }
            VillageEventManager ev = VillageEventManager.Instance;
            if (ev != null)
            {
                goldMult *= ev.GetEventGoldMultiplier(WantedItemId);
                xpMult *= ev.GetEventXpMultiplier(WantedItemId);
            }

            int finalGold = Mathf.Max(1, Mathf.RoundToInt(OfferGold * goldMult));
            int finalXp = Mathf.Max(1, Mathf.RoundToInt(OfferXP * xpMult));

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.AddGold(finalGold);
            }
            FarmProgressionManager.EnsureInstance()?.AddXP(finalXp);
            FarmAudioAndVfxFeedback.PlayCoinReward();
            FarmJournalAndAchievementsManager.EnsureInstance()?.RecordVillagerSale(finalGold);

            string bonusTag = goldMult > 1.02f ? " ★Bonus!" : "";
            ToastNotificationUI.Show(
                $"{VillagerName}: \"{AcceptLine}\" (+{finalGold}g, +{finalXp} XP, +25 Güven{bonusTag})",
                ToastType.Success,
                duration: 4.2f);

            rel?.AddTrustByName(VillagerName, 25);
            SendHome();
            return true;
        }

        public void DeclineOffer()
        {
            ToastNotificationUI.Show($"{VillagerName}: \"{DeclineLine}\"", ToastType.Info, duration: 4.0f);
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

        private readonly List<Material> _ownedMaterials = new List<Material>(5);

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                    else DestroyImmediate(_ownedMaterials[i]);
                }
            }
            _ownedMaterials.Clear();
        }

        private Material MakeMat(Color c)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            else m.color = c;
            _ownedMaterials.Add(m);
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

        private readonly struct VillagerPersona
        {
            public readonly string Name;
            public readonly Color Tunic;
            public readonly Color Hat;
            public readonly string[] Arriving;
            public readonly string[] Greetings;
            public readonly string[] Accepts;
            public readonly string[] Declines;
            public readonly string[] NoStocks;

            public VillagerPersona(
                string name,
                Color tunic,
                Color hat,
                string[] arriving,
                string[] greetings,
                string[] accepts,
                string[] declines,
                string[] noStocks)
            {
                Name = name;
                Tunic = tunic;
                Hat = hat;
                Arriving = arriving;
                Greetings = greetings;
                Accepts = accepts;
                Declines = declines;
                NoStocks = noStocks;
            }
        }

        private static readonly VillagerPersona[] Cast =
        {
            new VillagerPersona(
                "Fırıncı Hasan Usta",
                new Color32(184, 108, 62, 255),
                new Color32(236, 224, 198, 255),
                arriving: new[]
                {
                    "Dur bi nefes alayım yeğenim, koşarak mı gelek? Geliyoz işte!",
                    "Acelen ne be mübarek, fırında hamur mu yanıyor? Eyvah benimki yanıyor!"
                },
                greetings: new[]
                {
                    "Gene geç kalkmışsın bakıyorum! Tezgah boş kaldı; ver şu {qty} {item} da millet aç kalmasın!",
                    "Çiftçi diye dikilmişsin tarlanın ortasına, elin çabuk olsun biraz! {qty} {item} lazım, bahane kabul etmem.",
                    "Gözünün çapağını sil de bak: {qty} {item} veriyorsun, {gold}g altını cebe atıyorsun. Daha ne istiyon?"
                },
                accepts: new[]
                {
                    "Hah şöyle yola gel! Al paranı, git biraz daha ek boş durma!",
                    "Aferin yav, gözüme girdin bugün! Bu seferlik azarlamıyorum seni."
                },
                declines: new[]
                {
                    "Yokmuş! Koskoca çiftlik kurmuşsun bi {item} yok! Komşu köyden alırım görürsün!",
                    "İyi be, turşusunu kur! Ekmeksiz kalınca kapıma gelme sakın!"
                },
                noStocks: new[]
                {
                    "Boş çuvalla ticaret mi olur yeğen? Git {qty} {item} topla gel!"
                }),

            new VillagerPersona(
                "Pazarcı Ayşe Teyze",
                new Color32(66, 132, 152, 255),
                new Color32(216, 174, 82, 255),
                arriving: new[]
                {
                    "Aboov dur gari, dizlerim tutmuyo zaten, şuracıkta iki adım attırmadın!",
                    "Hele bi bekle kuzum, uçarak mı gelem? Yavaş geliyom işte!"
                },
                greetings: new[]
                {
                    "Gıı evladım, sen bütün gün şu ağaçlara mı bakıyon? Bana acil {qty} dene {item} veriver gari, pazara geç kaldım!",
                    "Oy anam oy, çiftlik büyümüş ama sen hâlâ zayıflamışsın! Şu {qty} {item}’yi sar da gideyim, paran peşin!",
                    "Bak taze olsun haa! Çürük çarık itelersen bütün köye dedikodunu yayarım, bilesin gari!"
                },
                accepts: new[]
                {
                    "Hah eline sağlık gülüm, anan seni iyi yetiştirmiş! Parayı har vurup harman savurma ha!",
                    "Maşallah pek de güzelmiş! Bereketli olsun kuzum, arada bi uğra çay içek."
                },
                declines: new[]
                {
                    "Aboov nasıl yok gari?! Ne diye dolanıyon bu kadar tarlada? Akşam kahvede anlatırım ben bunu...",
                    "Hadi ordan, saklıyon di mi pahalıya satıcan diye? Kırdın teyzeni, gidiyom ben!"
                },
                noStocks: new[]
                {
                    "Aboov elinde yokmuş ki kuzum! Beni burda boşuna mı diktin gari?"
                }),

            new VillagerPersona(
                "Laz Temel Ağa",
                new Color32(48, 96, 148, 255),
                new Color32(62, 62, 70, 255),
                arriving: new[]
                {
                    "Uyy uşağum dur da, hamsi gibi zıplaya zıplaya geliyrum!",
                    "Haçan bi soluklanayım daa, ne acele edeysun?"
                },
                greetings: new[]
                {
                    "Uyy uşağum naber daa! Bana acil {qty} tane {item} lazumdur, ver oni da gideyum ha!",
                    "Haçan bu çiftlik pek güzel olmuş ama biraz yavaş çalışeysun sanki! Çıkar bakalım {qty} {item}!",
                    "Bak uşağum, {gold}g altın vereyrum, bu fiyata başka yerde selam bile vermezler ha!"
                },
                accepts: new[]
                {
                    "Ha şöyle uşağum! Sağ olasun daa, bereketin bol olsun!",
                    "Uyy on numara mal ha! Parani say da al, sonra eksik çıkmasun!"
                },
                declines: new[]
                {
                    "Uyy nasıl yok daa?! Haçan boşuna mı yürüdük bunca yol? Küstüm sana gidiyrum!",
                    "Vay arkadaş, çiftlikte {item} yokmuş! Ben de gidip tarlaya hamsi ekeyum bari!"
                },
                noStocks: new[]
                {
                    "Uyy uşağum cebun boş, neyi sateysun bana daa?!"
                }),

            new VillagerPersona(
                "Hatçe Nine",
                new Color32(126, 78, 128, 255),
                new Color32(236, 226, 208, 255),
                arriving: new[]
                {
                    "Ayy evladım yavaş, bastonumu unutmuşum zaten, tıngır mıngır geliyom!",
                    "Bi dur yavrum, gencecik adamsın nineni koşturuyon!"
                },
                greetings: new[]
                {
                    "Ula haylaz, kaç gündür niye el öpmeye gelmedin? Cezalı olarak {qty} {item} ver bakem, paranı fazlasıyla veriyom!",
                    "O sırtındaki gömlek ne öyle, terlemişsin hep! Oyalanma da ninen için {qty} {item} tartıver!",
                    "Gözlerim pek seçmiyo ama senin tembelliğini uzaktan görüyom! Var mı elinde {qty} {item}?"
                },
                accepts: new[]
                {
                    "Allah razı olsun yavrum, sırtın yere gelmesin! Al şu harçlığını, git kendine bi şapka al!",
                    "Hah benim akıllı torunum! Akşama börek açacam, kokusu gelirse şaşırma!"
                },
                declines: new[]
                {
                    "Hııh, nineni eli boş gönderiyon demek! Yazdım bunu bi kenara, akşama börek yok sana!",
                    "Vah vah, şimdiki gençler bi {item} bile yetiştiremiyo... Bizim zamanımızda dağları ekerdik!"
                },
                noStocks: new[]
                {
                    "Haylaz seni, {item} olmadan nineni kandıramazsın!"
                }),

            new VillagerPersona(
                "Trakyalı Recep",
                new Color32(198, 146, 52, 255),
                new Color32(118, 76, 38, 255),
                arriving: new[]
                {
                    "Abe dur be ya, şurda iki adım yol yürüyoz hemen sıkıştırma!",
                    "Geliyoz kızanım geliyoz, ne kasıyon kendini be ya!"
                },
                greetings: new[]
                {
                    "Abe kızanım nabersin be ya? Sal bakalım şurdan {qty} tane {item}, parası peşin benden!",
                    "Kızanım horozlar bile senden erken kalkıyo be ya! Bi {qty} {item} ayarla da gideyim.",
                    "Abe güzel kardeşim, şu {qty} {item} işini çözersen köyde kral sensin be ya!"
                },
                accepts: new[]
                {
                    "Helal olsun kızanım, harikasın be ya! Altınlar şıkır şıkır cebine!",
                    "Abe budur işte! Senin elinden çıkan her şey başka güzel be ya!"
                },
                declines: new[]
                {
                    "Abe yapma be ya, cidden yok mu? İki dakka heveslendik kursağımızda kaldı kızanım!",
                    "Olsun be ya, dert etme... Ama bi dahakine yoksa düğüne çağırmam seni, ona göre!"
                },
                noStocks: new[]
                {
                    "Abe kızanım mal eksik be ya, şakacı mısın sen!"
                }),

            new VillagerPersona(
                "Pastacı Zeynep",
                new Color32(168, 76, 114, 255),
                new Color32(240, 210, 140, 255),
                arriving: new[]
                {
                    "Bir saniye, önlüğüm çamura batacak, zıplayarak geliyorum!",
                    "Ay acele ettirme, çimlerde koşarken şapkam uçuyor!"
                },
                greetings: new[]
                {
                    "İmdat! Pastam yarım kaldı, şef krizine girmek üzereyim! Bana HEMEN {qty} {item} lazım!",
                    "Bu kadar güzel çimlerin arasında keyif yapacağına biraz {item} yetiştirseydin ya! {qty} tane lütfen, acil!",
                    "Müşteriler kapıda bekliyor, sen hâlâ etrafa mı bakınıyorsun? {qty} {item} ver, {gold}g senin olsun!"
                },
                accepts: new[]
                {
                    "Hayatımı kurtardın! Söz, tatlıda adını anacağım... belki!",
                    "Mükemmel kalite! İşte gerçek çiftçi budur, al altınlarını!"
                },
                declines: new[]
                {
                    "Yok mu?! Şu an resmen yıkıldım! Pastam sönünce sorumlusu sensin!",
                    "Harika... Müşterilere 'çiftçimiz keyif yapıyormuş' derim artık! Hıh!"
                },
                noStocks: new[]
                {
                    "Eksik malzemeyle pasta mı olur?! Tam {qty} {item} dedim!"
                }),

            new VillagerPersona(
                "Çiftçi Dede",
                new Color32(82, 126, 68, 255),
                new Color32(126, 86, 48, 255),
                arriving: new[]
                {
                    "Hele bi dur yeğen, bacaklar eski traktör gibi geç ısınıyo!",
                    "Geldim geldim, bağırma kulağım duyuyo şükür!"
                },
                greetings: new[]
                {
                    "Ağa mısın paşa mısın yeğenim, bi selam ver bari! Ver şurdan {qty} {item} da görek becerini!",
                    "Bu topraklar senin yaşındayken elimde şahlanırdı be! Hadi bakalım, {qty} {item} çıkarabiliyon mu?",
                    "Emmin gelmiş kapına, elini çabuk tut! {qty} {item}’ye {gold}g sayıyom, şehirde bu fiyatı rüyanda görürsün!"
                },
                accepts: new[]
                {
                    "Vaay aslan yeğenim, utandırdın emmini! Hakkını helal et, altınlar senin!",
                    "Eee, kan çekiyo tabii! Böyle devam edersen köye muhtar bile olursun!"
                },
                declines: new[]
                {
                    "Tüh! Boşa mı anlattık o kadar tarım tekniğini? Git bi çapa salla da kendine gel!",
                    "Yine mi yok yeğen? Sabahtan akşama dağ manzarası izlersen olacağı bu!"
                },
                noStocks: new[]
                {
                    "Siloda yok, çantada yok... Neyi satıyon sen emmine yeğen?"
                }),

            new VillagerPersona(
                "Muhtar Kazım",
                new Color32(74, 82, 108, 255),
                new Color32(48, 52, 66, 255),
                arriving: new[]
                {
                    "Resmi ziyarete geliyoruz şurada, protokol gereği iki saniye bekle!",
                    "Mühür cebimde ağır geliyo, ağır ağır yürüyoz tabii!"
                },
                greetings: new[]
                {
                    "Öhö öhö! Muhtarlık denetimi! Acil {qty} {item} teslim etmezsen... şaka şaka, parasını verip alacam!",
                    "Komşu, köy bütçesinden sana kıyak geçtim: {qty} {item} karşılığı tam {gold}g! Mühürlü fiyat!",
                    "Bütün köy 'arazileri hep satın alıyormuş' diye seni konuşuyo! Zenginsen çıkar bakalım {qty} {item}!"
                },
                accepts: new[]
                {
                    "Onaylandı, mühürlendi! Köyümüzün örnek çiftçisi sensin, altınlar hayırlı olsun!",
                    "Mükemmel! Bir sonraki köy toplantısında adını alkışlatacağım!"
                },
                declines: new[]
                {
                    "Demek muhtarı eli boş çeviriyorsun ha? Tutanak tutuyorum: '{item} eksik, çiftçi keyifli.' Görüşürüz!",
                    "İyi bakalım... Bir dahaki arazi genişletmende evrakları iki kez incelerim ona göre! Kolay gelsin!"
                },
                noStocks: new[]
                {
                    "Resmi kayıtlara göre elinde yeterli {item} görünmüyor komşu!"
                })
        };

        private static string PickLine(string[] lines, int qty, string itemName, int gold)
        {
            if (lines == null || lines.Length == 0) return string.Empty;
            string raw = lines[UnityEngine.Random.Range(0, lines.Length)];
            return raw
                .Replace("{qty}", qty.ToString())
                .Replace("{item}", itemName)
                .Replace("{gold}", gold.ToString());
        }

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
            VillagerPersona person = Cast[(_castCursor++ + UnityEngine.Random.Range(0, 2)) % Cast.Length];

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

            string arriving = PickLine(person.Arriving, qty, offer.dispName, gold);
            string greeting = PickLine(person.Greetings, qty, offer.dispName, gold);
            string accept = PickLine(person.Accepts, qty, offer.dispName, gold);
            string decline = PickLine(person.Declines, qty, offer.dispName, gold);
            string noStock = PickLine(person.NoStocks, qty, offer.dispName, gold);

            GameObject go = new GameObject($"VillageVisitor_{person.Name}");
            go.transform.SetParent(transform, false);
            VillageVisitorNPC npc = go.AddComponent<VillageVisitorNPC>();
            npc.Initialize(
                person.Name,
                greeting,
                person.Tunic,
                person.Hat,
                spawnPos,
                waitPos,
                offer.itemId,
                offer.dispName,
                qty,
                gold,
                xp,
                arriving,
                accept,
                decline,
                noStock);
            return npc;
        }

        private static (string, string, int, int, int) PickOfferForLevel(int level)
        {
            List<(string, string, int, int, int)> pool = new List<(string, string, int, int, int)>
            {
                ("wheat", "Buğday", 14, 2, 4),
                ("barley", "Arpa", 16, 2, 3),
                ("corn", "Mısır", 22, 2, 3),
                ("bread", "Ekmek", 34, 1, 2),
                ("egg", "Yumurta", 24, 2, 3),
                ("apple", "Elma", 22, 2, 3)
            };

            if (level >= 2)
            {
                pool.Add(("cornbread", "Mısır Ekmeği", 72, 1, 2));
                pool.Add(("apple_pie", "Elmalı Turta", 118, 1, 1));
                pool.Add(("tomato", "Domates", 28, 2, 3));
            }
            if (level >= 3)
            {
                pool.Add(("sugarcane", "Şeker Kamışı", 24, 2, 3));
                pool.Add(("cow_milk", "İnek Sütü", 38, 1, 2));
            }
            if (level >= 4)
            {
                pool.Add(("cream", "Krema", 60, 1, 2));
                pool.Add(("butter", "Tereyağı", 102, 1, 2));
                pool.Add(("brown_sugar", "Esmer Şeker", 42, 1, 2));
            }
            if (level >= 5)
            {
                pool.Add(("white_sugar", "Beyaz Şeker", 75, 1, 2));
                pool.Add(("cherry", "Kiraz", 30, 2, 3));
                pool.Add(("cookie", "Kurabiye", 105, 1, 2));
            }
            if (level >= 6)
            {
                pool.Add(("cheese", "Peynir", 148, 1, 1));
                pool.Add(("cherry_jam", "Kiraz Reçeli", 150, 1, 1));
                pool.Add(("syrup", "Şurup", 122, 1, 1));
                pool.Add(("wool", "Yün", 90, 1, 2));
            }

            // Avoid duplicating an item already requested by another active visitor when possible
            VillageVisitorNPC[] activeVisitors = FindObjectsByType<VillageVisitorNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (activeVisitors != null && activeVisitors.Length > 0 && pool.Count > activeVisitors.Length)
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    (string itemId, string dispName, int unitVal, int minQ, int maxQ) candidate = pool[UnityEngine.Random.Range(0, pool.Count)];
                    bool alreadyUsed = false;
                    for (int v = 0; v < activeVisitors.Length; v++)
                    {
                        if (activeVisitors[v] != null && activeVisitors[v].WantedItemId == candidate.itemId)
                        {
                            alreadyUsed = true;
                            break;
                        }
                    }
                    if (!alreadyUsed) return candidate;
                }
            }

            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }
    }

    /// <summary>
    /// Carved medieval wood & aged parchment offer dialog when pressing [E] on a waiting Village Visitor NPC:
    /// - Mitered rustic wood outer frame with 4 stepped-out L-brackets, diagonal seams & brass rivets
    /// - Dark walnut header bar with carved corner scrollwork reliefs & centered golden villager name
    /// - Weathered aged-parchment body with centered italic quote, structured item+icon row,
    ///   green/red stock counter, golden coin + 4-point XP star offer line,
    ///   ornate arrow-tipped center-filigree divider, and beveled action buttons.
    /// </summary>
    public class VillageVisitorOfferUI : MonoBehaviour, IModalUI
    {
        public static VillageVisitorOfferUI Instance { get; private set; }

        private static readonly Color32 InkEspresso = new Color32(44, 21, 8, 255);
        private static readonly Color32 InkQuote = new Color32(42, 20, 8, 255);
        private static readonly Color32 StockReadyGreen = new Color32(34, 112, 38, 255);
        private static readonly Color32 StockMissingRed = new Color32(150, 36, 24, 255);
        private static readonly Color32 HeaderGold = new Color32(252, 214, 140, 255);

        private GameObject _modalRoot;
        private TextMeshProUGUI _nameText;
        private TextMeshProUGUI _greetingText;
        private Image _wantedItemIcon;
        private TextMeshProUGUI _wantedItemNameText;
        private TextMeshProUGUI _stockText;
        private TextMeshProUGUI _offerGoldText;
        private TextMeshProUGUI _offerXpText;
        private Button _sellButton;
        private Image _sellBg;
        private TextMeshProUGUI _sellLabel;
        private TMP_FontAsset _sharedFont;

        private VillageVisitorNPC _activeVisitor;
        private bool _isOpen;

        public string WindowId => "VillageVisitorOfferUI";
        public bool IsOpen => _isOpen;

        // Cached SDF bold materials
        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials = new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached procedural sprites
        private static Sprite s_woodFrameSprite;
        private static Sprite s_ornateHeaderSprite;
        private static Sprite s_parchmentSprite;
        private static Sprite s_goldCoinSprite;
        private static Sprite s_xpStarSprite;
        private static Sprite s_arrowDividerSprite;
        private static Sprite s_btnGreenSprite;
        private static Sprite s_btnTaupeGraySprite;
        private static Sprite s_btnRedSprite;
        private static Sprite s_fallbackPieSprite;
        private static Sprite s_fallbackWheatSprite;
        private static Sprite s_fallbackProduceSprite;
        private static ItemDatabase s_cachedItemDatabase;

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
            if (_greetingText != null) _greetingText.text = $"“{_activeVisitor.GreetingLine}”";

            if (_wantedItemIcon != null)
            {
                _wantedItemIcon.sprite = ResolveWantedItemSprite(_activeVisitor.WantedItemId);
            }

            if (_wantedItemNameText != null)
            {
                _wantedItemNameText.text = $"{_activeVisitor.WantedQuantity}× {_activeVisitor.WantedDisplayName}";
            }

            if (_stockText != null)
            {
                _stockText.text = $"Elindeki Toplam Stok: {owned}/{_activeVisitor.WantedQuantity}";
                _stockText.color = canSell ? StockReadyGreen : StockMissingRed;
            }

            if (_offerGoldText != null)
            {
                _offerGoldText.text = $"+{_activeVisitor.OfferGold}g";
            }

            if (_offerXpText != null)
            {
                _offerXpText.text = $"+{_activeVisitor.OfferXP} XP";
            }

            if (_sellButton != null) _sellButton.interactable = canSell;
            if (_sellBg != null)
            {
                _sellBg.sprite = canSell ? s_btnGreenSprite : s_btnTaupeGraySprite;
                _sellBg.color = Color.white;
            }
            if (_sellLabel != null)
            {
                _sellLabel.text = canSell ? $"VER GİTSİN (+{_activeVisitor.OfferGold}g)" : "ELDE YOK Kİ";
                _sellLabel.color = canSell
                    ? new Color32(252, 242, 212, 255)
                    : new Color32(248, 240, 224, 245);
            }
        }

        private static Sprite ResolveWantedItemSprite(string itemId)
        {
            if (!string.IsNullOrEmpty(itemId))
            {
                if (s_cachedItemDatabase == null)
                {
                    ItemDatabase[] dbs = Resources.FindObjectsOfTypeAll<ItemDatabase>();
                    if (dbs != null && dbs.Length > 0) s_cachedItemDatabase = dbs[0];
                }

                if (s_cachedItemDatabase != null)
                {
                    ItemDefinition def = s_cachedItemDatabase.GetItem(itemId);
                    if (def != null && def.Icon != null) return def.Icon;
                }

                string lower = itemId.ToLowerInvariant();
                if (lower.Contains("pie") || lower.Contains("bread") || lower.Contains("cookie") || lower.Contains("cake"))
                    return s_fallbackPieSprite;
                if (lower.Contains("wheat") || lower.Contains("barley") || lower.Contains("corn"))
                    return s_fallbackWheatSprite;
            }

            return s_fallbackProduceSprite;
        }

        private void BuildUI()
        {
            EnsureSpritesBuilt();
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            _sharedFont = refTmp != null ? refTmp.font : TMP_Settings.defaultFontAsset;

            RectTransform rootRt = GetComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // Dim fullscreen backdrop
            _modalRoot = new GameObject("VisitorOfferModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color32(14, 11, 8, 198);

            // Main Carved Wood & Parchment Card (matches reference ~1.40:1 aspect ratio)
            GameObject card = new GameObject("OfferCard", typeof(RectTransform));
            card.transform.SetParent(_modalRoot.transform, false);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(620f, 444f);

            // Soft outer drop shadow
            GameObject shadowGo = new GameObject("CardDropShadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(card.transform, false);
            RectTransform shadRt = shadowGo.GetComponent<RectTransform>();
            shadRt.anchorMin = Vector2.zero;
            shadRt.anchorMax = Vector2.one;
            shadRt.offsetMin = new Vector2(10f, -12f);
            shadRt.offsetMax = new Vector2(10f, -6f);
            Image shadImg = shadowGo.GetComponent<Image>();
            shadImg.color = new Color32(6, 4, 2, 165);
            shadImg.raycastTarget = false;

            // Interior clipped inside the carved wooden frame
            GameObject interior = new GameObject("CardInterior", typeof(RectTransform));
            interior.transform.SetParent(card.transform, false);
            Stretch(interior.GetComponent<RectTransform>(), 22f, 22f, 22f, 22f);

            // Weathered Aged Parchment Body
            GameObject parchmentGo = new GameObject("ParchmentBody", typeof(RectTransform), typeof(Image));
            parchmentGo.transform.SetParent(interior.transform, false);
            Stretch(parchmentGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 60f);
            Image parchImg = parchmentGo.GetComponent<Image>();
            parchImg.sprite = s_parchmentSprite;
            parchImg.type = Image.Type.Simple;
            parchImg.raycastTarget = false;

            // Dark Walnut Wood Header Bar with carved corner scrollwork reliefs
            GameObject header = new GameObject("OrnateWoodHeader", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(interior.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = Vector2.zero;
            hRt.sizeDelta = new Vector2(0f, 64f);
            Image hdrImg = header.GetComponent<Image>();
            hdrImg.sprite = s_ornateHeaderSprite;
            hdrImg.type = Image.Type.Simple;
            hdrImg.raycastTarget = false;

            _nameText = MakeText(
                header.transform,
                "VillagerName",
                _sharedFont,
                28f,
                FontStyles.Bold,
                HeaderGold,
                TextAlignmentOptions.Center,
                0.18f);
            _nameText.outlineWidth = 0.22f;
            _nameText.outlineColor = new Color32(26, 12, 4, 255);
            Stretch(_nameText.rectTransform, 44f, 6f, 44f, 2f);

            // Centered Italic Dialogue Quote
            _greetingText = MakeText(
                parchmentGo.transform,
                "GreetingQuote",
                _sharedFont,
                19f,
                FontStyles.Italic | FontStyles.Bold,
                InkQuote,
                TextAlignmentOptions.Center,
                0.10f);
            _greetingText.textWrappingMode = TextWrappingModes.Normal;
            _greetingText.enableAutoSizing = true;
            _greetingText.fontSizeMin = 15f;
            _greetingText.fontSizeMax = 19.5f;
            _greetingText.lineSpacing = 4f;
            RectTransform gRt = _greetingText.rectTransform;
            gRt.anchorMin = new Vector2(0f, 1f);
            gRt.anchorMax = new Vector2(1f, 1f);
            gRt.pivot = new Vector2(0.5f, 1f);
            gRt.anchoredPosition = new Vector2(0f, -20f);
            gRt.sizeDelta = new Vector2(-56f, 80f);

            // Row 1: "İstediği Ürün:" + [Item Icon] + "1× Elmalı Turta"
            GameObject wantedRow = new GameObject("WantedItemRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            wantedRow.transform.SetParent(parchmentGo.transform, false);
            RectTransform wrRt = wantedRow.GetComponent<RectTransform>();
            wrRt.anchorMin = new Vector2(0f, 1f);
            wrRt.anchorMax = new Vector2(1f, 1f);
            wrRt.pivot = new Vector2(0.5f, 1f);
            wrRt.anchoredPosition = new Vector2(0f, -120f);
            wrRt.sizeDelta = new Vector2(-40f, 30f);

            HorizontalLayoutGroup wrHlg = wantedRow.GetComponent<HorizontalLayoutGroup>();
            wrHlg.spacing = 7f;
            wrHlg.childAlignment = TextAnchor.MiddleCenter;
            wrHlg.childControlWidth = true;
            wrHlg.childControlHeight = true;
            wrHlg.childForceExpandWidth = false;
            wrHlg.childForceExpandHeight = false;

            TextMeshProUGUI wantedPrefix = MakeText(
                wantedRow.transform,
                "WantedPrefix",
                _sharedFont,
                18.5f,
                FontStyles.Normal,
                InkEspresso,
                TextAlignmentOptions.MidlineRight,
                0.08f);
            wantedPrefix.text = "İstediği Ürün:";
            wantedPrefix.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject itemIconGo = new GameObject("WantedItemIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            itemIconGo.transform.SetParent(wantedRow.transform, false);
            LayoutElement iconLe = itemIconGo.GetComponent<LayoutElement>();
            iconLe.preferredWidth = 28f;
            iconLe.preferredHeight = 28f;
            iconLe.minWidth = 28f;
            iconLe.minHeight = 28f;
            _wantedItemIcon = itemIconGo.GetComponent<Image>();
            _wantedItemIcon.sprite = s_fallbackPieSprite;
            _wantedItemIcon.preserveAspect = true;
            _wantedItemIcon.raycastTarget = false;

            _wantedItemNameText = MakeText(
                wantedRow.transform,
                "WantedItemName",
                _sharedFont,
                19f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.20f);
            _wantedItemNameText.textWrappingMode = TextWrappingModes.NoWrap;

            // Row 2: "Elindeki Toplam Stok: 0/1"
            _stockText = MakeText(
                parchmentGo.transform,
                "StockStatusText",
                _sharedFont,
                18f,
                FontStyles.Bold,
                StockMissingRed,
                TextAlignmentOptions.Center,
                0.12f);
            RectTransform stRt = _stockText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -152f);
            stRt.sizeDelta = new Vector2(-40f, 26f);

            // Row 3: "Teklif:" + [Gold Coin] + "+165g" + "•" + [4-point XP Star] + "+22 XP"
            GameObject offerRow = new GameObject("OfferRewardRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            offerRow.transform.SetParent(parchmentGo.transform, false);
            RectTransform orRt = offerRow.GetComponent<RectTransform>();
            orRt.anchorMin = new Vector2(0f, 1f);
            orRt.anchorMax = new Vector2(1f, 1f);
            orRt.pivot = new Vector2(0.5f, 1f);
            orRt.anchoredPosition = new Vector2(0f, -196f);
            orRt.sizeDelta = new Vector2(-40f, 30f);

            HorizontalLayoutGroup orHlg = offerRow.GetComponent<HorizontalLayoutGroup>();
            orHlg.spacing = 7f;
            orHlg.childAlignment = TextAnchor.MiddleCenter;
            orHlg.childControlWidth = true;
            orHlg.childControlHeight = true;
            orHlg.childForceExpandWidth = false;
            orHlg.childForceExpandHeight = false;

            TextMeshProUGUI offerPrefix = MakeText(
                offerRow.transform,
                "OfferPrefix",
                _sharedFont,
                18.5f,
                FontStyles.Normal,
                InkEspresso,
                TextAlignmentOptions.MidlineRight,
                0.09f);
            offerPrefix.text = "Teklif:";
            offerPrefix.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject coinGo = new GameObject("OfferCoinIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            coinGo.transform.SetParent(offerRow.transform, false);
            LayoutElement coinLe = coinGo.GetComponent<LayoutElement>();
            coinLe.preferredWidth = 25f;
            coinLe.preferredHeight = 25f;
            coinLe.minWidth = 25f;
            coinLe.minHeight = 25f;
            Image coinImg = coinGo.GetComponent<Image>();
            coinImg.sprite = s_goldCoinSprite;
            coinImg.preserveAspect = true;
            coinImg.raycastTarget = false;

            _offerGoldText = MakeText(
                offerRow.transform,
                "OfferGoldText",
                _sharedFont,
                19f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.18f);
            _offerGoldText.textWrappingMode = TextWrappingModes.NoWrap;

            TextMeshProUGUI dotTmp = MakeText(
                offerRow.transform,
                "OfferDot",
                _sharedFont,
                19f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.Center,
                0.18f);
            dotTmp.text = "•";
            dotTmp.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutElement dotLe = dotTmp.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 14f;

            GameObject starGo = new GameObject("OfferXpStarIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            starGo.transform.SetParent(offerRow.transform, false);
            LayoutElement starLe = starGo.GetComponent<LayoutElement>();
            starLe.preferredWidth = 24f;
            starLe.preferredHeight = 24f;
            starLe.minWidth = 24f;
            starLe.minHeight = 24f;
            Image starImg = starGo.GetComponent<Image>();
            starImg.sprite = s_xpStarSprite;
            starImg.preserveAspect = true;
            starImg.raycastTarget = false;

            _offerXpText = MakeText(
                offerRow.transform,
                "OfferXpText",
                _sharedFont,
                19f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.18f);
            _offerXpText.textWrappingMode = TextWrappingModes.NoWrap;

            // Ornate Arrow-Tipped Center-Filigree Divider above Buttons
            GameObject divGo = new GameObject("OrnateArrowDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(parchmentGo.transform, false);
            RectTransform divRt = divGo.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.5f, 0f);
            divRt.anchorMax = new Vector2(0.5f, 0f);
            divRt.pivot = new Vector2(0.5f, 0f);
            divRt.anchoredPosition = new Vector2(0f, 80f);
            divRt.sizeDelta = new Vector2(526f, 20f);
            Image divImg = divGo.GetComponent<Image>();
            divImg.sprite = s_arrowDividerSprite;
            divImg.type = Image.Type.Simple;
            divImg.raycastTarget = false;

            // Bottom Action Buttons Row (equal split: Left Sell/Unavailable, Right Decline)
            _sellButton = MakeStyledBtn(
                parchmentGo.transform,
                "SellBtn",
                "ELDE YOK Kİ",
                _sharedFont,
                17.5f,
                s_btnTaupeGraySprite,
                out _sellBg,
                out _sellLabel);
            RectTransform sRt = _sellButton.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0.50f, 0f);
            sRt.pivot = new Vector2(0f, 0f);
            sRt.anchoredPosition = new Vector2(22f, 20f);
            sRt.sizeDelta = new Vector2(-30f, 52f);
            _sellButton.onClick.AddListener(() =>
            {
                if (_activeVisitor != null && _activeVisitor.TryAcceptSale())
                {
                    if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                    else Close();
                }
            });

            Button declineBtn = MakeStyledBtn(
                parchmentGo.transform,
                "DeclineBtn",
                "YOK VALLA, SONRA GEL",
                _sharedFont,
                16.5f,
                s_btnRedSprite,
                out _,
                out _);
            RectTransform dRt = declineBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.50f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.anchoredPosition = new Vector2(8f, 20f);
            dRt.sizeDelta = new Vector2(-30f, 52f);
            declineBtn.onClick.AddListener(() =>
            {
                _activeVisitor?.DeclineOffer();
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });

            // Outer Carved Mitered Wood Frame Overlay (drawn on top with 4 stepped corner brackets & brass rivets)
            GameObject frameGo = new GameObject("CarvedWoodFrameOverlay", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(card.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = s_woodFrameSprite;
            frameImg.type = Image.Type.Simple;
            frameImg.raycastTarget = false;
        }

        private static Button MakeStyledBtn(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            float size,
            Sprite bgSprite,
            out Image bgImg,
            out TextMeshProUGUI tmp)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.sprite = bgSprite;
            bgImg.type = Image.Type.Simple;
            bgImg.color = Color.white;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.07f, 1.07f, 1.04f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.disabledColor = new Color(0.96f, 0.96f, 0.96f, 1f);
            btn.colors = cb;

            tmp = MakeText(go.transform, "Label", font, size, FontStyles.Bold, new Color32(252, 240, 212, 255), TextAlignmentOptions.Center, 0.14f);
            tmp.outlineWidth = 0.20f;
            tmp.outlineColor = new Color32(34, 18, 8, 240);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12.5f;
            tmp.fontSizeMax = size;
            Stretch(tmp.rectTransform, 10f, 4f, 10f, 4f);
            tmp.text = label;
            return btn;
        }

        private static TextMeshProUGUI MakeText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            float size,
            FontStyles style,
            Color col,
            TextAlignmentOptions align,
            float faceDilate = 0f)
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

            if (faceDilate > 0.001f && tmp.font != null && tmp.font.material != null)
            {
                Material boldMat = GetOrCreateBoldMaterial(tmp.font, faceDilate);
                if (boldMat != null)
                {
                    tmp.fontSharedMaterial = boldMat;
                }
            }
            return tmp;
        }

        private static Material GetOrCreateBoldMaterial(TMP_FontAsset font, float faceDilate)
        {
            int bucket = Mathf.RoundToInt(faceDilate * 100f);
            var key = (font, bucket);
            if (s_boldMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = new Material(font.material);
            mat.name = $"{font.name}_VisitorOfferBold_{bucket}";
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
            }
            s_boldMaterials[key] = mat;
            return mat;
        }

        private static void Stretch(RectTransform rt, float l, float b, float r, float t)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }

        // =========================================================================
        // PROCEDURAL ART SPRITES (Faithful to Villager Dialogue Reference)
        // =========================================================================

        private static void EnsureSpritesBuilt()
        {
            if (s_woodFrameSprite != null) return;

            s_woodFrameSprite = CreateMiteredWoodFrameSprite(620, 444, 22, 4);
            s_ornateHeaderSprite = CreateOrnateDarkHeaderSprite(576, 68);
            s_parchmentSprite = CreateWeatheredParchmentSprite(576, 360);
            s_goldCoinSprite = CreateGoldCoinSprite(48, 48);
            s_xpStarSprite = CreateFourPointXpStarSprite(48, 48);
            s_arrowDividerSprite = CreateOrnateArrowDividerSprite(540, 22);
            s_btnGreenSprite = CreateBeveledButtonSprite(270, 56,
                new Color(0.36f, 0.58f, 0.25f, 1f),
                new Color(0.21f, 0.40f, 0.14f, 1f),
                new Color(0.58f, 0.80f, 0.44f, 1f));
            s_btnTaupeGraySprite = CreateBeveledButtonSprite(270, 56,
                new Color(0.64f, 0.59f, 0.50f, 1f),
                new Color(0.46f, 0.42f, 0.35f, 1f),
                new Color(0.80f, 0.76f, 0.67f, 1f));
            s_btnRedSprite = CreateBeveledButtonSprite(270, 56,
                new Color(0.66f, 0.25f, 0.16f, 1f),
                new Color(0.44f, 0.14f, 0.09f, 1f),
                new Color(0.86f, 0.44f, 0.32f, 1f));
            s_fallbackPieSprite = CreateApplePieIconSprite(48, 48);
            s_fallbackWheatSprite = CreateMiniWheatSprite(48, 48);
            s_fallbackProduceSprite = CreateProduceBasketSprite(48, 48);
        }

        private static Sprite CreateMiteredWoodFrameSprite(int w, int h, int rail, int protrude)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            Color32 darkOutline = new Color32(28, 14, 6, 255);
            Color32 woodBase = new Color32(116, 68, 37, 255);
            Color32 woodLight = new Color32(168, 114, 68, 255);
            Color32 woodDark = new Color32(60, 31, 14, 255);
            Color32 bracketBase = new Color32(128, 78, 43, 255);
            Color32 bracketLight = new Color32(182, 126, 76, 255);

            int innerEdge = protrude + rail;
            int armH = innerEdge + 40;
            int armV = innerEdge + 36;

            float rivetX = protrude + rail * 0.44f;
            float rivetY = innerEdge + 14f;
            Vector2[] rivets =
            {
                new Vector2(rivetX, rivetY),
                new Vector2(w - 1 - rivetX, rivetY),
                new Vector2(rivetX, h - 1 - rivetY),
                new Vector2(w - 1 - rivetX, h - 1 - rivetY)
            };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dxL = x;
                    int dxR = w - 1 - x;
                    int dyB = y;
                    int dyT = h - 1 - y;
                    int minX = Mathf.Min(dxL, dxR);
                    int minY = Mathf.Min(dyB, dyT);

                    if (minX + minY < 4)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool inCornerHoriz = minY < innerEdge && minX < armH;
                    bool inCornerVert = minX < innerEdge && minY < armV;
                    bool inCorner = inCornerHoriz || inCornerVert;

                    bool inMainRail =
                        (minX >= protrude && minX < innerEdge && minY >= protrude) ||
                        (minY >= protrude && minY < innerEdge && minX >= protrude);

                    if (!inCorner && !inMainRail)
                    {
                        if (minX >= innerEdge && minY >= innerEdge)
                        {
                            int sDist = Mathf.Min(minX - innerEdge, minY - innerEdge);
                            if (sDist < 9)
                            {
                                byte a = (byte)Mathf.RoundToInt((1f - sDist / 9f) * 95f);
                                px[y * w + x] = new Color32(20, 10, 4, a);
                                continue;
                            }
                        }
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool onContour;
                    if (inCorner)
                    {
                        bool outerE = minX < 3 || minY < 3 || (minX + minY < 7);
                        bool innerE = (minX >= innerEdge - 3 && minY >= innerEdge - 3)
                            || (inCornerHoriz && minY >= innerEdge - 3 && minX >= innerEdge - 3)
                            || (inCornerVert && minX >= innerEdge - 3 && minY >= innerEdge - 3);
                        bool armSeam = (inCornerHoriz && minX >= armH - 3 && minY < innerEdge)
                            || (inCornerVert && minY >= armV - 3 && minX < innerEdge);
                        bool miter = minX < innerEdge && minY < innerEdge && Mathf.Abs(minX - minY) <= 1;
                        onContour = outerE || innerE || armSeam || miter;
                    }
                    else
                    {
                        bool outerRailE = (minX < innerEdge && minX < protrude + 3) || (minY < innerEdge && minY < protrude + 3);
                        bool openSideE = (minX >= innerEdge - 3 && minX < innerEdge && minY >= innerEdge)
                            || (minY >= innerEdge - 3 && minY < innerEdge && minX >= innerEdge);
                        onContour = outerRailE || openSideE;
                    }

                    if (onContour)
                    {
                        px[y * w + x] = darkOutline;
                        continue;
                    }

                    bool horizontal = minY < minX;
                    float gCoord = horizontal
                        ? (y * 0.42f + Mathf.Sin(x * 0.03f) * 2.2f)
                        : (x * 0.42f + Mathf.Sin(y * 0.03f) * 2.2f);
                    float grain = Mathf.Sin(gCoord) * 9.5f + Mathf.Sin(gCoord * 2.3f) * 4f;

                    Color32 baseC = inCorner ? bracketBase : woodBase;
                    Color32 lightC = inCorner ? bracketLight : woodLight;

                    float span = inCorner ? innerEdge : rail;
                    float off = inCorner ? 0f : protrude;
                    float bevel;
                    if (horizontal)
                    {
                        float p = (dyT < dyB) ? Mathf.Clamp01((dyT - off) / span) : Mathf.Clamp01((dyB - off) / span);
                        bevel = (dyT < dyB)
                            ? (p < 0.28f ? 0.56f : (p > 0.72f ? -0.45f : 0f))
                            : (p < 0.28f ? -0.45f : (p > 0.72f ? 0.45f : 0f));
                    }
                    else
                    {
                        float p = (dxL < dxR) ? Mathf.Clamp01((dxL - off) / span) : Mathf.Clamp01((dxR - off) / span);
                        bevel = (dxL < dxR)
                            ? (p < 0.28f ? 0.48f : (p > 0.72f ? -0.40f : 0f))
                            : (p < 0.28f ? -0.45f : (p > 0.72f ? 0.36f : 0f));
                    }

                    Color col = baseC;
                    if (bevel > 0f) col = Color.Lerp(col, lightC, bevel);
                    else if (bevel < 0f) col = Color.Lerp(col, woodDark, -bevel);

                    if (!inCorner)
                    {
                        int nH = minX - armH;
                        int nV = minY - armV;
                        if ((minY < innerEdge && nH >= 0 && nH < 7) || (minX < innerEdge && nV >= 0 && nV < 7))
                        {
                            col = Color.Lerp(col, woodDark, 0.35f);
                        }
                    }

                    float gD = grain / 255f;
                    col.r = Mathf.Clamp01(col.r + gD);
                    col.g = Mathf.Clamp01(col.g + gD * 0.75f);
                    col.b = Mathf.Clamp01(col.b + gD * 0.5f);
                    col.a = 1f;
                    px[y * w + x] = col;
                }
            }

            for (int r = 0; r < rivets.Length; r++)
            {
                DrawRivet(px, w, h, rivets[r].x, rivets[r].y, 4.0f);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateOrnateDarkHeaderSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    if (y < 2) { px[y * w + x] = new Color32(24, 11, 5, 255); continue; }
                    if (y < 6) { px[y * w + x] = new Color32(84, 48, 24, 255); continue; }
                    if (y < 9) { px[y * w + x] = new Color32(128, 78, 42, 255); continue; }
                    if (y < 12) { px[y * w + x] = new Color32(30, 14, 6, 255); continue; }

                    float g = Mathf.Sin(y * 0.62f + Mathf.Sin(x * 0.02f) * 2.4f) * 0.028f;
                    float shade = Mathf.Lerp(0.84f, 1.08f, ny);
                    if (y > h - 6) shade *= 0.70f;

                    Color col = new Color(
                        Mathf.Clamp01(0.28f * shade + g),
                        Mathf.Clamp01(0.15f * shade + g * 0.7f),
                        Mathf.Clamp01(0.08f * shade + g * 0.5f),
                        1f);

                    // Carved triangular corner scroll reliefs on left and right ends of header bar
                    int mx = Mathf.Min(x, w - 1 - x);
                    int myTop = h - 1 - y;
                    int myBot = y - 12;
                    if (mx >= 3 && mx < 40 && myBot >= 2 && myTop >= 3)
                    {
                        float dCornerTop = mx * 0.85f + myTop * 1.15f;
                        float dCornerBot = mx * 0.85f + myBot * 1.15f;
                        bool inRelief = dCornerTop < 30f || dCornerBot < 22f;
                        if (inRelief)
                        {
                            bool onRidge = Mathf.Abs(dCornerTop - 26f) < 2.2f || Mathf.Abs(dCornerBot - 18f) < 2.2f
                                || Mathf.Abs(mx - 6f) < 1.8f;
                            bool onSwirl = Mathf.Abs(Vector2.Distance(new Vector2(mx, myTop), new Vector2(14f, 12f)) - 5.2f) < 1.6f;
                            if (onRidge || onSwirl)
                                col = Color.Lerp(col, new Color(0.54f, 0.34f, 0.18f, 1f), 0.70f);
                            else
                                col = Color.Lerp(col, new Color(0.16f, 0.08f, 0.04f, 1f), 0.35f);
                        }
                    }

                    px[y * w + x] = col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateWeatheredParchmentSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            Color centerCol = new Color(0.95f, 0.85f, 0.65f, 1f);
            Color edgeCol = new Color(0.77f, 0.58f, 0.34f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float edgeY = Mathf.Min(ny, 1f - ny) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float edgeX = Mathf.Min(nx, 1f - nx) * 2f;
                    float vig = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(edgeX, edgeY) / 0.24f));

                    float mottle = (Mathf.Sin(x * 0.038f + y * 0.028f) * Mathf.Cos(y * 0.048f - x * 0.02f)) * 0.017f;
                    Color c = Color.Lerp(edgeCol, centerCol, vig);

                    if (y > h - 16)
                    {
                        float t = (float)(y - (h - 16)) / 16f;
                        c = Color.Lerp(c, new Color(0.42f, 0.25f, 0.12f, 1f), t * 0.40f);
                    }

                    c.r = Mathf.Clamp01(c.r + mottle);
                    c.g = Mathf.Clamp01(c.g + mottle * 0.85f);
                    c.b = Mathf.Clamp01(c.b + mottle * 0.60f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateOrnateArrowDividerSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            int midX = w / 2;
            int midY = h / 2;
            Color32 ink = new Color32(126, 80, 38, 225);
            Color32 light = new Color32(248, 226, 178, 150);

            // Main crisp horizontal rule with subtle highlight below
            for (int x = 10; x < w - 10; x++)
            {
                int dm = Mathf.Abs(x - midX);
                if (dm < 18) continue;
                px[midY * w + x] = ink;
                if (midY - 1 >= 0) px[(midY - 1) * w + x] = light;
            }

            // Left & right tiny arrowheads (< and >)
            for (int d = 0; d <= 7; d++)
            {
                int dy = Mathf.RoundToInt(d * 0.65f);
                if (midY + dy < h) { px[(midY + dy) * w + (8 + d)] = ink; px[(midY + dy) * w + (w - 9 - d)] = ink; }
                if (midY - dy >= 0) { px[(midY - dy) * w + (8 + d)] = ink; px[(midY - dy) * w + (w - 9 - d)] = ink; }
            }

            // Center filigree diamond + symmetric leaf wings
            for (int y = 0; y < h; y++)
            {
                for (int x = midX - 24; x <= midX + 24; x++)
                {
                    if (x < 0 || x >= w) continue;
                    float dx = Mathf.Abs(x - midX);
                    float dy = Mathf.Abs(y - midY);
                    float diamond = dx * 0.72f + dy * 1.1f;
                    bool onCenterDiamond = diamond <= 6.5f && diamond >= 3.2f;
                    bool onWing = dx >= 7f && dx <= 21f && Mathf.Abs((y - midY) - Mathf.Sin((dx - 7f) * 0.30f) * 3.8f) < 1.3f;
                    if (onCenterDiamond || onWing || (dx <= 1.5f && dy <= 1.5f))
                    {
                        px[y * w + x] = ink;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateBeveledButtonSprite(int w, int h, Color topCol, Color botCol, Color rimLight)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f + 1.5f;
            float halfW = w * 0.5f - 3f;
            float halfH = h * 0.5f - 4f;

            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Clamp01((float)y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, 8f);
                    if (sd > 0f)
                    {
                        float sdShad = SignedDistRoundedBox(x - cx, y - (cy - 3f), halfW, halfH, 8f);
                        if (sdShad < 3f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - (sdShad + 0.5f) / 3.5f) * 100f);
                            px[y * w + x] = new Color32(28, 14, 6, a);
                        }
                        else px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (sd > -2.6f)
                    {
                        px[y * w + x] = new Color32(34, 17, 8, 255);
                    }
                    else if (sd > -5.5f)
                    {
                        px[y * w + x] = (y > cy) ? rimLight : Color.Lerp(botCol, Color.black, 0.35f);
                    }
                    else
                    {
                        px[y * w + x] = Color.Lerp(botCol, topCol, ny);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateGoldCoinSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float r = w * 0.42f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r + 1.5f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    if (d > r - 1.2f) { px[y * w + x] = new Color32(92, 50, 10, 255); continue; }
                    if (d > r - 4.4f)
                    {
                        float t = Mathf.Clamp01(0.5f + (dy - dx * 0.35f) / (2f * r));
                        px[y * w + x] = Color.Lerp(new Color(0.84f, 0.52f, 0.08f, 1f), new Color(1.00f, 0.93f, 0.58f, 1f), t);
                        continue;
                    }
                    if (d > r - 5.8f) { px[y * w + x] = new Color32(150, 92, 16, 255); continue; }
                    float grad = Mathf.Clamp01((dy + r) / (2f * r));
                    px[y * w + x] = Color.Lerp(new Color(0.92f, 0.64f, 0.14f, 1f), new Color(1.00f, 0.89f, 0.42f, 1f), grad);
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateFourPointXpStarSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float outerR = w * 0.44f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / outerR;
                    float dy = (y - cy) / outerR;
                    float metric = Mathf.Pow(Mathf.Abs(dx), 0.62f) + Mathf.Pow(Mathf.Abs(dy), 0.62f);
                    if (metric > 1.12f) { px[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                    if (metric > 0.90f) { px[y * w + x] = new Color32(84, 44, 14, 255); continue; }

                    Color facet;
                    if (dx <= 0f && dy >= 0f) facet = new Color(1.00f, 0.95f, 0.56f, 1f);
                    else if (dx > 0f && dy >= 0f) facet = new Color(0.99f, 0.84f, 0.34f, 1f);
                    else if (dx <= 0f && dy < 0f) facet = new Color(0.96f, 0.78f, 0.28f, 1f);
                    else facet = new Color(0.88f, 0.60f, 0.16f, 1f);

                    float glow = Mathf.Clamp01(1f - metric * 1.15f);
                    px[y * w + x] = Color.Lerp(facet, new Color(1f, 0.98f, 0.78f, 1f), glow * 0.45f);
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateApplePieIconSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.52f;
            float rx = w * 0.43f;
            float ry = h * 0.28f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float nyTop = (y - cy) / ry;
                    float dTop = nx * nx + nyTop * nyTop;

                    float nyPan = (y - (cy - 5f)) / (ry * 1.05f);
                    float dPan = (nx * 1.08f) * (nx * 1.08f) + nyPan * nyPan;

                    if (dTop <= 1.15f)
                    {
                        if (dTop > 0.92f) px[y * w + x] = new Color32(62, 30, 10, 255);
                        else if (dTop > 0.64f)
                        {
                            // Scalloped golden crust rim
                            float crimp = Mathf.Sin(Mathf.Atan2(nyTop, nx) * 14f) * 0.12f;
                            px[y * w + x] = Color.Lerp(new Color(0.82f, 0.50f, 0.16f, 1f), new Color(0.98f, 0.76f, 0.36f, 1f), 0.55f + crimp);
                        }
                        else
                        {
                            // Lattice crust over warm cinnamon apple filling
                            float g1 = Mathf.Abs(Mathf.Sin((x + y) * 0.55f));
                            float g2 = Mathf.Abs(Mathf.Sin((x - y) * 0.55f));
                            bool lattice = g1 > 0.68f || g2 > 0.68f;
                            px[y * w + x] = lattice ? new Color32(236, 174, 78, 255) : new Color32(158, 72, 22, 255);
                        }
                    }
                    else if (y < cy && dPan <= 1.05f)
                    {
                        px[y * w + x] = dPan > 0.86f ? new Color32(48, 26, 12, 255) : new Color32(146, 106, 72, 255);
                    }
                    else
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniWheatSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            Color32 outline = new Color32(58, 30, 10, 255);
            Color32 gold = new Color32(244, 194, 86, 255);

            for (float t = 0f; t <= 1f; t += 0.02f)
            {
                float sx = Mathf.Lerp(8f, 38f, t);
                float sy = Mathf.Lerp(8f, 38f, t);
                DrawFilledDisc(px, w, h, sx, sy, 1.8f, outline);
            }
            for (int k = 0; k < 4; k++)
            {
                float t = 0.28f + k * 0.18f;
                float bx = Mathf.Lerp(8f, 38f, t);
                float by = Mathf.Lerp(8f, 38f, t);
                DrawFilledDisc(px, w, h, bx - 3.5f, by + 4.0f, 3.6f, outline);
                DrawFilledDisc(px, w, h, bx - 3.5f, by + 4.0f, 2.4f, gold);
                DrawFilledDisc(px, w, h, bx + 4.0f, by - 3.5f, 3.6f, outline);
                DrawFilledDisc(px, w, h, bx + 4.0f, by - 3.5f, 2.4f, gold);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateProduceBasketSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);
            DrawFilledDisc(px, w, h, 24f, 24f, 16f, new Color32(62, 30, 10, 255));
            DrawFilledDisc(px, w, h, 24f, 24f, 13.5f, new Color32(216, 154, 62, 255));
            DrawFilledDisc(px, w, h, 20f, 28f, 5.5f, new Color32(216, 62, 46, 255));
            DrawFilledDisc(px, w, h, 29f, 26f, 5.5f, new Color32(104, 174, 64, 255));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DrawFilledDisc(Color32[] px, int w, int h, float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1));
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx * dx + dy * dy <= r2) px[y * w + x] = col;
                }
            }
        }

        private static void DrawRivet(Color32[] px, int w, int h, float cx, float cy, float radius)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= radius + 1.1f)
                    {
                        if (d > radius - 0.6f)
                        {
                            px[y * w + x] = new Color32(28, 14, 6, 255);
                        }
                        else
                        {
                            float spec = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-1.1f, 1.1f)) / (radius * 1.4f));
                            px[y * w + x] = Color.Lerp(new Color(0.46f, 0.30f, 0.16f, 1f), new Color(0.92f, 0.80f, 0.56f, 1f), spec);
                        }
                    }
                }
            }
        }

        private static float SignedDistRoundedBox(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - r;
        }
    }
}
