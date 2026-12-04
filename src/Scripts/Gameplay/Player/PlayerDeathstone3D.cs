using System;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Player;

/// <summary>
/// 3D Nordic grave cairn (<c>Kalmakivi</c> / Deathstone) spawned where the player falls in battle.
/// Walking back to touch it after respawning in Rovakylä reclaims the hero's fallen spirit.
/// </summary>
public partial class PlayerDeathstone3D : Node3D
{
    private const float PickupRadius = 2.8f;
    private const float ActivationGraceSeconds = 1.5f;

    private MeshInstance3D? _spiritShard;
    private float _elapsed;
    private int _heroLevel = 1;
    private bool _reclaimed;

    /// <summary>
    /// Currently active Deathstone marker in the world, if any.
    /// </summary>
    public static PlayerDeathstone3D? ActiveDeathstone { get; private set; }

    /// <summary>
    /// Spawns a new <see cref="PlayerDeathstone3D"/> at <paramref name="worldPosition"/>, replacing any prior marker.
    /// </summary>
    public static PlayerDeathstone3D SpawnAt(Node parent, Vector3 worldPosition, string heroName, int heroLevel)
    {
        if (ActiveDeathstone is not null && IsInstanceValid(ActiveDeathstone))
        {
            ActiveDeathstone.QueueFree();
            ActiveDeathstone = null;
        }

        Vector3 groundedPos = worldPosition;
        if (LaplandWorldBuilder.Instance is { } world)
        {
            groundedPos.Y = world.SampleLaplandHeight(worldPosition.X, worldPosition.Z);
        }

        var stone = new PlayerDeathstone3D
        {
            Name = "PlayerDeathstone",
            Position = groundedPos,
            _heroLevel = Math.Max(1, heroLevel)
        };
        stone.BuildVisuals(heroName, stone._heroLevel);
        parent.AddChild(stone);
        stone.GlobalPosition = groundedPos;
        ActiveDeathstone = stone;
        return stone;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (ActiveDeathstone == this)
        {
            ActiveDeathstone = null;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_reclaimed)
        {
            return;
        }

        float dt = (float)delta;
        _elapsed += dt;

        if (_spiritShard is not null && IsInstanceValid(_spiritShard))
        {
            _spiritShard.Position = new Vector3(0f, 2.05f + MathF.Sin(_elapsed * 2.6f) * 0.14f, 0f);
            _spiritShard.RotateY(dt * 1.6f);
        }

        if (_elapsed < ActivationGraceSeconds)
        {
            return;
        }

        GameSession? session = GameSession.Instance;
        PlayerController3D? player = PlayerController3D.Instance;
        if (session is null || session.IsPlayerDead || player is null || !player.IsAlive)
        {
            return;
        }

        Vector2 flatDelta = new(player.GlobalPosition.X - GlobalPosition.X, player.GlobalPosition.Z - GlobalPosition.Z);
        if (flatDelta.Length() <= PickupRadius)
        {
            ReclaimSpirit(session);
        }
    }

    private void ReclaimSpirit(GameSession session)
    {
        _reclaimed = true;
        session.Heal(session.Stats.MaxHealth);
        session.RestoreResource(45f);
        long recoveredGold = 15L * _heroLevel;
        session.AddGold(recoveredGold);
        session.PostNotification($"✦ Reclaimed Fallen Spirit from your Kalmakivi! (+Full Vitals & +{recoveredGold} Gold)");

        if (GetParent() is Node parentNode)
        {
            CombatVfxFactory.SpawnAuraPulse(
                parentNode,
                null,
                GlobalPosition + new Vector3(0f, 0.4f, 0f),
                3.4f,
                new Color(0.45f, 0.92f, 1.0f),
                0.75f,
                2);
        }

        if (ActiveDeathstone == this)
        {
            ActiveDeathstone = null;
        }

        QueueFree();
    }

    private void BuildVisuals(string heroName, int heroLevel)
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        var graniteMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.36f, 0.39f, 0.43f),
            Roughness = 0.88f,
            Metallic = 0.06f
        };

        var runeGlowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.42f, 0.90f, 1.0f),
            EmissionEnabled = true,
            Emission = new Color(0.32f, 0.84f, 1.0f),
            EmissionEnergyMultiplier = 2.8f,
            Roughness = 0.25f
        };

        var basePlinth = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.72f, BottomRadius = 0.92f, Height = 0.28f, RadialSegments = 8 },
            Position = new Vector3(0f, 0.14f, 0f),
            MaterialOverride = graniteMat
        };
        AddChild(basePlinth);

        var midPlinth = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.50f, BottomRadius = 0.64f, Height = 0.24f, RadialSegments = 8 },
            Position = new Vector3(0f, 0.38f, 0f),
            MaterialOverride = graniteMat
        };
        AddChild(midPlinth);

        var monolith = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.46f, 1.25f, 0.24f) },
            Position = new Vector3(0f, 1.08f, 0f),
            Rotation = new Vector3(0f, 0.18f, 0.04f),
            MaterialOverride = graniteMat
        };
        AddChild(monolith);

        var runeStrip = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.10f, 0.86f, 0.27f) },
            Position = new Vector3(0f, 1.10f, 0f),
            Rotation = new Vector3(0f, 0.18f, 0.04f),
            MaterialOverride = runeGlowMat
        };
        AddChild(runeStrip);

        _spiritShard = new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(0.28f, 0.42f, 0.28f) },
            Position = new Vector3(0f, 2.05f, 0f),
            MaterialOverride = runeGlowMat
        };
        AddChild(_spiritShard);

        var beaconBeam = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.18f, Height = 7.5f, RadialSegments = 10 },
            Position = new Vector3(0f, 3.8f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.38f, 0.86f, 1.0f, 0.30f)
            }
        };
        AddChild(beaconBeam);

        var light = new OmniLight3D
        {
            Position = new Vector3(0f, 2.1f, 0f),
            LightColor = new Color(0.45f, 0.88f, 1.0f),
            LightEnergy = 2.4f,
            OmniRange = 9.0f
        };
        AddChild(light);

        var label = new Label3D
        {
            Text = $"Kalmakivi — {heroName} (Lv {heroLevel})\n[Touch to Reclaim Fallen Spirit]",
            Position = new Vector3(0f, 2.75f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 28,
            OutlineSize = 8,
            Modulate = new Color(0.62f, 0.94f, 1.0f),
            OutlineModulate = new Color(0.04f, 0.06f, 0.10f)
        };
        AddChild(label);
    }
}
