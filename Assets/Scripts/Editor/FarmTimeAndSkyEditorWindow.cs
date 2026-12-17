#if UNITY_EDITOR
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Environment;
using FarmASU.UI;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Out-of-game Unity Editor Control Window ("Valley of Legacy -> Zaman ve Gökyüzü Kontrolü")
    /// to scrub 24-hour time, pause/speed up the clock, preview Dawn/Noon/Sunset/Moonlit Night,
    /// and switch Weather (Sunny / Cloudy / Rainy) without cluttering the in-game UI.
    /// </summary>
    public class FarmTimeAndSkyEditorWindow : EditorWindow
    {
        [MenuItem("Valley of Legacy/Zaman ve Gökyüzü Kontrolü")]
        public static void OpenWindow()
        {
            FarmTimeAndSkyEditorWindow win = GetWindow<FarmTimeAndSkyEditorWindow>("Zaman & Gökyüzü");
            win.minSize = new Vector2(320f, 380f);
            win.Show();
        }

        [MenuItem("Valley of Legacy/Giriş Hikayesini Önizle (Play Mode)")]
        public static void PreviewOpeningStoryIntro()
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "Valley of Legacy — Giriş Hikayesi Önizleme",
                    "Giriş hikayesini (Dedenin Mektubu + 3D Vadi Sinematiği) izlemek için önce Play Mode'a gir.",
                    "Tamam");
                return;
            }

            OpeningStoryIntroController.PlayNewGameIntro();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Valley of Legacy — Oyun Dışı Zaman & Gökyüzü Kontrolü", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Canlı saat, güneş/ay döngüsü ve hava durumunu kontrol etmek için önce Unity'de Play Mode'a gir.\n" +
                    "Bu pencere yalnızca Unity Editor içindedir, oyun arayüzüne eklenmez.",
                    MessageType.Info);
                return;
            }

            TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            if (tm == null)
            {
                EditorGUILayout.HelpBox("Sahnede TimeManager bulunamadı.", MessageType.Warning);
                return;
            }

            // 1. Live Clock Readout
            float currentMinutes = tm.Hour * 60f + tm.Minute;
            string phaseLabel = GetPhaseLabel(tm.Hour + tm.Minute / 60f);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"Gün {tm.Day}   •   {tm.Hour:00}:{tm.Minute:00}   ({phaseLabel})", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Saat Durumu: {(tm.IsPaused ? "DURAKLATILDI" : $"Akıyor ({tm.SpeedMultiplier:0.#}x)")}", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);

            // 2. Smooth 24-Hour Time Slider
            EditorGUILayout.LabelField("Saati Elle Ayarla (00:00 — 23:59)", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            float newMinutes = EditorGUILayout.Slider(currentMinutes, 0f, 1439f);
            if (EditorGUI.EndChangeCheck())
            {
                int totalMin = Mathf.RoundToInt(newMinutes);
                int h = Mathf.Clamp(totalMin / 60, 0, 23);
                int m = Mathf.Clamp(totalMin % 60, 0, 59);
                tm.SetTimeAndNotify(tm.Day, h, m);
            }

            EditorGUILayout.Space(6);

            // 3. Quick Time-of-Day Presets
            EditorGUILayout.LabelField("Hızlı Zaman Seçimi", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Şafak (06:00)")) tm.SetTimeAndNotify(tm.Day, 6, 0);
            if (GUILayout.Button("Sabah (09:00)")) tm.SetTimeAndNotify(tm.Day, 9, 0);
            if (GUILayout.Button("Öğle (12:30)")) tm.SetTimeAndNotify(tm.Day, 12, 30);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Gün Batımı (18:15)")) tm.SetTimeAndNotify(tm.Day, 18, 15);
            if (GUILayout.Button("Gece / Ay (22:30)")) tm.SetTimeAndNotify(tm.Day, 22, 30);
            if (GUILayout.Button("Gece Yarısı (00:30)")) tm.SetTimeAndNotify(tm.Day, 0, 30);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);

            // 4. Pause & Speed Multiplier Controls
            EditorGUILayout.LabelField("Akış Hızı & Gün Kontrolü", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(tm.IsPaused ? "Devam Et" : "Duraklat"))
            {
                tm.SetPaused(!tm.IsPaused);
            }
            if (GUILayout.Button("1x")) { tm.SetPaused(false); tm.SetSpeedMultiplier(1f); }
            if (GUILayout.Button("5x")) { tm.SetPaused(false); tm.SetSpeedMultiplier(5f); }
            if (GUILayout.Button("20x")) { tm.SetPaused(false); tm.SetSpeedMultiplier(20f); }
            if (GUILayout.Button("60x")) { tm.SetPaused(false); tm.SetSpeedMultiplier(60f); }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+1 Saat İleri"))
            {
                int nextH = tm.Hour + 1;
                int nextD = tm.Day;
                if (nextH >= 24) { nextH = 0; nextD++; }
                tm.SetTimeAndNotify(nextD, nextH, tm.Minute);
            }
            if (GUILayout.Button("Sonraki Gün (06:00)"))
            {
                tm.AdvanceToNextDay(6, 0);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            // 5. Weather Control (Güneşli / Bulutlu / Yağmurlu)
            EditorGUILayout.LabelField("Hava Durumu & Bulut Yoğunluğu", EditorStyles.boldLabel);
            WeatherManager wm = WeatherManager.Instance != null ? WeatherManager.Instance : FindAnyObjectByType<WeatherManager>();
            if (wm != null)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Güneşli")) wm.SetWeather(WeatherKind.Sunny, showToast: false);
                if (GUILayout.Button("Bulutlu")) wm.SetWeather(WeatherKind.Cloudy, showToast: false);
                if (GUILayout.Button("Yağmurlu")) wm.SetWeather(WeatherKind.Rainy, showToast: false);
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.LabelField("WeatherManager aktif değil.", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Mevsim Atmosferi (Bahar / Yaz / Güz / Kış)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Bahar")) SeasonAtmosphereController.EnsureInstance().SetSeasonPreview(FarmSeason.Spring);
            if (GUILayout.Button("Yaz")) SeasonAtmosphereController.EnsureInstance().SetSeasonPreview(FarmSeason.Summer);
            if (GUILayout.Button("Güz")) SeasonAtmosphereController.EnsureInstance().SetSeasonPreview(FarmSeason.Autumn);
            if (GUILayout.Button("Kış")) SeasonAtmosphereController.EnsureInstance().SetSeasonPreview(FarmSeason.Winter);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Köy Festivalleri & İlişkiler (Faz 2)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Köy Pazarı")) VillageEventManager.EnsureInstance().SetEventPreview(VillageFestivalKind.KoyPazari);
            if (GUILayout.Button("Fırın Şenliği")) VillageEventManager.EnsureInstance().SetEventPreview(VillageFestivalKind.FirinSenligi);
            if (GUILayout.Button("Mandıra")) VillageEventManager.EnsureInstance().SetEventPreview(VillageFestivalKind.MandiraBayrami);
            if (GUILayout.Button("Panayır")) VillageEventManager.EnsureInstance().SetEventPreview(VillageFestivalKind.HasatPanayiri);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Etkinliği Kapat")) VillageEventManager.EnsureInstance().SetEventPreview(VillageFestivalKind.None);
            if (GUILayout.Button("Tüm Köylülere +50 Güven"))
            {
                VillageRelationshipManager rel = VillageRelationshipManager.EnsureInstance();
                for (int i = 0; i < VillageRelationshipManager.Profiles.Length; i++)
                {
                    rel.AddTrust((VillagerId)i, 50);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Hikaye & Sinematik Önizleme", EditorStyles.boldLabel);
            if (GUILayout.Button("Giriş Hikayesini Oynat (Dedenin Mektubu + 3D Uçuş)"))
            {
                OpeningStoryIntroController.PlayNewGameIntro();
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Kamyonet Tamir Sinematiği"))
            {
                FarmTruckVehicleController truck = FarmTruckVehicleController.ActiveTruck != null
                    ? FarmTruckVehicleController.ActiveTruck
                    : FindAnyObjectByType<FarmTruckVehicleController>(FindObjectsInactive.Include);
                if (truck != null) StoryMilestoneCinematicController.PlayTruckRestoredCinematic(truck.transform, forcePreview: true);
            }
            if (GUILayout.Button("Bölüm 6 Büyük Final"))
            {
                StoryMilestoneCinematicController.PlayGrandFinaleCinematic(forcePreview: true);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Gece Kurt Baskını & Sabah Raporu (Test)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Kurt Baskını Başlat (22:00)"))
            {
                if (tm != null) tm.SetTimeAndNotify(tm.Day, 22, 0);
                NightWolfRaidController.EnsureInstance().TriggerTestNightRaid();
            }
            if (GUILayout.Button("Sabah Raporu + Animasyon Önizle"))
            {
                NightWolfRaidController.EnsureInstance().TriggerTestMorningReportPreview();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Makine Arızası & Fırtına Çit Hasarı (Test)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Makine Arızası Test Et"))
            {
                FarmASU.Production.ProductionMachine m = FindAnyObjectByType<FarmASU.Production.ProductionMachine>(FindObjectsInactive.Exclude);
                if (m != null) m.ForceBreakForTest();
            }
            if (GUILayout.Button("Fırtına Çit Hasarı Test Et"))
            {
                StormFenceDamageController.EnsureInstance().TriggerStormFenceSquall(1, 2);
            }
            EditorGUILayout.EndHorizontal();
        }

        private static string GetPhaseLabel(float hour)
        {
            if (hour >= 5.0f && hour < 8.5f) return "Şafak / Gün Doğumu";
            if (hour >= 8.5f && hour < 16.5f) return "Gündüz";
            if (hour >= 16.5f && hour < 19.75f) return "Altın Saat / Gün Batımı";
            return "Yıldızlı Ay Işığı Gecesi";
        }
    }
}
#endif
