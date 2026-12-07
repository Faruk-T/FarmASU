using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Build pieces are placed from where the farmer stands, not wherever the crosshair hits the valley.
    /// </summary>
    public static class PlacementReach
    {
        public const float MaxMeters = 10f;
        public const float MaxStructureMeters = 24f;

        public static bool TryGetPlayerPosition(out Vector3 position)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                position = Vector3.zero;
                return false;
            }

            position = player.transform.position;
            return true;
        }

        public static float GetMaxReachForSize(Vector3 worldSize)
        {
            float halfFootprint = 0.5f * Mathf.Max(worldSize.x, worldSize.z);
            return Mathf.Clamp(MaxMeters + halfFootprint * 1.4f, MaxMeters, MaxStructureMeters);
        }

        public static float GetMinClearanceForSize(Vector3 worldSize)
        {
            float halfFootprint = 0.5f * Mathf.Max(worldSize.x, worldSize.z);
            return halfFootprint >= 1.8f ? halfFootprint + 1.4f : 0f;
        }

        public static float HorizontalDistance(Vector3 worldPoint)
        {
            if (!TryGetPlayerPosition(out Vector3 origin)) return 0f;
            float dx = worldPoint.x - origin.x;
            float dz = worldPoint.z - origin.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static bool IsWithin(Vector3 worldPoint, float extraMeters = 0.35f)
        {
            return IsWithinRange(worldPoint, MaxMeters, extraMeters);
        }

        public static bool IsWithinRange(Vector3 worldPoint, float maxMeters, float extraMeters = 0.5f)
        {
            if (!TryGetPlayerPosition(out _)) return true;
            return HorizontalDistance(worldPoint) <= maxMeters + extraMeters;
        }

        public static Vector3 ClampToPlayer(Vector3 worldPoint)
        {
            return ClampToPlayerRange(worldPoint, 0f, MaxMeters, Vector3.forward);
        }

        public static Vector3 ClampToPlayerRange(Vector3 worldPoint, float minMeters, float maxMeters, Vector3 fallbackForwardXZ)
        {
            if (!TryGetPlayerPosition(out Vector3 origin)) return worldPoint;

            float dx = worldPoint.x - origin.x;
            float dz = worldPoint.z - origin.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);

            float safeMax = Mathf.Max(maxMeters, minMeters);
            if (dist < minMeters)
            {
                Vector3 dir = dist >= 0.05f
                    ? new Vector3(dx / dist, 0f, dz / dist)
                    : new Vector3(fallbackForwardXZ.x, 0f, fallbackForwardXZ.z);
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                dir.Normalize();
                return new Vector3(origin.x + dir.x * minMeters, worldPoint.y, origin.z + dir.z * minMeters);
            }

            if (dist <= safeMax || dist < 0.001f) return worldPoint;

            float scale = safeMax / dist;
            return new Vector3(origin.x + dx * scale, worldPoint.y, origin.z + dz * scale);
        }
    }
}
