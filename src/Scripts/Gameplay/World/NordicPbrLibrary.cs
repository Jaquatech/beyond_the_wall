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

    private static Texture2D? _mossAlb;
    private static Texture2D? _mossNor;
    private static Texture2D? _mossRgh;
    private static Texture2D? _rockAlb;
    private static Texture2D? _rockNor;
    private static Texture2D? _rockRgh;
    private static Texture2D? _snowAlb;
    private static Texture2D? _snowNor;
    private static Texture2D? _snowRgh;
    private static Texture2D? _trailAlb;
    private static Texture2D? _trailNor;
    private static Texture2D? _trailRgh;
    private static Shader? _dungeonTerrainShader;
    private static Shader? _routamuuriWallShader;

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
        (Texture2D? trailAlb, Texture2D? trailNor, Texture2D? trailRgh) = isHeadless
            ? (null, null, null)
            : LoadStandardTextureSet("gravelly_sand");

        _mossAlb = mossAlb;
        _mossNor = mossNor;
        _mossRgh = mossRgh;
        _rockAlb = rockAlb;
        _rockNor = rockNor;
        _rockRgh = rockRgh;
        _snowAlb = snowAlb;
        _snowNor = snowNor;
        _snowRgh = snowRgh;
        _trailAlb = trailAlb;
        _trailNor = trailNor;
        _trailRgh = trailRgh;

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
            albedoTint: new Color(0.86f, 0.91f, 0.94f),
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
            albedoTint: new Color(0.98f, 0.99f, 1.00f),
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

    /// <summary>
    /// Creates a triplanar 4-layer PBR terrain material blending forest moss/needles, gravel cobble trail,
    /// wind-packed snow drifts, and granite canyon cliffs using cached CC0 1K textures and world-space normals.
    /// </summary>
    public static Material CreateDungeonTerrainMaterial(Color floorTint, Color pathTint, Color cliffTint, float snowAmount)
    {
        EnsureInitialized();

        if (_mossAlb is null || _rockAlb is null || _snowAlb is null || _trailAlb is null)
        {
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Roughness = 0.88f,
                Metallic = 0.04f
            };
        }

        _dungeonTerrainShader ??= new Shader
        {
            Code = """
shader_type spatial;

uniform sampler2D moss_alb : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D moss_nor : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D moss_rgh : filter_linear_mipmap, repeat_enable;

uniform sampler2D rock_alb : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_nor : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rgh : filter_linear_mipmap, repeat_enable;

uniform sampler2D snow_alb : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D snow_nor : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D snow_rgh : filter_linear_mipmap, repeat_enable;

uniform sampler2D trail_alb : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D trail_nor : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D trail_rgh : filter_linear_mipmap, repeat_enable;

uniform vec3 u_floor_tint = vec3(0.7, 0.7, 0.7);
uniform vec3 u_path_tint = vec3(0.6, 0.6, 0.6);
uniform vec3 u_cliff_tint = vec3(0.45, 0.48, 0.52);
uniform float u_snow_amount = 0.45;

varying vec3 v_world_pos;
varying vec3 v_world_n;
varying vec4 v_col;

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
    v_col = COLOR;
}

vec3 unpack_n2(vec2 uv, sampler2D tex) {
    return texture(tex, uv).xyz * 2.0 - 1.0;
}

void fragment() {
    vec3 wn = normalize(v_world_n);
    vec3 tw = pow(abs(wn), vec3(4.0));
    tw /= max(tw.x + tw.y + tw.z, 0.0001);

    vec2 uv_moss = v_world_pos.xz * 0.14;
    vec2 uv_trail = v_world_pos.xz * 0.17;
    vec2 uv_snow = v_world_pos.xz * 0.11;

    vec3 moss_c = texture(moss_alb, uv_moss).rgb * u_floor_tint;
    vec3 moss_n_raw = unpack_n2(uv_moss, moss_nor);
    vec3 moss_bump = vec3(moss_n_raw.x, 0.0, moss_n_raw.y);
    float moss_r = texture(moss_rgh, uv_moss).r;

    vec3 trail_c = texture(trail_alb, uv_trail).rgb * u_path_tint;
    vec3 trail_n_raw = unpack_n2(uv_trail, trail_nor);
    vec3 trail_bump = vec3(trail_n_raw.x, 0.0, trail_n_raw.y);
    float trail_r = texture(trail_rgh, uv_trail).r;

    vec3 snow_c = texture(snow_alb, uv_snow).rgb * vec3(0.84, 0.89, 0.96);
    vec3 snow_n_raw = unpack_n2(uv_snow, snow_nor);
    vec3 snow_bump = vec3(snow_n_raw.x, 0.0, snow_n_raw.y);
    float snow_r = texture(snow_rgh, uv_snow).r;

    float rs = 0.095;
    vec2 uv_rx = v_world_pos.zy * rs;
    vec2 uv_ry = v_world_pos.xz * rs;
    vec2 uv_rz = v_world_pos.xy * rs;
    vec3 rock_c = (
        texture(rock_alb, uv_rx).rgb * tw.x +
        texture(rock_alb, uv_ry).rgb * tw.y +
        texture(rock_alb, uv_rz).rgb * tw.z
    ) * u_cliff_tint;
    vec3 rnx = unpack_n2(uv_rx, rock_nor);
    vec3 rny = unpack_n2(uv_ry, rock_nor);
    vec3 rnz = unpack_n2(uv_rz, rock_nor);
    vec3 rock_bump = vec3(0.0, rnx.y, rnx.x) * tw.x + vec3(rny.x, 0.0, rny.y) * tw.y + vec3(rnz.x, rnz.y, 0.0) * tw.z;
    float rock_r = texture(rock_rgh, uv_rx).r * tw.x + texture(rock_rgh, uv_ry).r * tw.y + texture(rock_rgh, uv_rz).r * tw.z;

    float macro = 0.5 + 0.5 * sin(v_world_pos.x * 0.075 + cos(v_world_pos.z * 0.068)) * cos(v_world_pos.z * 0.091 - sin(v_world_pos.x * 0.052));
    float path_w = smoothstep(0.15, 0.85, v_col.a);
    float snow_drift = clamp(
        (smoothstep(0.50, 0.86, macro) * u_snow_amount * (1.0 - path_w * 0.55)) +
        smoothstep(11.5, 19.5, v_world_pos.y + macro * 3.0) * 0.65,
        0.0, 0.85
    );
    float cliff_w = 1.0 - smoothstep(0.56, 0.84, abs(wn.y));

    vec3 floor_c = mix(moss_c, trail_c, path_w);
    vec3 floor_bump = mix(moss_bump, trail_bump, path_w);
    float floor_r = mix(moss_r, trail_r, path_w);

    vec3 ground_c = mix(floor_c, snow_c, snow_drift);
    vec3 ground_bump = mix(floor_bump, snow_bump, snow_drift);
    float ground_r = mix(floor_r, snow_r, snow_drift);

    vec3 final_c = mix(ground_c, rock_c, cliff_w);
    final_c *= mix(vec3(0.86), v_col.rgb * 1.55, 0.42) * mix(0.88, 1.12, macro);

    vec3 bump_world = mix(ground_bump * 1.25, rock_bump * 1.50, cliff_w);
    vec3 final_wn = normalize(wn + bump_world);
    NORMAL = normalize((VIEW_MATRIX * vec4(final_wn, 0.0)).xyz);

    ALBEDO = final_c;
    ROUGHNESS = clamp(mix(ground_r, rock_r, cliff_w), 0.35, 0.96);
    METALLIC = 0.03;
}
"""
        };

        var smat = new ShaderMaterial { Shader = _dungeonTerrainShader };
        smat.SetShaderParameter("moss_alb", _mossAlb);
        if (_mossNor is not null) smat.SetShaderParameter("moss_nor", _mossNor);
        if (_mossRgh is not null) smat.SetShaderParameter("moss_rgh", _mossRgh);
        smat.SetShaderParameter("rock_alb", _rockAlb);
        if (_rockNor is not null) smat.SetShaderParameter("rock_nor", _rockNor);
        if (_rockRgh is not null) smat.SetShaderParameter("rock_rgh", _rockRgh);
        smat.SetShaderParameter("snow_alb", _snowAlb);
        if (_snowNor is not null) smat.SetShaderParameter("snow_nor", _snowNor);
        if (_snowRgh is not null) smat.SetShaderParameter("snow_rgh", _snowRgh);
        smat.SetShaderParameter("trail_alb", _trailAlb);
        if (_trailNor is not null) smat.SetShaderParameter("trail_nor", _trailNor);
        if (_trailRgh is not null) smat.SetShaderParameter("trail_rgh", _trailRgh);
        smat.SetShaderParameter("u_floor_tint", new Vector3(floorTint.R, floorTint.G, floorTint.B));
        smat.SetShaderParameter("u_path_tint", new Vector3(pathTint.R, pathTint.G, pathTint.B));
        smat.SetShaderParameter("u_cliff_tint", new Vector3(cliffTint.R, cliffTint.G, cliffTint.B));
        smat.SetShaderParameter("u_snow_amount", Mathf.Clamp(snowAmount, 0f, 1f));
        return smat;
    }

    /// <summary>
    /// Routamuuri Black Wall material: world-space megalithic basalt courses with glowing icy-cyan light
    /// seeping out of the joints between the stones (title-keyart style), strongest around the Gate.
    /// </summary>
    public static Material CreateRoutamuuriWallMaterial()
    {
        EnsureInitialized();
        if (_rockAlb is null)
        {
            return BlackRoutamuuriStone;
        }

        _routamuuriWallShader ??= new Shader
        {
            Code = """
shader_type spatial;

uniform sampler2D rock_alb : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_nor : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D rock_rgh : filter_linear_mipmap, repeat_enable;

varying vec3 v_world_pos;
varying vec3 v_world_n;

void vertex() {
    v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    v_world_n = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x),
               mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

vec3 unpack_n2(vec2 uv, sampler2D tex) {
    return texture(tex, uv).xyz * 2.0 - 1.0;
}

void fragment() {
    vec3 wn = normalize(v_world_n);
    vec3 tw = pow(abs(wn), vec3(4.0));
    tw /= max(tw.x + tw.y + tw.z, 0.0001);

    float rs = 0.12;
    vec2 uv_x = v_world_pos.zy * rs;
    vec2 uv_y = v_world_pos.xz * rs;
    vec2 uv_z = v_world_pos.xy * rs;
    vec3 rock_c = texture(rock_alb, uv_x).rgb * tw.x + texture(rock_alb, uv_y).rgb * tw.y + texture(rock_alb, uv_z).rgb * tw.z;
    vec3 nx = unpack_n2(uv_x, rock_nor);
    vec3 ny = unpack_n2(uv_y, rock_nor);
    vec3 nz = unpack_n2(uv_z, rock_nor);
    vec3 rock_bump = vec3(0.0, nx.y, nx.x) * tw.x + vec3(ny.x, 0.0, ny.y) * tw.y + vec3(nz.x, nz.y, 0.0) * tw.z;
    float rock_r = texture(rock_rgh, uv_x).r * tw.x + texture(rock_rgh, uv_y).r * tw.y + texture(rock_rgh, uv_z).r * tw.z;

    float side = step(abs(wn.z), abs(wn.x));
    float h = mix(v_world_pos.x, v_world_pos.z, side);
    vec2 p = vec2(h, v_world_pos.y);
    p += vec2(vnoise(p * 0.35) - 0.5, vnoise(p * 0.35 + 17.0) - 0.5) * 0.45;

    float bw = 3.85;
    float bh = 2.15;
    float row = floor(p.y / bh);
    float off = mod(row, 2.0) * 0.5 * bw + hash21(vec2(row, 3.0)) * bw;
    float colf = (p.x + off) / bw;
    float col = floor(colf);
    vec2 cell = vec2(colf - col, p.y / bh - row);
    vec2 id = vec2(col, row);
    float rnd = hash21(id);

    vec2 d = min(cell, 1.0 - cell) * vec2(bw, bh);
    float edge = min(d.x, d.y);
    float mortar = 1.0 - smoothstep(0.015, 0.11, edge);
    float joint = 1.0 - smoothstep(0.008, 0.075, edge);

    float vein = vnoise(id * 0.9 + 3.1) * 0.6 + vnoise(p * 0.22) * 0.4;
    float joint_on = smoothstep(0.50, 0.78, vein) * (0.25 + 0.75 * step(0.38, hash21(id + 9.0)));
    float crack_v = smoothstep(0.94, 1.0, vnoise(vec2(p.x * 2.4, p.y * 0.15)));
    float gate_prox = exp(-pow(abs(v_world_pos.x) / 28.0, 1.85));
    float pulse = 0.86 + 0.14 * sin(TIME * 1.45 + v_world_pos.x * 0.18 + v_world_pos.y * 0.22);
    float side_mask = 1.0 - smoothstep(0.65, 0.90, abs(wn.y));

    float glow_strength = (joint * joint_on * (0.14 + 0.86 * gate_prox) + crack_v * (0.12 + 0.88 * gate_prox) * 0.55) * pulse * side_mask;
    float tight_crack = 1.0 - smoothstep(0.0, 0.024, edge);

    vec3 base = rock_c * vec3(0.22, 0.25, 0.32) * mix(0.72, 1.18, rnd);
    base *= mix(1.0, 0.35, mortar);
    float ledge = smoothstep(0.55, 0.88, wn.y);
    base = mix(base, vec3(0.76, 0.84, 0.92), ledge * 0.75);

    vec3 final_wn = normalize(wn + rock_bump * 1.4);
    NORMAL = normalize((VIEW_MATRIX * vec4(final_wn, 0.0)).xyz);

    ALBEDO = base;
    ROUGHNESS = clamp(rock_r * 0.9 + 0.1, 0.35, 0.95);
    METALLIC = 0.04;
    EMISSION = mix(vec3(0.10, 0.56, 0.80), vec3(0.42, 0.88, 1.0), tight_crack) * (glow_strength * 1.15);
}
"""
        };

        var smat = new ShaderMaterial { Shader = _routamuuriWallShader };
        smat.SetShaderParameter("rock_alb", _rockAlb);
        if (_rockNor is not null) smat.SetShaderParameter("rock_nor", _rockNor);
        if (_rockRgh is not null) smat.SetShaderParameter("rock_rgh", _rockRgh);
        return smat;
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
