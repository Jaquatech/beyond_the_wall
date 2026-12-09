using System;
using System.Collections.Generic;
using Godot;

namespace BeyondTheWall.Gameplay.Enemies;

/// <summary>
/// Tactical battlefield role assigned to each monster archetype so mixed packs form coordinated
/// shield walls, rear-arc flankers, mid-range skirmishers, and guarded caster backlines.
/// </summary>
public enum EnemyTacticalRole
{
    Vanguard = 0,
    Flanker = 1,
    Skirmisher = 2,
    ArtillerySupport = 3
}

/// <summary>
/// Lightweight pack-level AI coordinator providing attack token budgeting (preventing mindless simultaneous dogpiles),
/// shared pack aggro alerts, squad rally throttles, role-based surround steering, and support-ward target selection.
/// </summary>
public static class SquadTacticsService
{
    public const int BaseMaxConcurrentMeleeAttackers = 2;
    public const int ExpandedMaxConcurrentMeleeAttackers = 3;
    public const int MaxConcurrentRangedCasters = 3;
    private const double TokenLeaseTimeoutSeconds = 2.8;
    private const double SquadRallyCooldownSeconds = 11.5;

    private static readonly Dictionary<ulong, double> ActiveMeleeTokens = new();
    private static readonly Dictionary<ulong, double> ActiveRangedTokens = new();
    private static double _lastSquadRallySeconds = -999.0;

    /// <summary>
    /// Maps an enemy archetype to its coordinated squad role.
    /// </summary>
    public static EnemyTacticalRole GetRoleForArchetype(EnemyArchetype archetype) => archetype switch
    {
        EnemyArchetype.RabidTimberWolf or EnemyArchetype.AhmaWolverine or EnemyArchetype.WinterWolf
            or EnemyArchetype.WerewolfBerserker => EnemyTacticalRole.Flanker,
        EnemyArchetype.OutlawHighwayman or EnemyArchetype.DraugrBerserker
            or EnemyArchetype.BarrowWight => EnemyTacticalRole.Skirmisher,
        EnemyArchetype.LouhiCultist or EnemyArchetype.IceMephit or EnemyArchetype.Banshee => EnemyTacticalRole.ArtillerySupport,
        _ => EnemyTacticalRole.Vanguard
    };

    private static double ResolveClockSeconds(double? nowSeconds) =>
        nowSeconds ?? (Time.GetTicksMsec() / 1000.0);

    private static void PruneExpiredTokens(Dictionary<ulong, double> table, double now)
    {
        if (table.Count == 0)
        {
            return;
        }

        List<ulong>? expired = null;
        foreach (var kv in table)
        {
            if (now - kv.Value > TokenLeaseTimeoutSeconds)
            {
                expired ??= new List<ulong>(4);
                expired.Add(kv.Key);
            }
        }

        if (expired is not null)
        {
            for (int i = 0; i < expired.Count; i++)
            {
                table.Remove(expired[i]);
            }
        }
    }

    /// <summary>
    /// Attempts to lease an attack token for an enemy. Priority bosses/rares bypass caps so major threats stay dangerous,
    /// while pack members queue and maneuver around flanks instead of piling through one point.
    /// </summary>
    public static bool TryAcquireAttackToken(
        ulong agentId,
        bool isRanged,
        bool isPriorityBoss,
        int activeAggroCount = 1,
        double? nowSeconds = null)
    {
        if (isPriorityBoss)
        {
            return true;
        }

        double now = ResolveClockSeconds(nowSeconds);
        Dictionary<ulong, double> table = isRanged ? ActiveRangedTokens : ActiveMeleeTokens;
        PruneExpiredTokens(table, now);

        if (table.ContainsKey(agentId))
        {
            table[agentId] = now;
            return true;
        }

        int cap = isRanged
            ? MaxConcurrentRangedCasters
            : (activeAggroCount >= 6 ? ExpandedMaxConcurrentMeleeAttackers : BaseMaxConcurrentMeleeAttackers);

        if (table.Count >= cap)
        {
            return false;
        }

        table[agentId] = now;
        return true;
    }

    /// <summary>
    /// Releases any attack token currently held by <paramref name="agentId"/>.
    /// </summary>
    public static void ReleaseAttackToken(ulong agentId)
    {
        ActiveMeleeTokens.Remove(agentId);
        ActiveRangedTokens.Remove(agentId);
    }

    /// <summary>
    /// Clears all active attack tokens and rally cooldowns (used between scenes and unit self-tests).
    /// </summary>
    public static void ResetAllTokens()
    {
        ActiveMeleeTokens.Clear();
        ActiveRangedTokens.Clear();
        _lastSquadRallySeconds = -999.0;
    }

    /// <summary>
    /// Returns true when enough time has passed for a pack leader or alpha to trigger a coordinated howl/warcry rally.
    /// </summary>
    public static bool TryTriggerSquadRally(double? nowSeconds = null)
    {
        double now = ResolveClockSeconds(nowSeconds);
        if (now - _lastSquadRallySeconds < SquadRallyCooldownSeconds)
        {
            return false;
        }

        _lastSquadRallySeconds = now;
        return true;
    }

    /// <summary>
    /// Alerts nearby unaggroed packmates within <paramref name="radius"/> so a group engages together
    /// (preserving fog-of-war secrecy on unrevealed Challenge Rift overlords).
    /// </summary>
    public static int NotifyPackAlert(EnemyAgent3D alerter, float radius = 14.5f)
    {
        if (!GodotObject.IsInstanceValid(alerter) || !alerter.IsInsideTree() || alerter.GetTree() is not { } tree)
        {
            return 0;
        }

        float radiusSq = radius * radius;
        Vector3 origin = alerter.GlobalPosition;
        int awakened = 0;

        foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
        {
            if (node is not EnemyAgent3D other ||
                other == alerter ||
                !GodotObject.IsInstanceValid(other) ||
                !other.IsAlive ||
                other.IsAggroed ||
                other.Archetype == EnemyArchetype.TrainingDummy ||
                other.HasMeta("challenge_dungeon_boss"))
            {
                continue;
            }

            float dx = other.GlobalPosition.X - origin.X;
            float dz = other.GlobalPosition.Z - origin.Z;
            if ((dx * dx) + (dz * dz) <= radiusSq)
            {
                other.AlertFromSquad(alerter);
                awakened++;
            }
        }

        return awakened;
    }

    /// <summary>
    /// Finds the most injured living aggroed non-caster ally within <paramref name="maxRange"/> eligible for a Frost Ward.
    /// </summary>
    public static EnemyAgent3D? FindMostInjuredAllyForWard(EnemyAgent3D caster, float maxRange = 16.0f)
    {
        if (!GodotObject.IsInstanceValid(caster) || !caster.IsInsideTree() || caster.GetTree() is not { } tree)
        {
            return null;
        }

        float rangeSq = maxRange * maxRange;
        Vector3 origin = caster.GlobalPosition;
        EnemyAgent3D? best = null;
        float lowestRatio = 0.85f;

        foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
        {
            if (node is not EnemyAgent3D other ||
                other == caster ||
                !GodotObject.IsInstanceValid(other) ||
                !other.IsAlive ||
                !other.IsAggroed ||
                other.Archetype == EnemyArchetype.TrainingDummy ||
                other.Archetype is EnemyArchetype.LouhiCultist or EnemyArchetype.IceMephit or EnemyArchetype.Banshee ||
                other.HasActiveFrostWard)
            {
                continue;
            }

            float dx = other.GlobalPosition.X - origin.X;
            float dz = other.GlobalPosition.Z - origin.Z;
            if ((dx * dx) + (dz * dz) > rangeSq)
            {
                continue;
            }

            float ratio = other.MaxHealth > 1f ? (other.CurrentHealth / other.MaxHealth) : 1f;
            if (ratio < lowestRatio)
            {
                lowestRatio = ratio;
                best = other;
            }
        }

        return best;
    }

    /// <summary>
    /// Computes the desired world-space XZ tactical coordinate for an enemy based on its <see cref="EnemyTacticalRole"/>,
    /// whether it holds an attack token, hero facing direction, and allied frontline shield position.
    /// </summary>
    public static Vector3 ComputeTacticalSteerTarget(
        EnemyTacticalRole role,
        Vector3 heroPos,
        Vector3 selfPos,
        Vector3 heroFacingFlat,
        float standOffDist,
        int slotIndex,
        bool hasAttackToken,
        Vector3? nearestFrontlineAllyPos = null)
    {
        Vector3 forward = new(heroFacingFlat.X, 0f, heroFacingFlat.Z);
        if (forward.LengthSquared() < 0.0001f)
        {
            forward = Vector3.Forward;
        }
        else
        {
            forward = forward.Normalized();
        }

        int slotSign = (slotIndex % 2 == 0) ? 1 : -1;
        int laneTier = Math.Abs(slotIndex) % 3;

        switch (role)
        {
            case EnemyTacticalRole.Vanguard:
            {
                // Hold the frontal arc in front of the hero's sightline; push closer when holding an attack token
                float angleDeg = laneTier switch
                {
                    0 => 0f,
                    1 => 34f * slotSign,
                    _ => -34f * slotSign
                };
                Vector3 arcDir = RotateFlat(forward, Mathf.DegToRad(angleDeg));
                float ringRadius = hasAttackToken ? MathF.Max(1.75f, standOffDist) : MathF.Max(3.2f, standOffDist + 1.15f);
                return new Vector3(heroPos.X + (arcDir.X * ringRadius), selfPos.Y, heroPos.Z + (arcDir.Z * ringRadius));
            }

            case EnemyTacticalRole.Flanker:
            {
                // Circle wide behind/beside the hero's back rather than charging headlong into weapons
                float angleDeg = (142f + laneTier * 14f) * slotSign;
                Vector3 backFlankDir = RotateFlat(forward, Mathf.DegToRad(angleDeg));
                float ringRadius = hasAttackToken ? MathF.Max(1.85f, standOffDist) : 4.9f + (laneTier * 0.45f);
                return new Vector3(heroPos.X + (backFlankDir.X * ringRadius), selfPos.Y, heroPos.Z + (backFlankDir.Z * ringRadius));
            }

            case EnemyTacticalRole.Skirmisher:
            {
                // Harass from side-flank throwing range when un-tokened; close into flank melee when tokened
                float angleDeg = (76f + laneTier * 18f) * slotSign;
                Vector3 sideDir = RotateFlat(forward, Mathf.DegToRad(angleDeg));
                float ringRadius = hasAttackToken ? MathF.Max(1.9f, standOffDist) : (6.6f + laneTier * 0.7f);
                return new Vector3(heroPos.X + (sideDir.X * ringRadius), selfPos.Y, heroPos.Z + (sideDir.Z * ringRadius));
            }

            case EnemyTacticalRole.ArtillerySupport:
            default:
            {
                // Stay behind a living Vanguard/ally screen relative to the hero when possible
                if (nearestFrontlineAllyPos is { } shieldPos)
                {
                    Vector3 fromHeroToShield = new(shieldPos.X - heroPos.X, 0f, shieldPos.Z - heroPos.Z);
                    if (fromHeroToShield.LengthSquared() > 0.25f)
                    {
                        Vector3 screenDir = RotateFlat(fromHeroToShield.Normalized(), Mathf.DegToRad(14f * slotSign));
                        float safeDist = MathF.Max(8.8f, fromHeroToShield.Length() + 4.8f);
                        return new Vector3(heroPos.X + (screenDir.X * safeDist), selfPos.Y, heroPos.Z + (screenDir.Z * safeDist));
                    }
                }

                Vector3 awayFromHero = new(selfPos.X - heroPos.X, 0f, selfPos.Z - heroPos.Z);
                Vector3 baseDir = awayFromHero.LengthSquared() > 0.05f ? awayFromHero.Normalized() : forward;
                Vector3 orbited = RotateFlat(baseDir, Mathf.DegToRad(18f * slotSign));
                return new Vector3(heroPos.X + (orbited.X * 9.4f), selfPos.Y, heroPos.Z + (orbited.Z * 9.4f));
            }
        }
    }

    private static Vector3 RotateFlat(Vector3 dir, float radians)
    {
        float c = MathF.Cos(radians);
        float s = MathF.Sin(radians);
        return new Vector3((dir.X * c) - (dir.Z * s), 0f, (dir.X * s) + (dir.Z * c));
    }
}
