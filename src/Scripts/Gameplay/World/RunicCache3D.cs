using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Interactive 3D Nordic Runic Treasure Cache tucked into Act I Points of Interest.
/// Pressing <c>[E]</c> pries open the iron-bound lid, awarding Gold, tiered Crafting Materials,
/// and a guaranteed Magic or Legendary equipment drop once per character.
/// </summary>
public partial class RunicCache3D : Node3D
{
    public const float InteractRadius = 4.2f;

    private Node3D? _lidPivot;
    private Node3D? _glbChestNode;
    private MeshInstance3D? _runeLockMesh;
    private Node3D? _masteryBeaconRoot;
    private Node3D? _masteryGroundHalo;
    private OmniLight3D? _glowLight;
    private Label3D? _label3D;
    private float _animTime;
    private bool _subscribed;

    public string CacheId { get; private set; } = "cache_default";
    public string DisplayTitle { get; private set; } = "Runic Supply Cache";
    public int AreaLevel { get; private set; } = 3;
    public bool IsMasteryChest { get; private set; }

    public bool IsOpenedForActiveHero
    {
        get
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            return c?.OpenedCacheIds is not null && c.OpenedCacheIds.Contains(CacheId);
        }
    }

    public static RunicCache3D Create(
        string cacheId,
        string title,
        int areaLevel,
        Vector3 worldPos,
        float yaw = 0f,
        bool isMasteryChest = false)
    {
        return new RunicCache3D
        {
            Name = $"RunicCache_{cacheId}",
            CacheId = cacheId,
            DisplayTitle = title,
            AreaLevel = Math.Max(1, areaLevel),
            IsMasteryChest = isMasteryChest,
            Position = worldPos,
            Rotation = new Vector3(0f, yaw, 0f)
        };
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("runic_caches");
        BuildVisuals();
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += SyncOpenStateVisual;
            _subscribed = true;
        }
        SyncOpenStateVisual();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_subscribed && GameSession.Instance is { } session)
        {
            session.SessionStarted -= SyncOpenStateVisual;
            _subscribed = false;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!IsMasteryChest || IsOpenedForActiveHero)
        {
            return;
        }

        float dt = (float)delta;
        _animTime += dt;

        if (_masteryGroundHalo is not null && _masteryGroundHalo.Visible)
        {
            _masteryGroundHalo.RotateY(dt * 1.45f);
            float pulse = 1.0f + MathF.Sin(_animTime * 3.8f) * 0.08f;
            _masteryGroundHalo.Scale = new Vector3(pulse, 1f, pulse);
        }

        if (_label3D is not null)
        {
            var hero = BeyondTheWall.Gameplay.Player.PlayerController3D.Instance;
            if (hero is not null && IsInstanceValid(hero))
            {
                float distSq = hero.GlobalPosition.DistanceSquaredTo(GlobalPosition);
                _label3D.NoDepthTest = distSq <= (36f * 36f);
                _label3D.Visible = distSq <= (95f * 95f);
            }
        }
    }

    /// <summary>
    /// Attempts to open this Runic Cache for the active character, awarding materials, gold, and gear.
    /// </summary>
    public bool TryOpen()
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is null || character is null)
        {
            return false;
        }

        character.OpenedCacheIds ??= new List<string>();
        if (character.OpenedCacheIds.Contains(CacheId))
        {
            return false;
        }

        character.OpenedCacheIds.Add(CacheId);

        long goldGain = 55L + (AreaLevel * 24L);
        int scraps = 3 + (AreaLevel / 3);
        int dust = 2 + (AreaLevel / 4);
        int flint = AreaLevel >= 7 ? (1 + (AreaLevel >= 13 ? 1 : 0)) : 0;

        session.AddGold(goldGain);
        character.CraftingMaterials[CraftingService.MaterialIronScraps] =
            character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + scraps;
        character.CraftingMaterials[CraftingService.MaterialRuneDust] =
            character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialRuneDust, 0) + dust;
        character.CraftingMaterials[CraftingService.MaterialSilverGold] =
            character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSilverGold, 0) + 1 + (AreaLevel / 7);
        string gemMat = (AreaLevel % 2 == 0) ? CraftingService.MaterialFrostQuartz : CraftingService.MaterialStormAmber;
        character.CraftingMaterials[gemMat] =
            character.CraftingMaterials.GetValueOrDefault(gemMat, 0) + 1;
        if (flint > 0)
        {
            character.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + flint;
        }

        Node dropParent = GetParent() ?? this;
        EnemyDropTier tier = AreaLevel >= 12 ? EnemyDropTier.MiniBoss : EnemyDropTier.EliteGeneral;
        int dropLvl = LootGenerator.RollDropItemLevel(AreaLevel, tier, Random.Shared);
        ItemData chestItem = LootGenerator.GenerateItem(dropLvl, character.ClassType, tier);
        LootPickup3D.SpawnItemDrop(dropParent, GlobalPosition + new Vector3(0.4f, 0.25f, 1.1f), chestItem);

        NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 0.85f);
        string flintSuffix = flint > 0 ? $", +{flint} Ukonkivi" : "";
        session.PostNotification(
            $"◆ Opened {DisplayTitle}! +{goldGain}g, +{scraps} Iron Scraps, +{dust} Rune Dust{flintSuffix} & {chestItem.DisplayName}!");
        session.SaveActiveCharacter();
        SyncOpenStateVisual();
        return true;
    }

    public void SyncOpenStateVisual()
    {
        bool opened = IsOpenedForActiveHero;
        if (_glbChestNode is not null)
        {
            _glbChestNode.Position = new Vector3(0f, opened ? 0.03f : 0.08f, 0f);
            _glbChestNode.Rotation = new Vector3(opened ? -0.06f : 0f, 0f, 0f);
        }
        if (_lidPivot is not null)
        {
            _lidPivot.Rotation = new Vector3(opened ? -1.18f : 0f, 0f, 0f);
        }
        if (_runeLockMesh is not null)
        {
            _runeLockMesh.Visible = !opened;
        }
        if (_masteryBeaconRoot is not null)
        {
            _masteryBeaconRoot.Visible = !opened;
        }
        if (_glowLight is not null)
        {
            _glowLight.Visible = !opened;
        }
        if (_label3D is not null)
        {
            if (opened)
            {
                _label3D.NoDepthTest = false;
                _label3D.Text = $"{DisplayTitle}\n<Looted>";
                _label3D.Modulate = new Color(0.55f, 0.56f, 0.58f, 0.78f);
            }
            else if (IsMasteryChest)
            {
                _label3D.NoDepthTest = true;
                _label3D.Text = $"★ {DisplayTitle.ToUpperInvariant()}\n<UNSEALED! Press [E] to Open Chest>";
                _label3D.Modulate = new Color(1.0f, 0.88f, 0.28f);
            }
            else
            {
                _label3D.NoDepthTest = false;
                _label3D.Text = $"◆ {DisplayTitle} (Lv {AreaLevel})\n<Press [E] to Open>";
                _label3D.Modulate = new Color(0.48f, 0.94f, 1.0f);
            }
        }
    }

    private void BuildVisuals()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        StandardMaterial3D woodMat = NordicPbrLibrary.TimberPlanks;
        StandardMaterial3D ironMat = IsMasteryChest
            ? new StandardMaterial3D
            {
                AlbedoColor = new Color(0.82f, 0.62f, 0.20f),
                Metallic = 0.88f,
                Roughness = 0.26f,
                EmissionEnabled = true,
                Emission = new Color(0.95f, 0.70f, 0.18f),
                EmissionEnergyMultiplier = 0.65f
            }
            : NordicPbrLibrary.DarkSteelPlate;

        Color glowHue = IsMasteryChest
            ? new Color(1.0f, 0.84f, 0.24f)
            : new Color(0.36f, 0.92f, 1.0f);

        StandardMaterial3D runeGlow = new()
        {
            AlbedoColor = glowHue,
            EmissionEnabled = true,
            Emission = glowHue,
            EmissionEnergyMultiplier = IsMasteryChest ? 3.9f : 2.8f
        };

        var chestScaleRoot = new Node3D
        {
            Name = "ChestScaleRoot",
            Scale = IsMasteryChest ? new Vector3(1.32f, 1.32f, 1.32f) : Vector3.One
        };
        AddChild(chestScaleRoot);

        // Grounded stone base + Run 2 carved runic treasure chest GLB (with procedural fallback)
        AddPart(chestScaleRoot, new BoxMesh { Size = new Vector3(1.55f, 1.2f, 1.05f) }, NordicPbrLibrary.GraniteRock, new Vector3(0f, -0.52f, 0f));
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.RunicTreasureCache, Vector3.One * 1.12f, "RunicCacheGlb") is { } cacheGlb)
        {
            cacheGlb.Position = new Vector3(0f, 0.08f, 0f);
            chestScaleRoot.AddChild(cacheGlb);
            _glbChestNode = cacheGlb;
        }
        else
        {
            AddPart(chestScaleRoot, new BoxMesh { Size = new Vector3(1.38f, 0.62f, 0.88f) }, woodMat, new Vector3(0f, 0.34f, 0f));
            AddPart(chestScaleRoot, new BoxMesh { Size = new Vector3(0.12f, 0.64f, 0.92f) }, ironMat, new Vector3(-0.46f, 0.34f, 0f));
            AddPart(chestScaleRoot, new BoxMesh { Size = new Vector3(0.12f, 0.64f, 0.92f) }, ironMat, new Vector3(0.46f, 0.34f, 0f));

            // Hinged chest lid at back edge (-Z)
            _lidPivot = new Node3D { Name = "ChestLidPivot", Position = new Vector3(0f, 0.65f, -0.42f) };
            chestScaleRoot.AddChild(_lidPivot);
            AddPart(_lidPivot, new BoxMesh { Size = new Vector3(1.42f, 0.28f, 0.90f) }, woodMat, new Vector3(0f, 0.14f, 0.42f));
            AddPart(_lidPivot, new BoxMesh { Size = new Vector3(0.13f, 0.30f, 0.93f) }, ironMat, new Vector3(-0.46f, 0.14f, 0.42f));
            AddPart(_lidPivot, new BoxMesh { Size = new Vector3(0.13f, 0.30f, 0.93f) }, ironMat, new Vector3(0.46f, 0.14f, 0.42f));

            _runeLockMesh = new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.24f, 0.26f, 0.10f) },
                Position = new Vector3(0f, 0.62f, 0.46f),
                MaterialOverride = runeGlow
            };
            chestScaleRoot.AddChild(_runeLockMesh);
        }

        if (IsMasteryChest)
        {
            _masteryBeaconRoot = new Node3D { Name = "MasterySkyBeacon" };
            AddChild(_masteryBeaconRoot);

            StandardMaterial3D beamCoreMat = new()
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                AlbedoColor = new Color(1.0f, 0.88f, 0.34f, 0.52f)
            };
            StandardMaterial3D beamOuterMat = new()
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                AlbedoColor = new Color(1.0f, 0.72f, 0.18f, 0.20f)
            };

            // 10.5m Golden Mastery Sky-Beam so the player spots the unsealed chest immediately!
            _masteryBeaconRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.28f, Height = 10.5f, RadialSegments = 14 },
                MaterialOverride = beamCoreMat,
                Position = new Vector3(0f, 5.45f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _masteryBeaconRoot.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.78f, Height = 9.0f, RadialSegments = 14 },
                MaterialOverride = beamOuterMat,
                Position = new Vector3(0f, 4.70f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            _masteryGroundHalo = new Node3D { Name = "MasteryGroundHalo", Position = new Vector3(0f, 0.12f, 0f) };
            _masteryBeaconRoot.AddChild(_masteryGroundHalo);
            _masteryGroundHalo.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 1.55f, OuterRadius = 1.92f, Rings = 28, RingSegments = 8 },
                MaterialOverride = beamCoreMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        _glowLight = new OmniLight3D
        {
            LightColor = glowHue,
            LightEnergy = IsMasteryChest ? 3.5f : 2.0f,
            OmniRange = IsMasteryChest ? 13.5f : 8.5f,
            Position = new Vector3(0f, IsMasteryChest ? 1.65f : 1.15f, 0.25f)
        };
        AddChild(_glowLight);

        _label3D = new Label3D
        {
            Text = IsMasteryChest ? $"★ {DisplayTitle.ToUpperInvariant()}" : $"◆ {DisplayTitle}",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = IsMasteryChest,
            FontSize = IsMasteryChest ? 26 : 24,
            OutlineSize = 8,
            PixelSize = 0.007f,
            Modulate = glowHue,
            OutlineModulate = new Color(0.03f, 0.04f, 0.06f),
            Position = new Vector3(0f, IsMasteryChest ? 2.90f : 2.15f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        AddChild(_label3D);

        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.45f, 0f) };
        AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.42f, 0.90f, 0.92f) } });
    }

    private static void AddPart(Node3D parent, Mesh mesh, Material mat, Vector3 pos)
    {
        parent.AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos
        });
    }
}
