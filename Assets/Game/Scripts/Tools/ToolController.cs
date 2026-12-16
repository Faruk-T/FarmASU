using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Runtime presentation controller attached to an instantiated tool object (FP or TP visual or world pickup).
    /// Cleanly separates tool visual state (renderers, shadows, colliders, grip anchor) from gameplay equipment logic.
    /// </summary>
    public class ToolController : MonoBehaviour
    {
        [SerializeField] private ToolDefinition _definition;
        [SerializeField] private ToolGripController _gripController;

        private Collider[] _cachedColliders;
        private Renderer[] _cachedRenderers;
        private Rigidbody _cachedRigidbody;

        public ToolDefinition Definition => _definition;
        public ToolGripController GripController => _gripController;

        private void Awake()
        {
            CacheComponents();
        }

        public void Initialize(ToolDefinition definition, bool equippedVisual)
        {
            _definition = definition;
            CacheComponents();

            if (_gripController == null)
            {
                _gripController = gameObject.AddComponent<ToolGripController>();
            }
            _gripController.ConfigureFromDefinition(definition);

            SetEquippedMode(equippedVisual);
        }

        public void SetEquippedMode(bool equipped)
        {
            CacheComponents();

            if (_cachedColliders != null)
            {
                for (int i = 0; i < _cachedColliders.Length; i++)
                {
                    if (_cachedColliders[i] != null)
                    {
                        _cachedColliders[i].enabled = !equipped;
                    }
                }
            }

            if (_cachedRigidbody != null)
            {
                _cachedRigidbody.isKinematic = equipped;
                _cachedRigidbody.detectCollisions = !equipped;
            }
        }

        public void SetRenderVisible(bool visible, bool castShadows = true)
        {
            CacheComponents();
            if (_cachedRenderers == null) return;

            UnityEngine.Rendering.ShadowCastingMode shadowMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                Renderer r = _cachedRenderers[i];
                if (r == null) continue;
                r.enabled = visible;
                r.shadowCastingMode = shadowMode;
            }
        }

        private void CacheComponents()
        {
            if (_gripController == null) _gripController = GetComponent<ToolGripController>();
            if (_cachedColliders == null) _cachedColliders = GetComponentsInChildren<Collider>(true);
            if (_cachedRenderers == null) _cachedRenderers = GetComponentsInChildren<Renderer>(true);
            if (_cachedRigidbody == null) _cachedRigidbody = GetComponent<Rigidbody>();
        }
    }
}
