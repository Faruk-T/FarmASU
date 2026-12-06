using FarmASU.Farming;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Phase 7 Cozy Living Valley Perimeter Nature & Ambient Life:
    /// - Frames the outer valley (radius 25m..54m) with stylized low-poly pines, oak trees, mossy boulders,
    ///   and wildflower clusters while keeping the entire central 50m x 50m farmyard 100% open for building!
    /// - Adds gentle floating daytime meadow pollen motes and nighttime golden fireflies around the player.
    /// </summary>
    public class LivingWorldNatureSpawner : MonoBehaviour
    {
        public static LivingWorldNatureSpawner Instance { get; private set; }

        private ParticleSystem _dayMotes;
        private ParticleSystem _nightFireflies;
        private bool _spawnedPerimeter;

        public static LivingWorldNatureSpawner EnsureInstance()
        {
            if (Instance != null) return Instance;

            LivingWorldNatureSpawner existing = FindAnyObjectByType<LivingWorldNatureSpawner>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[LivingWorldNature]");
            Instance = go.AddComponent<LivingWorldNatureSpawner>();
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
            EnsureSurroundingValleyMountains();

            if (!_spawnedPerimeter)
            {
                _spawnedPerimeter = true;
                SpawnPerimeterNatureRing();
                CreateAmbientLifeParticles();
            }
        }

        /// <summary>
        /// Sculptures 360-degree scenic valley mountains around the outer terrain rim (dist > 65m)
        /// while keeping the entire central 130m x 130m farmyard 100% flat (Y = 0) for effortless building.
        /// Runs automatically if the terrain outer rim is currently flat.
        /// </summary>
        public static bool EnsureSurroundingValleyMountains(Terrain targetTerrain = null, TerrainData targetData = null, bool forceRebuild = false)
        {
            Terrain terrain = targetTerrain != null ? targetTerrain : Terrain.activeTerrain;
            if (terrain == null)
            {
                Terrain[] terrains = Terrain.activeTerrains;
                if (terrains != null && terrains.Length > 0) terrain = terrains[0];
            }

            TerrainData td = targetData != null ? targetData : (terrain != null ? terrain.terrainData : null);
            if (td == null) return false;

            int res = td.heightmapResolution;
            if (res < 33) return false;

            // Skip if mountains are already sculpted on the outer corners (unless forced)
            if (!forceRebuild)
            {
                int probe = Mathf.Clamp(res / 10, 2, res - 3);
                float sampleCorner = Mathf.Max(
                    td.GetHeight(probe, probe),
                    td.GetHeight(res - 1 - probe, res - 1 - probe));
                if (sampleCorner > 6f) return false;
            }

            // Ensure vertical range supports dramatic alpine mountains
            Vector3 size = td.size;
            if (size.y < 60f)
            {
                size.y = 75f;
                td.size = size;
            }

            Vector3 terrainPos = terrain != null ? terrain.transform.position : new Vector3(-size.x * 0.5f, 0f, -size.z * 0.5f + 15f);
            float[,] heights = new float[res, res];

            const float flatRadius = 65f;
            const float foothillsEnd = 165f;
            const float mountainPeakRadius = 420f;

            for (int z = 0; z < res; z++)
            {
                float nz = (float)z / (res - 1);
                float worldZ = terrainPos.z + nz * size.z;

                for (int x = 0; x < res; x++)
                {
                    float nx = (float)x / (res - 1);
                    float worldX = terrainPos.x + nx * size.x;

                    float dist = Mathf.Sqrt(worldX * worldX + worldZ * worldZ);
                    if (dist <= flatRadius)
                    {
                        heights[z, x] = 0f;
                        continue;
                    }

                    // Smooth S-curve transition from flat farmyard -> rolling foothills -> tall valley mountains
                    float footT = Mathf.Clamp01((dist - flatRadius) / (foothillsEnd - flatRadius));
                    float footSmooth = footT * footT * (3f - 2f * footT);

                    float mtnT = Mathf.Clamp01((dist - foothillsEnd * 0.72f) / (mountainPeakRadius - foothillsEnd * 0.72f));
                    float mtnSmooth = mtnT * mtnT * (3f - 2f * mtnT);

                    // Layered ridged Perlin noise for crisp alpine mountain silhouettes
                    float n1 = Mathf.PerlinNoise(nx * 5.2f + 11.3f, nz * 5.2f + 7.1f);
                    float n2 = Mathf.PerlinNoise(nx * 11.8f + 3.7f, nz * 11.8f + 19.4f);
                    float n3 = Mathf.PerlinNoise(nx * 23.5f + 5.1f, nz * 23.5f + 2.9f);

                    float ridge1 = 1f - Mathf.Abs(2f * n1 - 1f);
                    float ridge2 = 1f - Mathf.Abs(2f * n2 - 1f);
                    float ridgeBlend = ridge1 * 0.65f + ridge2 * 0.25f + n3 * 0.10f;

                    float foothillsHeight = footSmooth * (0.06f + 0.14f * n1);
                    float mountainHeight = mtnSmooth * (0.28f + 0.68f * (ridgeBlend * ridgeBlend));

                    heights[z, x] = Mathf.Clamp01(foothillsHeight + mountainHeight);
                }
            }

            td.SetHeights(0, 0, heights);
            if (terrain != null)
            {
                Vector3 tp = terrain.transform.position;
                terrain.transform.position = new Vector3(tp.x, 0f, tp.z);
                terrain.Flush();
            }
            return true;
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
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 camPos = cam.transform.position;
            bool isNight = DayNightAtmosphereController.Instance != null && DayNightAtmosphereController.Instance.IsNightOrDusk;
            bool isRaining = WeatherManager.Instance != null && WeatherManager.Instance.IsRaining;

            if (_dayMotes != null)
            {
                _dayMotes.transform.position = new Vector3(camPos.x, 1.4f, camPos.z);
                bool showDay = !isNight && !isRaining;
                if (showDay && !_dayMotes.isPlaying) _dayMotes.Play();
                else if (!showDay && _dayMotes.isPlaying) _dayMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_nightFireflies != null)
            {
                _nightFireflies.transform.position = new Vector3(camPos.x, 1.2f, camPos.z);
                bool showNight = isNight && !isRaining;
                if (showNight && !_nightFireflies.isPlaying) _nightFireflies.Play();
                else if (!showNight && _nightFireflies.isPlaying) _nightFireflies.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void SpawnPerimeterNatureRing()
        {
            System.Random rng = new System.Random(202607);

            Material trunkMat = MakeMat(new Color32(104, 68, 40, 255));
            Material pineDark = MakeMat(new Color32(46, 98, 52, 255));
            Material pineMid = MakeMat(new Color32(62, 122, 62, 255));
            Material oakGreen = MakeMat(new Color32(84, 144, 64, 255));
            Material oakWarm = MakeMat(new Color32(106, 152, 62, 255));
            Material rockMat = MakeMat(new Color32(126, 128, 122, 255));
            Material flowerGold = MakeMat(new Color32(248, 210, 62, 255));
            Material flowerCream = MakeMat(new Color32(250, 244, 224, 255));
            Material flowerLav = MakeMat(new Color32(186, 146, 232, 255));

            // 1. Stylized Perimeter Forest Ring (radius 27m .. 54m -> keeps central 54m farmyard completely open!)
            const int treeCount = 48;
            for (int i = 0; i < treeCount; i++)
            {
                float angle = ((float)i / treeCount) * Mathf.PI * 2f + NextRange(rng, -0.07f, 0.07f);
                float radius = NextRange(rng, 27.5f, 54.0f);
                Vector3 rawPos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                SoilPlotPlacer.SampleGroundPointAndNormal(rawPos, out Vector3 groundPos, out _);

                float scale = NextRange(rng, 0.85f, 1.42f);
                bool isPine = (i % 2 == 0);
                Material foliage = isPine ? ((i % 4 == 0) ? pineDark : pineMid) : ((i % 3 == 0) ? oakWarm : oakGreen);
                SpawnStylizedTree(groundPos, scale, isPine, trunkMat, foliage);
            }

            // 2. Mossy Perimeter Boulders (radius 24m .. 48m)
            for (int i = 0; i < 24; i++)
            {
                float angle = NextRange(rng, 0f, Mathf.PI * 2f);
                float radius = NextRange(rng, 24.5f, 48.0f);
                Vector3 rawPos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                SoilPlotPlacer.SampleGroundPointAndNormal(rawPos, out Vector3 groundPos, out _);

                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = $"ValleyBoulder_{i}";
                rock.transform.SetParent(transform, false);
                float sx = NextRange(rng, 0.9f, 2.2f);
                float sy = NextRange(rng, 0.55f, 1.2f);
                float sz = NextRange(rng, 0.9f, 2.0f);
                rock.transform.position = groundPos + Vector3.up * (sy * 0.32f);
                rock.transform.rotation = Quaternion.Euler(NextRange(rng, -8f, 8f), NextRange(rng, 0f, 360f), NextRange(rng, -8f, 8f));
                rock.transform.localScale = new Vector3(sx, sy, sz);
                Renderer rr = rock.GetComponent<Renderer>();
                if (rr != null) rr.sharedMaterial = rockMat;
            }

            // 3. Collider-Free Meadow Wildflower Clusters (radius 18m .. 36m)
            for (int i = 0; i < 56; i++)
            {
                float angle = NextRange(rng, 0f, Mathf.PI * 2f);
                float radius = NextRange(rng, 18.5f, 36.0f);
                Vector3 rawPos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                SoilPlotPlacer.SampleGroundPointAndNormal(rawPos, out Vector3 groundPos, out _);

                Material blossom = (i % 3 == 0) ? flowerGold : (i % 3 == 1 ? flowerCream : flowerLav);
                SpawnFlowerCluster(groundPos, blossom, oakGreen, rng);
            }
        }

        private void SpawnStylizedTree(Vector3 pos, float scale, bool isPine, Material trunkMat, Material leafMat)
        {
            GameObject root = new GameObject(isPine ? "ValleyPineTree" : "ValleyOakTree");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;

            // Trunk (keeps collider so player doesn't walk straight through tree trunks)
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            trunk.transform.localScale = new Vector3(0.46f, 1.35f, 0.46f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            if (isPine)
            {
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier1", new Vector3(0f, 2.75f, 0f), new Vector3(2.55f, 1.55f, 2.55f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier2", new Vector3(0f, 3.85f, 0f), new Vector3(1.90f, 1.40f, 1.90f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier3", new Vector3(0f, 4.75f, 0f), new Vector3(1.15f, 1.15f, 1.15f), leafMat);
            }
            else
            {
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "CrownMain", new Vector3(0f, 3.35f, 0f), new Vector3(2.85f, 2.25f, 2.85f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "CrownSideA", new Vector3(0.95f, 2.95f, 0.45f), new Vector3(1.75f, 1.55f, 1.75f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "CrownSideB", new Vector3(-0.85f, 3.10f, -0.55f), new Vector3(1.65f, 1.50f, 1.65f), leafMat);
            }
        }

        private void SpawnFlowerCluster(Vector3 pos, Material petalMat, Material stemMat, System.Random rng)
        {
            GameObject cluster = new GameObject("WildflowerCluster");
            cluster.transform.SetParent(transform, false);
            cluster.transform.position = pos;

            for (int f = 0; f < 3; f++)
            {
                Vector3 off = new Vector3(NextRange(rng, -0.45f, 0.45f), 0f, NextRange(rng, -0.45f, 0.45f));
                CreateNoColPrimitive(cluster.transform, PrimitiveType.Cube, $"Stem_{f}", off + new Vector3(0f, 0.11f, 0f), new Vector3(0.04f, 0.22f, 0.04f), stemMat);
                CreateNoColPrimitive(cluster.transform, PrimitiveType.Sphere, $"Petal_{f}", off + new Vector3(0f, 0.24f, 0f), new Vector3(0.16f, 0.10f, 0.16f), petalMat);
            }
        }

        private void CreateAmbientLifeParticles()
        {
            if (!Application.isPlaying) return;

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                       ?? Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Sprites/Default");
            Material mat = new Material(s);

            // Sunny drifting meadow pollen/butterflies
            _dayMotes = CreateAmbientSystem("MeadowDayMotes", new Color(1.0f, 0.96f, 0.72f, 0.65f), 0.06f, 12f, mat);
            // Warm glowing nighttime fireflies
            _nightFireflies = CreateAmbientSystem("NightFireflies", new Color(1.0f, 0.88f, 0.34f, 0.92f), 0.10f, 18f, mat);
        }

        private ParticleSystem CreateAmbientSystem(string goName, Color color, float size, float rate, Material mat)
        {
            GameObject go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.28f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.35f);
            main.startColor = color;
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 2.2f, 22f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;

            ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null) rend.sharedMaterial = mat;

            return ps;
        }

        private static void CreateNoColPrimitive(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static Material MakeMat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            return mat;
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
