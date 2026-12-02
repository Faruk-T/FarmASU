using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Handles visual material switching (Dry vs. Watered) and crop anchor placement for a SoilPlot prefab.
    /// Decoupled from SoilTile state machine so visual updates can be triggered via SetWatered(bool).
    /// </summary>
    public class SoilPlotVisual : MonoBehaviour
    {
        [Header("Soil Visual References")]
        [SerializeField] private Renderer _soilRenderer;
        [SerializeField] private Material _dryMaterial;
        [SerializeField] private Material _wateredMaterial;

        [Header("Crop Placement")]
        [Tooltip("Transform point on top of the soil surface where crop visual prefabs should be spawned.")]
        [SerializeField] private Transform _cropAnchor;

        [Header("Preview State")]
        [SerializeField] private bool _isWatered = false;

        public Transform CropAnchor => _cropAnchor != null ? _cropAnchor : transform;
        public bool IsWatered => _isWatered;

        private void Awake()
        {
            ApplyMaterial();
        }

        private void OnValidate()
        {
            ApplyMaterial();
        }

        /// <summary>
        /// Switches the soil surface between Dry (tilled) and Watered (moist) materials.
        /// </summary>
        public void SetWatered(bool watered)
        {
            _isWatered = watered;
            ApplyMaterial();
        }

        public void SetDry() => SetWatered(false);

        /// <summary>
        /// Editor/Setup helper to wire references cleanly.
        /// </summary>
        public void Configure(Renderer soilRenderer, Material dryMaterial, Material wateredMaterial, Transform cropAnchor)
        {
            _soilRenderer = soilRenderer;
            _dryMaterial = dryMaterial;
            _wateredMaterial = wateredMaterial;
            _cropAnchor = cropAnchor;
            ApplyMaterial();
        }

        private void ApplyMaterial()
        {
            if (_soilRenderer == null)
            {
                return;
            }

            Material target = _isWatered ? _wateredMaterial : _dryMaterial;
            if (target != null && _soilRenderer.sharedMaterial != target)
            {
                _soilRenderer.sharedMaterial = target;
            }
        }
    }
}
