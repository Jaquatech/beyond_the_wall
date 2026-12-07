using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Ornate forged-bronze horizontal divider with tapered ends, flanking rivets, and a central Nordic rune diamond.
/// Subclasses <see cref="ColorRect"/> for drop-in compatibility with existing layouts.
/// </summary>
internal sealed partial class NordicRunicDivider : ColorRect
{
    public Color AccentColor { get; set; } = UiThemeHelper.BronzeBorder;
    public float LineThickness { get; set; } = 1.5f;

    public override void _Draw()
    {
        Vector2 sz = Size;
        if (sz.X <= 12f || sz.Y <= 2f)
        {
            return;
        }

        float cy = sz.Y * 0.5f;
        float cx = sz.X * 0.5f;
        Color bright = new(
            MathF.Min(1f, AccentColor.R * 1.22f),
            MathF.Min(1f, AccentColor.G * 1.18f),
            MathF.Min(1f, AccentColor.B * 1.12f),
            MathF.Max(0.75f, AccentColor.A));
        Color mid = new(AccentColor.R, AccentColor.G, AccentColor.B, 0.58f);
        Color edge = new(AccentColor.R * 0.65f, AccentColor.G * 0.62f, AccentColor.B * 0.58f, 0.14f);

        // Tapered outer wings + bright inner forged bar
        DrawLine(new Vector2(2f, cy), new Vector2(sz.X - 2f, cy), edge, LineThickness);
        if (sz.X > 48f)
        {
            float span = sz.X * 0.38f;
            DrawLine(new Vector2(cx - span, cy), new Vector2(cx + span, cy), mid, LineThickness + 0.5f);

            // Central Nordic rune diamond ornament + flanking rivets
            float d = MathF.Min(4.2f, sz.Y * 0.44f);
            Vector2[] diamond =
            {
                new(cx, cy - d),
                new(cx + d * 1.45f, cy),
                new(cx, cy + d),
                new(cx - d * 1.45f, cy)
            };
            DrawColoredPolygon(diamond, new Color(0.05f, 0.055f, 0.075f, 0.96f));
            DrawPolyline(new[] { diamond[0], diamond[1], diamond[2], diamond[3], diamond[0] }, bright, 1.3f, true);
            DrawCircle(new Vector2(cx - d * 3.2f, cy), 1.6f, bright);
            DrawCircle(new Vector2(cx + d * 3.2f, cy), 1.6f, bright);
        }
    }
}

/// <summary>
/// Shared Nordic carved-slate &amp; forged-bronze graphical UI theme, 9-slice <see cref="StyleBoxTexture"/> builders,
/// painted UI art loaders, and tooltip formatting helpers for Beyond the Wall.
/// </summary>
public static class UiThemeHelper
{
    public const string TitleKeyArtPath = "res://Assets/UI/title_keyart_beyond_the_wall.jpg";
    public const string WarriorPortraitPath = "res://Assets/UI/portrait_warrior_soturi.jpg";
    public const string SorcererPortraitPath = "res://Assets/UI/portrait_sorcerer_tietaja.jpg";
    public const string CarvedSlatePath = "res://Assets/UI/ui_carved_nordic_slate.jpg";
    public const string ForgeHearthBannerPath = "res://Assets/UI/banner_forge_hearth.jpg";
    public const string SkillConstellationBgPath = "res://Assets/UI/bg_skill_constellation.jpg";

    public static string GetStoryPaintingPath(StoryIllustrationKind kind) => kind switch
    {
        StoryIllustrationKind.PermafrostExcavation => "res://Assets/Storyboards/story_permafrost_excavation.jpg",
        StoryIllustrationKind.RoutamuuriWall => "res://Assets/Storyboards/story_routamuuri_wall.jpg",
        StoryIllustrationKind.RovakylaHearth => "res://Assets/Storyboards/story_rovakyla_village.jpg",
        StoryIllustrationKind.KorvatunturiTrapper => "res://Assets/Storyboards/story_korvatunturi_trapper.jpg",
        StoryIllustrationKind.FrozenInarinlampi => "res://Assets/Storyboards/story_frozen_inarinlampi.jpg",
        StoryIllustrationKind.SevenSeitaStones => "res://Assets/Storyboards/story_seven_seita.jpg",
        StoryIllustrationKind.VikingDrakkar => "res://Assets/Storyboards/story_viking_drakkar.jpg",
        StoryIllustrationKind.RuskaBirchWolves => "res://Assets/Storyboards/story_ruska_wolves.jpg",
        StoryIllustrationKind.KainuuWatchtower => "res://Assets/Storyboards/story_kainuu_watchtower.jpg",
        StoryIllustrationKind.KontioBearWoods => "res://Assets/Storyboards/story_kontio_bear_woods.jpg",
        _ => "res://Assets/Storyboards/story_rovakyla_village.jpg"
    };

    private static readonly Dictionary<string, Texture2D?> CachedArtTextures = new(StringComparer.Ordinal);
    private static readonly Dictionary<ulong, ImageTexture> CachedNineSliceTextures = new();
    private static Image? _slateGrainSample;
    private static bool _slateChecked;

    // Core dark obsidian & forged slate surfaces
    public static readonly Color ObsidianBg = new(0.055f, 0.059f, 0.075f, 0.96f);
    public static readonly Color PanelDarkBg = new(0.082f, 0.086f, 0.108f, 0.97f);
    public static readonly Color CardBg = new(0.114f, 0.118f, 0.145f, 0.97f);
    public static readonly Color CardHoverBg = new(0.165f, 0.156f, 0.186f, 0.99f);
    public static readonly Color CardPressedBg = new(0.090f, 0.090f, 0.112f, 0.99f);
    public static readonly Color SlotEmptyBg = new(0.043f, 0.047f, 0.063f, 0.95f);
    public static readonly Color DimScrim = new(0.014f, 0.016f, 0.024f, 0.78f);

    // Metallic iron, bronze & gold accents
    public static readonly Color IronBorder = new(0.325f, 0.302f, 0.268f, 0.96f);
    public static readonly Color BronzeBorder = new(0.585f, 0.455f, 0.258f, 0.97f);
    public static readonly Color GoldAccent = new(0.895f, 0.725f, 0.345f, 1.0f);
    public static readonly Color PaleGoldText = new(0.945f, 0.870f, 0.690f, 1.0f);
    public static readonly Color ParchmentText = new(0.890f, 0.872f, 0.830f, 1.0f);
    public static readonly Color MutedText = new(0.600f, 0.592f, 0.560f, 1.0f);

    // Gameplay & status colors
    public static readonly Color CraftedCyan = new(0.380f, 0.859f, 0.961f, 1.0f);
    public static readonly Color CrimsonHealth = new(0.745f, 0.118f, 0.149f, 1.0f);
    public static readonly Color CrimsonHealthBright = new(0.902f, 0.204f, 0.227f, 1.0f);
    public static readonly Color WarriorFuryAmber = new(0.890f, 0.490f, 0.125f, 1.0f);
    public static readonly Color SorcererManaCyan = new(0.180f, 0.588f, 0.925f, 1.0f);
    public static readonly Color XpGold = new(0.784f, 0.620f, 0.235f, 1.0f);
    public static readonly Color SuccessGreen = new(0.353f, 0.784f, 0.455f, 1.0f);
    public static readonly Color DangerRed = new(0.875f, 0.275f, 0.275f, 1.0f);

    // Item rarity colors
    public static readonly Color RarityCommon = new(0.878f, 0.878f, 0.878f, 1.0f);
    public static readonly Color RarityMagic = new(0.369f, 0.643f, 1.0f, 1.0f);
    public static readonly Color RarityLegendary = new(1.0f, 0.549f, 0.145f, 1.0f);
    public static readonly Color RarityUnique = new(0.949f, 0.796f, 0.341f, 1.0f);
    public static readonly Color RarityMythic = new(0.886f, 0.239f, 0.678f, 1.0f);

    /// <summary>
    /// Loads and caches a painted UI artwork texture from <c>res://Assets/UI/...</c>, returning <see langword="null"/> in headless CLI runs.
    /// </summary>
    public static Texture2D? LoadUiArtTexture(string resPath)
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        if (CachedArtTextures.TryGetValue(resPath, out Texture2D? cached) && cached is not null && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        string absPath = ProjectSettings.GlobalizePath(resPath);
        if (System.IO.File.Exists(absPath))
        {
            var img = new Image();
            if (img.Load(absPath) == Error.Ok)
            {
                ImageTexture tex = ImageTexture.CreateFromImage(img);
                CachedArtTextures[resPath] = tex;
                return tex;
            }
        }

        if (ResourceLoader.Exists(resPath) && GD.Load<Texture2D>(resPath) is { } imported)
        {
            CachedArtTextures[resPath] = imported;
            return imported;
        }

        return null;
    }

    public static Texture2D? GetClassPortraitTexture(CharacterClassType classType) =>
        LoadUiArtTexture(classType == CharacterClassType.Warrior ? WarriorPortraitPath : SorcererPortraitPath);

    public static Color GetRarityColor(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => RarityCommon,
        ItemRarity.Magic => RarityMagic,
        ItemRarity.Legendary => RarityLegendary,
        ItemRarity.Unique => RarityUnique,
        ItemRarity.Mythic => RarityMythic,
        _ => RarityCommon
    };

    public static Color GetRarityBorderColor(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => new Color(0.42f, 0.43f, 0.46f, 0.95f),
        ItemRarity.Magic => new Color(0.28f, 0.51f, 0.85f, 0.95f),
        ItemRarity.Legendary => new Color(0.88f, 0.46f, 0.12f, 0.98f),
        ItemRarity.Unique => new Color(0.88f, 0.72f, 0.27f, 0.98f),
        ItemRarity.Mythic => new Color(0.85f, 0.20f, 0.62f, 1.0f),
        _ => IronBorder
    };

    public static string GetRarityHex(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => "e0e0e0",
        ItemRarity.Magic => "5ea4ff",
        ItemRarity.Legendary => "ff8c25",
        ItemRarity.Unique => "f2cb57",
        ItemRarity.Mythic => "e23dad",
        _ => "e0e0e0"
    };

    public static string GetRarityDisplayName(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => "Common",
        ItemRarity.Magic => "Magic",
        ItemRarity.Legendary => "Legendary",
        ItemRarity.Unique => "Unique",
        ItemRarity.Mythic => "Mythic",
        _ => "Common"
    };

    /// <summary>
    /// Creates an ornate carved-slate &amp; forged-metal 9-slice <see cref="StyleBox"/> panel style
    /// (falling back cleanly to <see cref="StyleBoxFlat"/> for invisible spacer cells or headless CLI tests).
    /// </summary>
    public static StyleBox CreatePanelStyle(
        Color? bgColor = null,
        Color? borderColor = null,
        int borderWidth = 2,
        int cornerRadius = 4,
        int paddingH = 14,
        int paddingV = 12)
    {
        Color bg = bgColor ?? PanelDarkBg;
        Color border = borderColor ?? BronzeBorder;

        if ((bg.A <= 0.05f && border.A <= 0.05f) || RenderingServer.GetRenderingDevice() is null)
        {
            var flat = new StyleBoxFlat { BgColor = bg, BorderColor = border };
            flat.SetBorderWidthAll(borderWidth);
            flat.SetCornerRadiusAll(cornerRadius);
            flat.SetContentMargin(Side.Left, paddingH);
            flat.SetContentMargin(Side.Right, paddingH);
            flat.SetContentMargin(Side.Top, paddingV);
            flat.SetContentMargin(Side.Bottom, paddingV);
            return flat;
        }

        ImageTexture nineSlice = GetOrCreateNineSliceTexture(bg, border, Math.Clamp(borderWidth, 1, 3), isButton: false);
        var style = new StyleBoxTexture
        {
            Texture = nineSlice,
            TextureMarginLeft = 18f,
            TextureMarginRight = 18f,
            TextureMarginTop = 18f,
            TextureMarginBottom = 18f,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch
        };
        style.SetContentMargin(Side.Left, paddingH);
        style.SetContentMargin(Side.Right, paddingH);
        style.SetContentMargin(Side.Top, paddingV);
        style.SetContentMargin(Side.Bottom, paddingV);
        return style;
    }

    /// <summary>
    /// Creates an ornate forged-iron &amp; beveled bronze 9-slice <see cref="StyleBox"/> button style.
    /// </summary>
    public static StyleBox CreateButtonStyle(
        Color bgColor,
        Color borderColor,
        int borderWidth = 1,
        int cornerRadius = 3,
        int paddingH = 12,
        int paddingV = 8)
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            var flat = new StyleBoxFlat { BgColor = bgColor, BorderColor = borderColor };
            flat.SetBorderWidthAll(borderWidth);
            flat.SetCornerRadiusAll(cornerRadius);
            flat.SetContentMargin(Side.Left, paddingH);
            flat.SetContentMargin(Side.Right, paddingH);
            flat.SetContentMargin(Side.Top, paddingV);
            flat.SetContentMargin(Side.Bottom, paddingV);
            return flat;
        }

        ImageTexture nineSlice = GetOrCreateNineSliceTexture(bgColor, borderColor, Math.Clamp(borderWidth, 1, 3), isButton: true);
        var style = new StyleBoxTexture
        {
            Texture = nineSlice,
            TextureMarginLeft = 14f,
            TextureMarginRight = 14f,
            TextureMarginTop = 14f,
            TextureMarginBottom = 14f,
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Stretch,
            AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Stretch
        };
        style.SetContentMargin(Side.Left, paddingH);
        style.SetContentMargin(Side.Right, paddingH);
        style.SetContentMargin(Side.Top, paddingV);
        style.SetContentMargin(Side.Bottom, paddingV);
        return style;
    }

    private static ImageTexture GetOrCreateNineSliceTexture(Color bg, Color border, int borderWidth, bool isButton)
    {
        ulong key = PackStyleKey(bg, border, borderWidth, isButton);
        if (CachedNineSliceTextures.TryGetValue(key, out ImageTexture? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        if (CachedNineSliceTextures.Count > 96)
        {
            CachedNineSliceTextures.Clear();
        }

        EnsureSlateGrainLoaded();
        int size = isButton ? 96 : 128;
        Image img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);

        int rivetPos = isButton ? 7 : 9;
        int bracketLen = isButton ? 13 : 18;
        int innerGroove = borderWidth + 3;

        for (int y = 0; y < size; y++)
        {
            float v = y / (float)(size - 1);
            // Top-lit sheen (+16% at top, -12% at bottom) for chiseled 3D relief
            float vertShade = isButton
                ? Mathf.Lerp(1.22f, 0.84f, v)
                : Mathf.Lerp(1.14f, 0.88f, v);

            for (int x = 0; x < size; x++)
            {
                int dx = Math.Min(x, size - 1 - x);
                int dy = Math.Min(y, size - 1 - y);
                int edgeDist = Math.Min(dx, dy);

                // Octagonal Nordic chamfered corners
                if (dx + dy < 3)
                {
                    img.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                // Sample authentic carved Lapland slate grain
                float grain = SampleSlateGrain(x, y, size);
                float edgeVignette = Mathf.Clamp((edgeDist / 24f), 0.78f, 1.04f);

                float shade = vertShade * grain * edgeVignette;
                Color px = new(
                    Mathf.Clamp(bg.R * shade, 0f, 1f),
                    Mathf.Clamp(bg.G * shade, 0f, 1f),
                    Mathf.Clamp(bg.B * shade, 0f, 1f),
                    bg.A);

                // Outer forged metal frame + corner L-brackets
                bool inOuterBorder = edgeDist < borderWidth || (dx + dy == 3) || (dx + dy == 4);
                bool inCornerBracket = (dx < bracketLen && dy < bracketLen) && (dx < borderWidth + 1 || dy < borderWidth + 1);
                if (inOuterBorder || inCornerBracket)
                {
                    bool topOrLeft = y < size / 2 || x < borderWidth + 1;
                    float bevel = topOrLeft ? 1.24f : 0.76f;
                    px = new Color(
                        Mathf.Clamp(border.R * bevel, 0f, 1f),
                        Mathf.Clamp(border.G * bevel, 0f, 1f),
                        Mathf.Clamp(border.B * bevel, 0f, 1f),
                        Mathf.Max(0.92f, border.A));
                }
                else if (edgeDist == borderWidth)
                {
                    // Dark recessed groove inside metal lip
                    px = new Color(px.R * 0.48f, px.G * 0.48f, px.B * 0.52f, bg.A);
                }
                else if (!isButton && edgeDist == innerGroove)
                {
                    // Subtle inner filigree bronze-iron hairline on panels
                    px = px.Lerp(new Color(border.R * 0.85f, border.G * 0.82f, border.B * 0.75f, bg.A), 0.36f);
                }

                // Hammered circular corner rivets
                int rx = Math.Min(Math.Abs(x - rivetPos), Math.Abs(x - (size - 1 - rivetPos)));
                int ry = Math.Min(Math.Abs(y - rivetPos), Math.Abs(y - (size - 1 - rivetPos)));
                int rDistSq = (rx * rx) + (ry * ry);
                if (rDistSq <= 4)
                {
                    float rivetHighlight = rDistSq <= 1 ? 1.38f : 0.92f;
                    px = new Color(
                        Mathf.Clamp(border.R * rivetHighlight + 0.08f, 0f, 1f),
                        Mathf.Clamp(border.G * rivetHighlight + 0.06f, 0f, 1f),
                        Mathf.Clamp(border.B * rivetHighlight + 0.03f, 0f, 1f),
                        1.0f);
                }

                img.SetPixel(x, y, px);
            }
        }

        ImageTexture created = ImageTexture.CreateFromImage(img);
        CachedNineSliceTextures[key] = created;
        return created;
    }

    private static void EnsureSlateGrainLoaded()
    {
        if (_slateChecked)
        {
            return;
        }
        _slateChecked = true;

        Image? raw = null;
        string absPath = ProjectSettings.GlobalizePath(CarvedSlatePath);
        if (System.IO.File.Exists(absPath))
        {
            var diskImg = new Image();
            if (diskImg.Load(absPath) == Error.Ok && !diskImg.IsEmpty())
            {
                raw = diskImg;
            }
        }

        if (raw is null && FileAccess.FileExists(CarvedSlatePath))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(CarvedSlatePath);
            if (bytes.Length > 0)
            {
                var bufImg = new Image();
                if (bufImg.LoadJpgFromBuffer(bytes) == Error.Ok && !bufImg.IsEmpty())
                {
                    raw = bufImg;
                }
            }
        }

        if (raw is null && ResourceLoader.Exists(CarvedSlatePath) && GD.Load<Texture2D>(CarvedSlatePath) is { } tex)
        {
            Image? imported = tex.GetImage();
            if (imported is not null && !imported.IsEmpty())
            {
                raw = imported;
            }
        }

        if (raw is not null)
        {
            // Crop center region (avoiding painted outer filigree so grain tiles smoothly) and resize to 128x128
            int w = raw.GetWidth();
            int h = raw.GetHeight();
            Rect2I centerCrop = new(w / 5, h / 5, (w * 3) / 5, (h * 3) / 5);
            Image cropped = raw.GetRegion(centerCrop);
            cropped.Resize(128, 128, Image.Interpolation.Bilinear);
            _slateGrainSample = cropped;
        }
    }

    private static float SampleSlateGrain(int x, int y, int size)
    {
        if (_slateGrainSample is not null)
        {
            int sx = (x * 127) / Math.Max(1, size - 1);
            int sy = (y * 127) / Math.Max(1, size - 1);
            Color c = _slateGrainSample.GetPixel(sx, sy);
            float lum = (c.R * 0.3f) + (c.G * 0.59f) + (c.B * 0.11f);
            // Remap subtle slate stone fracture luminance around 1.0 (0.82 .. 1.24)
            return Mathf.Clamp(0.80f + (lum * 3.2f), 0.80f, 1.26f);
        }

        // Procedural fallback hash grain
        int h = (x * 374761393) ^ (y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177;
        float n = ((h & 0xFF) / 255f) - 0.5f;
        return 1.0f + (n * 0.14f);
    }

    private static ulong PackStyleKey(Color bg, Color border, int bw, bool isButton)
    {
        ulong r1 = (ulong)Math.Clamp((int)(bg.R * 63f), 0, 63);
        ulong g1 = (ulong)Math.Clamp((int)(bg.G * 63f), 0, 63);
        ulong b1 = (ulong)Math.Clamp((int)(bg.B * 63f), 0, 63);
        ulong a1 = (ulong)Math.Clamp((int)(bg.A * 31f), 0, 31);
        ulong r2 = (ulong)Math.Clamp((int)(border.R * 63f), 0, 63);
        ulong g2 = (ulong)Math.Clamp((int)(border.G * 63f), 0, 63);
        ulong b2 = (ulong)Math.Clamp((int)(border.B * 63f), 0, 63);
        ulong flags = ((ulong)(bw & 7) << 1) | (isButton ? 1UL : 0UL);
        return r1 | (g1 << 6) | (b1 << 12) | (a1 << 18) | (r2 << 23) | (g2 << 29) | (b2 << 35) | (flags << 41);
    }

    /// <summary>
    /// Applies consistent Nordic forged-bronze &amp; carved-iron styling to a <see cref="Button"/>.
    /// </summary>
    public static void ApplyButtonTheme(
        Button button,
        bool isPrimary = false,
        bool isDanger = false,
        int fontSize = 15)
    {
        Color normalBg = isPrimary
            ? new Color(0.25f, 0.17f, 0.08f, 0.98f)
            : isDanger
                ? new Color(0.24f, 0.08f, 0.09f, 0.97f)
                : CardBg;
        Color hoverBg = isPrimary
            ? new Color(0.35f, 0.24f, 0.11f, 0.99f)
            : isDanger
                ? new Color(0.35f, 0.11f, 0.12f, 0.99f)
                : CardHoverBg;
        Color pressedBg = isPrimary
            ? new Color(0.16f, 0.11f, 0.05f, 0.99f)
            : CardPressedBg;
        Color disabledBg = new(0.065f, 0.068f, 0.082f, 0.80f);

        Color normalBorder = isPrimary
            ? GoldAccent
            : isDanger
                ? DangerRed
                : BronzeBorder;
        Color hoverBorder = isPrimary
            ? PaleGoldText
            : isDanger
                ? new Color(0.95f, 0.42f, 0.42f, 1.0f)
                : GoldAccent;

        int borderWidth = isPrimary ? 2 : 1;

        button.AddThemeStyleboxOverride("normal", CreateButtonStyle(normalBg, normalBorder, borderWidth));
        button.AddThemeStyleboxOverride("hover", CreateButtonStyle(hoverBg, hoverBorder, 2));
        button.AddThemeStyleboxOverride("pressed", CreateButtonStyle(pressedBg, GoldAccent, 2));
        button.AddThemeStyleboxOverride("focus", CreateButtonStyle(hoverBg, GoldAccent, 2));
        button.AddThemeStyleboxOverride("disabled", CreateButtonStyle(disabledBg, IronBorder, 1));

        button.AddThemeColorOverride("font_color", isPrimary ? PaleGoldText : ParchmentText);
        button.AddThemeColorOverride("font_hover_color", PaleGoldText);
        button.AddThemeColorOverride("font_pressed_color", GoldAccent);
        button.AddThemeColorOverride("font_focus_color", PaleGoldText);
        button.AddThemeColorOverride("font_disabled_color", MutedText);
        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.FocusMode = Control.FocusModeEnum.None;
    }

    /// <summary>
    /// Applies carved-slate card styling with a custom border color (such as item rarity or selection highlight) to a <see cref="Button"/>.
    /// </summary>
    public static void ApplyCardButtonTheme(
        Button button,
        Color borderColor,
        bool isSelected = false,
        int paddingH = 10,
        int paddingV = 8)
    {
        Color bg = isSelected ? new Color(0.185f, 0.162f, 0.125f, 0.99f) : CardBg;
        Color hoverBg = new(0.205f, 0.184f, 0.155f, 0.99f);
        Color effectiveBorder = isSelected ? GoldAccent : borderColor;
        int width = isSelected ? 2 : 1;

        button.AddThemeStyleboxOverride("normal", CreateButtonStyle(bg, effectiveBorder, width, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("hover", CreateButtonStyle(hoverBg, GoldAccent, 2, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("pressed", CreateButtonStyle(CardPressedBg, GoldAccent, 2, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("focus", CreateButtonStyle(hoverBg, GoldAccent, 2, 4, paddingH, paddingV));
        button.AddThemeStyleboxOverride("disabled", CreateButtonStyle(SlotEmptyBg, IronBorder, 1, 4, paddingH, paddingV));
        button.FocusMode = Control.FocusModeEnum.None;
    }

    /// <summary>
    /// Applies dark iron styling to a <see cref="LineEdit"/> input control.
    /// </summary>
    public static void ApplyLineEditTheme(LineEdit edit, int fontSize = 17)
    {
        edit.AddThemeStyleboxOverride("normal", CreateButtonStyle(SlotEmptyBg, BronzeBorder, 1, 3, 12, 8));
        edit.AddThemeStyleboxOverride("focus", CreateButtonStyle(PanelDarkBg, GoldAccent, 2, 3, 12, 8));
        edit.AddThemeStyleboxOverride("read_only", CreateButtonStyle(ObsidianBg, IronBorder, 1, 3, 12, 8));
        edit.AddThemeColorOverride("font_color", PaleGoldText);
        edit.AddThemeColorOverride("font_placeholder_color", MutedText);
        edit.AddThemeColorOverride("caret_color", GoldAccent);
        edit.AddThemeColorOverride("selection_color", new Color(0.45f, 0.34f, 0.15f, 0.65f));
        edit.AddThemeFontSizeOverride("font_size", fontSize);
    }

    /// <summary>
    /// Applies metallic background and beveled fill overrides to a <see cref="ProgressBar"/>.
    /// </summary>
    public static void ApplyProgressBarTheme(
        ProgressBar bar,
        Color fillColor,
        Color? bgColor = null,
        Color? borderColor = null,
        int cornerRadius = 3)
    {
        var bg = new StyleBoxFlat
        {
            BgColor = bgColor ?? new Color(0.032f, 0.036f, 0.048f, 0.96f),
            BorderColor = borderColor ?? BronzeBorder
        };
        bg.SetBorderWidthAll(1);
        bg.SetCornerRadiusAll(cornerRadius);

        var fill = new StyleBoxFlat
        {
            BgColor = fillColor,
            BorderColor = new Color(MathF.Min(1f, fillColor.R * 1.35f), MathF.Min(1f, fillColor.G * 1.35f), MathF.Min(1f, fillColor.B * 1.35f), 0.65f)
        };
        fill.BorderWidthTop = 2;
        fill.BorderWidthBottom = 0;
        fill.BorderWidthLeft = 0;
        fill.BorderWidthRight = 1;
        fill.SetCornerRadiusAll(cornerRadius);

        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fill);
    }

    /// <summary>
    /// Creates a styled gold section header <see cref="Label"/> with crisp dark shadow outline.
    /// </summary>
    public static Label CreateSectionHeader(string text, int fontSize = 18)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center
        };
        label.AddThemeColorOverride("font_color", GoldAccent);
        label.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.02f, 0.03f, 0.92f));
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    /// <summary>
    /// Creates a styled <see cref="Label"/> with optional color, font size, and word-wrapping.
    /// </summary>
    public static Label CreateStyledLabel(
        string text,
        Color? color = null,
        int fontSize = 14,
        bool wrap = false)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (wrap)
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        label.AddThemeColorOverride("font_color", color ?? ParchmentText);
        label.AddThemeColorOverride("font_outline_color", new Color(0.02f, 0.02f, 0.03f, 0.72f));
        label.AddThemeConstantOverride("outline_size", 2);
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    /// <summary>
    /// Creates an ornate horizontal Nordic runic filigree divider with central diamond knotwork.
    /// </summary>
    public static ColorRect CreateDivider(Color? color = null, float height = 1.0f)
    {
        return new NordicRunicDivider
        {
            Color = Colors.Transparent,
            AccentColor = color ?? BronzeBorder,
            LineThickness = MathF.Max(1.2f, height),
            CustomMinimumSize = new Vector2(0f, MathF.Max(10f, height + 8f)),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
    }

    public static string FormatSlotName(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.Helm => "Helm",
        EquipmentSlot.Chest => "Chest",
        EquipmentSlot.Gloves => "Gloves",
        EquipmentSlot.Pants => "Pants",
        EquipmentSlot.Boots => "Boots",
        EquipmentSlot.Amulet => "Amulet",
        EquipmentSlot.Ring1 => "Ring 1",
        EquipmentSlot.Ring2 => "Ring 2",
        EquipmentSlot.MainHand => "Main Hand",
        EquipmentSlot.OffHand => "Off-Hand",
        EquipmentSlot.Relic => "Relic",
        _ => slot.ToString()
    };

    public static string FormatClassName(CharacterClassType classType) => classType switch
    {
        CharacterClassType.Warrior => "Warrior (Soturi)",
        CharacterClassType.Sorcerer => "Sorcerer (Tietäjä)",
        _ => classType.ToString()
    };

    public static string FormatItemSlotCategory(EquipmentSlot slot, bool isEquippedSlotLabel = false)
    {
        if (!isEquippedSlotLabel && slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2)
        {
            return "Ring";
        }
        return FormatSlotName(slot);
    }

    public static string BuildItemRichBbcode(
        ItemData item,
        int playerLevel,
        bool isEquipped,
        ItemData? compareAgainst = null,
        string? customLocationTag = null,
        EquipmentComparisonDelta? comparisonDelta = null,
        CharacterClassType? viewerClass = null)
    {
        var sb = new StringBuilder();
        string rarityHex = GetRarityHex(item.Rarity);
        string statusTag = !string.IsNullOrWhiteSpace(customLocationTag)
            ? customLocationTag!
            : isEquipped
                ? "[color=#f0dcad][lb]EQUIPPED[rb][/color]"
                : "[color=#96948c][lb]IN BAG[rb][/color]";
        string slotLabel = FormatItemSlotCategory(item.Slot, isEquippedSlotLabel: isEquipped);
        string itemTypeLabel = item.GetItemTypeDisplayName();
        string typeHeader = string.Equals(itemTypeLabel, slotLabel, StringComparison.OrdinalIgnoreCase)
            ? slotLabel
            : $"{itemTypeLabel} ({slotLabel})";
        string classTag = "";
        if (item.RequiredClass is { } reqClass)
        {
            string reqLabel = reqClass == CharacterClassType.Warrior ? "Warrior Only" : "Sorcerer Only";
            string classColor = viewerClass.HasValue && viewerClass.Value != reqClass ? "df4646" : "d8b455";
            classTag = $"  [color=#{classColor}][lb]{reqLabel}[rb][/color]";
        }
        string upgradeTitleSuffix = item.UpgradeRank > 0
            ? $"  [color=#5ee27a][lb]+{item.UpgradeRank} / 20 • +{item.UpgradeRank}% Stats[rb][/color]"
            : "";

        ItemAffix? temperedAffix = item.GetTemperedAffix();
        string temperHeaderBadge = temperedAffix is not null
            ? "  [color=#61dbf5][b][lb]★ TEMPERED 1/1[rb][/b][/color]"
            : "  [color=#848a94][lb]Untempered 0/1[rb][/color]";

        sb.AppendLine($"[font_size=20][b][color=#{rarityHex}]{EscapeBbcode(item.DisplayName)}[/color][/b][/font_size]{upgradeTitleSuffix}");
        sb.AppendLine($"[color=#{rarityHex}]{GetRarityDisplayName(item.Rarity)} {typeHeader}[/color]  {statusTag}{classTag}{temperHeaderBadge}");

        int effectiveItemPower = item.EffectiveItemPower;
        int compareItemPower = compareAgainst?.EffectiveItemPower ?? 0;

        string deltaPwrTag = "";
        if (!isEquipped && compareAgainst is not null)
        {
            int pwrDiff = effectiveItemPower - compareItemPower;
            deltaPwrTag = pwrDiff > 0
                ? $"  [color=#5ee27a][b](▲ +{pwrDiff} iPwr)[/b][/color]"
                : pwrDiff < 0
                    ? $"  [color=#ff6464](▼ {pwrDiff} iPwr)[/color]"
                    : "  [color=#96948c](= Same iPwr)[/color]";
        }
        else if (!isEquipped && compareAgainst is null)
        {
            deltaPwrTag = $"  [color=#5ee27a][b](▲ +{effectiveItemPower} iPwr — Empty Slot!)[/b][/color]";
        }

        string levelColor = playerLevel >= item.RequiredLevel ? "e2ddd2" : "df4646";
        sb.AppendLine($"[color=#d8b455]Item Power {effectiveItemPower}[/color]{deltaPwrTag}   |   [color=#{levelColor}]Req Lv {item.RequiredLevel}[/color]   |   [color=#b9b4a6]Wt {item.WeightKg:0.0} kg[/color]");

        if (!isEquipped && comparisonDelta is { } d)
        {
            string dpsTxt = FormatSignedDelta(d.DpsDelta, d.DpsDeltaPercent, "0.0");
            string ehpTxt = FormatSignedDelta(d.EhpDelta, d.EhpDeltaPercent, "0");
            sb.AppendLine($"[color=#d8b455]If Equipped:[/color]  ⚔ DPS {dpsTxt}   |   ◆ EHP {ehpTxt}");

            var subDeltas = new List<string>(7);
            AppendCompactSubDelta(subDeltas, "AP", d.AttackPowerDelta, "0.0");
            AppendCompactSubDelta(subDeltas, "HP", d.MaxHealthDelta, "0");
            AppendCompactSubDelta(subDeltas, "Arm", d.ArmorDelta, "0");
            AppendCompactSubDelta(subDeltas, "Crit", d.CritChanceDeltaPct, "0.0", "%");
            AppendCompactSubDelta(subDeltas, "Cold", d.ColdResistDeltaPct, "0.0", "%");
            AppendCompactSubDelta(subDeltas, "Light", d.LightningResistDeltaPct, "0.0", "%");
            AppendCompactSubDelta(subDeltas, "Spd", d.MoveSpeedDeltaPct, "0.0", "%");
            if (subDeltas.Count > 0)
            {
                sb.AppendLine($"[color=#8f8d85]Swap Δ:[/color] {string.Join("  •  ", subDeltas)}");
            }
        }

        float effBase = item.EffectiveBaseStatValue;
        string baseStatLabel = item.Slot switch
        {
            EquipmentSlot.MainHand => $"+{effBase:0.#} Weapon Attack Power",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet =>
                $"+{effBase:0.#}% Elemental Resist (Cold & Lightning)",
            EquipmentSlot.Relic =>
                $"+{effBase:0.#} Maximum Life & +{MathF.Max(1f, effBase * 0.25f):0.#} Attack Power",
            _ => $"+{effBase:0.#} Base Armor"
        };

        string suffixUnit = item.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet ? "%" : "";
        string baseDeltaTag = "";
        if (!isEquipped && compareAgainst is not null)
        {
            float baseDiff = effBase - compareAgainst.EffectiveBaseStatValue;
            if (MathF.Abs(baseDiff) >= 0.1f)
            {
                if (item.Slot == EquipmentSlot.Relic)
                {
                    float apDiff = MathF.Max(1f, effBase * 0.25f) - MathF.Max(1f, compareAgainst.EffectiveBaseStatValue * 0.25f);
                    string col = baseDiff > 0f ? "#5ee27a" : "#ff6464";
                    string hpSign = baseDiff > 0f ? "+" : "";
                    string apSign = apDiff > 0f ? "+" : "";
                    baseDeltaTag = $" [color={col}]({hpSign}{baseDiff:0.#} HP / {apSign}{apDiff:0.#} AP)[/color]";
                }
                else
                {
                    baseDeltaTag = baseDiff > 0f
                        ? $" [color=#5ee27a](+{baseDiff:0.#}{suffixUnit})[/color]"
                        : $" [color=#ff6464]({baseDiff:0.#}{suffixUnit})[/color]";
                }
            }
        }
        sb.AppendLine($"[b][color=#ffd257]{baseStatLabel}[/color][/b]{baseDeltaTag}");

        if (temperedAffix is not null)
        {
            float effTemperVal = item.GetEffectiveAffixValue(temperedAffix);
            string formattedTemper = FormatColoredAffixLine(temperedAffix.StatId, effTemperVal, "5ce8ff", "d8f6ff");
            sb.AppendLine($"[color=#61dbf5][b]★ Tempered:[/b][/color] {formattedTemper} [color=#7aa6b8][lb]Tier {temperedAffix.Tier} • 1/1[rb][/color]");
        }

        bool hasNaturalAffixes = false;
        if (item.Affixes is { Count: > 0 })
        {
            foreach (ItemAffix affix in item.Affixes)
            {
                if (affix.IsCrafted)
                {
                    continue;
                }

                hasNaturalAffixes = true;
                float effVal = item.GetEffectiveAffixValue(affix);
                string coloredAffix = FormatColoredAffixLine(affix.StatId, effVal, "5ee27a", "e8eef8");
                sb.AppendLine($"[color=#8fa4c4]•[/color] {coloredAffix} [color=#848a94][lb]T{affix.Tier}[rb][/color]");
            }
        }

        if (!hasNaturalAffixes)
        {
            sb.AppendLine("[color=#8b8981]No natural rolled affixes.[/color]");
        }

        if (!string.IsNullOrWhiteSpace(item.MythicLoreText))
        {
            sb.AppendLine();
            string loreHex = item.Rarity == ItemRarity.Mythic ? "e28ad0" : "e5c46b";
            sb.AppendLine($"[i][color=#{loreHex}]\"{EscapeBbcode(item.MythicLoreText)}\"[/color][/i]");
        }

        return sb.ToString();
    }

    private static string FormatColoredAffixLine(string statId, float value, string valueHex, string labelHex)
    {
        string raw = LootGenerator.FormatStatLabel(statId, value);
        int sp = raw.IndexOf(' ');
        if (sp > 0)
        {
            string numPart = EscapeBbcode(raw[..sp]);
            string namePart = EscapeBbcode(raw[(sp + 1)..]);
            return $"[b][color=#{valueHex}]{numPart}[/color][/b] [color=#{labelHex}]{namePart}[/color]";
        }
        return $"[b][color=#{valueHex}]{EscapeBbcode(raw)}[/color][/b]";
    }

    private static string FormatSignedDelta(float delta, float pct, string format)
    {
        if (MathF.Abs(delta) < 0.05f)
        {
            return $"[color=#96948c]= {0f.ToString(format)}[/color]";
        }

        string col = delta > 0f ? "5ee27a" : "ff6464";
        string arrow = delta > 0f ? "▲ +" : "▼ ";
        string pctTxt = MathF.Abs(pct) >= 0.05f ? $" ({pct:+0.0;-0.0;0}%)" : "";
        return $"[b][color=#{col}]{arrow}{delta.ToString(format)}{pctTxt}[/color][/b]";
    }

    private static void AppendCompactSubDelta(
        List<string> dest,
        string label,
        float delta,
        string format,
        string unit = "")
    {
        if (MathF.Abs(delta) < 0.05f)
        {
            return;
        }

        string col = delta > 0f ? "5ee27a" : "ff6464";
        string sign = delta > 0f ? "+" : "";
        dest.Add($"[color=#{col}]{sign}{delta.ToString(format)}{unit} {label}[/color]");
    }

    public static string EscapeBbcode(string text)
    {
        return text
            .Replace("[", "\u0001")
            .Replace("]", "[rb]")
            .Replace("\u0001", "[lb]");
    }
}
