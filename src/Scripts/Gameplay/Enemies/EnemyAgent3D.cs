using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Enemies;

/// <summary>
/// Supported enemy archetypes in the Lapland Frontier zone.
/// </summary>
public enum EnemyArchetype
{
    RabidTimberWolf = 0,
    OutlawHighwayman = 1,
    RimeSwornGeneral = 2,
    VornaGateWarden = 3,
    TrainingDummy = 4,
    KontioBear = 5,
    AhmaWolverine = 6,
    LouhiCultist = 7,
    VikingRaider = 8,
    DraugrBerserker = 9,
    IceMephit = 10,
    WinterWolf = 11,
    Owlbear = 12,
    Banshee = 13,
    FrostTroll = 14,
    FrostGiant = 15,
    WerewolfBerserker = 16,
    BarrowWight = 17,
    RevenantKnight = 18,
    AbominableYeti = 19,
    FrostTreant = 20,
    IceDevil = 21,
    Remorhaz = 22,
    YoungWhiteDragon = 23
}

/// <summary>
/// Diablo-style champion modifier rolled on Frontier pack leaders (Lv 5+).
/// </summary>
public enum ChampionAffixKind
{
    None = 0,
    Frostbound = 1,
    BogIronPlated = 2,
    Swiftstalker = 3,
    Bloodthirsty = 4,
    Stormcharged = 5
}

/// <summary>
/// 3D enemy actor implementing <see cref="IDamageable"/> with procedural Nordic dark-fantasy visuals,
/// overhead health/nameplate HUD, aggro/leash AI, telegraphed boss phases, and loot/XP drops.
/// </summary>
public partial class EnemyAgent3D : CharacterBody3D, IDamageable
{
    private const float Gravity = 20.0f;
    private const float MaxPatrolRadius = 5.8f;

    private enum BossPhaseKind
    {
        None = 0,
        GroundSlam = 1,
        FrostNova = 2,
        AntlerStorm = 3
    }

    private enum ChoreographedAttackKind
    {
        None = 0,
        MeleeSlashArc = 1,
        SavagePounceBite = 2,
        CrushingMaulSlam = 3,
        BullChargeRush = 4,
        RangedFrostCast = 5,
        FrostLanceVolley = 6,
        BanditThrowingAxe = 7,
        ShieldBashAdvance = 8,
        PackHowlRally = 9,
        FrostWardChannel = 10,
        WolverineFlankDash = 11,
        BearGroundTremor = 12,
        FrostBreathCone = 13,
        BansheeWailBurst = 14,
        BoulderThrowLob = 15
    }

    private enum ChoreographedAttackStage
    {
        None = 0,
        Windup = 1,
        ActiveMotion = 2,
        Recovery = 3
    }

    private readonly List<StandardMaterial3D> _flashMaterials = new();

    private CollisionShape3D? _collisionShape;
    private Node3D? _visualRoot;
    private Node3D? _weaponPivot;
    private Node3D? _shieldPivot;
    private MeshInstance3D? _castChargeOrb;
    private Node3D? _frostAuraRing;
    private Node3D? _wardAuraRing;
    private Node3D? _hudAnchor;
    private Label3D? _nameLabel;
    private MeshInstance3D? _hpBarFill;
    private MeshInstance3D? _telegraphMesh;
    private MeshInstance3D? _attackTelegraphMesh;

    private Vector3 _homePosition;
    private Vector3 _patrolOffset;
    private Vector3 _knockbackVelocity;
    private Vector3 _telegraphTargetPos;

    private float _moveSpeed = 4.5f;
    private float _attackRange = 2.4f;
    private float _standOffDistance = 2.0f;
    private float _attackDamage = 12f;
    private float _attackCooldown = 1.4f;
    private float _attackTimer;
    private float _aggroRadius = 14f;
    private float _leashRadius = 28f;
    private float _targetCenterHeight = 1.1f;
    private float _physicalMitigation;
    private float _coldMitigation;
    private float _hpBarWidth = 1.4f;

    private float _slowTimer;
    private float _hitFlashTimer;
    private float _swingAnimTimer;
    private float _idleRegenTimer;
    private float _patrolTimer;
    private float _patrolPauseTimer;
    private float _respawnTimer;
    private float _animTime;
    private float _strafeSign = 1.0f;
    private float _stridePhase;
    private float _idlePhaseOffset;
    private float _hitRecoilTimer;
    private int _lastStepHalfCycle;
    private Vector3 _baseVisualScale = Vector3.One;

    // Obstacle-avoidance & stuck-recovery steering
    private float _stuckTimer;
    private float _avoidSteerTimer;
    private float _avoidFlipCooldown;
    private float _hardUnstuckCooldown;
    private float _avoidSteerSign = 1.0f;
    private Vector3 _avoidTangent = Vector3.Zero;

    // Choreographed attack sequence state (windup -> committed swing/rush/volley -> brief recovery)
    private ChoreographedAttackKind _activeAttackKind = ChoreographedAttackKind.None;
    private ChoreographedAttackStage _activeAttackStage = ChoreographedAttackStage.None;
    private float _attackStageTimer;
    private float _attackStageDuration;
    private Vector3 _lockedAttackForward = Vector3.Back;
    private Vector3 _committedImpactCenter;
    private float _committedReach;
    private float _committedHalfArcRad;
    private bool _motionHitDelivered;
    private int _comboSequenceStep;
    private int _flankSlotIndex;
    private float _separationRefreshTimer;
    private Vector3 _cachedSeparationVec;
    private readonly List<Vector3> _nearbyAllyPositions = new(8);
    private Vector3? _nearestFrontlineAllyPos;
    private int _nearbyAggroCount;
    private bool _holdsAttackToken;
    private float _packRallyTimer;
    private float _packRallyCooldown = 5.5f;
    private float _frostWardTimer;
    private float _shieldGuardTimer;
    private float _supportSpellCooldown = 3.0f;
    private float _trollRegenSuppressTimer;
    private float _trollRegenVfxTimer;
    private EnemyAgent3D? _supportWardTarget;

    private bool _isAggroed;
    private bool _isDead;
    private bool _canRespawn = true;
    private bool _isBossHudActive;
    private bool _configured;
    private int _lastKnownPlayerLevel = -1;

    // Boss special ability timers and telegraph state.
    private BossPhaseKind _activeBossPhase = BossPhaseKind.None;
    private float _bossPhaseTimer;
    private float _bossPhaseTotalDuration = 1.30f;
    private float _bossPhaseRadius = 7.0f;
    private float _bossSlamCooldown = 4.8f;
    private float _bossNovaCooldown = 8.5f;
    private float _bossStormCooldown = 8.5f;
    private int _bossStage = 1;
    private bool _triggeredHalfHpNova;
    private bool _isStrongholdBoss;

    /// <summary>Horizontal body collider radius in meters, used by melee/AoE reach checks against colossal bosses.</summary>
    public float BodyHitRadius { get; private set; } = 0.6f;

    /// <summary>Loot table drop tier for this enemy.</summary>
    public EnemyDropTier DropTier { get; set; } = EnemyDropTier.NormalMob;

    /// <summary>Optional Diablo-style Champion modifier granting bonus combat traits and superior loot.</summary>
    public ChampionAffixKind ChampionAffix { get; set; } = ChampionAffixKind.None;

    /// <summary>True when this enemy is a dangerous Named Rare Overlord (<c>[★ RARE]</c>) with dual affixes and MiniBoss loot.</summary>
    public bool IsRareMonster { get; set; }

    /// <summary>Secondary affix carried by Named Rare Overlords.</summary>
    public ChampionAffixKind SecondaryAffix { get; set; } = ChampionAffixKind.None;

    /// <summary>Optional bespoke Nordic name for Named Rare Overlords.</summary>
    public string? RareCustomTitle { get; set; }

    /// <summary>Combat level of this enemy.</summary>
    public int EnemyLevel { get; set; } = 1;

    /// <summary>Configured enemy archetype.</summary>
    public EnemyArchetype Archetype { get; set; } = EnemyArchetype.RabidTimberWolf;

    /// <summary>Maximum health pool.</summary>
    public float MaxHealth { get; private set; } = 100f;

    /// <summary>Current remaining health.</summary>
    public float CurrentHealth { get; private set; } = 100f;

    /// <summary>Delay in seconds before non-boss enemies respawn after dying.</summary>
    public float RespawnSeconds { get; set; } = 65.0f;

    // Realistic human-eye sight distance (155m) for 3D monster bodies & 20m close range for overhead health bars!
    private const float MaxMonsterMeshSightMeters = 155.0f;
    private const float MaxOverheadHealthBarMeters = 20.0f;
    private const float AggroedOverheadHealthBarMeters = 34.0f;

    /// <inheritdoc />
    public string DisplayName { get; private set; } = "Rabid Timber Wolf";

    /// <inheritdoc />
    public bool IsEnemy => true;

    /// <inheritdoc />
    public bool IsAlive => !_isDead && CurrentHealth > 0f;

    /// <summary>True when this monster has engaged a target or been alerted by its pack.</summary>
    public bool IsAggroed => _isAggroed;

    /// <summary>True while protected by a Louhi Frost-Cultist rune ward (-30% incoming damage).</summary>
    public bool HasActiveFrostWard => _frostWardTimer > 0f;

    /// <summary>True while a Viking Raider raises its shield against frontal strikes.</summary>
    public bool IsShieldGuarding => _shieldGuardTimer > 0f ||
        (_activeAttackKind == ChoreographedAttackKind.ShieldBashAdvance && _activeAttackStage == ChoreographedAttackStage.Windup);

    /// <summary>
    /// Wakes this enemy when a nearby packmate engages or is struck by the hero.
    /// </summary>
    public void AlertFromSquad(EnemyAgent3D alerter)
    {
        if (_isDead || _isAggroed || Archetype == EnemyArchetype.TrainingDummy)
        {
            return;
        }

        _isAggroed = true;
        _attackTimer = MathF.Max(_attackTimer, 0.25f + (Math.Abs((int)(GetInstanceId() % 5)) * 0.09f));
    }

    /// <summary>
    /// Grants a temporary pack rally speed and attack-cadence surge from an alpha howl or general warcry.
    /// </summary>
    public void ApplyPackRallyBuff(float durationSeconds = 4.0f)
    {
        _packRallyTimer = MathF.Max(_packRallyTimer, durationSeconds);
    }

    /// <summary>
    /// Grants a temporary arcane frost-ward shield reducing incoming damage by 30%.
    /// </summary>
    public void ApplyFrostWard(float durationSeconds = 5.0f)
    {
        _frostWardTimer = MathF.Max(_frostWardTimer, durationSeconds);
        if (_wardAuraRing is not null && IsInstanceValid(_wardAuraRing))
        {
            _wardAuraRing.Visible = true;
        }
    }

    /// <inheritdoc />
    public Vector3 TargetCenterGlobal => GlobalPosition + new Vector3(0f, _targetCenterHeight, 0f);

    /// <summary>
    /// Creates and configures a new <see cref="EnemyAgent3D"/> instance for the requested archetype.
    /// </summary>
    public static EnemyAgent3D Create(
        EnemyArchetype archetype,
        int level,
        Vector3 spawnPosition,
        bool canRespawn = true,
        ChampionAffixKind championAffix = ChampionAffixKind.None,
        bool isRare = false,
        ChampionAffixKind secondaryAffix = ChampionAffixKind.None,
        string? rareTitle = null)
    {
        EnemyAgent3D enemy = new EnemyAgent3D
        {
            ChampionAffix = championAffix,
            IsRareMonster = isRare,
            SecondaryAffix = secondaryAffix,
            RareCustomTitle = rareTitle
        };
        enemy.Configure(archetype, level, spawnPosition, canRespawn);
        return enemy;
    }

    /// <summary>
    /// Immediately aggros this enemy onto the player with an extended leash (used by Corrupted Spire survival waves).
    /// </summary>
    public void ForceEngagePlayer(float minLeashRadius = 56f)
    {
        _isAggroed = true;
        _aggroRadius = MathF.Max(_aggroRadius, minLeashRadius);
        _leashRadius = MathF.Max(_leashRadius, minLeashRadius);
    }

    /// <summary>
    /// Promotes a Named Rare Overlord into a fortified Occupied Camp Boss with extra health bulk,
    /// stronger attacks, larger silhouette, and top-screen Boss Health Bar tracking when engaged.
    /// </summary>
    public void PromoteToStrongholdBoss(float extraHealthMultiplier = 2.15f, float extraDamageMultiplier = 1.65f)
    {
        _isStrongholdBoss = true;
        IsRareMonster = true;
        MaxHealth = MathF.Round(MaxHealth * MathF.Max(1.2f, extraHealthMultiplier));
        CurrentHealth = MaxHealth;
        _attackDamage = MathF.Round(_attackDamage * MathF.Max(1.0f, extraDamageMultiplier));
        _leashRadius = MathF.Max(_leashRadius, 48.0f);
        _aggroRadius = MathF.Max(_aggroRadius, 21.0f);
        if (_visualRoot is not null)
        {
            _visualRoot.Scale = new Vector3(1.38f, 1.38f, 1.38f);
            _baseVisualScale = _visualRoot.Scale;
        }
        if (_hudAnchor is not null && IsInstanceValid(_hudAnchor))
        {
            _hudAnchor.Position = new Vector3(0f, (_hudAnchor.Position.Y * 1.32f) + 0.55f, 0f);
        }
        UpdateHealthBarVisual();
    }

    public bool HasAffix(ChampionAffixKind affix) =>
        affix != ChampionAffixKind.None && (ChampionAffix == affix || SecondaryAffix == affix);

    /// <summary>
    /// Configures archetype stats, drop tier, level, and home spawn position.
    /// </summary>
    public void Configure(
        EnemyArchetype archetype,
        int level,
        Vector3 spawnPosition,
        bool canRespawn = true)
    {
        Archetype = archetype;
        EnemyLevel = Math.Max(1, level);
        _homePosition = spawnPosition;
        _patrolOffset = Vector3.Zero;
        _patrolTimer = 0f;
        _patrolPauseTimer = 0.4f + Random.Shared.NextSingle() * 2.4f;
        _canRespawn = canRespawn;
        _configured = true;

        ApplyArchetypeProfile();

        if (IsInsideTree())
        {
            GlobalPosition = spawnPosition;
            BuildCollisionAndVisuals();
            UpdateHealthBarVisual();
        }
        else
        {
            Position = spawnPosition;
        }
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("damageable_enemies");
        _flankSlotIndex = Math.Abs((int)(GetInstanceId() % 6));
        _idlePhaseOffset = (GetInstanceId() % 97UL) * 0.13f;
        _stridePhase = _idlePhaseOffset;
        CollisionLayer = 1;
        CollisionMask = 1;
        FloorSnapLength = 0.35f;
        FloorMaxAngle = Mathf.DegToRad(52f);

        if (!_configured)
        {
            _homePosition = GlobalPosition;
            _patrolOffset = Vector3.Zero;
            _patrolTimer = 0f;
            _patrolPauseTimer = 0.4f + Random.Shared.NextSingle() * 2.4f;
            ApplyArchetypeProfile();
            _configured = true;
        }

        BuildCollisionAndVisuals();
        UpdateHealthBarVisual();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        SquadTacticsService.ReleaseAttackToken(GetInstanceId());
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _animTime += dt;

        if (_isDead)
        {
            if (_canRespawn)
            {
                _respawnTimer -= dt;
                if (_respawnTimer <= 0f)
                {
                    Respawn();
                }
            }
            return;
        }

        int currentPlayerLevel = GameSession.Instance?.ActiveCharacter?.Level ?? 1;
        if (currentPlayerLevel != _lastKnownPlayerLevel)
        {
            RefreshNameplateThreatDisplay(currentPlayerLevel);
        }

        // Human-range 3D monster culling (155m) & close-range overhead HP bar visibility (46m) so distant hills aren't covered in red lines!
        bool showMesh = true;
        bool showHud = true;
        if (Archetype != EnemyArchetype.TrainingDummy && PlayerController3D.Instance is { } hero && IsInstanceValid(hero))
        {
            float dx = hero.GlobalPosition.X - GlobalPosition.X;
            float dz = hero.GlobalPosition.Z - GlobalPosition.Z;
            float distSq = (dx * dx) + (dz * dz);

            bool isChallengeBoss = HasMeta("challenge_dungeon_boss");
            float sightLimit = Archetype == EnemyArchetype.VornaGateWarden
                ? 210f
                : (isChallengeBoss && !_isAggroed ? 38.0f : MaxMonsterMeshSightMeters);
            showMesh = distSq <= (sightLimit * sightLimit);

            bool isInjuredOrAggro = _isAggroed || CurrentHealth < MaxHealth * 0.995f;
            float barLimit = Archetype == EnemyArchetype.VornaGateWarden
                ? (isInjuredOrAggro ? 48.0f : 36.0f)
                : (isChallengeBoss && !_isAggroed
                    ? 22.0f
                    : (isInjuredOrAggro ? AggroedOverheadHealthBarMeters : MaxOverheadHealthBarMeters));
            showHud = showMesh && distSq <= (barLimit * barLimit);
        }

        if (_visualRoot is not null && _visualRoot.Visible != showMesh)
        {
            _visualRoot.Visible = showMesh;
        }

        if (_hudAnchor is not null && IsInstanceValid(_hudAnchor))
        {
            if (_hudAnchor.Visible != showHud)
            {
                _hudAnchor.Visible = showHud;
            }

            if (showHud)
            {
                Camera3D? cam = GetViewport()?.GetCamera3D();
                if (cam is not null && IsInstanceValid(cam))
                {
                    Vector3 camPos = cam.GlobalPosition;
                    Vector3 anchorPos = _hudAnchor.GlobalPosition;
                    Vector3 toCam = camPos - anchorPos;
                    Vector3 horizToCam = new Vector3(toCam.X, 0f, toCam.Z);
                    if (horizToCam.LengthSquared() > 0.001f)
                    {
                        // Point -Z away from the camera so +Z (bar front face) faces the camera upright.
                        _hudAnchor.LookAt(anchorPos - horizToCam, Vector3.Up);
                    }
                }
            }
        }

        if (!showMesh)
        {
            return;
        }

        if (_hitFlashTimer > 0f)
        {
            _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
            if (_hitFlashTimer <= 0f)
            {
                SetHitFlash(false);
            }
        }

        if (_frostAuraRing is not null)
        {
            _frostAuraRing.RotateY(dt * 1.35f);
            float pulse = 1.0f + Mathf.Sin(_animTime * 3.2f) * 0.06f;
            _frostAuraRing.Scale = new Vector3(pulse, 1f, pulse);
        }

        if (_wardAuraRing is not null)
        {
            bool showWard = _frostWardTimer > 0f;
            if (_wardAuraRing.Visible != showWard)
            {
                _wardAuraRing.Visible = showWard;
            }
            if (showWard)
            {
                _wardAuraRing.RotateY(-dt * 2.2f);
            }
        }

        if (_weaponPivot is not null)
        {
            AnimateWeaponAndPosture(dt);
        }
        else if (_visualRoot is not null)
        {
            AnimateBeastPosture(dt);
        }

        if (Archetype == EnemyArchetype.TrainingDummy && CurrentHealth < MaxHealth)
        {
            _idleRegenTimer += dt;
            if (_idleRegenTimer >= 5.0f)
            {
                CurrentHealth = MaxHealth;
                UpdateHealthBarVisual();
            }
        }
        else if (Archetype == EnemyArchetype.FrostTroll)
        {
            if (_trollRegenSuppressTimer > 0f)
            {
                _trollRegenSuppressTimer = MathF.Max(0f, _trollRegenSuppressTimer - dt);
            }
            if (_trollRegenVfxTimer > 0f)
            {
                _trollRegenVfxTimer = MathF.Max(0f, _trollRegenVfxTimer - dt);
            }

            if (_isAggroed && CurrentHealth > 0f && CurrentHealth < MaxHealth && _trollRegenSuppressTimer <= 0f)
            {
                CurrentHealth = MathF.Min(MaxHealth, CurrentHealth + (MaxHealth * 0.035f * dt));
                UpdateHealthBarVisual();

                if (_trollRegenVfxTimer <= 0f && RenderingServer.GetRenderingDevice() is not null)
                {
                    _trollRegenVfxTimer = 2.0f;
                    CombatVfxFactory.SpawnShockwave(
                        GetParent() ?? this,
                        GlobalPosition,
                        1.55f,
                        new Color(0.24f, 0.92f, 0.48f),
                        new Color(0.68f, 1.0f, 0.78f),
                        0.32f,
                        6);
                }
            }
        }
    }

    /// <inheritdoc />
    public override void _PhysicsProcess(double delta)
    {
        if (_isDead)
        {
            return;
        }

        float dt = (float)delta;

        // Sleep physics/patrol ticks for unaggroed monsters far across the widened 960m frontier (>95m away) to keep CPU frame time tiny!
        if (!_isAggroed && Archetype != EnemyArchetype.TrainingDummy && PlayerController3D.Instance is { } farHero && IsInstanceValid(farHero))
        {
            float dx = farHero.GlobalPosition.X - GlobalPosition.X;
            float dz = farHero.GlobalPosition.Z - GlobalPosition.Z;
            if ((dx * dx) + (dz * dz) > (95.0f * 95.0f))
            {
                return;
            }
        }

        if (_slowTimer > 0f)
        {
            _slowTimer = Mathf.Max(0f, _slowTimer - dt);
        }

        if (_attackTimer > 0f)
        {
            _attackTimer = Mathf.Max(0f, _attackTimer - dt);
        }

        if (_packRallyTimer > 0f)
        {
            _packRallyTimer = Mathf.Max(0f, _packRallyTimer - dt);
        }
        if (_packRallyCooldown > 0f)
        {
            _packRallyCooldown = Mathf.Max(0f, _packRallyCooldown - dt);
        }
        if (_frostWardTimer > 0f)
        {
            _frostWardTimer = Mathf.Max(0f, _frostWardTimer - dt);
        }
        if (_shieldGuardTimer > 0f)
        {
            _shieldGuardTimer = Mathf.Max(0f, _shieldGuardTimer - dt);
        }
        if (_supportSpellCooldown > 0f)
        {
            _supportSpellCooldown = Mathf.Max(0f, _supportSpellCooldown - dt);
        }
        if (_avoidFlipCooldown > 0f)
        {
            _avoidFlipCooldown = Mathf.Max(0f, _avoidFlipCooldown - dt);
        }
        if (_hardUnstuckCooldown > 0f)
        {
            _hardUnstuckCooldown = Mathf.Max(0f, _hardUnstuckCooldown - dt);
        }

        Vector3 velocity = Velocity;
        if (!IsOnFloor())
        {
            velocity.Y -= Gravity * dt;
        }
        else if (velocity.Y < 0f)
        {
            velocity.Y = 0f;
        }

        Vector3 horizontalMove = Vector3.Zero;

        if (Archetype != EnemyArchetype.TrainingDummy)
        {
            horizontalMove = ComputeAiMovement(dt);
        }

        bool canAvoidSteer = Archetype != EnemyArchetype.TrainingDummy
            && _activeAttackStage == ChoreographedAttackStage.None
            && _activeBossPhase == BossPhaseKind.None;
        float desiredSpeed = new Vector2(horizontalMove.X, horizontalMove.Z).Length();
        Vector3 desiredMoveDir = desiredSpeed > 0.01f
            ? new Vector3(horizontalMove.X, 0f, horizontalMove.Z) / desiredSpeed
            : Vector3.Zero;

        if (_avoidSteerTimer > 0f)
        {
            _avoidSteerTimer = Mathf.Max(0f, _avoidSteerTimer - dt);
            if (canAvoidSteer && desiredSpeed > 0.6f && _avoidTangent.LengthSquared() > 0.01f)
            {
                Vector3 blended = (_avoidTangent * 0.82f) + (desiredMoveDir * 0.25f);
                Vector3 steerNorm = blended.LengthSquared() > 0.001f ? blended.Normalized() : _avoidTangent;
                horizontalMove = steerNorm * desiredSpeed;
            }
        }

        _knockbackVelocity = _knockbackVelocity.MoveToward(Vector3.Zero, 22f * dt);
        velocity.X = horizontalMove.X + _knockbackVelocity.X;
        velocity.Z = horizontalMove.Z + _knockbackVelocity.Z;

        Velocity = velocity;
        Vector3 posBeforeMove = GlobalPosition;
        MoveAndSlide();

        // Terrain floor safety clamp so enemies never slip beneath sampled Lapland ground.
        if (LaplandWorldBuilder.Instance is not null)
        {
            float terrainY = LaplandWorldBuilder.Instance.SampleLaplandHeight(GlobalPosition.X, GlobalPosition.Z);
            if (GlobalPosition.Y < terrainY - 0.05f)
            {
                GlobalPosition = new Vector3(GlobalPosition.X, terrainY, GlobalPosition.Z);
                if (Velocity.Y < 0f)
                {
                    Velocity = new Vector3(Velocity.X, 0f, Velocity.Z);
                }
            }
        }

        UpdateObstacleAvoidanceAndUnstuck(dt, posBeforeMove, desiredSpeed, desiredMoveDir, canAvoidSteer);
    }

    /// <inheritdoc />
    public float ApplyDamage(DamageInfo damage)
    {
        if (!IsAlive)
        {
            return 0f;
        }

        float mitigation = damage.Element switch
        {
            DamageElement.Cold => _coldMitigation,
            DamageElement.Physical => _physicalMitigation,
            _ => _physicalMitigation * 0.35f
        };

        int playerLevel = GameSession.Instance?.ActiveCharacter?.Level ?? 1;
        int levelAdvantage = Archetype == EnemyArchetype.TrainingDummy ? 0 : (EnemyLevel - playerLevel);
        float glancingMultiplier = ComputeIncomingLevelAdvantageMultiplier(levelAdvantage);

        // Skull-tier (+5 lv and above) monsters shrug off critical strikes into glancing/resisted hits!
        float incomingRaw = (levelAdvantage >= 5 && damage.IsCritical)
            ? damage.RawDamage * 0.65f
            : damage.RawDamage;

        float effectiveDamage = Mathf.Max(
            1.0f,
            incomingRaw * (1.0f - Mathf.Clamp(mitigation, 0f, 0.75f)) * glancingMultiplier);

        bool blockedByShield = false;
        if (IsShieldGuarding && damage.Element == DamageElement.Physical)
        {
            Vector3 toOrigin = damage.HitOrigin - GlobalPosition;
            toOrigin.Y = 0f;
            Vector3 fwd = new(MathF.Sin(Rotation.Y), 0f, MathF.Cos(Rotation.Y));
            if (toOrigin.LengthSquared() < 0.01f || toOrigin.Normalized().Dot(fwd) >= 0.15f)
            {
                effectiveDamage = Mathf.Max(1.0f, effectiveDamage * 0.55f);
                blockedByShield = true;
            }
        }

        if (HasActiveFrostWard)
        {
            effectiveDamage = Mathf.Max(1.0f, effectiveDamage * 0.70f);
        }

        CurrentHealth = Mathf.Max(0f, CurrentHealth - effectiveDamage);
        ChallengeDungeonService.RecordPlayerDamageDealt(effectiveDamage);
        _idleRegenTimer = 0f;

        if (Archetype == EnemyArchetype.FrostTroll && damage.Element is DamageElement.Fire or DamageElement.Lightning)
        {
            bool newlySuppressed = _trollRegenSuppressTimer <= 0.1f;
            _trollRegenSuppressTimer = 6.0f;
            if (newlySuppressed && CurrentHealth > 0f)
            {
                FloatingText3D.SpawnStatusCallout(
                    GetParent() ?? this,
                    TargetCenterGlobal + new Vector3(0f, 1.15f, 0f),
                    "Regen Halted!",
                    new Color(1.0f, 0.62f, 0.18f));
            }
        }
        bool wasAggroed = _isAggroed;
        _isAggroed = true;
        if (!wasAggroed && Archetype != EnemyArchetype.TrainingDummy && !HasMeta("challenge_dungeon_boss"))
        {
            SquadTacticsService.NotifyPackAlert(this);
        }

        float ccScale = levelAdvantage >= 5
            ? 0.25f
            : levelAdvantage >= 3
                ? 0.55f
                : 1.0f;

        bool wasAlreadySlowed = _slowTimer > 0.15f;
        if (damage.SlowDurationSeconds > 0f && Archetype != EnemyArchetype.TrainingDummy)
        {
            _slowTimer = Mathf.Max(_slowTimer, damage.SlowDurationSeconds * ccScale);
        }

        if (damage.KnockbackForce > 0f && Archetype != EnemyArchetype.TrainingDummy)
        {
            float kbScale = Archetype switch
            {
                EnemyArchetype.VornaGateWarden => 0.05f,
                EnemyArchetype.FrostGiant or EnemyArchetype.YoungWhiteDragon or EnemyArchetype.FrostTreant
                    or EnemyArchetype.AbominableYeti or EnemyArchetype.Remorhaz => 0.16f,
                EnemyArchetype.RimeSwornGeneral or EnemyArchetype.FrostTroll
                    or EnemyArchetype.IceDevil or EnemyArchetype.RevenantKnight => 0.32f,
                EnemyArchetype.KontioBear or EnemyArchetype.Owlbear or EnemyArchetype.WerewolfBerserker => 0.45f,
                EnemyArchetype.BarrowWight => 0.65f,
                _ => 1.0f
            } * ccScale;
            Vector3 pushDir = GlobalPosition - damage.HitOrigin;
            pushDir.Y = 0f;
            if (pushDir.LengthSquared() > 0.001f)
            {
                _knockbackVelocity += pushDir.Normalized() * (damage.KnockbackForce * kbScale);
            }
        }

        _hitFlashTimer = 0.12f;
        _hitRecoilTimer = 0.16f;
        SetHitFlash(true);
        UpdateHealthBarVisual();

        bool effectiveCrit = damage.IsCritical && levelAdvantage < 5;
        if (effectiveCrit)
        {
            ThirdPersonCameraRig.Instance?.TriggerScreenShake(0.065f, 0.12f);
        }

        Node popupHost = GetParent() ?? this;
        FloatingText3D.SpawnDamage(
            popupHost,
            TargetCenterGlobal + new Vector3(0f, 0.55f, 0f),
            effectiveDamage,
            damage.Element,
            effectiveCrit,
            levelAdvantage);

        if (blockedByShield)
        {
            FloatingText3D.SpawnStatusCallout(
                popupHost,
                TargetCenterGlobal + new Vector3(0f, 1.05f, 0f),
                "◆ BLOCKED",
                new Color(0.95f, 0.84f, 0.42f));
        }

        if (!wasAlreadySlowed && damage.SlowDurationSeconds >= 0.5f && Archetype != EnemyArchetype.TrainingDummy)
        {
            FloatingText3D.SpawnStatusCallout(
                popupHost,
                TargetCenterGlobal + new Vector3(0f, 0.85f, 0f),
                "* CHILLED",
                new Color(0.46f, 0.94f, 1.0f));
        }

        if ((Archetype == EnemyArchetype.VornaGateWarden || _isStrongholdBoss) && CurrentHealth > 0f)
        {
            UpdateBossHud(engaged: true);
        }

        if (CurrentHealth <= 0f)
        {
            Die();
        }

        return effectiveDamage;
    }

    private static float ComputeEnemyHpScale(int level)
    {
        int g = Math.Max(0, level - 1);
        return 1.0f + (g * 0.28f) + (MathF.Pow(Math.Max(0, level - 3), 1.65f) * 0.14f);
    }

    private static float ComputeEnemyAttackScale(int level)
    {
        int g = Math.Max(0, level - 1);
        return 1.0f + (g * 0.22f) + (MathF.Pow(Math.Max(0, level - 3), 1.45f) * 0.085f);
    }

    public static float ComputeIncomingLevelAdvantageMultiplier(int levelAdvantage)
    {
        return levelAdvantage switch
        {
            <= 1 => 1.00f,
            2 => 0.88f,
            3 => 0.70f,
            4 => 0.45f,
            5 => 0.24f,
            _ => 0.12f // +6 lv or higher: 88% Resisted!
        };
    }

    private void ApplyArchetypeProfile()
    {
        float hpScale = ComputeEnemyHpScale(EnemyLevel);
        float atkScale = ComputeEnemyAttackScale(EnemyLevel);

        switch (Archetype)
        {
            case EnemyArchetype.RabidTimberWolf:
                DisplayName = "Rabid Timber Wolf";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(155f * hpScale);
                _moveSpeed = 6.8f;
                _attackRange = 2.65f;
                _standOffDistance = 2.15f;
                _attackDamage = MathF.Round(11f * atkScale);
                _attackCooldown = 1.05f;
                _aggroRadius = 16.5f;
                _leashRadius = 32f;
                _targetCenterHeight = 0.75f;
                _physicalMitigation = 0.06f;
                _coldMitigation = 0.06f;
                _hpBarWidth = 1.15f;
                RespawnSeconds = 65.0f;
                break;

            case EnemyArchetype.OutlawHighwayman:
                DisplayName = "Outlaw Highwayman";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(195f * hpScale);
                _moveSpeed = 5.2f;
                _attackRange = 2.85f;
                _standOffDistance = 2.20f;
                _attackDamage = MathF.Round(14f * atkScale);
                _attackCooldown = 1.18f;
                _aggroRadius = 17.0f;
                _leashRadius = 34f;
                _targetCenterHeight = 1.15f;
                _physicalMitigation = 0.14f;
                _coldMitigation = 0.10f;
                _hpBarWidth = 1.35f;
                RespawnSeconds = 65.0f;
                break;

            case EnemyArchetype.KontioBear:
                DisplayName = "Kontio Grizzly Bear";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(285f * hpScale);
                _moveSpeed = 4.9f;
                _attackRange = 3.25f;
                _standOffDistance = 2.55f;
                _attackDamage = MathF.Round(18.5f * atkScale);
                _attackCooldown = 1.40f;
                _aggroRadius = 16.5f;
                _leashRadius = 34f;
                _targetCenterHeight = 1.15f;
                _physicalMitigation = 0.20f;
                _coldMitigation = 0.16f;
                _hpBarWidth = 1.65f;
                RespawnSeconds = 75.0f;
                break;

            case EnemyArchetype.AhmaWolverine:
                DisplayName = "Ahma Frost-Wolverine";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(175f * hpScale);
                _moveSpeed = 7.1f;
                _attackRange = 2.65f;
                _standOffDistance = 2.10f;
                _attackDamage = MathF.Round(14.5f * atkScale);
                _attackCooldown = 0.98f;
                _aggroRadius = 17.5f;
                _leashRadius = 34f;
                _targetCenterHeight = 0.72f;
                _physicalMitigation = 0.12f;
                _coldMitigation = 0.22f;
                _hpBarWidth = 1.25f;
                RespawnSeconds = 65.0f;
                break;

            case EnemyArchetype.LouhiCultist:
                DisplayName = "Louhi Frost-Cultist";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(185f * hpScale);
                _moveSpeed = 4.8f;
                _attackRange = 12.2f; // Ranged Frost-Wizard! Casts dodgeable 3D Frost-Bolts from distance!
                _standOffDistance = 8.8f;
                _attackDamage = MathF.Round(15.5f * atkScale);
                _attackCooldown = 1.45f;
                _aggroRadius = 18.5f;
                _leashRadius = 36f;
                _targetCenterHeight = 1.20f;
                _physicalMitigation = 0.12f;
                _coldMitigation = 0.38f;
                _hpBarWidth = 1.40f;
                RespawnSeconds = 65.0f;
                break;

            case EnemyArchetype.RimeSwornGeneral:
                DisplayName = "Rime-Sworn General";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(420f * hpScale);
                _moveSpeed = 4.7f;
                _attackRange = 3.65f;
                _standOffDistance = 2.65f;
                _attackDamage = MathF.Round(22f * atkScale);
                _attackCooldown = 1.28f;
                _aggroRadius = 18.5f;
                _leashRadius = 36f;
                _targetCenterHeight = 1.45f;
                _physicalMitigation = 0.26f;
                _coldMitigation = 0.42f;
                _hpBarWidth = 1.9f;
                RespawnSeconds = 90.0f;
                break;

            case EnemyArchetype.VornaGateWarden:
                DisplayName = "Vorna, the Iron-Antlered Warden";
                DropTier = EnemyDropTier.ZoneFinalBoss;
                MaxHealth = 78000f;
                _moveSpeed = 6.8f;
                _attackRange = 7.2f;
                _standOffDistance = 5.0f;
                _attackDamage = 195f;
                _attackCooldown = 0.88f;
                _aggroRadius = 30f;
                _leashRadius = 48f;
                _targetCenterHeight = 3.4f;
                _physicalMitigation = 0.36f;
                _coldMitigation = 0.42f;
                _hpBarWidth = 5.2f;
                _canRespawn = false;
                break;

            case EnemyArchetype.TrainingDummy:
                DisplayName = "Rovakylä Training Dummy";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = 5000f;
                _moveSpeed = 0f;
                _attackRange = 0f;
                _standOffDistance = 0f;
                _attackDamage = 0f;
                _aggroRadius = 0f;
                _leashRadius = 0f;
                _targetCenterHeight = 1.15f;
                _physicalMitigation = 0f;
                _coldMitigation = 0f;
                _hpBarWidth = 1.5f;
                RespawnSeconds = 2.0f;
                break;

            case EnemyArchetype.VikingRaider:
                DisplayName = "Norse Fjord-Raider";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(225f * hpScale);
                _moveSpeed = 5.3f;
                _attackRange = 2.95f;
                _standOffDistance = 2.25f;
                _attackDamage = MathF.Round(15.5f * atkScale);
                _attackCooldown = 1.20f;
                _aggroRadius = 17.5f;
                _leashRadius = 35f;
                _targetCenterHeight = 1.18f;
                _physicalMitigation = 0.22f; // Round wooden Viking shield
                _coldMitigation = 0.14f;
                _hpBarWidth = 1.45f;
                RespawnSeconds = 65.0f;
                break;

            case EnemyArchetype.DraugrBerserker:
                DisplayName = "Draugr Frost-Berserker";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(340f * hpScale);
                _moveSpeed = 5.6f;
                _attackRange = 3.40f;
                _standOffDistance = 2.50f;
                _attackDamage = MathF.Round(19.5f * atkScale);
                _attackCooldown = 1.20f;
                _aggroRadius = 18.5f;
                _leashRadius = 36f;
                _targetCenterHeight = 1.35f;
                _physicalMitigation = 0.24f;
                _coldMitigation = 0.36f;
                _hpBarWidth = 1.75f;
                RespawnSeconds = 80.0f;
                break;

            case EnemyArchetype.IceMephit:
                DisplayName = "Ice Mephit";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(125f * hpScale);
                _moveSpeed = 6.2f;
                _attackRange = 10.5f;
                _standOffDistance = 7.2f;
                _attackDamage = MathF.Round(13.0f * atkScale);
                _attackCooldown = 1.30f;
                _aggroRadius = 17.5f;
                _leashRadius = 34f;
                _targetCenterHeight = 1.05f;
                _physicalMitigation = 0.08f;
                _coldMitigation = 0.55f;
                _hpBarWidth = 1.15f;
                RespawnSeconds = 60.0f;
                break;

            case EnemyArchetype.WinterWolf:
                DisplayName = "Winter Wolf";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(265f * hpScale);
                _moveSpeed = 7.2f;
                _attackRange = 3.10f;
                _standOffDistance = 2.35f;
                _attackDamage = MathF.Round(17.5f * atkScale);
                _attackCooldown = 1.15f;
                _aggroRadius = 18.5f;
                _leashRadius = 36f;
                _targetCenterHeight = 0.95f;
                _physicalMitigation = 0.14f;
                _coldMitigation = 0.48f;
                _hpBarWidth = 1.55f;
                RespawnSeconds = 70.0f;
                break;

            case EnemyArchetype.Owlbear:
                DisplayName = "Owlbear";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(330f * hpScale);
                _moveSpeed = 5.4f;
                _attackRange = 3.35f;
                _standOffDistance = 2.55f;
                _attackDamage = MathF.Round(20.5f * atkScale);
                _attackCooldown = 1.25f;
                _aggroRadius = 17.5f;
                _leashRadius = 35f;
                _targetCenterHeight = 1.30f;
                _physicalMitigation = 0.22f;
                _coldMitigation = 0.16f;
                _hpBarWidth = 1.75f;
                RespawnSeconds = 75.0f;
                break;

            case EnemyArchetype.Banshee:
                DisplayName = "Banshee";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(240f * hpScale);
                _moveSpeed = 5.2f;
                _attackRange = 11.5f;
                _standOffDistance = 7.5f;
                _attackDamage = MathF.Round(19.0f * atkScale);
                _attackCooldown = 1.40f;
                _aggroRadius = 19.0f;
                _leashRadius = 38f;
                _targetCenterHeight = 1.25f;
                _physicalMitigation = 0.20f;
                _coldMitigation = 0.45f;
                _hpBarWidth = 1.50f;
                RespawnSeconds = 75.0f;
                break;

            case EnemyArchetype.FrostTroll:
                DisplayName = "Frost Troll";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(440f * hpScale);
                _moveSpeed = 5.1f;
                _attackRange = 3.55f;
                _standOffDistance = 2.65f;
                _attackDamage = MathF.Round(23.0f * atkScale);
                _attackCooldown = 1.30f;
                _aggroRadius = 18.5f;
                _leashRadius = 36f;
                _targetCenterHeight = 1.60f;
                _physicalMitigation = 0.18f;
                _coldMitigation = 0.35f;
                _hpBarWidth = 1.90f;
                RespawnSeconds = 85.0f;
                break;

            case EnemyArchetype.FrostGiant:
                DisplayName = "Frost Giant";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(680f * hpScale);
                _moveSpeed = 4.6f;
                _attackRange = 4.45f;
                _standOffDistance = 3.25f;
                _attackDamage = MathF.Round(29.0f * atkScale);
                _attackCooldown = 1.48f;
                _aggroRadius = 20.5f;
                _leashRadius = 40f;
                _targetCenterHeight = 2.05f;
                _physicalMitigation = 0.28f;
                _coldMitigation = 0.55f;
                _hpBarWidth = 2.40f;
                RespawnSeconds = 95.0f;
                break;

            case EnemyArchetype.WerewolfBerserker:
                DisplayName = "Werewolf Berserker";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(340f * hpScale);
                _moveSpeed = 6.9f;
                _attackRange = 3.40f;
                _standOffDistance = 2.45f;
                _attackDamage = MathF.Round(21.0f * atkScale);
                _attackCooldown = 1.12f;
                _aggroRadius = 19.0f;
                _leashRadius = 38f;
                _targetCenterHeight = 1.65f;
                _physicalMitigation = 0.18f;
                _coldMitigation = 0.24f;
                _hpBarWidth = 1.85f;
                RespawnSeconds = 75.0f;
                break;

            case EnemyArchetype.BarrowWight:
                DisplayName = "Barrow Wight";
                DropTier = EnemyDropTier.NormalMob;
                MaxHealth = MathF.Round(305f * hpScale);
                _moveSpeed = 5.2f;
                _attackRange = 3.45f;
                _standOffDistance = 2.50f;
                _attackDamage = MathF.Round(20.0f * atkScale);
                _attackCooldown = 1.28f;
                _aggroRadius = 18.5f;
                _leashRadius = 36f;
                _targetCenterHeight = 1.60f;
                _physicalMitigation = 0.22f;
                _coldMitigation = 0.48f;
                _hpBarWidth = 1.75f;
                RespawnSeconds = 75.0f;
                break;

            case EnemyArchetype.RevenantKnight:
                DisplayName = "Revenant Death-Knight";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(465f * hpScale);
                _moveSpeed = 5.0f;
                _attackRange = 3.80f;
                _standOffDistance = 2.75f;
                _attackDamage = MathF.Round(24.0f * atkScale);
                _attackCooldown = 1.25f;
                _aggroRadius = 19.5f;
                _leashRadius = 38f;
                _targetCenterHeight = 1.85f;
                _physicalMitigation = 0.30f;
                _coldMitigation = 0.44f;
                _hpBarWidth = 2.05f;
                RespawnSeconds = 90.0f;
                break;

            case EnemyArchetype.AbominableYeti:
                DisplayName = "Abominable Yeti";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(610f * hpScale);
                _moveSpeed = 5.1f;
                _attackRange = 4.35f;
                _standOffDistance = 3.15f;
                _attackDamage = MathF.Round(27.5f * atkScale);
                _attackCooldown = 1.38f;
                _aggroRadius = 20.0f;
                _leashRadius = 40f;
                _targetCenterHeight = 2.65f;
                _physicalMitigation = 0.26f;
                _coldMitigation = 0.58f;
                _hpBarWidth = 2.40f;
                RespawnSeconds = 95.0f;
                break;

            case EnemyArchetype.FrostTreant:
                DisplayName = "Ancient Frost-Treant";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(660f * hpScale);
                _moveSpeed = 4.1f;
                _attackRange = 4.65f;
                _standOffDistance = 3.35f;
                _attackDamage = MathF.Round(28.0f * atkScale);
                _attackCooldown = 1.52f;
                _aggroRadius = 20.0f;
                _leashRadius = 38f;
                _targetCenterHeight = 3.00f;
                _physicalMitigation = 0.32f;
                _coldMitigation = 0.40f;
                _hpBarWidth = 2.55f;
                RespawnSeconds = 95.0f;
                break;

            case EnemyArchetype.IceDevil:
                DisplayName = "Gelugon Ice Devil";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(575f * hpScale);
                _moveSpeed = 5.2f;
                _attackRange = 4.25f;
                _standOffDistance = 3.05f;
                _attackDamage = MathF.Round(26.5f * atkScale);
                _attackCooldown = 1.32f;
                _aggroRadius = 21.0f;
                _leashRadius = 40f;
                _targetCenterHeight = 2.45f;
                _physicalMitigation = 0.26f;
                _coldMitigation = 0.60f;
                _hpBarWidth = 2.35f;
                RespawnSeconds = 95.0f;
                break;

            case EnemyArchetype.Remorhaz:
                DisplayName = "Polar Remorhaz";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(630f * hpScale);
                _moveSpeed = 5.4f;
                _attackRange = 4.40f;
                _standOffDistance = 3.20f;
                _attackDamage = MathF.Round(28.5f * atkScale);
                _attackCooldown = 1.36f;
                _aggroRadius = 20.5f;
                _leashRadius = 40f;
                _targetCenterHeight = 2.50f;
                _physicalMitigation = 0.28f;
                _coldMitigation = 0.25f;
                _hpBarWidth = 2.45f;
                RespawnSeconds = 95.0f;
                break;

            case EnemyArchetype.YoungWhiteDragon:
                DisplayName = "Arctic White Dragon";
                DropTier = EnemyDropTier.EliteGeneral;
                MaxHealth = MathF.Round(760f * hpScale);
                _moveSpeed = 5.4f;
                _attackRange = 4.85f;
                _standOffDistance = 3.55f;
                _attackDamage = MathF.Round(31.5f * atkScale);
                _attackCooldown = 1.42f;
                _aggroRadius = 23.0f;
                _leashRadius = 44f;
                _targetCenterHeight = 2.95f;
                _physicalMitigation = 0.30f;
                _coldMitigation = 0.65f;
                _hpBarWidth = 2.75f;
                RespawnSeconds = 105.0f;
                break;
        }

        if (Archetype is not EnemyArchetype.VornaGateWarden and not EnemyArchetype.TrainingDummy)
        {
            float tierHpMult = Archetype switch
            {
                EnemyArchetype.FrostGiant or EnemyArchetype.AbominableYeti or EnemyArchetype.FrostTreant
                    or EnemyArchetype.IceDevil or EnemyArchetype.Remorhaz or EnemyArchetype.YoungWhiteDragon => 2.60f,
                EnemyArchetype.DraugrBerserker or EnemyArchetype.RimeSwornGeneral
                    or EnemyArchetype.FrostTroll or EnemyArchetype.RevenantKnight => 2.40f,
                EnemyArchetype.VikingRaider or EnemyArchetype.WinterWolf or EnemyArchetype.KontioBear
                    or EnemyArchetype.Owlbear or EnemyArchetype.WerewolfBerserker or EnemyArchetype.BarrowWight => 2.15f,
                _ => 1.85f
            };
            MaxHealth = MathF.Round(MaxHealth * tierHpMult);

            ApplySingleAffixStats(ChampionAffix);
            if (SecondaryAffix != ChampionAffix)
            {
                ApplySingleAffixStats(SecondaryAffix);
            }

            if (IsRareMonster)
            {
                if (!string.IsNullOrWhiteSpace(RareCustomTitle))
                {
                    DisplayName = RareCustomTitle!;
                }
                DropTier = EnemyDropTier.MiniBoss;
                MaxHealth = MathF.Round(MaxHealth * 2.85f);
                _attackDamage = MathF.Round(_attackDamage * 1.50f);
                _physicalMitigation = MathF.Min(0.58f, _physicalMitigation + 0.10f);
                _coldMitigation = MathF.Min(0.58f, _coldMitigation + 0.10f);
                _aggroRadius = MathF.Max(_aggroRadius, 19.5f);
                _leashRadius = MathF.Max(_leashRadius, 38.0f);
                if (Archetype is not EnemyArchetype.LouhiCultist and not EnemyArchetype.IceMephit and not EnemyArchetype.Banshee)
                {
                    _attackRange *= 1.16f;
                    _standOffDistance *= 1.14f;
                }
                _targetCenterHeight *= 1.24f;
                _hpBarWidth = MathF.Max(1.95f, _hpBarWidth * 1.32f);
                RespawnSeconds = 95.0f;
            }
        }

        _strafeSign = ((GetInstanceId() & 1UL) == 0UL) ? 1.0f : -1.0f;
        CurrentHealth = MaxHealth;
    }

    private void ApplySingleAffixStats(ChampionAffixKind affix)
    {
        switch (affix)
        {
            case ChampionAffixKind.Frostbound:
                MaxHealth = MathF.Round(MaxHealth * 1.22f);
                _coldMitigation = MathF.Min(0.65f, _coldMitigation + 0.22f);
                break;
            case ChampionAffixKind.BogIronPlated:
                MaxHealth = MathF.Round(MaxHealth * 1.28f);
                _physicalMitigation = MathF.Min(0.56f, _physicalMitigation + 0.15f);
                break;
            case ChampionAffixKind.Swiftstalker:
                MaxHealth = MathF.Round(MaxHealth * 1.16f);
                _moveSpeed *= 1.20f;
                _attackCooldown *= 0.86f;
                break;
            case ChampionAffixKind.Bloodthirsty:
                MaxHealth = MathF.Round(MaxHealth * 1.24f);
                _attackDamage = MathF.Round(_attackDamage * 1.14f);
                break;
            case ChampionAffixKind.Stormcharged:
                MaxHealth = MathF.Round(MaxHealth * 1.20f);
                _moveSpeed *= 1.12f;
                break;
        }
    }

    /// <summary>
    /// Computes a deterministic perimeter surround coordinate around <paramref name="heroPos"/> so packs of melee
    /// enemies spread around the hero into distinct flanking arcs instead of queuing single-file.
    /// </summary>
    public static Vector3 ComputeFlankApproachTarget(
        Vector3 heroPos,
        Vector3 selfPos,
        Vector3 heroFacingFlat,
        float desiredRingRadius,
        int slotIndex,
        int slotCount = 6)
    {
        int count = Math.Max(1, slotCount);
        int normalizedSlot = ((slotIndex % count) + count) % count;

        Vector3 baseDir = new(heroFacingFlat.X, 0f, heroFacingFlat.Z);
        float baseYaw = baseDir.LengthSquared() > 0.0001f
            ? MathF.Atan2(baseDir.X, baseDir.Z)
            : 0f;

        // Evenly space slots around 360° (with slight offset so slot 0 doesn't mirror strictly head-on if others take flanks)
        float slotAngle = baseYaw + ((normalizedSlot + 0.5f) * (MathF.Tau / count));
        Vector3 ringOffset = new(MathF.Sin(slotAngle) * desiredRingRadius, 0f, MathF.Cos(slotAngle) * desiredRingRadius);
        Vector3 slotTarget = new(heroPos.X + ringOffset.X, selfPos.Y, heroPos.Z + ringOffset.Z);

        float distToHero = FlatDistance(selfPos, heroPos);
        if (distToHero > desiredRingRadius * 3.0f)
        {
            // Far enemies charge toward the hero directly, then fan smoothly onto their flank slot as they close in.
            float farBlend = Mathf.Clamp(1.0f - ((distToHero - desiredRingRadius * 3.0f) / 10.0f), 0.25f, 1.0f);
            return heroPos.Lerp(slotTarget, farBlend);
        }

        return slotTarget;
    }

    /// <summary>
    /// Computes an inverse-distance horizontal repulsion vector pushing away from nearby allied monsters
    /// within <paramref name="personalRadius"/> to prevent overlapping pack stacking.
    /// </summary>
    public static Vector3 ComputePackSeparationVector(
        Vector3 selfPos,
        IReadOnlyList<Vector3> siblingPositions,
        float personalRadius = 1.85f)
    {
        if (siblingPositions.Count == 0 || personalRadius <= 0.05f)
        {
            return Vector3.Zero;
        }

        Vector3 accum = Vector3.Zero;
        float radiusSq = personalRadius * personalRadius;

        for (int i = 0; i < siblingPositions.Count; i++)
        {
            Vector3 diff = new(selfPos.X - siblingPositions[i].X, 0f, selfPos.Z - siblingPositions[i].Z);
            float dSq = diff.LengthSquared();
            if (dSq > 0.0001f && dSq < radiusSq)
            {
                float d = MathF.Sqrt(dSq);
                float weight = (personalRadius - d) / personalRadius;
                accum += (diff / d) * weight;
            }
        }

        float mag = accum.Length();
        if (mag > 1.35f)
        {
            accum = (accum / mag) * 1.35f;
        }
        return accum;
    }

    private void UpdatePackSeparationIfDue(float dt)
    {
        _separationRefreshTimer -= dt;
        if (_separationRefreshTimer > 0f || !IsInsideTree())
        {
            return;
        }

        _separationRefreshTimer = 0.14f;
        _nearbyAllyPositions.Clear();
        _nearestFrontlineAllyPos = null;
        _nearbyAggroCount = 1;

        if (GetTree() is not { } tree)
        {
            _cachedSeparationVec = Vector3.Zero;
            return;
        }

        float bestFrontlineDistSq = float.MaxValue;
        foreach (Node n in tree.GetNodesInGroup("damageable_enemies"))
        {
            if (n is EnemyAgent3D other && other != this && IsInstanceValid(other) && other.IsAlive &&
                other.Archetype != EnemyArchetype.TrainingDummy)
            {
                float dx = other.GlobalPosition.X - GlobalPosition.X;
                float dz = other.GlobalPosition.Z - GlobalPosition.Z;
                float dSq = (dx * dx) + (dz * dz);
                if (dSq <= 9.0f)
                {
                    _nearbyAllyPositions.Add(other.GlobalPosition);
                }

                if (other.IsAggroed && dSq <= 256.0f)
                {
                    _nearbyAggroCount++;
                    if (SquadTacticsService.GetRoleForArchetype(other.Archetype) != EnemyTacticalRole.ArtillerySupport &&
                        dSq < bestFrontlineDistSq)
                    {
                        bestFrontlineDistSq = dSq;
                        _nearestFrontlineAllyPos = other.GlobalPosition;
                    }
                }
            }
        }

        _cachedSeparationVec = ComputePackSeparationVector(GlobalPosition, _nearbyAllyPositions, 1.85f);
    }

    private Vector3 ComputeAiMovement(float dt)
    {
        PlayerController3D? player = PlayerController3D.Instance;
        bool hasValidPlayer = player is not null && IsInstanceValid(player) && player.IsAlive;

        if (!hasValidPlayer)
        {
            _isAggroed = false;
            ClearActiveTelegraph();
            if (Archetype == EnemyArchetype.VornaGateWarden || _isStrongholdBoss)
            {
                UpdateBossHud(engaged: false);
            }
            return ReturnToHome(dt);
        }

        Vector3 playerPos = player!.GlobalPosition;
        float distToPlayer = FlatDistance(GlobalPosition, playerPos);
        float distFromHome = FlatDistance(GlobalPosition, _homePosition);

        if (!_isAggroed && distToPlayer <= _aggroRadius)
        {
            _isAggroed = true;
            if (!HasMeta("challenge_dungeon_boss"))
            {
                SquadTacticsService.NotifyPackAlert(this);
            }
        }
        else if (_isAggroed && distFromHome > _leashRadius && distToPlayer > _aggroRadius * 0.75f)
        {
            _isAggroed = false;
            ClearActiveTelegraph();
            CurrentHealth = MaxHealth;
            UpdateHealthBarVisual();
            if (Archetype == EnemyArchetype.VornaGateWarden || _isStrongholdBoss)
            {
                UpdateBossHud(engaged: false);
            }
        }

        if (!_isAggroed)
        {
            _cachedSeparationVec = Vector3.Zero;
            CancelChoreographedAttack();
            return ReturnToHome(dt);
        }

        UpdatePackSeparationIfDue(dt);

        if (_isStrongholdBoss)
        {
            UpdateBossHud(engaged: true);
        }

        if (Archetype == EnemyArchetype.VornaGateWarden)
        {
            UpdateBossHud(engaged: true);
            if (_activeAttackStage == ChoreographedAttackStage.None && HandleVornaBossPhases(dt, player, distToPlayer))
            {
                FaceTarget(playerPos, dt);
                return Vector3.Zero;
            }
        }

        // If currently executing a choreographed windup, lunge/bull-charge, or recovery, drive that sequence!
        if (_activeAttackStage != ChoreographedAttackStage.None)
        {
            return StepChoreographedAttack(dt, player);
        }

        FaceTarget(playerPos, dt);

        Vector3 toPlayer = playerPos - GlobalPosition;
        toPlayer.Y = 0f;
        Vector3 dirToPlayer = toPlayer.LengthSquared() > 0.0001f ? toPlayer.Normalized() : Vector3.Forward;
        float speedScale = (_slowTimer > 0f ? 0.55f : 1.0f) * (_packRallyTimer > 0f ? 1.18f : 1.0f);

        bool isPriorityBoss = Archetype is EnemyArchetype.VornaGateWarden
            or EnemyArchetype.RimeSwornGeneral or EnemyArchetype.FrostGiant
            or EnemyArchetype.YoungWhiteDragon or EnemyArchetype.IceDevil
            or EnemyArchetype.AbominableYeti or EnemyArchetype.Remorhaz
            or EnemyArchetype.FrostTreant || IsRareMonster;

        // Squad Support & Token-Gated Attack Selection (prevents chaotic simultaneous stacking!)
        if (_attackTimer <= 0f)
        {
            // 1. Louhi Cultists prioritize warding injured frontline allies if one needs protection
            if (Archetype == EnemyArchetype.LouhiCultist &&
                _supportSpellCooldown <= 0f &&
                SquadTacticsService.FindMostInjuredAllyForWard(this) is { } injuredAlly &&
                SquadTacticsService.TryAcquireAttackToken(GetInstanceId(), isRanged: true, isPriorityBoss, _nearbyAggroCount))
            {
                _holdsAttackToken = true;
                StartFrostWardCast(injuredAlly);
                return Vector3.Zero;
            }

            // 2. Pack leaders, Bears & Generals periodically rally nearby packmates with a throttled howl/warcry
            if (_packRallyCooldown <= 0f &&
                _nearbyAggroCount >= 2 &&
                distToPlayer <= 13.5f &&
                (IsRareMonster || ChampionAffix != ChampionAffixKind.None ||
                 Archetype is EnemyArchetype.KontioBear or EnemyArchetype.RimeSwornGeneral
                     or EnemyArchetype.WinterWolf or EnemyArchetype.FrostGiant
                     or EnemyArchetype.RevenantKnight or EnemyArchetype.AbominableYeti
                     or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon
                     or EnemyArchetype.WerewolfBerserker) &&
                SquadTacticsService.TryTriggerSquadRally())
            {
                StartPackHowlRally(dirToPlayer);
                return Vector3.Zero;
            }

            bool canThrowBanditAxe = Archetype == EnemyArchetype.OutlawHighwayman && distToPlayer is >= 4.8f and <= 12.2f;
            bool canTriggerSpecialMidRange = CanStartMidRangeSpecial(distToPlayer) || canThrowBanditAxe;
            if (distToPlayer <= _attackRange || canTriggerSpecialMidRange)
            {
                bool wantsRanged = Archetype is EnemyArchetype.LouhiCultist or EnemyArchetype.IceMephit or EnemyArchetype.Banshee
                    || canThrowBanditAxe
                    || (Archetype is EnemyArchetype.FrostGiant or EnemyArchetype.FrostTreant
                        or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon && distToPlayer > _attackRange);
                if (SquadTacticsService.TryAcquireAttackToken(GetInstanceId(), wantsRanged, isPriorityBoss, _nearbyAggroCount))
                {
                    _holdsAttackToken = true;
                    StartNextChoreographedAttack(player, distToPlayer, dirToPlayer, forceBanditAxe: canThrowBanditAxe && distToPlayer > _attackRange);
                    return Vector3.Zero;
                }

                // Token busy: switch cleanly to tactical fallback instead of bumping blindly!
                _holdsAttackToken = false;
                if (Archetype == EnemyArchetype.VikingRaider)
                {
                    _shieldGuardTimer = MathF.Max(_shieldGuardTimer, 1.35f);
                }
                _attackTimer = 0.28f;
            }
        }

        EnemyTacticalRole role = SquadTacticsService.GetRoleForArchetype(Archetype);

        // RANGED FROST-WIZARDS (LouhiCultist): screen behind allied vanguards & weave when pressured!
        if (role == EnemyTacticalRole.ArtillerySupport)
        {
            if (distToPlayer < 4.8f)
            {
                Vector3 side = new Vector3(-dirToPlayer.Z, 0f, dirToPlayer.X) * (_strafeSign * 0.45f);
                Vector3 retreat = -dirToPlayer + side + (_cachedSeparationVec * 0.50f);
                return (retreat.LengthSquared() > 0.001f ? retreat.Normalized() : -dirToPlayer) * (_moveSpeed * 0.78f * speedScale);
            }
            Vector3 supportTarget = SquadTacticsService.ComputeTacticalSteerTarget(
                role, playerPos, GlobalPosition, player.FacingForwardFlat, _standOffDistance, _flankSlotIndex, _holdsAttackToken, _nearestFrontlineAllyPos);
            Vector3 toSupport = new(supportTarget.X - GlobalPosition.X, 0f, supportTarget.Z - GlobalPosition.Z);
            if (toSupport.Length() > 1.25f)
            {
                Vector3 step = toSupport.Normalized() + (_cachedSeparationVec * 0.48f);
                return (step.LengthSquared() > 0.001f ? step.Normalized() : toSupport.Normalized()) * (_moveSpeed * 0.72f * speedScale);
            }
            Vector3 weaveSide = new Vector3(-dirToPlayer.Z, 0f, dirToPlayer.X) * _strafeSign + (_cachedSeparationVec * 0.45f);
            return (weaveSide.LengthSquared() > 0.001f ? weaveSide.Normalized() : weaveSide) * (_moveSpeed * 0.36f * speedScale);
        }

        // PHYSICAL MELEE, FLANKERS & SKIRMISHERS: steer into role-specific tactical rings instead of single-file dogpiling!
        bool engageClose = _holdsAttackToken || isPriorityBoss || _nearbyAggroCount <= 2;
        if (engageClose && distToPlayer <= _standOffDistance)
        {
            Vector3 tangent = new Vector3(-dirToPlayer.Z, 0f, dirToPlayer.X) * _strafeSign;
            Vector3 pushBack = distToPlayer < (_standOffDistance * 0.76f)
                ? (-dirToPlayer * 0.50f)
                : Vector3.Zero;
            Vector3 holdMove = (tangent * 0.36f) + pushBack + (_cachedSeparationVec * 0.55f);
            return holdMove * (_moveSpeed * speedScale);
        }

        Vector3 tacticalTarget = SquadTacticsService.ComputeTacticalSteerTarget(
            role,
            playerPos,
            GlobalPosition,
            player.FacingForwardFlat,
            MathF.Max(1.85f, _standOffDistance),
            _flankSlotIndex,
            engageClose,
            _nearestFrontlineAllyPos);
        Vector3 toTactical = new(tacticalTarget.X - GlobalPosition.X, 0f, tacticalTarget.Z - GlobalPosition.Z);
        Vector3 steerDir = toTactical.LengthSquared() > 0.25f ? toTactical.Normalized() : Vector3.Zero;
        if (steerDir.LengthSquared() < 0.01f)
        {
            steerDir = new Vector3(-dirToPlayer.Z, 0f, dirToPlayer.X) * (_strafeSign * 0.42f);
        }

        Vector3 combinedChase = steerDir + (_cachedSeparationVec * 0.62f);
        return (combinedChase.LengthSquared() > 0.001f ? combinedChase.Normalized() : steerDir) * (_moveSpeed * (engageClose ? 1.0f : 0.86f) * speedScale);
    }

    private void UpdateObstacleAvoidanceAndUnstuck(
        float dt,
        Vector3 posBeforeMove,
        float desiredSpeed,
        Vector3 desiredMoveDir,
        bool canAvoidSteer)
    {
        if (!canAvoidSteer || desiredSpeed <= 0.6f)
        {
            _stuckTimer = MathF.Max(0f, _stuckTimer - dt * 2.5f);
            return;
        }

        float actualSpeed = dt > 0.0001f ? FlatDistance(GlobalPosition, posBeforeMove) / dt : desiredSpeed;
        bool blocked = IsOnWall() || actualSpeed < desiredSpeed * 0.35f;
        if (!blocked)
        {
            _stuckTimer = MathF.Max(0f, _stuckTimer - dt * 2.5f);
            return;
        }

        _stuckTimer += dt;
        Vector3 wallNorm = IsOnWall() ? GetWallNormal() : Vector3.Zero;
        wallNorm.Y = 0f;
        wallNorm = wallNorm.LengthSquared() >= 0.01f ? wallNorm.Normalized() : -desiredMoveDir;
        Vector3 tanA = new Vector3(-wallNorm.Z, 0f, wallNorm.X);
        Vector3 tanB = -tanA;

        if (_avoidSteerTimer <= 0.05f)
        {
            float dotA = tanA.Dot(desiredMoveDir);
            float dotB = tanB.Dot(desiredMoveDir);
            Vector3 bestTan = MathF.Abs(dotA - dotB) > 0.15f
                ? (dotA >= dotB ? tanA : tanB)
                : (_avoidSteerSign >= 0f ? tanA : tanB);
            _avoidTangent = (bestTan + wallNorm * 0.30f).Normalized();
            _avoidSteerTimer = 0.72f;
        }

        if (_stuckTimer >= 0.95f && _avoidFlipCooldown <= 0f)
        {
            _avoidSteerSign = -_avoidSteerSign;
            Vector3 flipTan = _avoidSteerSign >= 0f ? tanA : tanB;
            _avoidTangent = (flipTan * 0.85f + wallNorm * 0.52f).Normalized();
            _avoidSteerTimer = 1.05f;
            _avoidFlipCooldown = 1.10f;
        }

        float hardLimit = (_isStrongholdBoss || IsRareMonster || DropTier >= EnemyDropTier.EliteGeneral) ? 2.1f : 2.9f;
        if (_stuckTimer >= hardLimit && _hardUnstuckCooldown <= 0f)
        {
            bool stepped = TryStepFreeFromObstacle(desiredMoveDir);
            _stuckTimer = 0f;
            _avoidSteerTimer = 0f;
            _hardUnstuckCooldown = stepped ? 2.4f : 1.2f;
        }
    }

    private bool TryStepFreeFromObstacle(Vector3 desiredMoveDir)
    {
        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState is null)
        {
            return false;
        }

        PlayerController3D? player = PlayerController3D.Instance;
        bool hasLivingPlayer = _isAggroed && player is { IsAlive: true } && IsInstanceValid(player);
        Vector3 targetPoint = hasLivingPlayer ? player!.GlobalPosition : _homePosition;
        Vector3 toTarget = new Vector3(targetPoint.X - GlobalPosition.X, 0f, targetPoint.Z - GlobalPosition.Z);
        Vector3 baseDir = toTarget.LengthSquared() > 0.01f
            ? toTarget.Normalized()
            : (desiredMoveDir.LengthSquared() > 0.01f ? desiredMoveDir.Normalized() : Vector3.Back);

        float stepDist = MathF.Max(2.8f, BodyHitRadius * 2.35f);
        float minPlayerDist = MathF.Max(1.6f, _standOffDistance * 0.85f);
        float probeRadius = MathF.Max(0.45f, BodyHitRadius * 0.85f);
        float probeCenterYOffset = MathF.Max(0.9f, BodyHitRadius * 1.1f);
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = probeRadius },
            CollisionMask = 1u,
            Exclude = exclude
        };

        float[] candidateAngles = { 0.78f, -0.78f, 1.57f, -1.57f, 0f, MathF.PI };
        foreach (float angle in candidateAngles)
        {
            Vector3 dir = baseDir.Rotated(Vector3.Up, angle);
            Vector3 candXZ = GlobalPosition + dir * stepDist;
            if (hasLivingPlayer && FlatDistance(candXZ, player!.GlobalPosition) < minPlayerDist)
            {
                continue;
            }

            float cy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(candXZ.X, candXZ.Z) ?? GlobalPosition.Y;
            query.Transform = new Transform3D(Basis.Identity, new Vector3(candXZ.X, cy + probeCenterYOffset, candXZ.Z));
            if (spaceState.IntersectShape(query, 1).Count == 0)
            {
                GlobalPosition = new Vector3(candXZ.X, cy + 0.08f, candXZ.Z);
                if (CombatVfxFactory.HasGpu && GetParent() is Node parent)
                {
                    CombatVfxFactory.SpawnStepPuff(parent, new Vector3(candXZ.X, cy + 0.08f, candXZ.Z), MathF.Max(1.0f, BodyHitRadius * 1.4f));
                }
                return true;
            }
        }

        return false;
    }

    private Vector3 ReturnToHome(float dt)
    {
        if (Archetype == EnemyArchetype.VornaGateWarden)
        {
            Vector3 toBossHome = _homePosition - GlobalPosition;
            toBossHome.Y = 0f;
            if (toBossHome.Length() <= 0.6f)
            {
                return Vector3.Zero;
            }

            FaceTarget(_homePosition, dt);
            return toBossHome.Normalized() * (_moveSpeed * 0.85f);
        }

        float distFromHome = FlatDistance(GlobalPosition, _homePosition);
        if (distFromHome > MaxPatrolRadius + 2.0f)
        {
            Vector3 toHome = _homePosition - GlobalPosition;
            toHome.Y = 0f;
            FaceTarget(_homePosition, dt);
            return toHome.Normalized() * (_moveSpeed * 0.85f);
        }

        if (_patrolPauseTimer > 0f)
        {
            _patrolPauseTimer = Mathf.Max(0f, _patrolPauseTimer - dt);
            return Vector3.Zero;
        }

        _patrolTimer -= dt;
        if (_patrolTimer <= 0f)
        {
            float angle = Random.Shared.NextSingle() * Mathf.Tau;
            float radius = 1.6f + Random.Shared.NextSingle() * (MaxPatrolRadius - 1.6f);
            _patrolOffset = new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
            _patrolTimer = 4.5f + Random.Shared.NextSingle() * 3.5f;
        }

        Vector3 patrolTarget = _homePosition + _patrolOffset;
        Vector3 toPatrol = patrolTarget - GlobalPosition;
        toPatrol.Y = 0f;
        if (toPatrol.Length() <= 0.55f)
        {
            _patrolPauseTimer = 1.5f + Random.Shared.NextSingle() * 2.5f;
            _patrolTimer = 0f;
            return Vector3.Zero;
        }

        FaceTarget(patrolTarget, dt);
        return toPatrol.Normalized() * (_moveSpeed * 0.36f);
    }

    private void FaceTarget(Vector3 targetPos, float dt)
    {
        Vector3 lookDir = targetPos - GlobalPosition;
        lookDir.Y = 0f;
        if (lookDir.LengthSquared() < 0.0001f)
        {
            return;
        }

        float targetYaw = Mathf.Atan2(lookDir.X, lookDir.Z);
        Rotation = new Vector3(0f, Mathf.LerpAngle(Rotation.Y, targetYaw, Mathf.Clamp(10f * dt, 0f, 1f)), 0f);
    }

    private float ComputeOutgoingThreatMultiplier()
    {
        int playerLevel = GameSession.Instance?.ActiveCharacter?.Level ?? 1;
        int levelAdvantage = EnemyLevel - playerLevel;
        return levelAdvantage switch
        {
            <= 1 => 1.0f,
            2 => 1.18f,
            3 => 1.40f,
            4 => 1.70f,
            5 => 2.05f,
            _ => Mathf.Min(2.75f, 2.40f + ((levelAdvantage - 6) * 0.18f))
        };
    }

    private bool CanStartMidRangeSpecial(float distToPlayer)
    {
        if (Archetype == EnemyArchetype.VornaGateWarden)
        {
            int nextSlot = _comboSequenceStep % 4;
            return (nextSlot == 1 && distToPlayer is >= 3.2f and <= 11.5f) ||
                   (nextSlot == 2 && distToPlayer <= 14.0f);
        }

        if (Archetype == EnemyArchetype.RimeSwornGeneral)
        {
            int nextSlot = _comboSequenceStep % 3;
            return (nextSlot == 1 && distToPlayer is >= 3.5f and <= 11.0f) ||
                   (nextSlot == 2 && distToPlayer is >= 3.2f and <= 9.5f);
        }

        if (Archetype is EnemyArchetype.RabidTimberWolf or EnemyArchetype.AhmaWolverine)
        {
            return (_comboSequenceStep % 3 == 2) && distToPlayer is >= 3.0f and <= 6.5f;
        }

        if (Archetype == EnemyArchetype.VikingRaider)
        {
            return (_comboSequenceStep % 2 == 1) && distToPlayer is >= 2.8f and <= 5.2f;
        }

        if (Archetype == EnemyArchetype.DraugrBerserker ||
            (IsRareMonster && Archetype is not EnemyArchetype.LouhiCultist and not EnemyArchetype.IceMephit and not EnemyArchetype.Banshee))
        {
            return (_comboSequenceStep % 3 == 2) && distToPlayer is >= 3.4f and <= 9.5f;
        }

        if (Archetype == EnemyArchetype.WinterWolf)
        {
            return (_comboSequenceStep % 3 == 1) && distToPlayer is >= 2.2f and <= 6.4f;
        }

        if (Archetype is EnemyArchetype.FrostGiant or EnemyArchetype.FrostTreant)
        {
            return (_comboSequenceStep % 3 == 2) && distToPlayer is >= 5.5f and <= 14.5f;
        }

        if (Archetype is EnemyArchetype.AbominableYeti or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon)
        {
            return (_comboSequenceStep % 3 == 2) && distToPlayer is >= 4.2f and <= 13.0f;
        }

        if (Archetype == EnemyArchetype.Remorhaz)
        {
            return (_comboSequenceStep % 3 == 2) && distToPlayer is >= 4.5f and <= 11.5f;
        }

        if (Archetype == EnemyArchetype.WerewolfBerserker)
        {
            return (_comboSequenceStep % 3 == 2) && distToPlayer is >= 3.6f and <= 9.5f;
        }

        return false;
    }

    private void StartFrostWardCast(EnemyAgent3D wardTarget)
    {
        _supportWardTarget = wardTarget;
        Vector3 toAlly = wardTarget.GlobalPosition - GlobalPosition;
        toAlly.Y = 0f;
        _lockedAttackForward = toAlly.LengthSquared() > 0.001f ? toAlly.Normalized() : Vector3.Back;
        Rotation = new Vector3(0f, Mathf.Atan2(_lockedAttackForward.X, _lockedAttackForward.Z), 0f);
        _activeAttackKind = ChoreographedAttackKind.FrostWardChannel;
        _activeAttackStage = ChoreographedAttackStage.Windup;
        _attackStageDuration = 0.58f;
        _attackStageTimer = _attackStageDuration;
        if (_castChargeOrb is not null)
        {
            _castChargeOrb.Visible = true;
            _castChargeOrb.Scale = new Vector3(0.55f, 0.55f, 0.55f);
        }
        SpawnCircleAttackTelegraph(wardTarget.GlobalPosition, 1.85f, new Color(0.28f, 0.90f, 1.0f));
    }

    private void StartPackHowlRally(Vector3 dirToPlayer)
    {
        _packRallyCooldown = 14.0f;
        _lockedAttackForward = dirToPlayer.LengthSquared() > 0.0001f ? dirToPlayer.Normalized() : Vector3.Back;
        Rotation = new Vector3(0f, Mathf.Atan2(_lockedAttackForward.X, _lockedAttackForward.Z), 0f);
        _activeAttackKind = ChoreographedAttackKind.PackHowlRally;
        _activeAttackStage = ChoreographedAttackStage.Windup;
        _attackStageDuration = 0.62f;
        _attackStageTimer = _attackStageDuration;
        SpawnCircleAttackTelegraph(GlobalPosition, 4.2f, new Color(1.0f, 0.68f, 0.22f));
    }

    private void StartNextChoreographedAttack(
        PlayerController3D player,
        float distToPlayer,
        Vector3 dirToPlayer,
        bool forceBanditAxe = false)
    {
        bool leadTarget = forceBanditAxe ||
            Archetype is EnemyArchetype.LouhiCultist or EnemyArchetype.IceMephit or EnemyArchetype.Banshee
                or EnemyArchetype.RimeSwornGeneral or EnemyArchetype.VornaGateWarden or EnemyArchetype.FrostGiant
                or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon or EnemyArchetype.FrostTreant;
        _lockedAttackForward = leadTarget
            ? EnemyFrostProjectile3D.ComputePredictedInterceptDirection(
                GlobalPosition,
                player.GlobalPosition,
                player.Velocity,
                forceBanditAxe ? 14.5f : (Archetype == EnemyArchetype.FrostGiant ? 16.0f : 13.5f),
                maxLeadTimeSeconds: 0.75f,
                leadBlend: 0.68f)
            : (dirToPlayer.LengthSquared() > 0.0001f ? dirToPlayer.Normalized() : Vector3.Back);
        Rotation = new Vector3(0f, Mathf.Atan2(_lockedAttackForward.X, _lockedAttackForward.Z), 0f);
        _motionHitDelivered = false;
        _strafeSign = -_strafeSign;

        ChoreographedAttackKind chosen;
        if (forceBanditAxe)
        {
            chosen = ChoreographedAttackKind.BanditThrowingAxe;
        }
        else if (Archetype is EnemyArchetype.LouhiCultist or EnemyArchetype.IceMephit)
        {
            chosen = ChoreographedAttackKind.RangedFrostCast;
        }
        else if (Archetype == EnemyArchetype.Banshee)
        {
            chosen = (distToPlayer <= 5.2f || _comboSequenceStep % 3 == 2)
                ? ChoreographedAttackKind.BansheeWailBurst
                : ChoreographedAttackKind.RangedFrostCast;
        }
        else if (Archetype == EnemyArchetype.WinterWolf)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.SavagePounceBite,
                1 => ChoreographedAttackKind.FrostBreathCone,
                _ => ChoreographedAttackKind.WolverineFlankDash
            };
        }
        else if (Archetype == EnemyArchetype.Owlbear)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.CrushingMaulSlam,
                _ => ChoreographedAttackKind.BearGroundTremor
            };
        }
        else if (Archetype == EnemyArchetype.FrostTroll)
        {
            chosen = (_comboSequenceStep % 2 == 1)
                ? ChoreographedAttackKind.CrushingMaulSlam
                : ChoreographedAttackKind.MeleeSlashArc;
        }
        else if (Archetype == EnemyArchetype.FrostGiant)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.CrushingMaulSlam,
                _ => ChoreographedAttackKind.BoulderThrowLob
            };
        }
        else if (Archetype == EnemyArchetype.WerewolfBerserker)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.SavagePounceBite,
                1 => ChoreographedAttackKind.MeleeSlashArc,
                _ => ChoreographedAttackKind.WolverineFlankDash
            };
        }
        else if (Archetype == EnemyArchetype.BarrowWight)
        {
            chosen = (_comboSequenceStep % 3 == 2)
                ? ChoreographedAttackKind.BansheeWailBurst
                : ChoreographedAttackKind.MeleeSlashArc;
        }
        else if (Archetype == EnemyArchetype.RevenantKnight)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.ShieldBashAdvance,
                _ => ChoreographedAttackKind.CrushingMaulSlam
            };
        }
        else if (Archetype == EnemyArchetype.AbominableYeti)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.CrushingMaulSlam,
                1 => ChoreographedAttackKind.FrostBreathCone,
                _ => ChoreographedAttackKind.BearGroundTremor
            };
        }
        else if (Archetype == EnemyArchetype.FrostTreant)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.CrushingMaulSlam,
                1 => ChoreographedAttackKind.BearGroundTremor,
                _ => ChoreographedAttackKind.BoulderThrowLob
            };
        }
        else if (Archetype == EnemyArchetype.IceDevil)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.FrostBreathCone,
                _ => ChoreographedAttackKind.RangedFrostCast
            };
        }
        else if (Archetype == EnemyArchetype.Remorhaz)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.SavagePounceBite,
                1 => ChoreographedAttackKind.BearGroundTremor,
                _ => ChoreographedAttackKind.BullChargeRush
            };
        }
        else if (Archetype == EnemyArchetype.YoungWhiteDragon)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.CrushingMaulSlam,
                1 => ChoreographedAttackKind.FrostBreathCone,
                _ => ChoreographedAttackKind.RangedFrostCast
            };
        }
        else if (Archetype is EnemyArchetype.RabidTimberWolf or EnemyArchetype.AhmaWolverine)
        {
            if (IsRareMonster && _comboSequenceStep % 4 == 3)
            {
                chosen = ChoreographedAttackKind.BullChargeRush;
            }
            else if (_comboSequenceStep % 3 == 2)
            {
                chosen = ChoreographedAttackKind.WolverineFlankDash;
            }
            else
            {
                chosen = ChoreographedAttackKind.SavagePounceBite;
            }
        }
        else if (Archetype == EnemyArchetype.KontioBear)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.CrushingMaulSlam,
                _ => ChoreographedAttackKind.BearGroundTremor
            };
        }
        else if (Archetype == EnemyArchetype.VikingRaider)
        {
            chosen = (_comboSequenceStep % 2 == 1)
                ? ChoreographedAttackKind.ShieldBashAdvance
                : ChoreographedAttackKind.MeleeSlashArc;
        }
        else if (Archetype == EnemyArchetype.OutlawHighwayman)
        {
            chosen = (_comboSequenceStep % 2 == 1 && distToPlayer >= 4.2f)
                ? ChoreographedAttackKind.BanditThrowingAxe
                : ChoreographedAttackKind.MeleeSlashArc;
        }
        else if (Archetype == EnemyArchetype.VornaGateWarden)
        {
            chosen = (_comboSequenceStep % 4) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.BullChargeRush,
                2 => ChoreographedAttackKind.FrostLanceVolley,
                _ => ChoreographedAttackKind.CrushingMaulSlam
            };
        }
        else if (Archetype == EnemyArchetype.RimeSwornGeneral)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.FrostLanceVolley,
                _ => ChoreographedAttackKind.BullChargeRush
            };
        }
        else if (Archetype == EnemyArchetype.DraugrBerserker)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.CrushingMaulSlam,
                _ => ChoreographedAttackKind.BullChargeRush
            };
        }
        else if (IsRareMonster)
        {
            chosen = (_comboSequenceStep % 3) switch
            {
                0 => ChoreographedAttackKind.MeleeSlashArc,
                1 => ChoreographedAttackKind.CrushingMaulSlam,
                _ => ChoreographedAttackKind.BullChargeRush
            };
        }
        else
        {
            chosen = ChoreographedAttackKind.MeleeSlashArc;
        }

        _comboSequenceStep++;
        _activeAttackKind = chosen;
        _activeAttackStage = ChoreographedAttackStage.Windup;

        float rareScale = IsRareMonster ? 1.18f : 1.0f;
        switch (chosen)
        {
            case ChoreographedAttackKind.RangedFrostCast:
                _attackStageDuration = 0.54f;
                _committedReach = _attackRange;
                if (_castChargeOrb is not null)
                {
                    _castChargeOrb.Visible = true;
                    _castChargeOrb.Scale = new Vector3(0.45f, 0.45f, 0.45f);
                }
                break;

            case ChoreographedAttackKind.SavagePounceBite:
                _attackStageDuration = 0.40f;
                _committedReach = 3.5f * rareScale;
                _committedHalfArcRad = Mathf.DegToRad(42f);
                SpawnLaneAttackTelegraph(1.15f * rareScale, _committedReach + 0.6f, new Color(1.0f, 0.42f, 0.18f));
                break;

            case ChoreographedAttackKind.CrushingMaulSlam:
                _attackStageDuration = Archetype == EnemyArchetype.VornaGateWarden ? 0.72f : 0.62f;
                float slamOffset = Archetype == EnemyArchetype.VornaGateWarden ? 2.5f : 1.85f;
                _committedReach = (Archetype == EnemyArchetype.VornaGateWarden ? 3.85f : 2.85f) * rareScale;
                _committedImpactCenter = GlobalPosition + (_lockedAttackForward * slamOffset);
                if (LaplandWorldBuilder.Instance is { } w)
                {
                    _committedImpactCenter.Y = w.SampleLaplandHeight(_committedImpactCenter.X, _committedImpactCenter.Z) + 0.08f;
                }
                SpawnCircleAttackTelegraph(_committedImpactCenter, _committedReach, new Color(1.0f, 0.38f, 0.14f));
                break;

            case ChoreographedAttackKind.BullChargeRush:
                _attackStageDuration = 0.68f;
                float laneWidth = Archetype == EnemyArchetype.VornaGateWarden ? 2.6f : 1.95f;
                float laneLen = Archetype == EnemyArchetype.VornaGateWarden ? 9.6f : 8.2f;
                _committedReach = laneWidth * 0.58f;
                Color rushHue = Archetype is EnemyArchetype.VornaGateWarden or EnemyArchetype.RimeSwornGeneral
                    ? new Color(0.28f, 0.86f, 1.0f)
                    : new Color(1.0f, 0.30f, 0.18f);
                SpawnLaneAttackTelegraph(laneWidth, laneLen, rushHue);
                break;

            case ChoreographedAttackKind.FrostLanceVolley:
                _attackStageDuration = 0.64f;
                _committedReach = 14.0f;
                SpawnSectorAttackTelegraph(6.8f, Mathf.DegToRad(95f), new Color(0.28f, 0.88f, 1.0f));
                break;

            case ChoreographedAttackKind.BanditThrowingAxe:
                _attackStageDuration = 0.50f;
                _committedReach = 14.0f;
                SpawnLaneAttackTelegraph(1.1f, 11.5f, new Color(1.0f, 0.52f, 0.18f));
                break;

            case ChoreographedAttackKind.ShieldBashAdvance:
                _attackStageDuration = 0.54f;
                _committedReach = 1.65f;
                _shieldGuardTimer = 0.90f;
                SpawnLaneAttackTelegraph(1.6f, 4.4f, new Color(0.95f, 0.76f, 0.28f));
                break;

            case ChoreographedAttackKind.WolverineFlankDash:
                _attackStageDuration = 0.26f;
                _committedReach = 3.2f;
                break;

            case ChoreographedAttackKind.BearGroundTremor:
                _attackStageDuration = 0.72f;
                _committedReach = 4.25f * rareScale;
                _committedImpactCenter = GlobalPosition;
                SpawnCircleAttackTelegraph(_committedImpactCenter, _committedReach, new Color(1.0f, 0.34f, 0.14f));
                break;

            case ChoreographedAttackKind.FrostBreathCone:
                _attackStageDuration = 0.62f;
                _committedReach = 6.8f * rareScale;
                _committedHalfArcRad = Mathf.DegToRad(34f);
                SpawnSectorAttackTelegraph(_committedReach, _committedHalfArcRad * 2f, new Color(0.28f, 0.90f, 1.0f));
                break;

            case ChoreographedAttackKind.BansheeWailBurst:
                _attackStageDuration = 0.68f;
                _committedReach = 5.2f * rareScale;
                _committedImpactCenter = GlobalPosition;
                if (_castChargeOrb is not null)
                {
                    _castChargeOrb.Visible = true;
                    _castChargeOrb.Scale = new Vector3(0.55f, 0.55f, 0.55f);
                }
                SpawnCircleAttackTelegraph(_committedImpactCenter, _committedReach, new Color(0.62f, 0.48f, 1.0f));
                break;

            case ChoreographedAttackKind.BoulderThrowLob:
                _attackStageDuration = 0.68f;
                _committedReach = 15.5f;
                SpawnLaneAttackTelegraph(1.85f, 13.5f, new Color(0.95f, 0.58f, 0.24f));
                break;

            default: // MeleeSlashArc
                _attackStageDuration = Archetype switch
                {
                    EnemyArchetype.VornaGateWarden => _bossStage >= 2 ? 0.32f : 0.42f,
                    EnemyArchetype.FrostGiant or EnemyArchetype.YoungWhiteDragon or EnemyArchetype.FrostTreant
                        or EnemyArchetype.AbominableYeti or EnemyArchetype.Remorhaz => 0.58f,
                    EnemyArchetype.RimeSwornGeneral or EnemyArchetype.DraugrBerserker or EnemyArchetype.FrostTroll
                        or EnemyArchetype.IceDevil or EnemyArchetype.RevenantKnight => 0.50f,
                    _ => 0.44f
                };
                _committedReach = (_attackRange + 0.55f) * (IsRareMonster ? 1.08f : 1.0f);
                _committedHalfArcRad = Mathf.DegToRad(Archetype is EnemyArchetype.VornaGateWarden or EnemyArchetype.FrostGiant
                    or EnemyArchetype.YoungWhiteDragon or EnemyArchetype.FrostTreant
                    or EnemyArchetype.AbominableYeti or EnemyArchetype.Remorhaz ? 64f : 54f);
                Color arcHue = Archetype is EnemyArchetype.RimeSwornGeneral or EnemyArchetype.VornaGateWarden
                    or EnemyArchetype.FrostGiant or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon
                    or EnemyArchetype.RevenantKnight or EnemyArchetype.BarrowWight or EnemyArchetype.AbominableYeti
                    ? new Color(0.32f, 0.86f, 1.0f)
                    : new Color(1.0f, 0.36f, 0.18f);
                SpawnSectorAttackTelegraph(_committedReach, _committedHalfArcRad * 2f, arcHue);
                break;
        }

        if (Archetype == EnemyArchetype.VornaGateWarden && _bossStage >= 2)
        {
            _attackStageDuration *= 0.78f;
        }
        _attackStageTimer = _attackStageDuration;
    }

    private Vector3 StepChoreographedAttack(float dt, PlayerController3D player)
    {
        _attackStageTimer -= dt;

        if (_activeAttackStage == ChoreographedAttackStage.Windup)
        {
            // Ranged wizards lead-predict strafing targets during the first 62% of their cast windup, then lock aim so sidestepping stays dodgeable!
            if (_activeAttackKind == ChoreographedAttackKind.RangedFrostCast &&
                _attackStageTimer > _attackStageDuration * 0.38f)
            {
                Vector3 leadDir = EnemyFrostProjectile3D.ComputePredictedInterceptDirection(
                    GlobalPosition,
                    player.GlobalPosition,
                    player.Velocity,
                    13.5f,
                    maxLeadTimeSeconds: 0.90f,
                    leadBlend: 0.74f);
                if (leadDir.LengthSquared() > 0.001f)
                {
                    _lockedAttackForward = leadDir;
                    FaceTarget(GlobalPosition + (leadDir * 6.0f), dt * 1.4f);
                }
                if (_castChargeOrb is not null)
                {
                    float p = 1.0f - (_attackStageTimer / MathF.Max(0.05f, _attackStageDuration));
                    float s = Mathf.Lerp(0.45f, 1.55f, p);
                    _castChargeOrb.Scale = new Vector3(s, s, s);
                }
            }

            UpdateAttackTelegraphPulse();

            if (_attackStageTimer <= 0f)
            {
                ClearAttackTelegraph();
                if (_castChargeOrb is not null)
                {
                    _castChargeOrb.Visible = false;
                    _castChargeOrb.Scale = Vector3.One;
                }
                ExecuteChoreographedWindupRelease(player);
            }

            return Vector3.Zero;
        }

        if (_activeAttackStage == ChoreographedAttackStage.ActiveMotion)
        {
            if (_activeAttackKind == ChoreographedAttackKind.WolverineFlankDash)
            {
                Vector3 perp = new(-_lockedAttackForward.Z, 0f, _lockedAttackForward.X);
                Vector3 dashDir = ((_lockedAttackForward * 0.58f) + (perp * (_strafeSign * 0.82f))).Normalized();
                if (_attackStageTimer <= 0f)
                {
                    _activeAttackStage = ChoreographedAttackStage.Recovery;
                    _attackStageDuration = 0.12f;
                    _attackStageTimer = _attackStageDuration;
                    return Vector3.Zero;
                }
                return dashDir * 13.8f;
            }

            float moveSpeed = _activeAttackKind switch
            {
                ChoreographedAttackKind.BullChargeRush => 15.0f,
                ChoreographedAttackKind.ShieldBashAdvance => 11.8f,
                _ => 13.2f
            };
            float hitWidth = _activeAttackKind == ChoreographedAttackKind.BullChargeRush
                ? _committedReach + 0.55f
                : (_activeAttackKind == ChoreographedAttackKind.ShieldBashAdvance ? 1.55f : 1.35f);

            if (!_motionHitDelivered && player.IsAlive)
            {
                float distToHero = FlatDistance(GlobalPosition + (_lockedAttackForward * 0.9f), player.GlobalPosition);
                if (distToHero <= hitWidth)
                {
                    _motionHitDelivered = true;
                    float dmgMult = _activeAttackKind == ChoreographedAttackKind.BullChargeRush
                        ? 1.28f
                        : (_activeAttackKind == ChoreographedAttackKind.ShieldBashAdvance ? 1.15f : 1.05f);
                    float kb = _activeAttackKind == ChoreographedAttackKind.BullChargeRush
                        ? 7.5f
                        : (_activeAttackKind == ChoreographedAttackKind.ShieldBashAdvance ? 5.8f : 2.8f);
                    string moveTitle = _activeAttackKind switch
                    {
                        ChoreographedAttackKind.BullChargeRush => Archetype == EnemyArchetype.VornaGateWarden ? "Iron-Antler Stampede" : "Fell Bull-Charge",
                        ChoreographedAttackKind.ShieldBashAdvance => "Viking Shield-Bash",
                        _ => "Savage Lunge Bite"
                    };
                    ApplyConfiguredHitToPlayer(player, dmgMult, kb, moveTitle);
                }
            }

            if (_attackStageTimer <= 0f)
            {
                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = _activeAttackKind == ChoreographedAttackKind.BullChargeRush ? 0.52f : 0.24f;
                _attackStageTimer = _attackStageDuration;
                return Vector3.Zero;
            }

            return _lockedAttackForward * moveSpeed;
        }

        // Recovery stage — brief punishable opening after a big swing or charge!
        if (_attackStageTimer <= 0f)
        {
            bool fastFollowUp = _activeAttackKind == ChoreographedAttackKind.WolverineFlankDash;
            SquadTacticsService.ReleaseAttackToken(GetInstanceId());
            _holdsAttackToken = false;
            _activeAttackStage = ChoreographedAttackStage.None;
            _activeAttackKind = ChoreographedAttackKind.None;
            float rallyCdScale = _packRallyTimer > 0f ? 0.82f : 1.0f;
            _attackTimer = fastFollowUp ? 0.25f : (_attackCooldown * rallyCdScale);
        }

        return Vector3.Zero;
    }

    private void ExecuteChoreographedWindupRelease(PlayerController3D player)
    {
        Node vfxParent = GetParent() ?? this;
        _swingAnimTimer = 0.30f;

        switch (_activeAttackKind)
        {
            case ChoreographedAttackKind.RangedFrostCast:
            {
                var (element, slowSecs, defaultAtkName) = ResolveDamageTraits();
                float rawDmg = _attackDamage * ComputeOutgoingThreatMultiplier();
                Vector3 muzzlePos = GlobalPosition + new Vector3(0f, 1.32f, 0f) + (_lockedAttackForward * 0.85f);
                Color boltHue = Archetype == EnemyArchetype.Banshee
                    ? new Color(0.68f, 0.54f, 1.0f)
                    : element == DamageElement.Lightning
                        ? new Color(0.58f, 0.82f, 1.0f)
                        : new Color(0.32f, 0.90f, 1.0f);

                bool spreadFan = IsRareMonster || ChampionAffix != ChampionAffixKind.None;
                float[] angles = spreadFan ? new[] { -0.24f, 0f, 0.24f } : new[] { 0f };
                foreach (float ang in angles)
                {
                    Vector3 shotDir = RotateFlat(_lockedAttackForward, ang);
                    EnemyFrostProjectile3D.Spawn(
                        vfxParent,
                        muzzlePos,
                        shotDir,
                        speed: Archetype == EnemyArchetype.IceMephit ? 14.2f : 13.5f,
                        maxRange: 22.5f,
                        rawDamage: spreadFan ? rawDmg * 0.82f : rawDmg,
                        element: element,
                        slowSeconds: MathF.Max(0.85f, slowSecs),
                        knockbackForce: 1.6f,
                        attacker: this,
                        attackName: defaultAtkName,
                        customColor: boltHue);
                }

                NordicAudioService.Play(NordicSfxKind.ArcaneZap, 0.72f);
                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.22f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.FrostLanceVolley:
            {
                float rawDmg = _attackDamage * 0.92f * ComputeOutgoingThreatMultiplier();
                Vector3 muzzlePos = GlobalPosition + new Vector3(0f, _targetCenterHeight, 0f) + (_lockedAttackForward * 0.95f);
                int count = Archetype == EnemyArchetype.VornaGateWarden ? 7 : 5;
                float totalSpread = Mathf.DegToRad(Archetype == EnemyArchetype.VornaGateWarden ? 102f : 72f);

                for (int i = 0; i < count; i++)
                {
                    float frac = count == 1 ? 0.5f : i / (float)(count - 1);
                    float ang = Mathf.Lerp(-totalSpread * 0.5f, totalSpread * 0.5f, frac);
                    Vector3 shotDir = RotateFlat(_lockedAttackForward, ang);
                    EnemyFrostProjectile3D.Spawn(
                        vfxParent,
                        muzzlePos,
                        shotDir,
                        speed: 12.6f,
                        maxRange: 24.0f,
                        rawDamage: rawDmg,
                        element: DamageElement.Cold,
                        slowSeconds: 1.4f,
                        knockbackForce: 2.5f,
                        attacker: this,
                        attackName: Archetype == EnemyArchetype.VornaGateWarden ? "Warden Permafrost Lance" : "Rime-Sworn Ice Lance",
                        customColor: new Color(0.28f, 0.88f, 1.0f));
                }

                NordicAudioService.Play(NordicSfxKind.FrostWind, 0.88f);
                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.38f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.BanditThrowingAxe:
            {
                float rawDmg = _attackDamage * 0.88f * ComputeOutgoingThreatMultiplier();
                Vector3 muzzlePos = GlobalPosition + new Vector3(0f, 1.32f, 0f) + (_lockedAttackForward * 0.85f);
                EnemyFrostProjectile3D.Spawn(
                    vfxParent,
                    muzzlePos,
                    _lockedAttackForward,
                    speed: 14.5f,
                    maxRange: 19.0f,
                    rawDamage: rawDmg,
                    element: DamageElement.Physical,
                    slowSeconds: 0f,
                    knockbackForce: 2.2f,
                    attacker: this,
                    attackName: "Bandit Throwing-Axe",
                    isThrowingAxe: true);

                NordicAudioService.Play(NordicSfxKind.MeleeSwing, 0.72f);
                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.28f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.ShieldBashAdvance:
            {
                NordicAudioService.Play(NordicSfxKind.HeavySlam, 0.78f);
                _activeAttackStage = ChoreographedAttackStage.ActiveMotion;
                _attackStageDuration = 0.28f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.WolverineFlankDash:
            {
                _activeAttackStage = ChoreographedAttackStage.ActiveMotion;
                _attackStageDuration = 0.26f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.BearGroundTremor:
            {
                NordicAudioService.Play(NordicSfxKind.HeavySlam, 0.96f);
                CombatVfxFactory.SpawnShockwave(
                    vfxParent,
                    GlobalPosition,
                    _committedReach,
                    new Color(1.0f, 0.38f, 0.16f),
                    new Color(0.95f, 0.82f, 0.54f),
                    0.42f,
                    14);
                if (player.IsAlive && FlatDistance(player.GlobalPosition, GlobalPosition) <= _committedReach)
                {
                    string tremorTitle = Archetype switch
                    {
                        EnemyArchetype.Owlbear => "Owlbear Screech-Slam",
                        EnemyArchetype.AbominableYeti => "Yeti Avalanche-Slam",
                        EnemyArchetype.FrostTreant => "Treant Root-Quake",
                        EnemyArchetype.Remorhaz => "Remorhaz Magma-Burst",
                        _ => "Kontio Earth-Tremor"
                    };
                    ApplyConfiguredHitToPlayer(player, 1.35f, 6.8f, tremorTitle);
                }
                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.48f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.FrostBreathCone:
            {
                NordicAudioService.Play(NordicSfxKind.FrostWind, 0.92f);
                CombatVfxFactory.SpawnMeleeCleaveArc(
                    vfxParent,
                    GlobalPosition,
                    _lockedAttackForward,
                    radius: _committedReach,
                    arcRadians: _committedHalfArcRad * 2.0f,
                    slashColor: new Color(0.36f, 0.92f, 1.0f),
                    duration: 0.34f);

                if (player.IsAlive)
                {
                    Vector3 toHero = player.GlobalPosition - GlobalPosition;
                    toHero.Y = 0f;
                    float dist = toHero.Length();
                    if (dist <= _committedReach)
                    {
                        float dot = dist < 0.35f ? 1.0f : toHero.Normalized().Dot(_lockedAttackForward);
                        if (dist <= 1.05f || dot >= MathF.Cos(_committedHalfArcRad + 0.12f))
                        {
                            float rawDmg = _attackDamage * 1.25f * ComputeOutgoingThreatMultiplier();
                            player.ApplyDamage(new DamageInfo(
                                RawDamage: rawDmg,
                                Element: DamageElement.Cold,
                                IsCritical: false,
                                HitOrigin: GlobalPosition,
                                KnockbackForce: 2.8f,
                                SlowDurationSeconds: 1.5f,
                                Attacker: this,
                                AttackName: "Winter Wolf Cold Breath",
                                AttackerLevel: EnemyLevel));
                        }
                    }
                }

                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.36f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.BansheeWailBurst:
            {
                NordicAudioService.Play(NordicSfxKind.ArcaneZap, 0.95f);
                CombatVfxFactory.SpawnShockwave(
                    vfxParent,
                    GlobalPosition,
                    _committedReach,
                    new Color(0.64f, 0.46f, 1.0f),
                    new Color(0.72f, 0.92f, 1.0f),
                    0.46f,
                    14);

                if (player.IsAlive && FlatDistance(player.GlobalPosition, GlobalPosition) <= _committedReach)
                {
                    float rawDmg = _attackDamage * 1.38f * ComputeOutgoingThreatMultiplier();
                    player.ApplyDamage(new DamageInfo(
                        RawDamage: rawDmg,
                        Element: DamageElement.Cold,
                        IsCritical: false,
                        HitOrigin: GlobalPosition,
                        KnockbackForce: 5.5f,
                        SlowDurationSeconds: 1.8f,
                        Attacker: this,
                        AttackName: "Banshee Horrifying Wail",
                        AttackerLevel: EnemyLevel));
                }

                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.44f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.BoulderThrowLob:
            {
                NordicAudioService.Play(NordicSfxKind.HeavySlam, 0.88f);
                float rawDmg = _attackDamage * 1.18f * ComputeOutgoingThreatMultiplier();
                Vector3 muzzlePos = GlobalPosition + new Vector3(0f, 2.25f, 0f) + (_lockedAttackForward * 1.15f);
                EnemyFrostProjectile3D.Spawn(
                    vfxParent,
                    muzzlePos,
                    _lockedAttackForward,
                    speed: 16.0f,
                    maxRange: 21.0f,
                    rawDamage: rawDmg,
                    element: DamageElement.Physical,
                    slowSeconds: 0.4f,
                    knockbackForce: 4.8f,
                    attacker: this,
                    attackName: "Jotunn Boulder Toss",
                    customColor: new Color(0.68f, 0.72f, 0.78f),
                    isThrowingAxe: true);

                CombatVfxFactory.SpawnShockwave(
                    vfxParent,
                    GlobalPosition + (_lockedAttackForward * 1.25f),
                    2.6f,
                    new Color(0.75f, 0.82f, 0.92f),
                    new Color(0.95f, 0.82f, 0.56f),
                    0.30f,
                    8);

                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.46f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.PackHowlRally:
            {
                NordicAudioService.Play(NordicSfxKind.WarHornAmbush, 0.72f);
                CombatVfxFactory.SpawnShockwave(
                    vfxParent,
                    GlobalPosition,
                    5.5f,
                    new Color(1.0f, 0.70f, 0.24f),
                    new Color(1.0f, 0.90f, 0.56f),
                    0.38f,
                    10);
                ApplyPackRallyBuff(4.5f);
                if (GetTree() is { } t)
                {
                    foreach (Node n in t.GetNodesInGroup("damageable_enemies"))
                    {
                        if (n is EnemyAgent3D ally && ally != this && IsInstanceValid(ally) && ally.IsAlive &&
                            ally.Archetype != EnemyArchetype.TrainingDummy && FlatDistance(ally.GlobalPosition, GlobalPosition) <= 18.0f)
                        {
                            ally.AlertFromSquad(this);
                            ally.ApplyPackRallyBuff(4.5f);
                        }
                    }
                }
                FloatingText3D.SpawnStatusCallout(
                    vfxParent,
                    TargetCenterGlobal + new Vector3(0f, 1.0f, 0f),
                    Archetype is EnemyArchetype.RabidTimberWolf or EnemyArchetype.AhmaWolverine ? "★ PACK HOWL!" : "★ FELL WARCRY!",
                    new Color(1.0f, 0.78f, 0.28f));

                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.28f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.FrostWardChannel:
            {
                _supportSpellCooldown = 7.5f;
                if (_supportWardTarget is not null && IsInstanceValid(_supportWardTarget) && _supportWardTarget.IsAlive)
                {
                    _supportWardTarget.ApplyFrostWard(5.5f);
                    CombatVfxFactory.SpawnShockwave(
                        vfxParent,
                        _supportWardTarget.GlobalPosition,
                        2.1f,
                        new Color(0.28f, 0.90f, 1.0f),
                        new Color(0.84f, 0.98f, 1.0f),
                        0.32f,
                        8);
                    FloatingText3D.SpawnStatusCallout(
                        vfxParent,
                        _supportWardTarget.TargetCenterGlobal + new Vector3(0f, 0.95f, 0f),
                        "✦ RUNE WARD",
                        new Color(0.45f, 0.94f, 1.0f));
                }
                _supportWardTarget = null;
                NordicAudioService.Play(NordicSfxKind.ArcaneZap, 0.65f);
                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.26f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.SavagePounceBite:
            {
                NordicAudioService.Play(NordicSfxKind.MeleeSwing, 0.72f);
                CombatVfxFactory.SpawnMeleeCleaveArc(
                    vfxParent,
                    GlobalPosition + (_lockedAttackForward * 0.65f),
                    _lockedAttackForward,
                    radius: 1.85f,
                    arcRadians: Mathf.DegToRad(85f),
                    slashColor: new Color(1.0f, 0.48f, 0.22f),
                    duration: 0.22f);

                _activeAttackStage = ChoreographedAttackStage.ActiveMotion;
                _attackStageDuration = 0.22f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.BullChargeRush:
            {
                NordicAudioService.Play(NordicSfxKind.WarHornAmbush, 0.68f);
                CombatVfxFactory.SpawnShockwave(
                    vfxParent,
                    GlobalPosition,
                    2.4f,
                    new Color(1.0f, 0.44f, 0.20f),
                    new Color(0.95f, 0.82f, 0.55f),
                    0.26f,
                    8);

                _activeAttackStage = ChoreographedAttackStage.ActiveMotion;
                _attackStageDuration = Archetype == EnemyArchetype.VornaGateWarden ? 0.56f : 0.48f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            case ChoreographedAttackKind.CrushingMaulSlam:
            {
                NordicAudioService.Play(NordicSfxKind.HeavySlam, 0.90f);
                Color ringCol = Archetype == EnemyArchetype.VornaGateWarden
                    ? new Color(0.34f, 0.88f, 1.0f)
                    : new Color(1.0f, 0.44f, 0.18f);
                CombatVfxFactory.SpawnShockwave(
                    vfxParent,
                    _committedImpactCenter,
                    _committedReach,
                    ringCol,
                    new Color(1.0f, 0.86f, 0.62f),
                    0.36f,
                    12);

                if (player.IsAlive && FlatDistance(player.GlobalPosition, _committedImpactCenter) <= _committedReach)
                {
                    float kb = Archetype == EnemyArchetype.VornaGateWarden ? 8.5f : 5.2f;
                    ApplyConfiguredHitToPlayer(player, 1.32f, kb, $"{DisplayName} Crushing Slam");
                }

                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.42f;
                _attackStageTimer = _attackStageDuration;
                return;
            }

            default: // MeleeSlashArc — visible 3D crescent slash + real cone/distance check so stepping back or dodging whiffs!
            {
                NordicAudioService.Play(NordicSfxKind.MeleeSwing, 0.78f);
                Color slashHue = Archetype is EnemyArchetype.RimeSwornGeneral or EnemyArchetype.VornaGateWarden
                    ? new Color(0.34f, 0.90f, 1.0f)
                    : new Color(1.0f, 0.42f, 0.20f);

                CombatVfxFactory.SpawnMeleeCleaveArc(
                    vfxParent,
                    GlobalPosition,
                    _lockedAttackForward,
                    radius: _committedReach,
                    arcRadians: _committedHalfArcRad * 2.0f,
                    slashColor: slashHue,
                    duration: 0.25f);

                if (player.IsAlive)
                {
                    Vector3 toHero = player.GlobalPosition - GlobalPosition;
                    toHero.Y = 0f;
                    float dist = toHero.Length();
                    if (dist <= _committedReach)
                    {
                        float dot = dist < 0.35f ? 1.0f : toHero.Normalized().Dot(_lockedAttackForward);
                        float cosLimit = MathF.Cos(_committedHalfArcRad + 0.14f);
                        if (dist <= 1.05f || dot >= cosLimit)
                        {
                            float kb = Archetype == EnemyArchetype.VornaGateWarden ? 6.0f : 2.2f;
                            ApplyConfiguredHitToPlayer(player, 1.0f, kb, null);
                        }
                    }
                }

                _activeAttackStage = ChoreographedAttackStage.Recovery;
                _attackStageDuration = 0.24f;
                _attackStageTimer = _attackStageDuration;
                return;
            }
        }
    }

    private (DamageElement Element, float SlowSeconds, string DefaultAttackName) ResolveDamageTraits()
    {
        DamageElement element = Archetype switch
        {
            EnemyArchetype.Remorhaz => DamageElement.Fire,
            EnemyArchetype.RimeSwornGeneral => DamageElement.Cold,
            EnemyArchetype.VornaGateWarden => DamageElement.Cold,
            EnemyArchetype.LouhiCultist => DamageElement.Cold,
            EnemyArchetype.IceMephit => DamageElement.Cold,
            EnemyArchetype.WinterWolf => DamageElement.Cold,
            EnemyArchetype.Banshee => DamageElement.Cold,
            EnemyArchetype.FrostGiant => DamageElement.Cold,
            EnemyArchetype.BarrowWight => DamageElement.Cold,
            EnemyArchetype.RevenantKnight => DamageElement.Cold,
            EnemyArchetype.AbominableYeti => DamageElement.Cold,
            EnemyArchetype.IceDevil => DamageElement.Cold,
            EnemyArchetype.YoungWhiteDragon => DamageElement.Cold,
            _ => DamageElement.Physical
        };

        string attackName = Archetype switch
        {
            EnemyArchetype.RabidTimberWolf => "Savage Wolf Bite",
            EnemyArchetype.OutlawHighwayman => "Highwayman Cutlass",
            EnemyArchetype.VikingRaider => "Viking Bearded-Axe Cleave",
            EnemyArchetype.DraugrBerserker => "Berserker Dane-Axe Smash",
            EnemyArchetype.KontioBear => "Crushing Kontio Maul",
            EnemyArchetype.AhmaWolverine => "Ahma Frost-Claws",
            EnemyArchetype.LouhiCultist => "Louhi Frost-Bolt",
            EnemyArchetype.RimeSwornGeneral => "Rime-General Cleave",
            EnemyArchetype.VornaGateWarden => "Warden Iron-Maul",
            EnemyArchetype.IceMephit => "Ice Mephit Frost-Shard",
            EnemyArchetype.WinterWolf => "Winter Wolf Frost-Bite",
            EnemyArchetype.Owlbear => "Owlbear Rending Claws",
            EnemyArchetype.Banshee => "Banshee Wail-Bolt",
            EnemyArchetype.FrostTroll => "Frost Troll Rending Claw",
            EnemyArchetype.FrostGiant => "Frost Giant Greataxe",
            EnemyArchetype.WerewolfBerserker => "Werewolf Rending Claws",
            EnemyArchetype.BarrowWight => "Barrow Wight Chill-Blade",
            EnemyArchetype.RevenantKnight => "Revenant Greatsword",
            EnemyArchetype.AbominableYeti => "Abominable Yeti Crush",
            EnemyArchetype.FrostTreant => "Frost-Treant Bough Slam",
            EnemyArchetype.IceDevil => "Ice Devil Frost-Spear",
            EnemyArchetype.Remorhaz => "Remorhaz Magma-Fangs",
            EnemyArchetype.YoungWhiteDragon => "White Dragon Glacial Claws",
            _ => "Enemy Strike"
        };

        float slowSeconds = Archetype switch
        {
            EnemyArchetype.RimeSwornGeneral => 1.5f,
            EnemyArchetype.VornaGateWarden => 1.8f,
            EnemyArchetype.LouhiCultist => 0.85f,
            EnemyArchetype.IceMephit => 0.85f,
            EnemyArchetype.WinterWolf => 1.0f,
            EnemyArchetype.Banshee => 1.1f,
            EnemyArchetype.FrostGiant => 1.2f,
            EnemyArchetype.BarrowWight => 1.0f,
            EnemyArchetype.RevenantKnight => 1.2f,
            EnemyArchetype.AbominableYeti => 1.25f,
            EnemyArchetype.IceDevil => 1.3f,
            EnemyArchetype.YoungWhiteDragon => 1.5f,
            _ => 0f
        };

        if (HasAffix(ChampionAffixKind.Frostbound))
        {
            slowSeconds = MathF.Max(slowSeconds, 1.35f);
            element = DamageElement.Cold;
        }
        else if (HasAffix(ChampionAffixKind.Stormcharged))
        {
            element = DamageElement.Lightning;
        }

        return (element, slowSeconds, attackName);
    }

    private void ApplyConfiguredHitToPlayer(
        PlayerController3D player,
        float damageScale,
        float knockback,
        string? overrideAttackName)
    {
        var (element, slowSeconds, defaultName) = ResolveDamageTraits();

        float dealt = player.ApplyDamage(new DamageInfo(
            RawDamage: _attackDamage * damageScale * ComputeOutgoingThreatMultiplier(),
            Element: element,
            IsCritical: false,
            HitOrigin: GlobalPosition,
            KnockbackForce: knockback,
            SlowDurationSeconds: slowSeconds,
            Attacker: this,
            AttackName: overrideAttackName ?? defaultName,
            AttackerLevel: EnemyLevel));

        if (dealt > 0.5f && HasAffix(ChampionAffixKind.Bloodthirsty) && CurrentHealth > 0f && CurrentHealth < MaxHealth)
        {
            CurrentHealth = MathF.Min(MaxHealth, CurrentHealth + MaxHealth * 0.055f);
            UpdateHealthBarVisual();
        }
    }

    private static Vector3 RotateFlat(Vector3 dir, float yawRadians)
    {
        float c = MathF.Cos(yawRadians);
        float s = MathF.Sin(yawRadians);
        return new Vector3((dir.X * c) - (dir.Z * s), 0f, (dir.X * s) + (dir.Z * c)).Normalized();
    }

    private void AnimateWeaponAndPosture(float dt)
    {
        if (_weaponPivot is null)
        {
            return;
        }

        if (_shieldPivot is not null && IsInstanceValid(_shieldPivot))
        {
            float guardTarget = IsShieldGuarding ? 1.0f : 0.0f;
            float targetY = Mathf.Lerp(0.0f, 0.22f, guardTarget);
            float targetRotY = Mathf.Lerp(0.35f, -0.45f, guardTarget);
            _shieldPivot.Position = new Vector3(-0.48f, 1.18f + targetY, IsShieldGuarding ? 0.34f : 0.18f);
            _shieldPivot.Rotation = new Vector3(0f, targetRotY, 0f);
        }

        if (_activeBossPhase != BossPhaseKind.None)
        {
            _weaponPivot.Rotation = new Vector3(Mathf.DegToRad(-88f), 0f, Mathf.DegToRad(-12f));
            if (_visualRoot is not null)
            {
                _visualRoot.Rotation = new Vector3(-0.12f, 0f, 0f);
            }
            return;
        }

        if (_activeAttackStage == ChoreographedAttackStage.Windup)
        {
            float p = Mathf.Clamp(1.0f - (_attackStageTimer / MathF.Max(0.05f, _attackStageDuration)), 0f, 1f);
            if (_activeAttackKind is ChoreographedAttackKind.RangedFrostCast or ChoreographedAttackKind.FrostWardChannel)
            {
                _weaponPivot.Rotation = new Vector3(Mathf.Lerp(0f, Mathf.DegToRad(-72f), p), 0f, Mathf.Lerp(0f, 0.18f, p));
            }
            else if (_activeAttackKind is ChoreographedAttackKind.PackHowlRally)
            {
                _weaponPivot.Rotation = new Vector3(Mathf.Lerp(0f, Mathf.DegToRad(-95f), p), 0f, Mathf.Lerp(0f, -0.25f, p));
                if (_visualRoot is not null)
                {
                    _visualRoot.Rotation = new Vector3(Mathf.Lerp(0f, -0.28f, p), 0f, 0f);
                }
            }
            else if (_activeAttackKind is ChoreographedAttackKind.BullChargeRush or ChoreographedAttackKind.ShieldBashAdvance)
            {
                _weaponPivot.Rotation = new Vector3(Mathf.DegToRad(34f), 0f, Mathf.DegToRad(-24f));
                if (_visualRoot is not null)
                {
                    _visualRoot.Rotation = new Vector3(Mathf.Lerp(0f, 0.24f, p), 0f, 0f);
                }
            }
            else
            {
                // Big readable melee/slam windup: draw axe/sword/maul/paw high overhead!
                _weaponPivot.Rotation = new Vector3(
                    Mathf.Lerp(0f, Mathf.DegToRad(-102f), p),
                    0f,
                    Mathf.Lerp(0f, Mathf.DegToRad(-18f), p));
                if (_visualRoot is not null)
                {
                    float rearPitch = Archetype == EnemyArchetype.KontioBear ? -0.38f : -0.15f;
                    _visualRoot.Rotation = new Vector3(Mathf.Lerp(0f, rearPitch, p), 0f, 0f);
                }
            }
            return;
        }

        if (_activeAttackStage == ChoreographedAttackStage.ActiveMotion)
        {
            _weaponPivot.Rotation = new Vector3(Mathf.DegToRad(48f), 0f, 0f);
            if (_visualRoot is not null)
            {
                _visualRoot.Rotation = new Vector3(0.24f, 0f, 0f);
            }
            return;
        }

        if (_swingAnimTimer > 0f)
        {
            _swingAnimTimer = Mathf.Max(0f, _swingAnimTimer - dt);
            float p = 1.0f - (_swingAnimTimer / 0.30f);
            float swingPitch = Mathf.Lerp(Mathf.DegToRad(-70f), Mathf.DegToRad(82f), MathF.Min(1f, p * 1.55f));
            _weaponPivot.Rotation = new Vector3(swingPitch, 0f, Mathf.Sin(p * Mathf.Pi) * 0.25f);
            if (_visualRoot is not null)
            {
                _visualRoot.Rotation = new Vector3(Mathf.Sin(p * Mathf.Pi) * 0.18f, 0f, 0f);
            }
            return;
        }

        _weaponPivot.Rotation = new Vector3(Mathf.Sin(_animTime * 2.4f) * 0.06f, 0f, 0f);
        if (_visualRoot is not null)
        {
            _visualRoot.Rotation = Vector3.Zero;
        }
    }

    private void AnimateBeastPosture(float dt)
    {
        if (_visualRoot is null)
        {
            return;
        }

        if (_hitRecoilTimer > 0f)
        {
            _hitRecoilTimer = Mathf.Max(0f, _hitRecoilTimer - dt);
        }
        float recoilT = _hitRecoilTimer > 0f ? MathF.Sin((_hitRecoilTimer / 0.16f) * Mathf.Pi) : 0f;

        if (_activeAttackStage == ChoreographedAttackStage.Windup)
        {
            float p = Mathf.Clamp(1.0f - (_attackStageTimer / MathF.Max(0.05f, _attackStageDuration)), 0f, 1f);
            if (Archetype is EnemyArchetype.Owlbear or EnemyArchetype.FrostTroll
                or EnemyArchetype.FrostGiant or EnemyArchetype.VornaGateWarden
                or EnemyArchetype.AbominableYeti or EnemyArchetype.FrostTreant
                or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon
                or EnemyArchetype.RevenantKnight or EnemyArchetype.Remorhaz)
            {
                // Towering bipeds rear back before slamming or cleaving.
                _visualRoot.Position = new Vector3(0f, Mathf.Lerp(0f, 0.12f, p), Mathf.Lerp(0f, -0.18f, p));
                _visualRoot.Rotation = new Vector3(Mathf.Lerp(0f, -0.26f, p), Mathf.Lerp(0f, -0.14f, p), 0f);
            }
            else if (Archetype == EnemyArchetype.KontioBear)
            {
                // Hulking Kontio bear rears up before bringing down its maul or ground tremor.
                _visualRoot.Position = new Vector3(0f, Mathf.Lerp(0f, 0.16f, p), Mathf.Lerp(0f, -0.20f, p));
                _visualRoot.Rotation = new Vector3(Mathf.Lerp(0f, -0.36f, p), 0f, 0f);
            }
            else
            {
                // Coiled predator/warrior windup before striking!
                _visualRoot.Position = new Vector3(0f, Mathf.Lerp(0f, -0.10f, p), Mathf.Lerp(0f, -0.16f, p));
                _visualRoot.Rotation = new Vector3(Mathf.Lerp(0f, -0.20f, p), Mathf.Lerp(0f, -0.16f, p), 0f);
            }
            _visualRoot.Scale = _baseVisualScale;
            return;
        }

        if (_activeAttackStage == ChoreographedAttackStage.ActiveMotion)
        {
            _visualRoot.Position = new Vector3(0f, 0.12f, 0.24f);
            _visualRoot.Rotation = new Vector3(0.28f, 0.14f, 0f);
            _visualRoot.Scale = new Vector3(_baseVisualScale.X * 1.04f, _baseVisualScale.Y * 0.96f, _baseVisualScale.Z * 1.06f);
            return;
        }

        if (_swingAnimTimer > 0f)
        {
            _swingAnimTimer = Mathf.Max(0f, _swingAnimTimer - dt);
            float p = 1.0f - (_swingAnimTimer / 0.30f);
            float arc = MathF.Sin(p * Mathf.Pi);
            _visualRoot.Position = new Vector3(0f, arc * 0.08f, arc * 0.22f);
            _visualRoot.Rotation = new Vector3(arc * 0.26f, arc * 0.22f, 0f);
            _visualRoot.Scale = _baseVisualScale;
            return;
        }

        float horizSpeed = MathF.Sqrt((Velocity.X * Velocity.X) + (Velocity.Z * Velocity.Z));

        if (Archetype is EnemyArchetype.IceMephit or EnemyArchetype.Banshee or EnemyArchetype.LouhiCultist)
        {
            float baseHover = Archetype == EnemyArchetype.Banshee ? 0.16f : (Archetype == EnemyArchetype.IceMephit ? 0.10f : 0.06f);
            float hoverAmp = Archetype == EnemyArchetype.Banshee ? 0.16f : (Archetype == EnemyArchetype.IceMephit ? 0.11f : 0.06f);
            float freq = Archetype == EnemyArchetype.IceMephit ? 3.5f : 2.8f;
            float hoverY = baseHover + (MathF.Sin((_animTime * freq) + _idlePhaseOffset) * hoverAmp);
            float moveTilt = Mathf.Clamp(horizSpeed * 0.032f, 0f, 0.18f);
            float fig8X = MathF.Sin((_animTime * 1.7f) + _idlePhaseOffset) * 0.05f;
            _visualRoot.Position = new Vector3(fig8X, hoverY, -recoilT * 0.12f);
            _visualRoot.Rotation = new Vector3(
                moveTilt + (0.05f * MathF.Sin((_animTime * 2.1f) + _idlePhaseOffset)) - (recoilT * 0.24f),
                0f,
                0.06f * MathF.Cos((_animTime * 1.6f) + _idlePhaseOffset));
            _visualRoot.Scale = _baseVisualScale;
            return;
        }

        if (horizSpeed > 0.35f)
        {
            bool isQuadruped = Archetype is EnemyArchetype.RabidTimberWolf or EnemyArchetype.WinterWolf or EnemyArchetype.AhmaWolverine;
            bool isHeavyBeast = Archetype is EnemyArchetype.KontioBear or EnemyArchetype.Owlbear
                or EnemyArchetype.WerewolfBerserker or EnemyArchetype.RevenantKnight;
            bool isColossus = Archetype is EnemyArchetype.FrostGiant or EnemyArchetype.VornaGateWarden
                or EnemyArchetype.FrostTroll or EnemyArchetype.AbominableYeti
                or EnemyArchetype.FrostTreant or EnemyArchetype.IceDevil
                or EnemyArchetype.Remorhaz or EnemyArchetype.YoungWhiteDragon;

            float strideRate = isQuadruped
                ? 2.15f
                : isHeavyBeast
                    ? 1.40f
                    : isColossus
                        ? 1.15f
                        : 1.85f;
            _stridePhase += horizSpeed * dt * strideRate;

            float bob;
            float pitch;
            float roll;
            float yaw;
            float stretchY;
            float stretchZ = 1.0f;

            if (isQuadruped)
            {
                // Bounding lupine / wolverine gallop
                bob = MathF.Abs(MathF.Sin(_stridePhase)) * 0.21f;
                pitch = (MathF.Cos(_stridePhase) * 0.17f) + 0.05f;
                roll = MathF.Sin(_stridePhase) * 0.07f;
                yaw = MathF.Sin(_stridePhase) * 0.08f;
                stretchY = 1.0f + (MathF.Sin(_stridePhase * 2f) * 0.055f);
                stretchZ = 1.0f - (MathF.Sin(_stridePhase * 2f) * 0.045f);
            }
            else if (isHeavyBeast)
            {
                // Weighty lumbering Kontio Bear & Owlbear gait
                bob = MathF.Abs(MathF.Sin(_stridePhase)) * 0.20f;
                pitch = 0.07f + (MathF.Cos(_stridePhase * 2f) * 0.055f);
                roll = MathF.Sin(_stridePhase) * 0.13f;
                yaw = MathF.Cos(_stridePhase) * 0.11f;
                stretchY = 1.0f + (MathF.Abs(MathF.Sin(_stridePhase)) * 0.04f);
            }
            else
            {
                // Marching / charging humanoid, troll & frost-giant gait
                bob = MathF.Abs(MathF.Sin(_stridePhase)) * (isColossus ? 0.20f : 0.13f);
                pitch = Mathf.Clamp(horizSpeed * 0.022f, 0.05f, 0.14f);
                roll = MathF.Sin(_stridePhase) * (isColossus ? 0.105f : 0.09f);
                yaw = MathF.Cos(_stridePhase) * (isColossus ? 0.12f : 0.11f);
                stretchY = 1.0f + (MathF.Abs(MathF.Sin(_stridePhase)) * 0.03f);
            }

            _visualRoot.Position = new Vector3(0f, bob, -recoilT * 0.12f);
            _visualRoot.Rotation = new Vector3(pitch - (recoilT * 0.24f), yaw, roll);
            _visualRoot.Scale = new Vector3(_baseVisualScale.X, _baseVisualScale.Y * stretchY, _baseVisualScale.Z * stretchZ);

            // Kick up light snow dust on active footsteps near the camera
            int halfCycle = (int)MathF.Floor(_stridePhase / MathF.PI);
            if (halfCycle != _lastStepHalfCycle)
            {
                _lastStepHalfCycle = halfCycle;
                if (horizSpeed > 2.0f && Combat.CombatVfxFactory.HasGpu && PlayerController3D.Instance is { } hero && IsInstanceValid(hero)
                    && GlobalPosition.DistanceSquaredTo(hero.GlobalPosition) <= 34.0f * 34.0f)
                {
                    Combat.CombatVfxFactory.SpawnStepPuff(
                        GetParent() ?? this,
                        GlobalPosition + new Vector3(0f, 0.06f, 0f),
                        (isHeavyBeast || isColossus) ? 1.55f : 0.90f);
                }
            }
            return;
        }

        // Rhythmic idle breathing & recoil when standing ready
        float breath = MathF.Sin((_animTime * 2.4f) + _idlePhaseOffset);
        _visualRoot.Position = new Vector3(0f, 0f, -recoilT * 0.12f);
        _visualRoot.Rotation = new Vector3((breath * 0.025f) - (recoilT * 0.24f), 0f, breath * 0.015f);
        _visualRoot.Scale = new Vector3(_baseVisualScale.X, _baseVisualScale.Y * (1.0f + (breath * 0.026f)), _baseVisualScale.Z);
    }

    private void SpawnSectorAttackTelegraph(float radius, float arcRadians, Color color)
    {
        ClearAttackTelegraph();
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        const int steps = 16;
        float halfArc = arcRadians * 0.5f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 center = new(0f, 0.08f, 0f);
        for (int i = 0; i < steps; i++)
        {
            float a0 = Mathf.Lerp(-halfArc, halfArc, i / (float)steps);
            float a1 = Mathf.Lerp(-halfArc, halfArc, (i + 1) / (float)steps);
            Vector3 p0 = new(MathF.Sin(a0) * radius, 0.08f, MathF.Cos(a0) * radius);
            Vector3 p1 = new(MathF.Sin(a1) * radius, 0.08f, MathF.Cos(a1) * radius);

            st.SetColor(new Color(color.R, color.G, color.B, 0.16f));
            st.AddVertex(center);
            st.SetColor(new Color(color.R, color.G, color.B, 0.52f));
            st.AddVertex(p0);
            st.SetColor(new Color(color.R, color.G, color.B, 0.52f));
            st.AddVertex(p1);
        }

        AttachAttackTelegraphMesh(st.Commit(), GlobalPosition, MathF.Atan2(_lockedAttackForward.X, _lockedAttackForward.Z), color);
    }

    private void SpawnLaneAttackTelegraph(float width, float length, Color color)
    {
        ClearAttackTelegraph();
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        float hw = width * 0.5f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Vector3 bl = new(-hw, 0.08f, 0.25f);
        Vector3 br = new(hw, 0.08f, 0.25f);
        Vector3 fl = new(-hw, 0.08f, length);
        Vector3 fr = new(hw, 0.08f, length);

        st.SetColor(new Color(color.R, color.G, color.B, 0.30f)); st.AddVertex(bl);
        st.SetColor(new Color(color.R, color.G, color.B, 0.55f)); st.AddVertex(fl);
        st.SetColor(new Color(color.R, color.G, color.B, 0.55f)); st.AddVertex(fr);

        st.SetColor(new Color(color.R, color.G, color.B, 0.30f)); st.AddVertex(bl);
        st.SetColor(new Color(color.R, color.G, color.B, 0.55f)); st.AddVertex(fr);
        st.SetColor(new Color(color.R, color.G, color.B, 0.30f)); st.AddVertex(br);

        AttachAttackTelegraphMesh(st.Commit(), GlobalPosition, MathF.Atan2(_lockedAttackForward.X, _lockedAttackForward.Z), color);
    }

    private void SpawnCircleAttackTelegraph(Vector3 worldCenter, float radius, Color color)
    {
        ClearAttackTelegraph();
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        Mesh cyl = new CylinderMesh
        {
            TopRadius = radius,
            BottomRadius = radius,
            Height = 0.06f,
            RadialSegments = 24
        };
        AttachAttackTelegraphMesh(cyl, worldCenter, 0f, color, useVertexColors: false);
    }

    private void AttachAttackTelegraphMesh(Mesh mesh, Vector3 worldOrigin, float yaw, Color color, bool useVertexColors = true)
    {
        var mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            VertexColorUseAsAlbedo = useVertexColors,
            AlbedoColor = useVertexColors ? Colors.White : new Color(color.R, color.G, color.B, 0.42f)
        };

        _attackTelegraphMesh = new MeshInstance3D
        {
            Name = "EnemyAttackTelegraph",
            Mesh = mesh,
            MaterialOverride = mat,
            Rotation = new Vector3(0f, yaw, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        Node host = GetParent() ?? this;
        host.AddChild(_attackTelegraphMesh);
        if (host.IsInsideTree())
        {
            float groundY = LaplandWorldBuilder.Instance?.SampleLaplandHeight(worldOrigin.X, worldOrigin.Z) ?? worldOrigin.Y;
            _attackTelegraphMesh.GlobalPosition = new Vector3(worldOrigin.X, groundY + 0.04f, worldOrigin.Z);
        }
    }

    private void UpdateAttackTelegraphPulse()
    {
        if (_attackTelegraphMesh is null || !IsInstanceValid(_attackTelegraphMesh))
        {
            return;
        }

        float p = Mathf.Clamp(1.0f - (_attackStageTimer / MathF.Max(0.05f, _attackStageDuration)), 0.35f, 1.0f);
        if (_activeAttackKind is ChoreographedAttackKind.CrushingMaulSlam or ChoreographedAttackKind.BearGroundTremor or ChoreographedAttackKind.PackHowlRally or ChoreographedAttackKind.FrostWardChannel)
        {
            _attackTelegraphMesh.Scale = new Vector3(p, 1f, p);
        }
        else
        {
            _attackTelegraphMesh.Scale = new Vector3(1f, 1f, Mathf.Lerp(0.78f, 1.0f, p));
        }
    }

    private void ClearAttackTelegraph()
    {
        if (_attackTelegraphMesh is not null && IsInstanceValid(_attackTelegraphMesh))
        {
            _attackTelegraphMesh.QueueFree();
        }
        _attackTelegraphMesh = null;
    }

    private void CancelChoreographedAttack()
    {
        SquadTacticsService.ReleaseAttackToken(GetInstanceId());
        _holdsAttackToken = false;
        _supportWardTarget = null;
        _activeAttackStage = ChoreographedAttackStage.None;
        _activeAttackKind = ChoreographedAttackKind.None;
        ClearAttackTelegraph();
        if (_castChargeOrb is not null)
        {
            _castChargeOrb.Visible = false;
        }
        if (_visualRoot is not null)
        {
            _visualRoot.Position = Vector3.Zero;
            _visualRoot.Rotation = Vector3.Zero;
        }
    }

    private bool HandleVornaBossPhases(float dt, PlayerController3D player, float distToPlayer)
    {
        if (_shieldPivot is not null && IsInstanceValid(_shieldPivot))
        {
            float guardTarget = IsShieldGuarding ? 1.0f : 0.0f;
            float targetY = Mathf.Lerp(0.0f, 0.22f, guardTarget);
            float targetRotY = Mathf.Lerp(0.35f, -0.45f, guardTarget);
            _shieldPivot.Position = new Vector3(-0.48f, 1.18f + targetY, IsShieldGuarding ? 0.34f : 0.18f);
            _shieldPivot.Rotation = new Vector3(0f, targetRotY, 0f);
        }

        if (_activeBossPhase != BossPhaseKind.None)
        {
            _bossPhaseTimer -= dt;
            UpdateTelegraphVisual();
            if (_bossPhaseTimer <= 0f)
            {
                ExecuteActiveBossPhase(player);
            }
            return true;
        }

        _bossSlamCooldown -= dt;
        _bossNovaCooldown -= dt;
        if (_bossStage >= 2)
        {
            _bossStormCooldown -= dt;
        }

        // Stage II Transition at 50% HP: Crimson Enrage, +Speed, +Cadence, Frost Ward & Summoned Vanguard!
        if (_bossStage == 1 && CurrentHealth <= MaxHealth * 0.50f)
        {
            _bossStage = 2;
            _triggeredHalfHpNova = true;
            _moveSpeed = 8.4f;
            _attackCooldown = 0.62f;
            _attackDamage = 245f;
            _frostWardTimer = 5.0f;
            if (_wardAuraRing is not null && IsInstanceValid(_wardAuraRing))
            {
                _wardAuraRing.Visible = true;
            }
            DisplayName = "Vorna, the Iron-Antlered Warden [STAGE II]";
            RefreshNameplateThreatDisplay(_lastKnownPlayerLevel > 0 ? _lastKnownPlayerLevel : EnemyLevel);
            _baseVisualScale *= 1.12f;

            if (_frostAuraRing is not null && IsInstanceValid(_frostAuraRing))
            {
                foreach (Node auraChild in _frostAuraRing.GetChildren())
                {
                    if (auraChild is MeshInstance3D auraMesh && auraMesh.MaterialOverride is StandardMaterial3D auraMat)
                    {
                        auraMat.AlbedoColor = new Color(1.0f, 0.22f, 0.44f, 0.65f);
                    }
                    else if (auraChild is OmniLight3D auraLight)
                    {
                        auraLight.LightColor = new Color(1.0f, 0.26f, 0.48f);
                        auraLight.LightEnergy = 6.2f;
                        auraLight.OmniRange = 22.0f;
                    }
                }
            }

            GameSession.Instance?.PostNotification(
                "☠ STAGE II — VORNA AWAKENS THE WRATH OF ROUTAMUURI! (+Speed, Crimson Enrage & Summoned Vanguard!)");

            if (GetParent() is Node spawnHost)
            {
                (EnemyArchetype Arch, Vector3 Offset)[] vanguard =
                {
                    (EnemyArchetype.RimeSwornGeneral, new Vector3(-7.5f, 0f, 4.5f)),
                    (EnemyArchetype.IceDevil, new Vector3(7.5f, 0f, 4.5f))
                };
                foreach ((EnemyArchetype arch, Vector3 off) in vanguard)
                {
                    Vector3 spawnPos = GlobalPosition + off;
                    if (LaplandWorldBuilder.Instance is { } wb)
                    {
                        spawnPos.Y = wb.SampleLaplandHeight(spawnPos.X, spawnPos.Z);
                    }
                    EnemyAgent3D ally = Create(arch, 18, spawnPos, canRespawn: false);
                    spawnHost.AddChild(ally);
                    ally.AlertFromSquad(this);
                }
            }

            BeginBossPhase(BossPhaseKind.FrostNova, GlobalPosition, 1.05f, 13.0f, new Color(1.0f, 0.26f, 0.48f));
            return true;
        }

        if (_bossStage >= 2 && _bossStormCooldown <= 0f && distToPlayer <= 20.0f)
        {
            _bossStormCooldown = 8.0f;
            BeginBossPhase(BossPhaseKind.AntlerStorm, GlobalPosition, 0.85f, 10.5f, new Color(0.82f, 0.34f, 1.0f));
            return true;
        }

        if (_bossNovaCooldown <= 0f && distToPlayer <= 14.0f)
        {
            _bossNovaCooldown = _bossStage >= 2 ? 6.0f : 8.5f;
            float novaDur = _bossStage >= 2 ? 0.90f : 1.15f;
            float novaRad = _bossStage >= 2 ? 13.0f : 11.5f;
            BeginBossPhase(BossPhaseKind.FrostNova, GlobalPosition, novaDur, novaRad,
                _bossStage >= 2 ? new Color(1.0f, 0.26f, 0.48f) : new Color(0.25f, 0.85f, 1.0f));
            return true;
        }

        if (_bossSlamCooldown <= 0f && distToPlayer <= 13.5f)
        {
            _bossSlamCooldown = _bossStage >= 2 ? 3.2f : 4.8f;
            float slamDur = _bossStage >= 2 ? 0.70f : 0.92f;
            float slamRad = _bossStage >= 2 ? 8.0f : 7.0f;
            Vector3 slamPos = player.GlobalPosition;
            BeginBossPhase(BossPhaseKind.GroundSlam, slamPos, slamDur, slamRad, new Color(1.0f, 0.36f, 0.14f));
            return true;
        }

        return false;
    }

    private void BeginBossPhase(BossPhaseKind kind, Vector3 centerPos, float duration, float radius, Color color)
    {
        ClearActiveTelegraph();

        _activeBossPhase = kind;
        _bossPhaseTimer = duration;
        _bossPhaseTotalDuration = duration;
        _bossPhaseRadius = radius;
        _telegraphTargetPos = centerPos;
        if (LaplandWorldBuilder.Instance is not null)
        {
            _telegraphTargetPos.Y = LaplandWorldBuilder.Instance.SampleLaplandHeight(centerPos.X, centerPos.Z) + 0.08f;
        }

        StandardMaterial3D mat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = new Color(color.R, color.G, color.B, 0.42f)
        };

        _telegraphMesh = new MeshInstance3D
        {
            Name = "BossTelegraphRing",
            Mesh = new CylinderMesh
            {
                TopRadius = radius,
                BottomRadius = radius,
                Height = 0.08f,
                RadialSegments = 28
            },
            MaterialOverride = mat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        Node host = GetParent() ?? this;
        host.AddChild(_telegraphMesh);
        if (host.IsInsideTree())
        {
            _telegraphMesh.GlobalPosition = _telegraphTargetPos;
        }
    }

    private void UpdateTelegraphVisual()
    {
        if (_telegraphMesh is null || !IsInstanceValid(_telegraphMesh))
        {
            return;
        }

        float total = MathF.Max(0.1f, _bossPhaseTotalDuration);
        float progress = Mathf.Clamp(1.0f - (_bossPhaseTimer / total), 0.15f, 1.0f);
        _telegraphMesh.Scale = new Vector3(progress, 1f, progress);
    }

    private void ExecuteActiveBossPhase(PlayerController3D player)
    {
        BossPhaseKind executed = _activeBossPhase;
        Vector3 impactCenter = _telegraphTargetPos;
        float radius = _bossPhaseRadius;
        ClearActiveTelegraph();

        float dist = FlatDistance(player.GlobalPosition, impactCenter);
        float threatMult = ComputeOutgoingThreatMultiplier();
        float stageMult = _bossStage >= 2 ? 1.22f : 1.0f;

        if (player.IsAlive && dist <= radius)
        {
            if (executed == BossPhaseKind.GroundSlam)
            {
                player.ApplyDamage(new DamageInfo(
                    RawDamage: 225f * stageMult * threatMult,
                    Element: DamageElement.Physical,
                    IsCritical: false,
                    HitOrigin: impactCenter,
                    KnockbackForce: 12f,
                    SlowDurationSeconds: 0.7f,
                    Attacker: this,
                    AttackName: "Crucible Ground Slam",
                    AttackerLevel: EnemyLevel));
            }
            else if (executed == BossPhaseKind.FrostNova)
            {
                player.ApplyDamage(new DamageInfo(
                    RawDamage: 205f * stageMult * threatMult,
                    Element: DamageElement.Cold,
                    IsCritical: false,
                    HitOrigin: impactCenter,
                    KnockbackForce: 6.5f,
                    SlowDurationSeconds: 2.2f,
                    Attacker: this,
                    AttackName: "Permafrost Nova",
                    AttackerLevel: EnemyLevel));
            }
            else if (executed == BossPhaseKind.AntlerStorm)
            {
                player.ApplyDamage(new DamageInfo(
                    RawDamage: 165f * stageMult * threatMult,
                    Element: DamageElement.Cold,
                    IsCritical: false,
                    HitOrigin: impactCenter,
                    KnockbackForce: 5.0f,
                    SlowDurationSeconds: 1.6f,
                    Attacker: this,
                    AttackName: "Vorna Antler-Storm Tempest",
                    AttackerLevel: EnemyLevel));
            }
        }

        if (executed == BossPhaseKind.AntlerStorm)
        {
            Node vfxParent = GetParent() ?? this;
            Vector3 muzzle = GlobalPosition + new Vector3(0f, _targetCenterHeight, 0f);
            const int boltCount = 10;
            for (int i = 0; i < boltCount; i++)
            {
                float ang = i * (Mathf.Tau / boltCount);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                EnemyFrostProjectile3D.Spawn(
                    vfxParent,
                    muzzle + (dir * 1.6f),
                    dir,
                    speed: 14.5f,
                    maxRange: 26.0f,
                    rawDamage: 145f * threatMult,
                    element: DamageElement.Cold,
                    slowSeconds: 1.4f,
                    knockbackForce: 3.0f,
                    attacker: this,
                    attackName: "Vorna Antler-Storm Lance",
                    customColor: new Color(0.88f, 0.38f, 1.0f));
            }
        }

        NordicAudioService.Play(executed is BossPhaseKind.FrostNova or BossPhaseKind.AntlerStorm
            ? NordicSfxKind.FrostWind
            : NordicSfxKind.HeavySlam);

        Color ringCol = executed switch
        {
            BossPhaseKind.AntlerStorm => new Color(0.86f, 0.36f, 1.0f),
            BossPhaseKind.FrostNova => _bossStage >= 2 ? new Color(1.0f, 0.28f, 0.48f) : new Color(0.32f, 0.88f, 1.0f),
            _ => new Color(1.0f, 0.46f, 0.18f)
        };
        SpawnBurstRingVfx(impactCenter, radius, ringCol);

        _activeBossPhase = BossPhaseKind.None;
        _attackTimer = _bossStage >= 2 ? 0.35f : 0.55f;
    }

    private void SpawnBurstRingVfx(Vector3 center, float radius, Color color)
    {
        Node host = GetParent() ?? this;
        MeshInstance3D burst = new MeshInstance3D
        {
            Name = "BossPhaseBurstVfx",
            Mesh = new TorusMesh
            {
                InnerRadius = radius * 0.72f,
                OuterRadius = radius,
                Rings = 24,
                RingSegments = 8
            },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(color.R, color.G, color.B, 0.72f)
            },
            Scale = new Vector3(0.25f, 1f, 0.25f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        host.AddChild(burst);
        if (host.IsInsideTree())
        {
            burst.GlobalPosition = center + new Vector3(0f, 0.15f, 0f);
            Tween tween = burst.CreateTween();
            tween.TweenProperty(burst, "scale", new Vector3(1.1f, 1f, 1.1f), 0.35);
            tween.Finished += () =>
            {
                if (IsInstanceValid(burst))
                {
                    burst.QueueFree();
                }
            };
        }
        else
        {
            burst.QueueFree();
        }
    }

    private void ClearActiveTelegraph()
    {
        _activeBossPhase = BossPhaseKind.None;
        if (_telegraphMesh is not null && IsInstanceValid(_telegraphMesh))
        {
            _telegraphMesh.QueueFree();
        }
        _telegraphMesh = null;
        CancelChoreographedAttack();
    }

    private void UpdateBossHud(bool engaged)
    {
        GameSession? session = GameSession.Instance;
        if (session is null)
        {
            return;
        }

        if (engaged && IsAlive)
        {
            _isBossHudActive = true;
            session.SetBossHudTarget(DisplayName, Mathf.Clamp(CurrentHealth / MaxHealth, 0f, 1f));
        }
        else if (_isBossHudActive)
        {
            _isBossHudActive = false;
            session.ClearBossHudTarget();
        }
    }

    private void Die()
    {
        if (_isDead)
        {
            return;
        }

        _isDead = true;
        _isAggroed = false;
        _frostWardTimer = 0f;
        _packRallyTimer = 0f;
        _shieldGuardTimer = 0f;
        SquadTacticsService.ReleaseAttackToken(GetInstanceId());
        _holdsAttackToken = false;
        ClearActiveTelegraph();

        if (IsInGroup("damageable_enemies"))
        {
            RemoveFromGroup("damageable_enemies");
        }

        if (_collisionShape is not null)
        {
            _collisionShape.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        }
        if (_visualRoot is not null)
        {
            _visualRoot.Visible = false;
        }
        if (_hudAnchor is not null)
        {
            _hudAnchor.Visible = false;
        }

        if (Archetype == EnemyArchetype.VornaGateWarden || _isStrongholdBoss)
        {
            UpdateBossHud(engaged: false);
        }

        if (Archetype == EnemyArchetype.IceMephit)
        {
            const float deathBurstRadius = 3.8f;
            if (RenderingServer.GetRenderingDevice() is not null)
            {
                CombatVfxFactory.SpawnShockwave(
                    GetParent() ?? this,
                    GlobalPosition,
                    deathBurstRadius,
                    new Color(0.32f, 0.92f, 1.0f),
                    new Color(0.84f, 0.98f, 1.0f),
                    0.42f,
                    12);
                NordicAudioService.Play(NordicSfxKind.FrostWind, 0.85f);
            }

            PlayerController3D? player = PlayerController3D.Instance;
            if (player is not null && IsInstanceValid(player) && player.IsAlive &&
                FlatDistance(player.GlobalPosition, GlobalPosition) <= deathBurstRadius)
            {
                player.ApplyDamage(new DamageInfo(
                    RawDamage: _attackDamage * 1.15f * ComputeOutgoingThreatMultiplier(),
                    Element: DamageElement.Cold,
                    IsCritical: false,
                    HitOrigin: GlobalPosition,
                    KnockbackForce: 3.4f,
                    SlowDurationSeconds: 1.4f,
                    Attacker: this,
                    AttackName: "Ice Mephit Death Burst",
                    AttackerLevel: EnemyLevel));
            }
        }

        if (Archetype != EnemyArchetype.TrainingDummy)
        {
            AwardXpAndSpawnLoot();
            QuestService.NotifyEnemyKilled(Archetype.ToString());
            if (HasMeta("challenge_dungeon_boss"))
            {
                ChallengeDungeonService.RecordDungeonEnemySlain(isBoss: true);
            }
            else if (HasMeta("challenge_dungeon_mob"))
            {
                ChallengeDungeonService.RecordDungeonEnemySlain(isBoss: false);
            }
        }

        if (_canRespawn)
        {
            _respawnTimer = RespawnSeconds;
        }
        else
        {
            QueueFree();
        }
    }

    private void Respawn()
    {
        _isDead = false;
        _isAggroed = false;
        _slowTimer = 0f;
        _hitFlashTimer = 0f;
        _trollRegenSuppressTimer = 0f;
        _trollRegenVfxTimer = 0f;
        _knockbackVelocity = Vector3.Zero;
        _patrolOffset = Vector3.Zero;
        _patrolTimer = 0f;
        _patrolPauseTimer = 0.6f + Random.Shared.NextSingle() * 2.2f;
        _stuckTimer = 0f;
        _avoidSteerTimer = 0f;
        _avoidFlipCooldown = 0f;
        _hardUnstuckCooldown = 0f;
        CurrentHealth = MaxHealth;
        GlobalPosition = _homePosition;
        Velocity = Vector3.Zero;

        if (!IsInGroup("damageable_enemies"))
        {
            AddToGroup("damageable_enemies");
        }

        if (_collisionShape is not null)
        {
            _collisionShape.Disabled = false;
        }
        if (_visualRoot is not null)
        {
            _visualRoot.Visible = true;
        }
        if (_hudAnchor is not null)
        {
            _hudAnchor.Visible = true;
        }

        SetHitFlash(false);
        UpdateHealthBarVisual();
    }

    private void AwardXpAndSpawnLoot()
    {
        Node lootHost = GetParent() ?? this;
        GameSession? session = GameSession.Instance;
        CharacterClassType preferredClass = session?.ActiveCharacter?.ClassType ?? CharacterClassType.Warrior;

        long xpGain = Archetype switch
        {
            EnemyArchetype.VornaGateWarden => 3500L,
            EnemyArchetype.RimeSwornGeneral => (long)MathF.Round((50 + 16 * EnemyLevel) * 2.6f),
            _ => 50L + 16L * EnemyLevel
        };
        if (IsRareMonster)
        {
            xpGain = (long)MathF.Round(xpGain * 3.2f);
        }
        else if (ChampionAffix != ChampionAffixKind.None)
        {
            xpGain = (long)MathF.Round(xpGain * 1.45f);
        }

        int playerLevel = session?.ActiveCharacter?.Level ?? 1;
        if (playerLevel >= EnemyLevel + 5 && Archetype != EnemyArchetype.VornaGateWarden)
        {
            float scale = MathF.Max(0.10f, 1.0f - (playerLevel - EnemyLevel - 3) * 0.25f);
            xpGain = Math.Max(5L, (long)MathF.Round(xpGain * scale));
        }
        else if (EnemyLevel >= playerLevel + 5 && Archetype != EnemyArchetype.VornaGateWarden)
        {
            // Prevent under-leveled Skull-mob kiting from bypassing zone progression!
            long evenLevelCap = 50L + (16L * playerLevel);
            xpGain = Math.Max(10L, evenLevelCap / 2L);
        }
        else if (EnemyLevel >= playerLevel + 1 && EnemyLevel <= playerLevel + 3 && Archetype != EnemyArchetype.VornaGateWarden)
        {
            // Small +10..+20% reward for fighting fair +1..+3 challenges
            float fairBonus = 1.0f + ((EnemyLevel - playerLevel) * 0.07f);
            xpGain = (long)MathF.Round(xpGain * fairBonus);
        }

        bool hoardSightActive = PlayerController3D.Instance is { ActiveShrineRemainingSeconds: > 0f, ActiveShrineBlessing: SeitaBlessingKind.AhtiHoardSight };
        if (hoardSightActive)
        {
            xpGain = (long)MathF.Round(xpGain * 1.35f);
        }

        if (session is not null)
        {
            session.GrantExperience(xpGain);
            FloatingText3D.SpawnXp(lootHost, GlobalPosition + new Vector3(0f, 1.5f, 0f), xpGain);
        }

        if (Archetype == EnemyArchetype.VornaGateWarden)
        {
            if (session?.ActiveCharacter is { } hero)
            {
                hero.GateTrialCompleted = true;
                hero.CraftingMaterials[CraftingService.MaterialHeartOfPohjola] =
                    hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialHeartOfPohjola, 0) + 2;
                hero.CraftingMaterials[CraftingService.MaterialSampoShard] =
                    hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSampoShard, 0) + 2;
                hero.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                    hero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + 5;
                session.SaveActiveCharacter();
            }

            NordicAudioService.Play(NordicSfxKind.LevelUpHorn);
            LaplandWorldBuilder.Instance?.OpenRoutamuuriGate();
            session?.PostNotification(
                "★ Vorna has fallen! The Routamuuri Gate stands open! (+2 Heart of Pohjola, +5 Ukonkivi)");

            long bossGold = Random.Shared.Next(380, 521);
            LootPickup3D.SpawnGoldDrop(lootHost, ScatterDropPosition(0), bossGold);
            LootPickup3D.SpawnPotionDrop(lootHost, ScatterDropPosition(1), 2);

            int itemCount = Random.Shared.NextSingle() < 0.35f ? 3 : 2;
            for (int i = 0; i < itemCount; i++)
            {
                int dropLvl = LootGenerator.RollDropItemLevel(EnemyLevel, EnemyDropTier.ZoneFinalBoss, Random.Shared);
                ItemData item = LootGenerator.GenerateItem(
                    dropLvl,
                    preferredClass,
                    EnemyDropTier.ZoneFinalBoss,
                    Random.Shared);
                LootPickup3D.SpawnItemDrop(lootHost, ScatterDropPosition(i + 2), item);
            }
            return;
        }

        bool isCairnWave = HasMeta("cursed_cairn_wave");

        if (IsRareMonster)
        {
            long rareGold = (long)MathF.Round((Random.Shared.Next(65, 115) + EnemyLevel * 12) * (hoardSightActive ? 1.65f : 1.0f));
            if (isCairnWave && session is not null)
            {
                session.AddGold(rareGold);
            }
            else
            {
                LootPickup3D.SpawnGoldDrop(lootHost, ScatterDropPosition(0), rareGold);
                LootPickup3D.SpawnPotionDrop(lootHost, ScatterDropPosition(1), 1);
            }

            if (session?.ActiveCharacter is { } rareHero)
            {
                rareHero.CraftingMaterials[CraftingService.MaterialSilverGold] =
                    rareHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSilverGold, 0) + 2;
                string gemId = Random.Shared.Next(2) == 0 ? CraftingService.MaterialFrostQuartz : CraftingService.MaterialStormAmber;
                rareHero.CraftingMaterials[gemId] = rareHero.CraftingMaterials.GetValueOrDefault(gemId, 0) + 1;
                if (EnemyLevel >= 6)
                {
                    rareHero.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                        rareHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + 1;
                }
                if (EnemyLevel >= 11 && Random.Shared.NextSingle() < 0.45f)
                {
                    rareHero.CraftingMaterials[CraftingService.MaterialSampoShard] =
                        rareHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSampoShard, 0) + 1;
                }
            }

            int rareDropCount = Random.Shared.NextSingle() < 0.20f ? 2 : 1;
            for (int r = 0; r < rareDropCount; r++)
            {
                int dropLvl = LootGenerator.RollDropItemLevel(EnemyLevel, EnemyDropTier.MiniBoss, Random.Shared);
                ItemData rareItem = LootGenerator.GenerateItem(dropLvl, preferredClass, EnemyDropTier.MiniBoss, Random.Shared);
                LootPickup3D.SpawnItemDrop(lootHost, ScatterDropPosition(r + 2), rareItem);
            }
            return;
        }

        if (Archetype is EnemyArchetype.RimeSwornGeneral or EnemyArchetype.DraugrBerserker
            or EnemyArchetype.FrostTroll or EnemyArchetype.FrostGiant
            or EnemyArchetype.RevenantKnight or EnemyArchetype.AbominableYeti
            or EnemyArchetype.FrostTreant or EnemyArchetype.IceDevil
            or EnemyArchetype.Remorhaz or EnemyArchetype.YoungWhiteDragon)
        {
            if (session?.ActiveCharacter is { } genHero)
            {
                if (Archetype is EnemyArchetype.RimeSwornGeneral or EnemyArchetype.FrostGiant
                    or EnemyArchetype.AbominableYeti or EnemyArchetype.FrostTreant
                    or EnemyArchetype.IceDevil or EnemyArchetype.Remorhaz
                    or EnemyArchetype.YoungWhiteDragon)
                {
                    genHero.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                        genHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + 1;
                    string gemId = Random.Shared.Next(2) == 0 ? CraftingService.MaterialFrostQuartz : CraftingService.MaterialStormAmber;
                    genHero.CraftingMaterials[gemId] = genHero.CraftingMaterials.GetValueOrDefault(gemId, 0) + 1;
                }
                else
                {
                    genHero.CraftingMaterials[CraftingService.MaterialSilverGold] =
                        genHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSilverGold, 0) + 2;
                    genHero.CraftingMaterials[CraftingService.MaterialIronScraps] =
                        genHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + 2;
                }
            }

            long eliteGold = (long)MathF.Round(Random.Shared.Next(85, 145) * (hoardSightActive ? 1.65f : 1.0f));
            if (isCairnWave && session is not null)
            {
                session.AddGold(eliteGold);
            }
            else
            {
                LootPickup3D.SpawnGoldDrop(lootHost, ScatterDropPosition(0), eliteGold);

                if (Random.Shared.NextSingle() < 0.65f)
                {
                    LootPickup3D.SpawnPotionDrop(lootHost, ScatterDropPosition(1), 1);
                }
            }

            int count = Random.Shared.NextSingle() < 0.22f ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                int dropLvl = LootGenerator.RollDropItemLevel(EnemyLevel, EnemyDropTier.EliteGeneral, Random.Shared);
                ItemData item = LootGenerator.GenerateItem(
                    dropLvl,
                    preferredClass,
                    EnemyDropTier.EliteGeneral,
                    Random.Shared);
                if (isCairnWave && item.Rarity < ItemRarity.Legendary)
                {
                    if (session?.ActiveCharacter is { } scHero)
                    {
                        scHero.CraftingMaterials[CraftingService.MaterialIronScraps] =
                            scHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + 1;
                        session.AddGold(Math.Max(15L, EnemyLevel * 6L));
                    }
                    continue;
                }
                LootPickup3D.SpawnItemDrop(lootHost, ScatterDropPosition(i + 2), item);
            }
            return;
        }

        // Standard Frontier Mob (and Champion Pack Leader) drops.
        bool isChamp = ChampionAffix != ChampionAffixKind.None;
        long mobGold = (long)MathF.Round((Random.Shared.Next(12, 26) + EnemyLevel * 4) * (isChamp ? 2 : 1) * (hoardSightActive ? 1.65f : 1.0f));
        if (isCairnWave && session is not null)
        {
            session.AddGold(mobGold);
        }
        else
        {
            LootPickup3D.SpawnGoldDrop(lootHost, ScatterDropPosition(0), mobGold);
        }

        if (session?.ActiveCharacter is { } matHero && (isChamp || Random.Shared.NextSingle() < 0.36f))
        {
            string familyMat = Archetype switch
            {
                EnemyArchetype.RabidTimberWolf or EnemyArchetype.KontioBear or EnemyArchetype.AhmaWolverine =>
                    CraftingService.MaterialReindeerHide,
                EnemyArchetype.VikingRaider =>
                    Random.Shared.Next(2) == 0 ? CraftingService.MaterialSilverGold : CraftingService.MaterialIronScraps,
                EnemyArchetype.OutlawHighwayman =>
                    Random.Shared.Next(3) == 0 ? CraftingService.MaterialSilverGold : CraftingService.MaterialCurlyBirch,
                EnemyArchetype.LouhiCultist =>
                    Random.Shared.Next(2) == 0 ? CraftingService.MaterialFrostQuartz : CraftingService.MaterialStormAmber,
                _ => CraftingService.MaterialIronScraps
            };
            int qty = isChamp ? 2 : 1;
            matHero.CraftingMaterials[familyMat] = matHero.CraftingMaterials.GetValueOrDefault(familyMat, 0) + qty;

            if (isChamp && EnemyLevel >= 9 && Random.Shared.NextSingle() < 0.45f)
            {
                string rareBonus = EnemyLevel >= 13 && Random.Shared.NextSingle() < 0.35f
                    ? CraftingService.MaterialSampoShard
                    : CraftingService.MaterialThunderFlint;
                matHero.CraftingMaterials[rareBonus] = matHero.CraftingMaterials.GetValueOrDefault(rareBonus, 0) + 1;
            }
        }

        if (!isCairnWave && Random.Shared.NextSingle() < (isChamp ? 0.55f : 0.24f))
        {
            LootPickup3D.SpawnPotionDrop(lootHost, ScatterDropPosition(1), 1);
        }

        if (isChamp || Random.Shared.NextSingle() < (hoardSightActive ? 0.42f : 0.24f))
        {
            EnemyDropTier dropTier = isChamp ? EnemyDropTier.EliteGeneral : DropTier;
            int dropLvl = LootGenerator.RollDropItemLevel(EnemyLevel, dropTier, Random.Shared);
            ItemData item = LootGenerator.GenerateItem(
                dropLvl,
                preferredClass,
                dropTier,
                Random.Shared);
            if (isCairnWave && item.Rarity < ItemRarity.Legendary)
            {
                if (session?.ActiveCharacter is { } scHero)
                {
                    scHero.CraftingMaterials[CraftingService.MaterialIronScraps] =
                        scHero.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + 1;
                    session.AddGold(Math.Max(12L, EnemyLevel * 4L));
                }
            }
            else
            {
                LootPickup3D.SpawnItemDrop(lootHost, ScatterDropPosition(2), item);
            }
        }
    }

    private Vector3 ScatterDropPosition(int index)
    {
        float angle = (index * 1.65f) + (Random.Shared.NextSingle() * 0.7f);
        float radius = 0.85f + (index * 0.35f);
        return GlobalPosition + new Vector3(MathF.Cos(angle) * radius, 0f, MathF.Sin(angle) * radius);
    }

    private void BuildCollisionAndVisuals()
    {
        if (_collisionShape is not null && IsInstanceValid(_collisionShape))
        {
            _collisionShape.QueueFree();
        }
        if (_visualRoot is not null && IsInstanceValid(_visualRoot))
        {
            _visualRoot.QueueFree();
        }
        if (_hudAnchor is not null && IsInstanceValid(_hudAnchor))
        {
            _hudAnchor.QueueFree();
        }

        _flashMaterials.Clear();
        _weaponPivot = null;
        _shieldPivot = null;
        _castChargeOrb = null;
        _frostAuraRing = null;
        _wardAuraRing = null;

        float colRadius = Archetype switch
        {
            EnemyArchetype.VornaGateWarden => 2.65f,
            EnemyArchetype.YoungWhiteDragon => 1.15f,
            EnemyArchetype.FrostGiant or EnemyArchetype.FrostTreant or EnemyArchetype.Remorhaz => 1.05f,
            EnemyArchetype.AbominableYeti => 1.02f,
            EnemyArchetype.IceDevil => 0.95f,
            EnemyArchetype.Owlbear => 0.78f,
            EnemyArchetype.KontioBear or EnemyArchetype.FrostTroll or EnemyArchetype.RevenantKnight => 0.72f,
            EnemyArchetype.WerewolfBerserker => 0.70f,
            EnemyArchetype.RimeSwornGeneral => 0.65f,
            EnemyArchetype.DraugrBerserker => 0.64f,
            EnemyArchetype.WinterWolf or EnemyArchetype.BarrowWight => 0.62f,
            EnemyArchetype.RabidTimberWolf or EnemyArchetype.Banshee => 0.48f,
            EnemyArchetype.AhmaWolverine => 0.46f,
            EnemyArchetype.IceMephit => 0.42f,
            _ => 0.52f
        };
        float colHeight = Archetype switch
        {
            EnemyArchetype.VornaGateWarden => 15.8f,
            EnemyArchetype.FrostTreant => 4.85f,
            EnemyArchetype.YoungWhiteDragon => 4.60f,
            EnemyArchetype.AbominableYeti => 4.00f,
            EnemyArchetype.FrostGiant => 3.85f,
            EnemyArchetype.Remorhaz => 3.75f,
            EnemyArchetype.IceDevil => 3.65f,
            EnemyArchetype.FrostTroll => 2.85f,
            EnemyArchetype.RevenantKnight => 2.65f,
            EnemyArchetype.RimeSwornGeneral or EnemyArchetype.WerewolfBerserker => 2.5f,
            EnemyArchetype.DraugrBerserker or EnemyArchetype.BarrowWight => 2.35f,
            EnemyArchetype.Owlbear => 2.25f,
            EnemyArchetype.Banshee => 2.15f,
            EnemyArchetype.VikingRaider => 2.05f,
            EnemyArchetype.LouhiCultist => 2.1f,
            EnemyArchetype.KontioBear => 2.0f,
            EnemyArchetype.WinterWolf => 1.65f,
            EnemyArchetype.RabidTimberWolf => 1.3f,
            EnemyArchetype.IceMephit => 1.25f,
            EnemyArchetype.AhmaWolverine => 1.15f,
            _ => 2.0f
        };

        float sizeMult = Archetype switch
        {
            EnemyArchetype.VornaGateWarden => 1.0f,
            EnemyArchetype.TrainingDummy => 1.0f,
            EnemyArchetype.KontioBear or EnemyArchetype.Owlbear or EnemyArchetype.FrostTroll
                or EnemyArchetype.FrostGiant or EnemyArchetype.AbominableYeti
                or EnemyArchetype.FrostTreant or EnemyArchetype.IceDevil
                or EnemyArchetype.Remorhaz or EnemyArchetype.YoungWhiteDragon => 1.65f,
            EnemyArchetype.RevenantKnight or EnemyArchetype.WerewolfBerserker => 1.60f,
            EnemyArchetype.BarrowWight => 1.55f,
            EnemyArchetype.RimeSwornGeneral => 1.40f,
            _ => 1.22f
        };
        colRadius *= sizeMult;
        colHeight *= sizeMult;
        BodyHitRadius = colRadius;
        if (Archetype != EnemyArchetype.TrainingDummy)
        {
            _targetCenterHeight = MathF.Min(colHeight * 0.52f, 3.6f);
        }

        _collisionShape = new CollisionShape3D
        {
            Name = "BodyCollider",
            Shape = new CapsuleShape3D
            {
                Radius = colRadius,
                Height = colHeight
            },
            Position = new Vector3(0f, colHeight * 0.5f, 0f)
        };
        AddChild(_collisionShape);

        _visualRoot = new Node3D
        {
            Name = "EnemyVisuals",
            Scale = IsRareMonster ? new Vector3(1.26f, 1.26f, 1.26f) : Vector3.One
        };
        AddChild(_visualRoot);

        if (IsRareMonster && RenderingServer.GetRenderingDevice() is not null)
        {
            var rareRingMat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(1.0f, 0.72f, 0.18f, 0.62f)
            };
            _visualRoot.AddChild(new MeshInstance3D
            {
                Name = "RareGoldenAura",
                Mesh = new TorusMesh { InnerRadius = colRadius * 1.15f, OuterRadius = colRadius * 1.55f, Rings = 18, RingSegments = 8 },
                MaterialOverride = rareRingMat,
                Position = new Vector3(0f, 0.06f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _visualRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.68f, 0.16f),
                LightEnergy = 1.65f,
                OmniRange = 5.2f,
                Position = new Vector3(0f, 1.1f, 0f)
            });
        }

        switch (Archetype)
        {
            case EnemyArchetype.RabidTimberWolf:
                BuildWolfMesh(_visualRoot);
                break;
            case EnemyArchetype.OutlawHighwayman:
                BuildBanditMesh(_visualRoot);
                break;
            case EnemyArchetype.KontioBear:
                BuildBearMesh(_visualRoot);
                break;
            case EnemyArchetype.AhmaWolverine:
                BuildWolverineMesh(_visualRoot);
                break;
            case EnemyArchetype.LouhiCultist:
                BuildCultistMesh(_visualRoot);
                break;
            case EnemyArchetype.RimeSwornGeneral:
                BuildRimeGeneralMesh(_visualRoot);
                break;
            case EnemyArchetype.VornaGateWarden:
                BuildVornaBossMesh(_visualRoot);
                break;
            case EnemyArchetype.TrainingDummy:
                BuildTrainingDummyMesh(_visualRoot);
                break;
            case EnemyArchetype.VikingRaider:
                BuildVikingRaiderMesh(_visualRoot);
                break;
            case EnemyArchetype.DraugrBerserker:
                BuildDraugrBerserkerMesh(_visualRoot);
                break;
            case EnemyArchetype.IceMephit:
                BuildIceMephitMesh(_visualRoot);
                break;
            case EnemyArchetype.WinterWolf:
                BuildWinterWolfMesh(_visualRoot);
                break;
            case EnemyArchetype.Owlbear:
                BuildOwlbearMesh(_visualRoot);
                break;
            case EnemyArchetype.Banshee:
                BuildBansheeMesh(_visualRoot);
                break;
            case EnemyArchetype.FrostTroll:
                BuildFrostTrollMesh(_visualRoot);
                break;
            case EnemyArchetype.FrostGiant:
                BuildFrostGiantMesh(_visualRoot);
                break;
            case EnemyArchetype.WerewolfBerserker:
                BuildWerewolfBerserkerMesh(_visualRoot);
                break;
            case EnemyArchetype.BarrowWight:
                BuildBarrowWightMesh(_visualRoot);
                break;
            case EnemyArchetype.RevenantKnight:
                BuildRevenantKnightMesh(_visualRoot);
                break;
            case EnemyArchetype.AbominableYeti:
                BuildAbominableYetiMesh(_visualRoot);
                break;
            case EnemyArchetype.FrostTreant:
                BuildFrostTreantMesh(_visualRoot);
                break;
            case EnemyArchetype.IceDevil:
                BuildIceDevilMesh(_visualRoot);
                break;
            case EnemyArchetype.Remorhaz:
                BuildRemorhazMesh(_visualRoot);
                break;
            case EnemyArchetype.YoungWhiteDragon:
                BuildYoungWhiteDragonMesh(_visualRoot);
                break;
        }

        if (_isStrongholdBoss && _visualRoot is not null)
        {
            _visualRoot.Scale = new Vector3(1.38f, 1.38f, 1.38f);
        }
        if (_visualRoot is not null)
        {
            _baseVisualScale = _visualRoot.Scale;
        }

        if (Archetype != EnemyArchetype.TrainingDummy && _visualRoot is not null && RenderingServer.GetRenderingDevice() is not null)
        {
            _wardAuraRing = new Node3D { Name = "FrostWardRing", Position = new Vector3(0f, 0.14f, 0f), Visible = _frostWardTimer > 0f };
            _visualRoot.AddChild(_wardAuraRing);
            var wardMat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.28f, 0.90f, 1.0f, 0.72f)
            };
            _wardAuraRing.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = colRadius * 1.08f, OuterRadius = colRadius * 1.28f, Rings = 20, RingSegments = 6 },
                MaterialOverride = wardMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _wardAuraRing.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = colRadius * 1.15f, BottomRadius = colRadius * 1.15f, Height = 0.06f, RadialSegments = 18 },
                MaterialOverride = wardMat,
                Position = new Vector3(0f, colHeight * 0.52f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        float hudHeight = (_isStrongholdBoss ? colHeight * 1.40f : IsRareMonster ? colHeight * 1.26f : colHeight) + 0.55f;
        BuildOverheadHud(hudHeight);
    }

    private StandardMaterial3D CreateFlashableMaterial(
        Color albedo,
        float metallic = 0.1f,
        float roughness = 0.7f,
        Color? emission = null,
        float emissionEnergy = 0f)
    {
        StandardMaterial3D mat = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Metallic = metallic,
            Roughness = roughness,
            RimEnabled = true,
            Rim = 0.24f,
            RimTint = 0.36f
        };
        if (emission.HasValue && emissionEnergy > 0f)
        {
            mat.EmissionEnabled = true;
            mat.Emission = emission.Value;
            mat.EmissionEnergyMultiplier = emissionEnergy;
            mat.SetMeta("base_emission", emission.Value);
            mat.SetMeta("base_emission_energy", emissionEnergy);
        }
        _flashMaterials.Add(mat);
        return mat;
    }

    private void SetHitFlash(bool active)
    {
        foreach (StandardMaterial3D mat in _flashMaterials)
        {
            if (active)
            {
                mat.EmissionEnabled = true;
                mat.Emission = new Color(1.0f, 0.35f, 0.25f);
                mat.EmissionEnergyMultiplier = 2.2f;
            }
            else if (mat.HasMeta("base_emission"))
            {
                mat.EmissionEnabled = true;
                mat.Emission = mat.GetMeta("base_emission").AsColor();
                mat.EmissionEnergyMultiplier = (float)mat.GetMeta("base_emission_energy").AsDouble();
            }
            else
            {
                mat.EmissionEnabled = false;
            }
        }
    }

    private void BuildWolfMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.DireTimberWolf, 1.22f))
        {
            return;
        }

        StandardMaterial3D furMat = CreateFlashableMaterial(new Color(0.24f, 0.23f, 0.27f), 0.0f, 0.90f);
        StandardMaterial3D ruffMat = CreateFlashableMaterial(new Color(0.32f, 0.32f, 0.38f), 0.0f, 0.88f);
        StandardMaterial3D fangMat = CreateFlashableMaterial(new Color(0.92f, 0.88f, 0.78f), 0.05f, 0.45f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(1.0f, 0.45f, 0.10f), 0f, 0.2f, new Color(1.0f, 0.45f, 0.10f), 2.4f);

        // Sculpted lupine torso + shaggy frost neck ruff + tapering snout + lower jaw + ivory fangs + raised dorsal hackles
        AddPart(root, new CapsuleMesh { Radius = 0.27f, Height = 1.18f, RadialSegments = 10 }, furMat, new Vector3(0f, 0.65f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.32f, Height = 0.56f, RadialSegments = 10 }, ruffMat, new Vector3(0f, 0.74f, 0.38f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.56f) }, ruffMat, new Vector3(0f, 0.92f, 0.08f));
        AddPart(root, new SphereMesh { Radius = 0.21f, Height = 0.42f, RadialSegments = 10 }, furMat, new Vector3(0f, 0.82f, 0.68f));
        AddPart(root, new CapsuleMesh { Radius = 0.095f, Height = 0.34f, RadialSegments = 8 }, furMat, new Vector3(0f, 0.78f, 0.94f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.12f, 0.06f, 0.26f) }, ruffMat, new Vector3(0f, 0.69f, 0.92f), new Vector3(0.16f, 0f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.005f, BottomRadius = 0.022f, Height = 0.09f }, fangMat, new Vector3(-0.045f, 0.72f, 1.02f), new Vector3(Mathf.Pi, 0f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.005f, BottomRadius = 0.022f, Height = 0.09f }, fangMat, new Vector3(0.045f, 0.72f, 1.02f), new Vector3(Mathf.Pi, 0f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.06f, Height = 0.18f, RadialSegments = 6 }, furMat, new Vector3(-0.12f, 1.06f, 0.62f), new Vector3(0.18f, 0f, 0.22f));
        AddPart(root, new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.06f, Height = 0.18f, RadialSegments = 6 }, furMat, new Vector3(0.12f, 1.06f, 0.62f), new Vector3(0.18f, 0f, -0.22f));
        AddPart(root, new SphereMesh { Radius = 0.045f }, eyeMat, new Vector3(-0.09f, 0.86f, 0.88f));
        AddPart(root, new SphereMesh { Radius = 0.045f }, eyeMat, new Vector3(0.09f, 0.86f, 0.88f));

        // Four tapered legs + paws + muscled haunches and frost-tipped bushy tail.
        Vector3[] legPositions =
        {
            new(-0.18f, 0.25f, 0.40f),
            new(0.18f, 0.25f, 0.40f),
            new(-0.18f, 0.25f, -0.40f),
            new(0.18f, 0.25f, -0.40f)
        };
        foreach (Vector3 lp in legPositions)
        {
            AddPart(root, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.05f, Height = 0.50f }, furMat, lp);
            AddPart(root, new BoxMesh { Size = new Vector3(0.11f, 0.07f, 0.15f) }, ruffMat, new Vector3(lp.X, 0.035f, lp.Z + 0.03f));
        }
        AddPart(root, new SphereMesh { Radius = 0.16f }, furMat, new Vector3(-0.16f, 0.54f, -0.36f));
        AddPart(root, new SphereMesh { Radius = 0.16f }, furMat, new Vector3(0.16f, 0.54f, -0.36f));
        AddPart(root, new CapsuleMesh { Radius = 0.075f, Height = 0.58f, RadialSegments = 8 }, ruffMat, new Vector3(0f, 0.68f, -0.78f), new Vector3(-1.05f, 0f, 0f));
    }

    private void BuildBanditMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.OutlawHighwayman, 1.24f))
        {
            return;
        }

        StandardMaterial3D cloakMat = CreateFlashableMaterial(new Color(0.28f, 0.19f, 0.14f), 0.05f, 0.85f);
        StandardMaterial3D cowlMat = CreateFlashableMaterial(new Color(0.18f, 0.14f, 0.13f), 0.04f, 0.88f);
        StandardMaterial3D furTrimMat = CreateFlashableMaterial(new Color(0.36f, 0.30f, 0.26f), 0.02f, 0.90f);
        StandardMaterial3D leatherMat = CreateFlashableMaterial(new Color(0.22f, 0.14f, 0.09f), 0.08f, 0.78f);
        StandardMaterial3D brassMat = CreateFlashableMaterial(new Color(0.84f, 0.66f, 0.28f), 0.85f, 0.30f);
        StandardMaterial3D ironMat = CreateFlashableMaterial(new Color(0.48f, 0.50f, 0.56f), 0.78f, 0.35f);
        StandardMaterial3D skinMat = CreateFlashableMaterial(new Color(0.68f, 0.53f, 0.44f), 0f, 0.75f);

        // Fur-trimmed boots, leather belt + brass buckle + coin pouch, chest throwing-axe bandolier & wolf-fur shoulder mantle
        AddPart(root, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.12f, Height = 0.75f }, cowlMat, new Vector3(-0.18f, 0.38f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.12f, Height = 0.75f }, cowlMat, new Vector3(0.18f, 0.38f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.28f, Height = 0.86f, RadialSegments = 10 }, cloakMat, new Vector3(0f, 1.15f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.66f, 0.12f, 0.58f) }, leatherMat, new Vector3(0f, 0.92f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.14f, 0.14f, 0.06f) }, brassMat, new Vector3(0f, 0.92f, 0.30f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.16f, 0.18f, 0.12f) }, leatherMat, new Vector3(-0.28f, 0.86f, 0.14f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.10f, 0.62f, 0.46f) }, leatherMat, new Vector3(0f, 1.24f, 0.02f), new Vector3(0f, 0f, 0.52f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.32f, 0.38f, 0.20f) }, leatherMat, new Vector3(0f, 1.25f, -0.32f));
        AddPart(root, new CapsuleMesh { Radius = 0.16f, Height = 0.72f }, furTrimMat, new Vector3(0f, 1.54f, -0.04f), new Vector3(0f, 0f, Mathf.Pi * 0.5f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.56f, 0.84f, 0.07f) }, cowlMat, new Vector3(0f, 1.08f, -0.22f));
        AddPart(root, new SphereMesh { Radius = 0.21f }, skinMat, new Vector3(0f, 1.78f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.24f, 0.14f, 0.12f) }, cowlMat, new Vector3(0f, 1.70f, 0.17f));
        AddPart(root, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.25f, Height = 0.24f }, ironMat, new Vector3(0f, 1.90f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.05f, 0.16f, 0.05f) }, ironMat, new Vector3(0f, 1.82f, 0.21f));

        // Left-hand throwing hatchet tucked ready
        AddPart(root, new CylinderMesh { TopRadius = 0.024f, BottomRadius = 0.028f, Height = 0.44f }, leatherMat, new Vector3(-0.40f, 1.18f, 0.16f), new Vector3(0.6f, 0f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.04f, 0.18f, 0.16f) }, ironMat, new Vector3(-0.40f, 1.08f, 0.34f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.42f, 1.40f, 0.08f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.032f, BottomRadius = 0.035f, Height = 0.84f }, cloakMat, new Vector3(0f, -0.25f, 0.22f), new Vector3(0.85f, 0f, 0f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.06f, 0.42f, 0.30f) }, ironMat, new Vector3(0f, -0.46f, 0.56f));
    }

    private void BuildVikingRaiderMesh(Node3D root)
    {
        string vikingAsset = IsRareMonster || ChampionAffix != ChampionAffixKind.None
            ? GeneratedAssetLibrary.VikingHuscarlShield
            : GeneratedAssetLibrary.VikingFjordRaider;
        if (TryAttachGeneratedMonsterMesh(root, vikingAsset, 1.24f))
        {
            return;
        }

        StandardMaterial3D mailMat = CreateFlashableMaterial(new Color(0.30f, 0.32f, 0.36f), 0.65f, 0.44f);
        StandardMaterial3D ironMat = CreateFlashableMaterial(new Color(0.48f, 0.50f, 0.56f), 0.82f, 0.32f);
        StandardMaterial3D furMat = CreateFlashableMaterial(new Color(0.32f, 0.24f, 0.18f), 0.02f, 0.88f);
        StandardMaterial3D skinMat = CreateFlashableMaterial(new Color(0.76f, 0.60f, 0.50f), 0f, 0.72f);
        StandardMaterial3D beardMat = CreateFlashableMaterial(new Color(0.68f, 0.32f, 0.14f), 0f, 0.85f);
        StandardMaterial3D shieldPaintMat = CreateFlashableMaterial(new Color(0.58f, 0.14f, 0.14f), 0.05f, 0.72f);
        StandardMaterial3D woodMat = CreateFlashableMaterial(new Color(0.34f, 0.22f, 0.13f), 0.02f, 0.82f);

        // Boots, Chainmail Hauberk & Fur Shoulder Cloak
        AddPart(root, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.14f, Height = 0.78f }, furMat, new Vector3(-0.19f, 0.39f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.14f, Height = 0.78f }, furMat, new Vector3(0.19f, 0.39f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.72f, 0.88f, 0.42f) }, mailMat, new Vector3(0f, 1.18f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.84f, 0.22f, 0.48f) }, furMat, new Vector3(0f, 1.54f, -0.02f));

        // Head, Braided Red Norse Beard & Spectacle Gjermundbu Viking Helm
        AddPart(root, new SphereMesh { Radius = 0.22f, Height = 0.44f }, skinMat, new Vector3(0f, 1.80f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.28f, 0.30f, 0.16f) }, beardMat, new Vector3(0f, 1.66f, 0.16f));
        AddPart(root, new SphereMesh { Radius = 0.24f, Height = 0.30f }, ironMat, new Vector3(0f, 1.90f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.06f, 0.18f, 0.06f) }, ironMat, new Vector3(0f, 1.80f, 0.22f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.10f, 0.20f, 0.16f) }, ironMat, new Vector3(-0.22f, 1.78f, 0.06f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.10f, 0.20f, 0.16f) }, ironMat, new Vector3(0.22f, 1.78f, 0.06f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.76f, 0.12f, 0.46f) }, furMat, new Vector3(0f, 0.90f, 0f));

        // Round Painted Viking Shield inside animated _shieldPivot so ShieldGuard visibly raises it!
        _shieldPivot = new Node3D { Name = "ShieldPivot", Position = new Vector3(-0.48f, 1.18f, 0.18f), Rotation = new Vector3(0f, 0.35f, 0f) };
        root.AddChild(_shieldPivot);
        AddPart(_shieldPivot, new CylinderMesh { TopRadius = 0.48f, BottomRadius = 0.48f, Height = 0.07f, RadialSegments = 18 }, shieldPaintMat,
            Vector3.Zero, new Vector3(0f, 0f, Mathf.Pi * 0.5f));
        AddPart(_shieldPivot, new TorusMesh { InnerRadius = 0.44f, OuterRadius = 0.50f, Rings = 18, RingSegments = 6 }, ironMat,
            Vector3.Zero, new Vector3(0f, 0f, Mathf.Pi * 0.5f));
        AddPart(_shieldPivot, new SphereMesh { Radius = 0.12f, Height = 0.20f }, ironMat,
            new Vector3(-0.04f, 0f, 0f));

        // Right-Handed Norse Bearded Axe (+Z forward)
        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.46f, 1.42f, 0.08f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.04f, Height = 0.92f }, woodMat,
            new Vector3(0f, -0.22f, 0.30f), new Vector3(0.92f, 0f, 0f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.05f, 0.34f, 0.26f) }, ironMat,
            new Vector3(0f, -0.44f, 0.62f));
    }

    private void BuildDraugrBerserkerMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.DraugrFrostChampion, 1.24f))
        {
            return;
        }

        StandardMaterial3D frostSkinMat = CreateFlashableMaterial(new Color(0.36f, 0.44f, 0.52f), 0.08f, 0.72f);
        StandardMaterial3D darkIronMat = CreateFlashableMaterial(new Color(0.20f, 0.23f, 0.28f), 0.85f, 0.30f);
        StandardMaterial3D bearPeltMat = CreateFlashableMaterial(new Color(0.22f, 0.17f, 0.14f), 0.02f, 0.90f);
        StandardMaterial3D draugrEyeMat = CreateFlashableMaterial(new Color(0.32f, 0.92f, 1.0f), 0f, 0.15f, new Color(0.28f, 0.88f, 1.0f), 3.0f);

        // Towering Frost-Bitten Norse Berserker (1.18x bulk) + Horned Viking Helm + Glowing Draugr Eyes + 2H Dane-Axe
        AddPart(root, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.16f, Height = 0.88f }, bearPeltMat, new Vector3(-0.22f, 0.44f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.16f, Height = 0.88f }, bearPeltMat, new Vector3(0.22f, 0.44f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.88f, 1.04f, 0.48f) }, frostSkinMat, new Vector3(0f, 1.34f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.98f, 0.34f, 0.56f) }, bearPeltMat, new Vector3(0f, 1.72f, -0.04f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.90f, 0.24f, 0.50f) }, darkIronMat, new Vector3(0f, 0.94f, 0f));

        AddPart(root, new SphereMesh { Radius = 0.25f, Height = 0.50f }, frostSkinMat, new Vector3(0f, 2.08f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.27f, Height = 0.34f }, darkIronMat, new Vector3(0f, 2.20f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.045f, Height = 0.09f }, draugrEyeMat, new Vector3(-0.09f, 2.10f, 0.22f));
        AddPart(root, new SphereMesh { Radius = 0.045f, Height = 0.09f }, draugrEyeMat, new Vector3(0.09f, 2.10f, 0.22f));

        // Glowing frost chest runes + spiked iron pauldrons + ragged Draugr war-cloak + curved horns
        AddPart(root, new BoxMesh { Size = new Vector3(0.28f, 0.34f, 0.50f) }, draugrEyeMat, new Vector3(0f, 1.38f, 0.02f));
        AddPart(root, new SphereMesh { Radius = 0.22f, Height = 0.30f }, darkIronMat, new Vector3(-0.48f, 1.72f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.22f, Height = 0.30f }, darkIronMat, new Vector3(0.48f, 1.72f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.76f, 1.15f, 0.08f) }, bearPeltMat, new Vector3(0f, 1.12f, -0.28f));

        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.065f, Height = 0.38f }, darkIronMat, new Vector3(-0.26f, 2.34f, 0.04f), new Vector3(0.25f, 0f, 0.55f));
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.065f, Height = 0.38f }, darkIronMat, new Vector3(0.26f, 2.34f, 0.04f), new Vector3(0.25f, 0f, -0.55f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.54f, 1.62f, 0.10f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.045f, BottomRadius = 0.05f, Height = 1.48f }, bearPeltMat,
            new Vector3(0f, -0.32f, 0.42f), new Vector3(0.96f, 0f, 0f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.07f, 0.62f, 0.42f) }, darkIronMat,
            new Vector3(0f, -0.68f, 0.88f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.09f, 0.56f, 0.10f) }, draugrEyeMat,
            new Vector3(0f, -0.68f, 1.06f));
    }

    private void BuildRimeGeneralMesh(Node3D root)
    {
        // Glowing frost aura ring at feet (kept on both sculpted GLB and procedural mesh).
        _frostAuraRing = new Node3D { Name = "FrostAuraRing", Position = new Vector3(0f, 0.10f, 0f) };
        root.AddChild(_frostAuraRing);
        StandardMaterial3D ringMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = new Color(0.28f, 0.85f, 1.0f, 0.65f)
        };
        MeshInstance3D auraMesh = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 1.35f, OuterRadius = 1.62f, Rings = 24, RingSegments = 8 },
            MaterialOverride = ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _frostAuraRing.AddChild(auraMesh);
        _frostAuraRing.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.32f, 0.85f, 1.0f),
            LightEnergy = 1.8f,
            OmniRange = 5.5f,
            Position = new Vector3(0f, 0.9f, 0f)
        });

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.RimeSwornGeneral, 1.55f))
        {
            return;
        }

        StandardMaterial3D plateMat = CreateFlashableMaterial(new Color(0.18f, 0.24f, 0.34f), 0.82f, 0.28f);
        StandardMaterial3D iceMat = CreateFlashableMaterial(new Color(0.35f, 0.86f, 1.0f), 0.15f, 0.2f, new Color(0.25f, 0.82f, 1.0f), 2.1f);
        StandardMaterial3D cloakMat = CreateFlashableMaterial(new Color(0.12f, 0.16f, 0.24f), 0.08f, 0.84f);

        AddPart(root, new CapsuleMesh { Radius = 0.15f, Height = 0.92f }, plateMat, new Vector3(-0.24f, 0.45f, 0f));
        AddPart(root, new CapsuleMesh { Radius = 0.15f, Height = 0.92f }, plateMat, new Vector3(0.24f, 0.45f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.92f, 1.12f, 0.52f) }, plateMat, new Vector3(0f, 1.42f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.24f, Height = 0.34f }, plateMat, new Vector3(-0.56f, 1.88f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.24f, Height = 0.34f }, plateMat, new Vector3(0.56f, 1.88f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.84f, 1.35f, 0.08f) }, cloakMat, new Vector3(0f, 1.18f, -0.32f));
        AddPart(root, new SphereMesh { Radius = 0.26f }, plateMat, new Vector3(0f, 2.22f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.32f, 0.28f, 0.22f) }, iceMat, new Vector3(0f, 1.50f, 0.20f));

        // Armor visor slit + jagged frost shoulder crystals + hip tassets
        AddPart(root, new BoxMesh { Size = new Vector3(0.32f, 0.08f, 0.10f) }, iceMat, new Vector3(0f, 2.24f, 0.24f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.24f, 0.42f, 0.24f) }, iceMat, new Vector3(-0.66f, 2.12f, 0f), new Vector3(0f, 0f, 0.42f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.24f, 0.42f, 0.24f) }, iceMat, new Vector3(0.66f, 2.12f, 0f), new Vector3(0f, 0f, -0.42f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.34f, 0.44f, 0.10f) }, plateMat, new Vector3(-0.34f, 0.88f, 0.24f), new Vector3(-0.18f, 0f, 0.14f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.34f, 0.44f, 0.10f) }, plateMat, new Vector3(0.34f, 0.88f, 0.24f), new Vector3(-0.18f, 0f, -0.14f));

        // Frost-horned crown.
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.07f, Height = 0.42f }, iceMat, new Vector3(-0.20f, 2.52f, 0f), new Vector3(0f, 0f, 0.35f));
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.07f, Height = 0.42f }, iceMat, new Vector3(0.20f, 2.52f, 0f), new Vector3(0f, 0f, -0.35f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.58f, 1.72f, 0.10f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.10f, 1.52f, 0.26f) }, iceMat, new Vector3(0f, -0.35f, 0.45f), new Vector3(0.95f, 0f, 0f));
    }

    private void BuildVornaBossMesh(Node3D root)
    {
        // Colossal Frost-aura ring at Vorna's base (kept on both sculpted GLB and procedural mesh).
        _frostAuraRing = new Node3D { Name = "VornaAuraRing", Position = new Vector3(0f, 0.14f, 0f) };
        root.AddChild(_frostAuraRing);
        MeshInstance3D ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 4.6f, OuterRadius = 5.4f, Rings = 32, RingSegments = 10 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.24f, 0.80f, 1.0f, 0.56f)
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _frostAuraRing.AddChild(ring);
        _frostAuraRing.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.28f, 0.82f, 1.0f),
            LightEnergy = 4.5f,
            OmniRange = 18.0f,
            Position = new Vector3(0f, 5.5f, 0f)
        });

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.VornaWardenV2Sharp, 3.85f))
        {
            return;
        }

        StandardMaterial3D bogIronMat = CreateFlashableMaterial(new Color(0.14f, 0.15f, 0.18f), 0.86f, 0.32f);
        StandardMaterial3D cloakMat = CreateFlashableMaterial(new Color(0.16f, 0.14f, 0.16f), 0.06f, 0.90f);
        StandardMaterial3D runeCoreMat = CreateFlashableMaterial(new Color(0.25f, 0.86f, 1.0f), 0.1f, 0.2f, new Color(0.25f, 0.86f, 1.0f), 2.8f);
        StandardMaterial3D antlerMat = CreateFlashableMaterial(new Color(0.38f, 0.35f, 0.32f), 0.45f, 0.52f);

        // Colossal armored greaves, rune knee guards, broad chest plate, glowing frost core & tattered war cloak.
        AddPart(root, new CapsuleMesh { Radius = 0.26f, Height = 1.48f }, bogIronMat, new Vector3(-0.46f, 0.72f, 0f));
        AddPart(root, new CapsuleMesh { Radius = 0.26f, Height = 1.48f }, bogIronMat, new Vector3(0.46f, 0.72f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.18f }, runeCoreMat, new Vector3(-0.46f, 0.82f, 0.24f));
        AddPart(root, new SphereMesh { Radius = 0.18f }, runeCoreMat, new Vector3(0.46f, 0.82f, 0.24f));
        AddPart(root, new BoxMesh { Size = new Vector3(1.65f, 1.75f, 0.95f) }, bogIronMat, new Vector3(0f, 2.25f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(1.52f, 2.35f, 0.12f) }, cloakMat, new Vector3(0f, 1.85f, -0.58f));
        AddPart(root, new SphereMesh { Radius = 0.44f }, runeCoreMat, new Vector3(0f, 2.35f, 0.38f));

        // Heavy spiked pauldrons.
        AddPart(root, new SphereMesh { Radius = 0.48f, Height = 0.78f }, bogIronMat, new Vector3(-1.05f, 2.95f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.48f, Height = 0.78f }, bogIronMat, new Vector3(1.05f, 2.95f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.10f, Height = 0.45f }, antlerMat, new Vector3(-1.18f, 3.38f, 0f), new Vector3(0f, 0f, 0.42f));
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.10f, Height = 0.45f }, antlerMat, new Vector3(1.18f, 3.38f, 0f), new Vector3(0f, 0f, -0.42f));

        // Iron-skulled head + glowing eyes.
        AddPart(root, new SphereMesh { Radius = 0.34f, Height = 0.68f }, bogIronMat, new Vector3(0f, 3.44f, 0.08f));
        AddPart(root, new SphereMesh { Radius = 0.08f }, runeCoreMat, new Vector3(-0.14f, 3.45f, 0.38f));
        AddPart(root, new SphereMesh { Radius = 0.08f }, runeCoreMat, new Vector3(0.14f, 3.45f, 0.38f));

        // Towering multi-tine branching iron-elk antlers.
        foreach (int side in new[] { -1, 1 })
        {
            AddPart(root, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.11f, Height = 1.35f }, antlerMat,
                new Vector3(side * 0.42f, 4.10f, -0.05f), new Vector3(-0.15f, 0f, -side * 0.55f));
            AddPart(root, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.07f, Height = 0.92f }, antlerMat,
                new Vector3(side * 0.88f, 4.68f, -0.15f), new Vector3(0.10f, 0f, -side * 0.25f));
            AddPart(root, new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.055f, Height = 0.68f }, antlerMat,
                new Vector3(side * 0.55f, 4.35f, 0.22f), new Vector3(0.55f, 0f, -side * 0.35f));
            AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.048f, Height = 0.58f }, antlerMat,
                new Vector3(side * 1.12f, 5.05f, 0.08f), new Vector3(0.32f, 0f, -side * 0.48f));
        }

        // Colossal bog-iron great-maul.
        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(1.12f, 2.65f, 0.15f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.08f, Height = 2.6f }, antlerMat, new Vector3(0f, -0.45f, 0.55f), new Vector3(0.95f, 0f, 0f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.58f, 0.62f, 0.92f) }, bogIronMat, new Vector3(0f, -1.15f, 1.35f), new Vector3(0.95f, 0f, 0f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.64f, 0.20f, 0.96f) }, runeCoreMat, new Vector3(0f, -1.15f, 1.35f), new Vector3(0.95f, 0f, 0f));
    }

    private void BuildBearMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.KontioGrizzlyBear, 1.75f))
        {
            return;
        }

        StandardMaterial3D furMat = CreateFlashableMaterial(new Color(0.24f, 0.14f, 0.08f), 0.0f, 0.92f);
        StandardMaterial3D snoutMat = CreateFlashableMaterial(new Color(0.36f, 0.24f, 0.15f), 0.0f, 0.85f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(1.0f, 0.62f, 0.14f), 0f, 0.2f, new Color(1.0f, 0.55f, 0.10f), 2.0f);

        // Hulking bear torso, hump, rounded head & claws.
        AddPart(root, new CapsuleMesh { Radius = 0.48f, Height = 1.72f, RadialSegments = 12 }, furMat, new Vector3(0f, 0.98f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.48f }, furMat, new Vector3(0f, 1.38f, 0.35f));
        AddPart(root, new SphereMesh { Radius = 0.32f, Height = 0.54f }, furMat, new Vector3(0f, 1.24f, 0.96f));
        AddPart(root, new CapsuleMesh { Radius = 0.14f, Height = 0.36f }, snoutMat, new Vector3(0f, 1.12f, 1.28f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.09f }, furMat, new Vector3(-0.22f, 1.54f, 0.88f));
        AddPart(root, new SphereMesh { Radius = 0.09f }, furMat, new Vector3(0.22f, 1.54f, 0.88f));
        AddPart(root, new SphereMesh { Radius = 0.055f }, eyeMat, new Vector3(-0.15f, 1.30f, 1.22f));
        AddPart(root, new SphereMesh { Radius = 0.055f }, eyeMat, new Vector3(0.15f, 1.30f, 1.22f));

        Vector3[] legPositions =
        {
            new(-0.34f, 0.38f, 0.54f),
            new(0.34f, 0.38f, 0.54f),
            new(-0.34f, 0.38f, -0.54f),
            new(0.34f, 0.38f, -0.54f)
        };
        foreach (Vector3 lp in legPositions)
        {
            AddPart(root, new CylinderMesh { TopRadius = 0.17f, BottomRadius = 0.14f, Height = 0.76f }, furMat, lp);
        }

        // Bared bear fangs + 3 heavy ivory claws on both front paws
        StandardMaterial3D clawMat = CreateFlashableMaterial(new Color(0.88f, 0.84f, 0.74f), 0.1f, 0.45f);
        AddPart(root, new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.03f, Height = 0.10f }, clawMat, new Vector3(-0.08f, 1.04f, 1.40f), new Vector3(Mathf.Pi, 0f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.01f, BottomRadius = 0.03f, Height = 0.10f }, clawMat, new Vector3(0.08f, 1.04f, 1.40f), new Vector3(Mathf.Pi, 0f, 0f));
        foreach (float px in new[] { -0.34f, 0.34f })
        {
            for (int c = -1; c <= 1; c++)
            {
                AddPart(root, new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.025f, Height = 0.16f }, clawMat,
                    new Vector3(px + (c * 0.09f), 0.07f, 0.72f), new Vector3(1.25f, 0f, 0f));
            }
        }

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.52f, 1.10f, 0.58f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new SphereMesh { Radius = 0.18f, Height = 0.34f }, furMat, new Vector3(0f, -0.22f, 0.24f));
    }

    private void BuildWolverineMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.AhmaWolverine, 1.22f))
        {
            return;
        }

        StandardMaterial3D darkFurMat = CreateFlashableMaterial(new Color(0.14f, 0.13f, 0.16f), 0.0f, 0.90f);
        StandardMaterial3D stripeMat = CreateFlashableMaterial(new Color(0.62f, 0.56f, 0.44f), 0.0f, 0.88f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(0.95f, 0.86f, 0.22f), 0f, 0.2f, new Color(0.95f, 0.82f, 0.18f), 2.3f);

        // Low, compact, ferocious wolverine silhouette with pale shoulder stripe.
        AddPart(root, new CapsuleMesh { Radius = 0.26f, Height = 1.02f, RadialSegments = 10 }, darkFurMat, new Vector3(0f, 0.52f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.28f, Height = 0.34f }, stripeMat, new Vector3(0f, 0.64f, 0.08f));
        AddPart(root, new SphereMesh { Radius = 0.20f, Height = 0.36f }, darkFurMat, new Vector3(0f, 0.62f, 0.60f));
        AddPart(root, new CapsuleMesh { Radius = 0.09f, Height = 0.28f }, stripeMat, new Vector3(0f, 0.56f, 0.82f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.042f }, eyeMat, new Vector3(-0.10f, 0.67f, 0.78f));
        AddPart(root, new SphereMesh { Radius = 0.042f }, eyeMat, new Vector3(0.10f, 0.67f, 0.78f));

        Vector3[] legPositions =
        {
            new(-0.22f, 0.20f, 0.34f),
            new(0.22f, 0.20f, 0.34f),
            new(-0.22f, 0.20f, -0.34f),
            new(0.22f, 0.20f, -0.34f)
        };
        foreach (Vector3 lp in legPositions)
        {
            AddPart(root, new CylinderMesh { TopRadius = 0.085f, BottomRadius = 0.07f, Height = 0.40f }, darkFurMat, lp);
        }
        // Razor frost claws & tufted ears on Ahma Wolverine
        StandardMaterial3D wClawMat = CreateFlashableMaterial(new Color(0.82f, 0.90f, 0.96f), 0.25f, 0.40f);
        foreach (float px in new[] { -0.22f, 0.22f })
        {
            for (int c = -1; c <= 1; c++)
            {
                AddPart(root, new CylinderMesh { TopRadius = 0.006f, BottomRadius = 0.018f, Height = 0.14f }, wClawMat,
                    new Vector3(px + (c * 0.055f), 0.06f, 0.48f), new Vector3(1.22f, 0f, 0f));
            }
        }
        AddPart(root, new SphereMesh { Radius = 0.06f }, darkFurMat, new Vector3(-0.14f, 0.78f, 0.56f));
        AddPart(root, new SphereMesh { Radius = 0.06f }, darkFurMat, new Vector3(0.14f, 0.78f, 0.56f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.18f, 0.16f, 0.38f) }, darkFurMat, new Vector3(0f, 0.58f, -0.62f), new Vector3(-0.30f, 0f, 0f));
    }

    private void BuildCultistMesh(Node3D root)
    {
        // Swelling icy-cyan spell charge orb attached to root so it animates during RangedFrostCast windup even with sculpted GLB!
        _castChargeOrb = new MeshInstance3D
        {
            Name = "CastChargeOrb",
            Mesh = new SphereMesh { Radius = 0.20f, Height = 0.40f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.45f, 0.94f, 1.0f, 0.85f)
            },
            Position = new Vector3(0f, 1.55f, 0.52f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(_castChargeOrb);

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.LouhiFrostCultist, 1.26f))
        {
            return;
        }

        StandardMaterial3D robeMat = CreateFlashableMaterial(new Color(0.16f, 0.12f, 0.26f), 0.08f, 0.82f);
        StandardMaterial3D trimMat = CreateFlashableMaterial(new Color(0.38f, 0.34f, 0.48f), 0.35f, 0.55f);
        StandardMaterial3D frostRuneMat = CreateFlashableMaterial(new Color(0.35f, 0.86f, 1.0f), 0.1f, 0.2f, new Color(0.32f, 0.78f, 1.0f), 2.4f);

        // Tall hooded robe silhouette + bone/frost mask + glowing frost staff.
        AddPart(root, new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.44f, Height = 0.95f }, robeMat, new Vector3(0f, 0.48f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.68f, 0.88f, 0.40f) }, robeMat, new Vector3(0f, 1.32f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.74f, 0.18f, 0.44f) }, trimMat, new Vector3(0f, 1.66f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.26f, Height = 0.48f }, robeMat, new Vector3(0f, 1.98f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.05f }, frostRuneMat, new Vector3(-0.08f, 1.94f, 0.19f));
        AddPart(root, new SphereMesh { Radius = 0.05f }, frostRuneMat, new Vector3(0.08f, 1.94f, 0.19f));
        // Carved antler shaman headdress + glowing shoulder talismans + rune waist tabard
        AddPart(root, new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.045f, Height = 0.42f }, trimMat, new Vector3(-0.16f, 2.24f, 0.02f), new Vector3(0.1f, 0f, 0.48f));
        AddPart(root, new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.045f, Height = 0.42f }, trimMat, new Vector3(0.16f, 2.24f, 0.02f), new Vector3(0.1f, 0f, -0.48f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.18f, 0.24f, 0.18f) }, frostRuneMat, new Vector3(-0.40f, 1.72f, 0f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.18f, 0.24f, 0.18f) }, frostRuneMat, new Vector3(0.40f, 1.72f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.24f, 0.68f, 0.06f) }, frostRuneMat, new Vector3(0f, 0.62f, 0.28f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.45f, 1.48f, 0.10f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.045f, Height = 1.95f }, trimMat, new Vector3(0f, -0.15f, 0.22f), new Vector3(0.35f, 0f, 0f));
        AddPart(_weaponPivot, new PrismMesh { Size = new Vector3(0.22f, 0.34f, 0.22f) }, frostRuneMat, new Vector3(0f, 0.78f, 0.56f), new Vector3(0.35f, 0f, 0f));
        AddPart(_weaponPivot, new TorusMesh { InnerRadius = 0.16f, OuterRadius = 0.19f, Rings = 12, RingSegments = 6 }, trimMat, new Vector3(0f, 0.76f, 0.56f), new Vector3(0.35f, 0f, 0f));
    }

    private void BuildTrainingDummyMesh(Node3D root)
    {
        StandardMaterial3D woodMat = CreateFlashableMaterial(new Color(0.45f, 0.32f, 0.18f), 0f, 0.85f);
        StandardMaterial3D strawMat = CreateFlashableMaterial(new Color(0.76f, 0.64f, 0.36f), 0f, 0.92f);

        AddPart(root, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.14f, Height = 1.90f }, woodMat, new Vector3(0f, 0.95f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(1.15f, 0.14f, 0.14f) }, woodMat, new Vector3(0f, 1.45f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.26f, Height = 0.80f }, strawMat, new Vector3(0f, 1.25f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.22f }, strawMat, new Vector3(0f, 1.85f, 0f));
    }

    private bool TryAttachGeneratedMonsterMesh(
        Node3D root,
        string assetId,
        float uniformScale = 1.0f,
        float yOffset = 0f,
        float yawOffsetRad = 0f)
    {
        Node3D? glbNode = GeneratedAssetLibrary.InstantiateAsset(assetId, Vector3.One * uniformScale, "GeneratedMonsterGlb");
        if (glbNode is null)
        {
            return false;
        }

        glbNode.Position = new Vector3(0f, yOffset, 0f);
        if (MathF.Abs(yawOffsetRad) > 0.001f)
        {
            glbNode.Rotation = new Vector3(0f, yawOffsetRad, 0f);
        }
        CloneFlashableMaterialsRecursive(glbNode);
        root.AddChild(glbNode);
        return true;
    }

    private void CloneFlashableMaterialsRecursive(Node current)
    {
        if (current is MeshInstance3D mi && mi.MaterialOverride is StandardMaterial3D sharedMat)
        {
            var instMat = (StandardMaterial3D)sharedMat.Duplicate(false);
            instMat.RimEnabled = true;
            instMat.Rim = 0.28f;
            instMat.RimTint = 0.42f;
            if (instMat.EmissionEnabled)
            {
                instMat.SetMeta("base_emission", instMat.Emission);
                instMat.SetMeta("base_emission_energy", instMat.EmissionEnergyMultiplier);
            }
            mi.MaterialOverride = instMat;
            _flashMaterials.Add(instMat);
        }

        foreach (Node child in current.GetChildren())
        {
            CloneFlashableMaterialsRecursive(child);
        }
    }

    private void BuildIceMephitMesh(Node3D root)
    {
        _castChargeOrb = new MeshInstance3D
        {
            Name = "CastChargeOrb",
            Mesh = new SphereMesh { Radius = 0.16f, Height = 0.32f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.42f, 0.94f, 1.0f, 0.85f)
            },
            Position = new Vector3(0f, 0.88f, 0.36f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(_castChargeOrb);

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.IceMephit, 1.20f))
        {
            return;
        }

        StandardMaterial3D iceSkinMat = CreateFlashableMaterial(new Color(0.46f, 0.80f, 0.96f), 0.18f, 0.34f);
        StandardMaterial3D crystalMat = CreateFlashableMaterial(new Color(0.62f, 0.94f, 1.0f), 0.22f, 0.18f, new Color(0.32f, 0.88f, 1.0f), 2.2f);
        StandardMaterial3D wingMat = CreateFlashableMaterial(new Color(0.72f, 0.92f, 1.0f), 0.10f, 0.25f);

        // Hovering jagged frost-crystal imp with twin ice wings and pointed horns
        AddPart(root, new CapsuleMesh { Radius = 0.20f, Height = 0.56f, RadialSegments = 10 }, iceSkinMat, new Vector3(0f, 0.78f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.16f }, iceSkinMat, new Vector3(0f, 1.18f, 0.04f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.08f, 0.22f, 0.08f) }, crystalMat, new Vector3(-0.09f, 1.36f, 0.02f), new Vector3(0f, 0f, 0.28f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.08f, 0.22f, 0.08f) }, crystalMat, new Vector3(0.09f, 1.36f, 0.02f), new Vector3(0f, 0f, -0.28f));
        AddPart(root, new SphereMesh { Radius = 0.032f }, crystalMat, new Vector3(-0.06f, 1.20f, 0.16f));
        AddPart(root, new SphereMesh { Radius = 0.032f }, crystalMat, new Vector3(0.06f, 1.20f, 0.16f));
        // Jagged ice wings
        AddPart(root, new BoxMesh { Size = new Vector3(0.48f, 0.30f, 0.04f) }, wingMat, new Vector3(-0.34f, 0.95f, -0.14f), new Vector3(0.15f, -0.32f, 0.25f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.48f, 0.30f, 0.04f) }, wingMat, new Vector3(0.34f, 0.95f, -0.14f), new Vector3(0.15f, 0.32f, -0.25f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.14f, 0.36f, 0.14f) }, crystalMat, new Vector3(0f, 0.38f, 0f), new Vector3(Mathf.Pi, 0f, 0f));
    }

    private void BuildWinterWolfMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.WinterWolf, 1.38f, yawOffsetRad: -Mathf.Pi * 0.5f))
        {
            return;
        }

        StandardMaterial3D snowFurMat = CreateFlashableMaterial(new Color(0.76f, 0.84f, 0.92f), 0.0f, 0.88f);
        StandardMaterial3D iceManeMat = CreateFlashableMaterial(new Color(0.54f, 0.72f, 0.86f), 0.05f, 0.78f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(0.30f, 0.92f, 1.0f), 0f, 0.2f, new Color(0.28f, 0.90f, 1.0f), 2.8f);
        StandardMaterial3D fangMat = CreateFlashableMaterial(new Color(0.92f, 0.95f, 0.98f), 0.08f, 0.35f);

        // Oversized snow-white dire lupine alpha with frost-rimmed hackles and glowing ice eyes
        AddPart(root, new CapsuleMesh { Radius = 0.34f, Height = 1.48f, RadialSegments = 12 }, snowFurMat, new Vector3(0f, 0.84f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.40f, Height = 0.68f, RadialSegments = 12 }, iceManeMat, new Vector3(0f, 0.96f, 0.48f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.18f, 0.18f, 0.72f) }, iceManeMat, new Vector3(0f, 1.16f, 0.10f));
        AddPart(root, new SphereMesh { Radius = 0.26f, Height = 0.50f, RadialSegments = 10 }, snowFurMat, new Vector3(0f, 1.05f, 0.84f));
        AddPart(root, new CapsuleMesh { Radius = 0.12f, Height = 0.42f, RadialSegments = 8 }, snowFurMat, new Vector3(0f, 1.00f, 1.16f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.10f, 0.20f, 0.10f) }, iceManeMat, new Vector3(-0.14f, 1.30f, 0.78f), new Vector3(-0.15f, 0f, 0.18f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.10f, 0.20f, 0.10f) }, iceManeMat, new Vector3(0.14f, 1.30f, 0.78f), new Vector3(-0.15f, 0f, -0.18f));
        AddPart(root, new SphereMesh { Radius = 0.045f }, eyeMat, new Vector3(-0.11f, 1.10f, 1.06f));
        AddPart(root, new SphereMesh { Radius = 0.045f }, eyeMat, new Vector3(0.11f, 1.10f, 1.06f));
        AddPart(root, new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.024f, Height = 0.10f }, fangMat, new Vector3(-0.07f, 0.88f, 1.30f), new Vector3(Mathf.Pi, 0f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.024f, Height = 0.10f }, fangMat, new Vector3(0.07f, 0.88f, 1.30f), new Vector3(Mathf.Pi, 0f, 0f));

        foreach (Vector3 lp in new[]
        {
            new Vector3(-0.26f, 0.36f, 0.48f), new Vector3(0.26f, 0.36f, 0.48f),
            new Vector3(-0.26f, 0.36f, -0.48f), new Vector3(0.26f, 0.36f, -0.48f)
        })
        {
            AddPart(root, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.08f, Height = 0.72f }, snowFurMat, lp);
        }
        AddPart(root, new CapsuleMesh { Radius = 0.10f, Height = 0.56f }, iceManeMat, new Vector3(0f, 0.86f, -0.84f), new Vector3(-0.45f, 0f, 0f));
    }

    private void BuildOwlbearMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.Owlbear, 1.85f))
        {
            return;
        }

        StandardMaterial3D bearFurMat = CreateFlashableMaterial(new Color(0.28f, 0.19f, 0.12f), 0.0f, 0.90f);
        StandardMaterial3D featherMat = CreateFlashableMaterial(new Color(0.52f, 0.44f, 0.34f), 0.0f, 0.84f);
        StandardMaterial3D beakMat = CreateFlashableMaterial(new Color(0.86f, 0.74f, 0.36f), 0.12f, 0.45f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(1.0f, 0.34f, 0.14f), 0f, 0.2f, new Color(1.0f, 0.28f, 0.10f), 2.5f);

        // Barrel-chested bear torso + feathered ruff + owl face & curved golden beak + heavy claw pivot
        AddPart(root, new CapsuleMesh { Radius = 0.50f, Height = 1.48f, RadialSegments = 12 }, bearFurMat, new Vector3(0f, 1.18f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.52f, Height = 0.62f }, featherMat, new Vector3(0f, 1.56f, 0.12f));
        AddPart(root, new SphereMesh { Radius = 0.34f }, featherMat, new Vector3(0f, 1.98f, 0.22f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.14f, 0.24f, 0.14f) }, featherMat, new Vector3(-0.22f, 2.26f, 0.20f), new Vector3(-0.2f, 0f, 0.32f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.14f, 0.24f, 0.14f) }, featherMat, new Vector3(0.22f, 2.26f, 0.20f), new Vector3(-0.2f, 0f, -0.32f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.16f, 0.24f, 0.22f) }, beakMat, new Vector3(0f, 1.94f, 0.56f), new Vector3(Mathf.Pi * 0.55f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.065f }, eyeMat, new Vector3(-0.14f, 2.04f, 0.48f));
        AddPart(root, new SphereMesh { Radius = 0.065f }, eyeMat, new Vector3(0.14f, 2.04f, 0.48f));
        AddPart(root, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.15f, Height = 0.78f }, bearFurMat, new Vector3(-0.30f, 0.39f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.15f, Height = 0.78f }, bearFurMat, new Vector3(0.30f, 0.39f, 0f));
        AddPart(root, new CapsuleMesh { Radius = 0.16f, Height = 0.74f }, featherMat, new Vector3(-0.56f, 1.24f, 0.14f), new Vector3(0.35f, 0f, 0.25f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.58f, 1.38f, 0.16f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CapsuleMesh { Radius = 0.16f, Height = 0.78f }, featherMat, new Vector3(0f, -0.24f, 0.20f), new Vector3(0.75f, 0f, 0f));
        for (int c = -1; c <= 1; c++)
        {
            AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.025f, Height = 0.22f }, beakMat,
                new Vector3(c * 0.07f, -0.56f, 0.42f), new Vector3(1.15f, 0f, 0f));
        }
    }

    private void BuildBansheeMesh(Node3D root)
    {
        _castChargeOrb = new MeshInstance3D
        {
            Name = "CastChargeOrb",
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.64f, 0.54f, 1.0f, 0.85f)
            },
            Position = new Vector3(0f, 1.56f, 0.44f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(_castChargeOrb);

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.Banshee, 1.26f))
        {
            return;
        }

        StandardMaterial3D shroudMat = CreateFlashableMaterial(new Color(0.24f, 0.26f, 0.42f), 0.05f, 0.70f);
        StandardMaterial3D wispMat = CreateFlashableMaterial(new Color(0.58f, 0.76f, 1.0f), 0.10f, 0.20f, new Color(0.52f, 0.56f, 1.0f), 2.5f);

        // Hovering tattered spectral shroud + hollow wailing visage + trailing spirit ribbons
        AddPart(root, new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.52f, Height = 1.25f }, shroudMat, new Vector3(0f, 0.85f, 0f));
        AddPart(root, new CapsuleMesh { Radius = 0.22f, Height = 0.62f }, shroudMat, new Vector3(0f, 1.48f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.18f }, wispMat, new Vector3(0f, 1.92f, 0.02f));
        AddPart(root, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.22f, Height = 0.42f }, shroudMat, new Vector3(0f, 2.02f, -0.05f), new Vector3(-0.20f, 0f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.10f, 0.82f, 0.06f) }, wispMat, new Vector3(-0.34f, 1.15f, -0.18f), new Vector3(0.22f, 0f, 0.24f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.10f, 0.82f, 0.06f) }, wispMat, new Vector3(0.34f, 1.15f, -0.18f), new Vector3(0.22f, 0f, -0.24f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.12f, 0.75f, 0.10f) }, wispMat, new Vector3(-0.32f, 1.38f, 0.26f), new Vector3(0.85f, 0f, 0.22f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.12f, 0.75f, 0.10f) }, wispMat, new Vector3(0.32f, 1.38f, 0.26f), new Vector3(0.85f, 0f, -0.22f));
    }

    private void BuildFrostTrollMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.FrostTroll, 1.90f))
        {
            return;
        }

        StandardMaterial3D hideMat = CreateFlashableMaterial(new Color(0.26f, 0.38f, 0.36f), 0.05f, 0.78f);
        StandardMaterial3D iceSpikeMat = CreateFlashableMaterial(new Color(0.56f, 0.90f, 1.0f), 0.20f, 0.25f, new Color(0.25f, 0.78f, 0.96f), 1.4f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(0.36f, 1.0f, 0.56f), 0f, 0.2f, new Color(0.28f, 0.95f, 0.48f), 2.4f);

        // Gangly hunched frost-troll with long clawed arms, dorsal ice spines, jutting tusks & regeneration green eyes
        AddPart(root, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.14f, Height = 1.15f }, hideMat, new Vector3(-0.26f, 0.57f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.14f, Height = 1.15f }, hideMat, new Vector3(0.26f, 0.57f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.96f, 1.22f, 0.56f) }, hideMat, new Vector3(0f, 1.62f, 0f), new Vector3(0.14f, 0f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.28f }, hideMat, new Vector3(0f, 2.38f, 0.18f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.12f, 0.22f, 0.20f) }, hideMat, new Vector3(0f, 2.34f, 0.44f));
        AddPart(root, new SphereMesh { Radius = 0.05f }, eyeMat, new Vector3(-0.10f, 2.44f, 0.42f));
        AddPart(root, new SphereMesh { Radius = 0.05f }, eyeMat, new Vector3(0.10f, 2.44f, 0.42f));
        // Dorsal ice spines
        AddPart(root, new PrismMesh { Size = new Vector3(0.18f, 0.42f, 0.18f) }, iceSpikeMat, new Vector3(-0.34f, 2.28f, -0.14f), new Vector3(-0.45f, 0f, 0.22f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.18f, 0.42f, 0.18f) }, iceSpikeMat, new Vector3(0.34f, 2.28f, -0.14f), new Vector3(-0.45f, 0f, -0.22f));
        AddPart(root, new PrismMesh { Size = new Vector3(0.18f, 0.46f, 0.18f) }, iceSpikeMat, new Vector3(0f, 2.02f, -0.34f), new Vector3(-0.68f, 0f, 0f));
        // Left long arm
        AddPart(root, new CapsuleMesh { Radius = 0.14f, Height = 1.15f }, hideMat, new Vector3(-0.62f, 1.48f, 0.12f), new Vector3(0.28f, 0f, 0.14f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.64f, 1.88f, 0.12f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CapsuleMesh { Radius = 0.14f, Height = 1.12f }, hideMat, new Vector3(0f, -0.40f, 0.14f), new Vector3(0.55f, 0f, 0f));
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.06f, Height = 1.15f }, iceSpikeMat, new Vector3(0f, -0.68f, 0.56f), new Vector3(1.05f, 0f, 0f));
    }

    private void BuildFrostGiantMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.FrostGiant, 1.95f))
        {
            return;
        }

        StandardMaterial3D jotunnSkinMat = CreateFlashableMaterial(new Color(0.42f, 0.56f, 0.72f), 0.10f, 0.68f);
        StandardMaterial3D ironPlateMat = CreateFlashableMaterial(new Color(0.18f, 0.22f, 0.28f), 0.85f, 0.30f);
        StandardMaterial3D frostBeardMat = CreateFlashableMaterial(new Color(0.84f, 0.90f, 0.96f), 0.05f, 0.72f);
        StandardMaterial3D runeGlowMat = CreateFlashableMaterial(new Color(0.30f, 0.90f, 1.0f), 0.15f, 0.2f, new Color(0.26f, 0.86f, 1.0f), 2.5f);

        // Colossal Nordic Jotunn warrior in iron mail with braided frost-white beard, horned helm & massive greataxe
        AddPart(root, new CapsuleMesh { Radius = 0.24f, Height = 1.42f }, ironPlateMat, new Vector3(-0.42f, 0.70f, 0f));
        AddPart(root, new CapsuleMesh { Radius = 0.24f, Height = 1.42f }, ironPlateMat, new Vector3(0.42f, 0.70f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(1.52f, 1.56f, 0.86f) }, jotunnSkinMat, new Vector3(0f, 2.15f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(1.58f, 0.68f, 0.90f) }, ironPlateMat, new Vector3(0f, 1.82f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.42f, Height = 0.68f }, ironPlateMat, new Vector3(-0.96f, 2.75f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.42f, Height = 0.68f }, ironPlateMat, new Vector3(0.96f, 2.75f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.32f }, jotunnSkinMat, new Vector3(0f, 3.22f, 0.06f));
        AddPart(root, new SphereMesh { Radius = 0.34f, Height = 0.38f }, ironPlateMat, new Vector3(0f, 3.36f, 0.06f));
        // Braided frost beard & helmet horns
        AddPart(root, new PrismMesh { Size = new Vector3(0.32f, 0.56f, 0.22f) }, frostBeardMat, new Vector3(0f, 2.86f, 0.36f), new Vector3(Mathf.Pi, 0f, 0f));
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.08f, Height = 0.56f }, frostBeardMat, new Vector3(-0.34f, 3.56f, 0.06f), new Vector3(0.2f, 0f, 0.55f));
        AddPart(root, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.08f, Height = 0.56f }, frostBeardMat, new Vector3(0.34f, 3.56f, 0.06f), new Vector3(0.2f, 0f, -0.55f));
        AddPart(root, new SphereMesh { Radius = 0.065f }, runeGlowMat, new Vector3(-0.12f, 3.24f, 0.34f));
        AddPart(root, new SphereMesh { Radius = 0.065f }, runeGlowMat, new Vector3(0.12f, 3.24f, 0.34f));
        AddPart(root, new CapsuleMesh { Radius = 0.20f, Height = 1.25f }, jotunnSkinMat, new Vector3(-0.96f, 2.02f, 0.08f));

        _weaponPivot = new Node3D { Name = "WeaponPivot", Position = new Vector3(0.98f, 2.48f, 0.14f) };
        root.AddChild(_weaponPivot);
        AddPart(_weaponPivot, new CylinderMesh { TopRadius = 0.065f, BottomRadius = 0.075f, Height = 2.45f }, ironPlateMat, new Vector3(0f, -0.45f, 0.48f), new Vector3(0.95f, 0f, 0f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.12f, 0.92f, 0.62f) }, ironPlateMat, new Vector3(0f, -1.02f, 1.18f));
        AddPart(_weaponPivot, new BoxMesh { Size = new Vector3(0.14f, 0.84f, 0.14f) }, runeGlowMat, new Vector3(0f, -1.02f, 1.44f));
    }

    private void AttachMonsterAuraRing(
        Node3D root,
        string name,
        float innerRadius,
        float outerRadius,
        Color ringColor,
        Color lightColor,
        float lightEnergy,
        float lightRange,
        float lightY)
    {
        var ringPivot = new Node3D { Name = name, Position = new Vector3(0f, 0.10f, 0f) };
        root.AddChild(ringPivot);
        _frostAuraRing = ringPivot;
        ringPivot.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = innerRadius, OuterRadius = outerRadius, Rings = 24, RingSegments = 8 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = ringColor
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        ringPivot.AddChild(new OmniLight3D
        {
            LightColor = lightColor,
            LightEnergy = lightEnergy,
            OmniRange = lightRange,
            Position = new Vector3(0f, lightY, 0f)
        });
    }

    private void BuildWerewolfBerserkerMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.WerewolfBerserker, 1.85f))
        {
            return;
        }

        StandardMaterial3D peltMat = CreateFlashableMaterial(new Color(0.22f, 0.18f, 0.17f), 0.02f, 0.88f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(1.0f, 0.25f, 0.16f), 0f, 0.2f, new Color(1.0f, 0.20f, 0.12f), 2.5f);
        AddPart(root, new CapsuleMesh { Radius = 0.42f, Height = 1.65f }, peltMat, new Vector3(0f, 1.25f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.26f }, peltMat, new Vector3(0f, 2.25f, 0.16f));
        AddPart(root, new SphereMesh { Radius = 0.05f }, eyeMat, new Vector3(-0.10f, 2.28f, 0.40f));
        AddPart(root, new SphereMesh { Radius = 0.05f }, eyeMat, new Vector3(0.10f, 2.28f, 0.40f));
    }

    private void BuildBarrowWightMesh(Node3D root)
    {
        AttachMonsterAuraRing(root, "WightAuraRing", 1.15f, 1.40f,
            new Color(0.62f, 0.42f, 1.0f, 0.56f), new Color(0.64f, 0.46f, 1.0f), 1.8f, 6.0f, 1.4f);
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.BarrowWight, 1.85f))
        {
            return;
        }

        StandardMaterial3D shroudMat = CreateFlashableMaterial(new Color(0.20f, 0.22f, 0.30f), 0.22f, 0.72f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(0.52f, 0.88f, 1.0f), 0f, 0.2f, new Color(0.45f, 0.85f, 1.0f), 2.4f);
        AddPart(root, new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.42f, Height = 1.75f }, shroudMat, new Vector3(0f, 0.92f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.24f }, eyeMat, new Vector3(0f, 2.02f, 0.05f));
    }

    private void BuildRevenantKnightMesh(Node3D root)
    {
        AttachMonsterAuraRing(root, "RevenantAuraRing", 1.35f, 1.62f,
            new Color(0.28f, 0.80f, 1.0f, 0.60f), new Color(0.32f, 0.82f, 1.0f), 2.1f, 7.0f, 1.6f);
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.RevenantKnight, 2.15f))
        {
            return;
        }

        StandardMaterial3D plateMat = CreateFlashableMaterial(new Color(0.16f, 0.20f, 0.28f), 0.80f, 0.32f);
        StandardMaterial3D runeMat = CreateFlashableMaterial(new Color(0.32f, 0.86f, 1.0f), 0.1f, 0.2f, new Color(0.28f, 0.82f, 1.0f), 2.4f);
        AddPart(root, new BoxMesh { Size = new Vector3(1.05f, 1.45f, 0.56f) }, plateMat, new Vector3(0f, 1.55f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.28f }, runeMat, new Vector3(0f, 2.48f, 0f));
    }

    private void BuildAbominableYetiMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.AbominableYeti, 1.95f))
        {
            return;
        }

        StandardMaterial3D yetiFurMat = CreateFlashableMaterial(new Color(0.76f, 0.82f, 0.88f), 0.02f, 0.90f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(0.32f, 0.88f, 1.0f), 0f, 0.2f, new Color(0.28f, 0.86f, 1.0f), 2.5f);
        AddPart(root, new CapsuleMesh { Radius = 0.72f, Height = 2.65f }, yetiFurMat, new Vector3(0f, 1.95f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.42f }, yetiFurMat, new Vector3(0f, 3.45f, 0.18f));
        AddPart(root, new SphereMesh { Radius = 0.08f }, eyeMat, new Vector3(-0.14f, 3.50f, 0.55f));
        AddPart(root, new SphereMesh { Radius = 0.08f }, eyeMat, new Vector3(0.14f, 3.50f, 0.55f));
    }

    private void BuildFrostTreantMesh(Node3D root)
    {
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.FrostTreant, 1.80f))
        {
            return;
        }

        StandardMaterial3D barkMat = CreateFlashableMaterial(new Color(0.20f, 0.24f, 0.20f), 0.04f, 0.90f);
        StandardMaterial3D frostMat = CreateFlashableMaterial(new Color(0.36f, 0.92f, 0.64f), 0.1f, 0.2f, new Color(0.28f, 0.86f, 0.58f), 2.2f);
        AddPart(root, new CylinderMesh { TopRadius = 0.62f, BottomRadius = 0.92f, Height = 4.2f }, barkMat, new Vector3(0f, 2.15f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.35f }, frostMat, new Vector3(0f, 2.95f, 0.65f));
    }

    private void BuildIceDevilMesh(Node3D root)
    {
        AttachMonsterAuraRing(root, "IceDevilAuraRing", 1.75f, 2.08f,
            new Color(0.26f, 0.86f, 1.0f, 0.64f), new Color(0.30f, 0.88f, 1.0f), 2.6f, 9.0f, 2.4f);
        _castChargeOrb = new MeshInstance3D
        {
            Name = "CastChargeOrb",
            Mesh = new SphereMesh { Radius = 0.32f, Height = 0.64f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.38f, 0.92f, 1.0f, 0.88f)
            },
            Position = new Vector3(0f, 3.4f, 0.9f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(_castChargeOrb);

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.IceDevil, 1.95f))
        {
            return;
        }

        StandardMaterial3D chitinMat = CreateFlashableMaterial(new Color(0.36f, 0.68f, 0.86f), 0.24f, 0.36f);
        StandardMaterial3D glowMat = CreateFlashableMaterial(new Color(0.40f, 0.94f, 1.0f), 0.1f, 0.2f, new Color(0.34f, 0.88f, 1.0f), 2.5f);
        AddPart(root, new CapsuleMesh { Radius = 0.58f, Height = 2.6f }, chitinMat, new Vector3(0f, 1.9f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.32f }, glowMat, new Vector3(0f, 3.35f, 0.15f));
    }

    private void BuildRemorhazMesh(Node3D root)
    {
        AttachMonsterAuraRing(root, "RemorhazAuraRing", 1.95f, 2.30f,
            new Color(1.0f, 0.42f, 0.14f, 0.64f), new Color(1.0f, 0.44f, 0.16f), 2.8f, 10.0f, 2.2f);
        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.Remorhaz, 1.95f))
        {
            return;
        }

        StandardMaterial3D shellMat = CreateFlashableMaterial(new Color(0.24f, 0.38f, 0.52f), 0.25f, 0.40f);
        StandardMaterial3D magmaMat = CreateFlashableMaterial(new Color(1.0f, 0.45f, 0.12f), 0.1f, 0.2f, new Color(1.0f, 0.42f, 0.10f), 2.8f);
        AddPart(root, new CapsuleMesh { Radius = 0.72f, Height = 3.2f }, shellMat, new Vector3(0f, 1.8f, 0f));
        AddPart(root, new BoxMesh { Size = new Vector3(0.45f, 2.2f, 0.65f) }, magmaMat, new Vector3(0f, 2.2f, -0.35f));
    }

    private void BuildYoungWhiteDragonMesh(Node3D root)
    {
        AttachMonsterAuraRing(root, "DragonAuraRing", 2.35f, 2.75f,
            new Color(0.32f, 0.90f, 1.0f, 0.66f), new Color(0.35f, 0.90f, 1.0f), 3.2f, 12.0f, 2.8f);
        _castChargeOrb = new MeshInstance3D
        {
            Name = "CastChargeOrb",
            Mesh = new SphereMesh { Radius = 0.38f, Height = 0.76f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(0.45f, 0.95f, 1.0f, 0.90f)
            },
            Position = new Vector3(0f, 3.8f, 1.4f),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        root.AddChild(_castChargeOrb);

        if (TryAttachGeneratedMonsterMesh(root, GeneratedAssetLibrary.YoungWhiteDragon, 2.10f))
        {
            return;
        }

        StandardMaterial3D scaleMat = CreateFlashableMaterial(new Color(0.76f, 0.86f, 0.94f), 0.18f, 0.42f);
        StandardMaterial3D eyeMat = CreateFlashableMaterial(new Color(0.32f, 0.92f, 1.0f), 0.1f, 0.2f, new Color(0.28f, 0.88f, 1.0f), 2.8f);
        AddPart(root, new CapsuleMesh { Radius = 0.82f, Height = 2.8f }, scaleMat, new Vector3(0f, 2.1f, 0f));
        AddPart(root, new SphereMesh { Radius = 0.44f }, eyeMat, new Vector3(0f, 3.8f, 0.85f));
    }

    private static void AddPart(
        Node3D parent,
        Mesh mesh,
        Material material,
        Vector3 position,
        Vector3? rotationEuler = null)
    {
        MeshInstance3D part = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
            Rotation = rotationEuler ?? Vector3.Zero
        };
        parent.AddChild(part);
    }

    private void BuildOverheadHud(float heightY)
    {
        _hudAnchor = new Node3D
        {
            Name = "OverheadHud",
            Position = new Vector3(0f, heightY, 0f)
        };
        AddChild(_hudAnchor);

        _nameLabel = new Label3D
        {
            Name = "NameTag",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = false,
            FontSize = Archetype == EnemyArchetype.VornaGateWarden ? 44 : (Archetype == EnemyArchetype.TrainingDummy ? 20 : 23),
            OutlineSize = 6,
            PixelSize = Archetype == EnemyArchetype.VornaGateWarden ? 0.010f : (Archetype == EnemyArchetype.TrainingDummy ? 0.0052f : 0.0064f),
            OutlineModulate = new Color(0.03f, 0.03f, 0.05f, 0.95f),
            Position = new Vector3(0f, 0.24f, 0f)
        };
        _hudAnchor.AddChild(_nameLabel);
        RefreshNameplateThreatDisplay(GameSession.Instance?.ActiveCharacter?.Level ?? 1);

        // Camera-facing 3D health bar backing + fill (+Z faces the camera, occluded cleanly by hills & trees!).
        MeshInstance3D bgBar = new MeshInstance3D
        {
            Name = "HpBack",
            Mesh = new BoxMesh { Size = new Vector3(_hpBarWidth + 0.06f, 0.12f, 0.02f) },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NoDepthTest = false,
                AlbedoColor = new Color(0.08f, 0.08f, 0.10f, 0.88f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _hudAnchor.AddChild(bgBar);

        Color fillColor = IsRareMonster
            ? new Color(1.0f, 0.76f, 0.16f)
            : Archetype switch
            {
                EnemyArchetype.VornaGateWarden => new Color(0.88f, 0.16f, 0.16f),
                EnemyArchetype.RimeSwornGeneral or EnemyArchetype.FrostGiant
                    or EnemyArchetype.IceDevil or EnemyArchetype.YoungWhiteDragon
                    or EnemyArchetype.RevenantKnight or EnemyArchetype.AbominableYeti => new Color(0.24f, 0.72f, 0.98f),
                EnemyArchetype.Remorhaz => new Color(1.0f, 0.42f, 0.14f),
                EnemyArchetype.Banshee or EnemyArchetype.BarrowWight => new Color(0.68f, 0.44f, 0.98f),
                EnemyArchetype.FrostTroll or EnemyArchetype.FrostTreant => new Color(0.28f, 0.86f, 0.46f),
                EnemyArchetype.TrainingDummy => new Color(0.85f, 0.68f, 0.22f),
                _ => new Color(0.84f, 0.20f, 0.20f)
            };

        _hpBarFill = new MeshInstance3D
        {
            Name = "HpFill",
            Mesh = new BoxMesh { Size = new Vector3(_hpBarWidth, 0.08f, 0.022f) },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                NoDepthTest = false,
                AlbedoColor = fillColor
            },
            Position = new Vector3(0f, 0f, 0.015f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _hudAnchor.AddChild(_hpBarFill);
    }

    private void RefreshNameplateThreatDisplay(int playerLevel)
    {
        _lastKnownPlayerLevel = playerLevel;
        if (_nameLabel is null || !IsInstanceValid(_nameLabel))
        {
            return;
        }

        if (Archetype == EnemyArchetype.TrainingDummy)
        {
            _nameLabel.Text = DisplayName;
            _nameLabel.Modulate = new Color(0.95f, 0.80f, 0.32f);
            return;
        }

        int diff = EnemyLevel - playerLevel;
        string prefix = diff >= 5
            ? "☠ [SKULL] "
            : diff >= 3
                ? "[DEADLY] "
                : diff >= 2
                    ? "[DANGER] "
                    : string.Empty;

        string roleSuffix = IsRareMonster
            ? " [★ RARE]"
            : Archetype switch
            {
                EnemyArchetype.VornaGateWarden => " [BOSS]",
                EnemyArchetype.RimeSwornGeneral or EnemyArchetype.DraugrBerserker
                    or EnemyArchetype.FrostTroll or EnemyArchetype.FrostGiant
                    or EnemyArchetype.RevenantKnight or EnemyArchetype.AbominableYeti
                    or EnemyArchetype.FrostTreant or EnemyArchetype.IceDevil
                    or EnemyArchetype.Remorhaz or EnemyArchetype.YoungWhiteDragon => " [ELITE]",
                _ => string.Empty
            };

        Color threatColor = IsRareMonster && diff < 3
            ? new Color(1.0f, 0.84f, 0.28f)
            : diff switch
            {
                >= 5 => new Color(1.0f, 0.16f, 0.36f),
                >= 3 => new Color(1.0f, 0.25f, 0.22f),
                >= 2 => new Color(1.0f, 0.56f, 0.18f),
                >= -1 => new Color(0.95f, 0.92f, 0.84f),
                >= -3 => new Color(0.45f, 0.86f, 0.52f),
                _ => new Color(0.60f, 0.64f, 0.70f)
            };

        var affixTags = new List<string>(2);
        AddAffixTag(affixTags, ChampionAffix);
        if (SecondaryAffix != ChampionAffix)
        {
            AddAffixTag(affixTags, SecondaryAffix);
        }
        string affixLine = affixTags.Count > 0 ? $"\n<{string.Join(" • ", affixTags)}>" : string.Empty;

        _nameLabel.Text = $"{prefix}{DisplayName} [Lv {EnemyLevel}]{roleSuffix}{affixLine}";
        _nameLabel.Modulate = threatColor;
    }

    private static void AddAffixTag(List<string> list, ChampionAffixKind kind)
    {
        string? t = kind switch
        {
            ChampionAffixKind.Frostbound => "Frostbound",
            ChampionAffixKind.BogIronPlated => "Bog-Iron Plated",
            ChampionAffixKind.Swiftstalker => "Swiftstalker",
            ChampionAffixKind.Bloodthirsty => "Bloodthirsty",
            ChampionAffixKind.Stormcharged => "Stormcharged",
            _ => null
        };
        if (t is not null)
        {
            list.Add(t);
        }
    }

    private void UpdateHealthBarVisual()
    {
        if (_hpBarFill is null || !IsInstanceValid(_hpBarFill))
        {
            return;
        }

        float ratio = MaxHealth > 0f ? Mathf.Clamp(CurrentHealth / MaxHealth, 0f, 1f) : 0f;
        _hpBarFill.Scale = new Vector3(Mathf.Max(0.001f, ratio), 1f, 1f);
        // When +Z faces the camera, -X is screen-left so shrinking shifts center toward -X.
        _hpBarFill.Position = new Vector3(-_hpBarWidth * (1f - ratio) * 0.5f, 0f, 0.015f);
        _hpBarFill.Visible = ratio > 0.001f;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }
}
