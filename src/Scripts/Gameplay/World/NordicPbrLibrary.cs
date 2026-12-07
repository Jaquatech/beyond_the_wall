using System;
using System.IO;
using Godot;
using TokisanGames;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Loads CC0 1K PBR texture sets from <c>res://Assets/Textures/PBR/</c> (with procedural fallback for headless tests)
/// and provides cached triplanar normal-mapped Nordic materials inspired by HD Valheim, plus packed RGBA8
/// <see cref="Terrain3DTextureAsset"/> layers for Terrain3D height-blended splatting.
/// </summary>
public static class NordicPbrLibrary
{
    private const string PbrDir = "res://Assets/Textures/PBR";

    private static bool _initialized;

    public static StandardMaterial3D TimberPlanks { get; private set; } = null!;
    public static StandardMaterial3D DarkRoofTimber { get; private set; } = null!;
    public static StandardMaterial3D GraniteRock { get; private set; } = null!;
    public static StandardMaterial3D MossyGraniteRock { get; private set; } = null!;
    public static StandardMaterial3D BlackRoutamuuriStone { get; private set; } = null!;
    public static StandardMaterial3D PineBark { get; private set; } = null!;
    public static StandardMaterial3D BirchWhiteBark { get; private set; } = null!;
    public static StandardMaterial3D DeadMireBark { get; private set; } = null!;
    public static StandardMaterial3D PineNeedles { get; private set; } = null!;
    public static StandardMaterial3D FrostedPineNeedles { get; private set; } = null!;
    public static StandardMaterial3D RuskaGoldLeaves { get; private set; } = null!;
    public static StandardMaterial3D RuskaCopperLeaves { get; private set; } = null!;
    public static StandardMaterial3D ArcticSnowCap { get; private set; } = null!;
    public static StandardMaterial3D ForgedIronArmor { get; private set; } = null!;
    public static StandardMaterial3D DarkSteelPlate { get; private set; } = null!;
    public static StandardMaterial3D WeatheredLeather { get; private set; } = null!;
    public static StandardMaterial3D NordicWolfPelt { get; private set; } = null!;
    public static StandardMaterial3D TietajaRunicCloth { get; private set; } = null!;

    public static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }
        _initialized = true;

        bool isHeadless = string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

        (Texture2D? woodAlb, Texture2D? woodNor, Texture2D? woodRgh) = isHeadless
            ? (null, null, null)
            : LoadStandardTextureSet("wood_planks_dirt");
        (Texture2D? rockAlb, Texture2D? rockNor, Texture2D? rockRgh) = isHeadless
            ? (null, null, null)
            : LoadStandardTextureSet("rock_face_03");
        (Texture2D? barkAlb, Texture2D? barkNor, Texture2D? barkRgh) = isHeadless
            ? (null, null, null)
            : LoadStandardTextureSet("bark_brown_02");
        (Texture2D? mossAlb, Texture2D? mossNor, Texture2D? mossRgh) = isHeadless
            ? (null, null, null)
            : LoadStandardTextureSet("forrest_ground_01");
        (Texture2D? snowAlb, Texture2D? snowNor, Texture2D? snowRgh) = isHeadless
            ? (null, null, null)
            : LoadStandardTextureSet("snow_02");

        TimberPlanks = CreateTriplanarPbr(
            new Color(0.68f, 0.56f, 0.44f),
            woodAlb, woodNor, woodRgh,
            uvScale: 0.34f, roughness: 0.88f, normalScale: 1.20f);

        DarkRoofTimber = CreateTriplanarPbr(
            new Color(0.38f, 0.33f, 0.30f),
            woodAlb, woodNor, woodRgh,
            uvScale: 0.42f, roughness: 0.92f, normalScale: 1.25f);

        GraniteRock = CreateTriplanarPbr(
            new Color(0.46f, 0.49f, 0.54f),
            rockAlb, rockNor, rockRgh,
            uvScale: 0.22f, roughness: 0.86f, normalScale: 1.38f);

        MossyGraniteRock = CreateTriplanarPbr(
            new Color(0.36f, 0.43f, 0.38f),
            rockAlb, rockNor, rockRgh,
            uvScale: 0.24f, roughness: 0.89f, normalScale: 1.32f);

        BlackRoutamuuriStone = CreateTriplanarPbr(
            new Color(0.20f, 0.23f, 0.30f),
            rockAlb, rockNor, rockRgh,
            uvScale: 0.14f, roughness: 0.76f, normalScale: 1.45f, metallic: 0.14f);

        PineBark = CreateTriplanarPbr(
            new Color(0.40f, 0.29f, 0.22f),
            barkAlb, barkNor, barkRgh,
            uvScale: 0.55f, roughness: 0.92f, normalScale: 1.28f);

        BirchWhiteBark = CreateTriplanarPbr(
            new Color(0.84f, 0.83f, 0.81f),
            barkAlb, barkNor, barkRgh,
            uvScale: 0.50f, roughness: 0.84f, normalScale: 0.85f);

        DeadMireBark = CreateTriplanarPbr(
            new Color(0.40f, 0.42f, 0.45f),
            barkAlb, barkNor, barkRgh,
            uvScale: 0.52f, roughness: 0.93f, normalScale: 1.15f);

        PineNeedles = CreateTriplanarPbr(
            new Color(0.11f, 0.23f, 0.16f),
            mossAlb, mossNor, mossRgh,
            uvScale: 0.55f, roughness: 0.86f, normalScale: 0.98f, backlight: new Color(0.05f, 0.11f, 0.07f));

        FrostedPineNeedles = CreateTriplanarPbr(
            new Color(0.24f, 0.36f, 0.37f),
            mossAlb, mossNor, mossRgh,
            uvScale: 0.55f, roughness: 0.82f, normalScale: 0.98f, backlight: new Color(0.09f, 0.15f, 0.16f));

        RuskaGoldLeaves = CreateTriplanarPbr(
            new Color(0.76f, 0.53f, 0.20f),
            mossAlb, mossNor, mossRgh,
            uvScale: 0.62f, roughness: 0.80f, normalScale: 0.88f, backlight: new Color(0.28f, 0.18f, 0.05f));

        RuskaCopperLeaves = CreateTriplanarPbr(
            new Color(0.68f, 0.31f, 0.15f),
            mossAlb, mossNor, mossRgh,
            uvScale: 0.62f, roughness: 0.82f, normalScale: 0.88f, backlight: new Color(0.26f, 0.10f, 0.04f));

        ArcticSnowCap = CreateTriplanarPbr(
            new Color(0.84f, 0.90f, 0.98f),
            snowAlb, snowNor, snowRgh,
            uvScale: 0.32f, roughness: 0.58f, normalScale: 0.95f);
        ArcticSnowCap.RimEnabled = true;
        ArcticSnowCap.Rim = 0.36f;
        ArcticSnowCap.RimTint = 0.22f;

        ForgedIronArmor = CreateTriplanarPbr(
            new Color(0.46f, 0.49f, 0.54f),
            rockAlb, rockNor, rockRgh,
            uvScale: 1.45f, roughness: 0.38f, normalScale: 0.65f, metallic: 0.86f);

        DarkSteelPlate = CreateTriplanarPbr(
            new Color(0.24f, 0.26f, 0.30f),
            rockAlb, rockNor, rockRgh,
            uvScale: 1.55f, roughness: 0.42f, normalScale: 0.75f, metallic: 0.88f);

        WeatheredLeather = CreateTriplanarPbr(
            new Color(0.34f, 0.22f, 0.14f),
            barkAlb, barkNor, barkRgh,
            uvScale: 1.20f, roughness: 0.82f, normalScale: 0.70f);

        NordicWolfPelt = CreateTriplanarPbr(
            new Color(0.32f, 0.31f, 0.30f),
            mossAlb, mossNor, mossRgh,
            uvScale: 1.65f, roughness: 0.94f, normalScale: 1.25f);

        TietajaRunicCloth = CreateTriplanarPbr(
            new Color(0.16f, 0.25f, 0.40f),
            mossAlb, mossNor, mossRgh,
            uvScale: 1.80f, roughness: 0.86f, normalScale: 0.60f);
    }

    /// <summary>
    /// Populates the 4 Terrain3D PBR texture slots (0: Forest Ground, 1: Granite Cliff, 2: Arctic Snow, 3: Gravel Trail)
    /// using packed 1024x1024 RGBA8 Albedo+Height and NormalGL+Roughness textures.
    /// </summary>
    public static bool TryConfigureTerrain3DAssets(Terrain3DAssets assets)
    {
        Terrain3DTextureAsset? forest = TryBuildPackedTerrainSlot(
            id: 0,
            name: "Nordic Forest Moss & Needles",
            slug: "forrest_ground_01",
            albedoTint: new Color(0.88f, 0.94f, 0.86f),
            uvScale: 0.14,
            normalDepth: 1.20,
            detilingRot: 0.18);

        Terrain3DTextureAsset? rock = TryBuildPackedTerrainSlot(
            id: 1,
            name: "Lapland Lichen Granite",
            slug: "rock_face_03",
            albedoTint: new Color(0.86f, 0.90f, 0.95f),
            uvScale: 0.09,
            normalDepth: 1.40,
            detilingRot: 0.12);

        Terrain3DTextureAsset? snow = TryBuildPackedTerrainSlot(
            id: 2,
            name: "Wind-Packed Arctic Snow",
            slug: "snow_02",
            albedoTint: new Color(0.95f, 0.97f, 1.00f),
            uvScale: 0.11,
            normalDepth: 0.95,
            detilingRot: 0.22);

        Terrain3DTextureAsset? trail = TryBuildPackedTerrainSlot(
            id: 3,
            name: "Wet Slate Frontier Cobble",
            slug: "gravelly_sand",
            albedoTint: new Color(0.84f, 0.86f, 0.92f),
            uvScale: 0.16,
            normalDepth: 1.15,
            detilingRot: 0.15);

        if (forest is null || rock is null || snow is null || trail is null)
        {
            return false;
        }

        assets.ClearTextures(update: false);
        assets.SetTextureAsset(0, forest);
        assets.SetTextureAsset(1, rock);
        assets.SetTextureAsset(2, snow);
        assets.SetTextureAsset(3, trail);
        assets.UpdateTextureList();
        return true;
    }

    private static Terrain3DTextureAsset? TryBuildPackedTerrainSlot(
        long id,
        string name,
        string slug,
        Color albedoTint,
        double uvScale,
        double normalDepth,
        double detilingRot)
    {
        Image? diff = TryLoadRawImage($"{slug}_Diffuse.jpg");
        Image? nor = TryLoadRawImage($"{slug}_nor_gl.jpg");
        Image? rgh = TryLoadRawImage($"{slug}_Rough.jpg");

        if (diff is null || nor is null || rgh is null)
        {
            return null;
        }

        const int targetSize = 1024;
        EnsureSizeAndFormat(diff, targetSize, Image.Format.Rgb8);
        EnsureSizeAndFormat(nor, targetSize, Image.Format.Rgb8);
        EnsureSizeAndFormat(rgh, targetSize, Image.Format.R8);

        byte[] diffBytes = diff.GetData();
        byte[] norBytes = nor.GetData();
        byte[] rghBytes = rgh.GetData();

        int pixelCount = targetSize * targetSize;
        byte[] packedAlbedoHeight = new byte[pixelCount * 4];
        byte[] packedNormalRough = new byte[pixelCount * 4];

        for (int i = 0; i < pixelCount; i++)
        {
            int i3 = i * 3;
            int i4 = i * 4;

            byte r = diffBytes[i3];
            byte g = diffBytes[i3 + 1];
            byte b = diffBytes[i3 + 2];
            // Perceptual luminance stored in Alpha for crisp Terrain3D height-blending between moss, stones & snow!
            int lum = (r * 77 + g * 150 + b * 29) >> 8;

            packedAlbedoHeight[i4] = r;
            packedAlbedoHeight[i4 + 1] = g;
            packedAlbedoHeight[i4 + 2] = b;
            packedAlbedoHeight[i4 + 3] = (byte)Math.Clamp(lum, 8, 248);

            packedNormalRough[i4] = norBytes[i3];
            packedNormalRough[i4 + 1] = norBytes[i3 + 1];
            packedNormalRough[i4 + 2] = norBytes[i3 + 2];
            packedNormalRough[i4 + 3] = rghBytes[i];
        }

        Image albImg = Image.CreateFromData(targetSize, targetSize, useMipmaps: false, Image.Format.Rgba8, packedAlbedoHeight);
        Image norImg = Image.CreateFromData(targetSize, targetSize, useMipmaps: false, Image.Format.Rgba8, packedNormalRough);
        albImg.GenerateMipmaps();
        norImg.GenerateMipmaps();

        Terrain3DTextureAsset asset = Terrain3DTextureAsset.Instantiate();
        asset.Id = id;
        asset.Name = name;
        asset.AlbedoColor = albedoTint;
        asset.AlbedoTexture = ImageTexture.CreateFromImage(albImg);
        asset.NormalTexture = ImageTexture.CreateFromImage(norImg);
        asset.UvScale = uvScale;
        asset.NormalDepth = normalDepth;
        asset.DetilingRotation = detilingRot;
        return asset;
    }

    private static StandardMaterial3D CreateTriplanarPbr(
        Color tint,
        Texture2D? albedo,
        Texture2D? normal,
        Texture2D? roughnessTex,
        float uvScale,
        float roughness,
        float normalScale,
        float metallic = 0.0f,
        Color? backlight = null)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = tint,
            AlbedoTexture = albedo,
            Roughness = roughness,
            Metallic = metallic,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = false,
            Uv1Scale = new Vector3(uvScale, uvScale, uvScale),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };

        if (normal is not null)
        {
            mat.NormalEnabled = true;
            mat.NormalTexture = normal;
            mat.NormalScale = normalScale;
        }

        if (roughnessTex is not null)
        {
            mat.RoughnessTexture = roughnessTex;
            mat.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red;
        }

        if (backlight is { } bl)
        {
            mat.BacklightEnabled = true;
            mat.Backlight = bl;
        }

        return mat;
    }

    private static (Texture2D? Albedo, Texture2D? Normal, Texture2D? Rough) LoadStandardTextureSet(string slug)
    {
        Image? diff = TryLoadRawImage($"{slug}_Diffuse.jpg");
        Image? nor = TryLoadRawImage($"{slug}_nor_gl.jpg");
        Image? rgh = TryLoadRawImage($"{slug}_Rough.jpg");

        Texture2D? albTex = null;
        Texture2D? norTex = null;
        Texture2D? rghTex = null;

        if (diff is not null)
        {
            diff.GenerateMipmaps();
            albTex = ImageTexture.CreateFromImage(diff);
        }
        if (nor is not null)
        {
            nor.GenerateMipmaps();
            norTex = ImageTexture.CreateFromImage(nor);
        }
        if (rgh is not null)
        {
            rgh.GenerateMipmaps();
            rghTex = ImageTexture.CreateFromImage(rgh);
        }

        return (albTex, norTex, rghTex);
    }

    private static Image? TryLoadRawImage(string fileName)
    {
        string resPath = $"{PbrDir}/{fileName}";
        string globalPath = ProjectSettings.GlobalizePath(resPath);
        if (File.Exists(globalPath))
        {
            Image img = new Image();
            Error err = img.Load(globalPath);
            if (err == Error.Ok && !img.IsEmpty())
            {
                return img;
            }
        }

        if (Godot.FileAccess.FileExists(resPath))
        {
            byte[] bytes = Godot.FileAccess.GetFileAsBytes(resPath);
            if (bytes.Length > 0)
            {
                Image img = new Image();
                Error err = fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    ? img.LoadPngFromBuffer(bytes)
                    : img.LoadJpgFromBuffer(bytes);
                if (err == Error.Ok && !img.IsEmpty())
                {
                    return img;
                }
            }
        }

        if (ResourceLoader.Exists(resPath) && GD.Load<Texture2D>(resPath) is { } tex)
        {
            Image? imported = tex.GetImage();
            if (imported is not null && !imported.IsEmpty())
            {
                return imported;
            }
        }

        return null;
    }

    private static void EnsureSizeAndFormat(Image img, int size, Image.Format format)
    {
        if (img.GetWidth() != size || img.GetHeight() != size)
        {
            img.Resize(size, size, Image.Interpolation.Bilinear);
        }
        if (img.GetFormat() != format)
        {
            img.Convert(format);
        }
    }
}
