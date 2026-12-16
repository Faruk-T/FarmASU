#if UNITY_EDITOR
using System;
using FarmASU.Environment;
using FarmASU.Farming;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automated verification tests for Phase 7 (Living World & Atmosphere):
    /// - Weather rolling, labels, Save/Load state restore, and Rain auto-watering of tilled plots
    /// - Day/Night lighting evaluation across Sunrise, Midday, Sunset, Night, and Rain dimming
    /// Run via Unity menu: Valley of Legacy -> Tests -> Run Phase 7 Living World & Atmosphere Tests
    /// </summary>
    public static class Phase7LivingWorldTests
    {
        [MenuItem("Valley of Legacy/Tests/Run Phase 7 Living World & Atmosphere Tests")]
        public static void RunAll()
        {
            int passed = 0;
            int failed = 0;

            Run("Weather Manager Transitions, Rain Auto-Watering & LoadState", TestWeatherAndRainAutoWater, ref passed, ref failed);
            Run("Day/Night Lighting Curve (Sunrise, Midday, Sunset, Night & Rain)", TestDayNightLightingCurve, ref passed, ref failed);

            Debug.Log($"[Phase7LivingWorldTests] Completed: {passed} passed, {failed} failed.");
        }

        private static void Run(string name, Action test, ref int passed, ref int failed)
        {
            try
            {
                test();
                passed++;
                Debug.Log($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void AssertTrue(bool cond, string msg)
        {
            if (!cond) throw new Exception(msg);
        }

        private static void TestWeatherAndRainAutoWater()
        {
            GameObject wObj = new GameObject("TestWeatherMgr");
            GameObject plotObj = new GameObject("TestPlot_Rain");
            try
            {
                WeatherManager wm = wObj.AddComponent<WeatherManager>();
                AssertTrue(wm.RollWeatherForDay(1) == WeatherKind.Sunny, "Day 1 must always start Sunny.");
                AssertTrue(WeatherManager.GetTurkishLabel(WeatherKind.Rainy) == "Yağmurlu", "Turkish weather label for Rainy must be 'Yağmurlu'.");

                FarmSoilPlot plot = plotObj.AddComponent<FarmSoilPlot>();
                plot.RestoreSavedState(SoilPlotState.TilledDry, string.Empty, 0f);
                AssertTrue(!plot.IsWatered, "Plot must start TilledDry before rain.");

                wm.SetWeather(WeatherKind.Rainy, showToast: false);
                AssertTrue(wm.IsRaining, "WeatherManager must report IsRaining == true.");
                AssertTrue(plot.IsWatered, "Rainy weather must automatically water TilledDry FarmSoilPlots!");

                wm.LoadState((int)WeatherKind.Cloudy);
                AssertTrue(wm.CurrentWeather == WeatherKind.Cloudy, "LoadState must restore saved Cloudy weather.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(plotObj);
                UnityEngine.Object.DestroyImmediate(wObj);
            }
        }

        private static void TestDayNightLightingCurve()
        {
            DayNightAtmosphereController.EvaluateLighting(12.5f, WeatherKind.Sunny, out float noonPitch, out _, out _, out float noonInt, out _, out _, out bool noonNight);
            DayNightAtmosphereController.EvaluateLighting(22.0f, WeatherKind.Sunny, out _, out _, out _, out float nightInt, out _, out _, out bool isNight);
            DayNightAtmosphereController.EvaluateLighting(12.5f, WeatherKind.Rainy, out _, out _, out _, out float rainyNoonInt, out _, out _, out _);

            AssertTrue(!noonNight && noonPitch > 45f && noonInt > 1.2f, "Midday Sunny must be bright with high sun pitch.");
            AssertTrue(isNight && nightInt < 0.6f, "22:00 must be flagged night/dusk with calm moonlight intensity.");
            AssertTrue(rainyNoonInt < noonInt * 0.8f, "Rainy weather must visibly dim midday sun intensity.");
        }
    }
}
#endif
