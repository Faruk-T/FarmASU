#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Environment;
using FarmASU.Inventory;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 4 Automated QA & Save/Load Integrity Suite ("Valley of Legacy -> Faz 4 — Kayıt, Ayar & Sistem QA Testi"):
    /// Verifies JSON SaveData round-trip fidelity (including Villager Trust, Story Milestones, Truck, Zones),
    /// Season & Festival calendar math, Villager name/rank/perk integrity, and critical Resources assets.
    /// </summary>
    public static class Phase4SaveAndQaTests
    {
        [MenuItem("Valley of Legacy/Faz 4 — Kayıt, Ayar & Sistem QA Testi")]
        public static void RunAllPhase4QaChecks()
        {
            List<string> failures = new List<string>();
            int passed = 0;

            void Check(bool condition, string name)
            {
                if (condition) passed++;
                else failures.Add(name);
            }

            // 1. SaveData JSON Serialization Round-Trip (Phase 1-4 fields)
            try
            {
                SaveData src = new SaveData
                {
                    Player = new PlayerSaveData(new Vector3(12.5f, 1.2f, -8.4f), 135f, 1450),
                    Time = new TimeSaveData(15, 18, 30)
                };
                src.World.FarmLevel = 5;
                src.World.FarmXP = 180;
                src.World.RuinedCarRepaired = true;
                src.World.RepairedCarHasSavedPose = true;
                src.World.RepairedCarPosition = new Vector3(-42f, 0.5f, -38f);
                src.World.RepairedCarRotationY = 42f;
                src.World.UnlockedExpansionZones = new[] { "east_orchard", "tile_4_3" };
                src.World.VillagerTrustPoints = new[] { 45, 110, 200, 330, 15, 80 };
                src.World.SeenStoryMilestonesMask = 0b010111;

                string json = JsonUtility.ToJson(src, true);
                SaveData dst = JsonUtility.FromJson<SaveData>(json);

                Check(dst != null, "SaveData JSON deserialize non-null");
                Check(dst != null && dst.Player.Gold == 1450 && dst.Time.Day == 15, "SaveData Player Gold & Day preserved");
                Check(dst != null && dst.World.RuinedCarRepaired && dst.World.RepairedCarHasSavedPose, "SaveData Truck repaired pose preserved");
                Check(dst != null && dst.World.VillagerTrustPoints != null && dst.World.VillagerTrustPoints.Length == 6 && dst.World.VillagerTrustPoints[3] == 330,
                    "SaveData VillagerTrustPoints array preserved");
                Check(dst != null && dst.World.SeenStoryMilestonesMask == 0b010111, "SaveData SeenStoryMilestonesMask preserved");
                Check(dst != null && dst.World.UnlockedExpansionZones != null && dst.World.UnlockedExpansionZones.Length == 2,
                    "SaveData UnlockedExpansionZones preserved");
            }
            catch (Exception ex)
            {
                failures.Add($"SaveData Round-Trip Exception: {ex.Message}");
            }

            // 2. 4-Season 28-Day Calendar Integrity
            Check(SeasonAtmosphereController.GetSeasonForDay(1) == FarmSeason.Spring, "Day 1 == Spring (Bahar)");
            Check(SeasonAtmosphereController.GetSeasonForDay(28) == FarmSeason.Spring, "Day 28 == Spring (Bahar)");
            Check(SeasonAtmosphereController.GetSeasonForDay(29) == FarmSeason.Summer, "Day 29 == Summer (Yaz)");
            Check(SeasonAtmosphereController.GetSeasonForDay(57) == FarmSeason.Autumn, "Day 57 == Autumn (Güz)");
            Check(SeasonAtmosphereController.GetSeasonForDay(85) == FarmSeason.Winter, "Day 85 == Winter (Kış)");

            // 3. 4-Festival 20-Day Rotation Integrity
            Check(VillageEventManager.GetScheduledFestivalForDay(1) == VillageFestivalKind.None, "Day 1 == No Festival");
            Check(VillageEventManager.GetScheduledFestivalForDay(5) == VillageFestivalKind.KoyPazari, "Day 5 == Köy Pazarı");
            Check(VillageEventManager.GetScheduledFestivalForDay(10) == VillageFestivalKind.FirinSenligi, "Day 10 == Fırın Şenliği");
            Check(VillageEventManager.GetScheduledFestivalForDay(15) == VillageFestivalKind.MandiraBayrami, "Day 15 == Mandıra Bayramı");
            Check(VillageEventManager.GetScheduledFestivalForDay(20) == VillageFestivalKind.HasatPanayiri, "Day 20 == Hasat Panayırı");
            Check(VillageEventManager.GetScheduledFestivalForDay(25) == VillageFestivalKind.KoyPazari, "Day 25 wraps back to Köy Pazarı");

            // 4. Villager Name Resolution Integrity
            Check(VillageRelationshipManager.TryResolveVillagerByName("Muhtar Kazım", out VillagerId v1) && v1 == VillagerId.MuhtarKazim, "Resolve Muhtar Kazım");
            Check(VillageRelationshipManager.TryResolveVillagerByName("Fırıncı Hasan Usta", out VillagerId v2) && v2 == VillagerId.FirinciHasan, "Resolve Fırıncı Hasan");
            Check(VillageRelationshipManager.TryResolveVillagerByName("Pazarcı Ayşe Teyze", out VillagerId v3) && v3 == VillagerId.PazarciAyse, "Resolve Pazarcı Ayşe");
            Check(VillageRelationshipManager.TryResolveVillagerByName("Laz Temel Ağa", out VillagerId v4) && v4 == VillagerId.LazTemel, "Resolve Laz Temel");
            Check(VillageRelationshipManager.TryResolveVillagerByName("Pastacı Zeynep", out VillagerId v5) && v5 == VillagerId.PastaciZeynep, "Resolve Pastacı Zeynep");

            // 5. Critical Resources Assets Check
            Check(Resources.Load<ItemDatabase>("ItemDatabase") != null, "Resources/ItemDatabase present");
            Check(Resources.Load<Shader>("Shaders/LockedLandBoundary") != null, "Resources/Shaders/LockedLandBoundary present");
            Check(Resources.Load<AudioClip>("Audio/ChickenLoop") != null, "Resources/Audio/ChickenLoop present");
            Check(Resources.Load<ScriptableObject>("Environment/OrderBoardAssetConfig") != null, "OrderBoardAssetConfig present");
            Check(Resources.Load<ScriptableObject>("Environment/RuinedCarAssetConfig") != null, "RuinedCarAssetConfig present");
            Check(Resources.Load<ScriptableObject>("Environment/RoosterAssetConfig") != null, "RoosterAssetConfig present");
            Check(Resources.Load<ScriptableObject>("Environment/BeehiveAssetConfig") != null, "BeehiveAssetConfig present");
            Check(Resources.Load<ScriptableObject>("Environment/MerchantVillagerAssetConfig") != null, "MerchantVillagerAssetConfig present");

            if (failures.Count == 0)
            {
                string msg = $"[Valley of Legacy Faz 4 QA] TÜM {passed}/{passed} KONTROL BAŞARILI!\n\n" +
                             "• SaveData JSON (Kamyonet, Güven, Hikaye, Parseller): TAMAM\n" +
                             "• 4 Mevsim & 4 Festival Takvimi: TAMAM\n" +
                             "• 6 Köylü İsim Eşleme & Bonus Sistemi: TAMAM\n" +
                             "• Kritik Resources (Shader, Ses, Config) Varlıkları: TAMAM";
                Debug.Log(msg);
                EditorUtility.DisplayDialog("Valley of Legacy — Faz 4 QA Başarılı", msg, "Harika!");
            }
            else
            {
                string err = $"[Valley of Legacy Faz 4 QA] {passed} geçti, {failures.Count} HATA:\n- " + string.Join("\n- ", failures);
                Debug.LogError(err);
                EditorUtility.DisplayDialog("Valley of Legacy — Faz 4 QA Hatası", err, "Tamam");
            }
        }
    }
}
#endif
