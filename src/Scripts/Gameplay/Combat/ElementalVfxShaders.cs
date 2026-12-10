using System;
using Godot;

namespace BeyondTheWall.Gameplay.Combat;

/// <summary>
/// Cached native Godot 4.7 Forward+ procedural particle textures, color/scale ramps, and
/// spatial shaders (<c>LightningPlasmaShader</c>, <c>VolumetricFireShader</c>,
/// <c>CrystallineFrostShader</c>) for rich elemental VFX with zero external plugins or <c>.pck</c> bloat.
/// Safe no-op in <c>--headless</c> verification mode.
/// </summary>
public static class ElementalVfxShaders
{
    private static bool _initialized;

    public static ImageTexture? SoftGlowTex { get; private set; }
    public static ImageTexture? SparkStreakTex { get; private set; }
    public static ImageTexture? FlameWispTex { get; private set; }
    public static ImageTexture? FrostCrystalTex { get; private set; }

    public static GradientTexture1D? LightningSparkRamp { get; private set; }
    public static GradientTexture1D? FireFlameRamp { get; private set; }
    public static GradientTexture1D? FireSmokeRamp { get; private set; }
    public static GradientTexture1D? FrostMistRamp { get; private set; }

    public static CurveTexture? BurstShrinkCurve { get; private set; }
    public static CurveTexture? SmokeExpandCurve { get; private set; }

    private static Shader? _lightningPlasmaShader;
    private static Shader? _volumetricFireShader;
    private static Shader? _crystallineFrostShader;
    private static Shader? _runicBarrierShader;

    /// <summary>
    /// Builds and caches all procedural particle textures, lifetime gradients, and elemental shaders once.
    /// </summary>
    public static void EnsureInitialized()
    {
        if (_initialized || RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        _initialized = true;

        SoftGlowTex = BuildSoftGlowTexture(128);
        SparkStreakTex = BuildSparkStreakTexture(128);
        FlameWispTex = BuildFlameWispTexture(128);
        FrostCrystalTex = BuildFrostCrystalTexture(128);

        LightningSparkRamp = BuildGradientRamp(
            (0.00f, new Color(1.00f, 1.00f, 1.00f, 1.00f)),
            (0.32f, new Color(0.35f, 0.92f, 1.00f, 0.94f)),
            (0.75f, new Color(0.38f, 0.56f, 1.00f, 0.52f)),
            (1.00f, new Color(0.42f, 0.22f, 1.00f, 0.00f)));

        FireFlameRamp = BuildGradientRamp(
            (0.00f, new Color(1.00f, 0.96f, 0.72f, 1.00f)),
            (0.28f, new Color(1.00f, 0.54f, 0.12f, 0.92f)),
            (0.72f, new Color(0.88f, 0.20f, 0.04f, 0.54f)),
            (1.00f, new Color(0.55f, 0.06f, 0.02f, 0.00f)));

        FireSmokeRamp = BuildGradientRamp(
            (0.00f, new Color(0.24f, 0.18f, 0.15f, 0.00f)),
            (0.20f, new Color(0.14f, 0.12f, 0.12f, 0.54f)),
            (0.68f, new Color(0.09f, 0.09f, 0.10f, 0.36f)),
            (1.00f, new Color(0.07f, 0.07f, 0.08f, 0.00f)));

        FrostMistRamp = BuildGradientRamp(
            (0.00f, new Color(0.92f, 0.98f, 1.00f, 0.00f)),
            (0.22f, new Color(0.56f, 0.92f, 1.00f, 0.78f)),
            (0.70f, new Color(0.36f, 0.78f, 0.98f, 0.44f)),
            (1.00f, new Color(0.26f, 0.62f, 0.95f, 0.00f)));

        BurstShrinkCurve = BuildScaleCurve(1.0f, 0.15f);
        SmokeExpandCurve = BuildScaleCurve(0.45f, 1.85f);

        _lightningPlasmaShader = new Shader
        {
            Code = """
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 u_primary : source_color = vec4(0.32, 0.94, 1.0, 1.0);
uniform float u_energy = 6.5;
uniform float u_jitter = 0.045;
uniform float u_fade = 1.0;

void vertex() {
    float end_pin = sin(clamp(UV.y, 0.0, 1.0) * 3.14159265);
    float arc_a = sin(UV.y * 28.0 + TIME * 52.0 + VERTEX.x * 11.0);
    float arc_b = cos(UV.y * 47.0 - TIME * 68.0 + VERTEX.z * 13.0);
    vec3 world_seed = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    float jitter = (arc_a * 0.65 + arc_b * 0.35 + 0.25 * sin(world_seed.y * 9.0 + TIME * 37.0));
    VERTEX += NORMAL * (jitter * u_jitter * end_pin);
}

void fragment() {
    float radial = clamp(1.0 - abs(UV.x * 2.0 - 1.0), 0.0, 1.0);
    float core = pow(radial, 2.6);
    float corona = pow(radial, 1.15);
    float pulse = 0.72 + 0.28 * sin(UV.y * 34.0 - TIME * 48.0) * cos(UV.y * 19.0 + TIME * 31.0);
    float flicker = 0.86 + 0.14 * sin(TIME * 64.0 + UV.y * 7.0);
    vec3 col = mix(u_primary.rgb, vec3(0.96, 0.99, 1.0), core * 0.88);
    float alpha = clamp((corona * 0.55 + core * 0.85) * pulse * flicker * u_fade * u_primary.a, 0.0, 1.0);
    ALBEDO = col * (1.2 + core * u_energy * 0.42);
    ALPHA = alpha;
}
"""
        };

        _volumetricFireShader = new Shader
        {
            Code = """
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 u_core_color : source_color = vec4(1.0, 0.92, 0.58, 1.0);
uniform vec4 u_edge_color : source_color = vec4(1.0, 0.34, 0.06, 1.0);
uniform float u_energy = 4.6;
uniform float u_fade = 1.0;

void vertex() {
    float rise = clamp(VERTEX.y + 0.5, 0.0, 2.5);
    float lick_x = sin(VERTEX.y * 5.2 - TIME * 8.5 + VERTEX.z * 4.0);
    float lick_z = cos(VERTEX.y * 4.8 - TIME * 7.5 + VERTEX.x * 4.5);
    VERTEX.x += lick_x * 0.09 * rise;
    VERTEX.z += lick_z * 0.09 * rise;
}

void fragment() {
    float n1 = 0.5 + 0.5 * sin(UV.x * 12.566 + TIME * 4.2) * sin((UV.y - TIME * 2.8) * 14.0);
    float n2 = 0.5 + 0.5 * cos(UV.x * 25.132 - TIME * 6.5) * cos((UV.y - TIME * 4.1) * 22.0);
    float noise = n1 * 0.62 + n2 * 0.38;
    float fresnel = clamp(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0);
    float heat = clamp(noise * 0.72 + fresnel * 0.45 - (1.0 - u_fade) * 0.45, 0.0, 1.0);
    vec3 col = mix(u_edge_color.rgb, u_core_color.rgb, smoothstep(0.28, 0.86, heat));
    float alpha = clamp(smoothstep(0.08, 0.68, heat) * u_fade * u_edge_color.a, 0.0, 1.0);
    ALBEDO = col * (0.85 + heat * u_energy * 0.35);
    ALPHA = alpha;
}
"""
        };

        _crystallineFrostShader = new Shader
        {
            Code = """
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never;

uniform vec4 u_rim_color : source_color = vec4(0.46, 0.92, 1.0, 1.0);
uniform float u_energy = 3.6;
uniform float u_fade = 1.0;

void fragment() {
    float rim = pow(clamp(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0), 1.85);
    float facet = 0.55 + 0.45 * abs(sin(UV.x * 18.84 + TIME * 4.5) * cos(UV.y * 18.84 - TIME * 3.2));
    vec3 col = mix(u_rim_color.rgb, vec3(0.92, 0.99, 1.0), rim * 0.75 + facet * 0.25);
    float alpha = clamp((0.34 + rim * 0.72 + facet * 0.16) * u_fade * u_rim_color.a, 0.0, 1.0);
    ALBEDO = col * (0.9 + (rim + facet * 0.4) * u_energy * 0.35);
    ALPHA = alpha;
}
"""
        };

        _runicBarrierShader = new Shader
        {
            Code = """
shader_type spatial;
render_mode blend_add, unshaded, cull_back, depth_draw_never;

uniform vec4 u_color : source_color = vec4(0.42, 0.88, 1.0, 1.0);
uniform float u_energy = 2.6;
uniform float u_pulse_speed = 2.4;

varying vec3 v_local;

float hex_dist(vec2 p) {
    p = abs(p);
    return max(dot(p, normalize(vec2(1.0, 1.7320508))), p.x);
}

void vertex() {
    v_local = VERTEX;
}

void fragment() {
    float fresnel = pow(clamp(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 0.0, 1.0), 2.4);

    vec2 uv_hex = vec2(atan(v_local.x, v_local.z) * 2.2, v_local.y * 3.4 - TIME * 0.35);
    vec2 r = vec2(1.0, 1.7320508);
    vec2 h = r * 0.5;
    vec2 a = mod(uv_hex, r) - h;
    vec2 b = mod(uv_hex - h, r) - h;
    vec2 gv = dot(a, a) < dot(b, b) ? a : b;
    float hd = hex_dist(gv);
    float hex_edge = smoothstep(0.36, 0.48, hd);

    float wave = 0.55 + 0.45 * sin(v_local.y * 8.5 - TIME * u_pulse_speed);
    float y_fade = smoothstep(-1.05, -0.55, v_local.y) * smoothstep(1.08, 0.65, v_local.y);

    float alpha = clamp((fresnel * 0.82 + hex_edge * (0.14 + fresnel * 0.55) * wave) * y_fade, 0.0, 0.92);
    vec3 col = mix(u_color.rgb, vec3(0.88, 0.98, 1.0), fresnel * 0.55 + hex_edge * 0.35);
    ALBEDO = col * u_energy * alpha;
    ALPHA = alpha;
}
"""
        };
    }

    public static ShaderMaterial? CreateLightningPlasmaMaterial(Color primary, float energy = 6.5f, float jitterAmp = 0.045f)
    {
        EnsureInitialized();
        if (_lightningPlasmaShader is null)
        {
            return null;
        }

        var mat = new ShaderMaterial { Shader = _lightningPlasmaShader };
        mat.SetShaderParameter("u_primary", primary);
        mat.SetShaderParameter("u_energy", energy);
        mat.SetShaderParameter("u_jitter", jitterAmp);
        mat.SetShaderParameter("u_fade", 1.0f);
        return mat;
    }

    public static ShaderMaterial? CreateVolumetricFireMaterial(Color coreColor, Color edgeColor, float energy = 4.6f)
    {
        EnsureInitialized();
        if (_volumetricFireShader is null)
        {
            return null;
        }

        var mat = new ShaderMaterial { Shader = _volumetricFireShader };
        mat.SetShaderParameter("u_core_color", coreColor);
        mat.SetShaderParameter("u_edge_color", edgeColor);
        mat.SetShaderParameter("u_energy", energy);
        mat.SetShaderParameter("u_fade", 1.0f);
        return mat;
    }

    public static ShaderMaterial? CreateCrystallineFrostMaterial(Color rimColor, float energy = 3.6f)
    {
        EnsureInitialized();
        if (_crystallineFrostShader is null)
        {
            return null;
        }

        var mat = new ShaderMaterial { Shader = _crystallineFrostShader };
        mat.SetShaderParameter("u_rim_color", rimColor);
        mat.SetShaderParameter("u_energy", energy);
        mat.SetShaderParameter("u_fade", 1.0f);
        return mat;
    }

    public static ShaderMaterial? CreateRunicBarrierMaterial(Color barrierColor, float energy = 2.6f)
    {
        EnsureInitialized();
        if (_runicBarrierShader is null)
        {
            return null;
        }

        var mat = new ShaderMaterial { Shader = _runicBarrierShader };
        mat.SetShaderParameter("u_color", barrierColor);
        mat.SetShaderParameter("u_energy", energy);
        mat.SetShaderParameter("u_pulse_speed", 2.4f);
        return mat;
    }

    public static StandardMaterial3D CreateAdditiveSpriteMaterial(Texture2D? spriteTex)
    {
        EnsureInitialized();
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoTexture = spriteTex ?? SoftGlowTex,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
        };
    }

    public static StandardMaterial3D CreateAlphaSmokeMaterial(Texture2D? spriteTex)
    {
        EnsureInitialized();
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Mix,
            AlbedoTexture = spriteTex ?? FlameWispTex,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
        };
    }

    private static GradientTexture1D BuildGradientRamp(params (float Offset, Color Color)[] stops)
    {
        var grad = new Gradient();
        for (int i = grad.GetPointCount() - 1; i >= 0; i--)
        {
            if (grad.GetPointCount() > 1)
            {
                grad.RemovePoint(i);
            }
        }

        for (int i = 0; i < stops.Length; i++)
        {
            if (i == 0 && grad.GetPointCount() == 1)
            {
                grad.SetOffset(0, stops[i].Offset);
                grad.SetColor(0, stops[i].Color);
            }
            else
            {
                grad.AddPoint(stops[i].Offset, stops[i].Color);
            }
        }

        return new GradientTexture1D { Gradient = grad, Width = 64 };
    }

    private static CurveTexture BuildScaleCurve(float startScale, float endScale)
    {
        var curve = new Curve { MaxValue = MathF.Max(2.0f, MathF.Max(startScale, endScale)) };
        curve.AddPoint(new Vector2(0f, startScale));
        curve.AddPoint(new Vector2(0.45f, Mathf.Lerp(startScale, endScale, 0.55f)));
        curve.AddPoint(new Vector2(1f, endScale));
        return new CurveTexture { Curve = curve, Width = 64 };
    }

    private static ImageTexture BuildSoftGlowTexture(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float rSq = nx * nx + ny * ny;
                float falloff = MathF.Max(0f, 1f - rSq);
                float a = MathF.Exp(-rSq * 4.8f) * (falloff * falloff);
                float hot = MathF.Exp(-rSq * 14f);
                int idx = (y * size + x) * 4;
                rgba[idx] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)Math.Clamp((a + hot * 0.5f) * 255f, 0f, 255f);
            }
        }
        return CreateTextureFromRgba(size, rgba);
    }

    private static ImageTexture BuildSparkStreakTexture(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float edgeMask = MathF.Max(0f, 1f - (nx * nx + ny * ny));
                float dSq = (nx * 4.2f) * (nx * 4.2f) + (ny * 1.15f) * (ny * 1.15f);
                float a = MathF.Exp(-dSq * 2.8f) * edgeMask;
                int idx = (y * size + x) * 4;
                rgba[idx] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)Math.Clamp(a * 255f, 0f, 255f);
            }
        }
        return CreateTextureFromRgba(size, rgba);
    }

    private static ImageTexture BuildFlameWispTexture(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                float radial = MathF.Max(0f, 1f - r);
                radial *= radial;
                float lobes = 0.62f
                    + 0.22f * MathF.Sin(nx * 5.2f + ny * 3.7f) * MathF.Cos(ny * 4.9f - nx * 2.1f)
                    + 0.16f * MathF.Cos(nx * 9.8f - ny * 8.4f);
                float a = Math.Clamp(radial * lobes * 1.25f, 0f, 1f);
                int idx = (y * size + x) * 4;
                rgba[idx] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)(a * 255f);
            }
        }
        return CreateTextureFromRgba(size, rgba);
    }

    private static ImageTexture BuildFrostCrystalTexture(int size)
    {
        byte[] rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                float ang = MathF.Atan2(ny, nx);
                float arms = MathF.Pow(MathF.Abs(MathF.Cos(ang * 3.0f)), 6.0f);
                float core = MathF.Exp(-r * r * 18f);
                float ray = arms * MathF.Max(0f, 1f - r * 1.05f);
                float glow = MathF.Exp(-r * r * 4.5f) * 0.42f;
                float a = Math.Clamp((core + ray * 0.92f + glow) * MathF.Max(0f, 1f - r * 0.95f), 0f, 1f);
                int idx = (y * size + x) * 4;
                rgba[idx] = 255;
                rgba[idx + 1] = 255;
                rgba[idx + 2] = 255;
                rgba[idx + 3] = (byte)(a * 255f);
            }
        }
        return CreateTextureFromRgba(size, rgba);
    }

    private static ImageTexture CreateTextureFromRgba(int size, byte[] rgba)
    {
        Image img = Image.CreateFromData(size, size, useMipmaps: false, Image.Format.Rgba8, rgba);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
