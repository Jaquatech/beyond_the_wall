using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Manages D&amp;D-style Town Elder procedural stories, <c>1,000 Gold</c> Challenge Rift Portal generation,
/// single-attempt hardcore rules (no Waystone portals inside; death returns to town &amp; permanently seals
/// that rift), and persistent combat/survival run telemetry &amp; coaching tips.
/// </summary>
public static class ChallengeDungeonService
{
    public const long PortalGenerationGoldCost = 1000L;
    public const int MinDungeonLevel = 1;
    public const int MaxDungeonLevel = 25;

    public readonly record struct ChallengeLiveHudState(
        bool IsActive,
        string Title,
        int AreaLevel,
        float ElapsedSeconds,
        int MobsSlain,
        int TotalMobs,
        string BossName,
        bool BossSlain,
        bool ExitPortalReady);

    private static readonly string[] OmenOpenings =
    {
        "Last night the aurora bent north like a bloody fishhook over the pines.",
        "Three charcoal-burners stumbled back from the fells, frostbitten and babbling.",
        "A cracked raven-bone fell down the meeting-hall chimney just before midnight.",
        "The old sleigh-bells began ringing by themselves when no wind stirred outside.",
        "Ice formed red rings inside the village well, pointing toward forgotten cairns."
    };

    private static readonly string[] TaleHooks =
    {
        "Raiders dragged a sled of forged bog-iron into an unmapped pocket valley.",
        "An ancient seita idol has woken frost-rotted dead beneath snow-choked roots.",
        "Starving packs led by a marked war-beast now guard a cleft that was never on our maps.",
        "Louhi's cultists carved binding-runes around a hollow stone sanctum to bleed warmth from Rovakylä.",
        "Runaway sellswords made camp inside a sunken basin, slaughtering anyone who nears their hoard."
    };

    private static readonly string[] BossFirstNames =
    {
        "Hallamieli", "Kalma-Hukka", "Rauta-Koura", "Jarl Skarde", "Viha-Kettu", "Korpi-Kallo", "Tuoni-Seita", "Pakkanen-Vouti"
    };

    private static readonly string[] BossEpithets =
    {
        "the Frost-Sworn", "of the Bloodied Cairn", "the Bog-Iron Breaker", "the Snow-Blind", "the Unburied", "the Bone-Carver"
    };

    private static ChallengeDungeonPlan? _activePlan;
    private static ChallengeDungeonArena3D? _activeArena;
    private static bool _isPortalOpen;
    private static bool _isPlayerInside;
    private static bool _isVictoryReturnReady;
    private static bool _telemetrySubscribed;

    private static float _elapsedSeconds;
    private static float _damageDealt;
    private static float _damageTaken;
    private static float _coldDamageTaken;
    private static int _potionsUsed;
    private static int _dodgesLanded;
    private static int _mobsSlain;
    private static bool _bossSlain;
    private static long _goldAtEntry;

    public static ChallengeDungeonPlan? ActivePlan => _activePlan;
    public static ChallengeDungeonArena3D? ActiveArena => _activeArena;
    public static bool IsPortalOpen => _isPortalOpen;
    public static bool IsPlayerInsideDungeon => _isPlayerInside;
    public static bool IsVictoryReturnReady => _isVictoryReturnReady;
    public static ChallengeRunRecord? LastCompletedRecord { get; private set; }

    public static event Action? StateChanged;

    public static ChallengeLiveHudState GetLiveHudState()
    {
        if (!_isPlayerInside || _activePlan is null)
        {
            return default;
        }

        return new ChallengeLiveHudState(
            IsActive: true,
            Title: _activePlan.DungeonTitle,
            AreaLevel: _activePlan.AreaLevel,
            ElapsedSeconds: _elapsedSeconds,
            MobsSlain: _mobsSlain,
            TotalMobs: _activePlan.MobCount,
            BossName: _activePlan.BossName,
            BossSlain: _bossSlain,
            ExitPortalReady: _isVictoryReturnReady);
    }

    /// <summary>
    /// Generates a deterministic D&amp;D frontier tale, biome, existing-enemy pack mix, and Yellow Rare Boss for <paramref name="areaLevel"/>.
    /// </summary>
    public static ChallengeDungeonPlan GeneratePreviewPlan(
        int areaLevel,
        int? forcedSeed = null,
        ChallengeBiomeKind? avoidBiome = null)
    {
        int clampedLvl = Math.Clamp(areaLevel, MinDungeonLevel, MaxDungeonLevel);
        int seed = forcedSeed ?? Random.Shared.Next(10000, 999999);
        var rng = new Random(seed ^ (clampedLvl * 7919));

        ChallengeBiomeKind biome;
        if (avoidBiome.HasValue && forcedSeed is null)
        {
            // Ensure clicking Reroll visibly rotates to a fresh biome & painting
            int pick = rng.Next(4);
            int avoided = (int)avoidBiome.Value;
            biome = (ChallengeBiomeKind)(pick >= avoided ? pick + 1 : pick);
        }
        else
        {
            biome = (ChallengeBiomeKind)rng.Next(0, 5);
        }

        string[] ruskaNames = { "Blood-Birch Labyrinth", "Crimson Hollow Cleft", "Howling Ruska Gorge" };
        string[] tarnNames = { "Shattered Tarn Chasm", "Black-Ice Maze", "Drowned Fjord Basin" };
        string[] kontioNames = { "Kontio Granite Labyrinth", "Shattered Cairn Ravine", "Iron-Crag Hollows" };
        string[] fenNames = { "Kalma's Blight-Mire", "Sunken Seita Fen", "Whispering Bog Sanctum" };
        string[] frostNames = { "Permafrost Rift Labyrinth", "Rime-Vault Chasm", "Pohjola Frost-Sanctum" };

        string baseName = biome switch
        {
            ChallengeBiomeKind.RuskaBloodWoods => ruskaNames[rng.Next(ruskaNames.Length)],
            ChallengeBiomeKind.FrozenTarnBasin => tarnNames[rng.Next(tarnNames.Length)],
            ChallengeBiomeKind.KontioGraniteRavine => kontioNames[rng.Next(kontioNames.Length)],
            ChallengeBiomeKind.MustanevaBlightFen => fenNames[rng.Next(fenNames.Length)],
            _ => frostNames[rng.Next(frostNames.Length)]
        };
        string title = $"{baseName} [Lv {clampedLvl}]";

        EnemyArchetype[] bracketPool = clampedLvl switch
        {
            <= 4 => new[] { EnemyArchetype.RabidTimberWolf, EnemyArchetype.OutlawHighwayman, EnemyArchetype.VikingRaider, EnemyArchetype.IceMephit },
            <= 9 => new[] { EnemyArchetype.OutlawHighwayman, EnemyArchetype.VikingRaider, EnemyArchetype.KontioBear, EnemyArchetype.DraugrBerserker, EnemyArchetype.WinterWolf, EnemyArchetype.Owlbear, EnemyArchetype.IceMephit, EnemyArchetype.WerewolfBerserker, EnemyArchetype.BarrowWight, EnemyArchetype.FrostTreant },
            <= 14 => new[] { EnemyArchetype.AhmaWolverine, EnemyArchetype.VikingRaider, EnemyArchetype.LouhiCultist, EnemyArchetype.DraugrBerserker, EnemyArchetype.WinterWolf, EnemyArchetype.Banshee, EnemyArchetype.FrostTroll, EnemyArchetype.WerewolfBerserker, EnemyArchetype.BarrowWight, EnemyArchetype.RevenantKnight, EnemyArchetype.AbominableYeti, EnemyArchetype.FrostTreant },
            _ => new[] { EnemyArchetype.DraugrBerserker, EnemyArchetype.LouhiCultist, EnemyArchetype.AhmaWolverine, EnemyArchetype.RimeSwornGeneral, EnemyArchetype.Banshee, EnemyArchetype.FrostTroll, EnemyArchetype.FrostGiant, EnemyArchetype.RevenantKnight, EnemyArchetype.AbominableYeti, EnemyArchetype.FrostTreant, EnemyArchetype.IceDevil, EnemyArchetype.Remorhaz, EnemyArchetype.YoungWhiteDragon }
        };

        // Pick 3 randomized existing enemy archetypes
        var chosenMobs = new List<int>(3);
        while (chosenMobs.Count < 3)
        {
            int candidate = (int)bracketPool[rng.Next(bracketPool.Length)];
            if (!chosenMobs.Contains(candidate))
            {
                chosenMobs.Add(candidate);
            }
        }

        EnemyArchetype[] bossCandidates = clampedLvl <= 6
            ? new[] { EnemyArchetype.OutlawHighwayman, EnemyArchetype.VikingRaider, EnemyArchetype.KontioBear, EnemyArchetype.Owlbear, EnemyArchetype.WinterWolf, EnemyArchetype.WerewolfBerserker, EnemyArchetype.BarrowWight }
            : new[] { EnemyArchetype.DraugrBerserker, EnemyArchetype.LouhiCultist, EnemyArchetype.RimeSwornGeneral, EnemyArchetype.KontioBear, EnemyArchetype.Banshee, EnemyArchetype.FrostTroll, EnemyArchetype.FrostGiant, EnemyArchetype.RevenantKnight, EnemyArchetype.AbominableYeti, EnemyArchetype.FrostTreant, EnemyArchetype.IceDevil, EnemyArchetype.Remorhaz, EnemyArchetype.YoungWhiteDragon };
        EnemyArchetype bossArch = bossCandidates[rng.Next(bossCandidates.Length)];

        int aff1 = 1 + rng.Next(5);
        int aff2 = 1 + rng.Next(5);
        if (aff2 == aff1)
        {
            aff2 = 1 + (aff1 % 5);
        }

        string bossName = $"{BossFirstNames[rng.Next(BossFirstNames.Length)]} {BossEpithets[rng.Next(BossEpithets.Length)]}";
        string affixesSummary = $"{FormatAffixName(aff1)} • {FormatAffixName(aff2)}";
        string omen = OmenOpenings[rng.Next(OmenOpenings.Length)];
        string hook = TaleHooks[rng.Next(TaleHooks.Length)];
        int mobCount = Math.Clamp(72 + (clampedLvl * 2), 72, 108);

        string rosterSummary = string.Join(" • ", Array.ConvertAll(chosenMobs.ToArray(), id => FormatArchetypeLabel((EnemyArchetype)id)));
        string story =
            $"\"Listen well, Wanderer. {omen} {hook}\"\n\n" +
            $"\"The Elder charts an uncharted level {clampedLvl} labyrinth inside {title}. Scouts report {mobCount} roaming foes ({rosterSummary}) " +
            $"guarding winding canyons, hidden vaults, and the Yellow Overlord [b]{bossName}[/b]. Take no Waystone inside — slay the Overlord to summon your Personal Class Strongbox & Golden Exit Portal!\"";

        return new ChallengeDungeonPlan
        {
            Seed = seed,
            AreaLevel = clampedLvl,
            GoldCost = PortalGenerationGoldCost,
            Biome = biome,
            DungeonTitle = title,
            ElderStoryText = story,
            ObjectiveSummary = $"Explore {title} & Slay Yellow Boss {bossName} [★ RARE]",
            BossName = bossName,
            BossArchetypeId = (int)bossArch,
            BossAffix1Id = aff1,
            BossAffix2Id = aff2,
            BossAffixesSummary = affixesSummary,
            MobCount = mobCount,
            MobArchetypeIds = chosenMobs.ToArray(),
            MobRosterSummary = rosterSummary
        };
    }

    /// <summary>
    /// Charges <c>1,000 Gold</c> (or <see cref="ChallengeDungeonPlan.GoldCost"/>) and builds the isolated 3D rift arena.
    /// </summary>
    public static bool TryOpenChallengePortal(ChallengeDungeonPlan plan, out string message)
    {
        GameSession? session = GameSession.Instance;
        if (session?.ActiveCharacter is null)
        {
            message = "Start an adventure first.";
            return false;
        }
        if (_isPlayerInside)
        {
            message = "You are already inside a Challenge Rift.";
            return false;
        }
        if (!session.TrySpendGold(plan.GoldCost))
        {
            message = $"Need {plan.GoldCost:N0} Gold to open a Challenge Rift (have {session.ActiveCharacter.Gold:N0}g).";
            return false;
        }

        ClosePortalAndCleanupArena();

        Node parent = (Node?)LaplandWorldBuilder.Instance ?? session.GetTree().CurrentScene;
        ChallengeDungeonArena3D arena = ChallengeDungeonArena3D.Create(plan);
        _activePlan = plan;
        _activeArena = arena;
        try
        {
            parent.AddChild(arena);
        }
        catch (Exception ex)
        {
            GD.PushError($"[ChallengeDungeon] Failed to build Challenge Rift arena: {ex}");
            ClosePortalAndCleanupArena();
            if (session.ActiveCharacter is not null)
            {
                session.ActiveCharacter.Gold += plan.GoldCost;
            }
            message = "Failed to materialize Challenge Rift (Gold refunded).";
            return false;
        }

        _isPortalOpen = true;
        _isPlayerInside = false;
        _isVictoryReturnReady = false;

        session.SaveActiveCharacter();
        NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 0.50f);
        message = $"Challenge Rift Opened: {plan.DungeonTitle} (-{plan.GoldCost:N0}g). Step through the Elder Portal!";
        session.PostNotification(message);
        StateChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Enters the currently open Challenge Rift Portal.
    /// </summary>
    public static bool TryEnterActivePortal(out string message)
    {
        if (!_isPortalOpen || _activeArena is null || _activePlan is null)
        {
            message = "No active Challenge Rift Portal is open. Speak to Town Elder Otso to generate one!";
            return false;
        }
        if (_isPlayerInside)
        {
            message = "You are already inside the Challenge Rift.";
            return false;
        }
        if (PlayerController3D.Instance is not { } player || !GodotObject.IsInstanceValid(player))
        {
            message = "Hero not active in world.";
            return false;
        }

        EnsureTelemetrySubscribed();

        _elapsedSeconds = 0f;
        _damageDealt = 0f;
        _damageTaken = 0f;
        _coldDamageTaken = 0f;
        _potionsUsed = 0;
        _dodgesLanded = 0;
        _mobsSlain = 0;
        _bossSlain = false;
        _isVictoryReturnReady = false;
        _goldAtEntry = GameSession.Instance?.ActiveCharacter?.Gold ?? 0L;

        _isPlayerInside = true;
        player.Velocity = Vector3.Zero;
        player.GlobalPosition = _activeArena.EntranceSpawnWorldPosition;
        _activeArena.RevealFogAt(player.GlobalPosition);

        NordicAudioService.Play(NordicSfxKind.FrostWind, 0.52f);
        message = $"❖ Entered {_activePlan.DungeonTitle} — No Waystone Portals • 1 Life!";
        GameSession.Instance?.PostNotification(message);
        StateChanged?.Invoke();
        return true;
    }

    public static void Tick(float dt)
    {
        if (!_isPlayerInside || _activeArena is null)
        {
            return;
        }

        _elapsedSeconds += MathF.Max(0f, dt);
        if (PlayerController3D.Instance is { } player && GodotObject.IsInstanceValid(player))
        {
            _activeArena.RevealFogAt(player.GlobalPosition);
        }
    }

    public static bool TrySampleActiveDungeonHeight(float x, float z, out float height)
    {
        if (_activeArena is not null && GodotObject.IsInstanceValid(_activeArena)
            && MathF.Abs(x - ChallengeDungeonArena3D.ArenaCenterX) <= ChallengeDungeonArena3D.ArenaHalfExtent
            && MathF.Abs(z - ChallengeDungeonArena3D.ArenaCenterZ) <= ChallengeDungeonArena3D.ArenaHalfExtent)
        {
            height = _activeArena.SampleHeight(x, z);
            return true;
        }

        height = 0f;
        return false;
    }

    public static bool IsInsideDungeonBounds(Vector3 pos)
        => _activeArena is not null && GodotObject.IsInstanceValid(_activeArena) && _activeArena.IsInsideBounds(pos);

    public static void RecordPlayerDamageDealt(float amount)
    {
        if (_isPlayerInside && amount > 0f)
        {
            _damageDealt += amount;
        }
    }

    public static void RecordPlayerDamageTaken(float amount, DamageElement element)
    {
        if (_isPlayerInside && amount > 0f)
        {
            _damageTaken += amount;
            if (element == DamageElement.Cold)
            {
                _coldDamageTaken += amount;
            }
        }
    }

    public static void RecordDodgeSuccess()
    {
        if (_isPlayerInside)
        {
            _dodgesLanded++;
        }
    }

    public static void RecordDungeonEnemySlain(bool isBoss)
    {
        if (!_isPlayerInside)
        {
            return;
        }

        if (isBoss)
        {
            if (_bossSlain)
            {
                return;
            }
            _bossSlain = true;
            HandleBossSlain();
        }
        else
        {
            _mobsSlain++;
            StateChanged?.Invoke();
        }
    }

    public static bool ReturnPlayerToTownAfterVictory()
    {
        if (!_isPlayerInside || !_isVictoryReturnReady)
        {
            return false;
        }

        if (PlayerController3D.Instance is { } player && GodotObject.IsInstanceValid(player))
        {
            Vector3 townPos = LaplandWorldBuilder.Instance?.TownSpawnPoint ?? new Vector3(0f, 3f, 2f);
            player.Velocity = Vector3.Zero;
            player.GlobalPosition = townPos + new Vector3(0f, 0.5f, 0f);
        }

        ClosePortalAndCleanupArena();
        GameSession.Instance?.PostNotification("★ Returned safely from the Elder Challenge Rift! Inspect your Run Stats at the Elder Portal.");
        return true;
    }

    public static bool AbandonRiftAndReturnToTown(out string message)
    {
        if (!_isPlayerInside || _activePlan is null)
        {
            message = "Not currently inside a Challenge Rift.";
            return false;
        }

        if (_isVictoryReturnReady)
        {
            bool ok = ReturnPlayerToTownAfterVictory();
            message = ok ? "Returned safely to Rovakylä Village!" : "Unable to return to Rovakylä.";
            return ok;
        }

        ChallengeRunRecord rec = BuildRunRecord(
            ChallengeRunOutcome.Abandoned,
            fatalSummary: "Retreated to Rovakylä (Rift Abandoned)");
        PersistRunRecord(rec);

        if (PlayerController3D.Instance is { } player && GodotObject.IsInstanceValid(player))
        {
            player.DismountImmediate(playVfx: false);
            Vector3 townPos = LaplandWorldBuilder.Instance?.TownSpawnPoint ?? new Vector3(0f, 3f, 2f);
            player.Velocity = Vector3.Zero;
            player.GlobalPosition = townPos + new Vector3(0f, 0.5f, 0f);
        }

        ClosePortalAndCleanupArena();
        message = "⚑ Abandoned Challenge Rift and returned to Rovakylä Village (Rift sealed).";
        GameSession.Instance?.PostNotification(message);
        return true;
    }

    public static void ResetForNewSession()
    {
        ClosePortalAndCleanupArena();
        LastCompletedRecord = null;
    }

    private static void EnsureTelemetrySubscribed()
    {
        if (_telemetrySubscribed || GameSession.Instance is null)
        {
            return;
        }

        GameSession.Instance.PlayerDied += HandlePlayerDeath;
        GameSession.Instance.PotionUsed += HandlePotionUsed;
        _telemetrySubscribed = true;
    }

    private static void HandlePotionUsed()
    {
        if (_isPlayerInside)
        {
            _potionsUsed++;
        }
    }

    private static void HandleBossSlain()
    {
        if (_activePlan is null || _activeArena is null)
        {
            return;
        }

        _isVictoryReturnReady = true;
        _activeArena.RevealFogAt(_activeArena.BossSanctumWorldPosition);
        _activeArena.SpawnVictoryExitAndChest();
        ChallengeRunRecord rec = BuildRunRecord(ChallengeRunOutcome.Victory, fatalSummary: "Survived — Boss Slain!");
        PersistRunRecord(rec);

        NordicAudioService.Play(NordicSfxKind.LevelUpHorn, 1.0f);
        GameSession.Instance?.PostNotification(
            $"★ RIFT CLEARED! {_activePlan.BossName} fell in {_elapsedSeconds:0.#}s ({rec.AverageDps:0.#} DPS). Strongbox [B], Hoard Chest & Exit [E] summoned!");
        StateChanged?.Invoke();
    }

    private static void HandlePlayerDeath(PlayerDeathReport report)
    {
        if (!_isPlayerInside || _activePlan is null)
        {
            return;
        }

        string sealedTitle = _activePlan.DungeonTitle;
        string fatal = $"{report.KillerName} (Lv {report.KillerLevel}) — {report.KillingAttackName} ({report.KillingFinalDamage:0} {report.KillingElement} dmg)";
        ChallengeRunRecord rec = BuildRunRecord(ChallengeRunOutcome.Defeated, fatal);
        PersistRunRecord(rec);

        // Hardcore single-attempt rule: death permanently closes the rift portal & prevents respawning inside!
        ClosePortalAndCleanupArena();
        GameSession.Instance?.PostNotification(
            $"☠ Challenge Rift Sealed! {sealedTitle} collapsed after your defeat — check Run Stats at the Elder Portal.");
    }

    private static ChallengeRunRecord BuildRunRecord(ChallengeRunOutcome outcome, string fatalSummary)
    {
        ChallengeDungeonPlan plan = _activePlan!;
        float duration = MathF.Max(1.0f, _elapsedSeconds);
        float avgDps = _damageDealt / duration;
        long currentGold = GameSession.Instance?.ActiveCharacter?.Gold ?? _goldAtEntry;
        int prevRuns = GameSession.Instance?.ActiveCharacter?.ChallengeRunHistory.Count ?? 0;

        string tip = BuildImprovementTip(outcome, duration, avgDps);

        return new ChallengeRunRecord
        {
            RunNumber = prevRuns + 1,
            CompletedUtc = DateTime.UtcNow,
            Seed = plan.Seed,
            AreaLevel = plan.AreaLevel,
            Biome = plan.Biome,
            DungeonTitle = plan.DungeonTitle,
            StoryHook = plan.MobRosterSummary,
            BossName = plan.BossName,
            BossAffixes = $"{FormatAffixName(plan.BossAffix1Id)} • {FormatAffixName(plan.BossAffix2Id)}",
            Outcome = outcome,
            DurationSeconds = duration,
            MobsSlain = _mobsSlain,
            TotalMobs = plan.MobCount,
            BossSlain = _bossSlain,
            DamageDealt = MathF.Round(_damageDealt),
            DamageTaken = MathF.Round(_damageTaken),
            AverageDps = MathF.Round(avgDps, 1),
            PotionsUsed = _potionsUsed,
            DodgesLanded = _dodgesLanded,
            GoldCost = plan.GoldCost,
            GoldEarned = Math.Max(0L, currentGold - _goldAtEntry),
            FatalBlowSummary = fatalSummary,
            ImprovementTip = tip
        };
    }

    private static string BuildImprovementTip(ChallengeRunOutcome outcome, float duration, float avgDps)
    {
        int heroLv = GameSession.Instance?.ActiveCharacter?.Level ?? 1;
        int planLv = _activePlan?.AreaLevel ?? 1;

        if (outcome == ChallengeRunOutcome.Victory)
        {
            if (_potionsUsed == 0 && _damageTaken < 200f)
            {
                return $"Dominant clear at {avgDps:0.#} DPS! Try generating a Level {Math.Min(MaxDungeonLevel, planLv + 2)} rift next.";
            }
            return $"Clean clear ({_dodgesLanded} dodges, {_potionsUsed} potions). Temper armor or push +1/+2 Dungeon Levels for sharper loot.";
        }

        if (planLv >= heroLv + 3)
        {
            return $"Rift Lv {planLv} outleveled your Lv {heroLv} hero (+{planLv - heroLv}). Run Lv {Math.Max(1, heroLv)}–{heroLv + 1} or upgrade gear at Ilmari's Forge.";
        }
        if (_coldDamageTaken > _damageTaken * 0.40f)
        {
            return "Heavy Cold losses! Socket/temper Cold Resist (Pakkanen) armor before re-challenging frost packs.";
        }
        if (_dodgesLanded == 0 && _damageTaken > 120f)
        {
            return "Zero i-frame dodges landed — press [Shift] during red ground telegraphs & boss windups!";
        }
        if (_potionsUsed == 0 && (GameSession.Instance?.ActiveCharacter?.PotionCount ?? 0) > 0)
        {
            return "Fell with unused Healing Potions — tap [R] earlier when dipping below 55% Life.";
        }
        if (duration > 45f && avgDps < 35f)
        {
            return $"Sustained {avgDps:0.#} DPS — temper your weapon (+Attack Power / Crit) & invest Skill Points [K] before retrying.";
        }
        return "Pull packs near boulders to limit surrounded angles and save [Shift] dodge for the Yellow Boss slam.";
    }

    private static void PersistRunRecord(ChallengeRunRecord record)
    {
        LastCompletedRecord = record;
        if (GameSession.Instance?.ActiveCharacter is { } hero)
        {
            hero.ChallengeRunHistory ??= new List<ChallengeRunRecord>();
            hero.ChallengeRunHistory.Insert(0, record);
            if (hero.ChallengeRunHistory.Count > 50)
            {
                hero.ChallengeRunHistory.RemoveRange(50, hero.ChallengeRunHistory.Count - 50);
            }
            GameSession.Instance.SaveActiveCharacter();
        }
    }

    private static void ClosePortalAndCleanupArena()
    {
        if (BeyondTheWall.UI.WorldMapService.CustomWaypointXZ is { } wp &&
            MathF.Abs(wp.X - ChallengeDungeonArena3D.ArenaCenterX) <= ChallengeDungeonArena3D.ArenaHalfExtent + 25f &&
            MathF.Abs(wp.Y - ChallengeDungeonArena3D.ArenaCenterZ) <= ChallengeDungeonArena3D.ArenaHalfExtent + 25f)
        {
            BeyondTheWall.UI.WorldMapService.SetCustomWaypoint(null);
        }

        if (_activeArena is not null && GodotObject.IsInstanceValid(_activeArena))
        {
            _activeArena.DespawnAndCleanup();
        }

        _activeArena = null;
        _activePlan = null;
        _isPortalOpen = false;
        _isPlayerInside = false;
        _isVictoryReturnReady = false;
        StateChanged?.Invoke();
    }

    private static string FormatArchetypeLabel(EnemyArchetype arch) => arch switch
    {
        EnemyArchetype.RabidTimberWolf => "Wolves",
        EnemyArchetype.OutlawHighwayman => "Outlaws",
        EnemyArchetype.VikingRaider => "Vikings",
        EnemyArchetype.KontioBear => "Kontio Bears",
        EnemyArchetype.AhmaWolverine => "Wolverines",
        EnemyArchetype.LouhiCultist => "Cultists",
        EnemyArchetype.DraugrBerserker => "Draugr",
        EnemyArchetype.RimeSwornGeneral => "Rime Generals",
        EnemyArchetype.IceMephit => "Ice Mephits",
        EnemyArchetype.WinterWolf => "Winter Wolves",
        EnemyArchetype.Owlbear => "Owlbears",
        EnemyArchetype.Banshee => "Banshees",
        EnemyArchetype.FrostTroll => "Frost Trolls",
        EnemyArchetype.FrostGiant => "Frost Giants",
        EnemyArchetype.WerewolfBerserker => "Werewolves",
        EnemyArchetype.BarrowWight => "Barrow Wights",
        EnemyArchetype.RevenantKnight => "Revenant Knights",
        EnemyArchetype.AbominableYeti => "Abominable Yetis",
        EnemyArchetype.FrostTreant => "Frost Treants",
        EnemyArchetype.IceDevil => "Ice Devils",
        EnemyArchetype.Remorhaz => "Remorhazes",
        EnemyArchetype.YoungWhiteDragon => "White Dragons",
        _ => arch.ToString()
    };

    private static string FormatAffixName(int affixId) => (ChampionAffixKind)affixId switch
    {
        ChampionAffixKind.Frostbound => "Frostbound",
        ChampionAffixKind.BogIronPlated => "Bog-Iron Plated",
        ChampionAffixKind.Swiftstalker => "Swiftstalker",
        ChampionAffixKind.Bloodthirsty => "Bloodthirsty",
        ChampionAffixKind.Stormcharged => "Stormcharged",
        _ => "Feral"
    };
}
