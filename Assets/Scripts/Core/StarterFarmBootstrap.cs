using FarmASU.Economy;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Sets up the "Miras Kalan Küçük Çiftlik" (Inherited Starter Farm) on Day 1 whenever
    /// starting a fresh New Game (no save loaded):
    /// - 150g starting Gold, Level 1 (0 XP), Pure Hay Day starter Hotbar
    ///   (Hoe, Watering Can, Scythe, 6x Wheat Seed Bag, 4x Dry Soil)
    /// - 2x3 = 6 ready FarmSoilPlots aligned on the 1.50m WorldSquareGrid right in front of spawn
    /// - Cozy decorative starter fence corner hugging the West & North edges of the starter plots
    /// - Physical 3D Silo & Barn landmarks beside the starter cottage (all saveable & removable!)
    /// - Grounds legacy scene WorldStationInteractable triggers onto flat Y = 0
    /// - Initializes StarterQuestManager + right-top StarterQuestHUD
    /// </summary>
    public static class StarterFarmBootstrap
    {
        public const int StarterGoldAmount = 150;
        public const int StarterWheatSeeds = 6;
        public const int StarterExtraSoil = 4;

        public static void EnsureQuestHUDAndSceneStationsReady()
        {
            if (FindGameplayPlayer() == null) return;

            StarterQuestManager.EnsureInstance();
            StarterQuestHUD.EnsureCreated();
            LevelUpCelebrationUI.EnsureCreated();
            FarmAudioAndVfxFeedback.EnsureInstance();
            WeatherManager.EnsureInstance();
            ValleyBirdFlock.EnsureInstance();
            ValleyBirdsong.EnsureInstance();
            FarmDayMusic.EnsureInstance();
            DayNightAtmosphereController.EnsureInstance();
            LivingWorldNatureSpawner.EnsureInstance();
            InteractiveGrassSystem.EnsureInstance();
            OrderBoardManager.EnsureInstance();
            OrderBoardUI.EnsureCreated();
            FarmJournalAndAchievementsManager.EnsureInstance();
            FarmJournalUI.EnsureCreated();
            VillageVisitorManager.EnsureInstance();
            VillageVisitorOfferUI.EnsureCreated();
            FruitTreeCatalog.EnsureFruitItemsRegistered();
            LivestockCatalog.EnsureLivestockItemsRegistered();
            StrawberryCropCatalog.EnsureRegistered(Resources.Load<CropDatabase>("CropDatabase"), null);
            LivestockShelterUI.EnsureCreated();
            LandExpansionManager.EnsureInstance();
            LandExpansionUI.EnsureCreated();
            ValleyMapUI.EnsureCreated();
            SeasonAtmosphereController.EnsureInstance();
            VillageRelationshipManager.EnsureInstance();
            VillageEventManager.EnsureInstance();
            FestivalMarketAreaController.EnsureInstance();
            FestivalMarketShopUI.EnsureCreated();
            VillageRelationsUI.EnsureCreated();
            FarmBuildingAtmosphereController.EnsureInstance();
            ProductionChimneySmokeController.EnsureInstance();
            FarmFootstepAndWeatherAudio.EnsureInstance();
            PlayerEnergyManager.EnsureInstance();
            ValleyWildlifeController.EnsureInstance();
            ValleyRoadsidePropsController.EnsureInstance();
            VillageBeautificationController.EnsureInstance();
            ToolUpgradeManager.EnsureInstance();
            BlacksmithAnvilStation.EnsureSpawned();
            ToolUpgradeUI.EnsureCreated();
            MarketEconomyManager.EnsureInstance();
            TruckCargoDeliveryController.EnsureInstance();
            TruckDeliveryUI.EnsureCreated();
            GraphicsQualityProfileController.EnsureInstance();
            ValleyCompassHUD.EnsureCreated();
            AmbientVillagerStrollController.EnsureInstance();
            NightWolfRaidController.EnsureInstance();
            StormFenceDamageController.EnsureInstance();
            WolfMorningCinematicAndReportUI.EnsureCreated();
            ShelterProximityHerdController.EnsureInstance();
            MapAndVillageShortcutButtons.EnsureCreated();
            StoryMilestoneCinematicController.EnsureInstance();
            EnsureWorldOrderBoardSpawned();
            GroundLegacyWorldStationTriggers();
        }

        public static void SetupFreshDay1Farm(InventoryController inventory, ItemDatabase itemDatabase)
        {
            if (FindGameplayPlayer() == null) return;

            EnsureQuestHUDAndSceneStationsReady();

            // 1. Starter Gold (150g in real economy; 99999g only if UnlimitedResources explicitly enabled)
            if (ClockAndGoldHUD.Instance != null)
            {
                int targetGold = GameTestMode.UnlimitedResources ? 99999 : StarterGoldAmount;
                ClockAndGoldHUD.Instance.SetGold(targetGold);
            }

            // 2. Starter Farm Level & XP
            FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
            if (prog != null)
            {
                prog.LoadState(1, 0);
            }

            // 2b. Reset persistent Silo & Barn storage (DontDestroyOnLoad) cleanly for a fresh New Game
            FarmStorageManager.EnsureInstance()?.LoadFullState(1, 1, null, null);

            // 3. Starter Day-1 Inventory Hotbar (Hoe, Watering Can, Scythe, 6x Wheat Seed, 4x Extra Soil)
            PopulateDay1Inventory(inventory, itemDatabase);

            // 4. Fill Watering Can so Day-1 player can immediately water their first wheat
            WateringCanState waterCan = Object.FindAnyObjectByType<WateringCanState>(FindObjectsInactive.Include);
            if (waterCan != null)
            {
                waterCan.RefillToMax();
            }

            // 5. Starter 2x3 = 6 Soil Plots aligned cleanly to 1.50m WorldSquareGrid right in front of spawn
            SpawnStarterSoilPlots();

            // 6. Starter Silo, Barn & cozy decorative fence corner (via BuildMenuUI so all are saveable & removable)
            SpawnStarterStructures();

            // 7. Start onboarding quest guide at Step 0, fresh Day-1 Sunny weather & village orders
            StarterQuestManager.EnsureInstance().ResetToStart();
            WeatherManager.EnsureInstance().SetWeather(WeatherKind.Sunny, showToast: false);
            OrderBoardManager.EnsureInstance().ResetForNewGame();
            FarmJournalAndAchievementsManager.EnsureInstance().ResetForNewGame();
            LandExpansionManager.EnsureInstance().ResetForNewGame();
            LivingWorldNatureSpawner.EnsureInstance().ResetClearedNodesForNewGame();
            VillageRelationshipManager.EnsureInstance().ResetForNewGame();
            VillageEventManager.EnsureInstance().ResetForNewGame();
            ToolUpgradeManager.EnsureInstance().ResetForNewGame();
            TruckCargoDeliveryController.EnsureInstance().ResetForNewGame();
            StoryMilestoneCinematicController.ResetForNewGame();

            // 8. Play Hybrid Opening Story Intro (Wax-Sealed Letter -> 3D Valley Flyover -> Gameplay)
            OpeningStoryIntroController.PlayNewGameIntro();
        }

        public static void PopulateDay1Inventory(InventoryController inventory, ItemDatabase itemDatabase)
        {
            if (inventory == null)
            {
                inventory = Object.FindAnyObjectByType<InventoryController>(FindObjectsInactive.Include);
            }
            if (inventory == null) return;

            itemDatabase = FruitTreeCatalog.ResolveItemDatabase(itemDatabase);

            int slotCount = inventory.SlotCount > 0 ? inventory.SlotCount : InventoryState.DefaultCapacity;
            InventoryState fresh = new InventoryState(slotCount);

            SetSlotIfKnown(fresh, 0, FarmSoilPlot.HoeItemId, 1, itemDatabase);
            SetSlotIfKnown(fresh, 1, FarmSoilPlot.WateringCanItemId, 1, itemDatabase);
            SetSlotIfKnown(fresh, 2, FarmSoilPlot.SickleItemId, 1, itemDatabase);
            SetSlotIfKnown(fresh, 3, "wheat_seed_bag", StarterWheatSeeds, itemDatabase);
            SetSlotIfKnown(fresh, 4, SoilPlotPlacer.DrySoilItemId, StarterExtraSoil, itemDatabase);

            inventory.LoadState(fresh);
        }

        private static void SetSlotIfKnown(InventoryState state, int slotIdx, string itemId, int qty, ItemDatabase db)
        {
            if (db != null && db.GetItem(itemId) == null)
            {
                Debug.LogWarning($"[StarterFarmBootstrap] Starter item '{itemId}' not found in ItemDatabase.");
                return;
            }
            state.SetSlot(slotIdx, new InventorySlot(itemId, qty));
        }

        private static void SpawnStarterSoilPlots()
        {
            // Do not duplicate if soil plots already exist in the scene
            FarmSoilPlot[] existing = Object.FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (existing != null && existing.Length > 0) return;

            SoilPlotPlacer placer = SoilPlotPlacer.Instance != null
                ? SoilPlotPlacer.Instance
                : Object.FindAnyObjectByType<SoilPlotPlacer>(FindObjectsInactive.Include);
            if (placer == null || placer.SoilPlotPrefab == null) return;

            // 2x3 = 6 soil squares aligned on exact 1.50m WorldSquareGrid cells:
            // ix in {-2, -1, 0} -> x = -3.0, -1.5, 0.0
            // iz in {2, 3}      -> z = +3.0, +4.5
            float g = WorldSquareGrid.CellSize;
            for (int ix = -2; ix <= 0; ix++)
            {
                for (int iz = 2; iz <= 3; iz++)
                {
                    Vector3 cellPos = new Vector3(ix * g, 0f, iz * g);
                    SoilPlotPlacer.SampleGroundPointAndNormal(cellPos, out Vector3 grounded, out _);
                    placer.SpawnSoilPlotInstance(grounded, Quaternion.identity);
                }
            }
        }

        private static void SpawnStarterStructures()
        {
            BuildMenuUI buildMenu = BuildMenuUI.Instance != null
                ? BuildMenuUI.Instance
                : Object.FindAnyObjectByType<BuildMenuUI>(FindObjectsInactive.Include);
            if (buildMenu == null) return;

            // Fixed starter 3D Merchant Shop landmark (always present from Day 1, not buildable/removable)
            buildMenu.EnsureWorldMerchantShopSpawned();

            // Only spawn starter structures if player hasn't placed any yet
            RemovableStructure[] existingStructs = Object.FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (existingStructs != null && existingStructs.Length > 0) return;

            // 1. Starter Silo & Barn landmarks beside the inherited cottage
            if (!HasWorldStation(WorldStationKind.FarmSilo))
            {
                buildMenu.SpawnSavedStructure("silo", new Vector3(-8.25f, 0f, 8.25f), 145f);
            }

            if (!HasWorldStation(WorldStationKind.FarmBarn))
            {
                buildMenu.SpawnSavedStructure("barn_custom", new Vector3(-13.5f, 0f, 1.5f), 90f);
            }
        }

        /// <summary>
        /// Spawns the physical 3D rustic wooden Order Board ("Sipariş Panosu") near the farm entrance
        /// using the shared OrderBoard prefab (Assets/Prefabs/Buildings/order_board.prefab via OrderBoardAssetConfig),
        /// with a clean primitive fallback if the prefab asset has not been synced yet.
        /// </summary>
        public static GameObject EnsureWorldOrderBoardSpawned()
        {
            if (HasWorldStation(WorldStationKind.OrderBoard))
            {
                return GameObject.Find("OrderBoard_3D");
            }

            Vector3 boardPos = new Vector3(3.4f, 0f, 1.8f);
            SoilPlotPlacer.SampleGroundPointAndNormal(boardPos, out Vector3 grounded, out _);
            Quaternion boardRot = Quaternion.Euler(0f, -150f, 0f); // Faces toward player spawn (0, 0, 0)

            OrderBoardAssetConfig cfg = Resources.Load<OrderBoardAssetConfig>("Environment/OrderBoardAssetConfig");
            if (cfg != null && cfg.OrderBoardPrefab != null)
            {
                GameObject instance = Object.Instantiate(cfg.OrderBoardPrefab, grounded, boardRot);
                instance.name = "OrderBoard_3D";

                // Guarantee flush grounding against terrain
                Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (renderers != null && renderers.Length > 0)
                {
                    float minY = float.MaxValue;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null) minY = Mathf.Min(minY, renderers[i].bounds.min.y);
                    }
                    if (minY < float.MaxValue)
                    {
                        float delta = grounded.y - minY;
                        if (Mathf.Abs(delta) > 0.005f)
                        {
                            instance.transform.position += new Vector3(0f, delta, 0f);
                        }
                    }
                }

                WorldStationInteractable existingStation = instance.GetComponent<WorldStationInteractable>();
                if (existingStation == null)
                {
                    existingStation = instance.AddComponent<WorldStationInteractable>();
                }
                existingStation.Configure(WorldStationKind.OrderBoard);
                return instance;
            }

            GameObject root = new GameObject("OrderBoard_3D");
            root.transform.position = grounded;
            root.transform.rotation = boardRot;

            Material darkWood = CreateSimpleLitMat(new Color32(92, 58, 30, 255));
            Material corkMat = CreateSimpleLitMat(new Color32(158, 114, 68, 255));
            Material roofMat = CreateSimpleLitMat(new Color32(118, 66, 36, 255));
            Material noteCream = CreateSimpleLitMat(new Color32(248, 236, 198, 255));
            Material noteGold = CreateSimpleLitMat(new Color32(246, 214, 134, 255));

            // Two vertical posts
            CreateBoardPart(root.transform, "LeftPost",  new Vector3(-0.78f, 0.95f, 0f), new Vector3(0.14f, 1.90f, 0.14f), darkWood);
            CreateBoardPart(root.transform, "RightPost", new Vector3( 0.78f, 0.95f, 0f), new Vector3(0.14f, 1.90f, 0.14f), darkWood);

            // Outer frame & cork backing
            CreateBoardPart(root.transform, "BoardFrame", new Vector3(0f, 1.32f, 0f), new Vector3(1.66f, 1.06f, 0.10f), darkWood);
            CreateBoardPart(root.transform, "CorkPanel",  new Vector3(0f, 1.32f, 0.045f), new Vector3(1.48f, 0.88f, 0.04f), corkMat);

            // Pitched wooden rain roof
            GameObject roof = CreateBoardPart(root.transform, "Roof", new Vector3(0f, 1.94f, 0.02f), new Vector3(1.94f, 0.10f, 0.56f), roofMat);
            roof.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);

            // 4 pinned paper order notes on the front cork face
            CreateBoardPart(root.transform, "Note_1", new Vector3(-0.44f, 1.48f, 0.075f), new Vector3(0.32f, 0.34f, 0.015f), noteCream);
            CreateBoardPart(root.transform, "Note_2", new Vector3( 0.00f, 1.50f, 0.075f), new Vector3(0.32f, 0.34f, 0.015f), noteGold);
            CreateBoardPart(root.transform, "Note_3", new Vector3( 0.44f, 1.45f, 0.075f), new Vector3(0.32f, 0.34f, 0.015f), noteCream);
            CreateBoardPart(root.transform, "Note_4", new Vector3(-0.22f, 1.08f, 0.075f), new Vector3(0.34f, 0.30f, 0.015f), noteGold);

            // Solid post collider + generous interaction trigger
            BoxCollider solid = root.AddComponent<BoxCollider>();
            solid.center = new Vector3(0f, 1.0f, 0f);
            solid.size = new Vector3(1.70f, 2.0f, 0.35f);

            GameObject triggerGo = new GameObject("OrderBoardInteractTrigger");
            triggerGo.transform.SetParent(root.transform, false);
            BoxCollider trigger = triggerGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.15f, 0.45f);
            trigger.size = new Vector3(2.4f, 2.2f, 1.8f);

            WorldStationInteractable station = root.AddComponent<WorldStationInteractable>();
            station.Configure(WorldStationKind.OrderBoard);
            return root;
        }

        private static GameObject CreateBoardPart(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Material CreateSimpleLitMat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            return mat;
        }

        private static bool HasWorldStation(WorldStationKind kind)
        {
            WorldStationInteractable[] stations = Object.FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null && stations[i].StationKind == kind)
                {
                    return true;
                }
            }
            return false;
        }

        private static void GroundLegacyWorldStationTriggers()
        {
            // Keep ONLY the 5 core [Farmstead] objects (Witchs_house, well, Broom, Board, Stones);
            // hide all other clutter props (table, stool, vessels, frewood, axe, vat, scoop, Pointer).
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null)
            {
                Transform ft = farmstead.transform;
                for (int i = 0; i < ft.childCount; i++)
                {
                    Transform child = ft.GetChild(i);
                    if (child == null) continue;
                    string n = child.name;
                    bool keep =
                        string.Equals(n, "Witchs_house", System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "well", System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "Broom", System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "Board", System.StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(n, "Stones", System.StringComparison.OrdinalIgnoreCase);

                    if (!keep)
                    {
                        child.gameObject.SetActive(false);
                    }
                }
            }

            // Ensure legacy scene triggers (like Cottage_SleepDoor_Trigger left at elevated hillside Y)
            // sit cleanly at ground height so players can always interact with them on flat terrain!
            WorldStationInteractable[] stations = Object.FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                WorldStationInteractable st = stations[i];
                if (st == null) continue;
                if (st.StationKind == WorldStationKind.SleepHouse)
                {
                    st.gameObject.SetActive(false);
                    continue;
                }

                if (st.StationKind == WorldStationKind.CraftingTable)
                {
                    // Legacy crafting bench retired in favor of dedicated Production Machines (Bakery, Dairy, Sugar Mill, Feed Mill).
                    // Disable only the station component so the wooden garden table & pottery remain as cozy yard decor.
                    st.enabled = false;
                    continue;
                }

                if (st.StationKind == WorldStationKind.WaterWell)
                {
                    Vector3 pos = st.transform.position;
                    SoilPlotPlacer.SampleGroundPointAndNormal(pos, out Vector3 grounded, out _);
                    if (Mathf.Abs(pos.y - grounded.y) > 0.75f)
                    {
                        st.transform.position = new Vector3(pos.x, grounded.y, pos.z);
                    }
                }
            }
        }

        private static PlayerController FindGameplayPlayer()
        {
            return Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Exclude);
        }
    }
}
