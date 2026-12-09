using System;
using System.Collections.Generic;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Anatomical limb-animation profile used by <see cref="CharacterLimbAnimShader"/> to drive
/// GPU vertex-stride leg, arm, wing, and body motion on sculpted GLB character meshes.
/// </summary>
public enum CharacterLimbAnimMode
{
    Biped = 0,
    Quadruped = 1,
    WingedHover = 2
}

/// <summary>
/// Shared Godot Forward+ PBR + vertex-displacement shader bringing sculpted static GLB heroes,
/// mounts, monsters, bosses, and NPCs to life with per-instance stride, arm swing, attack,
/// spell-cast, wing-flap, and hit-flash parameters without duplicating materials.
/// </summary>
public static class CharacterLimbAnimShader
{
    public static readonly StringName AnimStateParam = "anim_state";
    public static readonly StringName CombatStateParam = "combat_state";

    private static Shader? _sharedShader;
    private static readonly Dictionary<string, ShaderMaterial> _materialCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Godot Forward+ spatial shader implementing anatomical limb displacement in vertex space
    /// and Full-PBR + procedural emission + hit-flash blending in fragment space.
    /// </summary>
    public const string ShaderSource = @"
shader_type spatial;
render_mode cull_disabled;

instance uniform vec4 anim_state = vec4(0.0, 0.0, 0.0, 0.0);
instance uniform vec4 combat_state = vec4(0.0, 0.0, 0.0, 0.0);

uniform vec3 axis_up = vec3(0.0, 1.0, 0.0);
uniform vec3 axis_fwd = vec3(0.0, 0.0, -1.0);
uniform vec3 axis_right = vec3(1.0, 0.0, 0.0);

uniform float up_min = 0.0;
uniform float up_span = 1.0;
uniform float fwd_center = 0.0;
uniform float fwd_half = 0.5;
uniform float right_center = 0.0;
uniform float right_half = 0.5;

uniform int anim_mode = 0;
uniform float leg_amp = 1.0;
uniform float arm_amp = 1.0;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic;
uniform bool has_albedo_tex = false;
uniform vec4 albedo_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);

uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
uniform bool has_normal_tex = false;
uniform float normal_scale = 1.0;

uniform sampler2D roughness_tex : hint_default_white, filter_linear_mipmap_anisotropic;
uniform bool has_roughness_tex = false;
uniform int roughness_channel = 0;
uniform float roughness_val = 0.72;

uniform sampler2D metallic_tex : hint_default_white, filter_linear_mipmap_anisotropic;
uniform bool has_metallic_tex = false;
uniform int metallic_channel = 0;
uniform float metallic_val = 0.1;

uniform float specular_val = 0.5;

uniform sampler2D ao_tex : hint_default_white, filter_linear_mipmap_anisotropic;
uniform bool has_ao_tex = false;
uniform int ao_channel = 0;

uniform sampler2D emission_tex : source_color, filter_linear_mipmap_anisotropic;
uniform bool has_emission_tex = false;
uniform bool emission_enabled = false;
uniform vec3 emission_color = vec3(0.0);
uniform float emission_energy = 1.0;

uniform float rim_val = 0.28;
uniform float rim_tint_val = 0.42;

float pick_channel(vec4 s, int ch) {
    if (ch == 1) return s.g;
    if (ch == 2) return s.b;
    if (ch == 3) return s.a;
    if (ch == 4) return dot(s.rgb, vec3(0.299, 0.587, 0.114));
    return s.r;
}

void vertex() {
    float safe_up_span = max(up_span, 0.001);
    float h = clamp((dot(VERTEX, axis_up) - up_min) / safe_up_span, 0.0, 1.0);
    float f = clamp((dot(VERTEX, axis_fwd) - fwd_center) / max(fwd_half, 0.001), -1.0, 1.0);
    float s = clamp((dot(VERTEX, axis_right) - right_center) / max(right_half, 0.001), -1.0, 1.0);

    float phase = anim_state.x;
    float raw_move = clamp(anim_state.y, 0.0, 1.35);
    float idle = anim_state.z;

    float atk = clamp(combat_state.x, -1.2, 1.2);
    float cast_lift = clamp(combat_state.y, 0.0, 1.2);
    float mounted = clamp(combat_state.z, 0.0, 1.0);

    vec3 disp = vec3(0.0);

    if (anim_mode == 0) {
        // Biped locomotion, mounted stillness, arm swings, attack cleave & cast lift
        float move = raw_move * (1.0 - mounted);
        float leg_mask = 1.0 - smoothstep(0.06, 0.48, h);
        float side_sign = clamp(s / 0.16, -1.0, 1.0);

        disp += axis_fwd * (sin(phase) * side_sign * move * 0.135 * safe_up_span * leg_amp * leg_mask);
        disp += axis_up * (max(0.0, cos(phase) * side_sign) * move * 0.045 * safe_up_span * leg_amp * leg_mask);

        float arm_mask = smoothstep(0.34, 0.54, h) * (1.0 - smoothstep(0.70, 0.86, h)) * smoothstep(0.24, 0.62, abs(s)) * arm_amp;
        float arm_side = clamp(s / 0.18, -1.0, 1.0);
        float right_arm = smoothstep(-0.05, 0.32, s);

        disp += axis_fwd * (-sin(phase) * arm_side * move * 0.105 * safe_up_span * arm_mask);
        disp += axis_up * (abs(sin(phase)) * move * 0.022 * safe_up_span * arm_mask);

        disp += axis_fwd * (atk * 0.23 * safe_up_span * arm_mask * (0.28 + 0.72 * right_arm));
        disp += axis_up * (abs(atk) * 0.095 * safe_up_span * arm_mask * (0.25 + 0.75 * right_arm));

        float torso_twist_mask = smoothstep(0.42, 0.78, h);
        disp += axis_fwd * (atk * s * 0.14 * safe_up_span * torso_twist_mask);
        disp += axis_right * (-atk * f * 0.08 * safe_up_span * torso_twist_mask);

        disp += axis_fwd * (cast_lift * 0.11 * safe_up_span * arm_mask);
        disp += axis_up * (cast_lift * 0.145 * safe_up_span * arm_mask);

        disp += axis_fwd * (cos(idle * 0.85) * 0.014 * safe_up_span * arm_mask);

        float chest_mask = smoothstep(0.46, 0.66, h) * (1.0 - smoothstep(0.80, 0.94, h));
        disp += axis_fwd * (sin(idle) * 0.008 * safe_up_span * chest_mask);
        disp += axis_right * (sin(phase) * 0.012 * safe_up_span * move * smoothstep(0.20, 0.55, h));
    } else if (anim_mode == 1) {
        // Quadruped 4-leg gallop/trot + head/neck nod & predator bite lunge
        float leg_mask = 1.0 - smoothstep(0.06, 0.54, h);
        float front_w = smoothstep(-0.08, 0.24, f);
        float back_w = 1.0 - smoothstep(-0.24, 0.08, f);
        float right_w = smoothstep(-0.06, 0.20, s);
        float left_w = 1.0 - smoothstep(-0.20, 0.06, s);

        float w_fl = front_w * left_w;
        float w_fr = front_w * right_w;
        float w_bl = back_w * left_w;
        float w_br = back_w * right_w;

        float p_fl = phase;
        float p_fr = phase + 0.95;
        float p_bl = phase + 3.14159;
        float p_br = phase + 4.09159;

        float q_fwd = (w_fl * sin(p_fl) + w_fr * sin(p_fr) + w_bl * sin(p_bl) + w_br * sin(p_br)) * raw_move;
        float q_up = (w_fl * max(0.0, cos(p_fl)) + w_fr * max(0.0, cos(p_fr)) + w_bl * max(0.0, cos(p_bl)) + w_br * max(0.0, cos(p_br))) * raw_move;

        disp += axis_fwd * (q_fwd * 0.165 * safe_up_span * leg_amp * leg_mask);
        disp += axis_up * (q_up * 0.060 * safe_up_span * leg_amp * leg_mask);

        float head_mask = smoothstep(0.32, 0.72, f) * smoothstep(0.42, 0.78, h);
        disp += axis_up * (cos(phase) * 0.032 * safe_up_span * raw_move * head_mask + sin(idle) * 0.012 * safe_up_span * head_mask);
        float front_upper = front_w * smoothstep(0.34, 0.84, h);
        disp += axis_up * (max(0.0, -atk) * 0.11 * safe_up_span * front_upper);
        disp += axis_fwd * (max(0.0, atk) * 0.14 * safe_up_span * head_mask - max(0.0, -atk) * 0.06 * safe_up_span * front_upper);
    } else {
        // Winged / hovering spectral & draconic silhouettes (steady core, smooth trailing hem)
        float wing_mask = smoothstep(0.36, 0.72, abs(s)) * smoothstep(0.38, 0.72, h) * arm_amp;
        disp += axis_up * (sin(idle * 2.2 + phase * 0.8) * 0.11 * safe_up_span * wing_mask);
        disp += axis_fwd * (atk * 0.11 * safe_up_span * wing_mask);

        float hem_mask = 1.0 - smoothstep(0.02, 0.34, h);
        disp += (-axis_fwd) * ((0.055 * raw_move + 0.012 * sin(idle * 1.4)) * safe_up_span * hem_mask);
    }

    VERTEX += disp;
}

void fragment() {
    vec3 col = albedo_color.rgb;
    if (has_albedo_tex) {
        col *= texture(albedo_tex, UV).rgb;
    }
    ALBEDO = col;

    if (has_normal_tex) {
        NORMAL_MAP = texture(normal_tex, UV).rgb;
        NORMAL_MAP_DEPTH = normal_scale;
    }

    float r = roughness_val;
    if (has_roughness_tex) {
        r *= pick_channel(texture(roughness_tex, UV), roughness_channel);
    }
    ROUGHNESS = clamp(r, 0.04, 1.0);

    float m = metallic_val;
    if (has_metallic_tex) {
        m *= pick_channel(texture(metallic_tex, UV), metallic_channel);
    }
    METALLIC = clamp(m, 0.0, 1.0);
    SPECULAR = specular_val;

    if (has_ao_tex) {
        AO = pick_channel(texture(ao_tex, UV), ao_channel);
    } else {
        AO = 1.0;
    }

    RIM = rim_val;
    RIM_TINT = rim_tint_val;

    vec3 base_emis = vec3(0.0);
    if (emission_enabled) {
        vec3 em_sample = has_emission_tex ? texture(emission_tex, UV).rgb : vec3(1.0);
        base_emis = em_sample * emission_color * emission_energy;
    }
    float hit_flash = clamp(anim_state.w, 0.0, 1.0);
    EMISSION = mix(base_emis, vec3(1.0, 0.35, 0.25) * 2.2, hit_flash);
}
";

    /// <summary>
    /// Converts child <see cref="MeshInstance3D"/> surfaces on <paramref name="glbContainer"/> to use
    /// the cached GPU limb-animation shader with local bounds calibrated to <paramref name="parentForward"/>
    /// and <paramref name="parentRight"/>, returning the animated meshes for per-frame updates.
    /// </summary>
    public static List<MeshInstance3D> ApplyToCharacterNode(
        Node3D glbContainer,
        CharacterLimbAnimMode mode,
        Vector3 parentForward,
        Vector3 parentRight,
        float legAmp = 1.0f,
        float armAmp = 1.0f)
    {
        var result = new List<MeshInstance3D>();
        if (RenderingServer.GetRenderingDevice() is null || !GodotObject.IsInstanceValid(glbContainer))
        {
            return result;
        }

        Shader shader = GetOrCreateShader();
        Basis invContainerBasis = Basis.FromEuler(glbContainer.Rotation).Inverse();
        Vector3 containerUp = (invContainerBasis * Vector3.Up).Normalized();
        Vector3 containerFwd = (invContainerBasis * parentForward).Normalized();
        Vector3 containerRight = (invContainerBasis * parentRight).Normalized();

        CollectAndBindMeshes(
            glbContainer,
            shader,
            mode,
            containerUp,
            containerFwd,
            containerRight,
            legAmp,
            armAmp,
            result);
        return result;
    }

    /// <summary>
    /// Pushes per-instance animation uniforms (<c>anim_state</c> and <c>combat_state</c>) to all
    /// sculpted character meshes without allocating materials.
    /// </summary>
    public static void UpdateMeshes(
        List<MeshInstance3D> meshes,
        float stridePhase,
        float moveBlend,
        float idlePhase,
        float hitFlash = 0f,
        float attackSwing = 0f,
        float castLift = 0f,
        bool isMounted = false)
    {
        if (meshes.Count == 0)
        {
            return;
        }

        Vector4 animVec = new(stridePhase, moveBlend, idlePhase, hitFlash);
        Vector4 combatVec = new(attackSwing, castLift, isMounted ? 1f : 0f, 0f);

        for (int i = 0; i < meshes.Count; i++)
        {
            MeshInstance3D mi = meshes[i];
            if (!GodotObject.IsInstanceValid(mi))
            {
                continue;
            }

            mi.SetInstanceShaderParameter(AnimStateParam, animVec);
            mi.SetInstanceShaderParameter(CombatStateParam, combatVec);
        }
    }

    private static Shader GetOrCreateShader()
    {
        if (_sharedShader is null || !GodotObject.IsInstanceValid(_sharedShader))
        {
            _sharedShader = new Shader { Code = ShaderSource };
        }
        return _sharedShader;
    }

    private static void CollectAndBindMeshes(
        Node current,
        Shader shader,
        CharacterLimbAnimMode mode,
        Vector3 containerUp,
        Vector3 containerFwd,
        Vector3 containerRight,
        float legAmp,
        float armAmp,
        List<MeshInstance3D> results)
    {
        if (current is MeshInstance3D mi && mi.Mesh is not null)
        {
            Basis invMeshBasis = mi.Transform.Basis.Inverse();
            Vector3 meshUp = SafeNormalized(invMeshBasis * containerUp, Vector3.Up);
            Vector3 meshFwd = SafeNormalized(invMeshBasis * containerFwd, Vector3.Forward);
            Vector3 meshRight = SafeNormalized(invMeshBasis * containerRight, Vector3.Right);

            ComputeProjectedBounds(
                mi.Mesh.GetAabb(),
                meshUp,
                meshFwd,
                meshRight,
                out float upMin,
                out float upSpan,
                out float fwdCenter,
                out float fwdHalf,
                out float rightCenter,
                out float rightHalf);

            StandardMaterial3D? srcMat = mi.MaterialOverride as StandardMaterial3D
                ?? mi.GetActiveMaterial(0) as StandardMaterial3D;

            ShaderMaterial shaderMat = GetOrBuildShaderMaterial(
                shader,
                srcMat,
                mode,
                meshUp,
                meshFwd,
                meshRight,
                upMin,
                upSpan,
                fwdCenter,
                fwdHalf,
                rightCenter,
                rightHalf,
                legAmp,
                armAmp);

            mi.MaterialOverride = shaderMat;
            mi.SetInstanceShaderParameter(AnimStateParam, Vector4.Zero);
            mi.SetInstanceShaderParameter(CombatStateParam, Vector4.Zero);
            results.Add(mi);
        }

        foreach (Node child in current.GetChildren())
        {
            CollectAndBindMeshes(
                child,
                shader,
                mode,
                containerUp,
                containerFwd,
                containerRight,
                legAmp,
                armAmp,
                results);
        }
    }

    private static ShaderMaterial GetOrBuildShaderMaterial(
        Shader shader,
        StandardMaterial3D? srcMat,
        CharacterLimbAnimMode mode,
        Vector3 meshUp,
        Vector3 meshFwd,
        Vector3 meshRight,
        float upMin,
        float upSpan,
        float fwdCenter,
        float fwdHalf,
        float rightCenter,
        float rightHalf,
        float legAmp,
        float armAmp)
    {
        ulong matId = srcMat is not null ? srcMat.GetInstanceId() : 0UL;
        string cacheKey = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{matId}|{(int)mode}|{legAmp:0.###}|{armAmp:0.###}|" +
            $"{meshUp.X:0.###},{meshUp.Y:0.###},{meshUp.Z:0.###}|" +
            $"{meshFwd.X:0.###},{meshFwd.Y:0.###},{meshFwd.Z:0.###}|" +
            $"{upMin:0.###},{upSpan:0.###},{fwdCenter:0.###},{fwdHalf:0.###},{rightCenter:0.###},{rightHalf:0.###}");

        if (_materialCache.TryGetValue(cacheKey, out ShaderMaterial? cached) && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        var sm = new ShaderMaterial { Shader = shader };
        sm.SetShaderParameter("axis_up", meshUp);
        sm.SetShaderParameter("axis_fwd", meshFwd);
        sm.SetShaderParameter("axis_right", meshRight);
        sm.SetShaderParameter("up_min", upMin);
        sm.SetShaderParameter("up_span", upSpan);
        sm.SetShaderParameter("fwd_center", fwdCenter);
        sm.SetShaderParameter("fwd_half", fwdHalf);
        sm.SetShaderParameter("right_center", rightCenter);
        sm.SetShaderParameter("right_half", rightHalf);
        sm.SetShaderParameter("anim_mode", (int)mode);
        sm.SetShaderParameter("leg_amp", legAmp);
        sm.SetShaderParameter("arm_amp", armAmp);

        if (srcMat is not null)
        {
            sm.SetShaderParameter("albedo_color", srcMat.AlbedoColor);
            if (srcMat.AlbedoTexture is not null)
            {
                sm.SetShaderParameter("has_albedo_tex", true);
                sm.SetShaderParameter("albedo_tex", srcMat.AlbedoTexture);
            }
            if (srcMat.NormalEnabled && srcMat.NormalTexture is not null)
            {
                sm.SetShaderParameter("has_normal_tex", true);
                sm.SetShaderParameter("normal_tex", srcMat.NormalTexture);
                sm.SetShaderParameter("normal_scale", srcMat.NormalScale);
            }
            if (srcMat.RoughnessTexture is not null)
            {
                sm.SetShaderParameter("has_roughness_tex", true);
                sm.SetShaderParameter("roughness_tex", srcMat.RoughnessTexture);
                sm.SetShaderParameter("roughness_channel", (int)srcMat.RoughnessTextureChannel);
            }
            sm.SetShaderParameter("roughness_val", srcMat.Roughness);

            if (srcMat.MetallicTexture is not null)
            {
                sm.SetShaderParameter("has_metallic_tex", true);
                sm.SetShaderParameter("metallic_tex", srcMat.MetallicTexture);
                sm.SetShaderParameter("metallic_channel", (int)srcMat.MetallicTextureChannel);
            }
            sm.SetShaderParameter("metallic_val", srcMat.Metallic);
            sm.SetShaderParameter("specular_val", srcMat.MetallicSpecular);

            if (srcMat.AOEnabled && srcMat.AOTexture is not null)
            {
                sm.SetShaderParameter("has_ao_tex", true);
                sm.SetShaderParameter("ao_tex", srcMat.AOTexture);
                sm.SetShaderParameter("ao_channel", (int)srcMat.AOTextureChannel);
            }

            if (srcMat.EmissionEnabled)
            {
                sm.SetShaderParameter("emission_enabled", true);
                if (srcMat.EmissionTexture is not null)
                {
                    sm.SetShaderParameter("has_emission_tex", true);
                    sm.SetShaderParameter("emission_tex", srcMat.EmissionTexture);
                }
                Color em = srcMat.Emission;
                sm.SetShaderParameter("emission_color", new Vector3(em.R, em.G, em.B));
                sm.SetShaderParameter("emission_energy", srcMat.EmissionEnergyMultiplier);
            }

            if (srcMat.RimEnabled)
            {
                sm.SetShaderParameter("rim_val", srcMat.Rim);
                sm.SetShaderParameter("rim_tint_val", srcMat.RimTint);
            }
            else
            {
                sm.SetShaderParameter("rim_val", 0.0f);
                sm.SetShaderParameter("rim_tint_val", 0.0f);
            }
        }

        _materialCache[cacheKey] = sm;
        return sm;
    }

    private static void ComputeProjectedBounds(
        Aabb aabb,
        Vector3 axisUp,
        Vector3 axisFwd,
        Vector3 axisRight,
        out float upMin,
        out float upSpan,
        out float fwdCenter,
        out float fwdHalf,
        out float rightCenter,
        out float rightHalf)
    {
        float minU = float.MaxValue, maxU = float.MinValue;
        float minF = float.MaxValue, maxF = float.MinValue;
        float minR = float.MaxValue, maxR = float.MinValue;

        for (int ix = 0; ix <= 1; ix++)
        {
            for (int iy = 0; iy <= 1; iy++)
            {
                for (int iz = 0; iz <= 1; iz++)
                {
                    Vector3 corner = aabb.Position + new Vector3(
                        ix * aabb.Size.X,
                        iy * aabb.Size.Y,
                        iz * aabb.Size.Z);

                    float u = corner.Dot(axisUp);
                    float f = corner.Dot(axisFwd);
                    float r = corner.Dot(axisRight);

                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                    if (f < minF) minF = f;
                    if (f > maxF) maxF = f;
                    if (r < minR) minR = r;
                    if (r > maxR) maxR = r;
                }
            }
        }

        upMin = minU;
        upSpan = MathF.Max(0.001f, maxU - minU);
        fwdCenter = 0.5f * (minF + maxF);
        fwdHalf = MathF.Max(0.001f, 0.5f * (maxF - minF));
        rightCenter = 0.5f * (minR + maxR);
        rightHalf = MathF.Max(0.001f, 0.5f * (maxR - minR));
    }

    private static Vector3 SafeNormalized(Vector3 v, Vector3 fallback)
    {
        float lenSq = v.LengthSquared();
        return lenSq > 1e-6f ? v / MathF.Sqrt(lenSq) : fallback;
    }
}
