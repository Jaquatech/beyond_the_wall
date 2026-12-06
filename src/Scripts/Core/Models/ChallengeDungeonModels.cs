using System;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Procedural Lapland pocket-biome theme rolled by the Rovakylä Town Elder for Challenge Rift portals.
/// </summary>
public enum ChallengeBiomeKind
{
    RuskaBloodWoods = 0,
    FrozenTarnBasin = 1,
    KontioGraniteRavine = 2,
    MustanevaBlightFen = 3,
    RoutamuuriFrostSanctum = 4
}

/// <summary>
/// Final disposition of a single-attempt Town Elder Challenge Dungeon run.
/// </summary>
public enum ChallengeRunOutcome
{
    Victory = 0,
    Defeated = 1,
    Abandoned = 2
}

/// <summary>
/// Persistent combat & survival telemetry record saved per Challenge Dungeon attempt so players can inspect
/// run history and concrete improvement advice directly at the Rovakylä Elder Portal.
/// </summary>
public class ChallengeRunRecord
{
    public int RunNumber { get; set; }
    public DateTime CompletedUtc { get; set; } = DateTime.UtcNow;
    public int Seed { get; set; }
    public int AreaLevel { get; set; }
    public ChallengeBiomeKind Biome { get; set; }
    public string DungeonTitle { get; set; } = string.Empty;
    public string StoryHook { get; set; } = string.Empty;
    public string BossName { get; set; } = string.Empty;
    public string BossAffixes { get; set; } = string.Empty;
    public ChallengeRunOutcome Outcome { get; set; }
    public float DurationSeconds { get; set; }
    public int MobsSlain { get; set; }
    public int TotalMobs { get; set; }
    public bool BossSlain { get; set; }
    public float DamageDealt { get; set; }
    public float DamageTaken { get; set; }
    public float AverageDps { get; set; }
    public int PotionsUsed { get; set; }
    public int DodgesLanded { get; set; }
    public long GoldCost { get; set; }
    public long GoldEarned { get; set; }
    public string FatalBlowSummary { get; set; } = string.Empty;
    public string ImprovementTip { get; set; } = string.Empty;
}

/// <summary>
/// Generated D&amp;D-style frontier tale and encounter blueprint previewed by the Town Elder
/// before opening an isolated Challenge Portal.
/// </summary>
public sealed class ChallengeDungeonPlan
{
    public int Seed { get; init; }
    public int AreaLevel { get; init; }
    public long GoldCost { get; init; } = 1000L;
    public ChallengeBiomeKind Biome { get; init; }
    public string DungeonTitle { get; init; } = string.Empty;
    public string ElderStoryText { get; init; } = string.Empty;
    public string ObjectiveSummary { get; init; } = string.Empty;
    public string BossName { get; init; } = string.Empty;
    public int BossArchetypeId { get; init; }
    public int BossAffix1Id { get; init; }
    public int BossAffix2Id { get; init; }
    public string BossAffixesSummary { get; init; } = string.Empty;
    public int MobCount { get; init; }
    public int[] MobArchetypeIds { get; init; } = Array.Empty<int>();
    public string MobRosterSummary { get; init; } = string.Empty;
}
