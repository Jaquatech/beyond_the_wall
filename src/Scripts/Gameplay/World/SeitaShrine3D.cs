using System;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Player;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Mythic Kalevala / Sámi Seita shrine blessing archetypes found across the Lapland Frontier.
/// </summary>
public enum SeitaBlessingKind
{
    None = 0,
    UkkoStormHaste = 1,
    TapioBearMight = 2,
    AhtiHoardSight = 3
}

/// <summary>
/// Interactive 3D Ancient Sámi Seita Blessing Pillar (<c>[E]</c> to invoke).
/// Grants a 90-second mythic Kalevala combat/speed/fortune blessing and recharges after 120 seconds.
/// </summary>
public partial class SeitaShrine3D : Node3D
{
    public const float InteractRadius = 4.4f;
    public const float BlessingDurationSeconds = 90.0f;
    public const float RechargeDurationSeconds = 120.0f;

    private MeshInstance3D? _floatingCrystal;
    private Node3D? _runeSlab;
    private OmniLight3D? _glowLight;
    private Label3D? _label3D;
    private float _rechargeRemaining;
    private float _animTime;

    public string ShrineId { get; private set; } = "shrine_default";
    public SeitaBlessingKind Kind { get; private set; } = SeitaBlessingKind.UkkoStormHaste;
    public bool IsReady => _rechargeRemaining <= 0.01f;

    public string DisplayTitle => Kind switch
    {
        SeitaBlessingKind.UkkoStormHaste => "Seita of Ukko's Storm-Haste",
        SeitaBlessingKind.TapioBearMight => "Seita of Tapio's Bear-Might",
        SeitaBlessingKind.AhtiHoardSight => "Seita of Ahti's Hoard-Sight",
        _ => "Ancient Seita Stone"
    };

    public static string GetBlessingShortSummary(SeitaBlessingKind kind) => kind switch
    {
        SeitaBlessingKind.UkkoStormHaste => "★ Ukko's Storm-Haste (+25% Move Speed & Cooldown Recovery)",
        SeitaBlessingKind.TapioBearMight => "★ Tapio's Bear-Might (+28% Damage, +15% Crit & 25% Mitigation)",
        SeitaBlessingKind.AhtiHoardSight => "✦ Ahti's Hoard-Sight (+65% Gold, +35% XP & Richer Drops)",
        _ => ""
    };

    public static Color GetBlessingAccentColor(SeitaBlessingKind kind) => kind switch
    {
        SeitaBlessingKind.UkkoStormHaste => new Color(1.0f, 0.84f, 0.28f),
        SeitaBlessingKind.TapioBearMight => new Color(0.42f, 0.96f, 0.56f),
        SeitaBlessingKind.AhtiHoardSight => new Color(0.38f, 0.90f, 1.0f),
        _ => new Color(0.9f, 0.8f, 0.5f)
    };

    public static SeitaShrine3D Create(string shrineId, SeitaBlessingKind kind, Vector3 worldPos, float yaw = 0f)
    {
        return new SeitaShrine3D
        {
            Name = $"SeitaShrine_{shrineId}",
            ShrineId = shrineId,
            Kind = kind,
            Position = worldPos,
            Rotation = new Vector3(0f, yaw, 0f)
        };
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("seita_shrines");
        BuildVisuals();
        SyncLabelAndGlow();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _animTime += dt;

        if (_rechargeRemaining > 0f)
        {
            int prevSec = Mathf.CeilToInt(_rechargeRemaining);
            _rechargeRemaining = MathF.Max(0f, _rechargeRemaining - dt);
            int nextSec = Mathf.CeilToInt(_rechargeRemaining);
            if (nextSec != prevSec || _rechargeRemaining <= 0f)
            {
                SyncLabelAndGlow();
            }
        }

        if (_floatingCrystal is not null && _floatingCrystal.Visible)
        {
            _floatingCrystal.Position = new Vector3(0f, 3.15f + MathF.Sin(_animTime * 2.2f) * 0.12f, 0f);
            _floatingCrystal.Rotation = new Vector3(0.35f, _animTime * 1.35f, 0.25f);
        }
    }

    /// <summary>
    /// Invokes this Seita Shrine for <paramref name="player"/>, granting a 90-second Kalevala blessing.
    /// </summary>
    public bool TryInvoke(PlayerController3D player)
    {
        if (!IsReady || !IsInstanceValid(player) || !player.IsAlive)
        {
            return false;
        }

        _rechargeRemaining = RechargeDurationSeconds;
        player.GrantShrineBlessing(Kind, BlessingDurationSeconds);

        Color accent = GetBlessingAccentColor(Kind);
        CombatVfxFactory.SpawnAuraPulse(
            GetParent() ?? this,
            player,
            GlobalPosition + new Vector3(0f, 0.25f, 0f),
            3.4f,
            accent,
            0.65f,
            1);
        NordicAudioService.Play(NordicSfxKind.WaystoneTeleport, 1.0f);
        GameSession.Instance?.PostNotification($"⛩ Blessing Invoked: {GetBlessingShortSummary(Kind)} (90s)!");
        SyncLabelAndGlow();
        return true;
    }

    private void SyncLabelAndGlow()
    {
        bool ready = IsReady;
        Color accent = GetBlessingAccentColor(Kind);

        if (_floatingCrystal is not null)
        {
            _floatingCrystal.Visible = ready;
        }
        if (_runeSlab is not null)
        {
            _runeSlab.Visible = ready;
        }
        if (_glowLight is not null)
        {
            _glowLight.Visible = ready;
        }
        if (_label3D is not null)
        {
            _label3D.Text = ready
                ? $"⛩ {DisplayTitle}\n<Press [E] for 90s Blessing>"
                : $"⛩ {DisplayTitle}\n<Recharging {Mathf.CeilToInt(_rechargeRemaining)}s>";
            _label3D.Modulate = ready ? accent : new Color(0.55f, 0.56f, 0.60f, 0.78f);
        }
    }

    private void BuildVisuals()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        StandardMaterial3D stoneMat = NordicPbrLibrary.MossyGraniteRock;
        StandardMaterial3D snowMat = NordicPbrLibrary.ArcticSnowCap;
        Color accent = GetBlessingAccentColor(Kind);
        StandardMaterial3D runeMat = new()
        {
            AlbedoColor = accent,
            EmissionEnabled = true,
            Emission = accent,
            EmissionEnergyMultiplier = 1.65f
        };

        // Grounded granite plinth + generated Seita Runestone monolith (or procedural fallback)
        AddPart(new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.28f, Height = 1.6f, RadialSegments = 8 }, stoneMat, new Vector3(0f, -0.45f, 0f));
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.SeitaRunestone, Vector3.One, "SeitaMonolithGlb") is { } seitaGlb)
        {
            seitaGlb.Position = new Vector3(0f, 0.25f, 0f);
            AddChild(seitaGlb);
            _runeSlab = GeneratedAssetLibrary.AttachSeitaRuneGlyphs(seitaGlb, accent, 0.78f);
        }
        else
        {
            AddPart(new BoxMesh { Size = new Vector3(0.92f, 2.05f, 0.72f) }, stoneMat, new Vector3(0f, 1.22f, 0f), new Vector3(0.03f, 0.12f, -0.02f));
            AddPart(new BoxMesh { Size = new Vector3(1.12f, 0.24f, 0.88f) }, snowMat, new Vector3(0f, 2.30f, 0f));

            // Glowing carved rune band on front & back faces
            _runeSlab = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.24f, 1.18f, 0.78f) },
                MaterialOverride = runeMat,
                Position = new Vector3(0f, 1.32f, 0f),
                Rotation = new Vector3(0.03f, 0.12f, -0.02f)
            };
            AddChild(_runeSlab);
        }

        _floatingCrystal = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.22f, 0.22f, 0.22f) },
            MaterialOverride = runeMat,
            Position = new Vector3(0f, 3.05f, 0f)
        };
        AddChild(_floatingCrystal);

        _glowLight = new OmniLight3D
        {
            LightColor = accent,
            LightEnergy = 2.5f,
            OmniRange = 10.5f,
            Position = new Vector3(0f, 2.2f, 0f)
        };
        AddChild(_glowLight);

        _label3D = new Label3D
        {
            Text = $"⛩ {DisplayTitle}",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Modulate = accent,
            OutlineModulate = new Color(0.03f, 0.04f, 0.06f),
            Position = new Vector3(0f, 4.10f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        AddChild(_label3D);

        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.15f, 0f) };
        AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.72f, Height = 2.3f } });
    }

    private void AddPart(Mesh mesh, Material mat, Vector3 pos, Vector3? rot = null)
    {
        AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos,
            Rotation = rot ?? Vector3.Zero
        });
    }
}
