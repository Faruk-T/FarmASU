using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Attached to placed Irrigation Sprinklers ("sprinkler_basic"):
    /// Automatically waters all tilled or planted FarmSoilPlots within a 3.6m radius (3x3 farm plots around it)
    /// every 12 seconds, with cozy water spray feedback!
    /// </summary>
    public class FarmSprinklerBehavior : MonoBehaviour, IInteractable
    {
        [SerializeField] private float _waterRadius = 3.6f;
        [SerializeField] private float _waterIntervalSeconds = 12f;

        private float _timer = 2f;

        public string InteractionPrompt => "Sulama Fıskiyesi — Yakındaki Tarlaları Şimdi Sula";

        private void Update()
        {
            if (!Application.isPlaying) return;
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = Mathf.Max(3f, _waterIntervalSeconds);
                WaterNearbyPlots(showToast: false);
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            int count = WaterNearbyPlots(showToast: true);
            if (count == 0)
            {
                UI.ToastNotificationUI.Show("Fıskiyenin menzilinde (3.6m) sulanacak tarla yok.", UI.ToastType.Info);
            }
        }

        public int WaterNearbyPlots(bool showToast)
        {
            FarmSoilPlot[] plots = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            float rSq = _waterRadius * _waterRadius;
            Vector3 pos = transform.position;
            int watered = 0;

            for (int i = 0; i < plots.Length; i++)
            {
                FarmSoilPlot p = plots[i];
                if (p == null) continue;
                float dx = p.transform.position.x - pos.x;
                float dz = p.transform.position.z - pos.z;
                if (dx * dx + dz * dz > rSq) continue;

                if (p.WaterFromRain())
                {
                    watered++;
                }
            }

            if (watered > 0)
            {
                FarmAudioAndVfxFeedback.PlayWaterFeedback(pos + Vector3.up * 0.65f);
                if (showToast)
                {
                    UI.ToastNotificationUI.Show($"Sulama Fıskiyesi {watered} tarlayı suladı!", UI.ToastType.Water);
                }
            }

            return watered;
        }
    }
}
