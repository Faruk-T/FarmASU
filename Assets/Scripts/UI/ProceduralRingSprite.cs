using UnityEngine;

namespace FarmASU.UI
{
    /// <summary>
    /// Runtime-generated ring and circle sprites for UI (no PNG import).
    /// </summary>
    public static class ProceduralRingSprite
    {
        private static Sprite s_ring128;
        private static Sprite s_circle128;

        public static Sprite SharedRing => s_ring128 ??= CreateRingSprite(128, 0.11f);

        public static Sprite SharedCircle => s_circle128 ??= CreateFilledCircleSprite(128);

        public static Sprite CreateRingSprite(int resolution, float thickness)
        {
            resolution = Mathf.Clamp(resolution, 32, 256);
            thickness = Mathf.Clamp(thickness, 0.04f, 0.35f);

            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            float center = (resolution - 1) * 0.5f;
            float maxRadius = center;
            float outerNorm = 0.5f;
            float innerNorm = outerNorm - thickness;
            const float edgeSoftness = 0.018f;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] pixels = new Color32[resolution * resolution];

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float dx = (x - center) / maxRadius;
                    float dy = (y - center) / maxRadius;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 0.5f;

                    float outerEdge = 1f - SmoothStep(outerNorm - edgeSoftness, outerNorm + edgeSoftness, r);
                    float innerEdge = SmoothStep(innerNorm - edgeSoftness, innerNorm + edgeSoftness, r);
                    float alpha = Mathf.Clamp01(outerEdge * innerEdge);

                    pixels[y * resolution + x] = alpha > 0.001f
                        ? new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f))
                        : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            return Sprite.Create(
                tex,
                new Rect(0, 0, resolution, resolution),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        public static Sprite CreateFilledCircleSprite(int resolution)
        {
            resolution = Mathf.Clamp(resolution, 32, 256);

            Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            float center = (resolution - 1) * 0.5f;
            float radius = center * 0.92f;
            const float edgeSoftness = 1.75f;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32[] pixels = new Color32[resolution * resolution];

            for (int y = 0; y < resolution; y++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - SmoothStep(radius - edgeSoftness, radius + edgeSoftness, dist);
                    pixels[y * resolution + x] = alpha > 0.001f
                        ? new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f))
                        : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            return Sprite.Create(
                tex,
                new Rect(0, 0, resolution, resolution),
                new Vector2(0.5f, 0.5f),
                100f);
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}