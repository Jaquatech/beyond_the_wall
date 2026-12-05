namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Aggregated runtime combat and attribute totals derived from a character's class, level,
/// equipped gear, and allocated skill tree nodes.
/// </summary>
public sealed class ComputedCharacterStats
{
    /// <summary>
    /// Maximum health pool of the character.
    /// </summary>
    public float MaxHealth { get; init; } = 100f;

    /// <summary>
    /// Maximum class resource pool (Fury for Warrior, Mana for Sorcerer).
    /// </summary>
    public float MaxResource { get; init; } = 100f;

    /// <summary>
    /// Passive health regeneration per second.
    /// </summary>
    public float HealthRegenPerSec { get; init; }

    /// <summary>
    /// Passive resource regeneration per second.
    /// </summary>
    public float ResourceRegenPerSec { get; init; }

    /// <summary>
    /// Total attack power scaling skill and weapon damage.
    /// </summary>
    public float AttackPower { get; init; } = 10f;

    /// <summary>
    /// Physical armor rating mitigating incoming physical strikes.
    /// </summary>
    public float Armor { get; init; }

    /// <summary>
    /// Strength attribute boosting Warrior damage and armor.
    /// </summary>
    public float Strength { get; init; }

    /// <summary>
    /// Intelligence attribute boosting Sorcerer damage and Mana capacity.
    /// </summary>
    public float Intelligence { get; init; }

    /// <summary>
    /// Willpower attribute bolstering vitality and elemental resilience.
    /// </summary>
    public float Willpower { get; init; }

    /// <summary>
    /// Dexterity attribute improving critical strike chance.
    /// </summary>
    public float Dexterity { get; init; }

    /// <summary>
    /// Critical strike probability clamped between 0.05 and 0.85.
    /// </summary>
    public float CritChance { get; init; } = 0.05f;

    /// <summary>
    /// Multiplier applied on critical hits (base 1.50).
    /// </summary>
    public float CritDamageMultiplier { get; init; } = 1.50f;

    /// <summary>
    /// Movement speed multiplier (base 1.0).
    /// </summary>
    public float MoveSpeedMultiplier { get; init; } = 1.0f;

    /// <summary>
    /// Cooldown reduction fraction clamped between 0.0 and 0.50.
    /// </summary>
    public float CooldownReduction { get; init; }

    /// <summary>
    /// Cold damage resistance fraction clamped between 0.0 and 0.80 after diminishing returns.
    /// </summary>
    public float ColdResistance { get; init; }

    /// <summary>
    /// Lightning damage resistance fraction clamped between 0.0 and 0.80 after diminishing returns.
    /// </summary>
    public float LightningResistance { get; init; }

    /// <summary>
    /// Uncapped raw Cold Resistance sum before diminishing returns (provides pierce buffer vs higher-level enemies).
    /// </summary>
    public float RawColdResistance { get; init; }

    /// <summary>
    /// Uncapped raw Lightning Resistance sum before diminishing returns (provides pierce buffer vs higher-level enemies).
    /// </summary>
    public float RawLightningResistance { get; init; }

    /// <summary>
    /// Estimated effective DPS rating combining Attack Power, Critical Strike stats, Core Skill multiplier, and Cooldown Reduction.
    /// </summary>
    public float EffectiveDps { get; init; }

    /// <summary>
    /// Weighted Effective Health Pool (EHP) against even-level mixed frontier threats (60% Physical / 25% Cold / 15% Lightning).
    /// </summary>
    public float EffectiveHealth { get; init; }

    /// <summary>
    /// Multiplier applied to Core skill damage (base 1.0).
    /// </summary>
    public float CoreSkillDamageMultiplier { get; init; } = 1.0f;

    /// <summary>
    /// Indicates whether the Mythic weapon <c>ukon_vasara</c> is equipped, empowering Hammer of the Ancients with bonus lightning.
    /// </summary>
    public bool HasUkonVasaraMythic { get; init; }
}
