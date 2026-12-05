using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Interactive 3D Cursed Kalma Cairn ambush event (<c>[E]</c> to unseal).
/// Triggers a furious 2-wave Nordic ambush (Wave 1 vanguard + Wave 2 Elite Warlord),
/// cleansing the blood-runes upon victory and showering Gold, Potions, Rare Crafting Materials,
/// and a guaranteed Legendary/Unique drop once per character.
/// </summary>
public partial class CursedCairnEvent3D : Node3D
{
    public const float InteractRadius = 4.4f;
    private const float AbandonRadiusMeters = 52.0f;

    private enum CairnState
    {
        SealedReady = 0,
        WaveOneActive = 1,
        WaveTwoActive = 2,
        Purified = 3
    }

    private readonly List<EnemyAgent3D> _activeWaveEnemies = new();
    private StandardMaterial3D? _runeCoreMat;
    private MeshInstance3D? _floatingSkullShard;
    private OmniLight3D? _glowLight;
    private Label3D? _label3D;
    private CairnState _state = CairnState.SealedReady;
    private float _animTime;
    private bool _subscribed;

    public string CairnId { get; private set; } = "cairn_default";
    public string DisplayTitle { get; private set; } = "Cursed Kalma Cairn";
    public int AreaLevel { get; private set; } = 5;

    public bool IsPurifiedForActiveHero
    {
        get
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            return c?.CompletedCairnIds is not null && c.CompletedCairnIds.Contains(CairnId);
        }
    }

    public bool CanTrigger => _state == CairnState.SealedReady && !IsPurifiedForActiveHero;

    public static CursedCairnEvent3D Create(string cairnId, string title, int areaLevel, Vector3 worldPos, float yaw = 0f)
    {
        return new CursedCairnEvent3D
        {
            Name = $"CursedCairn_{cairnId}",
            CairnId = cairnId,
            DisplayTitle = title,
            AreaLevel = Math.Max(2, areaLevel),
            Position = worldPos,
            Rotation = new Vector3(0f, yaw, 0f)
        };
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("cursed_cairns");
        BuildVisuals();
        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += OnSessionStarted;
            _subscribed = true;
        }
        SyncStateFromSave();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_subscribed && GameSession.Instance is { } session)
        {
            session.SessionStarted -= OnSessionStarted;
            _subscribed = false;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _animTime += dt;

        if (_floatingSkullShard is not null && _floatingSkullShard.Visible)
        {
            float speed = (_state is CairnState.WaveOneActive or CairnState.WaveTwoActive) ? 4.2f : 1.8f;
            _floatingSkullShard.Position = new Vector3(0f, 2.95f + MathF.Sin(_animTime * speed) * 0.14f, 0f);
            _floatingSkullShard.Rotation = new Vector3(0.42f, _animTime * speed * 0.85f, 0.30f);
        }

        if (_state is CairnState.WaveOneActive or CairnState.WaveTwoActive)
        {
            PlayerController3D? player = PlayerController3D.Instance;
            if (player is null || !IsInstanceValid(player) || !player.IsAlive ||
                new Vector2(player.GlobalPosition.X - GlobalPosition.X, player.GlobalPosition.Z - GlobalPosition.Z).Length() > AbandonRadiusMeters)
            {
                ResetEncounterOnAbandon();
                return;
            }

            int aliveCount = CountRemainingWaveEnemies();
            if (aliveCount > 0)
            {
                int waveNum = _state == CairnState.WaveOneActive ? 1 : 2;
                if (_label3D is not null)
                {
                    _label3D.Text = $"☠ {DisplayTitle}\n<Wave {waveNum}/2 — {aliveCount} Hostiles Remaining!>";
                }
            }
            else if (_state == CairnState.WaveOneActive)
            {
                StartWaveTwo(player);
            }
            else
            {
                CompletePurification(player);
            }
        }
    }

    /// <summary>
    /// Breaks the blood-seal on this Cursed Cairn, starting Wave 1 of the ambush encounter.
    /// </summary>
    public bool TryTriggerAmbush(PlayerController3D player)
    {
        if (!CanTrigger || !IsInstanceValid(player) || !player.IsAlive)
        {
            return false;
        }

        _state = CairnState.WaveOneActive;
        SpawnWave(waveNumber: 1);

        CombatVfxFactory.SpawnAuraPulse(
            GetParent() ?? this,
            player,
            GlobalPosition + new Vector3(0f, 0.35f, 0f),
            4.8f,
            new Color(1.0f, 0.22f, 0.20f),
            0.75f,
            1);
        NordicAudioService.Play(NordicSfxKind.WarHornAmbush, 1.0f);
        GameSession.Instance?.PostNotification($"☠ Blood-Seal Broken at {DisplayTitle}! Survive Wave 1/2!");
        SyncVisuals();
        return true;
    }

    /// <summary>
    /// Deterministically completes an active Cursed Cairn for automated <c>--self-test</c> verification.
    /// </summary>
    public void ForceCompleteForSelfTest(PlayerController3D player)
    {
        DespawnRemainingWaveEnemies();
        CompletePurification(player);
    }

    private void OnSessionStarted()
    {
        DespawnRemainingWaveEnemies();
        SyncStateFromSave();
    }

    private void SyncStateFromSave()
    {
        _state = IsPurifiedForActiveHero ? CairnState.Purified : CairnState.SealedReady;
        SyncVisuals();
    }

    private void StartWaveTwo(PlayerController3D player)
    {
        _state = CairnState.WaveTwoActive;
        SpawnWave(waveNumber: 2);
        CombatVfxFactory.SpawnAuraPulse(
            GetParent() ?? this,
            player,
            GlobalPosition + new Vector3(0f, 0.35f, 0f),
            5.6f,
            new Color(1.0f, 0.38f, 0.14f),
            0.80f,
            1);
        NordicAudioService.Play(NordicSfxKind.WarHornAmbush, 1.08f);
        GameSession.Instance?.PostNotification($"⚔ {DisplayTitle}: Wave 2/2 — Defeat the Ambush Warlord!");
        SyncVisuals();
    }

    private void CompletePurification(PlayerController3D player)
    {
        _state = CairnState.Purified;
        _activeWaveEnemies.Clear();

        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;
        if (session is not null && character is not null)
        {
            character.CompletedCairnIds ??= new List<string>();
            if (!character.CompletedCairnIds.Contains(CairnId))
            {
                character.CompletedCairnIds.Add(CairnId);
            }

            long goldReward = 110L + (AreaLevel * 38L);
            long xpReward = 220L + (AreaLevel * 65L);
            int scraps = 4 + (AreaLevel / 2);
            int dust = 3 + (AreaLevel / 3);
            int flint = AreaLevel >= 7 ? (1 + (AreaLevel >= 13 ? 1 : 0)) : 0;
            int heart = AreaLevel >= 17 ? 1 : 0;

            session.AddGold(goldReward);
            session.GrantExperience(xpReward);
            character.CraftingMaterials[CraftingService.MaterialIronScraps] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + scraps;
            character.CraftingMaterials[CraftingService.MaterialRuneDust] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialRuneDust, 0) + dust;
            character.CraftingMaterials[CraftingService.MaterialSilverGold] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSilverGold, 0) + 2;
            character.CraftingMaterials[CraftingService.MaterialSampoShard] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSampoShard, 0) + 1;
            if (flint > 0)
            {
                character.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                    character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + flint;
            }
            if (heart > 0)
            {
                character.CraftingMaterials[CraftingService.MaterialHeartOfPohjola] =
                    character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialHeartOfPohjola, 0) + heart;
            }

            Node dropParent = GetParent() ?? this;
            LootPickup3D.SpawnPotionDrop(dropParent, GlobalPosition + new Vector3(-0.9f, 0.3f, 1.2f), 2);
            ItemData relicDrop = LootGenerator.GenerateItem(AreaLevel + 1, character.ClassType, EnemyDropTier.MiniBoss);
            LootPickup3D.SpawnItemDrop(dropParent, GlobalPosition + new Vector3(0.8f, 0.3f, 1.2f), relicDrop);

            CombatVfxFactory.SpawnAuraPulse(
                dropParent,
                player,
                GlobalPosition + new Vector3(0f, 0.35f, 0f),
                5.2f,
                new Color(0.38f, 0.96f, 0.88f),
                0.85f,
                1);
            NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 1.0f);

            string rareSuffix = heart > 0
                ? $", +{flint} Ukonkivi, +1 Heart of Pohjola"
                : flint > 0
                    ? $", +{flint} Ukonkivi"
                    : "";
            session.PostNotification(
                $"★ Cairn Purified! +{xpReward} XP, +{goldReward}g, +{scraps} Scraps, +{dust} Dust{rareSuffix} & {relicDrop.DisplayName}!");
            session.SaveActiveCharacter();
        }

        SyncVisuals();
    }

    private void SpawnWave(int waveNumber)
    {
        _activeWaveEnemies.Clear();
        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;

        (EnemyArchetype type, int lvl, ChampionAffixKind champ)[] roster = waveNumber == 1
            ? BuildWaveOneRoster()
            : BuildWaveTwoRoster();

        for (int i = 0; i < roster.Length; i++)
        {
            float angle = (i * (Mathf.Tau / roster.Length)) + (waveNumber * 0.55f);
            float radius = 5.4f;
            float sx = GlobalPosition.X + MathF.Cos(angle) * radius;
            float sz = GlobalPosition.Z + MathF.Sin(angle) * radius;
            float sy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(sx, sz) ?? GlobalPosition.Y;

            EnemyAgent3D mob = EnemyAgent3D.Create(roster[i].type, roster[i].lvl, new Vector3(sx, sy, sz), canRespawn: false, roster[i].champ);
            host.AddChild(mob);
            _activeWaveEnemies.Add(mob);
        }
    }

    private (EnemyArchetype type, int lvl, ChampionAffixKind champ)[] BuildWaveOneRoster()
    {
        if (AreaLevel <= 6)
        {
            return new[]
            {
                (EnemyArchetype.VikingRaider, AreaLevel, ChampionAffixKind.None),
                (EnemyArchetype.VikingRaider, AreaLevel, ChampionAffixKind.None),
                (EnemyArchetype.OutlawHighwayman, AreaLevel, ChampionAffixKind.None)
            };
        }

        if (AreaLevel <= 10)
        {
            return new[]
            {
                (EnemyArchetype.VikingRaider, AreaLevel, ChampionAffixKind.None),
                (EnemyArchetype.OutlawHighwayman, AreaLevel, ChampionAffixKind.None),
                (EnemyArchetype.AhmaWolverine, AreaLevel, ChampionAffixKind.Swiftstalker)
            };
        }

        return new[]
        {
            (EnemyArchetype.LouhiCultist, AreaLevel, ChampionAffixKind.None),
            (EnemyArchetype.LouhiCultist, AreaLevel, ChampionAffixKind.None),
            (EnemyArchetype.AhmaWolverine, AreaLevel, ChampionAffixKind.Frostbound)
        };
    }

    private (EnemyArchetype type, int lvl, ChampionAffixKind champ)[] BuildWaveTwoRoster()
    {
        if (AreaLevel <= 10)
        {
            return new[]
            {
                (EnemyArchetype.VikingRaider, AreaLevel, ChampionAffixKind.BogIronPlated),
                (EnemyArchetype.DraugrBerserker, AreaLevel + 1, ChampionAffixKind.Frostbound)
            };
        }

        return new[]
        {
            (EnemyArchetype.DraugrBerserker, AreaLevel, ChampionAffixKind.Swiftstalker),
            (EnemyArchetype.RimeSwornGeneral, AreaLevel + 1, ChampionAffixKind.None)
        };
    }

    private int CountRemainingWaveEnemies()
    {
        int alive = 0;
        for (int i = _activeWaveEnemies.Count - 1; i >= 0; i--)
        {
            EnemyAgent3D e = _activeWaveEnemies[i];
            if (IsInstanceValid(e) && e.IsAlive)
            {
                alive++;
            }
            else
            {
                _activeWaveEnemies.RemoveAt(i);
            }
        }
        return alive;
    }

    private void ResetEncounterOnAbandon()
    {
        DespawnRemainingWaveEnemies();
        _state = IsPurifiedForActiveHero ? CairnState.Purified : CairnState.SealedReady;
        SyncVisuals();
    }

    private void DespawnRemainingWaveEnemies()
    {
        foreach (EnemyAgent3D e in _activeWaveEnemies)
        {
            if (IsInstanceValid(e))
            {
                e.QueueFree();
            }
        }
        _activeWaveEnemies.Clear();
    }

    private void SyncVisuals()
    {
        bool purified = _state == CairnState.Purified;
        bool active = _state is CairnState.WaveOneActive or CairnState.WaveTwoActive;

        Color col = purified
            ? new Color(0.36f, 0.94f, 0.86f)
            : active
                ? new Color(1.0f, 0.36f, 0.14f)
                : new Color(0.96f, 0.20f, 0.26f);

        if (_runeCoreMat is not null)
        {
            _runeCoreMat.AlbedoColor = col;
            _runeCoreMat.Emission = col;
            _runeCoreMat.EmissionEnergyMultiplier = active ? 4.4f : (purified ? 1.8f : 3.2f);
        }

        if (_floatingSkullShard is not null)
        {
            _floatingSkullShard.Visible = !purified;
        }

        if (_glowLight is not null)
        {
            _glowLight.LightColor = col;
            _glowLight.LightEnergy = active ? 3.4f : (purified ? 1.2f : 2.3f);
        }

        if (_label3D is not null)
        {
            _label3D.Modulate = purified ? new Color(0.56f, 0.86f, 0.82f, 0.82f) : col;
            if (purified)
            {
                _label3D.Text = $"✦ {DisplayTitle}\n<Purified>";
            }
            else if (!active)
            {
                _label3D.Text = $"☠ {DisplayTitle} (Lv {AreaLevel})\n<Press [E] — 2-Wave Ambush>";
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
        StandardMaterial3D darkStoneMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D ironMat = NordicPbrLibrary.DarkSteelPlate;
        _runeCoreMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.96f, 0.20f, 0.26f),
            EmissionEnabled = true,
            Emission = new Color(0.96f, 0.20f, 0.26f),
            EmissionEnergyMultiplier = 3.2f
        };

        // Grounded obsidian/granite cairn base + jagged stacked monolith + iron binding chains
        AddPart(new CylinderMesh { TopRadius = 1.25f, BottomRadius = 1.55f, Height = 1.6f, RadialSegments = 8 }, darkStoneMat, new Vector3(0f, -0.45f, 0f));
        AddPart(new BoxMesh { Size = new Vector3(1.18f, 1.35f, 1.12f) }, darkStoneMat, new Vector3(0f, 0.88f, 0f), new Vector3(0.04f, 0.35f, -0.03f));
        AddPart(new BoxMesh { Size = new Vector3(0.78f, 1.15f, 0.74f) }, darkStoneMat, new Vector3(0f, 1.98f, 0f), new Vector3(-0.05f, -0.25f, 0.04f));
        AddPart(new BoxMesh { Size = new Vector3(1.26f, 0.14f, 1.20f) }, ironMat, new Vector3(0f, 1.12f, 0f), new Vector3(0.04f, 0.35f, -0.03f));

        // Glowing blood-rune fissure
        AddPart(new BoxMesh { Size = new Vector3(0.24f, 1.48f, 0.84f) }, _runeCoreMat, new Vector3(0f, 1.62f, 0f), new Vector3(-0.05f, -0.25f, 0.04f));

        _floatingSkullShard = new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(0.38f, 0.48f, 0.38f) },
            MaterialOverride = _runeCoreMat,
            Position = new Vector3(0f, 2.95f, 0f)
        };
        AddChild(_floatingSkullShard);

        _glowLight = new OmniLight3D
        {
            LightColor = new Color(0.96f, 0.20f, 0.26f),
            LightEnergy = 2.3f,
            OmniRange = 11.5f,
            Position = new Vector3(0f, 2.35f, 0f)
        };
        AddChild(_glowLight);

        _label3D = new Label3D
        {
            Text = $"☠ {DisplayTitle}",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Modulate = new Color(0.98f, 0.32f, 0.32f),
            OutlineModulate = new Color(0.04f, 0.02f, 0.03f),
            Position = new Vector3(0f, 3.55f, 0f)
        };
        AddChild(_label3D);

        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.25f, 0f) };
        AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.88f, Height = 2.5f } });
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
