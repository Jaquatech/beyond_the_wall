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
    private MeshInstance3D? _runeLockMesh;
    private OmniLight3D? _glowLight;
    private Label3D? _label3D;
    private bool _subscribed;

    public string CacheId { get; private set; } = "cache_default";
    public string DisplayTitle { get; private set; } = "Runic Supply Cache";
    public int AreaLevel { get; private set; } = 3;

    public bool IsOpenedForActiveHero
    {
        get
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            return c?.OpenedCacheIds is not null && c.OpenedCacheIds.Contains(CacheId);
        }
    }

    public static RunicCache3D Create(string cacheId, string title, int areaLevel, Vector3 worldPos, float yaw = 0f)
    {
        return new RunicCache3D
        {
            Name = $"RunicCache_{cacheId}",
            CacheId = cacheId,
            DisplayTitle = title,
            AreaLevel = Math.Max(1, areaLevel),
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
        ItemData chestItem = LootGenerator.GenerateItem(AreaLevel, character.ClassType, tier);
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
        if (_lidPivot is not null)
        {
            _lidPivot.Rotation = new Vector3(opened ? -1.18f : 0f, 0f, 0f);
        }
        if (_runeLockMesh is not null)
        {
            _runeLockMesh.Visible = !opened;
        }
        if (_glowLight is not null)
        {
            _glowLight.Visible = !opened;
        }
        if (_label3D is not null)
        {
            _label3D.Text = opened
                ? $"{DisplayTitle}\n<Looted>"
                : $"◆ {DisplayTitle} (Lv {AreaLevel})\n<Press [E] to Open>";
            _label3D.Modulate = opened
                ? new Color(0.55f, 0.56f, 0.58f, 0.78f)
                : new Color(0.48f, 0.94f, 1.0f);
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
        StandardMaterial3D ironMat = NordicPbrLibrary.DarkSteelPlate;
        StandardMaterial3D runeGlow = new()
        {
            AlbedoColor = new Color(0.36f, 0.92f, 1.0f),
            EmissionEnabled = true,
            Emission = new Color(0.32f, 0.88f, 1.0f),
            EmissionEnergyMultiplier = 2.8f
        };

        // Grounded stone base + chest box
        AddPart(this, new BoxMesh { Size = new Vector3(1.55f, 1.2f, 1.05f) }, NordicPbrLibrary.GraniteRock, new Vector3(0f, -0.52f, 0f));
        AddPart(this, new BoxMesh { Size = new Vector3(1.38f, 0.62f, 0.88f) }, woodMat, new Vector3(0f, 0.34f, 0f));
        AddPart(this, new BoxMesh { Size = new Vector3(0.12f, 0.64f, 0.92f) }, ironMat, new Vector3(-0.46f, 0.34f, 0f));
        AddPart(this, new BoxMesh { Size = new Vector3(0.12f, 0.64f, 0.92f) }, ironMat, new Vector3(0.46f, 0.34f, 0f));

        // Hinged chest lid at back edge (-Z)
        _lidPivot = new Node3D { Name = "ChestLidPivot", Position = new Vector3(0f, 0.65f, -0.42f) };
        AddChild(_lidPivot);
        AddPart(_lidPivot, new BoxMesh { Size = new Vector3(1.42f, 0.28f, 0.90f) }, woodMat, new Vector3(0f, 0.14f, 0.42f));
        AddPart(_lidPivot, new BoxMesh { Size = new Vector3(0.13f, 0.30f, 0.93f) }, ironMat, new Vector3(-0.46f, 0.14f, 0.42f));
        AddPart(_lidPivot, new BoxMesh { Size = new Vector3(0.13f, 0.30f, 0.93f) }, ironMat, new Vector3(0.46f, 0.14f, 0.42f));

        _runeLockMesh = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.22f, 0.24f, 0.08f) },
            Position = new Vector3(0f, 0.62f, 0.46f),
            MaterialOverride = runeGlow
        };
        AddChild(_runeLockMesh);

        _glowLight = new OmniLight3D
        {
            LightColor = new Color(0.36f, 0.90f, 1.0f),
            LightEnergy = 2.0f,
            OmniRange = 8.5f,
            Position = new Vector3(0f, 1.15f, 0.25f)
        };
        AddChild(_glowLight);

        _label3D = new Label3D
        {
            Text = $"◆ {DisplayTitle}",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = false,
            FontSize = 24,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Modulate = new Color(0.48f, 0.94f, 1.0f),
            OutlineModulate = new Color(0.03f, 0.05f, 0.08f),
            Position = new Vector3(0f, 1.58f, 0f)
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
