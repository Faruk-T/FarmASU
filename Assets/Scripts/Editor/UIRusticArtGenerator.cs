#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Procedural SDF & pixel-art generator producing Cozy Rustic Farm 9-slice wood/parchment frames,
    /// brass corner brackets, 3D keycaps, recessed slots, and illustrated cartoon item/HUD icons.
    /// </summary>
    public static class UIRusticArtGenerator
    {
        public const string RusticDir = "Assets/Art/UI/Rustic";
        public const string IconsDir = "Assets/Art/UI/Icons";

        public struct ArtBundle
        {
            public Sprite WoodFrame;
            public Sprite WoodPlank;
            public Sprite WoodClaspVertical;
            public Sprite ParchmentCard;
            public Sprite SlotNormal;
            public Sprite SlotSelectedGold;
            public Sprite KeycapBg;
            public Sprite CornerBracketTL;
            public Sprite CloseRedCircle;
            public Sprite PillBadge;

            public Sprite SunIcon;
            public Sprite MoonIcon;
            public Sprite GoldCoinIcon;
            public Sprite WaterDropIcon;
            public Sprite ExclamationIcon;
            public Sprite BackpackIcon;

            public Sprite PickaxeIcon;
            public Sprite WateringCanIcon;
            public Sprite HoeIcon;
            public Sprite AxeIcon;
            public Sprite ScytheIcon;
            public Sprite SeedBagIcon;
            public Sprite LooseSeedsIcon;
            public Sprite SproutSeedIcon;
            public Sprite WheatIcon;
            public Sprite CarrotIcon;
        }

        public static ArtBundle GenerateAllAssets()
        {
            if (!Directory.Exists(RusticDir)) Directory.CreateDirectory(RusticDir);
            if (!Directory.Exists(IconsDir)) Directory.CreateDirectory(IconsDir);

            ArtBundle b = new ArtBundle
            {
                WoodFrame = BuildWoodSurface($"{RusticDir}/WoodFrame_9Slice.png", 96, 96, new Color32(82, 53, 30, 255), new Color32(61, 38, 20, 255), new Vector4(20, 20, 20, 20), notched: true),
                WoodPlank = BuildWoodSurface($"{RusticDir}/WoodPlank_9Slice.png", 96, 64, new Color32(107, 74, 43, 255), new Color32(82, 54, 30, 255), new Vector4(18, 16, 18, 16), notched: true),
                WoodClaspVertical = BuildWoodClasp($"{RusticDir}/WoodClaspVertical.png", 28, 76, new Vector4(6, 16, 6, 16)),
                ParchmentCard = BuildParchment($"{RusticDir}/ParchmentCard_9Slice.png", 96, 96, new Vector4(18, 18, 18, 18)),
                SlotNormal = BuildSlotNormal($"{RusticDir}/SlotNormal_9Slice.png", 64, 64, new Vector4(14, 14, 14, 14)),
                SlotSelectedGold = BuildSlotSelectedGold($"{RusticDir}/SlotSelectedGold_9Slice.png", 64, 64, new Vector4(14, 14, 14, 14)),
                KeycapBg = BuildKeycap($"{RusticDir}/Keycap_9Slice.png", 64, 64, new Vector4(14, 16, 14, 14)),
                CornerBracketTL = BuildCornerBracketTL($"{RusticDir}/CornerBracket_TL.png", 48),
                CloseRedCircle = BuildCloseCircle($"{RusticDir}/CloseRedCircle.png", 64),
                PillBadge = BuildPill($"{RusticDir}/PillBadge_9Slice.png", 48, 32, new Vector4(14, 12, 14, 12)),

                SunIcon = BuildSunIcon($"{IconsDir}/UI_Sun.png", 64),
                MoonIcon = BuildMoonIcon($"{IconsDir}/UI_Moon.png", 64),
                GoldCoinIcon = BuildGoldCoinIcon($"{IconsDir}/UI_GoldCoin.png", 64),
                WaterDropIcon = BuildWaterDropIcon($"{IconsDir}/UI_WaterDrop.png", 64),
                ExclamationIcon = BuildExclamationIcon($"{IconsDir}/UI_Exclamation.png", 64),
                BackpackIcon = BuildBackpackIcon($"{IconsDir}/UI_Backpack.png", 64),

                PickaxeIcon = BuildPickaxeIcon($"{IconsDir}/Item_Pickaxe.png", 64),
                WateringCanIcon = BuildWateringCanIcon($"{IconsDir}/Item_WateringCan.png", 64),
                HoeIcon = BuildHoeIcon($"{IconsDir}/Item_Hoe.png", 64),
                AxeIcon = BuildAxeIcon($"{IconsDir}/Item_Axe.png", 64),
                ScytheIcon = BuildScytheIcon($"{IconsDir}/Item_Scythe.png", 64),
                SeedBagIcon = BuildSeedBagIcon($"{IconsDir}/Item_SeedBag.png", 64),
                LooseSeedsIcon = BuildLooseSeedsIcon($"{IconsDir}/Item_SeedsLoose.png", 64),
                SproutSeedIcon = BuildSproutSeedIcon($"{IconsDir}/Item_SproutSeed.png", 64),
                WheatIcon = BuildWheatIcon($"{IconsDir}/Item_Wheat.png", 64),
                CarrotIcon = BuildCarrotIcon($"{IconsDir}/Item_Carrot.png", 64)
            };

            AssetDatabase.Refresh();
            return b;
        }

        #region Surface Builders

        private static Sprite BuildWoodSurface(string path, int w, int h, Color32 lightWood, Color32 darkWood, Vector4 border, bool notched)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(41, 23, 10, 255);
            Color32 topHighlight = LerpColor(lightWood, new Color32(168, 124, 78, 255), 0.35f);
            Color32 bottomShadow = LerpColor(darkWood, outline, 0.45f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float r = 7f;
                    float dist = SdfRoundedBox(x, y, w, h, r);

                    // Subtle rustic edge nicks away from 9-slice stretch center
                    if (notched)
                    {
                        if ((Mathf.Abs(x - 14) < 3 && y > h - 5) || (Mathf.Abs(x - (w - 16)) < 3 && y < 4))
                            dist += 2.2f;
                    }

                    if (dist > 0.8f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (dist > -2.5f)
                    {
                        px[y * w + x] = outline;
                        continue;
                    }

                    // Wood grain waves
                    float grain = Mathf.Sin(y * 0.55f + Mathf.Sin(x * 0.14f) * 1.8f) * 0.5f + 0.5f;
                    float plankSeam = (Mathf.Abs((y % 22) - 11) == 10) ? 0.18f : 0f;
                    Color32 baseCol = LerpColor(darkWood, lightWood, grain * 0.75f);
                    if (plankSeam > 0f) baseCol = LerpColor(baseCol, outline, plankSeam);

                    // Top highlight & bottom bevel
                    if (y >= h - 6) baseCol = topHighlight;
                    else if (y <= 5) baseCol = bottomShadow;

                    px[y * w + x] = baseCol;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildWoodClasp(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(38, 21, 9, 255);
            Color32 woodA = new Color32(98, 66, 36, 255);
            Color32 woodB = new Color32(72, 46, 24, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 5f);
                    if (dist > 0.5f) { px[y * w + x] = default; continue; }
                    if (dist > -2.2f) { px[y * w + x] = outline; continue; }

                    float grain = Mathf.Sin(x * 0.7f + Mathf.Sin(y * 0.15f)) * 0.5f + 0.5f;
                    px[y * w + x] = LerpColor(woodB, woodA, grain);
                }
            }

            // Two brass rivets (top and bottom)
            DrawCircle(px, w, h, w * 0.5f, h - 11f, 4.2f, new Color32(238, 188, 76, 255), outline);
            DrawCircle(px, w, h, w * 0.5f, 11f, 4.2f, new Color32(238, 188, 76, 255), outline);

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildParchment(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(59, 36, 19, 255);
            Color32 centerCol = new Color32(244, 232, 208, 255);
            Color32 edgeCol = new Color32(218, 196, 158, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 4f);

                    // Small torn parchment nicks near corners (outside 9-slice center)
                    if ((Mathf.Abs(x - 13) < 2 && y > h - 5) ||
                        (Mathf.Abs(x - (w - 14)) < 2 && y < 5) ||
                        (Mathf.Abs(y - 14) < 2 && x > w - 5))
                    {
                        dist += 2.4f;
                    }

                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.1f) { px[y * w + x] = outline; continue; }

                    float edgeFactor = Mathf.Clamp01((-dist) / 14f);
                    float paperNoise = (Mathf.Sin(x * 0.37f) * Mathf.Cos(y * 0.41f)) * 0.03f;
                    Color32 col = LerpColor(edgeCol, centerCol, Mathf.Clamp01(edgeFactor + paperNoise));
                    px[y * w + x] = col;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildSlotNormal(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(58, 36, 19, 255);
            Color32 fill = new Color32(188, 162, 126, 255);
            Color32 innerShadow = new Color32(148, 122, 88, 255);
            Color32 innerRim = new Color32(210, 188, 154, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 8f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.2f) { px[y * w + x] = outline; continue; }

                    if (dist > -5.0f)
                    {
                        bool topOrLeft = (y > h - 8) || (x < 7);
                        px[y * w + x] = topOrLeft ? innerShadow : innerRim;
                        continue;
                    }

                    px[y * w + x] = fill;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildSlotSelectedGold(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 darkRim = new Color32(74, 44, 12, 255);
            Color32 goldOuter = new Color32(236, 174, 38, 255);
            Color32 goldBright = new Color32(255, 236, 132, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 9f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.0f) { px[y * w + x] = darkRim; continue; }
                    if (dist > -5.5f) { px[y * w + x] = goldBright; continue; }
                    if (dist > -8.0f) { px[y * w + x] = goldOuter; continue; }

                    px[y * w + x] = new Color32(255, 224, 120, 28);
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildKeycap(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(56, 35, 18, 255);
            Color32 skirt = new Color32(194, 174, 140, 255);
            Color32 topFace = new Color32(244, 234, 212, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 9f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.3f) { px[y * w + x] = outline; continue; }

                    if (y < 10)
                    {
                        px[y * w + x] = skirt;
                    }
                    else
                    {
                        px[y * w + x] = topFace;
                    }
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildCornerBracketTL(string path, int size)
        {
            Color32[] px = new Color32[size * size];
            Color32 outline = new Color32(52, 30, 12, 255);
            Color32 goldBase = new Color32(218, 162, 48, 255);
            Color32 goldLight = new Color32(248, 206, 98, 255);
            int armThickness = 14;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Top-left L shape (in Unity texture coords: y = size-1 is top, x = 0 is left)
                    int fromTop = (size - 1) - y;
                    bool inTopArm = fromTop < armThickness && x < size - 4 && (x + fromTop < size);
                    bool inLeftArm = x < armThickness && fromTop < size - 4 && (x + fromTop < size);

                    if (!inTopArm && !inLeftArm)
                    {
                        px[y * size + x] = default;
                        continue;
                    }

                    bool isBorder = x <= 1 || fromTop <= 1 ||
                                    (inTopArm && !inLeftArm && (fromTop >= armThickness - 2 || x + fromTop >= size - 2)) ||
                                    (inLeftArm && !inTopArm && (x >= armThickness - 2 || x + fromTop >= size - 2)) ||
                                    (inTopArm && inLeftArm && x >= armThickness - 2 && fromTop >= armThickness - 2);

                    if (isBorder)
                    {
                        px[y * size + x] = outline;
                    }
                    else
                    {
                        float sheen = Mathf.Clamp01(1f - (x + fromTop) / (float)size);
                        px[y * size + x] = LerpColor(goldBase, goldLight, sheen * 0.7f);
                    }
                }
            }

            // Rivets
            DrawCircle(px, size, size, 7f, size - 7f, 2.8f, goldLight, outline);
            DrawCircle(px, size, size, size - 14f, size - 7f, 2.3f, goldLight, outline);
            DrawCircle(px, size, size, 7f, 14f, 2.3f, goldLight, outline);

            return SaveSprite(path, size, size, px, Vector4.zero);
        }

        private static Sprite BuildCloseCircle(string path, int size)
        {
            Color32[] px = new Color32[size * size];
            Color32 outline = new Color32(48, 24, 12, 255);
            Color32 redMain = new Color32(202, 90, 58, 255);
            Color32 redHighlight = new Color32(226, 118, 84, 255);
            float c = (size - 1) * 0.5f;
            float r = size * 0.44f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d > r + 0.8f) { px[y * size + x] = default; continue; }
                    if (d > r - 2.6f) { px[y * size + x] = outline; continue; }

                    Color32 body = y > c ? LerpColor(redMain, redHighlight, (y - c) / r) : redMain;

                    // Draw 'X' in center
                    float dx = Mathf.Abs(x - c);
                    float dy = Mathf.Abs(y - c);
                    if (dx < r * 0.48f && dy < r * 0.48f && Mathf.Abs(dx - dy) < 3.0f)
                    {
                        body = outline;
                    }

                    px[y * size + x] = body;
                }
            }

            return SaveSprite(path, size, size, px, Vector4.zero);
        }

        private static Sprite BuildPill(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, h * 0.45f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -1.6f) { px[y * w + x] = new Color32(215, 215, 215, 255); continue; }
                    px[y * w + x] = new Color32(255, 255, 255, 255);
                }
            }
            return SaveSprite(path, w, h, px, border);
        }

        #endregion

        #region Illustrated Icon Builders

        private static Sprite BuildSunIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(118, 66, 14, 255);
            Color32 rayCol = new Color32(240, 162, 42, 255);
            Color32 faceOuter = new Color32(246, 188, 56, 255);
            Color32 faceInner = new Color32(255, 224, 98, 255);
            Vector2 center = new Vector2(s * 0.5f, s * 0.5f);

            // 10 triangular sun rays
            for (int i = 0; i < 10; i++)
            {
                float ang = i * Mathf.PI * 2f / 10f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                FillTriangle(px, s,
                    center + dir * 29f,
                    center + dir * 18f + perp * 5.2f,
                    center + dir * 18f - perp * 5.2f,
                    rayCol);
            }

            DrawGradientCircle(px, s, center, 18.5f, faceInner, faceOuter, outline, 2.0f);

            // Cute happy curved eyes & smile
            DrawArc(px, s, center + new Vector2(-6f, 2f), 3.2f, 20f, 160f, 1.8f, outline);
            DrawArc(px, s, center + new Vector2(6f, 2f), 3.2f, 20f, 160f, 1.8f, outline);
            DrawArc(px, s, center + new Vector2(0f, -1f), 5.2f, 205f, 335f, 1.9f, outline);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildMoonIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 54, 88, 255);
            Color32 moonCol = new Color32(246, 224, 138, 255);
            Vector2 c1 = new Vector2(s * 0.48f, s * 0.5f);
            Vector2 c2 = new Vector2(s * 0.62f, s * 0.56f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    if (Vector2.Distance(p, c1) < 20f && Vector2.Distance(p, c2) > 15.5f)
                    {
                        px[y * s + x] = moonCol;
                    }
                }
            }

            DrawCircle(px, s, s, 46f, 44f, 3.2f, new Color32(255, 242, 175, 255), outline);
            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildGoldCoinIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(92, 56, 12, 255);
            Color32 rimCol = new Color32(204, 146, 32, 255);
            Color32 faceOuter = new Color32(238, 186, 52, 255);
            Color32 faceInner = new Color32(255, 226, 106, 255);

            // 3D Coin rim offset slightly right
            DrawGradientCircle(px, s, new Vector2(34f, 31f), 21f, rimCol, rimCol, outline, 2f);
            DrawGradientCircle(px, s, new Vector2(30f, 33f), 21f, faceInner, faceOuter, outline, 2f);
            // Embossed inner ring + 'G' arc
            DrawArc(px, s, new Vector2(30f, 33f), 14f, 0f, 360f, 1.6f, rimCol);
            DrawArc(px, s, new Vector2(30f, 33f), 7.5f, 45f, 325f, 2.4f, rimCol);

            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildWaterDropIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(18, 78, 128, 255);
            Color32 deepBlue = new Color32(36, 142, 218, 255);
            Color32 lightBlue = new Color32(112, 204, 255, 255);

            Vector2 bottomCenter = new Vector2(32f, 24f);
            FillTriangle(px, s, new Vector2(32f, 54f), new Vector2(15f, 26f), new Vector2(49f, 26f), deepBlue);
            DrawGradientCircle(px, s, bottomCenter, 17f, lightBlue, deepBlue, deepBlue, 0f);
            // Specular highlight
            FillCapsule(px, s, new Vector2(24f, 31f), new Vector2(27f, 39f), 3.2f, new Color32(230, 250, 255, 255));

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildExclamationIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(68, 18, 14, 255);
            Color32 redFill = new Color32(198, 56, 46, 255);

            FillCapsule(px, s, new Vector2(32f, 26f), new Vector2(32f, 52f), 6.2f, redFill);
            // Tapered stem narrower at bottom
            DrawCircle(px, s, s, 32f, 13f, 5.8f, redFill, outline);
            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildBackpackIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 26, 12, 255);
            Color32 leatherMain = new Color32(154, 96, 52, 255);
            Color32 leatherLight = new Color32(182, 120, 68, 255);
            Color32 strapCol = new Color32(108, 64, 32, 255);
            Color32 buckleGold = new Color32(242, 194, 78, 255);

            // Top handle loop
            DrawArc(px, s, new Vector2(32f, 49f), 7f, 0f, 180f, 2.8f, strapCol);
            // Main pack body
            FillRoundedRect(px, s, 14, 10, 36, 38, 9f, leatherMain);
            // Top flap
            FillRoundedRect(px, s, 15, 31, 34, 18, 8f, leatherLight);
            // Front pocket
            FillRoundedRect(px, s, 19, 12, 26, 15, 5f, leatherLight);
            // Two vertical straps + gold buckles
            FillRoundedRect(px, s, 21, 18, 5, 28, 2f, strapCol);
            FillRoundedRect(px, s, 38, 18, 5, 28, 2f, strapCol);
            FillRoundedRect(px, s, 20, 27, 7, 6, 1.5f, buckleGold);
            FillRoundedRect(px, s, 37, 27, 7, 6, 1.5f, buckleGold);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildPickaxeIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 26, 14, 255);
            Color32 wood = new Color32(148, 96, 52, 255);
            Color32 steel = new Color32(168, 176, 186, 255);
            Color32 steelEdge = new Color32(216, 224, 232, 255);

            // Diagonal handle bottom-left to top-right
            FillCapsule(px, s, new Vector2(12f, 12f), new Vector2(44f, 44f), 3.6f, wood);
            // Curved pickaxe head
            FillCapsule(px, s, new Vector2(26f, 52f), new Vector2(42f, 42f), 4.2f, steel);
            FillCapsule(px, s, new Vector2(42f, 42f), new Vector2(53f, 26f), 4.0f, steel);
            FillCapsule(px, s, new Vector2(28f, 52f), new Vector2(52f, 28f), 1.6f, steelEdge);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildWateringCanIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 48, 56, 255);
            Color32 tinBody = new Color32(156, 168, 178, 255);
            Color32 tinLight = new Color32(196, 208, 218, 255);

            // Spout on left
            FillCapsule(px, s, new Vector2(25f, 22f), new Vector2(11f, 38f), 3.2f, tinBody);
            DrawCircle(px, s, s, 10f, 40f, 4.8f, tinLight, outline);
            // Rear/top handle arc
            DrawArc(px, s, new Vector2(42f, 32f), 11f, -60f, 155f, 3.0f, tinBody);
            // Can cylinder body
            FillRoundedRect(px, s, 22, 14, 24, 24, 5f, tinBody);
            FillRoundedRect(px, s, 25, 18, 8, 16, 3f, tinLight);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildHoeIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 26, 14, 255);
            Color32 wood = new Color32(148, 96, 52, 255);
            Color32 steel = new Color32(162, 170, 180, 255);

            FillCapsule(px, s, new Vector2(12f, 12f), new Vector2(45f, 45f), 3.6f, wood);
            FillCapsule(px, s, new Vector2(43f, 45f), new Vector2(53f, 32f), 4.2f, steel);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildAxeIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 26, 14, 255);
            Color32 wood = new Color32(146, 92, 48, 255);
            Color32 steel = new Color32(158, 166, 178, 255);
            Color32 bladeEdge = new Color32(222, 230, 238, 255);

            FillCapsule(px, s, new Vector2(12f, 12f), new Vector2(44f, 46f), 3.8f, wood);
            FillTriangle(px, s, new Vector2(36f, 44f), new Vector2(54f, 38f), new Vector2(46f, 24f), steel);
            FillCapsule(px, s, new Vector2(53f, 37f), new Vector2(46f, 25f), 2.2f, bladeEdge);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildScytheIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 26, 14, 255);
            Color32 wood = new Color32(148, 96, 52, 255);
            Color32 steel = new Color32(182, 192, 202, 255);

            FillCapsule(px, s, new Vector2(14f, 11f), new Vector2(36f, 50f), 3.4f, wood);
            FillCapsule(px, s, new Vector2(35f, 49f), new Vector2(52f, 40f), 3.6f, steel);
            FillCapsule(px, s, new Vector2(52f, 40f), new Vector2(55f, 25f), 2.5f, steel);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildSeedBagIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(52, 34, 16, 255);
            Color32 burlap = new Color32(188, 152, 92, 255);
            Color32 patch = new Color32(236, 214, 156, 255);
            Color32 leafGreen = new Color32(96, 148, 58, 255);

            // Sack body + tied neck
            FillRoundedRect(px, s, 16, 11, 32, 30, 9f, burlap);
            FillRoundedRect(px, s, 21, 38, 22, 12, 4f, burlap);
            FillCapsule(px, s, new Vector2(21f, 39f), new Vector2(43f, 39f), 2.2f, new Color32(132, 96, 48, 255));
            // Emblem circle + green leaf
            DrawCircle(px, s, s, 32f, 24f, 8.5f, patch, outline);
            FillCapsule(px, s, new Vector2(29f, 21f), new Vector2(35f, 27f), 3.0f, leafGreen);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildLooseSeedsIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(52, 32, 16, 255);
            Color32 seedBrown = new Color32(168, 112, 62, 255);
            Color32 seedGreen = new Color32(124, 168, 74, 255);

            FillCapsule(px, s, new Vector2(20f, 24f), new Vector2(25f, 32f), 4.8f, seedBrown);
            FillCapsule(px, s, new Vector2(36f, 20f), new Vector2(42f, 27f), 4.8f, seedBrown);
            FillCapsule(px, s, new Vector2(30f, 36f), new Vector2(36f, 44f), 4.6f, seedGreen);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildSproutSeedIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 34, 16, 255);
            Color32 pouchGreen = new Color32(144, 188, 78, 255);
            Color32 seedCream = new Color32(226, 194, 128, 255);

            FillRoundedRect(px, s, 16, 20, 22, 24, 7f, pouchGreen);
            FillCapsule(px, s, new Vector2(34f, 16f), new Vector2(45f, 23f), 5.0f, seedCream);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildWheatIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(68, 42, 14, 255);
            Color32 stalkGold = new Color32(226, 178, 68, 255);
            Color32 grainBright = new Color32(248, 208, 96, 255);
            Color32 tieGreen = new Color32(94, 142, 58, 255);

            // Lower stems + upper wheat heads running diagonal
            FillCapsule(px, s, new Vector2(14f, 13f), new Vector2(46f, 46f), 4.5f, stalkGold);
            FillCapsule(px, s, new Vector2(18f, 11f), new Vector2(49f, 40f), 3.8f, stalkGold);
            FillCapsule(px, s, new Vector2(11f, 18f), new Vector2(40f, 49f), 3.8f, stalkGold);

            // Individual golden wheat kernels at top-right
            for (int i = 0; i < 5; i++)
            {
                float t = i * 4.5f;
                DrawCircle(px, s, s, 32f + t, 36f + t * 0.6f, 3.6f, grainBright, outline);
                DrawCircle(px, s, s, 36f + t * 0.6f, 30f + t, 3.6f, grainBright, outline);
            }

            // Green ribbon tie near bottom-left
            FillCapsule(px, s, new Vector2(20f, 26f), new Vector2(27f, 19f), 2.8f, tieGreen);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildCarrotIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(58, 30, 12, 255);
            Color32 carrotOrange = new Color32(236, 122, 42, 255);
            Color32 leafGreen = new Color32(78, 158, 62, 255);

            // Green leafy plumes at top-right
            FillCapsule(px, s, new Vector2(40f, 40f), new Vector2(51f, 50f), 3.4f, leafGreen);
            FillCapsule(px, s, new Vector2(40f, 40f), new Vector2(44f, 53f), 3.0f, leafGreen);
            FillCapsule(px, s, new Vector2(40f, 40f), new Vector2(53f, 43f), 3.0f, leafGreen);

            // Tapered orange root pointing bottom-left
            FillTriangle(px, s, new Vector2(12f, 12f), new Vector2(36f, 45f), new Vector2(45f, 36f), carrotOrange);
            DrawCircle(px, s, s, 39f, 39f, 6.2f, carrotOrange, carrotOrange);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        #endregion

        #region Drawing Primitives & Import Helper

        private static float SdfRoundedBox(float x, float y, float w, float h, float r)
        {
            Vector2 p = new Vector2(x - (w - 1) * 0.5f, y - (h - 1) * 0.5f);
            Vector2 b = new Vector2(w * 0.5f - r - 1f, h * 0.5f - r - 1f);
            Vector2 q = new Vector2(Mathf.Abs(p.x) - b.x, Mathf.Abs(p.y) - b.y);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        private static void FillRoundedRect(Color32[] px, int s, int rx, int ry, int rw, int rh, float radius, Color32 col)
        {
            for (int y = Mathf.Max(0, ry); y < Mathf.Min(s, ry + rh); y++)
            {
                for (int x = Mathf.Max(0, rx); x < Mathf.Min(s, rx + rw); x++)
                {
                    if (SdfRoundedBox(x - rx, y - ry, rw, rh, radius) <= 0f)
                    {
                        px[y * s + x] = col;
                    }
                }
            }
        }

        private static void DrawCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 fill, Color32 border)
        {
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - r - 2)); y <= Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 2)); y++)
            {
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - r - 2)); x <= Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 2)); x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d <= r - 1.3f) px[y * w + x] = fill;
                    else if (d <= r) px[y * w + x] = border;
                }
            }
        }

        private static void DrawGradientCircle(Color32[] px, int s, Vector2 c, float r, Color32 inner, Color32 outer, Color32 border, float borderWidth)
        {
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d > r) continue;
                    if (borderWidth > 0f && d >= r - borderWidth)
                    {
                        px[y * s + x] = border;
                    }
                    else
                    {
                        px[y * s + x] = LerpColor(inner, outer, Mathf.Clamp01(d / r));
                    }
                }
            }
        }

        private static void FillCapsule(Color32[] px, int s, Vector2 a, Vector2 b, float radius, Color32 col)
        {
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                    Vector2 proj = a + ab * t;
                    if (Vector2.Distance(p, proj) <= radius)
                    {
                        px[y * s + x] = col;
                    }
                }
            }
        }

        private static void FillTriangle(Color32[] px, int s, Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float d1 = Sign(p, a, b);
                    float d2 = Sign(p, b, c);
                    float d3 = Sign(p, c, a);
                    bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
                    bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);
                    if (!(hasNeg && hasPos))
                    {
                        px[y * s + x] = col;
                    }
                }
            }
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static void DrawArc(Color32[] px, int s, Vector2 center, float radius, float startDeg, float endDeg, float thickness, Color32 col)
        {
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 d = new Vector2(x, y) - center;
                    float dist = d.magnitude;
                    if (Mathf.Abs(dist - radius) > thickness) continue;

                    float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;

                    float sDeg = (startDeg % 360f + 360f) % 360f;
                    float eDeg = (endDeg % 360f + 360f) % 360f;
                    if (endDeg - startDeg >= 359f ||
                        (sDeg <= eDeg ? (ang >= sDeg && ang <= eDeg) : (ang >= sDeg || ang <= eDeg)))
                    {
                        px[y * s + x] = col;
                    }
                }
            }
        }

        private static void ApplyOutlinePass(Color32[] px, int s, Color32 outline)
        {
            Color32[] copy = (Color32[])px.Clone();
            for (int y = 1; y < s - 1; y++)
            {
                for (int x = 1; x < s - 1; x++)
                {
                    if (copy[y * s + x].a > 128) continue;

                    bool neighborFilled =
                        copy[(y + 1) * s + x].a > 128 ||
                        copy[(y - 1) * s + x].a > 128 ||
                        copy[y * s + (x + 1)].a > 128 ||
                        copy[y * s + (x - 1)].a > 128 ||
                        copy[(y + 1) * s + (x + 1)].a > 128 ||
                        copy[(y + 1) * s + (x - 1)].a > 128 ||
                        copy[(y - 1) * s + (x + 1)].a > 128 ||
                        copy[(y - 1) * s + (x - 1)].a > 128;

                    if (neighborFilled)
                    {
                        px[y * s + x] = outline;
                    }
                }
            }
        }

        private static Color32 LerpColor(Color32 a, Color32 b, float t)
        {
            return Color32.Lerp(a, b, Mathf.Clamp01(t));
        }

        private static Sprite SaveSprite(string assetPath, int w, int h, Color32[] pixels, Vector4 border)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = border;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        #endregion
    }
}
#endif
