using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.UI;
using TMPro;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Interactive Doghouse ("Köpek Kulübesi") controller:
    /// - Spawns & pairs the 1:1 rigged Kangal Shepherd Dog (coban_kopegi.fbx) right outside the porch
    /// - Press [E] near the doghouse (or dog) to open DoghouseMenuUI: rename the dog anytime & feed it!
    /// - Includes a 3D food bowl beside the porch that fills with kibble when fed and persists DogName + Hunger01.
    /// </summary>
    public class DoghouseController : MonoBehaviour, IInteractable
    {
        public const string StructureId = "doghouse_custom";
        public const int FeedGoldCost = 15;
        private const string PrefsNameKey   = "FarmASU_DogName_v1";
        private const string PrefsHungerKey = "FarmASU_DogHunger_v1";
        private const string DogModelPath   = "Models/Dog/coban_kopegi";
        private const string DogTexPath     = "Models/Dog/Tex_Kangal_Albedo";
        private const string HouseTexPath   = "Models/Dog/Tex_Doghouse_Albedo";

        public static readonly List<DoghouseController> ActiveDoghouses = new List<DoghouseController>();

        [SerializeField] private string _dogName = "Karabaş";
        [SerializeField] private float _hunger01 = 0.80f;

        private ShepherdDogAI _pairedDog;
        private GameObject _bowlKibbleVisual;
        private Transform _bowlRoot;
        private TextMeshPro _signNameText;

        public string DogName => string.IsNullOrWhiteSpace(_dogName) ? "Karabaş" : _dogName;
        public float Hunger01 => Mathf.Clamp01(_hunger01);
        public bool IsFedAndHappy => _hunger01 >= 0.35f;
        public ShepherdDogAI PairedDog => _pairedDog;

        public Vector3 PorchFrontWorldPos => transform.TransformPoint(new Vector3(0f, 0f, 1.55f));
        public Vector3 FoodBowlWorldPos => _bowlRoot != null ? _bowlRoot.position : transform.TransformPoint(new Vector3(0.72f, 0.08f, 0.85f));
        public Vector3 FoodBowlStandWorldPos => transform.TransformPoint(new Vector3(0.72f, 0f, 1.48f));

        public event Action OnDogStateChanged;

        public string InteractionPrompt
        {
            get
            {
                string hungerTag = _hunger01 < 0.35f ? "Acıktı!" : $"Tok %{Mathf.RoundToInt(_hunger01 * 100f)}";
                return $"{DogName}'ın Kulübesi ({hungerTag}) — İsim Değiştir & Besle";
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            DoghouseMenuUI.OpenFor(this);
        }

        private void OnEnable()
        {
            if (!ActiveDoghouses.Contains(this)) ActiveDoghouses.Add(this);
        }

        private void Start()
        {
            LoadPersistedDogData();
            EnsureUrpBakedMaterial(gameObject, HouseTexPath, smoothness: 0.22f);
            BuildFoodBowlAndNameplate();
            SpawnPairedShepherdDog();
            RefreshWorldVisuals();
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            // Gentle real-time hunger decay (~25 real minutes from full 100% down to 0%)
            float prev = _hunger01;
            _hunger01 = Mathf.Max(0f, _hunger01 - Time.deltaTime / 1500f);
            if (Mathf.FloorToInt(prev * 20f) != Mathf.FloorToInt(_hunger01 * 20f))
            {
                PlayerPrefs.SetFloat(PrefsHungerKey, _hunger01);
                RefreshWorldVisuals();
            }
        }

        private void OnDestroy()
        {
            ActiveDoghouses.Remove(this);
            if (_pairedDog != null)
            {
                Destroy(_pairedDog.gameObject);
                _pairedDog = null;
            }
        }

        public void RenameDog(string newName)
        {
            string cleaned = string.IsNullOrWhiteSpace(newName) ? "Karabaş" : newName.Trim();
            if (cleaned.Length > 20) cleaned = cleaned.Substring(0, 20).Trim();

            _dogName = cleaned;
            PlayerPrefs.SetString(PrefsNameKey, _dogName);
            PlayerPrefs.Save();

            RefreshWorldVisuals();
            _pairedDog?.TriggerHappyReaction();
            ToastNotificationUI.Show($"Köpeğinin yeni adı: {_dogName}!", ToastType.Success);
            OnDogStateChanged?.Invoke();
        }

        public bool TryFeedDog()
        {
            if (_hunger01 >= 0.96f)
            {
                ToastNotificationUI.Show($"{DogName} zaten tıka basa tok ve çok mutlu!", ToastType.Info);
                return false;
            }

            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
            {
                if (ClockAndGoldHUD.Instance.CurrentGold < FeedGoldCost)
                {
                    ToastNotificationUI.Show($"Köpek maması için {FeedGoldCost}g Altın gerekli!", ToastType.Warning);
                    return false;
                }
                ClockAndGoldHUD.Instance.AddGold(-FeedGoldCost);
            }

            _hunger01 = 1.0f;
            PlayerPrefs.SetFloat(PrefsHungerKey, _hunger01);
            PlayerPrefs.Save();

            RefreshWorldVisuals();
            _pairedDog?.CommandRunToBowlAndEat();
            FarmAudioAndVfxFeedback.PlayCoinReward();
            ToastNotificationUI.Show($"{DogName} mamasını yemek için kulübeye koşuyor! (-{FeedGoldCost}g)", ToastType.Success);
            OnDogStateChanged?.Invoke();
            return true;
        }

        private void LoadPersistedDogData()
        {
            if (PlayerPrefs.HasKey(PrefsNameKey))
            {
                string saved = PlayerPrefs.GetString(PrefsNameKey, "Karabaş");
                if (!string.IsNullOrWhiteSpace(saved)) _dogName = saved.Trim();
            }
            if (PlayerPrefs.HasKey(PrefsHungerKey))
            {
                _hunger01 = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefsHungerKey, 0.80f));
            }
        }

        private void BuildFoodBowlAndNameplate()
        {
            if (_bowlRoot == null)
            {
                GameObject bowlGo = new GameObject("DogFoodBowl");
                bowlGo.transform.SetParent(transform, false);
                bowlGo.transform.localPosition = new Vector3(0.76f, 0.0f, 0.82f);
                _bowlRoot = bowlGo.transform;

                // Ceramic rustic red-terracotta bowl
                GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rim.name = "BowlRim";
                rim.transform.SetParent(_bowlRoot, false);
                rim.transform.localPosition = new Vector3(0f, 0.07f, 0f);
                rim.transform.localScale = new Vector3(0.36f, 0.07f, 0.36f);
                DestroyCollider(rim);
                ApplySolidUrpColor(rim, new Color32(158, 56, 42, 255), smoothness: 0.55f);

                // Kibble mound inside bowl (visible when fed)
                _bowlKibbleVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _bowlKibbleVisual.name = "KibbleMound";
                _bowlKibbleVisual.transform.SetParent(_bowlRoot, false);
                _bowlKibbleVisual.transform.localPosition = new Vector3(0f, 0.11f, 0f);
                _bowlKibbleVisual.transform.localScale = new Vector3(0.28f, 0.10f, 0.28f);
                DestroyCollider(_bowlKibbleVisual);
                ApplySolidUrpColor(_bowlKibbleVisual, new Color32(108, 66, 34, 255), smoothness: 0.25f);
            }

            // Crisp floating name text right above the arched doghouse bone plaque
            if (_signNameText == null)
            {
                GameObject textGo = new GameObject("DogNameSign");
                textGo.transform.SetParent(transform, false);
                textGo.transform.localPosition = new Vector3(0f, 0.90f, 0.48f);
                textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                _signNameText = textGo.AddComponent<TextMeshPro>();
                _signNameText.text = DogName;
                _signNameText.fontSize = 1.65f;
                _signNameText.fontStyle = FontStyles.Bold;
                _signNameText.color = new Color32(252, 232, 178, 255);
                _signNameText.alignment = TextAlignmentOptions.Center;
                _signNameText.rectTransform.sizeDelta = new Vector2(1.4f, 0.35f);
            }
        }

        private void SpawnPairedShepherdDog()
        {
            if (_pairedDog != null) return;

            GameObject dogPrefab = Resources.Load<GameObject>(DogModelPath);
            if (dogPrefab == null) return;

            Vector3 spawnPos = PorchFrontWorldPos;
            spawnPos.y = SoilPlotPlacer.SampleGroundHeight(spawnPos).y;

            GameObject dogGo = Instantiate(dogPrefab, spawnPos, transform.rotation);
            dogGo.name = $"CobanKopegi_{DogName}";
            EnsureUrpBakedMaterial(dogGo, DogTexPath, smoothness: 0.25f);

            // Collider for clean [E] interaction with the dog anywhere in the village
            BoxCollider col = dogGo.GetComponent<BoxCollider>();
            if (col == null) col = dogGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.48f, 0f);
            col.size = new Vector3(0.55f, 0.92f, 1.15f);

            ShepherdDogAnimator anim = dogGo.GetComponent<ShepherdDogAnimator>();
            if (anim == null) anim = dogGo.AddComponent<ShepherdDogAnimator>();
            anim.BindRigBones();

            _pairedDog = dogGo.GetComponent<ShepherdDogAI>();
            if (_pairedDog == null) _pairedDog = dogGo.AddComponent<ShepherdDogAI>();
            _pairedDog.PairWithDoghouse(this);
        }

        private void RefreshWorldVisuals()
        {
            if (_bowlKibbleVisual != null)
            {
                _bowlKibbleVisual.SetActive(_hunger01 >= 0.25f);
            }

            if (_signNameText != null)
            {
                _signNameText.text = DogName;
            }

            if (_pairedDog != null)
            {
                _pairedDog.gameObject.name = $"CobanKopegi_{DogName}";
            }
        }

        public static void EnsureUrpBakedMaterial(GameObject targetRoot, string textureResourcePath, float smoothness)
        {
            if (targetRoot == null) return;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null) return;

            Texture2D tex = Resources.Load<Texture2D>(textureResourcePath);
            Renderer[] rends = targetRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.GetComponent<TextMeshPro>() != null) continue;

                Material mat = new Material(urpLit);
                mat.name = $"Mat_{targetRoot.name}_URP";
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                else mat.color = Color.white;
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                r.sharedMaterial = mat;
            }
        }

        private static void ApplySolidUrpColor(GameObject go, Color32 color, float smoothness)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r == null) return;
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (s == null) return;
            Material m = new Material(s);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            r.sharedMaterial = m;
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Destroy(c);
            else DestroyImmediate(c);
        }
    }
}
