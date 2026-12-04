using System;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Interactive 3D Frontier Villager / Warden NPC displaying custom Nordic attire,
/// upright billboard nameplate, and dynamic overhead <c>!</c> / <c>?</c> quest beacon.
/// </summary>
public partial class QuestNpc3D : Node3D
{
    public const float InteractRadius = 4.6f;

    private Label3D? _questBeaconLabel;
    private MeshInstance3D? _beaconGem;
    private StandardMaterial3D? _beaconGemMat;
    private float _bobTime;

    public NpcDefinition Definition { get; private set; } = QuestCatalog.Npcs[0];

    public static QuestNpc3D Create(NpcDefinition definition, Vector3 worldPos)
    {
        var npc = new QuestNpc3D
        {
            Name = $"Npc_{definition.NpcId}",
            Definition = definition,
            Position = worldPos
        };
        return npc;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("quest_npcs");
        _bobTime = Random.Shared.NextSingle() * Mathf.Tau;
        BuildVisuals();
        QuestService.QuestsUpdated += RefreshMarkerVisual;
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += RefreshMarkerVisual;
            session.StatsOrVitalsChanged += RefreshMarkerVisual;
        }
        RefreshMarkerVisual();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        QuestService.QuestsUpdated -= RefreshMarkerVisual;
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted -= RefreshMarkerVisual;
            session.StatsOrVitalsChanged -= RefreshMarkerVisual;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _bobTime += dt;

        if (_questBeaconLabel is not null && _questBeaconLabel.Visible)
        {
            _questBeaconLabel.Position = new Vector3(0f, 3.05f + System.MathF.Sin(_bobTime * 3.0f) * 0.11f, 0f);
        }

        if (_beaconGem is not null && _beaconGem.Visible)
        {
            _beaconGem.Position = new Vector3(0f, 2.55f + System.MathF.Sin(_bobTime * 3.0f) * 0.11f, 0f);
            _beaconGem.RotateY(dt * 1.8f);
        }

        // Gently turn toward the player when within 7m!
        if (PlayerController3D.Instance is { } player)
        {
            Vector3 toPlayer = player.GlobalPosition - GlobalPosition;
            toPlayer.Y = 0f;
            if (toPlayer.LengthSquared() is > 0.2f and < 49f)
            {
                float targetYaw = Mathf.Atan2(toPlayer.X, toPlayer.Z);
                Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, targetYaw, Mathf.Clamp(dt * 5f, 0f, 1f)), 0f);
            }
        }
    }

    public NpcQuestMarkerKind CurrentMarkerState
        => QuestService.GetNpcMarkerState(GameSession.Instance?.ActiveCharacter, Definition.NpcId);

    public void RefreshMarkerVisual()
    {
        if (_questBeaconLabel is null || _beaconGem is null || _beaconGemMat is null)
        {
            return;
        }

        NpcQuestMarkerKind state = CurrentMarkerState;
        switch (state)
        {
            case NpcQuestMarkerKind.ReadyToTurnIn:
                _questBeaconLabel.Visible = true;
                _questBeaconLabel.Text = "?";
                _questBeaconLabel.Modulate = new Color(1.0f, 0.92f, 0.25f);
                _beaconGem.Visible = true;
                _beaconGemMat.AlbedoColor = new Color(1.0f, 0.88f, 0.22f);
                _beaconGemMat.Emission = new Color(1.0f, 0.82f, 0.18f);
                break;

            case NpcQuestMarkerKind.AvailableQuest:
                _questBeaconLabel.Visible = true;
                _questBeaconLabel.Text = "!";
                _questBeaconLabel.Modulate = new Color(1.0f, 0.82f, 0.22f);
                _beaconGem.Visible = true;
                _beaconGemMat.AlbedoColor = new Color(1.0f, 0.78f, 0.20f);
                _beaconGemMat.Emission = new Color(0.95f, 0.68f, 0.12f);
                break;

            case NpcQuestMarkerKind.InProgress:
                _questBeaconLabel.Visible = true;
                _questBeaconLabel.Text = "…";
                _questBeaconLabel.Modulate = new Color(0.76f, 0.82f, 0.90f);
                _beaconGem.Visible = false;
                break;

            default:
                _questBeaconLabel.Visible = false;
                _beaconGem.Visible = false;
                break;
        }
    }

    private void BuildVisuals()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        Color tunicCol = Definition.Style switch
        {
            NpcVisualStyle.Blacksmith => new Color(0.38f, 0.24f, 0.16f),
            NpcVisualStyle.VillagerFisher => new Color(0.24f, 0.42f, 0.54f),
            NpcVisualStyle.BearHunter => new Color(0.26f, 0.34f, 0.20f),
            NpcVisualStyle.RunicSeer => new Color(0.32f, 0.28f, 0.48f),
            NpcVisualStyle.YuleFather => new Color(0.72f, 0.13f, 0.14f),
            _ => new Color(0.18f, 0.20f, 0.26f)
        };

        Color cloakCol = Definition.Style switch
        {
            NpcVisualStyle.Blacksmith => new Color(0.22f, 0.16f, 0.12f),
            NpcVisualStyle.VillagerFisher => new Color(0.62f, 0.58f, 0.50f),
            NpcVisualStyle.BearHunter => new Color(0.34f, 0.24f, 0.15f),
            NpcVisualStyle.RunicSeer => new Color(0.75f, 0.80f, 0.88f),
            NpcVisualStyle.YuleFather => new Color(0.95f, 0.94f, 0.92f),
            _ => new Color(0.54f, 0.16f, 0.16f)
        };

        var tunicMat = new StandardMaterial3D { AlbedoColor = tunicCol, Roughness = 0.82f };
        var cloakMat = new StandardMaterial3D { AlbedoColor = cloakCol, Roughness = 0.88f };
        var skinMat = new StandardMaterial3D { AlbedoColor = new Color(0.84f, 0.70f, 0.58f), Roughness = 0.72f };
        var bootMat = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.13f, 0.10f), Roughness = 0.85f };

        // Legs & Boots
        AddBox("LeftLeg", new Vector3(-0.14f, 0.42f, 0f), new Vector3(0.18f, 0.82f, 0.18f), bootMat);
        AddBox("RightLeg", new Vector3(0.14f, 0.42f, 0f), new Vector3(0.18f, 0.82f, 0.18f), bootMat);

        // Torso & Shoulder Cloak
        AddBox("Torso", new Vector3(0f, 1.15f, 0f), new Vector3(0.48f, 0.68f, 0.30f), tunicMat);
        AddBox("Shoulders", new Vector3(0f, 1.44f, -0.02f), new Vector3(0.62f, 0.18f, 0.36f), cloakMat);
        AddBox("BackCloak", new Vector3(0f, 0.98f, -0.18f), new Vector3(0.52f, 0.96f, 0.08f), cloakMat);

        // Arms
        AddBox("LeftArm", new Vector3(-0.34f, 1.12f, 0.04f), new Vector3(0.16f, 0.58f, 0.16f), tunicMat);
        AddBox("RightArm", new Vector3(0.34f, 1.12f, 0.08f), new Vector3(0.16f, 0.58f, 0.16f), tunicMat);

        // Head & Hat/Hood
        AddBox("Head", new Vector3(0f, 1.68f, 0f), new Vector3(0.30f, 0.30f, 0.30f), skinMat);
        AddBox("Hood", new Vector3(0f, 1.82f, -0.02f), new Vector3(0.34f, 0.14f, 0.34f), cloakMat);

        if (Definition.Style == NpcVisualStyle.YuleFather)
        {
            // Full snowy-white Korvatunturi beard, red pointed Yule cap + pom-pom, and brass belt buckle!
            var beardMat = new StandardMaterial3D { AlbedoColor = new Color(0.96f, 0.96f, 0.98f), Roughness = 0.85f };
            var goldBuckleMat = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.78f, 0.24f), Metallic = 0.75f, Roughness = 0.30f };
            AddBox("YuleBeard", new Vector3(0f, 1.48f, 0.14f), new Vector3(0.28f, 0.34f, 0.12f), beardMat);
            AddBox("BeltStrap", new Vector3(0f, 0.96f, 0f), new Vector3(0.50f, 0.10f, 0.32f), bootMat);
            AddBox("BeltBuckle", new Vector3(0f, 0.96f, 0.165f), new Vector3(0.12f, 0.11f, 0.03f), goldBuckleMat);

            var yuleCapCone = new MeshInstance3D
            {
                Name = "YuleCapCone",
                Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.17f, Height = 0.38f, RadialSegments = 10 },
                Position = new Vector3(0f, 2.04f, -0.04f),
                Rotation = new Vector3(-0.22f, 0f, 0f),
                MaterialOverride = tunicMat
            };
            AddChild(yuleCapCone);

            var yulePom = new MeshInstance3D
            {
                Name = "YuleCapPom",
                Mesh = new SphereMesh { Radius = 0.065f, Height = 0.13f },
                Position = new Vector3(0f, 2.22f, -0.09f),
                MaterialOverride = beardMat
            };
            AddChild(yulePom);
        }

        // Warm Lantern Prop at NPC's side so Frontier NPCs stand out clearly
        var lanternPost = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.06f, Height = 1.6f, RadialSegments = 8 },
            Position = new Vector3(0.85f, 0.8f, 0.35f),
            MaterialOverride = bootMat
        };
        AddChild(lanternPost);

        var lanternOrb = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f },
            Position = new Vector3(0.85f, 1.68f, 0.35f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(1.0f, 0.84f, 0.42f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.76f, 0.28f),
                EmissionEnergyMultiplier = 2.4f
            }
        };
        AddChild(lanternOrb);

        var lanternLight = new OmniLight3D
        {
            Position = new Vector3(0.85f, 1.85f, 0.35f),
            LightColor = new Color(1.0f, 0.82f, 0.46f),
            LightEnergy = 1.6f,
            OmniRange = 7.5f
        };
        AddChild(lanternLight);

        // Upright Billboard Nameplate
        var nameLabel = new Label3D
        {
            Text = $"{Definition.DisplayName}\n<{Definition.RoleTitle}>",
            Position = new Vector3(0f, 2.18f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 26,
            OutlineSize = 8,
            Modulate = new Color(0.55f, 0.96f, 0.68f),
            OutlineModulate = new Color(0.04f, 0.06f, 0.08f)
        };
        AddChild(nameLabel);

        // Bobbing Golden Quest Gem + ! / ? Marker
        _beaconGemMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.82f, 0.20f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.75f, 0.15f),
            EmissionEnergyMultiplier = 2.6f
        };

        _beaconGem = new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(0.26f, 0.34f, 0.26f) },
            Position = new Vector3(0f, 2.55f, 0f),
            MaterialOverride = _beaconGemMat
        };
        AddChild(_beaconGem);

        _questBeaconLabel = new Label3D
        {
            Text = "!",
            Position = new Vector3(0f, 3.05f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 54,
            OutlineSize = 12,
            Modulate = new Color(1.0f, 0.86f, 0.22f),
            OutlineModulate = new Color(0.06f, 0.04f, 0.02f)
        };
        AddChild(_questBeaconLabel);
    }

    private void AddBox(string name, Vector3 pos, Vector3 size, Material mat)
    {
        AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = new BoxMesh { Size = size },
            Position = pos,
            MaterialOverride = mat
        });
    }
}
