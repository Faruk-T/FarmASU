using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// High-FPS GPU-Instanced Interactive Meadow Grass System powered by Nyxis_GrassInteractionSystem (Nyxis/URP_Grass).
    /// - Streams ~4,500-5,500 lush, two-tone olive-meadow grass tufts smoothly around the player in only a few draw calls.
    /// - Feeds smoothed player foot position (_GlobalPlayerPos) and jump/landing-reactive radius (_GlobalPlayerRadius)
    ///   so blades part realistically around boots, spring back upright mid-jump, and ripple outward on landing!
    /// - Automatically adapts tint to Day/Night sunlight (no neon glow at night) and wind speed to WeatherManager (Sunny/Cloudy/Rainy).
    /// - Keeps all FarmSoilPlots, stone paths, cottage/barn/silo/shop/machines, fruit tree mulch rings, and boulders grass-free!
    /// </summary>
    public class InteractiveGrassSystem : MonoBehaviour
    {
        public static InteractiveGrassSystem Instance { get; private set; }

        private const string ResourcesConfigPath = "Environment/InteractiveGrassAssetConfig";
        private const int MaxBatchSize = 1023;

        private static readonly int ShaderPlayerPosId = Shader.PropertyToID("_GlobalPlayerPos");
        private static readonly int ShaderPlayerRadiusId = Shader.PropertyToID("_GlobalPlayerRadius");
        private static readonly int ShaderInteractorsId = Shader.PropertyToID("_GlobalGrassInteractors");
        private static readonly int ShaderInteractorCountId = Shader.PropertyToID("_GlobalGrassInteractorCount");
        private const int MaxCreatureInteractors = 24;
        private static readonly int ShaderMainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ShaderTopColorId = Shader.PropertyToID("_TopColor");
        private static readonly int ShaderBottomColorId = Shader.PropertyToID("_BottomColor");
        private static readonly int ShaderShadowTintId = Shader.PropertyToID("_ShadowTint");
        private static readonly int ShaderBladeHeightId = Shader.PropertyToID("_BladeHeight");
        private static readonly int ShaderFlattenNormalsId = Shader.PropertyToID("_FlattenNormals");
        private static readonly int ShaderWindSpeedId = Shader.PropertyToID("_WindSpeed");
        private static readonly int ShaderWindStrengthId = Shader.PropertyToID("_WindStrength");
        private static readonly int ShaderPushStrengthId = Shader.PropertyToID("_PushStrength");
        private static readonly int ShaderBendDownStrengthId = Shader.PropertyToID("_BendDownStrength");
        private static readonly int ShaderFalloffSoftnessId = Shader.PropertyToID("_FalloffSoftness");
        private static readonly int ShaderCutoffId = Shader.PropertyToID("_Cutoff");

        [Header("Meadow Density & Streaming")]
        [SerializeField] private float _streamingRadius = 38.0f;
        [SerializeField] private float _fadeStartRadius = 30.0f;
        [SerializeField] private float _cellStep = 1.12f;
        [SerializeField] private float _farStreamingRadius = 78.0f;
        [SerializeField] private float _farFadeStartRadius = 58.0f;
        [SerializeField] private float _farCellStep = 3.00f;
        [SerializeField] private float _farWidthScale = 2.95f;
        [SerializeField] private float _farHeightScale = 1.22f;
        [SerializeField] private float _rebuildMoveThreshold = 11.0f;
        [SerializeField] private float _obstacleRefreshInterval = 6.0f;

        [Header("Cozy Farm Proportions")]
        [SerializeField] private float _targetGrassHeight = 0.61f;
        [SerializeField] private float _targetPatchWidth = 1.70f;
        [SerializeField] private float _rootSinkOffset = 0.02f;
        [Range(0.2f, 0.85f)]
        [SerializeField] private float _alphaCutoff = 0.38f;

        [Header("Cozy Valley Palette (Blends with Valley of Legacy Terrain)")]
        [SerializeField] private Color _baseBottomColor = new Color(0.18f, 0.28f, 0.10f, 1f);
        [SerializeField] private Color _baseTopColor = new Color(0.46f, 0.64f, 0.21f, 1f);
        [SerializeField] private Color _accentBottomColor = new Color(0.21f, 0.31f, 0.11f, 1f);
        [SerializeField] private Color _accentTopColor = new Color(0.60f, 0.74f, 0.26f, 1f);
        [SerializeField] private Color _shadowTint = new Color(0.50f, 0.59f, 0.43f, 1f);

        [Header("Nyxis Grass Physics Interaction")]
        [SerializeField] private float _pushRadius = 1.65f;
        [SerializeField] private float _pushSmoothTime = 0.055f;
        [SerializeField] private float _pushStrength = 0.78f;
        [SerializeField] private float _bendDownStrength = 0.36f;
        [SerializeField] private float _falloffSoftness = 1.65f;
        [SerializeField] private float _landingPulseBonusRadius = 0.42f;
        [SerializeField] private float _landingPulseDuration = 0.24f;

        private struct ExclusionRect
        {
            public float MinX, MaxX, MinZ, MaxZ;

            public ExclusionRect(float cx, float cz, float halfX, float halfZ)
            {
                MinX = cx - halfX;
                MaxX = cx + halfX;
                MinZ = cz - halfZ;
                MaxZ = cz + halfZ;
            }

            public bool Contains(float x, float z)
            {
                return x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
            }
        }

        private struct ExclusionCircle
        {
            public float CX, CZ, RadiusSq;

            public ExclusionCircle(float cx, float cz, float radius)
            {
                CX = cx;
                CZ = cz;
                RadiusSq = radius * radius;
            }

            public bool Contains(float x, float z)
            {
                float dx = x - CX;
                float dz = z - CZ;
                return (dx * dx + dz * dz) <= RadiusSq;
            }
        }

        private Mesh _grassMesh;
        private bool _ownsProceduralMesh;
        private Material _baseMaterial;
        private Material _accentMaterial;
        private RenderParams _baseRenderParams;
        private RenderParams _accentRenderParams;
        private bool _isReady;

        private float _meshBaseScaleXZ = 1f;
        private float _meshBaseScaleY = 1f;
        private float _meshMinY;

        private Transform _playerTransform;
        private CharacterController _playerCC;
        private Vector3 _smoothedPlayerPos;
        private Vector3 _pushPosVelocity;
        private float _currentActiveRadius;
        private bool _wasAirborne;
        private float _landingPulseTimer;

        private Vector3 _lastBuildCenter = new Vector3(99999f, 0f, 99999f);
        private float _nextObstacleRefreshTime;
        private bool _obstaclesDirty = true;

        private struct TrackedCreatureInteractor
        {
            public Transform Transform;
            public float Radius;
            public Vector3 SmoothedPos;
        }

        private readonly List<TrackedCreatureInteractor> _trackedCreatures = new List<TrackedCreatureInteractor>(32);
        private readonly HashSet<Transform> _seenCreatures = new HashSet<Transform>();
        private readonly Dictionary<Transform, Vector3> _prevSmoothedCreatures = new Dictionary<Transform, Vector3>(32);
        private readonly Vector4[] _interactorShaderBuffer = new Vector4[MaxCreatureInteractors];
        private float _nextCreatureScanTime;
        private bool _hasBuiltOnce;

        private readonly List<ExclusionRect> _exclRects = new List<ExclusionRect>(128);
        private readonly List<ExclusionCircle> _exclCircles = new List<ExclusionCircle>(256);

        private readonly List<Matrix4x4[]> _baseBatches = new List<Matrix4x4[]>(8);
        private readonly List<int> _baseBatchCounts = new List<int>(8);
        private readonly List<Matrix4x4[]> _accentBatches = new List<Matrix4x4[]>(4);
        private readonly List<int> _accentBatchCounts = new List<int>(4);

        private readonly List<Matrix4x4> _tempBaseMatrices = new List<Matrix4x4>(12288);
        private readonly List<Matrix4x4> _tempAccentMatrices = new List<Matrix4x4>(6144);

        public int ActiveBasePatchCount { get; private set; }
        public int ActiveAccentPatchCount { get; private set; }
        public bool IsUsingNyxisShader { get; private set; }
        public Vector3 SmoothedPushPosition => _smoothedPlayerPos;
        public float ActivePushRadius => _currentActiveRadius;

        public static InteractiveGrassSystem EnsureInstance()
        {
            if (Instance != null) return Instance;

            InteractiveGrassSystem existing = FindAnyObjectByType<InteractiveGrassSystem>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[InteractiveGrassSystem]");
            Instance = go.AddComponent<InteractiveGrassSystem>();
            return Instance;
        }

        private static readonly List<ExclusionCircle> s_staticWorldExclusions = new List<ExclusionCircle>(128);

        /// <summary>
        /// Registers a static grass-free circle (used by village stone courtyard paths, pond basin, fountain, and benches).
        /// </summary>
        public static void RegisterStaticGrassExclusion(Vector3 worldPos, float radius)
        {
            if (radius <= 0.05f) return;
            s_staticWorldExclusions.Add(new ExclusionCircle(worldPos.x, worldPos.z, radius));
            NotifyObstaclesChanged();
        }

        public static void ClearStaticGrassExclusions()
        {
            s_staticWorldExclusions.Clear();
            NotifyObstaclesChanged();
        }

        /// <summary>
        /// Dynamically scales grass streaming distance & density based on SettingsUI's Düşük/Orta/Yüksek quality profile.
        /// </summary>
        public void ApplyQualityProfile(int qualityTier)
        {
            int tier = Mathf.Clamp(qualityTier, 0, 2);
            if (tier == 0) // Düşük
            {
                _streamingRadius = 24.0f;
                _fadeStartRadius = 18.0f;
                _cellStep = 1.48f;
                _farStreamingRadius = 46.0f;
                _farFadeStartRadius = 34.0f;
            }
            else if (tier == 1) // Orta
            {
                _streamingRadius = 32.0f;
                _fadeStartRadius = 25.0f;
                _cellStep = 1.24f;
                _farStreamingRadius = 64.0f;
                _farFadeStartRadius = 48.0f;
            }
            else // Yüksek
            {
                _streamingRadius = 38.0f;
                _fadeStartRadius = 30.0f;
                _cellStep = 1.12f;
                _farStreamingRadius = 78.0f;
                _farFadeStartRadius = 58.0f;
            }

            _obstaclesDirty = true;
        }

        /// <summary>
        /// Triggers an immediate grass clearing refresh on the next frame
        /// (called after placing/removing soil plots, buildings, stone paths, or clearing boulders/trees).
        /// </summary>
        public static void NotifyObstaclesChanged()
        {
            if (Instance != null)
            {
                Instance._obstaclesDirty = true;
            }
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
            InitializeAssets();
            ResolvePlayer();
            if (_playerTransform != null)
            {
                _smoothedPlayerPos = _playerTransform.position;
            }
            _currentActiveRadius = _pushRadius;
            _obstaclesDirty = true;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_baseMaterial != null) Destroy(_baseMaterial);
            if (_accentMaterial != null) Destroy(_accentMaterial);
            if (_ownsProceduralMesh && _grassMesh != null) Destroy(_grassMesh);
        }

        private void Update()
        {
            if (!_isReady)
            {
                InitializeAssets();
                if (!_isReady) return;
            }

            ResolvePlayer();
            UpdatePlayerPhysicsUniforms();
            UpdateAtmosphereAndWind();

            Vector3 center = GetStreamingCenter();
            float dx = center.x - _lastBuildCenter.x;
            float dz = center.z - _lastBuildCenter.z;
            bool movedFar = (dx * dx + dz * dz) >= (_rebuildMoveThreshold * _rebuildMoveThreshold);
            bool periodicRefresh = Time.unscaledTime >= _nextObstacleRefreshTime;

            if (!_hasBuiltOnce || _obstaclesDirty || movedFar || periodicRefresh)
            {
                bool needsExclusionRebuild = !_hasBuiltOnce || _obstaclesDirty || periodicRefresh;
                int prevRectCount = _exclRects.Count;
                int prevCircleCount = _exclCircles.Count;
                if (needsExclusionRebuild)
                {
                    RebuildExclusionZones(center);
                    _nextObstacleRefreshTime = Time.unscaledTime + Mathf.Max(2.0f, _obstacleRefreshInterval);
                }

                bool exclusionsChanged = _exclRects.Count != prevRectCount || _exclCircles.Count != prevCircleCount;
                if (!_hasBuiltOnce || _obstaclesDirty || movedFar || exclusionsChanged)
                {
                    RebuildGrassBatches(center);
                    _lastBuildCenter = center;
                    _hasBuiltOnce = true;
                }
                _obstaclesDirty = false;
            }

            RenderAllBatches(center);
        }

        private void InitializeAssets()
        {
            if (_isReady) return;

            InteractiveGrassAssetConfig cfg = Resources.Load<InteractiveGrassAssetConfig>(ResourcesConfigPath);

            Mesh loadedMesh = cfg != null ? cfg.GrassPatchMesh : null;
            Material sourceMat = cfg != null ? cfg.BaseGrassMaterial : null;
            Shader nyxisShader = cfg != null ? cfg.GrassShader : null;
            Texture2D bladeTex = cfg != null ? cfg.GrassBladeTexture : null;

#if UNITY_EDITOR
            // Seamless zero-click fallback in Unity Editor if config hasn't been synced to Resources yet
            if (loadedMesh == null)
            {
                GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Nyxis_GrassInteractionSystem/Prefab/Grass_Patch.prefab");
                if (prefab != null)
                {
                    MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
                    if (mf != null) loadedMesh = mf.sharedMesh;
                }
            }
            if (sourceMat == null)
            {
                sourceMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/Nyxis_GrassInteractionSystem/Mat/Custom_URP_Genshin_Grass_Unity6.mat");
            }
            if (bladeTex == null)
            {
                bladeTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/Nyxis_GrassInteractionSystem/Texture/Grass01.png");
            }
            if (nyxisShader == null)
            {
                nyxisShader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(
                    "Assets/Nyxis_GrassInteractionSystem/Shader/URP_Grass.shader");
            }
#endif

            if (nyxisShader == null)
            {
                nyxisShader = Shader.Find("Nyxis/URP_Grass");
            }

            if (loadedMesh != null)
            {
                _grassMesh = loadedMesh;
                _ownsProceduralMesh = false;
            }
            else
            {
                _grassMesh = BuildProceduralCurvedGrassClusterMesh();
                _ownsProceduralMesh = true;
            }

            Bounds b = _grassMesh.bounds;
            float sizeY = Mathf.Max(0.08f, b.size.y);
            float sizeXZ = Mathf.Max(0.15f, Mathf.Max(b.size.x, b.size.z));
            _meshBaseScaleY = _targetGrassHeight / sizeY;
            _meshBaseScaleXZ = _targetPatchWidth / sizeXZ;
            _meshMinY = b.min.y;

            if (bladeTex == null && sourceMat != null && sourceMat.HasProperty(ShaderMainTexId))
            {
                bladeTex = sourceMat.GetTexture(ShaderMainTexId) as Texture2D;
            }

            // Grass01.png painted blade tips reach ~68% of quad height -> scale _BladeHeight so blade tips hit full sunlit gradient & sway
            float bladeHeightLocal = Mathf.Max(0.08f, _ownsProceduralMesh ? b.max.y : b.max.y * 0.68f);

            if (nyxisShader != null)
            {
                IsUsingNyxisShader = true;
                _baseMaterial = CreateTunedNyxisMaterial(nyxisShader, bladeTex, bladeHeightLocal, _baseBottomColor, _baseTopColor);
                _accentMaterial = CreateTunedNyxisMaterial(nyxisShader, bladeTex, bladeHeightLocal, _accentBottomColor, _accentTopColor);
            }
            else if (sourceMat != null)
            {
                IsUsingNyxisShader = sourceMat.shader != null && sourceMat.shader.name.Contains("Nyxis");
                _baseMaterial = new Material(sourceMat);
                _accentMaterial = new Material(sourceMat);
                ConfigureTunedMaterialProperties(_baseMaterial, bladeTex, bladeHeightLocal, _baseBottomColor, _baseTopColor);
                ConfigureTunedMaterialProperties(_accentMaterial, bladeTex, bladeHeightLocal, _accentBottomColor, _accentTopColor);
            }
            else
            {
                Shader fallback = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (fallback == null) return;
                IsUsingNyxisShader = false;
                _baseMaterial = new Material(fallback) { enableInstancing = true, color = _baseTopColor };
                _accentMaterial = new Material(fallback) { enableInstancing = true, color = _accentTopColor };
            }

            _baseRenderParams = new RenderParams(_baseMaterial)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off
            };

            _accentRenderParams = new RenderParams(_accentMaterial)
            {
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off
            };

            _isReady = _grassMesh != null && _baseMaterial != null && _accentMaterial != null;
        }

        private Material CreateTunedNyxisMaterial(Shader shader, Texture2D bladeTex, float bladeHeightLocal, Color bottomCol, Color topCol)
        {
            Material mat = new Material(shader);
            mat.name = "FarmASU_InteractiveGrass_Runtime";
            ConfigureTunedMaterialProperties(mat, bladeTex, bladeHeightLocal, bottomCol, topCol);
            return mat;
        }

        private void ConfigureTunedMaterialProperties(Material mat, Texture2D bladeTex, float bladeHeightLocal, Color bottomCol, Color topCol)
        {
            mat.enableInstancing = true;
            if (bladeTex != null && mat.HasProperty(ShaderMainTexId))
            {
                mat.SetTexture(ShaderMainTexId, bladeTex);
            }
            if (mat.HasProperty(ShaderBottomColorId)) mat.SetColor(ShaderBottomColorId, bottomCol);
            if (mat.HasProperty(ShaderTopColorId)) mat.SetColor(ShaderTopColorId, topCol);
            if (mat.HasProperty(ShaderShadowTintId)) mat.SetColor(ShaderShadowTintId, _shadowTint);
            if (mat.HasProperty(ShaderBladeHeightId)) mat.SetFloat(ShaderBladeHeightId, bladeHeightLocal);
            if (mat.HasProperty(ShaderFlattenNormalsId)) mat.SetFloat(ShaderFlattenNormalsId, 0.92f);
            if (mat.HasProperty(ShaderWindSpeedId)) mat.SetFloat(ShaderWindSpeedId, 1.65f);
            if (mat.HasProperty(ShaderWindStrengthId)) mat.SetFloat(ShaderWindStrengthId, 0.30f);
            if (mat.HasProperty(ShaderPushStrengthId)) mat.SetFloat(ShaderPushStrengthId, _pushStrength);
            if (mat.HasProperty(ShaderBendDownStrengthId)) mat.SetFloat(ShaderBendDownStrengthId, _bendDownStrength);
            if (mat.HasProperty(ShaderFalloffSoftnessId)) mat.SetFloat(ShaderFalloffSoftnessId, _falloffSoftness);
            if (mat.HasProperty(ShaderCutoffId)) mat.SetFloat(ShaderCutoffId, _ownsProceduralMesh ? 0.1f : _alphaCutoff);
        }

        /// <summary>
        /// Live-updates meadow grass blade colors for seasonal atmosphere transitions (Spring/Summer/Autumn/Winter)
        /// without rebuilding grass chunks.
        /// </summary>
        public void ApplySeasonPalette(Color baseBottom, Color baseTop, Color accentBottom, Color accentTop, Color shadowTint)
        {
            _baseBottomColor = baseBottom;
            _baseTopColor = baseTop;
            _accentBottomColor = accentBottom;
            _accentTopColor = accentTop;
            _shadowTint = shadowTint;

            if (_baseMaterial != null)
            {
                if (_baseMaterial.HasProperty(ShaderBottomColorId)) _baseMaterial.SetColor(ShaderBottomColorId, baseBottom);
                if (_baseMaterial.HasProperty(ShaderTopColorId)) _baseMaterial.SetColor(ShaderTopColorId, baseTop);
                if (_baseMaterial.HasProperty(ShaderShadowTintId)) _baseMaterial.SetColor(ShaderShadowTintId, shadowTint);
            }
            if (_accentMaterial != null)
            {
                if (_accentMaterial.HasProperty(ShaderBottomColorId)) _accentMaterial.SetColor(ShaderBottomColorId, accentBottom);
                if (_accentMaterial.HasProperty(ShaderTopColorId)) _accentMaterial.SetColor(ShaderTopColorId, accentTop);
                if (_accentMaterial.HasProperty(ShaderShadowTintId)) _accentMaterial.SetColor(ShaderShadowTintId, shadowTint);
            }
        }

        private void ResolvePlayer()
        {
            if (_playerTransform != null) return;
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                _playerTransform = pc.transform;
                _playerCC = pc.GetComponent<CharacterController>();
                _smoothedPlayerPos = _playerTransform.position;
            }
        }

        private Vector3 GetStreamingCenter()
        {
            if (_playerTransform != null) return _playerTransform.position;
            if (Camera.main != null) return Camera.main.transform.position;
            return Vector3.zero;
        }

        /// <summary>
        /// Feeds _GlobalPlayerPos and _GlobalPlayerRadius into Nyxis/URP_Grass shader with smooth boot wake,
        /// mid-air spring-back when jumping, and a soft outward ripple pulse upon landing!
        /// </summary>
        private void UpdatePlayerPhysicsUniforms()
        {
            if (_playerTransform == null)
            {
                Shader.SetGlobalVector(ShaderPlayerPosId, new Vector3(99999f, -999f, 99999f));
                Shader.SetGlobalFloat(ShaderPlayerRadiusId, 0.1f);
                return;
            }

            Vector3 footPos = _playerTransform.position;
            float groundY = SoilPlotPlacer.SampleGroundHeight(footPos).y;
            float altitude = Mathf.Max(0f, footPos.y - groundY);
            bool airborne = (_playerCC != null && !_playerCC.isGrounded && altitude > 0.22f) || altitude > 0.35f;

            if (_wasAirborne && !airborne)
            {
                _landingPulseTimer = _landingPulseDuration;
            }
            _wasAirborne = airborne;

            float targetRadius = _pushRadius;
            if (airborne)
            {
                // Grass springs back upright naturally as player leaps into the air
                float airFactor = 1f - Mathf.Clamp01((altitude - 0.15f) / 1.15f);
                targetRadius = Mathf.Lerp(0.12f, _pushRadius, airFactor);
            }
            else if (_landingPulseTimer > 0f)
            {
                _landingPulseTimer = Mathf.Max(0f, _landingPulseTimer - Time.deltaTime);
                float pulse01 = Mathf.Sin((_landingPulseTimer / Mathf.Max(0.01f, _landingPulseDuration)) * Mathf.PI);
                targetRadius += pulse01 * _landingPulseBonusRadius;
            }

            _smoothedPlayerPos = Vector3.SmoothDamp(
                _smoothedPlayerPos,
                new Vector3(footPos.x, groundY, footPos.z),
                ref _pushPosVelocity,
                Mathf.Max(0.01f, _pushSmoothTime));

            _currentActiveRadius = Mathf.Lerp(_currentActiveRadius, targetRadius, Time.deltaTime * 14f);

            Shader.SetGlobalVector(ShaderPlayerPosId, _smoothedPlayerPos);
            Shader.SetGlobalFloat(ShaderPlayerRadiusId, _currentActiveRadius);

            UpdateLivingCreaturePhysicsUniforms(footPos);
        }

        /// <summary>
        /// Tracks all living farm creatures (Chickens, Cows, Sheep, Village Visitors) and the drivable
        /// Farm Truck so every creature smoothly parts and bends the meadow grass around its feet/tires!
        /// </summary>
        private void UpdateLivingCreaturePhysicsUniforms(Vector3 playerPos)
        {
            if (Time.unscaledTime >= _nextCreatureScanTime)
            {
                _nextCreatureScanTime = Time.unscaledTime + 2.5f;
                RefreshTrackedCreatures();
            }

            int count = 0;
            float maxDistSq = (_streamingRadius + 4f) * (_streamingRadius + 4f);
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
            float lerpFactor = 1f - Mathf.Exp(-14f * dt);

            for (int i = _trackedCreatures.Count - 1; i >= 0; i--)
            {
                TrackedCreatureInteractor entry = _trackedCreatures[i];
                if (entry.Transform == null || !entry.Transform.gameObject.activeInHierarchy)
                {
                    _trackedCreatures.RemoveAt(i);
                    continue;
                }

                Vector3 rawPos = entry.Transform.position;
                if (SqrDistXZ(rawPos, playerPos) > maxDistSq) continue;

                entry.SmoothedPos = Vector3.Lerp(entry.SmoothedPos, rawPos, lerpFactor);
                _trackedCreatures[i] = entry;

                if (count < MaxCreatureInteractors)
                {
                    _interactorShaderBuffer[count] = new Vector4(
                        entry.SmoothedPos.x,
                        entry.SmoothedPos.y,
                        entry.SmoothedPos.z,
                        entry.Radius);
                    count++;
                }
            }

            Shader.SetGlobalInt(ShaderInteractorCountId, count);
            if (count > 0)
            {
                Shader.SetGlobalVectorArray(ShaderInteractorsId, _interactorShaderBuffer);
            }
        }

        private void RefreshTrackedCreatures()
        {
            _seenCreatures.Clear();
            _prevSmoothedCreatures.Clear();

            // Preserve existing smoothed positions for already-tracked transforms (zero GC allocation)
            for (int i = 0; i < _trackedCreatures.Count; i++)
            {
                if (_trackedCreatures[i].Transform != null)
                {
                    _prevSmoothedCreatures[_trackedCreatures[i].Transform] = _trackedCreatures[i].SmoothedPos;
                }
            }
            _trackedCreatures.Clear();

            void Register(Transform t, float radius)
            {
                if (t == null || !t.gameObject.activeInHierarchy || !_seenCreatures.Add(t)) return;
                Vector3 smoothed = _prevSmoothedCreatures.TryGetValue(t, out Vector3 prev) ? prev : t.position;
                _trackedCreatures.Add(new TrackedCreatureInteractor
                {
                    Transform = t,
                    Radius = radius,
                    SmoothedPos = smoothed
                });
            }

            // 1. Chickens (gentle small bend radius)
            ChickenCoopAI[] chickens = FindObjectsByType<ChickenCoopAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] != null) Register(chickens[i].transform, 0.65f);
            }

            // 2. Cows (broad grazing wake)
            CowBarnAI[] cows = FindObjectsByType<CowBarnAI>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cows.Length; i++)
            {
                if (cows[i] != null) Register(cows[i].transform, 1.38f);
            }

            // 3. Sheep & any other wandering farm animals (FarmAnimalWanderer)
            FarmAnimalWanderer[] wanderers = FindObjectsByType<FarmAnimalWanderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < wanderers.Length; i++)
            {
                if (wanderers[i] != null) Register(wanderers[i].transform, 0.96f);
            }

            // 4. Village Visitor NPCs walking onto the farm
            VillageVisitorNPC[] visitors = FindObjectsByType<VillageVisitorNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < visitors.Length; i++)
            {
                if (visitors[i] != null) Register(visitors[i].transform, 1.15f);
            }

            // 5. Drivable Farm Truck
            FarmTruckVehicleController[] trucks = FindObjectsByType<FarmTruckVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < trucks.Length; i++)
            {
                if (trucks[i] != null) Register(trucks[i].transform, 2.35f);
            }
        }

        private void UpdateAtmosphereAndWind()
        {
            if (!IsUsingNyxisShader || _baseMaterial == null || _accentMaterial == null) return;

            // Weather-reactive meadow wind breeze
            WeatherKind weather = WeatherManager.Instance != null ? WeatherManager.Instance.CurrentWeather : WeatherKind.Sunny;
            float windSpeed = weather == WeatherKind.Rainy ? 3.35f : (weather == WeatherKind.Cloudy ? 2.20f : 1.55f);
            float windStrength = weather == WeatherKind.Rainy ? 0.68f : (weather == WeatherKind.Cloudy ? 0.44f : 0.28f);

            // Day/Night sunlight tinting so grass looks golden at sunset & softly moonlit at night (never neon!)
            Color lightTint = Color.white;
            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                float lum = Mathf.Clamp(sun.intensity, 0.18f, 1.25f);
                Color tintedSun = Color.Lerp(Color.white, sun.color, 0.45f);
                lightTint = tintedSun * Mathf.Lerp(0.36f, 1.08f, Mathf.Clamp01((lum - 0.14f) / 0.76f));
            }
            if (weather == WeatherKind.Rainy)
            {
                lightTint *= new Color(0.76f, 0.84f, 0.88f, 1f);
            }
            else if (weather == WeatherKind.Cloudy)
            {
                lightTint *= new Color(0.88f, 0.91f, 0.93f, 1f);
            }

            ApplyLiveUniforms(_baseMaterial, _baseBottomColor * lightTint, _baseTopColor * lightTint, windSpeed, windStrength);
            ApplyLiveUniforms(_accentMaterial, _accentBottomColor * lightTint, _accentTopColor * lightTint, windSpeed * 1.08f, windStrength * 1.15f);
        }

        private void ApplyLiveUniforms(Material mat, Color bottomCol, Color topCol, float windSpeed, float windStrength)
        {
            bottomCol.a = 1f;
            topCol.a = 1f;
            mat.SetColor(ShaderBottomColorId, bottomCol);
            mat.SetColor(ShaderTopColorId, topCol);
            mat.SetFloat(ShaderWindSpeedId, windSpeed);
            mat.SetFloat(ShaderWindStrengthId, windStrength);
            mat.SetFloat(ShaderPushStrengthId, _pushStrength);
            mat.SetFloat(ShaderBendDownStrengthId, _bendDownStrength);
            mat.SetFloat(ShaderFalloffSoftnessId, _falloffSoftness);
        }

        /// <summary>
        /// Collects lightweight XZ exclusion footprints for every soil plot, stone path tile,
        /// placed building, fruit tree mulch ring, starter cottage/shop/order board, boulder, and tree trunk.
        /// Fence posts are intentionally NOT excluded so lush grass hugs fences organically!
        /// </summary>
        private void RebuildExclusionZones(Vector3 center)
        {
            _exclRects.Clear();
            _exclCircles.Clear();

            float effectiveMaxR = Mathf.Max(_streamingRadius, _farStreamingRadius);
            float queryDistSq = (effectiveMaxR + 14f) * (effectiveMaxR + 14f);

            // 1. All Soil Plots (keep dirt plots crisp & completely grass-free using static registry — no FindObjectsByType!)
            foreach (FarmSoilPlot plot in FarmSoilPlot.AllActivePlots)
            {
                if (plot == null) continue;
                Vector3 p = plot.transform.position;
                if (SqrDistXZ(p, center) > queryDistSq) continue;
                _exclRects.Add(new ExclusionRect(p.x, p.z, 0.90f, 0.90f));
            }

            // 2. All Stone Path Tiles (keep pathways clean)
            ModularGridOccupant[] occupants = FindObjectsByType<ModularGridOccupant>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < occupants.Length; i++)
            {
                if (occupants[i] == null || occupants[i].Layer != ModularGridLayer.Path) continue;
                Vector3 p = occupants[i].transform.position;
                if (SqrDistXZ(p, center) > queryDistSq) continue;
                _exclRects.Add(new ExclusionRect(p.x, p.z, 0.88f, 0.88f));
            }

            // 3. Player-Placed Structures (Barn, Silo, Coops, Bakery, Dairy, Sugar Mill, Feed Mill, Fruit Trees)
            RemovableStructure[] structs = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < structs.Length; i++)
            {
                RemovableStructure s = structs[i];
                if (s == null) continue;
                string id = s.StructureId ?? string.Empty;

                // Let grass grow naturally right up against wooden fences, gates, walls & lanterns
                if (id == "fence_post_single" || id == "corner_post" || id == "fence_gate_wood" ||
                    id == "fence_gate" || id == "stone_wall" || id == "lantern_post_iron" ||
                    id == "lantern_post" || id == "stone_path_tile" || id == "stone_path")
                {
                    continue;
                }

                // Never punch grass cutout holes under living creatures (chickens, cows, sheep):
                // they bend the grass dynamically via GPU interaction instead of erasing it!
                if (id == "farm_chicken" || id == "farm_rooster" || id == "farm_cow" || id == "farm_sheep" ||
                    s.GetComponent<FarmAnimalWanderer>() != null ||
                    s.GetComponent<ChickenCoopAI>() != null ||
                    s.GetComponent<CowBarnAI>() != null)
                {
                    continue;
                }

                Vector3 p = s.transform.position;
                if (SqrDistXZ(p, center) > queryDistSq) continue;

                if (FruitTreeCatalog.IsFruitTreeId(id))
                {
                    _exclCircles.Add(new ExclusionCircle(p.x, p.z, 0.78f));
                    continue;
                }

                AddBoundsExclusion(s.gameObject, padding: 0.42f, minHalfExtent: 1.0f);
            }

            // 4. Static Starter Landmarks (Starter Cottage + front stepping stones, Merchant Shop, Order Board)
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null && SqrDistXZ(farmstead.transform.position, center) <= queryDistSq * 2.5f)
            {
                AddChildColliderExclusions(farmstead, padding: 0.45f, center, queryDistSq);
            }

            GameObject merchant = GameObject.Find("Merchant_Shop_3D");
            if (merchant != null && SqrDistXZ(merchant.transform.position, center) <= queryDistSq)
            {
                AddBoundsExclusion(merchant, padding: 0.65f, minHalfExtent: 1.6f);
            }

            GameObject orderBoard = GameObject.Find("OrderBoard_3D");
            if (orderBoard != null && SqrDistXZ(orderBoard.transform.position, center) <= queryDistSq)
            {
                _exclCircles.Add(new ExclusionCircle(orderBoard.transform.position.x, orderBoard.transform.position.z, 1.35f));
            }

            // 5. Wild Trees (tight trunk cutout) & Mossy Boulders (full rock footprint)
            ClearableNatureNode[] natureNodes = FindObjectsByType<ClearableNatureNode>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < natureNodes.Length; i++)
            {
                ClearableNatureNode n = natureNodes[i];
                if (n == null) continue;
                Vector3 p = n.transform.position;
                if (SqrDistXZ(p, center) > queryDistSq) continue;

                if (n.Kind == NatureNodeKind.Tree)
                {
                    CapsuleCollider cap = n.GetComponent<CapsuleCollider>();
                    float trunkR = cap != null ? (cap.radius + 0.25f) : (0.72f * n.transform.localScale.x);
                    _exclCircles.Add(new ExclusionCircle(p.x, p.z, trunkR));
                }
                else
                {
                    float r = Mathf.Max(n.transform.localScale.x, n.transform.localScale.z) * 0.56f;
                    _exclCircles.Add(new ExclusionCircle(p.x, p.z, Mathf.Max(0.55f, r)));
                }
            }

            // 6. Small pad around active Land Expansion signposts
            LandExpansionSignInteractable[] signs = FindObjectsByType<LandExpansionSignInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < signs.Length; i++)
            {
                if (signs[i] == null) continue;
                Vector3 p = signs[i].transform.position;
                if (SqrDistXZ(p, center) > queryDistSq) continue;
                _exclCircles.Add(new ExclusionCircle(p.x, p.z, 0.72f));
            }

            // 7. Static village beautification exclusions (courtyard stone paths, pond basin, fountain, rest benches)
            for (int i = 0; i < s_staticWorldExclusions.Count; i++)
            {
                ExclusionCircle ex = s_staticWorldExclusions[i];
                float dx = ex.CX - center.x;
                float dz = ex.CZ - center.z;
                if ((dx * dx + dz * dz) > queryDistSq * 1.4f) continue;
                _exclCircles.Add(ex);
            }
        }

        private void AddBoundsExclusion(GameObject go, float padding, float minHalfExtent)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(false);
            if (rends == null || rends.Length == 0)
            {
                Vector3 p = go.transform.position;
                _exclRects.Add(new ExclusionRect(p.x, p.z, minHalfExtent, minHalfExtent));
                return;
            }

            Bounds combined = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                if (rends[i] != null) combined.Encapsulate(rends[i].bounds);
            }

            float hx = Mathf.Clamp(combined.extents.x + padding, minHalfExtent, 12f);
            float hz = Mathf.Clamp(combined.extents.z + padding, minHalfExtent, 12f);
            _exclRects.Add(new ExclusionRect(combined.center.x, combined.center.z, hx, hz));
        }

        private void AddChildColliderExclusions(GameObject root, float padding, Vector3 center, float queryDistSq)
        {
            Collider[] cols = root.GetComponentsInChildren<Collider>(false);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || c.isTrigger || c is TerrainCollider) continue;
                Bounds b = c.bounds;
                if (b.size.x > 16f || b.size.z > 16f) continue;
                if (SqrDistXZ(b.center, center) > queryDistSq) continue;
                _exclRects.Add(new ExclusionRect(b.center.x, b.center.z, b.extents.x + padding, b.extents.z + padding));
            }

            // Extra cozy clear doorway apron in front of starter cottage stepping stones
            Transform cottage = root.transform.Find("Starter_Cottage");
            Vector3 apronCenter = cottage != null ? cottage.position : new Vector3(2.5f, 0f, 15.2f);
            _exclCircles.Add(new ExclusionCircle(apronCenter.x, apronCenter.z - 2.2f, 3.4f));
        }

        private bool IsExcludedXZ(float x, float z)
        {
            for (int i = 0; i < _exclRects.Count; i++)
            {
                if (_exclRects[i].Contains(x, z)) return true;
            }
            for (int i = 0; i < _exclCircles.Count; i++)
            {
                if (_exclCircles[i].Contains(x, z)) return true;
            }
            return false;
        }

        private void RebuildGrassBatches(Vector3 center)
        {
            _tempBaseMatrices.Clear();
            _tempAccentMatrices.Clear();

            float step = Mathf.Max(0.45f, _cellStep);
            float maxR = Mathf.Max(8f, _streamingRadius);
            float fadeR = Mathf.Clamp(_fadeStartRadius, 4f, maxR - 1f);
            float maxRSq = maxR * maxR;

            int minGX = Mathf.FloorToInt((center.x - maxR) / step);
            int maxGX = Mathf.CeilToInt((center.x + maxR) / step);
            int minGZ = Mathf.FloorToInt((center.z - maxR) / step);
            int maxGZ = Mathf.CeilToInt((center.z + maxR) / step);

            Terrain terrain = Terrain.activeTerrain;
            float terrainOriginY = terrain != null ? terrain.transform.position.y : 0f;
            bool hasTerrain = terrain != null && terrain.terrainData != null;

            for (int gz = minGZ; gz <= maxGZ; gz++)
            {
                for (int gx = minGX; gx <= maxGX; gx++)
                {
                    // Deterministic world-space jitter so grass stays anchored in world space while walking!
                    uint h = HashGrid(gx, gz);
                    float jx = ((h & 0xFFu) / 255f - 0.5f) * (step * 0.86f);
                    float jz = (((h >> 8) & 0xFFu) / 255f - 0.5f) * (step * 0.86f);

                    float wx = gx * step + jx;
                    float wz = gz * step + jz;

                    float dx = wx - center.x;
                    float dz = wz - center.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq > maxRSq) continue;

                    // Subtle natural meadow breathing variation (keeps valley velvety & lush)
                    float patchNoise = Mathf.PerlinNoise(wx * 0.085f + 17.3f, wz * 0.085f + 41.7f);
                    float skipRoll = ((h >> 16) & 0xFFu) / 255f;
                    if (patchNoise < 0.18f && skipRoll < 0.35f) continue;

                    if (IsExcludedXZ(wx, wz)) continue;

                    // Smooth edge distance shrink so distant grass never pops abruptly
                    float dist = Mathf.Sqrt(distSq);
                    float fadeScale = dist <= fadeR ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (dist - fadeR) / (maxR - fadeR));
                    if (fadeScale <= 0.06f) continue;

                    float wy = hasTerrain ? terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrainOriginY : 0f;

                    float yaw = (((h >> 24) & 0xFFu) / 255f) * 360f;
                    float heightRand = Mathf.Lerp(0.76f, 1.24f, ((h * 2654435761u >> 24) & 0xFFu) / 255f);
                    float widthRand = Mathf.Lerp(0.84f, 1.22f, ((h * 2246822519u >> 24) & 0xFFu) / 255f);

                    bool isAccent = patchNoise > 0.62f && skipRoll > 0.32f;
                    if (isAccent) heightRand *= 1.18f;

                    float sx = _meshBaseScaleXZ * widthRand * fadeScale;
                    float sy = _meshBaseScaleY * heightRand * fadeScale;
                    float sz = sx;

                    Vector3 pos = new Vector3(wx, wy - (_meshMinY * sy) - _rootSinkOffset, wz);
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    Matrix4x4 mtx = Matrix4x4.TRS(pos, rot, new Vector3(sx, sy, sz));

                    if (isAccent) _tempAccentMatrices.Add(mtx);
                    else _tempBaseMatrices.Add(mtx);
                }
            }

            // Ring 2 (LOD Far Valley Carpet): wider instanced tufts extending grass smoothly to 118m
            // so distant trees, pastures, and lower foothills never look bare!
            float farMaxR = Mathf.Max(maxR + 8f, _farStreamingRadius);
            float farFadeR = Mathf.Clamp(_farFadeStartRadius, fadeR + 4f, farMaxR - 2f);
            float farStep = Mathf.Max(1.2f, _farCellStep);
            float farInnerR = Mathf.Max(4f, fadeR - 2f);
            float farInnerRSq = farInnerR * farInnerR;
            float farMaxRSq = farMaxR * farMaxR;

            int fMinGX = Mathf.FloorToInt((center.x - farMaxR) / farStep);
            int fMaxGX = Mathf.CeilToInt((center.x + farMaxR) / farStep);
            int fMinGZ = Mathf.FloorToInt((center.z - farMaxR) / farStep);
            int fMaxGZ = Mathf.CeilToInt((center.z + farMaxR) / farStep);

            Vector3 terrainPos = hasTerrain ? terrain.transform.position : Vector3.zero;
            Vector3 terrainSize = hasTerrain ? terrain.terrainData.size : Vector3.one;

            for (int gz = fMinGZ; gz <= fMaxGZ; gz++)
            {
                for (int gx = fMinGX; gx <= fMaxGX; gx++)
                {
                    uint h = HashGrid(gx + 104729, gz - 7919);
                    float jx = ((h & 0xFFu) / 255f - 0.5f) * (farStep * 0.88f);
                    float jz = (((h >> 8) & 0xFFu) / 255f - 0.5f) * (farStep * 0.88f);

                    float wx = gx * farStep + jx;
                    float wz = gz * farStep + jz;

                    float dx = wx - center.x;
                    float dz = wz - center.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq < farInnerRSq || distSq > farMaxRSq) continue;

                    if (IsExcludedXZ(wx, wz)) continue;

                    float dist = Mathf.Sqrt(distSq);
                    float fadeIn = dist >= maxR ? 1f : Mathf.SmoothStep(0f, 1f, (dist - farInnerR) / Mathf.Max(1f, maxR - farInnerR));
                    float fadeOut = dist <= farFadeR ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (dist - farFadeR) / Mathf.Max(1f, farMaxR - farFadeR));
                    float fadeScale = fadeIn * fadeOut;
                    if (fadeScale <= 0.08f) continue;

                    float wy = 0f;
                    if (hasTerrain)
                    {
                        float normX = (wx - terrainPos.x) / Mathf.Max(1f, terrainSize.x);
                        float normZ = (wz - terrainPos.z) / Mathf.Max(1f, terrainSize.z);
                        if (normX < 0.01f || normX > 0.99f || normZ < 0.01f || normZ > 0.99f) continue;
                        Vector3 normal = terrain.terrainData.GetInterpolatedNormal(normX, normZ);
                        if (normal.y < 0.70f) continue; // Keep steep mountain cliffs bare rock/hillside
                        wy = terrain.SampleHeight(new Vector3(wx, 0f, wz)) + terrainOriginY;
                    }

                    float patchNoise = Mathf.PerlinNoise(wx * 0.065f + 17.3f, wz * 0.065f + 41.7f);
                    float skipRoll = ((h >> 16) & 0xFFu) / 255f;

                    float yaw = (((h >> 24) & 0xFFu) / 255f) * 360f;
                    float heightRand = Mathf.Lerp(0.85f, 1.25f, ((h * 2654435761u >> 24) & 0xFFu) / 255f);
                    float widthRand = Mathf.Lerp(0.90f, 1.25f, ((h * 2246822519u >> 24) & 0xFFu) / 255f);

                    bool isAccent = patchNoise > 0.60f && skipRoll > 0.35f;

                    float sx = _meshBaseScaleXZ * _farWidthScale * widthRand * fadeScale;
                    float sy = _meshBaseScaleY * _farHeightScale * heightRand * fadeScale;
                    float sz = sx;

                    Vector3 pos = new Vector3(wx, wy - (_meshMinY * sy) - _rootSinkOffset, wz);
                    Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                    Matrix4x4 mtx = Matrix4x4.TRS(pos, rot, new Vector3(sx, sy, sz));

                    if (isAccent) _tempAccentMatrices.Add(mtx);
                    else _tempBaseMatrices.Add(mtx);
                }
            }

            PackIntoBatches(_tempBaseMatrices, _baseBatches, _baseBatchCounts);
            PackIntoBatches(_tempAccentMatrices, _accentBatches, _accentBatchCounts);
            ActiveBasePatchCount = _tempBaseMatrices.Count;
            ActiveAccentPatchCount = _tempAccentMatrices.Count;
        }

        private static void PackIntoBatches(List<Matrix4x4> source, List<Matrix4x4[]> batches, List<int> counts)
        {
            counts.Clear();
            int total = source.Count;
            int batchIdx = 0;

            for (int offset = 0; offset < total; offset += MaxBatchSize)
            {
                int count = Mathf.Min(MaxBatchSize, total - offset);
                if (batchIdx >= batches.Count)
                {
                    batches.Add(new Matrix4x4[MaxBatchSize]);
                }

                Matrix4x4[] dst = batches[batchIdx];
                for (int i = 0; i < count; i++)
                {
                    dst[i] = source[offset + i];
                }
                counts.Add(count);
                batchIdx++;
            }
        }

        private void RenderAllBatches(Vector3 center)
        {
            float maxBoundRadius = Mathf.Max(_streamingRadius, _farStreamingRadius);
            Bounds worldBounds = new Bounds(center, new Vector3(maxBoundRadius * 2.2f, 140f, maxBoundRadius * 2.2f));
            _baseRenderParams.worldBounds = worldBounds;
            _accentRenderParams.worldBounds = worldBounds;

            for (int i = 0; i < _baseBatchCounts.Count; i++)
            {
                int count = _baseBatchCounts[i];
                if (count > 0)
                {
                    Graphics.RenderMeshInstanced(_baseRenderParams, _grassMesh, 0, _baseBatches[i], count);
                }
            }

            for (int i = 0; i < _accentBatchCounts.Count; i++)
            {
                int count = _accentBatchCounts[i];
                if (count > 0)
                {
                    Graphics.RenderMeshInstanced(_accentRenderParams, _grassMesh, 0, _accentBatches[i], count);
                }
            }
        }

        private static float SqrDistXZ(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static uint HashGrid(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>
        /// Clean multi-blade curved 3D meadow grass tuft fallback mesh (used only if Grass_Patch.prefab is unavailable).
        /// Every vertex stores Y in [0..0.75] so Nyxis/URP_Grass height bend & color gradient work identically.
        /// </summary>
        private static Mesh BuildProceduralCurvedGrassClusterMesh()
        {
            Mesh mesh = new Mesh { name = "ProceduralCurvedGrassTuft" };
            const int bladeCount = 12;
            const int segs = 3;
            int vertsPerBlade = segs * 2 + 1;

            List<Vector3> verts = new List<Vector3>(bladeCount * vertsPerBlade);
            List<Vector3> norms = new List<Vector3>(bladeCount * vertsPerBlade);
            List<Vector2> uvs = new List<Vector2>(bladeCount * vertsPerBlade);
            List<int> tris = new List<int>(bladeCount * (segs * 6 - 3));

            System.Random rng = new System.Random(1337);
            for (int b = 0; b < bladeCount; b++)
            {
                float angle = (b / (float)bladeCount) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.4f;
                float dist = (float)rng.NextDouble() * 0.36f;
                Vector3 basePos = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

                float facing = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 right = new Vector3(Mathf.Cos(facing), 0f, Mathf.Sin(facing));
                Vector3 fwd = new Vector3(-right.z, 0f, right.x);

                float h = 0.48f + (float)rng.NextDouble() * 0.28f;
                float w = 0.055f + (float)rng.NextDouble() * 0.025f;
                float curve = 0.14f + (float)rng.NextDouble() * 0.16f;

                int startV = verts.Count;
                for (int s = 0; s < segs; s++)
                {
                    float t = s / (float)segs;
                    float halfW = w * (1f - t * 0.72f) * 0.5f;
                    Vector3 center = basePos + Vector3.up * (h * t) + fwd * (curve * t * t);
                    verts.Add(center - right * halfW);
                    verts.Add(center + right * halfW);
                    norms.Add(Vector3.up);
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(0f, t));
                    uvs.Add(new Vector2(1f, t));
                }

                // Tip vertex
                verts.Add(basePos + Vector3.up * h + fwd * curve);
                norms.Add(Vector3.up);
                uvs.Add(new Vector2(0.5f, 1f));

                for (int s = 0; s < segs - 1; s++)
                {
                    int i0 = startV + s * 2;
                    tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                    tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0 + 3);
                }
                int lastRow = startV + (segs - 1) * 2;
                int tip = startV + segs * 2;
                tris.Add(lastRow); tris.Add(tip); tris.Add(lastRow + 1);
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
