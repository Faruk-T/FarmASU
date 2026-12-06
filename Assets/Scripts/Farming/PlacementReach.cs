using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Build pieces are placed from where the farmer stands, not wherever the crosshair hits the valley.
    /// </summary>
    public static class PlacementReach
    {
        public const float MaxMeters = 4f;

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

        public static float HorizontalDistance(Vector3 worldPoint)
        {
            if (!TryGetPlayerPosition(out Vector3 origin)) return 0f;
            float dx = worldPoint.x - origin.x;
            float dz = worldPoint.z - origin.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static bool IsWithin(Vector3 worldPoint, float extraMeters = 0.35f)
        {
            if (!TryGetPlayerPosition(out _)) return true;
            return HorizontalDistance(worldPoint) <= MaxMeters + extraMeters;
        }

        public static Vector3 ClampToPlayer(Vector3 worldPoint)
        {
            if (!TryGetPlayerPosition(out Vector3 origin)) return worldPoint;

            float dx = worldPoint.x - origin.x;
            float dz = worldPoint.z - origin.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            if (dist <= MaxMeters || dist < 0.001f) return worldPoint;

            float scale = MaxMeters / dist;
            return new Vector3(origin.x + dx * scale, worldPoint.y, origin.z + dz * scale);
        }
    }
}
