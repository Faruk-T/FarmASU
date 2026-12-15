using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Production;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Phase 3 Building Visual Atmosphere ("Şeffaf Camlar & Gece Yaşayan Çiftlik"):
    /// 1. Converts all building window/glass materials to crisp, realistic URP Transparent Glass
    ///    so the player can see cleanly inside every building (Bakery, Dairy, Sugar Mill, Feed Mill,
    ///    Animal Barn, Barn, Merchant Shop, Cottage).
    /// 2. Spawns warm golden interior PointLights inside farm buildings that fade ON smoothly at dusk/night
    ///    (17:45-06:45), casting cozy warm light out through the transparent windows onto the yard!
    /// </summary>
    public class FarmBuildingAtmosphereController : MonoBehaviour
    {
        public static FarmBuildingAtmosphereController Instance { get; private set; }

        private readonly HashSet<GameObject> _processedRoots = new HashSet<GameObject>();
        private readonly HashSet<Material> _processedMaterials = new HashSet<Material>();
        private readonly List<Material> _glassMaterials = new List<Material>();
        private readonly List<Light> _buildingNightLights = new List<Light>();

        private float _nextScanTime;
        private float _currentNightFactor = -1f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int BlendPreserveSpecId = Shader.PropertyToID("_BlendModePreserveSpecular");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
        private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public static FarmBuildingAtmosphereController EnsureInstance()
        {
            if (Instance != null) return Instance;

            FarmBuildingAtmosphereController existing = FindAnyObjectByType<FarmBuildingAtmosphereController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FarmBuildingAtmosphereController]");
            Instance = go.AddComponent<FarmBuildingAtmosphereController>();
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
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + 1.5f;
                ScanAndEnhanceBuildings();
            }

            UpdateNightGlowIntensity();
        }

        private void ScanAndEnhanceBuildings()
        {
            // 1. Starter Cottage (Witchs_house)
            GameObject cottage = GameObject.Find("Witchs_house");
            if (cottage != null)
            {
                ProcessBuildingRoot(cottage, lightRange: 12.5f, exteriorPorchBias: true);
            }

            // 2. Production Machines (Bakery, Dairy, Sugar Mill, Feed Mill)
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                if (machines[i] != null) ProcessBuildingRoot(machines[i].gameObject, lightRange: 10.5f, exteriorPorchBias: false);
            }

            // 3. World Stations (Merchant Shop, Barn, Silo)
            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                WorldStationInteractable st = stations[i];
                if (st == null) continue;
                if (st.StationKind == WorldStationKind.MerchantShop || st.StationKind == WorldStationKind.FarmBarn)
                {
                    ProcessBuildingRoot(st.gameObject, lightRange: 11.0f, exteriorPorchBias: false);
                }
            }

            // 4. Animal Barns & Chicken Coops
            AnimalBarnController[] barns = FindObjectsByType<AnimalBarnController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < barns.Length; i++)
            {
                if (barns[i] != null) ProcessBuildingRoot(barns[i].gameObject, lightRange: 12.0f, exteriorPorchBias: false);
            }

            ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < coops.Length; i++)
            {
                if (coops[i] != null) ProcessBuildingRoot(coops[i].gameObject, lightRange: 7.5f, exteriorPorchBias: false);
            }

            // 5. Catch any placed shelter or building registered via RemovableStructure (e.g. Barns, Coops, Mills, Dairy)
            RemovableStructure[] placed = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < placed.Length; i++)
            {
                RemovableStructure rs = placed[i];
                if (rs == null || string.IsNullOrEmpty(rs.StructureId)) continue;
                string id = rs.StructureId.ToLowerInvariant();
                if (id.Contains("barn") || id.Contains("coop") || id.Contains("bakery") || id.Contains("dairy") ||
                    id.Contains("mill") || id.Contains("shop") || id.Contains("silo"))
                {
                    ProcessBuildingRoot(rs.gameObject, lightRange: 11.0f, exteriorPorchBias: false);
                }
            }
        }

        private void ProcessBuildingRoot(GameObject root, float lightRange, bool exteriorPorchBias)
        {
            if (!_processedRoots.Add(root)) return;

            // Pass A: Convert every glass/window material on this building to crisp transparent URP glass
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds combined = new Bounds(root.transform.position + Vector3.up * 1.5f, Vector3.one * 2f);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;

                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);

                bool rendererLooksLikeGlass = IsGlassName(r.gameObject.name);
                Material[] mats = r.materials; // Instance materials cleanly so shared assets aren't mutated on disk
                bool modified = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;

                    bool matIsGlass = IsGlassName(mat.name) || (mats.Length == 1 && rendererLooksLikeGlass && !IsNonGlassName(mat.name));
                    if (matIsGlass)
                    {
                        ConvertMaterialToTransparentGlass(mat);
                        if (_processedMaterials.Add(mat))
                        {
                            _glassMaterials.Add(mat);
                        }
                        modified = true;
                    }
                }

                if (modified)
                {
                    r.materials = mats;
                    r.shadowCastingMode = ShadowCastingMode.Off; // Transparent window panes shouldn't cast opaque dark shadows!
                }
            }

            // Pass B: Attach a warm cozy interior night PointLight
            if (root.transform.Find("NightInteriorGlowLight") == null)
            {
                GameObject lightGo = new GameObject("NightInteriorGlowLight");
                lightGo.transform.SetParent(root.transform, true);

                Vector3 lightWorldPos = new Vector3(
                    combined.center.x,
                    Mathf.Lerp(combined.min.y, combined.max.y, 0.52f),
                    combined.center.z);

                if (exteriorPorchBias)
                {
                    // Place slightly near the front door/windows of the stone cottage so it casts cozy golden light onto the porch
                    lightWorldPos += root.transform.forward * 1.8f + Vector3.up * 0.4f;
                }

                lightGo.transform.position = lightWorldPos;

                Light lt = lightGo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(1.0f, 0.74f, 0.36f);
                lt.range = lightRange;
                lt.intensity = 0f;
                lt.shadows = LightShadows.None;
                _buildingNightLights.Add(lt);
            }
        }

        private static bool IsNonGlassName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return false;
            string lower = rawName.ToLowerInvariant();
            return lower.Contains("frame") || lower.Contains("cerceve") || lower.Contains("kasa") ||
                   lower.Contains("mullion") || lower.Contains("trim") || lower.Contains("sill") ||
                   lower.Contains("wood") || lower.Contains("ahsap") || lower.Contains("govde") ||
                   lower.Contains("ayak") || lower.Contains("timber") || lower.Contains("plank") ||
                   lower.Contains("iron") || lower.Contains("shutter") || lower.Contains("panjur") ||
                   lower.Contains("pervaz") || lower.Contains("stone") || lower.Contains("brick") ||
                   lower.Contains("roof") || lower.Contains("wall");
        }

        private static bool IsGlassName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName) || IsNonGlassName(rawName)) return false;
            string lower = rawName.ToLowerInvariant();
            return lower.Contains("glass") || lower.Contains("cam") || lower.Contains("pane") || lower.Contains("window");
        }

        private static void ConvertMaterialToTransparentGlass(Material mat)
        {
            if (mat == null) return;

            // Ensure URP Lit shader so transparency flags take effect consistently in Unity 6 URP 17
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null && mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            // Clear any opaque albedo texture that could turn the window pane solid/milky
            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, null);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, null);

            // Configure clean, crystal-clear double-sided alpha-blended glass
            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);             // Transparent
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);                 // Alpha
            if (mat.HasProperty(BlendPreserveSpecId)) mat.SetFloat(BlendPreserveSpecId, 0f);
            if (mat.HasProperty(AlphaClipId)) mat.SetFloat(AlphaClipId, 0f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(SrcBlendAlphaId)) mat.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
            if (mat.HasProperty(DstBlendAlphaId)) mat.SetFloat(DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
            if (mat.HasProperty(CullId)) mat.SetFloat(CullId, 0f);                   // Double-sided (clear from inside & outside)

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_EMISSION");
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.renderQueue = (int)RenderQueue.Transparent;

            Color clearGlassTint = new Color(0.84f, 0.94f, 1.0f, 0.13f);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, clearGlassTint);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, clearGlassTint);
            if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, Color.black);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, 0.86f);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, 0.04f);
        }

        private void UpdateNightGlowIntensity()
        {
            TimeManager tm = TimeManager.Instance;
            float hour = tm != null ? (tm.Hour + tm.Minute / 60f) : 12f;

            // Smooth dusk ramp (17:45 -> 19:15) and dawn fade-out (05:30 -> 07:00)
            float targetNight;
            if (hour >= 19.25f || hour <= 5.5f) targetNight = 1f;
            else if (hour > 17.75f && hour < 19.25f) targetNight = Mathf.InverseLerp(17.75f, 19.25f, hour);
            else if (hour > 5.5f && hour < 7.0f) targetNight = 1f - Mathf.InverseLerp(5.5f, 7.0f, hour);
            else targetNight = 0f;

            if (Mathf.Abs(targetNight - _currentNightFactor) < 0.004f) return;
            _currentNightFactor = targetNight;

            // 1. Update warm interior PointLights
            float lightIntensity = targetNight * 3.5f;
            for (int i = _buildingNightLights.Count - 1; i >= 0; i--)
            {
                Light lt = _buildingNightLights[i];
                if (lt == null) { _buildingNightLights.RemoveAt(i); continue; }
                lt.intensity = lightIntensity;
                lt.enabled = lightIntensity > 0.02f;
            }

            // 2. Keep window glass crystal clear day & night (no opaque yellow emission blocking the view inside!)
            Color glassColor = Color.Lerp(
                new Color(0.84f, 0.94f, 1.00f, 0.13f),
                new Color(0.96f, 0.92f, 0.82f, 0.15f),
                targetNight);

            for (int i = _glassMaterials.Count - 1; i >= 0; i--)
            {
                Material mat = _glassMaterials[i];
                if (mat == null) { _glassMaterials.RemoveAt(i); continue; }
                if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, glassColor);
                if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, glassColor);
                if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, Color.black);
            }
        }
    }
}
