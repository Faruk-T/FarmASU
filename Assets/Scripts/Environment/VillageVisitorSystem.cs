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

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.AddGold(OfferGold);
            }
            FarmProgressionManager.EnsureInstance()?.AddXP(OfferXP);
            FarmAudioAndVfxFeedback.PlayCoinReward();
            FarmJournalAndAchievementsManager.EnsureInstance()?.RecordVillagerSale(OfferGold);

            ToastNotificationUI.Show(
                $"{VillagerName}: \"{AcceptLine}\" (+{OfferGold}g, +{OfferXP} XP)",
                ToastType.Success,
                duration: 4.0f);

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
            if (_sellLabel != null) _sellLabel.text = canSell ? $"VER GİTSİN (+{_activeVisitor.OfferGold}g)" : "ELDE YOK Kİ";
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
            cRt.sizeDelta = new Vector2(510f, 338f);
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

            _greetingText = MakeText(card.transform, "Greeting", font, 15f, FontStyles.Italic, new Color32(96, 64, 34, 255), TextAlignmentOptions.Center);
            _greetingText.textWrappingMode = TextWrappingModes.Normal;
            _greetingText.enableAutoSizing = true;
            _greetingText.fontSizeMin = 12f;
            _greetingText.fontSizeMax = 15.5f;
            RectTransform gRt = _greetingText.rectTransform;
            gRt.anchorMin = new Vector2(0f, 1f);
            gRt.anchorMax = new Vector2(1f, 1f);
            gRt.pivot = new Vector2(0.5f, 1f);
            gRt.anchoredPosition = new Vector2(0f, -54f);
            gRt.sizeDelta = new Vector2(-38f, 76f);

            _offerText = MakeText(card.transform, "OfferDetails", font, 16f, FontStyles.Normal, new Color32(52, 32, 16, 255), TextAlignmentOptions.Center);
            _offerText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform oRt = _offerText.rectTransform;
            oRt.anchorMin = new Vector2(0f, 1f);
            oRt.anchorMax = new Vector2(1f, 1f);
            oRt.pivot = new Vector2(0.5f, 1f);
            oRt.anchoredPosition = new Vector2(0f, -140f);
            oRt.sizeDelta = new Vector2(-36f, 112f);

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

            Button declineBtn = MakeBtn(card.transform, "DeclineBtn", "YOK VALLA, SONRA GEL", font, 13.5f, new Color32(156, 62, 46, 255), out _, out _);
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
