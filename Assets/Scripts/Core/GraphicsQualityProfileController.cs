using FarmASU.Environment;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Phase 5 Graphics Quality Profile Controller ("Grafik Kalite Profilleri"):
    /// Translates SettingsUI's Düşük (0) / Orta (1) / Yüksek (2) selection into real runtime
    /// shadow distance, LOD bias, frame cap, and InteractiveGrassSystem density/streaming budgets.
    /// </summary>
    public class GraphicsQualityProfileController : MonoBehaviour
    {
        public static GraphicsQualityProfileController Instance { get; private set; }

        public static GraphicsQualityProfileController EnsureInstance()
        {
            if (Instance != null) return Instance;
            GraphicsQualityProfileController existing = FindAnyObjectByType<GraphicsQualityProfileController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[GraphicsQualityProfileController]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GraphicsQualityProfileController>();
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

        private void OnEnable()
        {
            SettingsUI.OnSettingsApplied -= ApplyCurrentProfile;
            SettingsUI.OnSettingsApplied += ApplyCurrentProfile;
            ApplyCurrentProfile();
        }

        private void OnDisable()
        {
            SettingsUI.OnSettingsApplied -= ApplyCurrentProfile;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void ApplyCurrentProfile()
        {
            int tier = Mathf.Clamp(SettingsUI.QualityProfileIndex, 0, 2);

            switch (tier)
            {
                case 0: // Düşük (Low — ultra-smooth laptop/integrated GPU profile)
                    QualitySettings.shadowDistance = 30f;
                    QualitySettings.lodBias = 0.75f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
                    Application.targetFrameRate = 60;
                    break;
                case 1: // Orta (Medium — balanced cozy profile)
                    QualitySettings.shadowDistance = 56f;
                    QualitySettings.lodBias = 1.00f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                    Application.targetFrameRate = -1;
                    break;
                default: // Yüksek (High — crisp full valley detail)
                    QualitySettings.shadowDistance = 90f;
                    QualitySettings.lodBias = 1.25f;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    Application.targetFrameRate = -1;
                    break;
            }

            if (InteractiveGrassSystem.Instance != null)
            {
                InteractiveGrassSystem.Instance.ApplyQualityProfile(tier);
            }
        }
    }
}
