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
/// Interactive 3D Corrupted Blood-Tower / Kalma Spire survival event (<c>[E]</c> to unseal).
/// Starts a frantic <b>60-second (1:00) Endless Wave Survival Trial</b>: clearing each wave immediately summons
/// the next escalating wave (with a Named <c>[★ RARE]</c> Warlord on Wave 6). Surviving the full minute with
/// <b>at least 6 waves cleared</b> purifies the tower and spawns an interactive 3D <b>Corrupted Mastery Chest</b>!
/// </summary>
public partial class CursedCairnEvent3D : Node3D
{
    public const float InteractRadius = 4.6f;
    public const float SurvivalDurationSeconds = 60.0f;
    public const int RequiredWavesForChest = 6;
    private const float AbandonRadiusMeters = 56.0f;
    private const float RepeatCooldownSeconds = 75.0f;

    private enum CairnState
    {
        SealedReady = 0,
        SurvivalActive = 1,
        Purified = 2
    }

    /// <summary>
    /// Structured snapshot for the top-center Corrupted Tower HUD timer bar, wave checkpoints, and incoming wave preview.
    /// </summary>
    public readonly record struct CorruptedTowerHudState(
        bool IsVisible,
        bool IsPostTrialResult,
        string TowerTitle,
        float RemainingSeconds,
        float TotalSeconds,
        int WavesCleared,
        int RequiredWaves,
        int CurrentWave,
        int AliveInCurrentWave,
        string CurrentWaveSummary,
        string NextWavePreview,
        bool MasteryReached,
        string? PostTrialMessage);

    /// <summary>
    /// Live structured HUD state published while any Corrupted Tower survival trial (or 7s post-trial result banner) is active.
    /// </summary>
    public static CorruptedTowerHudState ActiveHudState { get; private set; }

    /// <summary>
    /// Live HUD status line published while any Corrupted Tower 60s survival trial is active.
    /// </summary>
    public static string? ActiveSurvivalHudBanner { get; private set; }

    /// <summary>
    /// True when the active survival trial has already reached the 6-wave Mastery Chest threshold.
    /// </summary>
    public static bool ActiveSurvivalMasteryReached { get; private set; }

    private static CursedCairnEvent3D? _hudOwner;

    private readonly List<EnemyAgent3D> _activeWaveEnemies = new();
    private StandardMaterial3D? _runeCoreMat;
    private MeshInstance3D? _floatingSkullShard;
    private OmniLight3D? _glowLight;
    private Label3D? _label3D;
    private StaticBody3D? _towerStaticBody;
    private RunicCache3D? _spawnedMasteryChest;

    private CairnState _state = CairnState.SealedReady;
    private float _remainingSeconds;
    private float _repeatCooldownRemaining;
    private int _sessionClearCount;
    private float _postTrialBannerTimer;
    private string? _postTrialMessage;
    private bool _postTrialMasterySuccess;
    private int _currentWaveNumber;
    private int _wavesCleared;
    private float _animTime;
    private bool _subscribed;

    public string CairnId { get; private set; } = "cairn_default";
    public string DisplayTitle { get; private set; } = "Corrupted Kalma Spire";
    public int AreaLevel { get; private set; } = 5;
    public RunicCache3D? SpawnedMasteryChest => _spawnedMasteryChest;

    public bool IsPurifiedForActiveHero
    {
        get
        {
            CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
            return c?.CompletedCairnIds is not null && c.CompletedCairnIds.Contains(CairnId);
        }
    }

    public bool CanTrigger => _state == CairnState.SealedReady;

    public static CursedCairnEvent3D Create(string cairnId, string title, int areaLevel, Vector3 worldPos, float yaw = 0f)
    {
        string upgradedTitle = title.Replace("Cursed Cairn", "Corrupted Tower", StringComparison.Ordinal);
        return new CursedCairnEvent3D
        {
            Name = $"CursedCairn_{cairnId}",
            CairnId = cairnId,
            DisplayTitle = upgradedTitle,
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
        if (_hudOwner == this)
        {
            ClearGlobalHudState();
        }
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
            float speed = _state == CairnState.SurvivalActive ? 4.8f : 1.8f;
            _floatingSkullShard.Position = new Vector3(0f, 4.35f + MathF.Sin(_animTime * speed) * 0.16f, 0f);
            _floatingSkullShard.Rotation = new Vector3(0.42f, _animTime * speed * 0.85f, 0.30f);
        }

        if (_postTrialBannerTimer > 0f && _state != CairnState.SurvivalActive)
        {
            _postTrialBannerTimer = MathF.Max(0f, _postTrialBannerTimer - dt);
            bool chestAlreadyLooted = _postTrialMasterySuccess &&
                _spawnedMasteryChest is not null &&
                IsInstanceValid(_spawnedMasteryChest) &&
                _spawnedMasteryChest.IsOpenedForActiveHero;

            if (_postTrialBannerTimer <= 0f || chestAlreadyLooted)
            {
                _postTrialBannerTimer = 0f;
                if (_hudOwner == this)
                {
                    ClearGlobalHudState();
                }
            }
            else if (_hudOwner == this)
            {
                ActiveHudState = new CorruptedTowerHudState(
                    IsVisible: true,
                    IsPostTrialResult: true,
                    TowerTitle: DisplayTitle,
                    RemainingSeconds: _postTrialMasterySuccess ? SurvivalDurationSeconds : 0f,
                    TotalSeconds: SurvivalDurationSeconds,
                    WavesCleared: _wavesCleared,
                    RequiredWaves: RequiredWavesForChest,
                    CurrentWave: _currentWaveNumber,
                    AliveInCurrentWave: 0,
                    CurrentWaveSummary: _postTrialMasterySuccess
                        ? $"Cleared {_wavesCleared} Waves in 1:00 — Golden Mastery Chest Unsealed!"
                        : $"Cleared {_wavesCleared} / {RequiredWavesForChest} Waves in 1:00",
                    NextWavePreview: _postTrialMessage ?? "",
                    MasteryReached: _postTrialMasterySuccess,
                    PostTrialMessage: _postTrialMessage);
            }
        }

        if (_state == CairnState.Purified && _repeatCooldownRemaining > 0f)
        {
            _repeatCooldownRemaining = MathF.Max(0f, _repeatCooldownRemaining - dt);
            if (_repeatCooldownRemaining <= 0f)
            {
                _state = CairnState.SealedReady;
                SyncVisuals();
            }
        }

        if (_state != CairnState.SurvivalActive)
        {
            return;
        }

        PlayerController3D? player = PlayerController3D.Instance;
        if (player is null || !IsInstanceValid(player) || !player.IsAlive ||
            new Vector2(player.GlobalPosition.X - GlobalPosition.X, player.GlobalPosition.Z - GlobalPosition.Z).Length() > AbandonRadiusMeters)
        {
            ResetEncounterOnAbandon();
            return;
        }

        _remainingSeconds = MathF.Max(0f, _remainingSeconds - dt);
        int aliveCount = CountRemainingWaveEnemies();

        // As soon as a wave is wiped out and time remains, immediately unleash the next wave!
        if (aliveCount == 0 && _remainingSeconds > 0.15f)
        {
            _wavesCleared++;
            if (_wavesCleared == RequiredWavesForChest)
            {
                NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 0.95f);
                GameSession.Instance?.PostNotification(
                    $"★ {DisplayTitle}: 6/6 WAVES CLEARED! Mastery Chest Unlocked — Survive the timer for bonus spoils!");
            }

            _currentWaveNumber = _wavesCleared + 1;
            SpawnWave(_currentWaveNumber);
            CombatVfxFactory.SpawnAuraPulse(
                GetParent() ?? this,
                player,
                GlobalPosition + new Vector3(0f, 0.35f, 0f),
                5.4f,
                _wavesCleared >= RequiredWavesForChest ? new Color(1.0f, 0.78f, 0.22f) : new Color(1.0f, 0.32f, 0.16f),
                0.70f,
                1);
            NordicAudioService.Play(NordicSfxKind.WarHornAmbush, 0.50f);
            aliveCount = CountRemainingWaveEnemies();
        }

        int secsLeft = Mathf.CeilToInt(_remainingSeconds);
        string timeStr = $"{secsLeft / 60}:{secsLeft % 60:00}";
        bool masteryMet = _wavesCleared >= RequiredWavesForChest;
        ActiveSurvivalMasteryReached = masteryMet;

        string masteryTag = masteryMet
            ? $"★ MASTERY UNLOCKED ({_wavesCleared}/{RequiredWavesForChest} Waves!)"
            : $"Waves Cleared: {_wavesCleared} / {RequiredWavesForChest} (Need 6 for Chest)";

        string curWaveDesc = DescribeWaveComposition(_currentWaveNumber);
        string nextWaveDesc = DescribeIncomingWave(_currentWaveNumber + 1);

        _hudOwner = this;
        ActiveSurvivalHudBanner =
            $"☠ {DisplayTitle.ToUpperInvariant()}   •   {timeStr}   •   {masteryTag}   •   Wave {_currentWaveNumber} ({aliveCount} Left)";
        ActiveHudState = new CorruptedTowerHudState(
            IsVisible: true,
            IsPostTrialResult: false,
            TowerTitle: DisplayTitle,
            RemainingSeconds: _remainingSeconds,
            TotalSeconds: SurvivalDurationSeconds,
            WavesCleared: _wavesCleared,
            RequiredWaves: RequiredWavesForChest,
            CurrentWave: _currentWaveNumber,
            AliveInCurrentWave: aliveCount,
            CurrentWaveSummary: $"Wave {_currentWaveNumber}: {curWaveDesc} ({aliveCount} Left)",
            NextWavePreview: nextWaveDesc,
            MasteryReached: masteryMet,
            PostTrialMessage: null);

        if (_label3D is not null)
        {
            _label3D.Text = $"☠ {DisplayTitle}  [{timeStr}]\n<{masteryTag} • Wave {_currentWaveNumber}>";
            _label3D.Modulate = masteryMet ? new Color(1.0f, 0.86f, 0.30f) : new Color(1.0f, 0.38f, 0.22f);
        }

        if (_remainingSeconds <= 0f)
        {
            FinishOneMinuteSurvival(player);
        }
    }

    /// <summary>
    /// Breaks the blood-seal on this Corrupted Tower, starting the 60-second endless wave trial!
    /// </summary>
    public bool TryTriggerAmbush(PlayerController3D player)
    {
        if (!CanTrigger || !IsInstanceValid(player) || !player.IsAlive)
        {
            return false;
        }

        _state = CairnState.SurvivalActive;
        _remainingSeconds = SurvivalDurationSeconds;
        _postTrialBannerTimer = 0f;
        _postTrialMessage = null;
        _wavesCleared = 0;
        _currentWaveNumber = 1;
        _hudOwner = this;
        ActiveSurvivalMasteryReached = false;
        SpawnWave(waveNumber: 1);

        int aliveCount = CountRemainingWaveEnemies();
        ActiveHudState = new CorruptedTowerHudState(
            IsVisible: true,
            IsPostTrialResult: false,
            TowerTitle: DisplayTitle,
            RemainingSeconds: _remainingSeconds,
            TotalSeconds: SurvivalDurationSeconds,
            WavesCleared: 0,
            RequiredWaves: RequiredWavesForChest,
            CurrentWave: 1,
            AliveInCurrentWave: aliveCount,
            CurrentWaveSummary: $"Wave 1: {DescribeWaveComposition(1)} ({aliveCount} Left)",
            NextWavePreview: DescribeIncomingWave(2),
            MasteryReached: false,
            PostTrialMessage: null);

        CombatVfxFactory.SpawnAuraPulse(
            GetParent() ?? this,
            player,
            GlobalPosition + new Vector3(0f, 0.35f, 0f),
            5.2f,
            new Color(1.0f, 0.22f, 0.20f),
            0.75f,
            1);
        NordicAudioService.Play(NordicSfxKind.WarHornAmbush, 0.58f);
        GameSession.Instance?.PostNotification(
            $"☠ {DisplayTitle} Unsealed! Survive 1:00 and clear at least {RequiredWavesForChest} Waves to unlock the Mastery Chest!");
        SyncVisuals();
        return true;
    }

    /// <summary>
    /// Deterministically completes an active Corrupted Tower with 6 waves cleared for <c>--self-test</c> verification.
    /// </summary>
    public void ForceCompleteForSelfTest(PlayerController3D player)
    {
        _wavesCleared = RequiredWavesForChest;
        _remainingSeconds = 0f;
        FinishOneMinuteSurvival(player);
    }

    private static void ClearGlobalHudState()
    {
        _hudOwner = null;
        ActiveSurvivalHudBanner = null;
        ActiveSurvivalMasteryReached = false;
        ActiveHudState = default;
    }

    private void OnSessionStarted()
    {
        DespawnRemainingWaveEnemies();
        _postTrialBannerTimer = 0f;
        if (_hudOwner == this)
        {
            ClearGlobalHudState();
        }
        SyncStateFromSave();
    }

    private void SyncStateFromSave()
    {
        _state = CairnState.SealedReady;
        _repeatCooldownRemaining = 0f;
        SyncVisuals();
    }

    private void FinishOneMinuteSurvival(PlayerController3D player)
    {
        DespawnRemainingWaveEnemies();

        GameSession? session = GameSession.Instance;
        CharacterSaveData? character = session?.ActiveCharacter;

        if (_wavesCleared < RequiredWavesForChest)
        {
            // Survived the full 1:00, but fell short of 6 waves — award small survival XP/Gold and re-seal so player can retry!
            _state = CairnState.SealedReady;
            _postTrialMasterySuccess = false;
            _postTrialBannerTimer = 7.0f;
            _postTrialMessage = $"✕ Need {RequiredWavesForChest} Waves for the Mastery Chest (Reached {_wavesCleared}/{RequiredWavesForChest}) — Press [E] at the Tower to Retry!";
            _hudOwner = this;
            ActiveSurvivalMasteryReached = false;
            ActiveSurvivalHudBanner = _postTrialMessage;
            ActiveHudState = new CorruptedTowerHudState(
                IsVisible: true,
                IsPostTrialResult: true,
                TowerTitle: DisplayTitle,
                RemainingSeconds: 0f,
                TotalSeconds: SurvivalDurationSeconds,
                WavesCleared: _wavesCleared,
                RequiredWaves: RequiredWavesForChest,
                CurrentWave: _currentWaveNumber,
                AliveInCurrentWave: 0,
                CurrentWaveSummary: $"Trial Ended at {_wavesCleared} / {RequiredWavesForChest} Waves",
                NextWavePreview: _postTrialMessage,
                MasteryReached: false,
                PostTrialMessage: _postTrialMessage);

            if (session is not null)
            {
                long consolationGold = 25L + (_wavesCleared * 18L);
                long consolationXp = 45L + (_wavesCleared * 35L);
                session.AddGold(consolationGold);
                session.GrantExperience(consolationXp);
                NordicAudioService.Play(NordicSfxKind.FrostWind, 0.95f);
                session.PostNotification(
                    $"Survived 1:00 at {DisplayTitle}, but cleared {_wavesCleared}/{RequiredWavesForChest} waves! Clear 6+ waves in 1:00 to claim the Mastery Chest — Press [E] to retry!");
            }
            SyncVisuals();
            return;
        }

        // MASTERY ACHIEVED (6+ Waves Cleared in 60s)!
        _state = CairnState.Purified;
        _repeatCooldownRemaining = RepeatCooldownSeconds;
        _sessionClearCount++;
        int bonusWaves = Math.Max(0, _wavesCleared - RequiredWavesForChest);

        if (session is not null && character is not null)
        {
            character.CompletedCairnIds ??= new List<string>();
            if (!character.CompletedCairnIds.Contains(CairnId))
            {
                character.CompletedCairnIds.Add(CairnId);
            }

            long goldReward = 160L + (AreaLevel * 45L) + (bonusWaves * 55L);
            long xpReward = 320L + (AreaLevel * 80L) + (bonusWaves * 110L);
            int scraps = 5 + (AreaLevel / 2) + bonusWaves;
            int sampo = 1 + (bonusWaves >= 2 ? 1 : 0);
            int flint = 1 + (AreaLevel >= 9 ? 1 : 0) + (bonusWaves >= 1 ? 1 : 0);

            session.AddGold(goldReward);
            session.GrantExperience(xpReward);
            character.CraftingMaterials[CraftingService.MaterialIronScraps] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialIronScraps, 0) + scraps;
            character.CraftingMaterials[CraftingService.MaterialSilverGold] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSilverGold, 0) + 3 + bonusWaves;
            character.CraftingMaterials[CraftingService.MaterialSampoShard] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialSampoShard, 0) + sampo;
            character.CraftingMaterials[CraftingService.MaterialThunderFlint] =
                character.CraftingMaterials.GetValueOrDefault(CraftingService.MaterialThunderFlint, 0) + flint;

            Node dropParent = GetParent() ?? this;
            if (_spawnedMasteryChest is not null && IsInstanceValid(_spawnedMasteryChest) && _spawnedMasteryChest.IsOpenedForActiveHero)
            {
                _spawnedMasteryChest.QueueFree();
                _spawnedMasteryChest = null;
            }
            EnsureMasteryChestIfPurified(player);
            Vector3 chestPos = _spawnedMasteryChest?.GlobalPosition ?? (GlobalPosition + new Vector3(0f, 0f, 2.55f));
            LootPickup3D.SpawnPotionDrop(dropParent, chestPos + new Vector3(-0.95f, 0.3f, 0.65f), 2);

            CombatVfxFactory.SpawnAuraPulse(
                dropParent,
                player,
                chestPos + new Vector3(0f, 0.35f, 0f),
                6.2f,
                new Color(1.0f, 0.84f, 0.24f),
                1.10f,
                2);
            NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 1.0f);

            _postTrialMasterySuccess = true;
            _postTrialBannerTimer = 8.0f;
            _postTrialMessage = $"★ GOLDEN MASTERY CHEST UNSEALED BESIDE THE TOWER! Walk to the Gold Sky-Beam & Press [E] to Open!";
            _hudOwner = this;
            ActiveSurvivalMasteryReached = true;
            ActiveSurvivalHudBanner = _postTrialMessage;
            ActiveHudState = new CorruptedTowerHudState(
                IsVisible: true,
                IsPostTrialResult: true,
                TowerTitle: DisplayTitle,
                RemainingSeconds: SurvivalDurationSeconds,
                TotalSeconds: SurvivalDurationSeconds,
                WavesCleared: _wavesCleared,
                RequiredWaves: RequiredWavesForChest,
                CurrentWave: _currentWaveNumber,
                AliveInCurrentWave: 0,
                CurrentWaveSummary: $"★ MASTERY COMPLETE ({_wavesCleared} Waves Cleared!)",
                NextWavePreview: _postTrialMessage,
                MasteryReached: true,
                PostTrialMessage: _postTrialMessage);

            session.PostNotification(
                $"★ MASTERY COMPLETE ({_wavesCleared} Waves)! Look for the Golden Sky-Beam beside {DisplayTitle} & press [E] to open your Mastery Chest!");
            session.SaveActiveCharacter();
        }

        SyncVisuals();
    }

    private void EnsureMasteryChestIfPurified(PlayerController3D? player = null)
    {
        if (!IsPurifiedForActiveHero)
        {
            return;
        }

        if (_spawnedMasteryChest is not null && IsInstanceValid(_spawnedMasteryChest))
        {
            _spawnedMasteryChest.SyncOpenStateVisual();
            return;
        }

        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;
        Vector3 bestPos = FindUnobstructedChestPosition(player);
        float faceYaw = 0f;
        if (player is not null && IsInstanceValid(player))
        {
            Vector3 toPlayer = player.GlobalPosition - bestPos;
            if (new Vector2(toPlayer.X, toPlayer.Z).LengthSquared() > 0.05f)
            {
                faceYaw = MathF.Atan2(toPlayer.X, toPlayer.Z);
            }
        }

        string chestCacheId = _sessionClearCount <= 1
            ? $"cache_mastery_{CairnId}"
            : $"cache_mastery_{CairnId}_r{_sessionClearCount}_{Random.Shared.Next(1000, 9999)}";
        _spawnedMasteryChest = RunicCache3D.Create(
            chestCacheId,
            $"{DisplayTitle} Mastery Chest",
            AreaLevel + 2,
            bestPos,
            yaw: faceYaw,
            isMasteryChest: true);
        host.AddChild(_spawnedMasteryChest);
    }

    private Vector3 FindUnobstructedChestPosition(PlayerController3D? player)
    {
        const float spawnRadius = 2.65f;
        float preferredAngle = MathF.PI * 0.5f; // +Z south of tower by default
        if (player is not null && IsInstanceValid(player))
        {
            Vector2 toHero = new(player.GlobalPosition.X - GlobalPosition.X, player.GlobalPosition.Z - GlobalPosition.Z);
            if (toHero.Length() is > 0.4f and <= 18.0f)
            {
                preferredAngle = MathF.Atan2(toHero.Y, toHero.X);
            }
        }

        PhysicsDirectSpaceState3D? space = IsInsideTree() ? GetWorld3D()?.DirectSpaceState : null;
        SphereShape3D? probeShape = space is not null ? new SphereShape3D { Radius = 0.72f } : null;

        float[] angleOffsets = { 0f, 0.78f, -0.78f, 1.57f, -1.57f, 2.35f, -2.35f, MathF.PI };
        foreach (float offset in angleOffsets)
        {
            float ang = preferredAngle + offset;
            float cx = GlobalPosition.X + MathF.Cos(ang) * spawnRadius;
            float cz = GlobalPosition.Z + MathF.Sin(ang) * spawnRadius;
            float cy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(cx, cz) ?? GlobalPosition.Y;
            Vector3 candidate = new(cx, cy, cz);

            if (space is null || probeShape is null)
            {
                return candidate;
            }

            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = probeShape,
                Transform = new Transform3D(Basis.Identity, candidate + new Vector3(0f, 1.05f, 0f)),
                CollisionMask = 1,
                CollideWithBodies = true
            };
            if (_towerStaticBody is not null && IsInstanceValid(_towerStaticBody))
            {
                query.Exclude = new Godot.Collections.Array<Rid> { _towerStaticBody.GetRid() };
            }

            var hits = space.IntersectShape(query, 4);
            bool blockedByProp = false;
            foreach (var hit in hits)
            {
                if (hit.TryGetValue("collider", out Variant colVar) && colVar.AsGodotObject() is StaticBody3D sb)
                {
                    // Ignore terrain ground; reject boulders, trees, ruins, or fences!
                    if (!sb.Name.ToString().Contains("Terrain", StringComparison.OrdinalIgnoreCase))
                    {
                        blockedByProp = true;
                        break;
                    }
                }
            }

            if (!blockedByProp)
            {
                return candidate;
            }
        }

        float fx = GlobalPosition.X;
        float fz = GlobalPosition.Z + 2.55f;
        float fy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(fx, fz) ?? GlobalPosition.Y;
        return new Vector3(fx, fy, fz);
    }

    private void SpawnWave(int waveNumber)
    {
        _activeWaveEnemies.Clear();
        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;
        var roster = BuildWaveRoster(waveNumber);

        for (int i = 0; i < roster.Count; i++)
        {
            var spec = roster[i];
            float angle = (i * (Mathf.Tau / roster.Count)) + (waveNumber * 0.65f);
            float radius = 4.6f + (i % 2) * 0.8f;
            float sx = GlobalPosition.X + MathF.Cos(angle) * radius;
            float sz = GlobalPosition.Z + MathF.Sin(angle) * radius;
            float sy = LaplandWorldBuilder.Instance?.SampleLaplandHeight(sx, sz) ?? GlobalPosition.Y;

            EnemyAgent3D mob = EnemyAgent3D.Create(
                spec.Type,
                spec.Level,
                new Vector3(sx, sy, sz),
                canRespawn: false,
                championAffix: spec.PrimaryAffix,
                isRare: spec.IsRare,
                secondaryAffix: spec.SecondaryAffix,
                rareTitle: spec.RareTitle);
            mob.SetMeta("cursed_cairn_wave", true);
            host.AddChild(mob);
            mob.ForceEngagePlayer(AbandonRadiusMeters);
            _activeWaveEnemies.Add(mob);
        }
    }

    private sealed record WaveMobSpec(
        EnemyArchetype Type,
        int Level,
        ChampionAffixKind PrimaryAffix = ChampionAffixKind.None,
        bool IsRare = false,
        ChampionAffixKind SecondaryAffix = ChampionAffixKind.None,
        string? RareTitle = null);

    private List<WaveMobSpec> BuildWaveRoster(int waveNumber)
    {
        EnemyArchetype fastMob = AreaLevel <= 5
            ? EnemyArchetype.IceMephit
            : AreaLevel <= 9
                ? EnemyArchetype.WerewolfBerserker
                : AreaLevel <= 13
                    ? EnemyArchetype.WinterWolf
                    : EnemyArchetype.Banshee;

        EnemyArchetype fighterMob = AreaLevel <= 7
            ? EnemyArchetype.VikingRaider
            : AreaLevel <= 12
                ? EnemyArchetype.FrostTroll
                : EnemyArchetype.RevenantKnight;

        int count = Math.Clamp(3 + (waveNumber / 3), 3, 5);
        var list = new List<WaveMobSpec>(count);

        // Wave 6 (Mastery Wave!) and every 3rd wave thereafter spawns a Named [★ RARE] Spire Warlord!
        if (waveNumber >= RequiredWavesForChest && (waveNumber == RequiredWavesForChest || waveNumber % 3 == 0))
        {
            EnemyArchetype bossType = AreaLevel <= 8
                ? EnemyArchetype.DraugrBerserker
                : AreaLevel <= 12
                    ? EnemyArchetype.FrostTroll
                    : AreaLevel <= 16
                        ? EnemyArchetype.AbominableYeti
                        : EnemyArchetype.IceDevil;
            list.Add(new WaveMobSpec(
                bossType,
                AreaLevel + 1,
                ChampionAffixKind.Frostbound,
                IsRare: true,
                SecondaryAffix: ChampionAffixKind.Bloodthirsty,
                RareTitle: $"Spire Warlord (Wave {waveNumber})"));
        }

        while (list.Count < count)
        {
            bool useFighter = (list.Count + waveNumber) % 2 == 0;
            ChampionAffixKind champ = (list.Count == count - 1 && waveNumber >= 3 && waveNumber < RequiredWavesForChest)
                ? ChampionAffixKind.Swiftstalker
                : ChampionAffixKind.None;

            list.Add(new WaveMobSpec(useFighter ? fighterMob : fastMob, AreaLevel, champ));
        }

        return list;
    }

    private string DescribeWaveComposition(int waveNumber)
    {
        var roster = BuildWaveRoster(waveNumber);
        bool hasRareWarlord = false;
        bool hasChampion = false;
        var names = new List<string>(2);

        foreach (var spec in roster)
        {
            if (spec.IsRare)
            {
                hasRareWarlord = true;
                continue;
            }
            if (spec.PrimaryAffix != ChampionAffixKind.None)
            {
                hasChampion = true;
            }

            string shortName = ShortArchetypePlural(spec.Type);
            if (!names.Contains(shortName))
            {
                names.Add(shortName);
            }
        }

        string pack = string.Join(" & ", names);
        if (hasRareWarlord)
        {
            return $"★ Spire Warlord [RARE] + {pack}";
        }
        if (hasChampion)
        {
            return $"{pack} + Swiftstalker Champion";
        }
        return pack;
    }

    private string DescribeIncomingWave(int nextWave)
    {
        string comp = DescribeWaveComposition(nextWave);
        if (nextWave == RequiredWavesForChest)
        {
            return $"Next → Wave {nextWave} (CHEST WAVE!): {comp}";
        }
        if (nextWave > RequiredWavesForChest)
        {
            return $"Next → Bonus Wave {nextWave}: {comp}";
        }
        return $"Next → Wave {nextWave}: {comp}";
    }

    private static string ShortArchetypePlural(EnemyArchetype type) => type switch
    {
        EnemyArchetype.RabidTimberWolf => "Timber Wolves",
        EnemyArchetype.AhmaWolverine => "Frost-Wolverines",
        EnemyArchetype.VikingRaider => "Norse Fjord-Raiders",
        EnemyArchetype.LouhiCultist => "Frost-Cultist Wizards",
        EnemyArchetype.DraugrBerserker => "Draugr Berserkers",
        EnemyArchetype.RimeSwornGeneral => "Rime-Sworn Generals",
        EnemyArchetype.KontioBear => "Kontio Bears",
        EnemyArchetype.IceMephit => "Ice Mephits",
        EnemyArchetype.WinterWolf => "Winter Wolves",
        EnemyArchetype.Owlbear => "Owlbears",
        EnemyArchetype.Banshee => "Banshees",
        EnemyArchetype.FrostTroll => "Frost Trolls",
        EnemyArchetype.FrostGiant => "Frost Giants",
        EnemyArchetype.WerewolfBerserker => "Werewolf Berserkers",
        EnemyArchetype.BarrowWight => "Barrow Wights",
        EnemyArchetype.RevenantKnight => "Revenant Death-Knights",
        EnemyArchetype.AbominableYeti => "Abominable Yetis",
        EnemyArchetype.FrostTreant => "Frost Treants",
        EnemyArchetype.IceDevil => "Gelugon Ice Devils",
        EnemyArchetype.Remorhaz => "Polar Remorhazes",
        EnemyArchetype.YoungWhiteDragon => "Arctic White Dragons",
        _ => "Outlaw Raiders"
    };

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
        _postTrialBannerTimer = 0f;
        if (_hudOwner == this)
        {
            ClearGlobalHudState();
        }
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
        bool active = _state == CairnState.SurvivalActive;

        Color col = purified
            ? new Color(0.36f, 0.94f, 0.86f)
            : active
                ? new Color(1.0f, 0.36f, 0.14f)
                : new Color(0.96f, 0.18f, 0.24f);

        if (_runeCoreMat is not null)
        {
            _runeCoreMat.AlbedoColor = col;
            _runeCoreMat.Emission = col;
            _runeCoreMat.EmissionEnergyMultiplier = active ? 4.6f : (purified ? 1.8f : 3.4f);
        }

        if (_floatingSkullShard is not null)
        {
            _floatingSkullShard.Visible = !purified;
        }

        if (_glowLight is not null)
        {
            _glowLight.LightColor = col;
            _glowLight.LightEnergy = active ? 3.8f : (purified ? 1.3f : 2.5f);
        }

        if (_label3D is not null)
        {
            _label3D.Modulate = purified ? new Color(0.56f, 0.86f, 0.82f, 0.85f) : col;
            if (purified)
            {
                _label3D.Text = $"✦ {DisplayTitle}\n<Mastery Purified>";
            }
            else if (!active)
            {
                _label3D.Text = $"☠ {DisplayTitle} (Lv {AreaLevel})";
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
            AlbedoColor = new Color(0.96f, 0.18f, 0.24f),
            EmissionEnabled = true,
            Emission = new Color(0.96f, 0.18f, 0.24f),
            EmissionEnergyMultiplier = 3.4f
        };

        // Towering 4.5m Corrupted Antler Cairn (Run 2 GLB when available, else procedural obelisk)
        AddPart(new CylinderMesh { TopRadius = 1.50f, BottomRadius = 1.95f, Height = 3.2f, RadialSegments = 8 }, darkStoneMat, new Vector3(0f, -1.25f, 0f));
        bool usedGlb = false;
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.CursedAntlerCairn, Vector3.One * 1.50f, "CursedAntlerCairnGlb") is { } cairnGlb)
        {
            cairnGlb.Position = new Vector3(0f, 0.24f, 0f);
            AddChild(cairnGlb);
            usedGlb = true;
        }
        else
        {
            AddPart(new BoxMesh { Size = new Vector3(1.36f, 1.55f, 1.32f) }, darkStoneMat, new Vector3(0f, 1.05f, 0f), new Vector3(0.03f, 0.30f, -0.02f));
            AddPart(new BoxMesh { Size = new Vector3(1.04f, 1.45f, 1.00f) }, darkStoneMat, new Vector3(0f, 2.38f, 0f), new Vector3(-0.04f, -0.22f, 0.03f));
            AddPart(new BoxMesh { Size = new Vector3(0.72f, 1.15f, 0.70f) }, darkStoneMat, new Vector3(0f, 3.52f, 0f), new Vector3(0.02f, 0.45f, 0f));

            // Forged iron binding collars
            AddPart(new BoxMesh { Size = new Vector3(1.46f, 0.14f, 1.42f) }, ironMat, new Vector3(0f, 1.38f, 0f), new Vector3(0.03f, 0.30f, -0.02f));
            AddPart(new BoxMesh { Size = new Vector3(1.12f, 0.13f, 1.08f) }, ironMat, new Vector3(0f, 2.75f, 0f), new Vector3(-0.04f, -0.22f, 0.03f));

            // Vertical glowing blood-rune veins piercing the corrupted tower
            AddPart(new BoxMesh { Size = new Vector3(0.24f, 2.85f, 1.12f) }, _runeCoreMat, new Vector3(0f, 2.25f, 0f));
            AddPart(new BoxMesh { Size = new Vector3(1.12f, 2.85f, 0.24f) }, _runeCoreMat, new Vector3(0f, 2.25f, 0f));
        }

        _floatingSkullShard = new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(0.46f, 0.62f, 0.46f) },
            MaterialOverride = _runeCoreMat,
            Position = new Vector3(0f, usedGlb ? 4.65f : 4.35f, 0f)
        };
        AddChild(_floatingSkullShard);

        _glowLight = new OmniLight3D
        {
            LightColor = new Color(0.96f, 0.18f, 0.24f),
            LightEnergy = 2.6f,
            OmniRange = 13.5f,
            Position = new Vector3(0f, 3.10f, 0f)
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
            Position = new Vector3(0f, 5.60f, 0f),
            VisibilityRangeEnd = 26.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        AddChild(_label3D);

        _towerStaticBody = new StaticBody3D { Name = "TowerCollider", CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.85f, 0f) };
        AddChild(_towerStaticBody);
        _towerStaticBody.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.95f, Height = 3.7f } });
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
