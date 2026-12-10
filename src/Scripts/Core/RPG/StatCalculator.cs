using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Models;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Identifies each row in the Character Sheet (<c>[C]</c>) for itemized hover tooltips.
/// </summary>
public enum StatInspectKind
{
    AttackPower = 0,
    Armor = 1,
    MaxHealth = 2,
    MaxResource = 3,
    HealthRegen = 4,
    ResourceRegen = 5,
    Strength = 6,
    Intelligence = 7,
    Willpower = 8,
    Dexterity = 9,
    CritChance = 10,
    CritDamage = 11,
    ColdResist = 12,
    LightningResist = 13,
    CooldownReduction = 14,
    MoveSpeed = 15
}

/// <summary>
/// Single itemized contributor line (base stat, equipped gear piece, skill node, or derived attribute) for a stat tooltip.
/// </summary>
public sealed record StatSourceLine(
    string Label,
    string ValueText,
    ItemRarity? Rarity = null,
    bool IsSkillNode = false);

/// <summary>
/// Structured Diablo IV-style stat breakdown detailing what a stat grants and every source contributing to it.
/// </summary>
public sealed record StatBreakdownReport(
    string Title,
    string TotalValueText,
    string SummaryDescription,
    IReadOnlyList<string> GrantedEffectLines,
    IReadOnlyList<StatSourceLine> SourceLines);

/// <summary>
/// Net combat performance and survival delta produced by swapping an equipment candidate into a slot.
/// </summary>
public sealed record EquipmentComparisonDelta(
    float CurrentDps,
    float CandidateDps,
    float DpsDelta,
    float DpsDeltaPercent,
    float CurrentEhp,
    float CandidateEhp,
    float EhpDelta,
    float EhpDeltaPercent,
    float AttackPowerDelta,
    float MaxHealthDelta,
    float ArmorDelta,
    float CritChanceDeltaPct,
    float ColdResistDeltaPct,
    float LightningResistDeltaPct,
    float MoveSpeedDeltaPct);

/// <summary>
/// Aggregates base class attributes, level progression, equipped gear, and allocated skill nodes
/// into an immutable <see cref="ComputedCharacterStats"/> snapshot and generates itemized hover breakdowns.
/// </summary>
public static class StatCalculator
{
    /// <summary>
    /// Converts an uncapped elemental resistance rating into effective mitigation in <c>[0, 0.80]</c>
    /// with 1:1 scaling up to the 50% soft-cap and hyperbolic diminishing returns above it.
    /// </summary>
    public static float ApplyResistanceDiminishingReturns(float rawResistance)
    {
        float raw = MathF.Max(0f, rawResistance);
        if (raw <= 0.50f)
        {
            return raw;
        }

        float excess = raw - 0.50f;
        return Math.Clamp(0.50f + 0.30f * (excess / (excess + 0.45f)), 0f, 0.80f);
    }

    /// <summary>
    /// Computes physical damage mitigation against an attacker of <paramref name="attackerLevel"/> (hard-capped at 75%).
    /// </summary>
    public static float ComputePhysicalMitigation(float armor, int defenderLevel, int attackerLevel)
    {
        int defLv = Math.Max(1, defenderLevel);
        int atkLv = Math.Max(1, attackerLevel);
        int levelDisadvantage = Math.Max(0, atkLv - defLv);
        float effectiveArmor = MathF.Max(0f, armor);
        return Math.Clamp(
            effectiveArmor / MathF.Max(1f, effectiveArmor + 95f + (atkLv * 28f) + (levelDisadvantage * 38f)),
            0f,
            0.75f);
    }

    /// <summary>
    /// Computes elemental damage mitigation from a raw resistance rating after higher-level enemy pierce and diminishing returns.
    /// </summary>
    public static float ComputeElementalMitigation(float rawResistance, int defenderLevel, int attackerLevel)
    {
        int defLv = Math.Max(1, defenderLevel);
        int atkLv = Math.Max(1, attackerLevel);
        int levelDisadvantage = Math.Max(0, atkLv - defLv);
        float resistPierce = levelDisadvantage >= 3
            ? MathF.Min(0.45f, (levelDisadvantage - 2) * 0.10f)
            : 0f;

        return ApplyResistanceDiminishingReturns(MathF.Max(0f, rawResistance - resistPierce));
    }

    /// <summary>
    /// Centralized combat damage mitigation for <see cref="DamageElement"/> strikes against a hero of <paramref name="defenderLevel"/>.
    /// </summary>
    public static float ComputeDamageMitigation(
        ComputedCharacterStats stats,
        int defenderLevel,
        int attackerLevel,
        DamageElement element)
    {
        ArgumentNullException.ThrowIfNull(stats);

        float rawCold = stats.RawColdResistance > 0f ? stats.RawColdResistance : stats.ColdResistance;
        float rawLight = stats.RawLightningResistance > 0f ? stats.RawLightningResistance : stats.LightningResistance;

        float mitigation = element switch
        {
            DamageElement.Physical => ComputePhysicalMitigation(stats.Armor, defenderLevel, attackerLevel),
            DamageElement.Cold => ComputeElementalMitigation(rawCold, defenderLevel, attackerLevel),
            DamageElement.Lightning => ComputeElementalMitigation(rawLight, defenderLevel, attackerLevel),
            _ => ComputeElementalMitigation((rawCold + rawLight) * 0.15f, defenderLevel, attackerLevel)
        };

        return Math.Clamp(mitigation, 0f, 0.85f);
    }

    /// <summary>
    /// Computes an overall expected DPS rating incorporating Attack Power, Critical Strike stats, Cooldown Reduction, and Core Skill damage.
    /// </summary>
    public static float ComputeEffectiveDps(ComputedCharacterStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);

        float critMult = 1.0f + (stats.CritChance * MathF.Max(0f, stats.CritDamageMultiplier - 1.0f));
        float cadenceMult = 1.0f + (stats.CooldownReduction * 0.35f) + ((stats.CoreSkillDamageMultiplier - 1.0f) * 0.45f);
        return MathF.Round(stats.AttackPower * critMult * cadenceMult, 1);
    }

    /// <summary>
    /// Computes Weighted Effective Health (EHP) against an even-level 60% Physical / 25% Cold / 15% Lightning threat profile.
    /// </summary>
    public static float ComputeEffectiveHealth(ComputedCharacterStats stats, int defenderLevel)
    {
        ArgumentNullException.ThrowIfNull(stats);

        float rawCold = stats.RawColdResistance > 0f ? stats.RawColdResistance : stats.ColdResistance;
        float rawLight = stats.RawLightningResistance > 0f ? stats.RawLightningResistance : stats.LightningResistance;

        float physMit = ComputePhysicalMitigation(stats.Armor, defenderLevel, defenderLevel);
        float coldMit = ComputeElementalMitigation(rawCold, defenderLevel, defenderLevel);
        float lightMit = ComputeElementalMitigation(rawLight, defenderLevel, defenderLevel);

        float avgTaken = (0.60f * (1f - physMit)) + (0.25f * (1f - coldMit)) + (0.15f * (1f - lightMit));
        return MathF.Round(stats.MaxHealth / MathF.Max(0.15f, avgTaken));
    }

    /// <summary>
    /// Non-mutating equipment swap simulator returning exact DPS, EHP, and core attribute deltas for <paramref name="candidateItem"/>.
    /// </summary>
    public static EquipmentComparisonDelta SimulateEquipDelta(
        CharacterSaveData character,
        ItemData candidateItem,
        EquipmentSlot? targetSlotOverride = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(candidateItem);

        ComputedCharacterStats before = Recalculate(character);

        var simulatedEquipped = character.EquippedItems is not null
            ? new Dictionary<EquipmentSlot, ItemData>(character.EquippedItems)
            : new Dictionary<EquipmentSlot, ItemData>();
        EquipmentSlot targetSlot = targetSlotOverride ?? candidateItem.Slot;
        simulatedEquipped[targetSlot] = candidateItem;

        var simulated = new CharacterSaveData
        {
            CharacterId = character.CharacterId,
            CharacterName = character.CharacterName,
            ClassType = character.ClassType,
            Level = character.Level,
            EquippedItems = simulatedEquipped,
            AllocatedSkillNodes = character.AllocatedSkillNodes is not null
                ? new Dictionary<string, int>(character.AllocatedSkillNodes)
                : new Dictionary<string, int>()
        };

        ComputedCharacterStats after = Recalculate(simulated);

        float dpsDelta = after.EffectiveDps - before.EffectiveDps;
        float dpsPct = before.EffectiveDps > 0.1f ? (dpsDelta / before.EffectiveDps) * 100f : 0f;
        float ehpDelta = after.EffectiveHealth - before.EffectiveHealth;
        float ehpPct = before.EffectiveHealth > 0.1f ? (ehpDelta / before.EffectiveHealth) * 100f : 0f;

        return new EquipmentComparisonDelta(
            CurrentDps: before.EffectiveDps,
            CandidateDps: after.EffectiveDps,
            DpsDelta: MathF.Round(dpsDelta, 1),
            DpsDeltaPercent: MathF.Round(dpsPct, 1),
            CurrentEhp: before.EffectiveHealth,
            CandidateEhp: after.EffectiveHealth,
            EhpDelta: MathF.Round(ehpDelta),
            EhpDeltaPercent: MathF.Round(ehpPct, 1),
            AttackPowerDelta: MathF.Round(after.AttackPower - before.AttackPower, 1),
            MaxHealthDelta: MathF.Round(after.MaxHealth - before.MaxHealth),
            ArmorDelta: MathF.Round(after.Armor - before.Armor),
            CritChanceDeltaPct: MathF.Round((after.CritChance - before.CritChance) * 100f, 1),
            ColdResistDeltaPct: MathF.Round((after.ColdResistance - before.ColdResistance) * 100f, 1),
            LightningResistDeltaPct: MathF.Round((after.LightningResistance - before.LightningResistance) * 100f, 1),
            MoveSpeedDeltaPct: MathF.Round((after.MoveSpeedMultiplier - before.MoveSpeedMultiplier) * 100f, 1));
    }
    /// <summary>
    /// Computes the complete runtime stat profile for <paramref name="character"/>.
    /// </summary>
    public static ComputedCharacterStats Recalculate(CharacterSaveData character)
    {
        ArgumentNullException.ThrowIfNull(character);

        int level = Math.Clamp(character.Level, 1, 60);
        int levelGrowth = level - 1;
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;

        float maxHealth = isWarrior ? 140f + levelGrowth * 28f : 105f + levelGrowth * 20f;
        float maxResource = 100f;
        float bonusMaxResource = 0f;
        float healthRegen = (isWarrior ? 1.8f : 1.0f) + (levelGrowth * 0.20f);
        float resourceRegen = isWarrior ? 0f : 3.8f;
        float attackPower = 14f + levelGrowth * 3.5f;
        float attackPowerPercent = 0f;
        float armor = isWarrior ? 40f + levelGrowth * 6f : 20f + levelGrowth * 3.5f;

        float strength = isWarrior ? 18f + levelGrowth * 3.0f : 8f + levelGrowth * 1.0f;
        float intelligence = isWarrior ? 8f + levelGrowth * 1.0f : 18f + levelGrowth * 3.0f;
        float willpower = isWarrior ? 12f + levelGrowth * 1.5f : 14f + levelGrowth * 2.0f;
        float dexterity = 10f + levelGrowth * 1.5f;

        float critChance = 0.05f;
        float critDamage = 1.50f;
        float moveSpeed = 1.0f;
        float cooldownReduction = 0f;
        float coldResist = 0f;
        float lightningResist = 0f;
        float coreSkillDamage = 1.0f;
        bool hasUkonVasara = false;

        if (character.EquippedItems is not null)
        {
            foreach ((EquipmentSlot slot, ItemData item) in character.EquippedItems)
            {
                if (item is null)
                {
                    continue;
                }

                if (string.Equals(item.TemplateId, "ukon_vasara", StringComparison.OrdinalIgnoreCase))
                {
                    hasUkonVasara = true;
                }

                float effectiveBase = item.EffectiveBaseStatValue;
                if (slot == EquipmentSlot.MainHand)
                {
                    attackPower += effectiveBase;
                }
                else if (slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet)
                {
                    float resistBonus = effectiveBase * 0.01f;
                    coldResist += resistBonus;
                    lightningResist += resistBonus;
                }
                else if (slot == EquipmentSlot.Relic)
                {
                    maxHealth += effectiveBase;
                    attackPower += MathF.Max(1f, effectiveBase * 0.25f);
                }
                else if (IsArmorSlot(slot))
                {
                    armor += effectiveBase;
                }

                if (item.Affixes is null)
                {
                    continue;
                }

                foreach (ItemAffix affix in item.Affixes)
                {
                    ApplyAffix(
                        affix.StatId,
                        item.GetEffectiveAffixValue(affix),
                        ref maxHealth,
                        ref attackPower,
                        ref armor,
                        ref strength,
                        ref intelligence,
                        ref willpower,
                        ref dexterity,
                        ref critChance,
                        ref critDamage,
                        ref moveSpeed,
                        ref cooldownReduction,
                        ref coldResist,
                        ref lightningResist,
                        ref coreSkillDamage);
                }
            }
        }

        if (character.AllocatedSkillNodes is not null)
        {
            foreach ((string nodeId, int rank) in character.AllocatedSkillNodes)
            {
                if (rank <= 0)
                {
                    continue;
                }

                ApplySkillNodeBonus(
                    nodeId,
                    rank,
                    ref maxHealth,
                    ref bonusMaxResource,
                    ref healthRegen,
                    ref resourceRegen,
                    ref attackPower,
                    ref attackPowerPercent,
                    ref armor,
                    ref strength,
                    ref intelligence,
                    ref critChance,
                    ref critDamage,
                    ref moveSpeed,
                    ref cooldownReduction,
                    ref coldResist,
                    ref lightningResist,
                    ref coreSkillDamage);
            }
        }

        // Derived attribute scaling
        float primaryAttribute = isWarrior ? strength : intelligence;
        attackPower = (attackPower + primaryAttribute * 0.8f) * (1f + attackPowerPercent);
        armor += isWarrior ? (strength * 0.5f) : (strength * 0.5f) + (intelligence * 0.30f);
        maxHealth += willpower * 2.5f;
        healthRegen += (willpower * 0.08f) + (strength * 0.03f);
        critChance += dexterity * 0.002f;
        coldResist += (willpower * 0.002f) + (intelligence * 0.0005f);
        lightningResist += (willpower * 0.002f) + (intelligence * 0.0005f);

        if (!isWarrior)
        {
            maxResource = 100f + bonusMaxResource + intelligence * 1.5f;
            resourceRegen += (intelligence * 0.035f) + (willpower * 0.045f);
        }
        else
        {
            maxResource = 100f + bonusMaxResource;
        }

        float rawCold = MathF.Max(0f, coldResist);
        float rawLight = MathF.Max(0f, lightningResist);

        ComputedCharacterStats prelim = new()
        {
            MaxHealth = MathF.Round(maxHealth),
            MaxResource = MathF.Round(maxResource),
            HealthRegenPerSec = MathF.Round(healthRegen, 1),
            ResourceRegenPerSec = MathF.Round(resourceRegen, 1),
            AttackPower = MathF.Round(attackPower, 1),
            Armor = MathF.Round(armor),
            Strength = MathF.Round(strength),
            Intelligence = MathF.Round(intelligence),
            Willpower = MathF.Round(willpower),
            Dexterity = MathF.Round(dexterity),
            CritChance = Math.Clamp(critChance, 0.05f, 0.85f),
            CritDamageMultiplier = MathF.Max(1.50f, critDamage),
            MoveSpeedMultiplier = MathF.Max(0.50f, moveSpeed),
            CooldownReduction = Math.Clamp(cooldownReduction, 0f, 0.50f),
            ColdResistance = ApplyResistanceDiminishingReturns(rawCold),
            LightningResistance = ApplyResistanceDiminishingReturns(rawLight),
            RawColdResistance = rawCold,
            RawLightningResistance = rawLight,
            CoreSkillDamageMultiplier = 1.0f + (MathF.Max(0f, coreSkillDamage - 1.0f) / (1.0f + (MathF.Max(0f, coreSkillDamage - 1.0f) * 0.72f))),
            HasUkonVasaraMythic = hasUkonVasara
        };

        return new ComputedCharacterStats
        {
            MaxHealth = prelim.MaxHealth,
            MaxResource = prelim.MaxResource,
            HealthRegenPerSec = prelim.HealthRegenPerSec,
            ResourceRegenPerSec = prelim.ResourceRegenPerSec,
            AttackPower = prelim.AttackPower,
            Armor = prelim.Armor,
            Strength = prelim.Strength,
            Intelligence = prelim.Intelligence,
            Willpower = prelim.Willpower,
            Dexterity = prelim.Dexterity,
            CritChance = prelim.CritChance,
            CritDamageMultiplier = prelim.CritDamageMultiplier,
            MoveSpeedMultiplier = prelim.MoveSpeedMultiplier,
            CooldownReduction = prelim.CooldownReduction,
            ColdResistance = prelim.ColdResistance,
            LightningResistance = prelim.LightningResistance,
            RawColdResistance = prelim.RawColdResistance,
            RawLightningResistance = prelim.RawLightningResistance,
            CoreSkillDamageMultiplier = prelim.CoreSkillDamageMultiplier,
            HasUkonVasaraMythic = prelim.HasUkonVasaraMythic,
            EffectiveDps = ComputeEffectiveDps(prelim),
            EffectiveHealth = ComputeEffectiveHealth(prelim, level)
        };
    }

    /// <summary>
    /// Builds an itemized breakdown of <paramref name="kind"/> showing what it does for the character
    /// and every equipped item, skill node, and attribute contributing to its current total.
    /// </summary>
    public static StatBreakdownReport BuildStatBreakdown(
        CharacterSaveData character,
        ComputedCharacterStats stats,
        StatInspectKind kind)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(stats);

        int level = Math.Clamp(character.Level, 1, 60);
        int g = level - 1;
        bool isWarrior = character.ClassType == CharacterClassType.Warrior;
        string className = isWarrior ? "Warrior" : "Sorcerer";

        var effects = new List<string>();
        var sources = new List<StatSourceLine>();

        switch (kind)
        {
            case StatInspectKind.Intelligence:
            {
                float intVal = stats.Intelligence;
                sources.Add(new($"Base + Level {level} {className}", $"+{(isWarrior ? 8f + g * 1.0f : 18f + g * 3.0f):0}"));
                AppendAffixSources(character, "intelligence", v => $"+{v:0}", sources);
                AppendSkillSource(character, "sorc_vakivoima_flow", r => $"+{r * 12}", sources);

                if (!isWarrior)
                {
                    effects.Add($"+{intVal * 0.8f:0.0} Base Attack Power (+0.8 per point — Primary Sorcerer Stat)");
                    effects.Add($"+{MathF.Round(intVal * 1.5f):0} Max Mana (+1.5 per point)");
                    effects.Add($"+{intVal * 0.035f:0.0}/s Mana Regen (+0.035/s per point)");
                }
                effects.Add($"+{intVal * 0.05f:0.0}% Cold & Lightning Resist (+0.05% per point)");

                return new StatBreakdownReport(
                    "Intelligence (Viisaus)",
                    $"{intVal:0}",
                    isWarrior
                        ? "Arcane foresight that wards against Lapland frost and storm magic."
                        : "Primary Tietäjä attribute — empowers spell damage, expands Mana pool, and sustains Mana recovery.",
                    effects,
                    sources);
            }

            case StatInspectKind.Strength:
            {
                float strVal = stats.Strength;
                sources.Add(new($"Base + Level {level} {className}", $"+{(isWarrior ? 18f + g * 3.0f : 8f + g * 1.0f):0}"));
                AppendAffixSources(character, "strength", v => $"+{v:0}", sources);
                AppendSkillSource(character, "war_bog_iron_might", r => $"+{r * 12}", sources);

                if (isWarrior)
                {
                    effects.Add($"+{strVal * 0.8f:0.0} Base Attack Power (+0.8 per point — Primary Warrior Stat)");
                }
                effects.Add($"+{strVal * 0.5f:0.0} Armor (+0.5 per point)");
                effects.Add($"+{strVal * 0.03f:0.0}/s Health Regen (+0.03/s per point)");

                return new StatBreakdownReport(
                    "Strength (Voima)",
                    $"{strVal:0}",
                    isWarrior
                        ? "Primary Soturi attribute — drives heavy weapon damage, physical Armor, and vitality."
                        : "Physical brawn that bolsters your Armor against melee blows and slightly aids Life recovery.",
                    effects,
                    sources);
            }

            case StatInspectKind.Willpower:
            {
                float wilVal = stats.Willpower;
                sources.Add(new($"Base + Level {level} {className}", $"+{(isWarrior ? 12f + g * 1.5f : 14f + g * 2.0f):0}"));
                AppendAffixSources(character, "willpower", v => $"+{v:0}", sources);

                effects.Add($"+{MathF.Round(wilVal * 2.5f):0} Maximum Health (+2.5 per point)");
                effects.Add($"+{wilVal * 0.08f:0.0}/s Health Regen (+0.08/s per point)");
                effects.Add($"+{wilVal * 0.20f:0.0}% Cold & Lightning Resist (+0.20% per point)");
                if (!isWarrior)
                {
                    effects.Add($"+{wilVal * 0.045f:0.0}/s Mana Regen (+0.045/s per point)");
                }

                return new StatBreakdownReport(
                    "Willpower (Sisu)",
                    $"{wilVal:0}",
                    "Unbreakable Finnish grit — increases Maximum Life, passive Health Regen, Elemental Resistances, and Sorcerer Mana Regen.",
                    effects,
                    sources);
            }

            case StatInspectKind.Dexterity:
            {
                float dexVal = stats.Dexterity;
                sources.Add(new($"Base + Level {level} {className}", $"+{10f + g * 1.5f:0}"));
                AppendAffixSources(character, "dexterity", v => $"+{v:0}", sources);

                effects.Add($"+{dexVal * 0.20f:0.0}% Critical Strike Chance (+0.20% per point)");

                return new StatBreakdownReport(
                    "Dexterity (Ketteryys)",
                    $"{dexVal:0}",
                    "Precision and footwork — directly increases Critical Strike Chance for all attacks and spells.",
                    effects,
                    sources);
            }

            case StatInspectKind.AttackPower:
            {
                sources.Add(new($"Base + Level {level}", $"+{14f + g * 3.5f:0.0}"));
                AppendEquippedBaseSources(
                    character,
                    (slot, item) => slot == EquipmentSlot.MainHand
                        ? item.BaseStatValue
                        : slot == EquipmentSlot.Relic
                            ? MathF.Max(1f, MathF.Round(item.BaseStatValue * 0.25f))
                            : 0f,
                    v => $"+{v:0.#}",
                    sources);
                AppendAffixSources(character, "attack_power", v => $"+{v:0}", sources);

                float primVal = isWarrior ? stats.Strength : stats.Intelligence;
                string primName = isWarrior ? "Strength" : "Intelligence";
                sources.Add(new($"{primVal:0} {primName} (×0.8)", $"+{primVal * 0.8f:0.0}"));

                AppendSkillSource(character, isWarrior ? "war_iron_bash" : "sorc_spark_bolt", r => $"+{r * 2}", sources);
                AppendSkillSource(character, "war_bog_iron_might", r => $"+{r * 6}% mult", sources);
                AppendSkillSource(character, "war_fury_of_fells", r => $"+{r * 4}% mult", sources);
                AppendSkillSource(character, "war_fell_leap", r => $"+{r * 3}% mult", sources);
                AppendSkillSource(character, "war_wrath_of_kaleva", r => $"+{r * 5}% mult", sources);
                AppendSkillSource(character, "sorc_vakivoima_flow", r => $"+{r * 6}% mult", sources);
                AppendSkillSource(character, "sorc_forked_arcs", r => $"+{r * 4}% mult", sources);
                AppendSkillSource(character, "sorc_blizzard", r => $"+{r * 3}% mult", sources);
                AppendSkillSource(character, "sorc_tempest_of_ukko", r => $"+{r * 5}% mult", sources);

                effects.Add($"Scales all weapon swings, slams, and spell damage directly.");
                effects.Add($"Effective DPS Rating: {stats.EffectiveDps:0.0} (factors Crit, Core Skill ×{stats.CoreSkillDamageMultiplier:0.00}, and CDR).");
                effects.Add($"Core Skill Multiplier: ×{stats.CoreSkillDamageMultiplier:0.00} ({(stats.CoreSkillDamageMultiplier - 1f) * 100f:+0;-0;0}% bonus)");

                return new StatBreakdownReport(
                    "Attack Power",
                    $"{stats.AttackPower:0.0}",
                    "Master offensive rating multiplying every skill's damage percentage.",
                    effects,
                    sources);
            }

            case StatInspectKind.Armor:
            {
                sources.Add(new($"Base + Level {level} {className}", $"+{(isWarrior ? 40f + g * 6f : 20f + g * 3.5f):0}"));
                AppendEquippedBaseSources(
                    character,
                    (slot, item) => IsArmorSlot(slot) ? item.BaseStatValue : 0f,
                    v => $"+{v:0}",
                    sources);
                AppendAffixSources(character, "armor", v => $"+{v:0}", sources);
                sources.Add(new($"{stats.Strength:0} Strength (×0.5)", $"+{stats.Strength * 0.5f:0.0}"));
                if (!isWarrior)
                {
                    sources.Add(new($"{stats.Intelligence:0} Intelligence (Arcane Ward ×0.3)", $"+{stats.Intelligence * 0.30f:0.0}"));
                }
                AppendSkillSource(character, "war_granite_skin", r => $"+{r * 25}", sources);
                AppendSkillSource(character, "war_sisu_endurance", r => $"+{r * 45}", sources);
                AppendSkillSource(character, "sorc_permafrost_barrier", r => $"+{r * 25}", sources);
                AppendSkillSource(character, "sorc_pohjola_ward", r => $"+{r * 30}", sources);

                float evenMit = ComputePhysicalMitigation(stats.Armor, level, level);
                float bossMit = ComputePhysicalMitigation(stats.Armor, level, level + 4);
                effects.Add($"Mitigates {evenMit * 100f:0.0}% vs Lv {level} foes  •  {bossMit * 100f:0.0}% vs +4 Lv Bosses (Cap: 75%).");
                effects.Add($"Weighted Effective HP (EHP): {stats.EffectiveHealth:N0} across mixed Frontier hits.");
                effects.Add("Higher-level monsters pierce low-level Armor — upgrade gear as you enter tougher zones.");

                return new StatBreakdownReport(
                    "Armor",
                    $"{stats.Armor:0}",
                    "Reduces incoming Physical damage from claws, mauls, and highwayman blades.",
                    effects,
                    sources);
            }

            case StatInspectKind.MaxHealth:
            {
                sources.Add(new($"Base + Level {level} {className}", $"+{(isWarrior ? 140f + g * 28f : 105f + g * 20f):0}"));
                AppendEquippedBaseSources(
                    character,
                    (slot, item) => slot == EquipmentSlot.Relic ? item.BaseStatValue : 0f,
                    v => $"+{v:0}",
                    sources);
                AppendAffixSources(character, "max_health", v => $"+{v:0}", sources);
                sources.Add(new($"{stats.Willpower:0} Willpower (×2.5)", $"+{MathF.Round(stats.Willpower * 2.5f):0}"));
                AppendSkillSource(character, "war_bog_iron_might", r => $"+{r * 30}", sources);
                AppendSkillSource(character, "war_granite_skin", r => $"+{r * 20}", sources);
                AppendSkillSource(character, "war_sisu_endurance", r => $"+{r * 65}", sources);
                AppendSkillSource(character, "sorc_permafrost_barrier", r => $"+{r * 20}", sources);
                AppendSkillSource(character, "sorc_pohjola_ward", r => $"+{r * 55}", sources);

                effects.Add($"Healing Potion [R] restores +{MathF.Round(stats.MaxHealth * 0.45f):0} Life (45% Max Health).");
                effects.Add($"Weighted Effective HP (EHP): {stats.EffectiveHealth:N0} (60% Phys / 25% Cold / 15% Light).");

                return new StatBreakdownReport(
                    "Maximum Health",
                    $"{stats.MaxHealth:0}",
                    "Total Life before falling in battle. Bolstered by Relics, +Max Life gear, Willpower, and defensive passives.",
                    effects,
                    sources);
            }

            case StatInspectKind.MaxResource:
            {
                string resTitle = isWarrior ? "Maximum Fury (Raivo)" : "Maximum Mana (Väkivoima)";
                sources.Add(new($"Base {className} Pool", "+100"));
                if (!isWarrior)
                {
                    sources.Add(new($"{stats.Intelligence:0} Intelligence (×1.5)", $"+{MathF.Round(stats.Intelligence * 1.5f):0}"));
                    AppendSkillSource(character, "sorc_vakivoima_flow", r => $"+{r * 15}", sources);
                }

                effects.Add(isWarrior
                    ? "Generated by Iron Bash [LMB], Warcry [1], and Fell Leap [3]; spent on Hammer of the Ancients [RMB] (30 Fury)."
                    : "Spent on Chain Lightning [RMB] (25 Mana); restored passively over time and by Spark Bolt [LMB] hits.");

                return new StatBreakdownReport(
                    resTitle,
                    $"{stats.MaxResource:0}",
                    isWarrior ? "Maximum Fury capacity for Core slams." : "Maximum Mana capacity for Core spells.",
                    effects,
                    sources);
            }

            case StatInspectKind.HealthRegen:
            {
                sources.Add(new($"Base + Level {level} {className}", $"+{(isWarrior ? 1.8f : 1.0f) + g * 0.20f:0.0}/s"));
                sources.Add(new($"{stats.Willpower:0} Willpower (×0.08)", $"+{stats.Willpower * 0.08f:0.0}/s"));
                sources.Add(new($"{stats.Strength:0} Strength (×0.03)", $"+{stats.Strength * 0.03f:0.0}/s"));
                AppendSkillSource(character, "war_sisu_endurance", r => $"+{r * 1.5f:0.0}/s", sources);
                AppendSkillSource(character, "sorc_pohjola_ward", r => $"+{r * 1.0f:0.0}/s", sources);

                effects.Add($"Continuously restores +{stats.HealthRegenPerSec:0.0} Life every second while alive.");

                return new StatBreakdownReport(
                    "Health Regeneration / sec",
                    $"{stats.HealthRegenPerSec:0.0}/s",
                    "Passive Life recovery per second between and during skirmishes.",
                    effects,
                    sources);
            }

            case StatInspectKind.ResourceRegen:
            {
                if (isWarrior)
                {
                    sources.Add(new("Soturi Combat Momentum", "0.0/s (Active Generation)"));
                    effects.Add("Warriors build Fury actively via Iron Bash (+18..+30), Rallying Warcry (+35..+63), and Fell Leap (+15..+31).");
                    return new StatBreakdownReport(
                        "Fury Regeneration / sec",
                        "0.0/s",
                        "Warriors generate Fury through aggressive melee strikes rather than passive trickle.",
                        effects,
                        sources);
                }

                sources.Add(new("Base Sorcerer Attunement", "+3.8/s"));
                sources.Add(new($"{stats.Intelligence:0} Intelligence (×0.035)", $"+{stats.Intelligence * 0.035f:0.0}/s"));
                sources.Add(new($"{stats.Willpower:0} Willpower (×0.045)", $"+{stats.Willpower * 0.045f:0.0}/s"));
                AppendSkillSource(character, "sorc_vakivoima_flow", r => $"+{r * 1.6f:0.0}/s", sources);

                effects.Add($"Restores +{stats.ResourceRegenPerSec:0.0} Mana every second (~{25f / MathF.Max(0.1f, stats.ResourceRegenPerSec):0.0}s per 25-Mana Chain Lightning).");
                effects.Add("Weave Spark Bolt [LMB] (+8..+16 Mana on hit) to sustain rapid spellcasting.");

                return new StatBreakdownReport(
                    "Mana Regeneration / sec",
                    $"{stats.ResourceRegenPerSec:0.0}/s",
                    "Passive Mana recovery per second scaled by Intelligence, Willpower, and Väkivoima Flow.",
                    effects,
                    sources);
            }

            case StatInspectKind.CritChance:
            {
                sources.Add(new("Base Critical Chance", "+5.0%"));
                AppendAffixSources(character, "crit_chance", v => $"+{v * 100f:0.0}%", sources);
                sources.Add(new($"{stats.Dexterity:0} Dexterity (×0.20%)", $"+{stats.Dexterity * 0.20f:0.0}%"));
                AppendSkillSource(character, "war_rime_breaker_crit", r => $"+{r * 3}%", sources);
                AppendSkillSource(character, "sorc_ukkos_resonance", r => $"+{r * 3}%", sources);

                effects.Add($"Critical strikes multiply hit damage by {stats.CritDamageMultiplier * 100f:0}% (Cap: 85%).");

                return new StatBreakdownReport(
                    "Critical Strike Chance",
                    $"{stats.CritChance * 100f:0.0}%",
                    "Probability for strikes and spells to deal Critical Damage.",
                    effects,
                    sources);
            }

            case StatInspectKind.CritDamage:
            {
                sources.Add(new("Base Critical Multiplier", "150%"));
                AppendAffixSources(character, "crit_damage", v => $"+{v * 100f:0}%", sources);
                AppendSkillSource(character, "war_rime_breaker_crit", r => $"+{r * 12}%", sources);
                AppendSkillSource(character, "war_wrath_of_kaleva", r => $"+{r * 5}%", sources);
                AppendSkillSource(character, "sorc_ukkos_resonance", r => $"+{r * 12}%", sources);
                AppendSkillSource(character, "sorc_tempest_of_ukko", r => $"+{r * 5}%", sources);

                effects.Add($"Critical hits deal {stats.CritDamageMultiplier:0.00}× normal damage.");

                return new StatBreakdownReport(
                    "Critical Strike Damage",
                    $"{stats.CritDamageMultiplier * 100f:0}%",
                    "Total damage multiplier applied whenever you score a Critical Strike.",
                    effects,
                    sources);
            }

            case StatInspectKind.ColdResist:
            {
                AppendEquippedBaseSources(
                    character,
                    (slot, item) => slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet ? item.BaseStatValue : 0f,
                    v => $"+{v:0.#}%",
                    sources);
                AppendAffixSources(character, "cold_resist", v => $"+{v * 100f:0}%", sources);
                sources.Add(new($"{stats.Willpower:0} Willpower (×0.20%)", $"+{stats.Willpower * 0.20f:0.0}%"));
                sources.Add(new($"{stats.Intelligence:0} Intelligence (×0.05%)", $"+{stats.Intelligence * 0.05f:0.0}%"));
                AppendSkillSource(character, "war_sisu_endurance", r => $"+{r * 5}%", sources);
                AppendSkillSource(character, "sorc_blizzard", r => $"+{r * 4}%", sources);
                AppendSkillSource(character, "sorc_pohjola_ward", r => $"+{r * 6}%", sources);

                effects.Add($"Reduces incoming Cold damage from Frost-Cultists, Rime-Generals, and Vorna by {stats.ColdResistance * 100f:0.0}% (Soft-cap: 50%, Hard-cap: 80%).");
                if (stats.RawColdResistance > 0.50f)
                {
                    effects.Add($"Uncapped Raw Rating: {stats.RawColdResistance * 100f:0.0}% (overcap buffers against higher-level Cold pierce).");
                }

                return new StatBreakdownReport(
                    "Cold Resistance (Pakkanen)",
                    $"{stats.ColdResistance * 100f:0.0}%",
                    "Wards your hero against freezing Lapland blizzards, Louhi cultists, and Vorna's Permafrost Nova.",
                    effects,
                    sources);
            }

            case StatInspectKind.LightningResist:
            {
                AppendEquippedBaseSources(
                    character,
                    (slot, item) => slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet ? item.BaseStatValue : 0f,
                    v => $"+{v:0.#}%",
                    sources);
                AppendAffixSources(character, "lightning_resist", v => $"+{v * 100f:0}%", sources);
                sources.Add(new($"{stats.Willpower:0} Willpower (×0.20%)", $"+{stats.Willpower * 0.20f:0.0}%"));
                sources.Add(new($"{stats.Intelligence:0} Intelligence (×0.05%)", $"+{stats.Intelligence * 0.05f:0.0}%"));
                AppendSkillSource(character, "sorc_pohjola_ward", r => $"+{r * 6}%", sources);

                effects.Add($"Reduces incoming Lightning & storm damage by {stats.LightningResistance * 100f:0.0}% (Soft-cap: 50%, Hard-cap: 80%).");
                if (stats.RawLightningResistance > 0.50f)
                {
                    effects.Add($"Uncapped Raw Rating: {stats.RawLightningResistance * 100f:0.0}% (overcap buffers against higher-level Storm pierce).");
                }

                return new StatBreakdownReport(
                    "Lightning Resistance",
                    $"{stats.LightningResistance * 100f:0.0}%",
                    "Protects against storm-forged hazards and northern skyfire.",
                    effects,
                    sources);
            }

            case StatInspectKind.CooldownReduction:
            {
                sources.Add(new("Base Cooldown Reduction", "0.0%"));
                AppendAffixSources(character, "cooldown_reduction", v => $"+{v * 100f:0}%", sources);
                AppendSkillSource(character, "war_rallying_warcry", r => $"+{r * 2}%", sources);
                AppendSkillSource(character, "war_fell_leap", r => $"+{r * 2}%", sources);
                AppendSkillSource(character, "sorc_frost_mist_teleport", r => $"+{r * 2}%", sources);
                AppendSkillSource(character, "sorc_blizzard", r => $"+{r * 2}%", sources);
                AppendSkillSource(character, "sorc_ukkos_resonance", r => $"+{r * 4}%", sources);

                effects.Add($"Shortens all Defensive, Mastery, and Ultimate skill cooldowns by {stats.CooldownReduction * 100f:0.0}% (Cap: 50%).");

                return new StatBreakdownReport(
                    "Cooldown Reduction",
                    $"{stats.CooldownReduction * 100f:0.0}%",
                    "Reduces recovery time between skill casts.",
                    effects,
                    sources);
            }

            default: // MoveSpeed
            {
                sources.Add(new("Base Frontier Stride", "100%"));
                AppendAffixSources(character, "move_speed", v => $"+{v * 100f:0}%", sources);
                AppendSkillSource(character, "war_rallying_warcry", r => $"+{r * 2}%", sources);
                AppendSkillSource(character, "sorc_frost_mist_teleport", r => $"+{r * 2}%", sources);

                effects.Add($"Walk speed: {6.6f * stats.MoveSpeedMultiplier:0.0} m/s  •  Sprint [Shift]: {6.6f * 1.24f * stats.MoveSpeedMultiplier:0.0} m/s.");

                return new StatBreakdownReport(
                    "Movement Speed",
                    $"{stats.MoveSpeedMultiplier * 100f:0}%",
                    "Traversal and kiting speed across Lapland snowfields and roads.",
                    effects,
                    sources);
            }
        }
    }

    private static void AppendEquippedBaseSources(
        CharacterSaveData character,
        Func<EquipmentSlot, ItemData, float> selector,
        Func<float, string> formatter,
        List<StatSourceLine> dest)
    {
        if (character.EquippedItems is null)
        {
            return;
        }

        foreach ((EquipmentSlot slot, ItemData item) in character.EquippedItems)
        {
            if (item is null)
            {
                continue;
            }

            float v = selector(slot, item) * item.UpgradeStatMultiplier;
            if (v > 0.01f)
            {
                string upg = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}%]" : "";
                dest.Add(new StatSourceLine($"[{FormatSlotShort(slot)}] {item.DisplayName}{upg} (Base)", formatter(v), item.Rarity));
            }
        }
    }

    private static void AppendAffixSources(
        CharacterSaveData character,
        string statId,
        Func<float, string> formatter,
        List<StatSourceLine> dest)
    {
        if (character.EquippedItems is null)
        {
            return;
        }

        foreach ((EquipmentSlot slot, ItemData item) in character.EquippedItems)
        {
            if (item?.Affixes is null)
            {
                continue;
            }

            foreach (ItemAffix affix in item.Affixes)
            {
                float effVal = item.GetEffectiveAffixValue(affix);
                if (string.Equals(affix.StatId, statId, StringComparison.Ordinal) && MathF.Abs(effVal) > 0.0001f)
                {
                    string suffix = affix.IsCrafted ? " [Tempered]" : "";
                    string upg = item.UpgradeRank > 0 ? $" [+{item.UpgradeRank}%]" : "";
                    dest.Add(new StatSourceLine($"[{FormatSlotShort(slot)}] {item.DisplayName}{upg}{suffix}", formatter(effVal), item.Rarity));
                }
            }
        }
    }

    private static void AppendSkillSource(
        CharacterSaveData character,
        string nodeId,
        Func<int, string> formatter,
        List<StatSourceLine> dest)
    {
        if (character.AllocatedSkillNodes is null ||
            !character.AllocatedSkillNodes.TryGetValue(nodeId, out int rank) ||
            rank <= 0)
        {
            return;
        }

        string title = SkillTreeCatalog.GetNode(nodeId)?.DisplayName ?? nodeId;
        dest.Add(new StatSourceLine($"[Skill] {title} (Rk {rank})", formatter(rank), IsSkillNode: true));
    }

    private static string FormatSlotShort(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.MainHand => "Main Hand",
        EquipmentSlot.OffHand => "Off-Hand",
        EquipmentSlot.Ring1 => "Ring 1",
        EquipmentSlot.Ring2 => "Ring 2",
        _ => slot.ToString()
    };

    private static bool IsArmorSlot(EquipmentSlot slot)
    {
        return slot is EquipmentSlot.Helm
            or EquipmentSlot.Chest
            or EquipmentSlot.Gloves
            or EquipmentSlot.Pants
            or EquipmentSlot.Boots
            or EquipmentSlot.OffHand;
    }

    private static void ApplyAffix(
        string statId,
        float value,
        ref float maxHealth,
        ref float attackPower,
        ref float armor,
        ref float strength,
        ref float intelligence,
        ref float willpower,
        ref float dexterity,
        ref float critChance,
        ref float critDamage,
        ref float moveSpeed,
        ref float cooldownReduction,
        ref float coldResist,
        ref float lightningResist,
        ref float coreSkillDamage)
    {
        switch (statId)
        {
            case "max_health":
                maxHealth += value;
                break;
            case "attack_power":
                attackPower += value;
                break;
            case "armor":
                armor += value;
                break;
            case "strength":
                strength += value;
                break;
            case "intelligence":
                intelligence += value;
                break;
            case "willpower":
                willpower += value;
                break;
            case "dexterity":
                dexterity += value;
                break;
            case "crit_chance":
                critChance += value;
                break;
            case "crit_damage":
                critDamage += value;
                break;
            case "move_speed":
                moveSpeed += value;
                break;
            case "cooldown_reduction":
                cooldownReduction += value;
                break;
            case "cold_resist":
                coldResist += value;
                break;
            case "lightning_resist":
                lightningResist += value;
                break;
            case "core_skill_damage":
                coreSkillDamage += value;
                break;
        }
    }

    private static void ApplySkillNodeBonus(
        string nodeId,
        int rank,
        ref float maxHealth,
        ref float bonusMaxResource,
        ref float healthRegen,
        ref float resourceRegen,
        ref float attackPower,
        ref float attackPowerPercent,
        ref float armor,
        ref float strength,
        ref float intelligence,
        ref float critChance,
        ref float critDamage,
        ref float moveSpeed,
        ref float cooldownReduction,
        ref float coldResist,
        ref float lightningResist,
        ref float coreSkillDamage)
    {
        switch (nodeId)
        {
            // Warrior (Soturi)
            case "war_iron_bash":
                attackPower += rank * 2f;
                break;
            case "war_hammer_ancients":
                coreSkillDamage += rank * 0.05f;
                break;
            case "war_bog_iron_might":
                strength += rank * 12f;
                maxHealth += rank * 30f;
                attackPowerPercent += rank * 0.06f;
                break;
            case "war_rallying_warcry":
                moveSpeed += rank * 0.02f;
                cooldownReduction += rank * 0.02f;
                break;
            case "war_granite_skin":
                armor += rank * 25f;
                maxHealth += rank * 20f;
                break;
            case "war_fury_of_fells":
                coreSkillDamage += rank * 0.08f;
                attackPowerPercent += rank * 0.04f;
                break;
            case "war_fell_leap":
                attackPowerPercent += rank * 0.03f;
                cooldownReduction += rank * 0.02f;
                break;
            case "war_sisu_endurance":
                maxHealth += rank * 65f;
                armor += rank * 45f;
                coldResist += rank * 0.05f;
                healthRegen += rank * 1.5f;
                break;
            case "war_rime_breaker_crit":
                critChance += rank * 0.03f;
                critDamage += rank * 0.12f;
                break;
            case "war_wrath_of_kaleva":
                attackPowerPercent += rank * 0.05f;
                critDamage += rank * 0.05f;
                break;

            // Sorcerer (Tietäjä)
            case "sorc_spark_bolt":
                attackPower += rank * 2f;
                break;
            case "sorc_chain_lightning":
                coreSkillDamage += rank * 0.05f;
                break;
            case "sorc_vakivoima_flow":
                intelligence += rank * 12f;
                bonusMaxResource += rank * 15f;
                resourceRegen += rank * 1.6f;
                attackPowerPercent += rank * 0.06f;
                break;
            case "sorc_frost_mist_teleport":
                moveSpeed += rank * 0.02f;
                cooldownReduction += rank * 0.02f;
                break;
            case "sorc_permafrost_barrier":
                armor += rank * 25f;
                maxHealth += rank * 20f;
                break;
            case "sorc_forked_arcs":
                coreSkillDamage += rank * 0.09f;
                attackPowerPercent += rank * 0.04f;
                break;
            case "sorc_blizzard":
                coldResist += rank * 0.04f;
                cooldownReduction += rank * 0.02f;
                attackPowerPercent += rank * 0.03f;
                break;
            case "sorc_pohjola_ward":
                maxHealth += rank * 55f;
                armor += rank * 30f;
                coldResist += rank * 0.06f;
                lightningResist += rank * 0.06f;
                healthRegen += rank * 1.0f;
                break;
            case "sorc_ukkos_resonance":
                critChance += rank * 0.03f;
                critDamage += rank * 0.12f;
                cooldownReduction += rank * 0.04f;
                break;
            case "sorc_tempest_of_ukko":
                attackPowerPercent += rank * 0.05f;
                critDamage += rank * 0.05f;
                break;
        }
    }
}
