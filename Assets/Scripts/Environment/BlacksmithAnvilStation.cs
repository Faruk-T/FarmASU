using System.Collections;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Physical 3D Village Blacksmith Anvil & Forge Brazier Station ("Demirci Örsü"):
    /// Spawns neatly near the Merchant Shop / Village Square edge without encroaching on buildings or plots.
    /// Pressing [E] opens ToolUpgradeUI to forge Copper / Iron / Gold tools!
    /// </summary>
    public class BlacksmithAnvilStation : MonoBehaviour, IInteractable
    {
        public static BlacksmithAnvilStation Instance { get; private set; }

        private Light _emberLight;
        private Material _emberMat;

        public string InteractionPrompt => "Demirci Örsü — Alet Yükselt";

        public static BlacksmithAnvilStation EnsureSpawned()
        {
            if (Instance != null) return Instance;
            BlacksmithAnvilStation existing = FindAnyObjectByType<BlacksmithAnvilStation>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            if (FindAnyObjectByType<PlayerController>() == null) return null;

            GameObject go = new GameObject("BlacksmithAnvil_3D");
            Instance = go.AddComponent<BlacksmithAnvilStation>();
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
            if (!Application.isPlaying) return;
            StartCoroutine(PlaceAndBuildAfterBootstrap());
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_emberLight != null && _emberLight.enabled)
            {
                _emberLight.intensity = 1.65f + Mathf.Sin(Time.time * 7.5f) * 0.28f;
            }
        }

        private IEnumerator PlaceAndBuildAfterBootstrap()
        {
            yield return new WaitForSeconds(0.24f);
            PositionSafelyNearMerchant();
            BuildAnvilVisuals();
            InteractiveGrassSystem.RegisterStaticGrassExclusion(transform.position, 2.25f);
        }

        private void PositionSafelyNearMerchant()
        {
            Vector3[] candidates =
            {
                new Vector3(8.6f, 0f, -0.6f),
                new Vector3(5.6f, 0f, -3.2f),
                new Vector3(9.4f, 0f, 7.6f),
                new Vector3(-5.8f, 0f, -2.4f)
            };

            // Also try right beside live Merchant Shop outside its right flank
            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Vector3 chosen = candidates[0];
            bool foundClear = false;

            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null && stations[i].StationKind == WorldStationKind.MerchantShop &&
                    !string.Equals(stations[i].gameObject.name, "Pointer", System.StringComparison.OrdinalIgnoreCase))
                {
                    Vector3 flank = stations[i].transform.TransformPoint(new Vector3(4.3f, 0f, -0.4f));
                    if (!VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(flank, 1.35f) && !IsNearSoil(flank))
                    {
                        chosen = flank;
                        foundClear = true;
                    }
                    break;
                }
            }

            if (!foundClear)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    if (!VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(candidates[i], 1.35f) && !IsNearSoil(candidates[i]))
                    {
                        chosen = candidates[i];
                        break;
                    }
                }
            }

            SoilPlotPlacer.SampleGroundPointAndNormal(new Vector3(chosen.x, 20f, chosen.z), out Vector3 grounded, out _);
            transform.position = grounded;
            transform.rotation = Quaternion.Euler(0f, -130f, 0f);
        }

        private static bool IsNearSoil(Vector3 pos)
        {
            if (pos.x >= -4.2f && pos.x <= 1.2f && pos.z >= 1.6f && pos.z <= 5.8f) return true;
            FarmSoilPlot[] plots = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < plots.Length; i++)
            {
                if (plots[i] == null) continue;
                Vector3 p = plots[i].transform.position;
                if ((p.x - pos.x) * (p.x - pos.x) + (p.z - pos.z) * (p.z - pos.z) < 2.2f * 2.2f) return true;
            }
            return false;
        }

        private void BuildAnvilVisuals()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material woodDark = MakeMat(sh, new Color(0.30f, 0.19f, 0.10f, 1f), 0.16f);
            Material woodBark = MakeMat(sh, new Color(0.24f, 0.15f, 0.08f, 1f), 0.12f);
            Material ironMat  = MakeMat(sh, new Color(0.22f, 0.24f, 0.28f, 1f), 0.68f);
            Material steelTop = MakeMat(sh, new Color(0.42f, 0.45f, 0.50f, 1f), 0.80f);
            Material stoneMat = MakeMat(sh, new Color(0.46f, 0.45f, 0.43f, 1f), 0.18f);
            Material waterMat = MakeMat(sh, new Color(0.22f, 0.52f, 0.68f, 0.90f), 0.85f);
            Material roofMat  = MakeMat(sh, new Color(0.40f, 0.20f, 0.12f, 1f), 0.15f);

            _emberMat = MakeMat(sh, new Color(1.0f, 0.42f, 0.10f, 1f), 0.25f);
            if (_emberMat.HasProperty("_EmissionColor"))
            {
                _emberMat.EnableKeyword("_EMISSION");
                _emberMat.SetColor("_EmissionColor", new Color(1.0f, 0.36f, 0.06f) * 2.6f);
            }

            // 1. Stone hearth slab base
            MakePart(PrimitiveType.Cube, "StoneFloor", new Vector3(0f, 0.05f, 0f), new Vector3(3.10f, 0.10f, 2.20f), stoneMat, solid: false);

            // 2. Rustic timber awning frame over the blacksmith workbench
            MakePart(PrimitiveType.Cube, "PostFL", new Vector3(-1.38f, 1.25f, 0.88f), new Vector3(0.16f, 2.40f, 0.16f), woodDark, solid: true);
            MakePart(PrimitiveType.Cube, "PostFR", new Vector3( 1.38f, 1.25f, 0.88f), new Vector3(0.16f, 2.40f, 0.16f), woodDark, solid: true);
            MakePart(PrimitiveType.Cube, "PostBL", new Vector3(-1.38f, 1.15f, -0.88f), new Vector3(0.16f, 2.20f, 0.16f), woodDark, solid: true);
            MakePart(PrimitiveType.Cube, "PostBR", new Vector3( 1.38f, 1.15f, -0.88f), new Vector3(0.16f, 2.20f, 0.16f), woodDark, solid: true);
            Transform roof = MakePart(PrimitiveType.Cube, "AwningRoof", new Vector3(0f, 2.46f, 0f), new Vector3(3.36f, 0.12f, 2.38f), roofMat, solid: false);
            roof.localRotation = Quaternion.Euler(-8f, 0f, 0f);

            // 3. Heavy Oak Stump + Forged Iron Anvil (centerpiece!)
            MakePart(PrimitiveType.Cylinder, "AnvilStump", new Vector3(-0.32f, 0.36f, 0.12f), new Vector3(0.58f, 0.34f, 0.58f), woodBark, solid: true);
            MakePart(PrimitiveType.Cube, "AnvilFoot", new Vector3(-0.32f, 0.72f, 0.12f), new Vector3(0.56f, 0.12f, 0.34f), ironMat, solid: false);
            MakePart(PrimitiveType.Cube, "AnvilWaist", new Vector3(-0.32f, 0.84f, 0.12f), new Vector3(0.34f, 0.18f, 0.24f), ironMat, solid: false);
            MakePart(PrimitiveType.Cube, "AnvilFace", new Vector3(-0.30f, 0.99f, 0.12f), new Vector3(0.74f, 0.14f, 0.30f), steelTop, solid: false);
            Transform horn = MakePart(PrimitiveType.Cube, "AnvilHorn", new Vector3(0.16f, 0.99f, 0.12f), new Vector3(0.28f, 0.10f, 0.16f), steelTop, solid: false);
            horn.localRotation = Quaternion.Euler(0f, 0f, -8f);

            // Forging hammer resting on top of the anvil
            Transform hHandle = MakePart(PrimitiveType.Cylinder, "HammerHandle", new Vector3(-0.40f, 1.10f, 0.16f), new Vector3(0.04f, 0.24f, 0.04f), woodDark, solid: false);
            hHandle.localRotation = Quaternion.Euler(0f, 24f, 90f);
            MakePart(PrimitiveType.Cube, "HammerHead", new Vector3(-0.18f, 1.11f, 0.10f), new Vector3(0.14f, 0.09f, 0.09f), ironMat, solid: false);

            // 4. Stone Charcoal Forge Brazier with Glowing Embers (right side)
            MakePart(PrimitiveType.Cube, "ForgePedestal", new Vector3(0.86f, 0.45f, -0.22f), new Vector3(0.92f, 0.86f, 0.88f), stoneMat, solid: true);
            MakePart(PrimitiveType.Cube, "ForgeRim", new Vector3(0.86f, 0.92f, -0.22f), new Vector3(0.98f, 0.10f, 0.94f), ironMat, solid: false);
            MakePart(PrimitiveType.Cube, "GlowingCoals", new Vector3(0.86f, 0.91f, -0.22f), new Vector3(0.72f, 0.12f, 0.68f), _emberMat, solid: false);

            // Subtle non-shadow warm forge glow light
            GameObject lightGo = new GameObject("ForgeEmberLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0.86f, 1.38f, -0.10f);
            _emberLight = lightGo.AddComponent<Light>();
            _emberLight.type = LightType.Point;
            _emberLight.color = new Color(1.0f, 0.56f, 0.20f);
            _emberLight.range = 6.2f;
            _emberLight.intensity = 1.65f;
            _emberLight.shadows = LightShadows.None;

            // 5. Quench Water Barrel (left side)
            MakePart(PrimitiveType.Cylinder, "QuenchBarrel", new Vector3(-1.05f, 0.38f, -0.35f), new Vector3(0.54f, 0.38f, 0.54f), woodDark, solid: true);
            MakePart(PrimitiveType.Cylinder, "QuenchWater", new Vector3(-1.05f, 0.74f, -0.35f), new Vector3(0.46f, 0.03f, 0.46f), waterMat, solid: false);

            // 6. Hanging wooden "DEMİRCİ ÖRSÜ" header sign
            MakePart(PrimitiveType.Cube, "SignPlaque", new Vector3(0f, 2.20f, 0.92f), new Vector3(1.85f, 0.38f, 0.08f), woodDark, solid: false);
            GameObject txtGo = new GameObject("SignLabel");
            txtGo.transform.SetParent(transform, false);
            txtGo.transform.localPosition = new Vector3(0f, 2.20f, 0.98f);
            txtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMeshPro tmp = txtGo.AddComponent<TextMeshPro>();
            tmp.text = "DEMİRCİ ÖRSÜ";
            tmp.fontSize = 2.2f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1.0f, 0.90f, 0.64f, 1f);
            tmp.outlineWidth = 0.20f;
            tmp.outlineColor = new Color(0.16f, 0.08f, 0.03f, 1f);
            tmp.rectTransform.sizeDelta = new Vector2(1.8f, 0.36f);

            // Generous interaction trigger right at the anvil front
            BoxCollider trig = gameObject.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 1.0f, 0.35f);
            trig.size = new Vector3(3.1f, 2.2f, 2.4f);
        }

        private Transform MakePart(PrimitiveType type, string partName, Vector3 localPos, Vector3 localScale, Material mat, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!solid)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                if (!solid) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go.transform;
        }

        private static Material MakeMat(Shader sh, Color col, float smoothness)
        {
            Material m = new Material(sh);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            ToolUpgradeUI ui = ToolUpgradeUI.EnsureCreated();
            if (ui == null) return;
            if (UIManager.Instance != null) UIManager.Instance.OpenModal(ui);
            else ui.Open();
        }
    }
}
