using System;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Enemies;

/// <summary>
/// Categorizes the payload type of a 3D world loot drop.
/// </summary>
public enum LootDropKind
{
    Equipment = 0,
    Gold = 1,
    HealthPotion = 2
}

/// <summary>
/// 3D world loot drop rendering a glowing vertical rarity beam and floating billboard nameplate.
/// Automatically collects Gold and Potions within 3.0m and Equipment within 2.2m of the player.
/// </summary>
public partial class LootPickup3D : Node3D
{
    private const float GoldPotionCollectRadius = 3.0f;
    private const float EquipmentCollectRadius = 2.2f;
    private const float InteractPickupRadius = 3.4f;

    private Node3D? _visualRoot;
    private Node3D? _propPivot;
    private Label3D? _nameplate;
    private float _bobTime;
    private float _pickupBlockCooldown;
    private bool _collected;
    private bool _hiddenByFilter;
    private bool _filterSubscribed;

    /// <summary>Type of loot carried by this world pickup.</summary>
    public LootDropKind Kind { get; private set; } = LootDropKind.Gold;

    /// <summary>Equipment item payload when <see cref="Kind"/> is <see cref="LootDropKind.Equipment"/>.</summary>
    public ItemData? Item { get; private set; }

    /// <summary>Gold amount when <see cref="Kind"/> is <see cref="LootDropKind.Gold"/>.</summary>
    public long GoldAmount { get; private set; }

    /// <summary>Potion count when <see cref="Kind"/> is <see cref="LootDropKind.HealthPotion"/>.</summary>
    public int PotionCount { get; private set; } = 1;

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("world_loot_drops");
        _bobTime = Random.Shared.NextSingle() * Mathf.Tau;
        if (!_filterSubscribed)
        {
            LootFilterService.FilterChanged += OnLootFilterChanged;
            _filterSubscribed = true;
        }
        RebuildVisuals();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_filterSubscribed)
        {
            LootFilterService.FilterChanged -= OnLootFilterChanged;
            _filterSubscribed = false;
        }
    }

    private void OnLootFilterChanged()
    {
        if (_collected || !IsInstanceValid(this) || Kind != LootDropKind.Equipment)
        {
            return;
        }

        RebuildVisuals();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (_collected)
        {
            return;
        }

        float dt = (float)delta;
        if (_pickupBlockCooldown > 0f)
        {
            _pickupBlockCooldown = Mathf.Max(0f, _pickupBlockCooldown - dt);
        }

        if (_hiddenByFilter)
        {
            return;
        }

        _bobTime += dt;
        if (_propPivot is not null && IsInstanceValid(_propPivot))
        {
            _propPivot.Rotation = new Vector3(0f, _bobTime * 1.4f, 0f);
            _propPivot.Position = new Vector3(0f, 0.35f + Mathf.Sin(_bobTime * 2.6f) * 0.08f, 0f);
        }

        PlayerController3D? player = PlayerController3D.Instance;
        GameSession? session = GameSession.Instance;
        if (player is null || !IsInstanceValid(player) || !player.IsAlive || session is null)
        {
            return;
        }

        Vector3 playerPos = player.GlobalPosition;
        Vector3 deltaPos = playerPos - GlobalPosition;
        float horizontalDist = new Vector2(deltaPos.X, deltaPos.Z).Length();
        float verticalDiff = Mathf.Abs(deltaPos.Y);
        if (verticalDiff > 3.5f)
        {
            return;
        }

        if (Kind == LootDropKind.Gold || Kind == LootDropKind.HealthPotion)
        {
            if (horizontalDist <= GoldPotionCollectRadius)
            {
                CollectConsumableOrGold(session, player.TargetCenterGlobal);
            }
            return;
        }

        if (Kind == LootDropKind.Equipment && Item is not null)
        {
            if (_hiddenByFilter)
            {
                return;
            }
            bool interactPressed = !session.IsUiModalOpen && Input.IsActionJustPressed("jump_interact");
            if ((_pickupBlockCooldown <= 0f && horizontalDist <= EquipmentCollectRadius) ||
                (interactPressed && horizontalDist <= InteractPickupRadius))
            {
                CollectEquipment(session, player.TargetCenterGlobal);
            }
        }
    }

    /// <summary>Temporarily suppresses proximity auto-pickup after manually dropping an item from the backpack.</summary>
    public void BlockAutoPickup(float seconds = 3.0f)
    {
        _pickupBlockCooldown = MathF.Max(_pickupBlockCooldown, MathF.Max(0.25f, seconds));
    }

    /// <summary>Configures this pickup to hold an equipment <see cref="ItemData"/>.</summary>
    public void SetupItem(ItemData item)
    {
        Kind = LootDropKind.Equipment;
        Item = item;
        GoldAmount = 0;
        PotionCount = 0;
        if (IsInsideTree())
        {
            RebuildVisuals();
        }
    }

    /// <summary>Configures this pickup to hold a Gold pile.</summary>
    public void SetupGold(long amount)
    {
        Kind = LootDropKind.Gold;
        Item = null;
        GoldAmount = Math.Max(1, amount);
        PotionCount = 0;
        if (IsInsideTree())
        {
            RebuildVisuals();
        }
    }

    /// <summary>Configures this pickup to hold one or more Health Potions.</summary>
    public void SetupPotion(int count = 1)
    {
        Kind = LootDropKind.HealthPotion;
        Item = null;
        GoldAmount = 0;
        PotionCount = Math.Max(1, count);
        if (IsInsideTree())
        {
            RebuildVisuals();
        }
    }

    /// <summary>Spawns an equipment drop on the terrain near <paramref name="worldPosition"/>.</summary>
    public static LootPickup3D SpawnItemDrop(Node parent, Vector3 worldPosition, ItemData item)
    {
        LootPickup3D pickup = new LootPickup3D();
        pickup.SetupItem(item);
        AttachAtGroundPosition(parent, pickup, worldPosition);
        return pickup;
    }

    /// <summary>Spawns a Gold drop on the terrain near <paramref name="worldPosition"/>.</summary>
    public static LootPickup3D SpawnGoldDrop(Node parent, Vector3 worldPosition, long amount)
    {
        LootPickup3D pickup = new LootPickup3D();
        pickup.SetupGold(amount);
        AttachAtGroundPosition(parent, pickup, worldPosition);
        return pickup;
    }

    /// <summary>Spawns a Health Potion drop on the terrain near <paramref name="worldPosition"/>.</summary>
    public static LootPickup3D SpawnPotionDrop(Node parent, Vector3 worldPosition, int count = 1)
    {
        LootPickup3D pickup = new LootPickup3D();
        pickup.SetupPotion(count);
        AttachAtGroundPosition(parent, pickup, worldPosition);
        return pickup;
    }

    /// <summary>Returns the canonical display color for a given <see cref="ItemRarity"/>.</summary>
    public static Color GetRarityColor(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => new Color(0.92f, 0.94f, 0.98f),
        ItemRarity.Magic => new Color(0.26f, 0.62f, 1.0f),
        ItemRarity.Legendary => new Color(1.0f, 0.52f, 0.12f),
        ItemRarity.Unique => new Color(1.0f, 0.84f, 0.20f),
        ItemRarity.Mythic => new Color(0.88f, 0.14f, 0.62f),
        _ => Colors.White
    };

    private static void AttachAtGroundPosition(Node parent, LootPickup3D pickup, Vector3 worldPosition)
    {
        float groundY = LaplandWorldBuilder.Instance?.SampleLaplandHeight(worldPosition.X, worldPosition.Z)
            ?? worldPosition.Y;
        Vector3 grounded = new Vector3(worldPosition.X, groundY, worldPosition.Z);

        parent.AddChild(pickup);
        if (parent.IsInsideTree())
        {
            pickup.GlobalPosition = grounded;
        }
        else
        {
            pickup.Position = grounded;
        }
    }

    private void CollectConsumableOrGold(GameSession session, Vector3 feedbackOrigin)
    {
        Node popupHost = GetParent() ?? this;

        if (Kind == LootDropKind.Gold)
        {
            _collected = true;
            NordicAudioService.Play(NordicSfxKind.GoldCoinChime, 0.75f);
            session.AddGold(GoldAmount);
            FloatingText3D.Spawn(
                popupHost,
                feedbackOrigin + new Vector3(0f, 0.5f, 0f),
                $"+{GoldAmount} Gold",
                new Color(1.0f, 0.84f, 0.22f),
                1.05f,
                1.0f);
            QueueFree();
            return;
        }

        if (Kind == LootDropKind.HealthPotion)
        {
            int added = session.AddPotions(PotionCount);
            if (added > 0)
            {
                _collected = true;
                NordicAudioService.Play(NordicSfxKind.LootDropPing, 0.70f);
                FloatingText3D.Spawn(
                    popupHost,
                    feedbackOrigin + new Vector3(0f, 0.5f, 0f),
                    $"+{added} Potion",
                    new Color(0.98f, 0.34f, 0.42f),
                    1.05f,
                    1.0f);
                QueueFree();
                return;
            }

            if (session.CurrentHealth < session.Stats.MaxHealth - 1f)
            {
                _collected = true;
                float heal = session.Stats.MaxHealth * 0.25f;
                session.Heal(heal);
                NordicAudioService.Play(NordicSfxKind.PotionGulp, 0.75f);
                FloatingText3D.Spawn(
                    popupHost,
                    feedbackOrigin + new Vector3(0f, 0.5f, 0f),
                    $"+{Mathf.RoundToInt(heal)} HP (Belt Full)",
                    new Color(0.42f, 0.96f, 0.54f),
                    1.05f,
                    1.0f);
                QueueFree();
            }
        }
    }

    private void CollectEquipment(GameSession session, Vector3 feedbackOrigin)
    {
        if (Item is null)
        {
            QueueFree();
            return;
        }

        NordicAudioService.Play(NordicSfxKind.LootDropPing, 0.95f);

        if (session.TryPickupItem(Item))
        {
            _collected = true;
            Node popupHost = GetParent() ?? this;
            Color color = LootFilterService.Evaluate(Item).RecolorOverride ?? GetRarityColor(Item.Rarity);
            FloatingText3D.Spawn(
                popupHost,
                feedbackOrigin + new Vector3(0f, 0.7f, 0f),
                Item.DisplayName,
                color,
                1.08f,
                1.2f);
            session.PostNotification($"Looted [{Item.Rarity}] {Item.DisplayName}");
            QueueFree();
        }
        else if (_pickupBlockCooldown <= 0f)
        {
            _pickupBlockCooldown = 3.0f;
            session.PostNotification("Backpack full! Salvage gear at Rovakylä Forge.");
        }
    }

    private void RebuildVisuals()
    {
        if (_visualRoot is not null && IsInstanceValid(_visualRoot))
        {
            _visualRoot.QueueFree();
        }
        _propPivot = null;
        _nameplate = null;

        _visualRoot = new Node3D { Name = "LootVisuals" };
        AddChild(_visualRoot);

        _hiddenByFilter = false;
        Color accentColor;
        string labelText;
        float beamHeight;
        float beamRadius;
        bool emphasizeLabel = false;

        if (Kind == LootDropKind.Equipment && Item is not null)
        {
            LootFilterDecision decision = LootFilterService.Evaluate(Item);
            if (!decision.IsVisible)
            {
                _hiddenByFilter = true;
                Visible = false;
                return;
            }

            Visible = true;
            accentColor = decision.RecolorOverride ?? GetRarityColor(Item.Rarity);
            labelText = Item.Rarity >= ItemRarity.Legendary
                ? $"★ [{Item.Rarity}] {Item.DisplayName}"
                : Item.DisplayName;
            (beamHeight, beamRadius) = Item.Rarity switch
            {
                ItemRarity.Mythic => (9.5f, 0.26f),
                ItemRarity.Unique => (7.8f, 0.22f),
                ItemRarity.Legendary => (6.4f, 0.18f),
                ItemRarity.Magic => (2.6f, 0.11f),
                _ => (1.6f, 0.08f)
            };

            if (decision.RecolorOverride.HasValue)
            {
                beamHeight = MathF.Max(beamHeight, 5.8f);
                beamRadius = MathF.Max(beamRadius, 0.16f);
                if (!labelText.StartsWith("★ ", StringComparison.Ordinal))
                {
                    labelText = $"★ {labelText}";
                }
                emphasizeLabel = true;
            }
        }
        else if (Kind == LootDropKind.HealthPotion)
        {
            Visible = true;
            accentColor = new Color(0.95f, 0.18f, 0.28f);
            labelText = PotionCount > 1 ? $"Health Potion x{PotionCount}" : "Health Potion";
            beamHeight = 1.4f;
            beamRadius = 0.07f;
        }
        else
        {
            Visible = true;
            accentColor = new Color(1.0f, 0.82f, 0.18f);
            labelText = $"{GoldAmount} Gold";
            beamHeight = 1.25f;
            beamRadius = 0.065f;
        }

        // Additive unshaded vertical rarity beam.
        StandardMaterial3D beamMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(accentColor.R, accentColor.G, accentColor.B, 0.42f),
            DisableReceiveShadows = true
        };

        MeshInstance3D beamMesh = new MeshInstance3D
        {
            Name = "RarityBeam",
            Mesh = new CylinderMesh
            {
                TopRadius = beamRadius * 0.28f,
                BottomRadius = beamRadius,
                Height = beamHeight,
                RadialSegments = 14
            },
            MaterialOverride = beamMaterial,
            Position = new Vector3(0f, beamHeight * 0.5f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _visualRoot.AddChild(beamMesh);

        // Ground halo ring under drop.
        StandardMaterial3D haloMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = new Color(accentColor.R, accentColor.G, accentColor.B, 0.55f)
        };
        MeshInstance3D haloRing = new MeshInstance3D
        {
            Name = "GroundHalo",
            Mesh = new TorusMesh
            {
                InnerRadius = beamRadius * 1.4f,
                OuterRadius = beamRadius * 2.2f,
                Rings = 16,
                RingSegments = 8
            },
            MaterialOverride = haloMaterial,
            Position = new Vector3(0f, 0.04f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _visualRoot.AddChild(haloRing);

        // Rotating 3D drop prop at base (sculpted Run 17 GLB when GPU active).
        _propPivot = new Node3D
        {
            Name = "DropPropPivot",
            Position = new Vector3(0f, 0.35f, 0f)
        };
        _visualRoot.AddChild(_propPivot);

        (string dropAssetId, float dropScale) = Kind switch
        {
            LootDropKind.Gold => (GeneratedAssetLibrary.GoldCoinPouchPile, 0.85f),
            LootDropKind.HealthPotion => (GeneratedAssetLibrary.CrimsonHealthElixirFlask, 0.90f),
            _ when Item?.Rarity >= ItemRarity.Legendary => (GeneratedAssetLibrary.LegendaryRunedCofferDrop, 0.72f),
            _ => (GeneratedAssetLibrary.LeatherLootSatchelDrop, 0.85f)
        };

        if (RenderingServer.GetRenderingDevice() is not null &&
            GeneratedAssetLibrary.InstantiateAsset(dropAssetId, Vector3.One * dropScale, "GeneratedLootGlb") is { } lootGlb)
        {
            lootGlb.Position = new Vector3(0f, -0.18f, 0f);
            _propPivot.AddChild(lootGlb);
        }
        else
        {
            StandardMaterial3D propMaterial = new StandardMaterial3D
            {
                AlbedoColor = accentColor,
                Metallic = Kind == LootDropKind.HealthPotion ? 0.15f : 0.72f,
                Roughness = Kind == LootDropKind.HealthPotion ? 0.18f : 0.32f,
                EmissionEnabled = true,
                Emission = accentColor,
                EmissionEnergyMultiplier = 0.85f
            };

            Mesh propMesh = Kind switch
            {
                LootDropKind.Gold => new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.24f, Height = 0.12f, RadialSegments = 12 },
                LootDropKind.HealthPotion => new CapsuleMesh { Radius = 0.13f, Height = 0.36f },
                _ => new BoxMesh { Size = new Vector3(0.36f, 0.28f, 0.26f) }
            };

            MeshInstance3D propInstance = new MeshInstance3D
            {
                Name = "DropMesh",
                Mesh = propMesh,
                MaterialOverride = propMaterial
            };
            _propPivot.AddChild(propInstance);
        }

        if (Kind == LootDropKind.Equipment && Item is not null && Item.Rarity >= ItemRarity.Legendary)
        {
            // Bright inner core sky-beam + rising star-mote particles for Legendary / Unique / Mythic drops!
            StandardMaterial3D coreBeamMat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                AlbedoColor = new Color(1.0f, 0.96f, 0.85f, 0.68f)
            };
            MeshInstance3D innerCore = new MeshInstance3D
            {
                Name = "LegendaryInnerCore",
                Mesh = new CylinderMesh { TopRadius = beamRadius * 0.08f, BottomRadius = beamRadius * 0.36f, Height = beamHeight * 0.92f, RadialSegments = 10 },
                MaterialOverride = coreBeamMat,
                Position = new Vector3(0f, beamHeight * 0.46f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _visualRoot.AddChild(innerCore);

            if (RenderingServer.GetRenderingDevice() is not null)
            {
                var moteProc = new ParticleProcessMaterial
                {
                    EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                    EmissionRingAxis = Vector3.Up,
                    EmissionRingRadius = beamRadius * 1.4f,
                    EmissionRingInnerRadius = beamRadius * 0.2f,
                    EmissionRingHeight = 0.2f,
                    Direction = Vector3.Up,
                    Spread = 8f,
                    InitialVelocityMin = 1.4f,
                    InitialVelocityMax = 2.6f,
                    Gravity = new Vector3(0f, 0.4f, 0f),
                    ScaleMin = 0.5f,
                    ScaleMax = 1.1f,
                    Color = new Color(accentColor.R, accentColor.G, accentColor.B, 0.90f)
                };
                var moteDraw = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                    BillboardKeepScale = true
                };
                _visualRoot.AddChild(new GpuParticles3D
                {
                    Name = "LegendaryBeamSparks",
                    Position = new Vector3(0f, 0.15f, 0f),
                    Amount = 16,
                    Lifetime = 1.6,
                    ProcessMaterial = moteProc,
                    DrawPass1 = new SphereMesh { Radius = 0.042f, Height = 0.084f, RadialSegments = 6, Rings = 3, Material = moteDraw },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    VisibilityRangeEnd = 90.0f
                });
            }

            OmniLight3D glowLight = new OmniLight3D
            {
                Name = "RarityLight",
                LightColor = accentColor,
                LightEnergy = Item.Rarity == ItemRarity.Mythic ? 2.8f : 1.85f,
                OmniRange = 5.5f,
                DistanceFadeEnabled = true,
                DistanceFadeBegin = 26.0f,
                DistanceFadeLength = 10.0f,
                Position = new Vector3(0f, 0.9f, 0f)
            };
            _visualRoot.AddChild(glowLight);
        }

        // Floating billboard item nameplate.
        _nameplate = new Label3D
        {
            Name = "Nameplate",
            Text = labelText,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            RenderPriority = 8,
            OutlineRenderPriority = 7,
            FontSize = Kind == LootDropKind.Equipment && Item?.Rarity >= ItemRarity.Unique ? 30 : emphasizeLabel ? 28 : 24,
            OutlineSize = 6,
            PixelSize = 0.007f,
            Modulate = accentColor,
            OutlineModulate = new Color(0.03f, 0.03f, 0.05f, 0.95f),
            Position = new Vector3(0f, MathF.Min(beamHeight * 0.55f + 0.55f, 2.35f), 0f),
            VisibilityRangeEnd = 20.0f,
            VisibilityRangeEndMargin = 4.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        _visualRoot.AddChild(_nameplate);
    }
}
