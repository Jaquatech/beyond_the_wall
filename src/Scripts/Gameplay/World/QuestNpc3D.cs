using System;
using System.Collections.Generic;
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

    private Node3D? _bodyRig;
    private Label3D? _nameLabel;
    private Label3D? _questBeaconLabel;
    private MeshInstance3D? _beaconGem;
    private StandardMaterial3D? _beaconGemMat;
    private readonly List<MeshInstance3D> _npcAnimMeshes = new();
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
        EnsureColliders();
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

        if (_bodyRig is not null)
        {
            _bodyRig.Position = new Vector3(0f, System.MathF.Sin(_bobTime * 1.65f) * 0.018f, 0f);
            if (_npcAnimMeshes.Count > 0 && _bodyRig.Visible)
            {
                CharacterLimbAnimShader.UpdateMeshes(_npcAnimMeshes, 0f, 0f, _bobTime * 2.0f);
            }
        }

        if (_questBeaconLabel is not null && _questBeaconLabel.Visible)
        {
            _questBeaconLabel.Position = new Vector3(0f, 4.45f + System.MathF.Sin(_bobTime * 3.0f) * 0.16f, 0f);
        }

        if (_beaconGem is not null && _beaconGem.Visible)
        {
            _beaconGem.Position = new Vector3(0f, 3.55f + System.MathF.Sin(_bobTime * 3.0f) * 0.14f, 0f);
            _beaconGem.RotateY(dt * 1.8f);
        }

        if (PlayerController3D.Instance is { } player)
        {
            Vector3 toPlayer = player.GlobalPosition - GlobalPosition;
            toPlayer.Y = 0f;
            float distSq = toPlayer.LengthSquared();

            if (_nameLabel is not null)
            {
                const float NameVisibleDist = 20.0f;
                float playerDist = MathF.Sqrt(distSq);
                bool showName = playerDist <= NameVisibleDist;
                _nameLabel.Visible = showName;
                if (showName)
                {
                    float alpha = 1.0f - Mathf.Clamp((playerDist - 15.0f) / (NameVisibleDist - 15.0f), 0f, 1f);
                    _nameLabel.Modulate = new Color(0.55f, 0.96f, 0.68f, alpha);
                    _nameLabel.OutlineModulate = new Color(0.04f, 0.06f, 0.08f, alpha);
                }
            }

            // Gently turn only the NPC body rig toward the player (so their street-lamp post stays bolted to the ground!)
            if (_bodyRig is not null && distSq is > 0.2f and < 49f)
            {
                float localTargetYaw = Mathf.Atan2(toPlayer.X, toPlayer.Z) - Rotation.Y;
                _bodyRig.Rotation = new Vector3(0f, Mathf.LerpAngle(_bodyRig.Rotation.Y, localTargetYaw, Mathf.Clamp(dt * 5f, 0f, 1f)), 0f);
            }
        }
    }

    public NpcQuestMarkerKind CurrentMarkerState
        => QuestService.GetNpcMarkerState(GameSession.Instance?.ActiveCharacter, Definition.NpcId);

    private void EnsureColliders()
    {
        if (GetNodeOrNull<StaticBody3D>("NpcBodyCollider") is null)
        {
            var body = new StaticBody3D
            {
                Name = "NpcBodyCollider",
                CollisionLayer = 1,
                CollisionMask = 1,
                Position = new Vector3(0f, 1.05f, 0f)
            };
            body.AddChild(new CollisionShape3D
            {
                Shape = new CylinderShape3D { Radius = 0.48f, Height = 2.10f }
            });
            AddChild(body);
        }

        if (GetNodeOrNull<StaticBody3D>("NpcLanternCollider") is null)
        {
            var lanternBody = new StaticBody3D
            {
                Name = "NpcLanternCollider",
                CollisionLayer = 1,
                CollisionMask = 1,
                Position = new Vector3(0.84f, 1.05f, 0.36f)
            };
            lanternBody.AddChild(new CollisionShape3D
            {
                Shape = new CylinderShape3D { Radius = 0.22f, Height = 2.10f }
            });
            AddChild(lanternBody);
        }
    }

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

        NordicPbrLibrary.EnsureInitialized();

        _bodyRig = new Node3D { Name = "SculptedNpcBodyRig" };
        AddChild(_bodyRig);

        string npcGlbId = Definition.NpcId switch
        {
            "npc_ilmari" => GeneratedAssetLibrary.IlmariBlacksmithNpc,
            "npc_joulupukki" => GeneratedAssetLibrary.UkkoJoulupukkiNpc,
            "npc_aino" => GeneratedAssetLibrary.AinoHealerShamanNpc,
            "npc_elder_otso" => GeneratedAssetLibrary.JarlElderChieftainNpc,
            "npc_kultakaivaja_heikki" => GeneratedAssetLibrary.KultajokiProspectorNpc,
            "npc_kauko" => GeneratedAssetLibrary.FrontierScoutRangerNpc,
            "npc_vainamo" => GeneratedAssetLibrary.FrozenSeerOracleNpc,
            "npc_tapio" => GeneratedAssetLibrary.VikingHuscarlShield,
            _ => Definition.Style switch
            {
                NpcVisualStyle.Blacksmith => GeneratedAssetLibrary.IlmariBlacksmithNpc,
                NpcVisualStyle.YuleFather => GeneratedAssetLibrary.UkkoJoulupukkiNpc,
                NpcVisualStyle.VillagerFisher => GeneratedAssetLibrary.AinoHealerShamanNpc,
                NpcVisualStyle.BearHunter => GeneratedAssetLibrary.FrontierScoutRangerNpc,
                NpcVisualStyle.RunicSeer => GeneratedAssetLibrary.FrozenSeerOracleNpc,
                NpcVisualStyle.GateCommander => GeneratedAssetLibrary.VikingHuscarlShield,
                _ => GeneratedAssetLibrary.TavernSkaldBardNpc
            }
        };

        bool attachedSculptedNpc = false;
        _npcAnimMeshes.Clear();
        if (GeneratedAssetLibrary.InstantiateAsset(npcGlbId, Vector3.One * 1.28f, "GeneratedNpcGlb") is { } npcGlb)
        {
            _npcAnimMeshes.AddRange(CharacterLimbAnimShader.ApplyToCharacterNode(
                npcGlb,
                CharacterLimbAnimMode.Biped,
                parentForward: Vector3.Back,
                parentRight: Vector3.Left,
                legAmp: 0.5f,
                armAmp: 0.85f));
            _bodyRig.AddChild(npcGlb);
            _bodyRig.AddChild(new OmniLight3D
            {
                Name = "NpcPortraitFillLight",
                Position = new Vector3(0.38f, 2.15f, 1.30f),
                LightColor = new Color(1.0f, 0.91f, 0.78f),
                LightEnergy = 0.65f,
                OmniRange = 4.4f,
                OmniAttenuation = 1.6f,
                ShadowEnabled = false
            });
            attachedSculptedNpc = true;
        }

        var steelMat = NordicPbrLibrary.DarkSteelPlate;
        if (!attachedSculptedNpc)
        {
            Color tunicCol = Definition.Style switch
            {
                NpcVisualStyle.Blacksmith => new Color(0.28f, 0.18f, 0.13f),
                NpcVisualStyle.VillagerFisher => new Color(0.18f, 0.30f, 0.40f),
                NpcVisualStyle.BearHunter => new Color(0.20f, 0.27f, 0.18f),
                NpcVisualStyle.RunicSeer => new Color(0.22f, 0.20f, 0.36f),
                NpcVisualStyle.YuleFather => new Color(0.56f, 0.11f, 0.13f),
                _ => new Color(0.16f, 0.19f, 0.25f)
            };

            Color cloakCol = Definition.Style switch
            {
                NpcVisualStyle.Blacksmith => new Color(0.20f, 0.15f, 0.12f),
                NpcVisualStyle.VillagerFisher => new Color(0.42f, 0.40f, 0.36f),
                NpcVisualStyle.BearHunter => new Color(0.26f, 0.21f, 0.16f),
                NpcVisualStyle.RunicSeer => new Color(0.52f, 0.58f, 0.68f),
                NpcVisualStyle.YuleFather => new Color(0.84f, 0.87f, 0.92f),
                _ => new Color(0.38f, 0.14f, 0.15f)
            };

            var tunicMat = new StandardMaterial3D { AlbedoColor = tunicCol, Roughness = 0.84f, RimEnabled = true, Rim = 0.22f, RimTint = 0.30f };
            var cloakMat = new StandardMaterial3D { AlbedoColor = cloakCol, Roughness = 0.88f, RimEnabled = true, Rim = 0.24f, RimTint = 0.28f };
            var trouserMat = new StandardMaterial3D { AlbedoColor = new Color(0.14f, 0.14f, 0.16f), Roughness = 0.88f };
            var skinMat = new StandardMaterial3D { AlbedoColor = new Color(0.76f, 0.61f, 0.50f), Roughness = 0.72f };
            var eyeMat = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.10f), Roughness = 0.35f };
            var furMat = NordicPbrLibrary.NordicWolfPelt;
            var leatherMat = NordicPbrLibrary.WeatheredLeather;
            var ironMat = NordicPbrLibrary.ForgedIronArmor;
            var timberMat = NordicPbrLibrary.TimberPlanks;
            var brassMat = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.66f, 0.26f), Metallic = 0.82f, Roughness = 0.30f };
            var hairSilverMat = new StandardMaterial3D { AlbedoColor = new Color(0.68f, 0.70f, 0.74f), Roughness = 0.84f };
            var hairAuburnMat = new StandardMaterial3D { AlbedoColor = new Color(0.42f, 0.24f, 0.14f), Roughness = 0.82f };

            // Sculpted Legs & Fur-Cuffed Nordic Boots
            foreach (float xSign in new[] { -1f, 1f })
            {
                float lx = xSign * 0.135f;
                AddPart("LegThigh", new CapsuleMesh { Radius = 0.095f, Height = 0.50f }, trouserMat, new Vector3(lx, 0.64f, 0f));
                AddPart("BootCalf", new CapsuleMesh { Radius = 0.092f, Height = 0.42f }, leatherMat, new Vector3(lx, 0.25f, 0f));
                AddPart("BootFoot", new BoxMesh { Size = new Vector3(0.16f, 0.11f, 0.27f) }, leatherMat, new Vector3(lx, 0.06f, 0.055f));
                AddPart("BootFurCuff", new CylinderMesh { TopRadius = 0.115f, BottomRadius = 0.105f, Height = 0.11f, RadialSegments = 10 }, furMat, new Vector3(lx, 0.44f, 0f));
            }

            // Tapered Tunic Skirt + Broad Chest Torso + Leather Waist Belt & Brass Buckle
            AddPart("TunicSkirt", new CylinderMesh { TopRadius = 0.21f, BottomRadius = 0.27f, Height = 0.40f, RadialSegments = 12 }, tunicMat, new Vector3(0f, 0.86f, 0f));
            AddPart("TorsoChest", new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.20f, Height = 0.56f, RadialSegments = 12 }, tunicMat, new Vector3(0f, 1.24f, 0f));
            AddPart("BeltStrap", new CylinderMesh { TopRadius = 0.222f, BottomRadius = 0.226f, Height = 0.095f, RadialSegments = 12 }, leatherMat, new Vector3(0f, 0.99f, 0f));
            AddPart("BeltBuckle", new BoxMesh { Size = new Vector3(0.10f, 0.095f, 0.04f) }, brassMat, new Vector3(0f, 0.99f, 0.22f));

            // Layered Wolf-Pelt Shoulder Mantle + Sweeping Back Cloak
            AddPart("ShoulderMantle", new CapsuleMesh { Radius = 0.18f, Height = 0.62f }, furMat,
                new Vector3(0f, 1.46f, -0.02f), new Vector3(0f, 0f, Mathf.Pi * 0.5f));
            AddPart("BackCloak", new BoxMesh { Size = new Vector3(0.54f, 0.98f, 0.08f) }, cloakMat,
                new Vector3(0f, 0.98f, -0.22f), new Vector3(0.08f, 0f, 0f));

            // Articulated Upper/Fore Arms & Mittens
            AddPart("LeftUpperArm", new CapsuleMesh { Radius = 0.075f, Height = 0.34f }, tunicMat,
                new Vector3(-0.30f, 1.32f, 0.02f), new Vector3(0f, 0f, 0.14f));
            AddPart("LeftForearm", new CapsuleMesh { Radius = 0.068f, Height = 0.30f }, cloakMat,
                new Vector3(-0.34f, 1.07f, 0.08f), new Vector3(-0.35f, 0f, 0.06f));
            AddPart("LeftHand", new SphereMesh { Radius = 0.062f, Height = 0.12f }, leatherMat, new Vector3(-0.35f, 0.94f, 0.16f));

            AddPart("RightUpperArm", new CapsuleMesh { Radius = 0.075f, Height = 0.34f }, tunicMat,
                new Vector3(0.30f, 1.32f, 0.02f), new Vector3(0f, 0f, -0.14f));
            AddPart("RightForearm", new CapsuleMesh { Radius = 0.068f, Height = 0.30f }, cloakMat,
                new Vector3(0.34f, 1.07f, 0.12f), new Vector3(-0.55f, 0f, -0.06f));
            AddPart("RightHand", new SphereMesh { Radius = 0.062f, Height = 0.12f }, leatherMat, new Vector3(0.35f, 0.97f, 0.23f));

            // Neck & Sculpted Oval Head + Facial Details
            AddPart("Neck", new CylinderMesh { TopRadius = 0.075f, BottomRadius = 0.085f, Height = 0.16f, RadialSegments = 10 }, skinMat, new Vector3(0f, 1.56f, 0f));
            AddPart("Head", new SphereMesh { Radius = 0.155f, Height = 0.33f, RadialSegments = 14, Rings = 8 }, skinMat, new Vector3(0f, 1.72f, 0.01f));
            AddPart("Nose", new BoxMesh { Size = new Vector3(0.036f, 0.065f, 0.045f) }, skinMat, new Vector3(0f, 1.71f, 0.16f));
            AddPart("LeftEye", new SphereMesh { Radius = 0.018f, Height = 0.036f }, eyeMat, new Vector3(-0.055f, 1.745f, 0.142f));
            AddPart("RightEye", new SphereMesh { Radius = 0.018f, Height = 0.036f }, eyeMat, new Vector3(0.055f, 1.745f, 0.142f));

            // Role-Specific Nordic Attire, Headgear & Craftsman/Warden Hand Props
            switch (Definition.Style)
            {
                case NpcVisualStyle.Blacksmith:
                    AddPart("SmithApron", new BoxMesh { Size = new Vector3(0.38f, 0.72f, 0.06f) }, leatherMat, new Vector3(0f, 0.94f, 0.22f));
                    AddPart("LeftBracer", new CylinderMesh { TopRadius = 0.082f, BottomRadius = 0.076f, Height = 0.22f, RadialSegments = 10 }, ironMat,
                        new Vector3(-0.34f, 1.07f, 0.09f), new Vector3(-0.35f, 0f, 0.06f));
                    AddPart("RightBracer", new CylinderMesh { TopRadius = 0.082f, BottomRadius = 0.076f, Height = 0.22f, RadialSegments = 10 }, ironMat,
                        new Vector3(0.34f, 1.07f, 0.13f), new Vector3(-0.55f, 0f, -0.06f));
                    AddPart("SmithBeard", new CapsuleMesh { Radius = 0.095f, Height = 0.26f }, hairAuburnMat, new Vector3(0f, 1.56f, 0.11f));
                    AddPart("SmithHair", new SphereMesh { Radius = 0.165f, Height = 0.22f, RadialSegments = 12, Rings = 6 }, hairAuburnMat, new Vector3(0f, 1.80f, -0.02f));
                    AddPart("HammerHaft", new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.024f, Height = 0.56f, RadialSegments = 8 }, timberMat,
                        new Vector3(0.36f, 1.12f, 0.28f), new Vector3(0.45f, 0f, -0.10f));
                    AddPart("HammerHead", new BoxMesh { Size = new Vector3(0.11f, 0.11f, 0.22f) }, ironMat,
                        new Vector3(0.38f, 1.34f, 0.39f), new Vector3(0.45f, 0f, -0.10f));
                    break;

                case NpcVisualStyle.VillagerFisher:
                    AddPart("FisherHood", new SphereMesh { Radius = 0.172f, Height = 0.26f, RadialSegments = 12, Rings = 6 }, cloakMat, new Vector3(0f, 1.79f, -0.02f));
                    AddPart("LeftBraid", new CapsuleMesh { Radius = 0.036f, Height = 0.34f }, hairAuburnMat, new Vector3(-0.13f, 1.54f, 0.07f));
                    AddPart("RightBraid", new CapsuleMesh { Radius = 0.036f, Height = 0.34f }, hairAuburnMat, new Vector3(0.13f, 1.54f, 0.07f));
                    AddPart("FishCreel", new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.15f, Height = 0.30f, RadialSegments = 10 }, timberMat,
                        new Vector3(-0.27f, 0.88f, -0.05f), new Vector3(0f, 0f, 0.18f));
                    AddPart("HarpoonShaft", new CylinderMesh { TopRadius = 0.022f, BottomRadius = 0.024f, Height = 1.92f, RadialSegments = 8 }, timberMat,
                        new Vector3(0.38f, 0.98f, 0.24f), new Vector3(-0.08f, 0f, -0.05f));
                    AddPart("HarpoonTip", new CylinderMesh { TopRadius = 0.005f, BottomRadius = 0.042f, Height = 0.22f, RadialSegments = 6 }, ironMat,
                        new Vector3(0.43f, 2.02f, 0.16f), new Vector3(-0.08f, 0f, -0.05f));
                    break;

                case NpcVisualStyle.BearHunter:
                    AddPart("FurHood", new SphereMesh { Radius = 0.182f, Height = 0.28f, RadialSegments = 12, Rings = 6 }, furMat, new Vector3(0f, 1.79f, -0.02f));
                    AddPart("HunterBeard", new CapsuleMesh { Radius = 0.085f, Height = 0.20f }, hairAuburnMat, new Vector3(0f, 1.59f, 0.11f));
                    AddPart("Quiver", new CylinderMesh { TopRadius = 0.068f, BottomRadius = 0.055f, Height = 0.56f, RadialSegments = 10 }, leatherMat,
                        new Vector3(-0.14f, 1.34f, -0.26f), new Vector3(0.22f, 0f, 0.32f));
                    AddPart("BowArc", new TorusMesh { InnerRadius = 0.54f, OuterRadius = 0.575f, Rings = 16, RingSegments = 6 }, timberMat,
                        new Vector3(-0.40f, 1.10f, 0.14f), new Vector3(0f, Mathf.Pi * 0.5f, 0.20f));
                    break;

                case NpcVisualStyle.RunicSeer:
                    AddPart("SeerCowl", new SphereMesh { Radius = 0.185f, Height = 0.30f, RadialSegments = 12, Rings = 6 }, cloakMat, new Vector3(0f, 1.79f, -0.03f));
                    AddPart("SeerBeard", new CapsuleMesh { Radius = 0.085f, Height = 0.34f }, hairSilverMat, new Vector3(0f, 1.52f, 0.11f));
                    var seerCrystalMat = new StandardMaterial3D
                    {
                        AlbedoColor = new Color(0.32f, 0.90f, 1.0f),
                        EmissionEnabled = true,
                        Emission = new Color(0.26f, 0.84f, 1.0f),
                        EmissionEnergyMultiplier = 2.4f
                    };
                    AddPart("SeerStaff", new CylinderMesh { TopRadius = 0.026f, BottomRadius = 0.032f, Height = 1.88f, RadialSegments = 8 }, NordicPbrLibrary.BirchWhiteBark,
                        new Vector3(0.40f, 0.96f, 0.24f), new Vector3(-0.08f, 0f, -0.05f));
                    AddPart("StaffCrystal", new PrismMesh { Size = new Vector3(0.14f, 0.24f, 0.14f) }, seerCrystalMat,
                        new Vector3(0.45f, 2.02f, 0.16f));
                    break;

                case NpcVisualStyle.GateCommander:
                    AddPart("HelmDome", new SphereMesh { Radius = 0.175f, Height = 0.25f, RadialSegments = 14, Rings = 6 }, steelMat, new Vector3(0f, 1.80f, 0f));
                    AddPart("HelmNoseGuard", new BoxMesh { Size = new Vector3(0.045f, 0.14f, 0.03f) }, ironMat, new Vector3(0f, 1.73f, 0.165f));
                    AddPart("LeftPauldron", new SphereMesh { Radius = 0.135f, Height = 0.20f }, ironMat, new Vector3(-0.30f, 1.44f, 0f));
                    AddPart("RightPauldron", new SphereMesh { Radius = 0.135f, Height = 0.20f }, ironMat, new Vector3(0.30f, 1.44f, 0f));
                    AddPart("CommanderBeard", new CapsuleMesh { Radius = 0.085f, Height = 0.22f }, hairSilverMat, new Vector3(0f, 1.58f, 0.11f));
                    AddPart("RoundShield", new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.34f, Height = 0.06f, RadialSegments = 14 }, cloakMat,
                        new Vector3(-0.44f, 1.06f, 0.16f), new Vector3(0f, 0f, Mathf.Pi * 0.5f));
                    AddPart("ShieldBoss", new SphereMesh { Radius = 0.09f, Height = 0.14f }, ironMat, new Vector3(-0.47f, 1.06f, 0.16f));
                    AddPart("SwordBlade", new BoxMesh { Size = new Vector3(0.05f, 0.78f, 0.10f) }, ironMat,
                        new Vector3(0.36f, 1.36f, 0.24f), new Vector3(0.24f, 0f, -0.05f));
                    AddPart("SwordGuard", new BoxMesh { Size = new Vector3(0.22f, 0.04f, 0.06f) }, brassMat,
                        new Vector3(0.36f, 1.00f, 0.23f), new Vector3(0.24f, 0f, -0.05f));
                    break;

                case NpcVisualStyle.YuleFather:
                    var arcticFurMat = NordicPbrLibrary.ArcticSnowCap;
                    AddPart("YuleBeard", new CapsuleMesh { Radius = 0.125f, Height = 0.34f }, arcticFurMat, new Vector3(0f, 1.52f, 0.12f));
                    AddPart("YuleCoatTrim", new CylinderMesh { TopRadius = 0.27f, BottomRadius = 0.28f, Height = 0.12f, RadialSegments = 12 }, arcticFurMat, new Vector3(0f, 0.70f, 0f));
                    AddPart("YuleCollarTrim", new CylinderMesh { TopRadius = 0.21f, BottomRadius = 0.23f, Height = 0.12f, RadialSegments = 12 }, arcticFurMat, new Vector3(0f, 1.52f, 0f));
                    AddPart("YuleCapCone", new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.17f, Height = 0.42f, RadialSegments = 12 }, tunicMat,
                        new Vector3(0f, 1.98f, -0.04f), new Vector3(-0.24f, 0f, 0f));
                    AddPart("YuleCapPom", new SphereMesh { Radius = 0.065f, Height = 0.13f }, arcticFurMat, new Vector3(0f, 2.17f, -0.10f));
                    AddPart("YuleCrook", new CylinderMesh { TopRadius = 0.026f, BottomRadius = 0.032f, Height = 1.84f, RadialSegments = 8 }, timberMat,
                        new Vector3(0.40f, 0.94f, 0.24f), new Vector3(-0.08f, 0f, -0.05f));
                    AddPart("YuleBell", new SphereMesh { Radius = 0.075f, Height = 0.15f }, brassMat, new Vector3(0.45f, 1.88f, 0.18f));
                    break;
            }
        }

        // Wrought-Iron Crook Lantern Post beside the NPC (sculpted Run 11 GLB when GPU active)
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.HangingIronLanternPost, Vector3.One * 0.74f, "NpcLanternPostGlb") is { } lanternGlb)
        {
            lanternGlb.Position = new Vector3(0.82f, 0f, 0.36f);
            lanternGlb.Rotation = new Vector3(0f, Mathf.Pi, 0f);
            AddChild(lanternGlb);
        }
        else
        {
            var lanternPostMat = steelMat;
            var lanternFlameMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(1.0f, 0.80f, 0.36f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.70f, 0.24f),
                EmissionEnergyMultiplier = 2.6f
            };
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.036f, BottomRadius = 0.062f, Height = 1.95f, RadialSegments = 8 },
                Position = new Vector3(0.88f, 0.97f, 0.36f),
                MaterialOverride = lanternPostMat
            });
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.36f, 0.055f, 0.055f) },
                Position = new Vector3(0.74f, 1.92f, 0.36f),
                MaterialOverride = lanternPostMat
            });
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.07f, Height = 0.08f, RadialSegments = 6 },
                Position = new Vector3(0.58f, 1.84f, 0.36f),
                MaterialOverride = lanternPostMat
            });
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.095f, BottomRadius = 0.085f, Height = 0.20f, RadialSegments = 6 },
                Position = new Vector3(0.58f, 1.71f, 0.36f),
                MaterialOverride = lanternFlameMat
            });
            AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.08f, Height = 0.05f, RadialSegments = 6 },
                Position = new Vector3(0.58f, 1.59f, 0.36f),
                MaterialOverride = lanternPostMat
            });
        }

        AddChild(new OmniLight3D
        {
            Position = new Vector3(0.58f, 1.74f, 0.36f),
            LightColor = new Color(1.0f, 0.76f, 0.38f),
            LightEnergy = 1.45f,
            OmniRange = 7.5f
        });

        // Dynamic distance-faded Billboard Nameplate (appears within 20m)
        _nameLabel = new Label3D
        {
            Text = Definition.DisplayName,
            Position = new Vector3(0f, 2.92f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 26,
            OutlineSize = 8,
            Modulate = new Color(0.55f, 0.96f, 0.68f),
            OutlineModulate = new Color(0.04f, 0.06f, 0.08f),
            Visible = false
        };
        AddChild(_nameLabel);

        // Bobbing Golden Quest Gem + Large ! / ? Marker
        _beaconGemMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.82f, 0.20f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.75f, 0.15f),
            EmissionEnergyMultiplier = 2.6f,
            NoDepthTest = true,
            RenderPriority = 14
        };

        _beaconGem = new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(0.42f, 0.56f, 0.42f) },
            Position = new Vector3(0f, 3.55f, 0f),
            MaterialOverride = _beaconGemMat
        };
        AddChild(_beaconGem);

        _questBeaconLabel = new Label3D
        {
            Text = "!",
            Position = new Vector3(0f, 4.45f, 0f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 15,
            FontSize = 112,
            OutlineSize = 20,
            PixelSize = 0.0115f,
            Modulate = new Color(1.0f, 0.86f, 0.22f),
            OutlineModulate = new Color(0.06f, 0.04f, 0.02f)
        };
        AddChild(_questBeaconLabel);
    }

    private void AddPart(string name, Mesh mesh, Material mat, Vector3 pos, Vector3? rot = null)
    {
        Node host = _bodyRig ?? (Node)this;
        host.AddChild(new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            Position = pos,
            Rotation = rot ?? Vector3.Zero,
            MaterialOverride = mat
        });
    }
}
