using System.Collections.Generic;
using BeyondTheWall.Core.Contracts;
using Godot;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Single incoming hit entry recorded in the player's rolling combat damage history prior to death.
/// </summary>
public sealed record DamageLogEntry(
    string AttackerName,
    int AttackerLevel,
    string AttackName,
    DamageElement Element,
    float RawDamage,
    float FinalDamage,
    float MitigationPercent);

/// <summary>
/// Detailed recap generated when the player falls in battle, explaining the fatal blow,
/// recent hits taken, level/resistance cause analysis, and Deathstone coordinates.
/// </summary>
public sealed class PlayerDeathReport
{
    public string KillerName { get; init; } = "Unknown Foe";
    public int KillerLevel { get; init; } = 1;
    public int PlayerLevelAtDeath { get; init; } = 1;
    public string KillingAttackName { get; init; } = "Strike";
    public DamageElement KillingElement { get; init; } = DamageElement.Physical;
    public float KillingRawDamage { get; init; }
    public float KillingFinalDamage { get; init; }
    public float MitigationPercent { get; init; }
    public float PlayerMaxHealth { get; init; }
    public Vector3 DeathWorldPosition { get; init; }
    public string DeathSubZoneName { get; init; } = "Lapland Frontier";
    public string PrimaryCauseSummary { get; init; } = "";
    public string SurvivalAdvice { get; init; } = "";
    public IReadOnlyList<DamageLogEntry> RecentHits { get; init; } = new List<DamageLogEntry>();
}
