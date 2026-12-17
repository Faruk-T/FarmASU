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

            // Settings UI Art & Icons
            public Sprite TabActiveParchment;
            public Sprite TabInactiveTan;
            public Sprite SliderTrack;
            public Sprite SliderFillGold;
            public Sprite SliderKnob;
            public Sprite DarkKeycap;
            public Sprite ParchmentFlourishTL;
            public Sprite GearIcon;
            public Sprite MusicNoteIcon;
            public Sprite SpeakerIcon;
            public Sprite AmbientTreeIcon;
            public Sprite MouseIcon;
            public Sprite ArrowLeftIcon;
            public Sprite ArrowDownIcon;
            public Sprite CheckmarkGreenIcon;

            // Pause UI Art & Icons
            public Sprite PauseCircleButton;
            public Sprite HourglassIcon;
            public Sprite FloppyDiskIcon;

            // Sleep Summary UI Icons
            public Sprite MoonCloudIcon;
            public Sprite MoonFlourishIcon;
            public Sprite CropGrowthIcon;
            public Sprite ShoppingBagIcon;

            // Keybindings Modal Icon
            public Sprite GamepadIcon;

            // Crafting UI Icons & Badges
            public Sprite HammerWrenchIcon;
            public Sprite CircleCheckBadge;
            public Sprite CircleCrossBadge;
            public Sprite FlourIcon;
            public Sprite FenceIcon;
            public Sprite BreadIcon;
            public Sprite StonePathIcon;
            public Sprite ChestIcon;
            public Sprite FertilizerIcon;
            public Sprite WoodLogIcon;
            public Sprite StoneRockIcon;

            // Build Menu Structure Icons
            public Sprite BarnIcon;
            public Sprite HouseUpgradeIcon;
            public Sprite WellIcon;
            public Sprite ScarecrowIcon;

            // Shop UI Item Icons
            public Sprite ShopTomatoSeedIcon;
            public Sprite ShopMilkIcon;
            public Sprite ShopWoolIcon;
            public Sprite ShopStrawberryIcon;

            // Bottom-Left Compact Controls Bar Icons
            public Sprite HandIcon;
            public Sprite HammerIcon;

            // Main Menu Assets
            public Sprite MainMenuLogo;
            public Sprite MainMenuBackdrop;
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
                HoeIcon = LoadOrImportExistingSprite($"{IconsDir}/Item_Hoe.png") ?? BuildHoeIcon($"{IconsDir}/Item_Hoe.png", 64),
                AxeIcon = LoadOrImportExistingSprite($"{IconsDir}/Item_Axe.png") ?? BuildAxeIcon($"{IconsDir}/Item_Axe.png", 64),
                ScytheIcon = LoadOrImportExistingSprite($"{IconsDir}/Item_Scythe.png") ?? BuildScytheIcon($"{IconsDir}/Item_Scythe.png", 64),
                SeedBagIcon = BuildSeedBagIcon($"{IconsDir}/Item_SeedBag.png", 64),
                LooseSeedsIcon = BuildLooseSeedsIcon($"{IconsDir}/Item_SeedsLoose.png", 64),
                SproutSeedIcon = BuildSproutSeedIcon($"{IconsDir}/Item_SproutSeed.png", 64),
                WheatIcon = BuildWheatIcon($"{IconsDir}/Item_Wheat.png", 64),
                CarrotIcon = BuildCarrotIcon($"{IconsDir}/Item_Carrot.png", 64),

                TabActiveParchment = BuildTabActiveParchment($"{RusticDir}/TabActiveParchment_9Slice.png", 84, 56, new Vector4(16, 4, 16, 16)),
                TabInactiveTan = BuildTabInactiveTan($"{RusticDir}/TabInactiveTan_9Slice.png", 84, 52, new Vector4(16, 6, 16, 16)),
                SliderTrack = BuildSliderTrack($"{RusticDir}/SliderTrack_9Slice.png", 64, 26, new Vector4(12, 8, 12, 8)),
                SliderFillGold = BuildSliderFillGold($"{RusticDir}/SliderFillGold_9Slice.png", 64, 26, new Vector4(10, 8, 10, 8)),
                SliderKnob = BuildSliderKnob($"{RusticDir}/SliderKnob_9Slice.png", 36, 48, new Vector4(10, 12, 10, 12)),
                DarkKeycap = BuildDarkKeycap($"{RusticDir}/DarkKeycap_9Slice.png", 64, 56, new Vector4(14, 14, 14, 14)),
                ParchmentFlourishTL = BuildParchmentFlourishTL($"{RusticDir}/ParchmentFlourish_TL.png", 56),
                GearIcon = BuildGearIcon($"{IconsDir}/UI_Gear.png", 64),
                MusicNoteIcon = BuildMusicNoteIcon($"{IconsDir}/UI_MusicNote.png", 64),
                SpeakerIcon = BuildSpeakerIcon($"{IconsDir}/UI_Speaker.png", 64),
                AmbientTreeIcon = BuildAmbientTreeIcon($"{IconsDir}/UI_AmbientTree.png", 64),
                MouseIcon = BuildMouseIcon($"{IconsDir}/UI_Mouse.png", 64),
                ArrowLeftIcon = BuildArrowLeftIcon($"{IconsDir}/UI_ArrowLeft.png", 36),
                ArrowDownIcon = BuildArrowDownIcon($"{IconsDir}/UI_ArrowDown.png", 36),
                CheckmarkGreenIcon = BuildCheckmarkGreenIcon($"{IconsDir}/UI_CheckmarkGreen.png", 56),

                PauseCircleButton = BuildPauseCircleButton($"{RusticDir}/PauseCircleButton.png", 96),
                HourglassIcon = BuildHourglassIcon($"{IconsDir}/UI_Hourglass.png", 64),
                FloppyDiskIcon = BuildFloppyDiskIcon($"{IconsDir}/UI_FloppyDisk.png", 64),

                MoonCloudIcon = BuildMoonCloudIcon($"{IconsDir}/UI_MoonCloud.png", 64),
                MoonFlourishIcon = BuildMoonFlourishIcon($"{RusticDir}/MoonFlourish_Corner.png", 56),
                CropGrowthIcon = BuildCropGrowthIcon($"{IconsDir}/UI_CropGrowth.png", 64),
                ShoppingBagIcon = BuildShoppingBagIcon($"{IconsDir}/UI_ShoppingBag.png", 64),
                GamepadIcon = BuildGamepadIcon($"{IconsDir}/UI_Gamepad.png", 64),

                HammerWrenchIcon = BuildHammerWrenchIcon($"{IconsDir}/UI_HammerWrench.png", 64),
                CircleCheckBadge = BuildCircleBadge($"{IconsDir}/UI_CircleCheck.png", 48, isCheck: true),
                CircleCrossBadge = BuildCircleBadge($"{IconsDir}/UI_CircleCross.png", 48, isCheck: false),
                FlourIcon = BuildFlourIcon($"{IconsDir}/Item_Flour.png", 64),
                FenceIcon = BuildFenceIcon($"{IconsDir}/Item_Fence.png", 64),
                BreadIcon = BuildBreadIcon($"{IconsDir}/Item_Bread.png", 64),
                StonePathIcon = BuildStonePathIcon($"{IconsDir}/Item_StonePath.png", 64),
                ChestIcon = BuildChestIcon($"{IconsDir}/Item_Chest.png", 64),
                FertilizerIcon = BuildFertilizerIcon($"{IconsDir}/Item_Fertilizer.png", 64),
                WoodLogIcon = BuildWoodLogIcon($"{IconsDir}/Item_WoodLog.png", 64),
                StoneRockIcon = BuildStoneRockIcon($"{IconsDir}/Item_StoneRock.png", 64),

                BarnIcon = LoadOrImportExistingSprite($"{IconsDir}/Build_Barn.png") ?? BuildBarnIcon($"{IconsDir}/Build_Barn.png", 128),
                HouseUpgradeIcon = LoadOrImportExistingSprite($"{IconsDir}/Build_House.png") ?? BuildHouseUpgradeIcon($"{IconsDir}/Build_House.png", 128),
                WellIcon = LoadOrImportExistingSprite($"{IconsDir}/Build_Well.png") ?? BuildWellIcon($"{IconsDir}/Build_Well.png", 128),
                ScarecrowIcon = LoadOrImportExistingSprite($"{IconsDir}/Build_Scarecrow.png") ?? BuildScarecrowIcon($"{IconsDir}/Build_Scarecrow.png", 128),

                ShopTomatoSeedIcon = LoadOrImportExistingSprite($"{IconsDir}/Shop_TomatoSeed.png"),
                ShopMilkIcon = LoadOrImportExistingSprite($"{IconsDir}/Shop_Milk.png"),
                ShopWoolIcon = LoadOrImportExistingSprite($"{IconsDir}/Shop_Wool.png"),
                ShopStrawberryIcon = LoadOrImportExistingSprite($"{IconsDir}/Shop_Strawberry.png"),

                HandIcon = BuildHandIcon($"{IconsDir}/UI_Hand.png", 64),
                HammerIcon = BuildHammerIcon($"{IconsDir}/UI_Hammer.png", 64),

                MainMenuLogo = LoadOrImportExistingSprite("Assets/Art/UI/MainMenu_ValleyOfLegacy_Logo.png"),
                MainMenuBackdrop = LoadOrImportExistingSprite("Assets/Art/UI/MainMenu_Backdrop.png")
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

        private static Sprite BuildTabActiveParchment(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 darkRim = new Color32(74, 44, 14, 255);
            Color32 goldOuter = new Color32(236, 178, 44, 255);
            Color32 goldBright = new Color32(255, 232, 126, 255);
            Color32 parchment = new Color32(244, 232, 208, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y + 12, w, h + 12, 10f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }

                    if (y < 4 && x > 5 && x < w - 6)
                    {
                        px[y * w + x] = parchment;
                        continue;
                    }

                    if (dist > -1.8f) { px[y * w + x] = darkRim; continue; }
                    if (dist > -4.6f) { px[y * w + x] = goldBright; continue; }
                    if (dist > -6.6f) { px[y * w + x] = goldOuter; continue; }
                    px[y * w + x] = parchment;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildTabInactiveTan(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(52, 31, 14, 255);
            Color32 tanTop = new Color32(182, 152, 114, 255);
            Color32 tanBottom = new Color32(150, 122, 88, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y + 10, w, h + 10, 9f);
                    if ((Mathf.Abs(y - 26) < 2 && (x < 4 || x > w - 5))) dist += 2.0f;

                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.2f) { px[y * w + x] = outline; continue; }

                    px[y * w + x] = LerpColor(tanBottom, tanTop, y / (float)h);
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildSliderTrack(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(62, 38, 18, 255);
            Color32 trackFill = new Color32(162, 134, 98, 255);
            Color32 topShadow = new Color32(134, 108, 76, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, h * 0.45f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.2f) { px[y * w + x] = outline; continue; }
                    px[y * w + x] = y > h * 0.6f ? topShadow : trackFill;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildSliderFillGold(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(72, 44, 16, 255);
            Color32 goldTop = new Color32(238, 196, 102, 255);
            Color32 goldBot = new Color32(214, 160, 62, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, h * 0.45f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.0f) { px[y * w + x] = outline; continue; }
                    px[y * w + x] = LerpColor(goldBot, goldTop, y / (float)h);
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildSliderKnob(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(58, 36, 18, 255);
            Color32 knobTop = new Color32(226, 204, 166, 255);
            Color32 knobMid = new Color32(198, 172, 132, 255);
            Color32 knobSkirt = new Color32(158, 132, 96, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 9f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.3f) { px[y * w + x] = outline; continue; }
                    if (y < 8) px[y * w + x] = knobSkirt;
                    else if (y > h - 8) px[y * w + x] = knobTop;
                    else px[y * w + x] = knobMid;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildDarkKeycap(string path, int w, int h, Vector4 border)
        {
            Color32[] px = new Color32[w * h];
            Color32 outline = new Color32(38, 21, 9, 255);
            Color32 skirt = new Color32(74, 48, 26, 255);
            Color32 topFace = new Color32(110, 78, 46, 255);
            Color32 rimLight = new Color32(138, 102, 64, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dist = SdfRoundedBox(x, y, w, h, 9f);
                    if (dist > 0.6f) { px[y * w + x] = default; continue; }
                    if (dist > -2.3f) { px[y * w + x] = outline; continue; }
                    if (y < 9) px[y * w + x] = skirt;
                    else if (y > h - 7) px[y * w + x] = rimLight;
                    else px[y * w + x] = topFace;
                }
            }

            return SaveSprite(path, w, h, px, border);
        }

        private static Sprite BuildParchmentFlourishTL(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 ink = new Color32(174, 148, 110, 210);

            FillCapsule(px, s, new Vector2(8f, s - 8f), new Vector2(22f, s - 22f), 1.8f, ink);
            FillCapsule(px, s, new Vector2(8f, s - 8f), new Vector2(26f, s - 12f), 1.4f, ink);
            FillCapsule(px, s, new Vector2(8f, s - 8f), new Vector2(12f, s - 26f), 1.4f, ink);
            DrawArc(px, s, new Vector2(28f, s - 16f), 8f, 90f, 260f, 1.2f, ink);
            DrawArc(px, s, new Vector2(16f, s - 28f), 8f, 190f, 360f, 1.2f, ink);

            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildGearIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(54, 30, 12, 255);
            Color32 gearGold = new Color32(218, 160, 74, 255);
            Color32 gearLight = new Color32(242, 192, 108, 255);
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                FillCapsule(px, s, c + dir * 13f, c + dir * 24f, 4.8f, gearGold);
            }

            DrawGradientCircle(px, s, c, 19f, gearLight, gearGold, gearGold, 0f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    if (Vector2.Distance(new Vector2(x, y), c) < 7.5f)
                    {
                        px[y * s + x] = default;
                    }
                }
            }

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildMusicNoteIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(62, 36, 14, 255);
            Color32 gold = new Color32(226, 170, 76, 255);

            DrawCircle(px, s, s, 18f, 16f, 7.5f, gold, gold);
            DrawCircle(px, s, s, 40f, 20f, 7.5f, gold, gold);
            FillCapsule(px, s, new Vector2(23f, 17f), new Vector2(23f, 46f), 2.8f, gold);
            FillCapsule(px, s, new Vector2(45f, 21f), new Vector2(45f, 51f), 2.8f, gold);
            FillCapsule(px, s, new Vector2(23f, 46f), new Vector2(45f, 51f), 4.0f, gold);
            FillCapsule(px, s, new Vector2(23f, 38f), new Vector2(45f, 43f), 2.4f, gold);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildSpeakerIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(62, 36, 14, 255);
            Color32 gold = new Color32(226, 170, 76, 255);
            Color32 goldLight = new Color32(246, 198, 108, 255);

            FillRoundedRect(px, s, 10, 23, 12, 18, 3f, gold);
            FillTriangle(px, s, new Vector2(18f, 32f), new Vector2(36f, 50f), new Vector2(36f, 14f), goldLight);
            DrawArc(px, s, new Vector2(34f, 32f), 11f, -45f, 45f, 2.2f, gold);
            DrawArc(px, s, new Vector2(34f, 32f), 18f, -48f, 48f, 2.2f, gold);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildAmbientTreeIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 32, 16, 255);
            Color32 trunk = new Color32(138, 88, 44, 255);
            Color32 pineDark = new Color32(72, 138, 56, 255);
            Color32 pineLight = new Color32(102, 172, 74, 255);
            Color32 windBlue = new Color32(168, 212, 224, 255);

            FillRoundedRect(px, s, 21, 10, 8, 12, 2f, trunk);
            FillTriangle(px, s, new Vector2(25f, 42f), new Vector2(9f, 19f), new Vector2(41f, 19f), pineDark);
            FillTriangle(px, s, new Vector2(25f, 54f), new Vector2(12f, 32f), new Vector2(38f, 32f), pineLight);

            FillCapsule(px, s, new Vector2(34f, 34f), new Vector2(52f, 34f), 2.0f, windBlue);
            DrawArc(px, s, new Vector2(52f, 38f), 4f, -90f, 150f, 1.8f, windBlue);
            FillCapsule(px, s, new Vector2(32f, 25f), new Vector2(49f, 25f), 2.0f, windBlue);
            DrawArc(px, s, new Vector2(49f, 21f), 4f, -150f, 90f, 1.8f, windBlue);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildMouseIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(58, 34, 14, 255);
            Color32 bodyTan = new Color32(204, 162, 104, 255);
            Color32 leftBtnDark = new Color32(142, 98, 52, 255);

            FillRoundedRect(px, s, 17, 9, 30, 46, 14f, bodyTan);

            for (int y = 34; y < 54; y++)
            {
                for (int x = 18; x < 32; x++)
                {
                    if (px[y * s + x].a > 128)
                    {
                        px[y * s + x] = leftBtnDark;
                    }
                }
            }

            FillCapsule(px, s, new Vector2(18f, 34f), new Vector2(46f, 34f), 1.3f, outline);
            FillCapsule(px, s, new Vector2(32f, 34f), new Vector2(32f, 53f), 1.3f, outline);
            FillCapsule(px, s, new Vector2(32f, 39f), new Vector2(32f, 46f), 2.4f, outline);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildArrowLeftIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 26, 10, 255);
            Color32 gold = new Color32(232, 182, 92, 255);

            FillTriangle(px, s, new Vector2(9f, s * 0.5f), new Vector2(26f, s - 8f), new Vector2(26f, 8f), gold);
            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildArrowDownIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 26, 10, 255);
            Color32 gold = new Color32(232, 182, 92, 255);

            FillTriangle(px, s, new Vector2(s * 0.5f, 9f), new Vector2(7f, s - 10f), new Vector2(s - 7f, s - 10f), gold);
            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildCheckmarkGreenIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(34, 62, 18, 255);
            Color32 greenMain = new Color32(104, 188, 62, 255);
            Color32 greenBright = new Color32(142, 224, 88, 255);

            FillCapsule(px, s, new Vector2(11f, 26f), new Vector2(24f, 13f), 5.2f, greenMain);
            FillCapsule(px, s, new Vector2(24f, 13f), new Vector2(47f, 43f), 5.2f, greenBright);
            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildPauseCircleButton(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(41, 23, 10, 255);
            Color32 woodDark = new Color32(72, 46, 25, 255);
            Color32 woodLight = new Color32(108, 74, 42, 255);
            Color32 parchmentInner = new Color32(244, 232, 208, 255);
            Color32 parchmentRim = new Color32(218, 196, 158, 255);
            Color32 barFill = new Color32(94, 62, 34, 255);

            Vector2 c = new Vector2((s - 1) * 0.5f, (s - 1) * 0.5f);
            float outerR = s * 0.48f;
            float innerR = s * 0.34f;

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    if (d > outerR) { px[y * s + x] = default; continue; }

                    if (d >= outerR - 2.8f || (d <= innerR + 2.4f && d >= innerR - 1.8f))
                    {
                        px[y * s + x] = outline;
                        continue;
                    }

                    if (d > innerR)
                    {
                        float grain = Mathf.Sin(d * 0.9f + Mathf.Atan2(y - c.y, x - c.x) * 2.5f) * 0.5f + 0.5f;
                        px[y * s + x] = LerpColor(woodDark, woodLight, grain);
                    }
                    else
                    {
                        float rimFactor = Mathf.Clamp01((innerR - d) / 10f);
                        px[y * s + x] = LerpColor(parchmentRim, parchmentInner, rimFactor);
                    }
                }
            }

            // Two vertical pause bars ('II') with crisp dark outlines
            int barW = Mathf.RoundToInt(s * 0.11f);
            int barH = Mathf.RoundToInt(s * 0.34f);
            int gap = Mathf.RoundToInt(s * 0.09f);
            int barY = Mathf.RoundToInt(c.y - barH * 0.5f);
            int leftX = Mathf.RoundToInt(c.x - gap * 0.5f - barW);
            int rightX = Mathf.RoundToInt(c.x + gap * 0.5f);

            DrawOutlinedBar(px, s, leftX, barY, barW, barH, barFill, outline);
            DrawOutlinedBar(px, s, rightX, barY, barW, barH, barFill, outline);

            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static void DrawOutlinedBar(Color32[] px, int s, int rx, int ry, int rw, int rh, Color32 fill, Color32 border)
        {
            for (int y = ry; y < ry + rh; y++)
            {
                for (int x = rx; x < rx + rw; x++)
                {
                    if (x < 0 || x >= s || y < 0 || y >= s) continue;
                    bool isBorder = (x <= rx + 1 || x >= rx + rw - 2 || y <= ry + 1 || y >= ry + rh - 2);
                    px[y * s + x] = isBorder ? border : fill;
                }
            }
        }

        private static Sprite BuildHourglassIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 28, 12, 255);
            Color32 woodCap = new Color32(142, 92, 48, 255);
            Color32 glassTint = new Color32(218, 234, 240, 255);
            Color32 sandGold = new Color32(236, 192, 102, 255);

            // Glass bulbs
            FillTriangle(px, s, new Vector2(18f, 48f), new Vector2(46f, 48f), new Vector2(32f, 32f), glassTint);
            FillTriangle(px, s, new Vector2(18f, 16f), new Vector2(46f, 16f), new Vector2(32f, 32f), glassTint);
            // Sand inside bulbs
            FillTriangle(px, s, new Vector2(23f, 41f), new Vector2(41f, 41f), new Vector2(32f, 32f), sandGold);
            FillTriangle(px, s, new Vector2(21f, 16f), new Vector2(43f, 16f), new Vector2(32f, 25f), sandGold);
            // Wooden top & bottom caps + side posts
            FillRoundedRect(px, s, 16, 48, 32, 7, 2f, woodCap);
            FillRoundedRect(px, s, 16, 9, 32, 7, 2f, woodCap);
            FillCapsule(px, s, new Vector2(20f, 14f), new Vector2(20f, 50f), 1.8f, woodCap);
            FillCapsule(px, s, new Vector2(44f, 14f), new Vector2(44f, 50f), 1.8f, woodCap);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildFloppyDiskIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 28, 12, 255);
            Color32 bodyCream = new Color32(232, 214, 178, 255);
            Color32 shutterDark = new Color32(98, 66, 36, 255);
            Color32 labelTan = new Color32(246, 238, 218, 255);

            FillRoundedRect(px, s, 12, 12, 40, 40, 4f, bodyCream);
            FillRoundedRect(px, s, 21, 36, 22, 15, 2f, shutterDark);
            FillRoundedRect(px, s, 18, 14, 28, 17, 2f, labelTan);
            // Small notch in metal shutter
            FillRoundedRect(px, s, 35, 39, 5, 9, 1f, bodyCream);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildMoonCloudIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(52, 34, 16, 255);
            Color32 moonGold = new Color32(248, 224, 134, 255);
            Color32 cloudBlue = new Color32(204, 224, 240, 255);
            Vector2 c1 = new Vector2(34f, 34f);
            Vector2 c2 = new Vector2(44f, 39f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    if (Vector2.Distance(p, c1) < 19f && Vector2.Distance(p, c2) > 15f)
                    {
                        px[y * s + x] = moonGold;
                    }
                }
            }

            // Little stars
            DrawCircle(px, s, s, 45f, 44f, 2.6f, moonGold, moonGold);
            DrawCircle(px, s, s, 50f, 30f, 2.2f, moonGold, moonGold);

            // Soft cloud at bottom-left of moon
            DrawCircle(px, s, s, 21f, 18f, 6.5f, cloudBlue, cloudBlue);
            DrawCircle(px, s, s, 28f, 20f, 7.5f, cloudBlue, cloudBlue);
            DrawCircle(px, s, s, 35f, 18f, 6.0f, cloudBlue, cloudBlue);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildMoonFlourishIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 ink = new Color32(142, 114, 78, 215);
            Vector2 c1 = new Vector2(24f, 30f);
            Vector2 c2 = new Vector2(31f, 33f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    if (Vector2.Distance(p, c1) < 13f && Vector2.Distance(p, c2) > 10.5f)
                    {
                        px[y * s + x] = ink;
                    }
                }
            }

            DrawCircle(px, s, s, 35f, 40f, 2.2f, ink, ink);
            DrawCircle(px, s, s, 40f, 31f, 1.8f, ink, ink);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildCropGrowthIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 30, 16, 255);
            Color32 soilBrown = new Color32(118, 78, 44, 255);
            Color32 tinBody = new Color32(156, 168, 178, 255);
            Color32 leafGreen = new Color32(86, 162, 64, 255);

            // Soil mound at bottom
            FillRoundedRect(px, s, 12, 10, 40, 10, 4f, soilBrown);
            // Green sprout on right
            FillCapsule(px, s, new Vector2(40f, 18f), new Vector2(40f, 28f), 2.2f, leafGreen);
            FillCapsule(px, s, new Vector2(40f, 27f), new Vector2(48f, 31f), 2.8f, leafGreen);
            FillCapsule(px, s, new Vector2(40f, 27f), new Vector2(33f, 31f), 2.6f, leafGreen);

            // Tilted watering can above-left
            FillRoundedRect(px, s, 14, 31, 18, 17, 4f, tinBody);
            FillCapsule(px, s, new Vector2(31f, 36f), new Vector2(41f, 30f), 2.4f, tinBody);
            DrawArc(px, s, new Vector2(15f, 41f), 7f, 95f, 265f, 2.2f, tinBody);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildShoppingBagIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(58, 28, 18, 255);
            Color32 bagRed = new Color32(198, 92, 74, 255);
            Color32 bagDark = new Color32(162, 68, 54, 255);
            Color32 seedCream = new Color32(238, 212, 158, 255);

            // Top handle loop
            DrawArc(px, s, new Vector2(32f, 44f), 8f, 0f, 180f, 2.6f, bagDark);
            // Bag body
            FillRoundedRect(px, s, 16, 11, 32, 33, 6f, bagRed);
            FillRoundedRect(px, s, 18, 13, 8, 28, 3f, bagDark);
            // Seed/coin emblem on bag front
            FillCapsule(px, s, new Vector2(30f, 22f), new Vector2(35f, 31f), 4.2f, seedCream);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildGamepadIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 28, 12, 255);
            Color32 bodyCream = new Color32(236, 218, 184, 255);
            Color32 gripDark = new Color32(188, 162, 122, 255);
            Color32 btnBrown = new Color32(82, 52, 26, 255);

            // Left & right handles
            FillCapsule(px, s, new Vector2(18f, 34f), new Vector2(13f, 17f), 7.5f, gripDark);
            FillCapsule(px, s, new Vector2(46f, 34f), new Vector2(51f, 17f), 7.5f, gripDark);
            // Center body
            FillRoundedRect(px, s, 14, 24, 36, 18, 8f, bodyCream);
            // D-pad cross on left
            FillRoundedRect(px, s, 19, 31, 9, 4, 1f, btnBrown);
            FillRoundedRect(px, s, 22, 28, 4, 10, 1f, btnBrown);
            // Two action dots on right
            DrawCircle(px, s, s, 43f, 35f, 2.5f, btnBrown, btnBrown);
            DrawCircle(px, s, s, 39f, 30f, 2.5f, btnBrown, btnBrown);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildHammerWrenchIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 28, 16, 255);
            Color32 wood = new Color32(154, 102, 56, 255);
            Color32 steel = new Color32(174, 186, 198, 255);

            // Wrench diagonal (bottom-left to top-right)
            FillCapsule(px, s, new Vector2(14f, 14f), new Vector2(46f, 46f), 4.0f, steel);
            DrawCircle(px, s, s, 48f, 48f, 7.5f, steel, steel);
            // Hammer handle (bottom-right to top-left) + hammer head
            FillCapsule(px, s, new Vector2(50f, 14f), new Vector2(20f, 44f), 3.6f, wood);
            FillCapsule(px, s, new Vector2(12f, 36f), new Vector2(28f, 52f), 5.2f, steel);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildCircleBadge(string path, int s, bool isCheck)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 34, 18, 255);
            Color32 fill = isCheck ? new Color32(118, 164, 72, 255) : new Color32(188, 72, 56, 255);
            Color32 symbol = new Color32(250, 244, 224, 255);
            Vector2 c = new Vector2(s * 0.5f, s * 0.5f);

            DrawGradientCircle(px, s, c, s * 0.42f, fill, fill, outline, 2.5f);

            if (isCheck)
            {
                FillCapsule(px, s, new Vector2(14f, 24f), new Vector2(21f, 17f), 2.4f, symbol);
                FillCapsule(px, s, new Vector2(21f, 17f), new Vector2(34f, 31f), 2.4f, symbol);
            }
            else
            {
                FillCapsule(px, s, new Vector2(16f, 16f), new Vector2(32f, 32f), 2.3f, symbol);
                FillCapsule(px, s, new Vector2(16f, 32f), new Vector2(32f, 16f), 2.3f, symbol);
            }

            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildFlourIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(58, 42, 24, 255);
            Color32 sack = new Color32(236, 224, 198, 255);
            Color32 tie = new Color32(158, 114, 68, 255);

            FillRoundedRect(px, s, 16, 11, 32, 31, 10f, sack);
            FillRoundedRect(px, s, 23, 40, 18, 11, 4f, sack);
            FillCapsule(px, s, new Vector2(22f, 41f), new Vector2(42f, 41f), 2.4f, tie);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildFenceIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(46, 26, 12, 255);
            Color32 wood = new Color32(146, 98, 54, 255);
            Color32 woodLight = new Color32(178, 124, 72, 255);

            // Two vertical posts
            FillRoundedRect(px, s, 14, 10, 10, 44, 2f, wood);
            FillRoundedRect(px, s, 40, 10, 10, 44, 2f, wood);
            // Two horizontal rails
            FillRoundedRect(px, s, 10, 36, 44, 8, 2f, woodLight);
            FillRoundedRect(px, s, 10, 19, 44, 8, 2f, woodLight);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildBreadIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(62, 34, 14, 255);
            Color32 crust = new Color32(204, 140, 62, 255);
            Color32 topLight = new Color32(232, 178, 92, 255);

            FillRoundedRect(px, s, 11, 18, 42, 26, 12f, crust);
            FillRoundedRect(px, s, 15, 25, 34, 16, 8f, topLight);
            // Diagonal score lines
            FillCapsule(px, s, new Vector2(22f, 30f), new Vector2(27f, 38f), 1.8f, crust);
            FillCapsule(px, s, new Vector2(31f, 30f), new Vector2(36f, 38f), 1.8f, crust);
            FillCapsule(px, s, new Vector2(40f, 30f), new Vector2(45f, 38f), 1.8f, crust);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildStonePathIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 46, 52, 255);
            Color32 stoneA = new Color32(154, 160, 168, 255);
            Color32 stoneB = new Color32(184, 190, 198, 255);

            FillRoundedRect(px, s, 12, 32, 22, 18, 5f, stoneB);
            FillRoundedRect(px, s, 36, 30, 16, 18, 5f, stoneA);
            FillRoundedRect(px, s, 14, 12, 18, 16, 5f, stoneA);
            FillRoundedRect(px, s, 34, 12, 18, 16, 5f, stoneB);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildChestIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(46, 26, 12, 255);
            Color32 wood = new Color32(148, 96, 50, 255);
            Color32 gold = new Color32(232, 184, 68, 255);

            FillRoundedRect(px, s, 12, 14, 40, 34, 5f, wood);
            FillRoundedRect(px, s, 12, 31, 40, 5, 1f, gold);
            FillRoundedRect(px, s, 28, 26, 8, 11, 2f, gold);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildFertilizerIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(48, 32, 16, 255);
            Color32 bag = new Color32(148, 108, 66, 255);
            Color32 leaf = new Color32(94, 164, 68, 255);

            FillRoundedRect(px, s, 15, 12, 34, 38, 8f, bag);
            FillCapsule(px, s, new Vector2(26f, 24f), new Vector2(38f, 36f), 4.0f, leaf);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildWoodLogIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(44, 24, 10, 255);
            Color32 bark = new Color32(132, 82, 42, 255);
            Color32 cutEnd = new Color32(216, 180, 128, 255);

            FillCapsule(px, s, new Vector2(14f, 16f), new Vector2(44f, 32f), 6.5f, bark);
            FillCapsule(px, s, new Vector2(18f, 28f), new Vector2(48f, 44f), 6.5f, bark);
            FillCapsule(px, s, new Vector2(22f, 40f), new Vector2(50f, 52f), 5.5f, bark);
            DrawCircle(px, s, s, 14f, 16f, 5.2f, cutEnd, outline);
            DrawCircle(px, s, s, 18f, 28f, 5.2f, cutEnd, outline);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildStoneRockIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 46, 52, 255);
            Color32 rockDark = new Color32(128, 134, 142, 255);
            Color32 rockLight = new Color32(174, 180, 188, 255);

            DrawGradientCircle(px, s, new Vector2(32f, 29f), 19f, rockLight, rockDark, rockDark, 0f);
            DrawCircle(px, s, s, 24f, 35f, 9f, rockLight, rockLight);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildBarnIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 22, 12, 255);
            Color32 redFront = new Color32(186, 62, 50, 255);
            Color32 redSide = new Color32(142, 44, 36, 255);
            Color32 roofFront = new Color32(106, 98, 94, 255);
            Color32 roofSide = new Color32(82, 74, 72, 255);
            Color32 trimCream = new Color32(236, 224, 198, 255);
            Color32 doorDark = new Color32(118, 42, 34, 255);

            // 3/4 Isometric Right Side Wall (darker shaded red)
            FillQuad(px, s, new Vector2(64, 20), new Vector2(110, 36), new Vector2(110, 74), new Vector2(64, 62), redSide);
            // 3/4 Isometric Front Wall (brighter barn red)
            FillQuad(px, s, new Vector2(18, 34), new Vector2(64, 20), new Vector2(64, 76), new Vector2(18, 72), redFront);
            // Gable front peak
            FillTriangle(px, s, new Vector2(18, 72), new Vector2(41, 102), new Vector2(64, 76), redFront);

            // Side Roof Plane (dark charcoal-brown gambrel roof)
            FillQuad(px, s, new Vector2(62, 72), new Vector2(116, 70), new Vector2(92, 108), new Vector2(41, 104), roofSide);
            // Front Gambrel Roof Overhang
            FillCapsule(px, s, new Vector2(14, 70), new Vector2(26, 92), 4.5f, roofFront);
            FillCapsule(px, s, new Vector2(26, 92), new Vector2(41, 104), 4.5f, roofFront);
            FillCapsule(px, s, new Vector2(41, 104), new Vector2(56, 92), 4.5f, roofFront);
            FillCapsule(px, s, new Vector2(56, 92), new Vector2(66, 72), 4.5f, roofFront);

            // White Roof Trim & Front Double Barn Door with X-brace
            FillQuad(px, s, new Vector2(28, 30), new Vector2(54, 23), new Vector2(54, 54), new Vector2(28, 59), trimCream);
            FillQuad(px, s, new Vector2(31, 30), new Vector2(51, 25), new Vector2(51, 51), new Vector2(31, 55), doorDark);
            FillCapsule(px, s, new Vector2(32, 31), new Vector2(50, 50), 1.6f, trimCream);
            FillCapsule(px, s, new Vector2(32, 54), new Vector2(50, 26), 1.6f, trimCream);
            // Upper hayloft window
            FillRoundedRect(px, s, 36, 72, 11, 11, 1.5f, trimCream);
            FillRoundedRect(px, s, 38, 74, 7, 7, 1f, doorDark);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildHouseUpgradeIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(46, 26, 12, 255);
            Color32 wallCream = new Color32(236, 218, 182, 255);
            Color32 wallShade = new Color32(204, 182, 144, 255);
            Color32 roofMain = new Color32(196, 104, 54, 255);
            Color32 roofDark = new Color32(162, 82, 42, 255);
            Color32 wood = new Color32(132, 84, 44, 255);
            Color32 winGlow = new Color32(252, 214, 104, 255);
            Color32 bushGreen = new Color32(96, 152, 62, 255);

            // 3/4 House Walls
            FillQuad(px, s, new Vector2(62, 22), new Vector2(106, 38), new Vector2(106, 70), new Vector2(62, 62), wallShade);
            FillQuad(px, s, new Vector2(20, 36), new Vector2(62, 22), new Vector2(62, 74), new Vector2(20, 68), wallCream);
            FillTriangle(px, s, new Vector2(20, 68), new Vector2(41, 96), new Vector2(62, 74), wallCream);

            // Stone Chimney on right
            FillRoundedRect(px, s, 82, 76, 12, 26, 2f, new Color32(158, 122, 98, 255));
            // Shingled Roof
            FillQuad(px, s, new Vector2(60, 70), new Vector2(114, 66), new Vector2(88, 104), new Vector2(41, 98), roofDark);
            FillCapsule(px, s, new Vector2(14, 66), new Vector2(41, 98), 5f, roofMain);
            FillCapsule(px, s, new Vector2(41, 98), new Vector2(66, 68), 5f, roofMain);

            // Front wooden door & warm glowing side window
            FillQuad(px, s, new Vector2(34, 31), new Vector2(48, 27), new Vector2(48, 52), new Vector2(34, 56), wood);
            FillQuad(px, s, new Vector2(74, 40), new Vector2(92, 46), new Vector2(92, 60), new Vector2(74, 56), winGlow);
            // Cozy green bushes
            DrawCircle(px, s, s, 24f, 32f, 8f, bushGreen, bushGreen);
            DrawCircle(px, s, s, 60f, 24f, 7f, bushGreen, bushGreen);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildWellIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(42, 32, 22, 255);
            Color32 stoneLight = new Color32(168, 174, 182, 255);
            Color32 stoneDark = new Color32(124, 130, 138, 255);
            Color32 waterDeep = new Color32(46, 118, 168, 255);
            Color32 wood = new Color32(142, 90, 48, 255);
            Color32 roofMain = new Color32(166, 112, 64, 255);
            Color32 roofDark = new Color32(126, 82, 44, 255);

            // Stone cylinder base with curved rim & water inside
            FillRoundedRect(px, s, 32, 16, 64, 34, 12f, stoneDark);
            DrawGradientCircle(px, s, new Vector2(64f, 48f), 28f, stoneLight, stoneDark, stoneDark, 0f);
            DrawGradientCircle(px, s, new Vector2(64f, 48f), 20f, waterDeep, waterDeep, waterDeep, 0f);

            // Stone block mortar accents
            FillCapsule(px, s, new Vector2(36, 30), new Vector2(92, 30), 1.4f, stoneLight);
            FillCapsule(px, s, new Vector2(40, 22), new Vector2(88, 22), 1.4f, stoneLight);

            // Two wooden support posts + crossbeam
            FillRoundedRect(px, s, 36, 46, 8, 38, 2f, wood);
            FillRoundedRect(px, s, 84, 46, 8, 38, 2f, wood);
            FillRoundedRect(px, s, 42, 64, 44, 7, 2f, wood);

            // 3/4 Sloped Roof
            FillQuad(px, s, new Vector2(64, 76), new Vector2(106, 76), new Vector2(92, 108), new Vector2(64, 112), roofDark);
            FillTriangle(px, s, new Vector2(22, 76), new Vector2(64, 112), new Vector2(64, 76), roofMain);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildScarecrowIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 outline = new Color32(46, 26, 12, 255);
            Color32 wood = new Color32(138, 88, 46, 255);
            Color32 shirtRed = new Color32(192, 76, 56, 255);
            Color32 patchTan = new Color32(218, 178, 112, 255);
            Color32 strawGold = new Color32(236, 192, 78, 255);
            Color32 hatBrown = new Color32(198, 146, 62, 255);

            // Vertical & horizontal wooden cross post
            FillRoundedRect(px, s, 60, 14, 8, 74, 2f, wood);
            FillRoundedRect(px, s, 26, 60, 76, 8, 2f, wood);

            // Straw tufts at sleeves & hem
            FillCapsule(px, s, new Vector2(20, 62), new Vector2(30, 66), 4f, strawGold);
            FillCapsule(px, s, new Vector2(98, 66), new Vector2(108, 62), 4f, strawGold);
            FillCapsule(px, s, new Vector2(54, 34), new Vector2(74, 34), 4f, strawGold);

            // Red tunic + sleeves + tan patch
            FillRoundedRect(px, s, 46, 38, 36, 34, 6f, shirtRed);
            FillRoundedRect(px, s, 28, 56, 72, 14, 5f, shirtRed);
            FillRoundedRect(px, s, 52, 44, 12, 12, 2f, patchTan);

            // Straw Head + Cute Eyes + Brimmed Hat
            DrawGradientCircle(px, s, new Vector2(64f, 84f), 14f, strawGold, hatBrown, hatBrown, 0f);
            DrawCircle(px, s, s, 59f, 85f, 2.0f, outline, outline);
            DrawCircle(px, s, s, 69f, 85f, 2.0f, outline, outline);
            FillRoundedRect(px, s, 40, 92, 48, 8, 3f, hatBrown);
            FillTriangle(px, s, new Vector2(49, 98), new Vector2(64, 116), new Vector2(79, 98), hatBrown);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static void FillQuad(Color32[] px, int s, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            FillTriangle(px, s, a, b, c, col);
            FillTriangle(px, s, a, c, d, col);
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

        private static Sprite BuildHandIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 goldLight = new Color32(246, 212, 134, 255);
            Color32 goldMid = new Color32(226, 178, 86, 255);
            Color32 outline = new Color32(46, 26, 11, 255);

            // Palm center
            DrawGradientCircle(px, s, new Vector2(s * 0.52f, s * 0.36f), s * 0.21f, goldLight, goldMid, outline, 0f);
            // Wrist base
            FillCapsule(px, s, new Vector2(s * 0.44f, s * 0.16f), new Vector2(s * 0.60f, s * 0.16f), s * 0.08f, goldMid);
            // Thumb (left)
            FillCapsule(px, s, new Vector2(s * 0.34f, s * 0.34f), new Vector2(s * 0.20f, s * 0.50f), s * 0.055f, goldLight);
            // 4 fingers (index, middle, ring, pinky)
            FillCapsule(px, s, new Vector2(s * 0.40f, s * 0.46f), new Vector2(s * 0.36f, s * 0.78f), s * 0.052f, goldLight);
            FillCapsule(px, s, new Vector2(s * 0.50f, s * 0.48f), new Vector2(s * 0.50f, s * 0.84f), s * 0.054f, goldLight);
            FillCapsule(px, s, new Vector2(s * 0.60f, s * 0.46f), new Vector2(s * 0.64f, s * 0.80f), s * 0.052f, goldLight);
            FillCapsule(px, s, new Vector2(s * 0.68f, s * 0.42f), new Vector2(s * 0.76f, s * 0.68f), s * 0.046f, goldMid);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
        }

        private static Sprite BuildHammerIcon(string path, int s)
        {
            Color32[] px = new Color32[s * s];
            Color32 handleWood = new Color32(204, 152, 86, 255);
            Color32 headGold = new Color32(244, 212, 138, 255);
            Color32 outline = new Color32(46, 26, 11, 255);

            // Diagonal wooden handle (bottom-left to top-right)
            FillCapsule(px, s, new Vector2(s * 0.24f, s * 0.20f), new Vector2(s * 0.64f, s * 0.62f), s * 0.065f, handleWood);
            // Heavy hammer head perpendicular to handle (top-left to right)
            FillCapsule(px, s, new Vector2(s * 0.44f, s * 0.78f), new Vector2(s * 0.76f, s * 0.46f), s * 0.105f, headGold);

            ApplyOutlinePass(px, s, outline);
            return SaveSprite(path, s, s, px, Vector4.zero);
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

        private static Sprite LoadOrImportExistingSprite(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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
