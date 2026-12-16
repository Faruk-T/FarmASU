using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Attached to each custom tool prefab to define exact physical grip geometry:
    /// - Primary right-hand grip anchor (clear of brass fittings/pommel)
    /// - Optional secondary left-hand grip anchor along the shaft
    /// - Real handle outer radius for fingertip contact validation
    /// Draws clear Scene View gizmos during grip calibration in the Unity Editor.
    /// </summary>
    public class ToolGripController : MonoBehaviour
    {
        [Header("Physical Grip Anchors")]
        [SerializeField] private Transform _primaryGripPoint;
        [SerializeField] private Transform _secondaryGripPoint;

        [Header("Handle Geometry Validation")]
        [SerializeField] private float _handleRadiusMeters = 0.0185f;
        [SerializeField] private Vector2 _safeGripZoneY = new Vector2(-0.07f, 0.07f);

        public Transform PrimaryGripPoint => _primaryGripPoint != null ? _primaryGripPoint : transform;
        public Transform SecondaryGripPoint => _secondaryGripPoint;
        public float HandleRadiusMeters => _handleRadiusMeters;
        public Vector2 SafeGripZoneY => _safeGripZoneY;

        public void ConfigureFromDefinition(ToolDefinition def)
        {
            if (def == null) return;
            _handleRadiusMeters = Mathf.Max(0.010f, def.handleRadiusMeters);
            _safeGripZoneY = def.safeGripZoneY;

            if (_primaryGripPoint == null)
            {
                Transform existing = transform.Find("PrimaryGripPoint");
                if (existing == null)
                {
                    GameObject go = new GameObject("PrimaryGripPoint");
                    go.transform.SetParent(transform, false);
                    existing = go.transform;
                }
                _primaryGripPoint = existing;
            }
            _primaryGripPoint.localPosition = def.primaryGripLocalPosition;
            _primaryGripPoint.localRotation = Quaternion.identity;

            if (def.supportsTwoHandedGrip)
            {
                if (_secondaryGripPoint == null)
                {
                    Transform existingSec = transform.Find("SecondaryGripPoint");
                    if (existingSec == null)
                    {
                        GameObject go = new GameObject("SecondaryGripPoint");
                        go.transform.SetParent(transform, false);
                        existingSec = go.transform;
                    }
                    _secondaryGripPoint = existingSec;
                }
                _secondaryGripPoint.localPosition = def.secondaryGripLocalPosition;
                _secondaryGripPoint.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Returns the world-space center of the primary handle grip clamped strictly inside the brass-safe zone.
        /// </summary>
        public Vector3 GetClampedPrimaryGripWorldPos()
        {
            Vector3 local = PrimaryGripPoint.localPosition;
            local.y = Mathf.Clamp(local.y, _safeGripZoneY.x, _safeGripZoneY.y);
            return transform.TransformPoint(local);
        }

        public bool TryGetSecondaryGripWorldPos(out Vector3 worldPos)
        {
            if (_secondaryGripPoint != null)
            {
                worldPos = _secondaryGripPoint.position;
                return true;
            }
            worldPos = Vector3.zero;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;

            // Green wireframe cylinder marking the physical handle diameter at the primary grip zone
            Vector3 pLow = new Vector3(0f, _safeGripZoneY.x, 0f);
            Vector3 pHigh = new Vector3(0f, _safeGripZoneY.y, 0f);
            Gizmos.color = new Color(0.2f, 0.95f, 0.35f, 0.85f);
            Gizmos.DrawWireSphere(Vector3.zero, _handleRadiusMeters);
            Gizmos.DrawLine(pLow, pHigh);

            // Blue ray showing tool cutting/working forward direction (+Z)
            Gizmos.color = new Color(0.25f, 0.65f, 1.0f, 0.9f);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * 0.14f);

            // Cyan marker for optional secondary left-hand grip point
            if (_secondaryGripPoint != null)
            {
                Gizmos.color = new Color(0.15f, 0.92f, 0.95f, 0.9f);
                Gizmos.DrawWireSphere(_secondaryGripPoint.localPosition, _handleRadiusMeters * 1.05f);
            }
        }
    }
}
