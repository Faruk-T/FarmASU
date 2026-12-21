using System.Collections.Generic;
using UnityEngine;

namespace FarmASU.Inventory
{
    /// <summary>
    /// Guarantees every ItemDefinition in the game ALWAYS has a crisp, distinct, transparent-background
    /// 64x64 illustrated Sprite icon even when its serialized _icon field is unassigned (preventing blank white UI squares).
    /// Reuses existing Resources artwork when available and procedurally renders shaded rustic icons for all goods.
    /// </summary>
    public static class ItemIconFallbackRegistry
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(System.StringComparer.OrdinalIgnoreCase);

        public static Sprite Resolve(string itemId, ItemCategory category)
        {
            string key = string.IsNullOrEmpty(itemId) ? $"__cat_{(int)category}" : itemId.Trim().ToLowerInvariant();
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite resolved = TryLoadResourceIcon(key) ?? BuildProceduralIcon(key, category);
            if (resolved != null)
            {
                Cache[key] = resolved;
            }
            return resolved;
        }

        private static Sprite TryLoadResourceIcon(string id)
        {
            string resPath = null;
            if (id == "upgrade_plank" || id == "wood_plank") resPath = "UI/VillageRelations/Icon_Deal_Plank";
            else if (id == "upgrade_bolt" || id == "iron_bolt" || id == "upgrade_screw" || id == "upgrade_nail") resPath = "UI/VillageRelations/Icon_Deal_Bolt";
            else if (id == "sugarcane") resPath = "UI/VillageRelations/Icon_Deal_Sugarcane";

            if (string.IsNullOrEmpty(resPath)) return null;

            Sprite spr = Resources.Load<Sprite>(resPath);
            if (spr != null) return spr;

            Texture2D tex = Resources.Load<Texture2D>(resPath);
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return null;
        }

        private static Sprite BuildProceduralIcon(string id, ItemCategory category)
        {
            const int S = 64;
            Color32[] px = new Color32[S * S];
            Color32 outline = new Color32(52, 28, 12, 255);

            if (id.Contains("bread") && !id.Contains("corn"))
            {
                // Golden crusty village bread loaf with 3 diagonal score marks
                DrawRoundedCapsule(px, S, 32f, 28f, 22f, 13f, new Color32(214, 142, 54, 255), new Color32(246, 192, 102, 255), outline);
                DrawLine(px, S, 21f, 34f, 25f, 24f, 2.2f, new Color32(252, 226, 164, 255));
                DrawLine(px, S, 30f, 35f, 34f, 25f, 2.2f, new Color32(252, 226, 164, 255));
                DrawLine(px, S, 39f, 34f, 43f, 24f, 2.2f, new Color32(252, 226, 164, 255));
            }
            else if (id.Contains("cornbread"))
            {
                // Rich sunny-yellow cornbread loaf
                DrawRoundedBox(px, S, 32f, 28f, 20f, 13f, 6f, new Color32(232, 178, 42, 255), new Color32(255, 222, 104, 255), outline);
                DrawLine(px, S, 20f, 31f, 44f, 31f, 1.8f, new Color32(188, 124, 24, 255));
            }
            else if (id.Contains("cookie"))
            {
                // Chocolate-chip cookie
                DrawEllipse(px, S, 32f, 32f, 19f, 18f, new Color32(208, 148, 76, 255), new Color32(236, 184, 112, 255), outline);
                DrawDot(px, S, 25f, 36f, 2.8f, outline);
                DrawDot(px, S, 37f, 38f, 2.6f, outline);
                DrawDot(px, S, 31f, 27f, 3.0f, outline);
                DrawDot(px, S, 40f, 26f, 2.4f, outline);
                DrawDot(px, S, 23f, 25f, 2.4f, outline);
            }
            else if (id.Contains("pie") || id.Contains("tart"))
            {
                // Lattice-crust fruit pie
                DrawEllipse(px, S, 32f, 28f, 21f, 15f, new Color32(218, 154, 68, 255), new Color32(246, 198, 118, 255), outline);
                DrawEllipse(px, S, 32f, 29f, 15f, 10f, new Color32(196, 54, 46, 255), new Color32(228, 86, 68, 255), outline);
                DrawLine(px, S, 21f, 25f, 43f, 33f, 1.8f, new Color32(244, 194, 112, 255));
                DrawLine(px, S, 21f, 33f, 43f, 25f, 1.8f, new Color32(244, 194, 112, 255));
            }
            else if (id == "egg" || id.Contains("egg"))
            {
                // Warm farm egg (tapered top)
                DrawEgg(px, S, 32f, 31f, 15.5f, 20.5f, new Color32(244, 224, 192, 255), new Color32(255, 248, 234, 255), outline);
            }
            else if (id.Contains("milk"))
            {
                // Classic glass milk bottle with blue/red farm band
                DrawRoundedBox(px, S, 32f, 24f, 13f, 16f, 5f, new Color32(236, 244, 252, 255), new Color32(255, 255, 255, 255), outline);
                DrawRoundedBox(px, S, 32f, 44f, 7.5f, 7f, 2.5f, new Color32(236, 244, 252, 255), new Color32(255, 255, 255, 255), outline);
                DrawRoundedBox(px, S, 32f, 51f, 9.5f, 3f, 1.5f, new Color32(74, 138, 196, 255), new Color32(118, 178, 232, 255), outline);
                DrawRoundedBox(px, S, 32f, 24f, 12f, 4f, 1f, new Color32(74, 138, 196, 255), new Color32(106, 166, 220, 255), outline);
            }
            else if (id.Contains("cheese"))
            {
                // Golden cheese wheel wedge with holes
                DrawRoundedBox(px, S, 32f, 28f, 20f, 14f, 4f, new Color32(238, 184, 44, 255), new Color32(255, 224, 92, 255), outline);
                DrawDot(px, S, 24f, 28f, 3.4f, new Color32(194, 134, 22, 255));
                DrawDot(px, S, 37f, 32f, 2.8f, new Color32(194, 134, 22, 255));
                DrawDot(px, S, 34f, 22f, 2.4f, new Color32(194, 134, 22, 255));
            }
            else if (id.Contains("butter"))
            {
                // Dish + golden stick of butter
                DrawEllipse(px, S, 32f, 20f, 23f, 7f, new Color32(220, 226, 234, 255), new Color32(248, 250, 255, 255), outline);
                DrawRoundedBox(px, S, 32f, 29f, 16f, 10f, 3f, new Color32(244, 204, 72, 255), new Color32(255, 236, 136, 255), outline);
            }
            else if (id.Contains("cream"))
            {
                // Cream pitcher / jar with whipped swirl
                DrawRoundedBox(px, S, 32f, 25f, 14f, 14f, 5f, new Color32(238, 232, 216, 255), new Color32(255, 252, 244, 255), outline);
                DrawEllipse(px, S, 32f, 41f, 11f, 7f, new Color32(250, 246, 234, 255), new Color32(255, 255, 255, 255), outline);
            }
            else if (id.Contains("honey") || id.Contains("jam") || id.Contains("syrup"))
            {
                // Glass jar with amber honey / ruby jam / rich maple syrup + wooden lid
                bool isJam = id.Contains("jam") || id.Contains("cherry");
                bool isSyrup = id.Contains("syrup");
                Color32 bodyLo = isJam ? new Color32(178, 34, 54, 255) : (isSyrup ? new Color32(164, 82, 24, 255) : new Color32(228, 152, 28, 255));
                Color32 bodyHi = isJam ? new Color32(232, 74, 92, 255) : (isSyrup ? new Color32(214, 124, 48, 255) : new Color32(255, 206, 74, 255));
                DrawRoundedBox(px, S, 32f, 26f, 15f, 16f, 6f, bodyLo, bodyHi, outline);
                DrawRoundedBox(px, S, 32f, 45f, 12f, 4.5f, 2f, new Color32(148, 96, 48, 255), new Color32(192, 134, 76, 255), outline);
            }
            else if (id.Contains("sugar") && !id.Contains("cane"))
            {
                bool brown = id.Contains("brown");
                Color32 sackLo = brown ? new Color32(168, 112, 62, 255) : new Color32(226, 224, 218, 255);
                Color32 sackHi = brown ? new Color32(210, 154, 96, 255) : new Color32(252, 252, 248, 255);
                DrawSack(px, S, sackLo, sackHi, new Color32(186, 68, 52, 255), outline);
            }
            else if (id.Contains("feed") || category == ItemCategory.Feed)
            {
                // Tied burlap feed sack with color-coded farm band (yellow=chicken, blue=cow, green=sheep)
                Color32 band = id.Contains("cow")
                    ? new Color32(66, 128, 188, 255)
                    : (id.Contains("sheep") ? new Color32(76, 156, 78, 255) : new Color32(224, 164, 42, 255));
                DrawSack(px, S, new Color32(182, 138, 86, 255), new Color32(218, 176, 120, 255), band, outline);
            }
            else if (id.Contains("apple"))
            {
                // Glossy red apple + stem + green leaf
                DrawEllipse(px, S, 28f, 29f, 13f, 15f, new Color32(198, 38, 34, 255), new Color32(244, 86, 72, 255), outline);
                DrawEllipse(px, S, 36f, 29f, 13f, 15f, new Color32(188, 34, 30, 255), new Color32(236, 76, 64, 255), outline);
                DrawLine(px, S, 32f, 42f, 33f, 51f, 2.2f, outline);
                DrawEllipse(px, S, 39f, 48f, 6.5f, 3.6f, new Color32(68, 154, 52, 255), new Color32(116, 204, 86, 255), outline);
            }
            else if (id.Contains("strawberry") && id.Contains("seed"))
            {
                // Seed pouch with ruby strawberry band
                DrawSack(px, S, new Color32(196, 158, 104, 255), new Color32(232, 196, 140, 255), new Color32(214, 42, 62, 255), outline);
            }
            else if (id.Contains("strawberry"))
            {
                // Plump glossy ruby strawberry with golden seeds & green leafy crown
                DrawEllipse(px, S, 32f, 27f, 16f, 18f, new Color32(198, 26, 46, 255), new Color32(246, 74, 88, 255), outline);
                DrawEllipse(px, S, 32f, 44f, 13f, 5.5f, new Color32(58, 148, 48, 255), new Color32(106, 196, 82, 255), outline);
                DrawDot(px, S, 26f, 32f, 1.8f, new Color32(252, 224, 118, 255));
                DrawDot(px, S, 36f, 33f, 1.8f, new Color32(252, 224, 118, 255));
                DrawDot(px, S, 31f, 24f, 1.8f, new Color32(252, 224, 118, 255));
                DrawDot(px, S, 25f, 21f, 1.6f, new Color32(252, 224, 118, 255));
                DrawDot(px, S, 37f, 22f, 1.6f, new Color32(252, 224, 118, 255));
                DrawDot(px, S, 32f, 15f, 1.5f, new Color32(252, 224, 118, 255));
            }
            else if (id.Contains("cherry"))
            {
                // Twin glossy crimson cherries + green stems
                DrawLine(px, S, 24f, 28f, 34f, 49f, 2.0f, new Color32(64, 138, 46, 255));
                DrawLine(px, S, 40f, 26f, 34f, 49f, 2.0f, new Color32(64, 138, 46, 255));
                DrawEllipse(px, S, 23f, 23f, 10.5f, 10.5f, new Color32(176, 24, 42, 255), new Color32(236, 68, 84, 255), outline);
                DrawEllipse(px, S, 41f, 22f, 10.5f, 10.5f, new Color32(166, 20, 38, 255), new Color32(226, 62, 78, 255), outline);
            }
            else if (id.Contains("sugarcane") && id.Contains("seed"))
            {
                // Seed pouch with green cane stripe
                DrawSack(px, S, new Color32(196, 158, 104, 255), new Color32(232, 196, 140, 255), new Color32(84, 168, 66, 255), outline);
            }
            else if (id.Contains("plank") || id.Contains("wood"))
            {
                // Two crossed carpenter wood planks
                DrawRoundedBox(px, S, 32f, 37f, 23f, 7f, 2.5f, new Color32(164, 106, 54, 255), new Color32(208, 148, 88, 255), outline);
                DrawRoundedBox(px, S, 32f, 23f, 23f, 7f, 2.5f, new Color32(152, 96, 46, 255), new Color32(198, 138, 78, 255), outline);
            }
            else if (id.Contains("bolt") || id.Contains("screw") || id.Contains("nail") || id.Contains("iron"))
            {
                // Forged steel hex-head bolt
                DrawRoundedBox(px, S, 32f, 24f, 6.5f, 14f, 2f, new Color32(118, 128, 142, 255), new Color32(176, 188, 204, 255), outline);
                DrawRoundedBox(px, S, 32f, 43f, 14f, 6.5f, 2.5f, new Color32(132, 144, 158, 255), new Color32(198, 210, 224, 255), outline);
            }
            else if (id.Contains("tape") || id.Contains("wool"))
            {
                // Fluffy cream wool / roll
                Color32 lo = id.Contains("tape") ? new Color32(156, 162, 170, 255) : new Color32(224, 218, 206, 255);
                Color32 hi = id.Contains("tape") ? new Color32(208, 214, 222, 255) : new Color32(252, 248, 240, 255);
                DrawEllipse(px, S, 32f, 32f, 18f, 18f, lo, hi, outline);
                if (id.Contains("tape")) DrawDot(px, S, 32f, 32f, 7f, outline);
            }
            else if (category == ItemCategory.Seed)
            {
                DrawSack(px, S, new Color32(188, 148, 96, 255), new Color32(226, 188, 134, 255), new Color32(78, 154, 64, 255), outline);
            }
            else
            {
                // Warm rustic crate / parcel fallback
                DrawRoundedBox(px, S, 32f, 32f, 18f, 18f, 4f, new Color32(174, 120, 66, 255), new Color32(216, 162, 102, 255), outline);
                DrawLine(px, S, 16f, 32f, 48f, 32f, 2.0f, outline);
            }

            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = $"FallbackIcon_{id}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0f, 0f, S, S), new Vector2(0.5f, 0.5f), 64f);
        }

        private static void DrawSack(Color32[] px, int s, Color32 lo, Color32 hi, Color32 band, Color32 outline)
        {
            DrawRoundedBox(px, s, 32f, 25f, 16f, 15f, 7f, lo, hi, outline);
            DrawEllipse(px, s, 32f, 46f, 9f, 5.5f, lo, hi, outline);
            DrawRoundedBox(px, s, 32f, 40f, 11f, 2.8f, 1.2f, band, band, outline);
            DrawRoundedBox(px, s, 32f, 24f, 14f, 4.0f, 1.5f, band, band, outline);
        }

        private static void DrawEllipse(Color32[] px, int s, float cx, float cy, float rx, float ry, Color32 lo, Color32 hi, Color32 outline)
        {
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f - cx) / rx;
                    float ny = (y + 0.5f - cy) / ry;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d > 1.12f) continue;
                    ShadePixel(px, y * s + x, d, 1.0f, (y - cy + ry) / (2f * ry), lo, hi, outline);
                }
            }
        }

        private static void DrawEgg(Color32[] px, int s, float cx, float cy, float rx, float ry, Color32 lo, Color32 hi, Color32 outline)
        {
            for (int y = 0; y < s; y++)
            {
                float ny = (y + 0.5f - cy) / ry;
                float taper = 1f - 0.24f * Mathf.Clamp(ny, -1f, 1f);
                for (int x = 0; x < s; x++)
                {
                    float nx = (x + 0.5f - cx) / (rx * Mathf.Max(0.45f, taper));
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    if (d > 1.12f) continue;
                    ShadePixel(px, y * s + x, d, 1.0f, (ny + 1f) * 0.5f, lo, hi, outline);
                }
            }
        }

        private static void DrawRoundedCapsule(Color32[] px, int s, float cx, float cy, float hx, float hy, Color32 lo, Color32 hi, Color32 outline)
        {
            DrawRoundedBox(px, s, cx, cy, hx, hy, Mathf.Min(hx, hy) * 0.85f, lo, hi, outline);
        }

        private static void DrawRoundedBox(Color32[] px, int s, float cx, float cy, float hx, float hy, float r, Color32 lo, Color32 hi, Color32 outline)
        {
            float irx = Mathf.Max(0.5f, hx - r);
            float iry = Mathf.Max(0.5f, hy - r);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - cx) - irx);
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - cy) - iry);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > r + 2.2f) continue;

                    float grad = Mathf.Clamp01(((y + 0.5f - (cy - hy)) / Mathf.Max(1f, 2f * hy)) * 0.8f
                        + ((cx + hx - (x + 0.5f)) / Mathf.Max(1f, 2f * hx)) * 0.2f);
                    int idx = y * s + x;
                    if (dist >= r - 0.3f)
                    {
                        float a = Mathf.Clamp01(1f - (dist - (r + 1.1f)) / 1.1f);
                        BlendOver(px, idx, outline, a);
                    }
                    else
                    {
                        Color32 fill = Color32.Lerp(lo, hi, grad);
                        float borderMix = Mathf.Clamp01((dist - (r - 1.9f)) / 1.6f);
                        Color32 c = Color32.Lerp(fill, outline, borderMix);
                        BlendOver(px, idx, c, 1f);
                    }
                }
            }
        }

        private static void DrawDot(Color32[] px, int s, float cx, float cy, float r, Color32 col)
        {
            for (int y = Mathf.Max(0, (int)(cy - r - 2)); y <= Mathf.Min(s - 1, (int)(cy + r + 2)); y++)
            {
                for (int x = Mathf.Max(0, (int)(cx - r - 2)); x <= Mathf.Min(s - 1, (int)(cx + r + 2)); x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    if (d <= r + 0.8f)
                    {
                        BlendOver(px, y * s + x, col, Mathf.Clamp01(r + 0.8f - d));
                    }
                }
            }
        }

        private static void DrawLine(Color32[] px, int s, float x0, float y0, float x1, float y1, float halfWidth, Color32 col)
        {
            Vector2 a = new Vector2(x0, y0);
            Vector2 b = new Vector2(x1, y1);
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(0.001f, ab.sqrMagnitude);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                    float d = Vector2.Distance(p, a + ab * t);
                    if (d <= halfWidth + 0.8f)
                    {
                        BlendOver(px, y * s + x, col, Mathf.Clamp01(halfWidth + 0.8f - d));
                    }
                }
            }
        }

        private static void ShadePixel(Color32[] px, int idx, float d, float edge, float grad, Color32 lo, Color32 hi, Color32 outline)
        {
            float g = Mathf.Clamp01(grad);
            if (d >= edge - 0.08f)
            {
                float a = Mathf.Clamp01(1f - (d - (edge + 0.04f)) / 0.08f);
                BlendOver(px, idx, outline, a);
            }
            else
            {
                Color32 fill = Color32.Lerp(lo, hi, g);
                float rim = Mathf.Clamp01((d - (edge - 0.16f)) / 0.08f);
                BlendOver(px, idx, Color32.Lerp(fill, outline, rim), 1f);
            }
        }

        private static void BlendOver(Color32[] px, int idx, Color32 src, float alphaMul)
        {
            float sa = (src.a / 255f) * Mathf.Clamp01(alphaMul);
            if (sa <= 0.004f) return;
            Color32 dst = px[idx];
            float da = dst.a / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.001f) return;
            px[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.r * sa + dst.r * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.g * sa + dst.g * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.b * sa + dst.b * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
        }
    }
}
