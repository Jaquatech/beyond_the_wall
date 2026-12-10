using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// <i>The Witcher 3</i>-inspired Occupied Outpost Camp ("Abandoned Site") far out on the widened Lapland Frontier.
/// Criminal deserters or Norse fjord-raiders have driven out the villagers: <b>34–38 garrison mobs + 1 Camp Boss</b>
/// hold the palisaded compound. If the hero is defeated before clearing the entire camp, the whole garrison &amp; Boss
/// reset to full strength! Slaying every raider and the Camp Boss permanently liberates the settlement — villagers
/// return, hearth fires ignite, and the camp's <b>Blacksmith Forge [F]</b>, <b>Provisioner Shop [E]</b>,
/// <b>Personal Class Storage Strongbox [B]</b>, and <b>Waystone Signpost [V]</b> unlock!
/// </summary>
public partial class OccupiedStronghold3D : Node3D
{
    public const float SafeSettlementRadius = 30.0f;
    public const float SiegeHudRadiusMeters = 52.0f;

    public readonly record struct StrongholdSiegeHudState(
        bool IsVisible,
        bool IsCelebrationBanner,
        string CampTitle,
        int AreaLevel,
        int ClearedCount,
        int TotalCount,
        int RemainingRaiders,
        string BossName,
        bool BossAlive,
        string StatusSubtitle);

    /// <summary>
    /// Live top-center HUD progress state when fighting inside an Occupied Outpost Camp (or right after liberating it).
    /// </summary>
    public static StrongholdSiegeHudState ActiveSiegeHudState { get; private set; }

    private static OccupiedStronghold3D? _hudOwner;

    private readonly List<EnemyAgent3D> _garrisonMobs = new();
    private EnemyAgent3D? _campBoss;
    private readonly List<QuestNpc3D> _returnedNpcNodes = new();

    private Node3D? _occupiedBannersRoot;
    private Node3D? _liberatedFiresRoot;
    private Node3D? _forgeLockChains;
    private Node3D? _stashLockChains;
    private CollisionShape3D? _occupiedBrazierCollider;
    private Label3D? _campHeaderLabel;
    private Label3D? _forgeLabel3D;
    private Label3D? _stashLabel3D;

    private int _initialTotalEnemies;
    private float _celebrationTimer;
    private bool _subscribed;

    public string StrongholdId { get; private set; } = "stronghold_default";
    public string DisplayTitle { get; private set; } = "Occupied Frontier Camp";
    public string SignpostId { get; private set; } = "sign_camp_default";
    public int AreaLevel { get; private set; } = 8;
    public int BaseRaiderCount { get; private set; } = 34;
    public EnemyArchetype PrimaryMob { get; private set; } = EnemyArchetype.OutlawHighwayman;
    public EnemyArchetype SecondaryMob { get; private set; } = EnemyArchetype.VikingRaider;
    public EnemyArchetype SupportMob { get; private set; } = EnemyArchetype.RabidTimberWolf;
    public EnemyArchetype BossArchetype { get; private set; } = EnemyArchetype.DraugrBerserker;
    public string BossTitle { get; private set; } = "Camp Warlord";
    public ChampionAffixKind BossPrimaryAffix { get; private set; } = ChampionAffixKind.BogIronPlated;
    public ChampionAffixKind BossSecondaryAffix { get; private set; } = ChampionAffixKind.Bloodthirsty;
    public string SmithNpcId { get; private set; } = "npc_kemijoki_smith";
    public string MerchantNpcId { get; private set; } = "npc_kemijoki_merchant";
    public float GateDirX { get; private set; } = -1f; // -1 = West gate, +1 = East gate

    public Vector3 ForgeWorldPosition => GlobalPosition + new Vector3(8.2f, 0f, 3.2f);
    public Vector3 StashWorldPosition => GlobalPosition + new Vector3(-8.2f, 0f, 3.2f);

    public int AliveTotalEnemyCount
    {
        get
        {
            int count = 0;
            foreach (EnemyAgent3D e in _garrisonMobs)
            {
                if (IsInstanceValid(e) && e.IsAlive)
                {
                    count++;
                }
            }
            if (_campBoss is not null && IsInstanceValid(_campBoss) && _campBoss.IsAlive)
            {
                count++;
            }
            return count;
        }
    }

    public int InitialTotalEnemyCount => _initialTotalEnemies;

    public bool IsLiberatedForActiveHero
    {
        get
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            return c?.LiberatedStrongholdIds is not null && c.LiberatedStrongholdIds.Contains(StrongholdId);
        }
    }

    public static OccupiedStronghold3D Create(
        string strongholdId,
        string displayTitle,
        string signpostId,
        int areaLevel,
        Vector3 worldPos,
        float gateDirX,
        int raiderCount,
        EnemyArchetype primaryMob,
        EnemyArchetype secondaryMob,
        EnemyArchetype supportMob,
        EnemyArchetype bossArchetype,
        string bossTitle,
        ChampionAffixKind bossAffix1,
        ChampionAffixKind bossAffix2,
        string smithNpcId,
        string merchantNpcId)
    {
        return new OccupiedStronghold3D
        {
            Name = $"OccupiedStronghold_{strongholdId}",
            StrongholdId = strongholdId,
            DisplayTitle = displayTitle,
            SignpostId = signpostId,
            AreaLevel = Math.Max(4, areaLevel),
            Position = worldPos,
            GateDirX = gateDirX >= 0f ? 1f : -1f,
            BaseRaiderCount = Math.Clamp(raiderCount, 14, 65),
            PrimaryMob = primaryMob,
            SecondaryMob = secondaryMob,
            SupportMob = supportMob,
            BossArchetype = bossArchetype,
            BossTitle = bossTitle,
            BossPrimaryAffix = bossAffix1,
            BossSecondaryAffix = bossAffix2,
            SmithNpcId = smithNpcId,
            MerchantNpcId = merchantNpcId
        };
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("occupied_strongholds");
        BuildFortifiedCampArchitecture();

        if (GameSession.Instance is { } session)
        {
            session.SessionStarted += OnSessionStarted;
            session.PlayerDied += OnPlayerDiedResetCamp;
            _subscribed = true;
        }

        SyncFromSaveState();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_hudOwner == this)
        {
            ClearGlobalSiegeHud();
        }
        if (_subscribed && GameSession.Instance is { } session)
        {
            session.SessionStarted -= OnSessionStarted;
            session.PlayerDied -= OnPlayerDiedResetCamp;
            _subscribed = false;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;

        if (_celebrationTimer > 0f)
        {
            _celebrationTimer = MathF.Max(0f, _celebrationTimer - dt);
            if (_celebrationTimer <= 0f && _hudOwner == this)
            {
                ClearGlobalSiegeHud();
            }
            return;
        }

        if (IsLiberatedForActiveHero)
        {
            if (_hudOwner == this)
            {
                ClearGlobalSiegeHud();
            }
            return;
        }

        int aliveRaiders = 0;
        for (int i = _garrisonMobs.Count - 1; i >= 0; i--)
        {
            EnemyAgent3D mob = _garrisonMobs[i];
            if (IsInstanceValid(mob) && mob.IsAlive)
            {
                aliveRaiders++;
            }
        }

        bool bossAlive = _campBoss is not null && IsInstanceValid(_campBoss) && _campBoss.IsAlive;
        int totalAlive = aliveRaiders + (bossAlive ? 1 : 0);

        if (_initialTotalEnemies > 0 && totalAlive == 0)
        {
            CompleteCampLiberation();
            return;
        }

        // Update top-center Siege Progress HUD when the player is within 52m of this occupied camp!
        PlayerController3D? player = PlayerController3D.Instance;
        bool playerInSiegeRange = player is not null &&
            IsInstanceValid(player) &&
            player.IsAlive &&
            new Vector2(player.GlobalPosition.X - GlobalPosition.X, player.GlobalPosition.Z - GlobalPosition.Z).LengthSquared()
                <= (SiegeHudRadiusMeters * SiegeHudRadiusMeters);

        if (playerInSiegeRange)
        {
            int cleared = Math.Max(0, _initialTotalEnemies - totalAlive);
            _hudOwner = this;
            ActiveSiegeHudState = new StrongholdSiegeHudState(
                IsVisible: true,
                IsCelebrationBanner: false,
                CampTitle: DisplayTitle,
                AreaLevel: AreaLevel,
                ClearedCount: cleared,
                TotalCount: Math.Max(1, _initialTotalEnemies),
                RemainingRaiders: aliveRaiders,
                BossName: BossTitle,
                BossAlive: bossAlive,
                StatusSubtitle: "Free all enemies & Camp Boss to unlock Blacksmith [F], Shop [E] & Chest [B]  •  Resets if defeated!");

            if (_campHeaderLabel is not null)
            {
                string bossTag = bossAlive ? $"★ Boss: {BossTitle}" : "✓ Boss Slain";
                _campHeaderLabel.Text = $"⚔ {DisplayTitle} (Lv {AreaLevel})\n<Occupied: {totalAlive}/{_initialTotalEnemies} Enemies Left • {bossTag}>";
            }
        }
        else if (_hudOwner == this)
        {
            ClearGlobalSiegeHud();
        }
    }

    /// <summary>
    /// Deterministically slays one garrison raider during <c>--self-test</c> to verify defeat-reset behavior.
    /// </summary>
    public bool SlayOneRaiderForSelfTest()
    {
        foreach (EnemyAgent3D mob in _garrisonMobs)
        {
            if (IsInstanceValid(mob) && mob.IsAlive)
            {
                mob.ApplyDamage(new DamageInfo(999999f, DamageElement.Physical, false, GlobalPosition, 0f, 0f, null, "SelfTest", 20));
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Deterministically liberates this Occupied Camp for <c>--self-test</c> verification.
    /// </summary>
    public void ForceLiberateForSelfTest()
    {
        DespawnGarrison();
        CompleteCampLiberation();
    }

    private static void ClearGlobalSiegeHud()
    {
        _hudOwner = null;
        ActiveSiegeHudState = default;
    }

    private void OnSessionStarted()
    {
        _celebrationTimer = 0f;
        if (_hudOwner == this)
        {
            ClearGlobalSiegeHud();
        }
        SyncFromSaveState();
    }

    private void OnPlayerDiedResetCamp(PlayerDeathReport _)
    {
        if (IsLiberatedForActiveHero)
        {
            return;
        }

        // If any raider or the Camp Boss was killed or wounded before the hero fell, the criminal garrison resets completely!
        bool hadProgress = AliveTotalEnemyCount < _initialTotalEnemies;
        if (!hadProgress)
        {
            foreach (EnemyAgent3D e in _garrisonMobs)
            {
                if (IsInstanceValid(e) && e.IsAlive && e.CurrentHealth < e.MaxHealth * 0.99f)
                {
                    hadProgress = true;
                    break;
                }
            }
            if (!hadProgress && _campBoss is not null && IsInstanceValid(_campBoss) && _campBoss.IsAlive &&
                _campBoss.CurrentHealth < _campBoss.MaxHealth * 0.99f)
            {
                hadProgress = true;
            }
        }

        if (!hadProgress)
        {
            return;
        }

        SpawnFullOccupiedGarrison();
        if (_hudOwner == this)
        {
            ClearGlobalSiegeHud();
        }
        GameSession.Instance?.PostNotification(
            $"☠ Defeated during siege! {DisplayTitle}'s { _initialTotalEnemies } raiders & {BossTitle} have regrouped to full strength!");
    }

    private void SyncFromSaveState()
    {
        if (IsLiberatedForActiveHero)
        {
            DespawnGarrison();
            EnsureReturnedVillagersSpawned();
            EnsureCampSignpostAttuned();
            ApplySettlementVisualState(liberated: true);
        }
        else
        {
            DespawnReturnedVillagers();
            SpawnFullOccupiedGarrison();
            ApplySettlementVisualState(liberated: false);
        }
    }

    private void CompleteCampLiberation()
    {
        GameSession? session = GameSession.Instance;
        CharacterSaveData? hero = session?.ActiveCharacter;

        if (hero is not null)
        {
            hero.LiberatedStrongholdIds ??= new List<string>();
            if (!hero.LiberatedStrongholdIds.Contains(StrongholdId))
            {
                hero.LiberatedStrongholdIds.Add(StrongholdId);
            }

            EnsureCampSignpostAttuned();

            long xpBonus = 950L + (AreaLevel * 185L);
            long goldBonus = 380L + (AreaLevel * 65L);
            int bogIron = 8 + (AreaLevel / 2);
            int flint = 2 + (AreaLevel >= 12 ? 1 : 0);
            int sampo = AreaLevel >= 11 ? 2 : 1;

            session!.AddGold(goldBonus);
            session.GrantExperience(xpBonus);
            hero.CraftingMaterials[CraftingService.MaterialIronScraps] =
                hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + bogIron;
            hero.CraftingMaterials[CraftingService.MaterialSilverGold] =
                hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSilverGold, 0) + 4;
            hero.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + flint;
            hero.CraftingMaterials[CraftingService.MaterialSampoShard] =
                hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSampoShard, 0) + sampo;

            session.PostNotification(
                $"★ {DisplayTitle.ToUpperInvariant()} LIBERATED! Villagers returned — Blacksmith [F], Shop [E], Personal Strongbox [B] & Waystone Portal Unlocked! (+{xpBonus} XP, +{goldBonus}g)");
            session.SaveActiveCharacter();
        }

        DespawnGarrison();
        EnsureReturnedVillagersSpawned();
        ApplySettlementVisualState(liberated: true);

        if (PlayerController3D.Instance is { } player && IsInstanceValid(player))
        {
            CombatVfxFactory.SpawnAuraPulse(
                GetParent() ?? this,
                player,
                GlobalPosition + new Vector3(0f, 0.4f, 0f),
                8.0f,
                new Color(1.0f, 0.84f, 0.28f),
                1.25f,
                2);
        }
        NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 1.0f);

        _hudOwner = this;
        _celebrationTimer = 8.5f;
        ActiveSiegeHudState = new StrongholdSiegeHudState(
            IsVisible: true,
            IsCelebrationBanner: true,
            CampTitle: DisplayTitle,
            AreaLevel: AreaLevel,
            ClearedCount: Math.Max(1, _initialTotalEnemies),
            TotalCount: Math.Max(1, _initialTotalEnemies),
            RemainingRaiders: 0,
            BossName: BossTitle,
            BossAlive: false,
            StatusSubtitle: "★ VILLAGERS HAVE RETURNED! Blacksmith Forge [F], Merchant Shop [E], Personal Strongbox [B] & Waystone Portal Now Open!");
    }

    private void EnsureCampSignpostAttuned()
    {
        if (GameSession.Instance?.ActiveCharacter is { } hero && !string.IsNullOrWhiteSpace(SignpostId))
        {
            hero.DiscoveredSignpostIds ??= new List<string>();
            if (!hero.DiscoveredSignpostIds.Contains(SignpostId))
            {
                hero.DiscoveredSignpostIds.Add(SignpostId);
            }
        }
    }

    private void SpawnFullOccupiedGarrison()
    {
        DespawnGarrison();
        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;
        var rng = new Random(StrongholdId.GetHashCode(StringComparison.Ordinal));

        int gateCount = Math.Clamp(BaseRaiderCount / 5, 4, 10);
        int midEnd = gateCount + ((BaseRaiderCount - gateCount) / 2);
        Vector3 gateDoorPos = GlobalPosition + new Vector3(GateDirX * 19.5f, 0f, 0f);

        // Arrange garrison raiders across 3 concentric tactical rings (gate vanguard, mid-courtyard squads, inner courtyard guard)!
        for (int i = 0; i < BaseRaiderCount; i++)
        {
            EnemyArchetype arch = (i % 5) switch
            {
                0 or 2 => PrimaryMob,
                1 or 3 => SecondaryMob,
                _ => SupportMob
            };
            bool isCaster = SquadTacticsService.GetRoleForArchetype(arch) == EnemyTacticalRole.ArtillerySupport;

            float ringRadius;
            float angle;
            if (isCaster)
            {
                // Keep wizards/casters inside the fort courtyard so players must breach the gate!
                angle = (i * (Mathf.Tau / Math.Max(1, BaseRaiderCount))) + 0.45f;
                ringRadius = 7.5f + ((i % 4) * 2.1f);
            }
            else if (i < gateCount)
            {
                // Gatehouse & outer palisade vanguard guarding the camp entrance
                float gateAngle = GateDirX < 0f ? MathF.PI : 0f;
                angle = gateAngle + (((i / MathF.Max(1f, gateCount - 1f)) - 0.5f) * 0.95f);
                ringRadius = 19.5f + ((i % 2) * 3.2f);
            }
            else if (i < midEnd)
            {
                // Mid-courtyard squads patrolling cabins, forge & storage chest
                int midIdx = i - gateCount;
                int midTotal = Math.Max(1, midEnd - gateCount);
                angle = (midIdx * (Mathf.Tau / midTotal)) + 0.32f;
                ringRadius = 11.5f + ((midIdx % 3) * 2.3f);
            }
            else
            {
                // Inner courtyard warband surrounding the Camp Boss
                int innerIdx = i - midEnd;
                int innerTotal = Math.Max(1, BaseRaiderCount - midEnd);
                angle = (innerIdx * (Mathf.Tau / innerTotal)) + 0.15f;
                ringRadius = 5.8f + ((innerIdx % 3) * 2.2f);
            }

            float jitterX = ((float)rng.NextDouble() - 0.5f) * 1.4f;
            float jitterZ = ((float)rng.NextDouble() - 0.5f) * 1.4f;
            float wx = GlobalPosition.X + (MathF.Cos(angle) * ringRadius) + jitterX;
            float wz = GlobalPosition.Z + (MathF.Sin(angle) * ringRadius) + jitterZ;
            float wy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(wx, wz) ?? GlobalPosition.Y;

            int mobLvl = AreaLevel + (i >= midEnd ? 1 : (i < gateCount ? -1 : 0));

            ChampionAffixKind champ = ChampionAffixKind.None;
            if (i % 7 == 6)
            {
                champ = (i % 3) switch
                {
                    0 => ChampionAffixKind.BogIronPlated,
                    1 => ChampionAffixKind.Swiftstalker,
                    _ => ChampionAffixKind.Frostbound
                };
            }

            EnemyAgent3D mob = EnemyAgent3D.Create(
                arch,
                Math.Max(3, mobLvl),
                new Vector3(wx, wy, wz),
                canRespawn: false,
                championAffix: champ);
            if (isCaster)
            {
                mob.SetStrongholdCasterTether(GlobalPosition, gateDoorPos, fortInnerRadius: 19.5f, maxOutsideGateDist: 10.0f);
            }
            host.AddChild(mob);
            _garrisonMobs.Add(mob);
        }

        // Spawn the towering Camp Boss in the inner command plaza!
        float bossX = GlobalPosition.X - (GateDirX * 3.5f);
        float bossZ = GlobalPosition.Z - 1.5f;
        float bossY = LaplandWorldBuilder.Instance?.SampleLaplandHeight(bossX, bossZ) ?? GlobalPosition.Y;

        _campBoss = EnemyAgent3D.Create(
            BossArchetype,
            AreaLevel + 1,
            new Vector3(bossX, bossY, bossZ),
            canRespawn: false,
            championAffix: BossPrimaryAffix,
            isRare: true,
            secondaryAffix: BossSecondaryAffix,
            rareTitle: $"{BossTitle} [CAMP BOSS]");
        host.AddChild(_campBoss);
        _campBoss.PromoteToStrongholdBoss(2.25f);

        _initialTotalEnemies = _garrisonMobs.Count + 1;
    }

    private void DespawnGarrison()
    {
        foreach (EnemyAgent3D mob in _garrisonMobs)
        {
            if (IsInstanceValid(mob))
            {
                mob.QueueFree();
            }
        }
        _garrisonMobs.Clear();

        if (_campBoss is not null && IsInstanceValid(_campBoss))
        {
            _campBoss.QueueFree();
        }
        _campBoss = null;
    }

    private void EnsureReturnedVillagersSpawned()
    {
        if (_returnedNpcNodes.Count > 0)
        {
            return;
        }

        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;
        foreach (string npcId in new[] { SmithNpcId, MerchantNpcId })
        {
            if (QuestCatalog.GetNpc(npcId) is { } def)
            {
                float ny = LaplandWorldBuilder.Instance?.SampleLaplandHeight(def.WorldXZ.X, def.WorldXZ.Y) ?? GlobalPosition.Y;
                QuestNpc3D npc = QuestNpc3D.Create(def, new Vector3(def.WorldXZ.X, ny, def.WorldXZ.Y));
                host.AddChild(npc);
                _returnedNpcNodes.Add(npc);
            }
        }
    }

    private void DespawnReturnedVillagers()
    {
        foreach (QuestNpc3D npc in _returnedNpcNodes)
        {
            if (IsInstanceValid(npc))
            {
                npc.QueueFree();
            }
        }
        _returnedNpcNodes.Clear();
    }

    private void ApplySettlementVisualState(bool liberated)
    {
        if (_occupiedBannersRoot is not null)
        {
            _occupiedBannersRoot.Visible = !liberated;
        }
        if (_liberatedFiresRoot is not null)
        {
            _liberatedFiresRoot.Visible = liberated;
        }
        if (_forgeLockChains is not null)
        {
            _forgeLockChains.Visible = !liberated;
        }
        if (_stashLockChains is not null)
        {
            _stashLockChains.Visible = !liberated;
        }
        _occupiedBrazierCollider?.SetDeferred(CollisionShape3D.PropertyName.Disabled, liberated);

        if (_campHeaderLabel is not null)
        {
            _campHeaderLabel.Text = liberated
                ? $"★ {DisplayTitle}\n<Liberated Settlement>"
                : $"⚔ {DisplayTitle} (Lv {AreaLevel})\n<Occupied Outpost — Clear {_initialTotalEnemies} Raiders & {BossTitle} to Free!>";
            _campHeaderLabel.Modulate = liberated
                ? new Color(1.0f, 0.88f, 0.36f)
                : new Color(1.0f, 0.38f, 0.28f);
        }

        if (_forgeLabel3D is not null)
        {
            _forgeLabel3D.Text = liberated
                ? "⚔ Outpost Blacksmith Forge"
                : "[Locked] Outpost Blacksmith Forge\n<Liberate Camp to Unlock>";
            _forgeLabel3D.Modulate = liberated
                ? new Color(1.0f, 0.78f, 0.34f)
                : new Color(0.75f, 0.42f, 0.38f);
        }

        if (_stashLabel3D is not null)
        {
            _stashLabel3D.Text = liberated
                ? "❖ Personal Class Strongbox"
                : "[Locked] Personal Class Strongbox\n<Liberate Camp to Access Your Chest!>";
            _stashLabel3D.Modulate = liberated
                ? new Color(0.98f, 0.86f, 0.46f)
                : new Color(0.75f, 0.42f, 0.38f);
        }
    }

    private void BuildFortifiedCampArchitecture()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        StandardMaterial3D timberMat = NordicPbrLibrary.TimberPlanks;
        StandardMaterial3D darkTimberMat = NordicPbrLibrary.DarkRoofTimber;
        StandardMaterial3D stoneMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D snowMat = NordicPbrLibrary.ArcticSnowCap;
        StandardMaterial3D ironMat = NordicPbrLibrary.DarkSteelPlate;

        StandardMaterial3D brassMat = new()
        {
            AlbedoColor = new Color(0.84f, 0.66f, 0.28f),
            Metallic = 0.88f,
            Roughness = 0.28f,
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.72f, 0.24f),
            EmissionEnergyMultiplier = 0.55f
        };
        StandardMaterial3D crimsonBannerMat = new()
        {
            AlbedoColor = new Color(0.78f, 0.14f, 0.16f),
            EmissionEnabled = true,
            Emission = new Color(0.88f, 0.16f, 0.14f),
            EmissionEnergyMultiplier = 1.6f
        };
        StandardMaterial3D warmEmberMat = new()
        {
            AlbedoColor = new Color(1.0f, 0.52f, 0.14f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.48f, 0.12f),
            EmissionEnergyMultiplier = 3.2f
        };
        StandardMaterial3D windowGlowMat = new()
        {
            AlbedoColor = new Color(1.0f, 0.82f, 0.42f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.72f, 0.28f),
            EmissionEnergyMultiplier = 2.0f
        };

        // 1. Sculpted Nordic Spiked Timber Palisade Perimeter Wall (r = 25m) with wide road-facing gate gap!
        const int wallSegments = 28;
        const float wallRadius = 25.0f;
        float gateAngle = GateDirX < 0f ? MathF.PI : 0f;

        for (int i = 0; i < wallSegments; i++)
        {
            float a = i * (Mathf.Tau / wallSegments);
            float deltaAng = MathF.Abs(Mathf.Wrap(a - gateAngle, -MathF.PI, MathF.PI));
            if (deltaAng < 0.28f)
            {
                continue; // Wide main gate entrance!
            }

            Vector3 lp = new(MathF.Cos(a) * wallRadius, 0f, MathF.Sin(a) * wallRadius);
            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.SpikedTimberPalisadeWall,
                new Vector3(1.16f, 1.28f, 1.05f),
                $"PalisadeWallGlb_{i}") is { } wallGlb)
            {
                wallGlb.Position = lp + new Vector3(0f, -0.08f, 0f);
                wallGlb.Rotation = new Vector3(0f, (MathF.PI * 0.5f) - a, 0f);
                AddChild(wallGlb);

                var wallCol = new StaticBody3D
                {
                    CollisionLayer = 1,
                    CollisionMask = 1,
                    Position = lp + new Vector3(0f, 1.85f, 0f),
                    Rotation = new Vector3(0f, -a, 0f)
                };
                wallCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.75f, 4.0f, 5.6f) } });
                AddChild(wallCol);
            }
            else
            {
                AddStaticPart(this, new BoxMesh { Size = new Vector3(0.55f, 3.6f, 4.9f) }, darkTimberMat,
                    lp + new Vector3(0f, 1.6f, 0f), new Vector3(0f, -a, 0f), withCollider: true);
                AddStaticPart(this, new BoxMesh { Size = new Vector3(0.62f, 0.22f, 4.95f) }, snowMat,
                    lp + new Vector3(0f, 3.45f, 0f), new Vector3(0f, -a, 0f), withCollider: false);
            }
        }

        // 4 Sculpted Nordic Timber Watchtowers: 2 flanking the main gatehouse + 2 on the side/rear perimeter!
        foreach (float zSign in new[] { -1f, 1f })
        {
            Vector3 gp = new(GateDirX * (wallRadius - 0.6f), 0f, zSign * 7.8f);
            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.WoodenWatchtowerSmall,
                new Vector3(1.22f, 1.40f, 1.22f),
                $"GateWatchtower_{(zSign < 0f ? "L" : "R")}") is { } gateTower)
            {
                gateTower.Position = gp + new Vector3(0f, -0.10f, 0f);
                gateTower.Rotation = new Vector3(0f, GateDirX > 0f ? MathF.PI * 0.5f : -MathF.PI * 0.5f, 0f);
                AddChild(gateTower);
                var towerCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = gp + new Vector3(0f, 2.25f, 0f) };
                towerCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.8f, 4.5f, 3.8f) } });
                AddChild(towerCol);
            }
            else
            {
                AddStaticPart(this, new BoxMesh { Size = new Vector3(2.4f, 5.8f, 2.4f) }, darkTimberMat, gp + new Vector3(0f, 2.7f, 0f), withCollider: true);
                AddStaticPart(this, new BoxMesh { Size = new Vector3(2.9f, 0.35f, 2.9f) }, snowMat, gp + new Vector3(0f, 5.75f, 0f), withCollider: false);
            }
        }

        foreach (float sideSign in new[] { -1f, 1f })
        {
            float ta = gateAngle + (sideSign * 2.05f);
            Vector3 tp = new(MathF.Cos(ta) * (wallRadius - 0.6f), 0f, MathF.Sin(ta) * (wallRadius - 0.6f));
            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.WoodenWatchtowerSmall,
                new Vector3(1.18f, 1.35f, 1.18f),
                $"SideWatchtower_{(sideSign < 0f ? "L" : "R")}") is { } sideTower)
            {
                sideTower.Position = tp + new Vector3(0f, -0.10f, 0f);
                sideTower.Rotation = new Vector3(0f, (MathF.PI * 0.5f) - ta, 0f);
                AddChild(sideTower);
                var sideCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = tp + new Vector3(0f, 2.2f, 0f) };
                sideCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.6f, 4.4f, 3.6f) } });
                AddChild(sideCol);
            }
        }

        // Overhead weathered timber gate arch beam & sharpened spikes spanning between the twin gatehouse watchtowers
        Vector3 archCenter = new(GateDirX * (wallRadius - 0.6f), 5.40f, 0f);
        AddStaticPart(this, new BoxMesh { Size = new Vector3(1.0f, 0.70f, 14.2f) }, timberMat, archCenter, withCollider: false);
        AddStaticPart(this, new BoxMesh { Size = new Vector3(1.08f, 0.18f, 14.3f) }, snowMat, archCenter + new Vector3(0f, 0.40f, 0f), withCollider: false);

        // Outer Cheval-de-Frise spiked timber barricades & warm flickering gate war braziers
        foreach (float zSign in new[] { -1f, 1f })
        {
            Vector3[] barPositions =
            {
                new(GateDirX * (wallRadius + 3.6f), 0f, zSign * 10.2f),
                new(GateDirX * (wallRadius + 2.2f), 0f, zSign * 14.8f)
            };
            for (int bi = 0; bi < barPositions.Length; bi++)
            {
                Vector3 bp = barPositions[bi];
                if (GeneratedAssetLibrary.InstantiateAsset(
                    GeneratedAssetLibrary.BarricadeChevalDeFrise,
                    Vector3.One * 1.55f,
                    $"OuterBarricade_{(zSign < 0f ? "L" : "R")}_{bi}") is { } barGlb)
                {
                    barGlb.Position = bp;
                    barGlb.Rotation = new Vector3(0f, (GateDirX > 0f ? MathF.PI * 0.5f : -MathF.PI * 0.5f) + (zSign * 0.35f), 0f);
                    AddChild(barGlb);
                    var barCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = bp + new Vector3(0f, 0.95f, 0f) };
                    barCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.8f, 1.9f, 1.6f) } });
                    AddChild(barCol);
                }
            }

            Vector3 brazPos = new(GateDirX * (wallRadius + 1.4f), 0f, zSign * 5.4f);
            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.IronBrazierWarBeacon,
                Vector3.One * 1.35f,
                $"GateWarBrazier_{(zSign < 0f ? "L" : "R")}") is { } brazGlb)
            {
                brazGlb.Position = brazPos;
                AddChild(brazGlb);

                ShaderMaterial? fireMat = ElementalVfxShaders.CreateVolumetricFireMaterial(
                    new Color(1.0f, 0.88f, 0.45f),
                    new Color(1.0f, 0.32f, 0.06f),
                    4.4f);
                var flameMesh = new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.48f, Height = 1.25f, RadialSegments = 10 },
                    MaterialOverride = (Material?)fireMat ?? warmEmberMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = brazPos + new Vector3(0f, 1.65f, 0f)
                };
                AddChild(flameMesh);

                AddChild(new OmniLight3D
                {
                    LightColor = new Color(1.0f, 0.62f, 0.24f),
                    LightEnergy = 2.6f,
                    OmniRange = 13.0f,
                    ShadowEnabled = false,
                    DistanceFadeEnabled = true,
                    DistanceFadeBegin = 48.0f,
                    DistanceFadeLength = 18.0f,
                    Position = brazPos + new Vector3(0f, 2.25f, 0f)
                });
            }
        }

        _campHeaderLabel = new Label3D
        {
            Text = $"⚔ {DisplayTitle}",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26,
            OutlineSize = 8,
            PixelSize = 0.0085f,
            Modulate = new Color(1.0f, 0.38f, 0.28f),
            OutlineModulate = new Color(0.03f, 0.03f, 0.05f),
            Position = new Vector3(GateDirX * (wallRadius - 0.6f), 7.45f, 0f),
            VisibilityRangeEnd = 26.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        AddChild(_campHeaderLabel);

        // 2. Three Settlement Log Cabins around the outer courtyard
        BuildCampCabin(new Vector3(-9.5f, 0f, -12.5f), 0.35f, timberMat, darkTimberMat, stoneMat, snowMat);
        BuildCampCabin(new Vector3(9.5f, 0f, -12.5f), -0.35f, timberMat, darkTimberMat, stoneMat, snowMat);
        BuildCampCabin(new Vector3(0f, 0f, 14.0f), MathF.PI, timberMat, darkTimberMat, stoneMat, snowMat);

        // 3. Outpost Blacksmith Forge Pavilion & Anvil at local (+8.2, 0, +3.2)
        Node3D forgeRoot = new() { Name = "OutpostForge", Position = new Vector3(8.2f, 0f, 3.2f) };
        AddChild(forgeRoot);
        AddStaticPart(forgeRoot, new BoxMesh { Size = new Vector3(2.3f, 2.4f, 1.75f) }, stoneMat, new Vector3(1.45f, 0.8f, 0f), withCollider: true);
        AddStaticPart(forgeRoot, new BoxMesh { Size = new Vector3(1.05f, 3.6f, 1.05f) }, stoneMat, new Vector3(1.85f, 1.8f, 0f), withCollider: true);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.SmithyHornedAnvil, Vector3.One * 1.0f, "OutpostAnvilGlb") is { } outpostAnvilGlb)
        {
            outpostAnvilGlb.Position = new Vector3(-0.35f, 0f, 0f);
            forgeRoot.AddChild(outpostAnvilGlb);
            var anvilCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(-0.35f, 0.50f, 0f) };
            anvilCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.50f, Height = 1.00f } });
            forgeRoot.AddChild(anvilCol);
        }
        else
        {
            AddStaticPart(forgeRoot, new CylinderMesh { TopRadius = 0.40f, BottomRadius = 0.46f, Height = 0.65f }, timberMat, new Vector3(-0.35f, 0.32f, 0f), withCollider: true);
            AddStaticPart(forgeRoot, new BoxMesh { Size = new Vector3(0.84f, 0.38f, 0.42f) }, ironMat, new Vector3(-0.35f, 0.82f, 0f), withCollider: true);
        }
        // Timber Smithy Awning, Water Quench Barrel & Forge Bellows
        AddStaticPart(forgeRoot, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.12f, Height = 2.85f }, darkTimberMat, new Vector3(-1.45f, 1.42f, -1.35f), withCollider: true);
        AddStaticPart(forgeRoot, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.12f, Height = 2.85f }, darkTimberMat, new Vector3(-1.45f, 1.42f, 1.35f), withCollider: true);
        AddStaticPart(forgeRoot, new BoxMesh { Size = new Vector3(3.45f, 0.16f, 3.20f) }, darkTimberMat, new Vector3(-0.15f, 2.95f, 0f), new Vector3(0f, 0f, 0.18f), withCollider: false);
        AddStaticPart(forgeRoot, new BoxMesh { Size = new Vector3(3.35f, 0.10f, 3.10f) }, snowMat, new Vector3(-0.15f, 3.06f, 0f), new Vector3(0f, 0f, 0.18f), withCollider: false);
        AddStaticPart(forgeRoot, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.28f, Height = 0.78f }, timberMat, new Vector3(-1.12f, 0.39f, 0.85f), withCollider: true);
        AddStaticPart(forgeRoot, new BoxMesh { Size = new Vector3(0.70f, 0.38f, 0.48f) }, NordicPbrLibrary.WeatheredLeather, new Vector3(1.15f, 1.24f, -0.95f), new Vector3(0.15f, 0.2f, 0f), withCollider: false);

        _forgeLockChains = new Node3D { Name = "ForgeOccupiedBarricade" };
        forgeRoot.AddChild(_forgeLockChains);
        AddStaticPart(_forgeLockChains, new BoxMesh { Size = new Vector3(1.15f, 0.14f, 0.65f) }, crimsonBannerMat, new Vector3(-0.35f, 1.06f, 0f), new Vector3(0f, 0.35f, 0f), withCollider: false);

        _forgeLabel3D = new Label3D
        {
            Text = "Outpost Forge",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 23,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Position = new Vector3(0.3f, 3.15f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        forgeRoot.AddChild(_forgeLabel3D);

        // 4. Personal Class Storage Strongbox at local (-8.2, 0, +3.2)
        Node3D stashRoot = new() { Name = "OutpostClassStrongbox", Position = new Vector3(-8.2f, 0f, 3.2f), Rotation = new Vector3(0f, 0.35f, 0f) };
        AddChild(stashRoot);
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ClassStrongbox, Vector3.One * 1.15f, "OutpostStrongboxGlb") is { } outpostStashGlb)
        {
            outpostStashGlb.Position = new Vector3(0f, 0.16f, 0f);
            stashRoot.AddChild(outpostStashGlb);
            var stashCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.55f, 0f) };
            stashCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.65f, 1.1f, 1.15f) } });
            stashRoot.AddChild(stashCol);
        }
        else
        {
            AddStaticPart(stashRoot, new BoxMesh { Size = new Vector3(1.85f, 0.65f, 1.25f) }, stoneMat, new Vector3(0f, 0.12f, 0f), withCollider: true);
            AddStaticPart(stashRoot, new BoxMesh { Size = new Vector3(1.62f, 0.86f, 1.04f) }, timberMat, new Vector3(0f, 0.72f, 0f), withCollider: true);
            AddStaticPart(stashRoot, new BoxMesh { Size = new Vector3(1.68f, 0.24f, 1.08f) }, darkTimberMat, new Vector3(0f, 1.22f, 0f), withCollider: false);
            AddStaticPart(stashRoot, new BoxMesh { Size = new Vector3(0.28f, 0.30f, 0.10f) }, brassMat, new Vector3(0f, 1.02f, 0.54f), withCollider: false);
        }

        _stashLockChains = new Node3D { Name = "StashOccupiedChains" };
        stashRoot.AddChild(_stashLockChains);
        AddStaticPart(_stashLockChains, new BoxMesh { Size = new Vector3(1.74f, 0.16f, 1.16f) }, crimsonBannerMat, new Vector3(0f, 0.96f, 0f), withCollider: false);

        _stashLabel3D = new Label3D
        {
            Text = "Town Stash",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 23,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Position = new Vector3(0f, 2.50f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        stashRoot.AddChild(_stashLabel3D);

        // 5. Occupied Criminal Banners vs. Liberated Warm Hearth Fires!
        var centralHearthBody = new StaticBody3D { Name = "CentralTotemOrHearthCollider", CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.3f, 0f) };
        centralHearthBody.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.05f, Height = 2.6f } });
        AddChild(centralHearthBody);

        _occupiedBannersRoot = new Node3D { Name = "OccupiedCriminalTotems" };
        AddChild(_occupiedBannersRoot);
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.SkullBannerWarTotem, Vector3.One * 1.25f, "OccupiedTotemGlb") is { } totemGlb)
        {
            _occupiedBannersRoot.AddChild(totemGlb);
        }
        else
        {
            AddStaticPart(_occupiedBannersRoot, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.14f, Height = 5.2f }, darkTimberMat, new Vector3(0f, 2.6f, 0f), withCollider: false);
            AddStaticPart(_occupiedBannersRoot, new BoxMesh { Size = new Vector3(0.12f, 2.2f, 1.35f) }, crimsonBannerMat, new Vector3(0f, 3.8f, 0.72f), withCollider: false);
        }
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.IronBrazierWarBeacon, Vector3.One * 0.90f, "OccupiedBrazierGlb") is { } brazierGlb)
        {
            brazierGlb.Position = new Vector3(1.6f, 0f, 1.2f);
            _occupiedBannersRoot.AddChild(brazierGlb);
            var brazierBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(1.6f, 1.0f, 1.2f) };
            _occupiedBrazierCollider = new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.68f, Height = 2.0f } };
            brazierBody.AddChild(_occupiedBrazierCollider);
            AddChild(brazierBody);
        }
        _occupiedBannersRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.26f, 0.20f),
            LightEnergy = 2.6f,
            OmniRange = 16.0f,
            Position = new Vector3(0f, 3.2f, 0f)
        });

        // Sculpted Raider War Tents & Captive Cage inside perimeter
        (float tx, float tz, float tyaw)[] tentPlacements =
        {
            (-16.5f, -3.0f, 0.52f),
            (16.5f, -4.0f, -0.64f)
        };
        foreach ((float tx, float tz, float tyaw) in tentPlacements)
        {
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.RaiderWarTentCanvas, Vector3.One * 0.95f, "RaiderTentGlb") is { } tentGlb)
            {
                tentGlb.Position = new Vector3(tx, 0f, tz);
                tentGlb.Rotation = new Vector3(0f, tyaw, 0f);
                AddChild(tentGlb);
                var tentCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(tx, 1.4f, tz), Rotation = new Vector3(0f, tyaw, 0f) };
                tentCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.9f, 3.2f, 3.9f) } });
                AddChild(tentCol);
            }
        }
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.CaptiveIronCageGibbet, Vector3.One * 1.0f, "CaptiveCageGlb") is { } cageGlb)
        {
            cageGlb.Position = new Vector3(-12.0f, 0f, 11.5f);
            AddChild(cageGlb);
            var cageCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(-12.0f, 1.3f, 11.5f) };
            cageCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.05f, Height = 2.6f } });
            AddChild(cageCol);
        }

        _liberatedFiresRoot = new Node3D { Name = "LiberatedVillageHearths", Visible = false };
        AddChild(_liberatedFiresRoot);
        // Central liberated bonfire + forge hearth glow + warm cabin window glows
        AddStaticPart(_liberatedFiresRoot, new CylinderMesh { TopRadius = 0.95f, BottomRadius = 1.15f, Height = 0.32f, RadialSegments = 12 }, stoneMat, new Vector3(0f, 0.16f, 0f), withCollider: false);
        AddStaticPart(_liberatedFiresRoot, new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.78f, Height = 0.28f, RadialSegments = 10 }, warmEmberMat, new Vector3(0f, 0.30f, 0f), withCollider: false);
        AddStaticPart(_liberatedFiresRoot, new BoxMesh { Size = new Vector3(1.05f, 0.36f, 0.95f) }, warmEmberMat, new Vector3(9.25f, 1.35f, 3.2f), withCollider: false);
        AddStaticPart(_liberatedFiresRoot, new BoxMesh { Size = new Vector3(1.2f, 0.9f, 0.14f) }, windowGlowMat, new Vector3(-9.5f, 1.75f, -10.0f), new Vector3(0f, 0.35f, 0f), withCollider: false);
        AddStaticPart(_liberatedFiresRoot, new BoxMesh { Size = new Vector3(1.2f, 0.9f, 0.14f) }, windowGlowMat, new Vector3(9.5f, 1.75f, -10.0f), new Vector3(0f, -0.35f, 0f), withCollider: false);
        _liberatedFiresRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.68f, 0.28f),
            LightEnergy = 3.4f,
            OmniRange = 22.0f,
            Position = new Vector3(0f, 2.2f, 0f)
        });
        _liberatedFiresRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.55f, 0.20f),
            LightEnergy = 2.8f,
            OmniRange = 12.0f,
            Position = new Vector3(9.0f, 2.0f, 3.2f)
        });

        // Courtyard Barrels & Supply Crates tucked beside outer cabins so main avenues stay open
        (float cx, float cz, bool crate)[] yardProps =
        {
            (-14.2f, -11.6f, false),
            (-13.4f, -10.8f, true),
            (14.2f, -11.6f, true),
            (13.4f, -10.8f, false),
            (-4.8f, 12.2f, false),
            (4.8f, 12.2f, true)
        };
        foreach ((float px, float pz, bool crate) in yardProps)
        {
            if (crate)
            {
                AddStaticPart(this, new BoxMesh { Size = new Vector3(0.85f, 0.80f, 0.85f) }, timberMat,
                    new Vector3(px, 0.40f, pz), new Vector3(0f, (px + pz) * 0.25f, 0f), withCollider: true);
            }
            else
            {
                AddStaticPart(this, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.29f, Height = 0.86f, RadialSegments = 10 }, timberMat,
                    new Vector3(px, 0.43f, pz), withCollider: true);
            }
        }
    }

    private void BuildCampCabin(
        Vector3 localPos,
        float yaw,
        Material timberMat,
        Material roofMat,
        Material stoneMat,
        Material snowMat)
    {
        Node3D cabin = new() { Position = localPos, Rotation = new Vector3(0f, yaw, 0f) };
        AddChild(cabin);

        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(6.2f, 2.4f, 5.0f) }, stoneMat, new Vector3(0f, -0.85f, 0f), withCollider: true);
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(5.8f, 3.1f, 4.6f) }, timberMat, new Vector3(0f, 1.55f, 0f), withCollider: true);

        // Stacked Horizontal Round-Log (*hirsi*) courses with protruding *hirsinurkka* corner joints
        for (int course = 0; course < 7; course++)
        {
            float ly = 0.32f + (course * 0.41f);
            AddStaticPart(cabin, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 6.50f, RadialSegments = 10 }, timberMat,
                new Vector3(0f, ly, 2.34f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticPart(cabin, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 6.50f, RadialSegments = 10 }, timberMat,
                new Vector3(0f, ly, -2.34f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticPart(cabin, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 5.26f, RadialSegments = 10 }, timberMat,
                new Vector3(-2.94f, ly + 0.18f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
            AddStaticPart(cabin, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 5.26f, RadialSegments = 10 }, timberMat,
                new Vector3(2.94f, ly + 0.18f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        }

        // Front doorway frame & window shutters
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(1.24f, 2.15f, 0.20f) }, roofMat, new Vector3(0f, 1.08f, 2.40f), withCollider: false);
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(1.16f, 0.92f, 0.16f) }, roofMat, new Vector3(-1.62f, 1.72f, 2.38f), withCollider: false);
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(1.16f, 0.92f, 0.16f) }, roofMat, new Vector3(1.62f, 1.72f, 2.38f), withCollider: false);

        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(6.8f, 0.24f, 3.45f) }, roofMat, new Vector3(0f, 3.72f, 1.32f), new Vector3(0.55f, 0f, 0f), withCollider: false);
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(6.8f, 0.24f, 3.45f) }, roofMat, new Vector3(0f, 3.72f, -1.32f), new Vector3(-0.55f, 0f, 0f), withCollider: false);
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(6.55f, 0.16f, 3.22f) }, snowMat, new Vector3(0f, 3.88f, 1.28f), new Vector3(0.55f, 0f, 0f), withCollider: false);
        AddStaticPart(cabin, new BoxMesh { Size = new Vector3(6.55f, 0.16f, 3.22f) }, snowMat, new Vector3(0f, 3.88f, -1.28f), new Vector3(-0.55f, 0f, 0f), withCollider: false);
    }

    private static void AddStaticPart(
        Node3D parent,
        Mesh mesh,
        Material mat,
        Vector3 pos,
        Vector3? rot = null,
        bool withCollider = false)
    {
        parent.AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos,
            Rotation = rot ?? Vector3.Zero
        });

        if (!withCollider)
        {
            return;
        }

        Shape3D? shape = mesh switch
        {
            BoxMesh b => new BoxShape3D { Size = b.Size },
            CylinderMesh c => new CylinderShape3D { Radius = MathF.Max(c.TopRadius, c.BottomRadius), Height = c.Height },
            _ => null
        };
        if (shape is null)
        {
            return;
        }

        var body = new StaticBody3D
        {
            Name = "StrongholdPropCollider",
            CollisionLayer = 1,
            CollisionMask = 1,
            Position = pos,
            Rotation = rot ?? Vector3.Zero
        };
        parent.AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = shape });
    }
}
