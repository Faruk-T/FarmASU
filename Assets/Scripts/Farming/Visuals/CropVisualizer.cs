using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Controls the 3D growth-stage visuals of a crop prefab (Stage 1: Sprout, Stage 2: Growing, Stage 3: Mature).
    /// Designed to be completely decoupled from farming simulation logic so Core/SoilTile systems
    /// can drive visuals simply by calling SetStage(1..3).
    /// </summary>
    public class CropVisualizer : MonoBehaviour
    {
        [Header("Growth Stage Models (Index 0 = Stage 1, Index 1 = Stage 2, Index 2 = Stage 3)")]
        [Tooltip("Ordered 3D stage root GameObjects from Sprout (1) to Mature (3).")]
        [SerializeField] private GameObject[] _stageModels;

        [Header("Preview / Current State")]
        [Tooltip("0 = Hidden/Empty, 1 = Sprout, 2 = Growing, 3 = Mature.")]
        [Range(0, 3)]
        [SerializeField] private int _currentStage = 1;

        public int CurrentStage => _currentStage;
        public int MaxStage => _stageModels != null ? _stageModels.Length : 0;
        public bool IsMature => MaxStage > 0 && _currentStage >= MaxStage;

        private void Awake()
        {
            ApplyStageVisuals(_currentStage);
        }

        private void OnValidate()
        {
            ApplyStageVisuals(_currentStage);
        }

        /// <summary>
        /// Activates the visual mesh corresponding to the given 1-based growth stage.
        /// Passing 0 hides all stage visuals.
        /// </summary>
        public void SetStage(int stage)
        {
            int max = MaxStage;
            _currentStage = max > 0 ? Mathf.Clamp(stage, 0, max) : 0;
            ApplyStageVisuals(_currentStage);
        }

        /// <summary>
        /// Editor/Setup helper to assign stage root objects programmatically.
        /// </summary>
        public void ConfigureStages(GameObject[] stageModels, int initialStage = 1)
        {
            _stageModels = stageModels;
            SetStage(initialStage);
        }

        private void ApplyStageVisuals(int stage)
        {
            if (_stageModels == null || _stageModels.Length == 0)
            {
                return;
            }

            int activeIndex = stage - 1;
            for (int i = 0; i < _stageModels.Length; i++)
            {
                if (_stageModels[i] != null)
                {
                    bool shouldBeActive = (i == activeIndex);
                    if (_stageModels[i].activeSelf != shouldBeActive)
                    {
                        _stageModels[i].SetActive(shouldBeActive);
                    }
                }
            }
        }
    }
}
