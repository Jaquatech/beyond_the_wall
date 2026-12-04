using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Aggregates base class attributes, level progression, equipped gear, and allocated skill nodes
/// into an immutable <see cref="ComputedCharacterStats"/> snapshot.
/// </summary>
public static class StatCalculator
{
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
        float resourceRegen = isWarrior ? 0f : 10f;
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

                if (slot == EquipmentSlot.MainHand)
                {
                    attackPower += item.BaseStatValue;
                }
                else if (slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet)
                {
                    float resistBonus = item.BaseStatValue * 0.01f;
                    coldResist += resistBonus;
                    lightningResist += resistBonus;
                }
                else if (slot == EquipmentSlot.Relic)
                {
                    maxHealth += item.BaseStatValue;
                    attackPower += MathF.Max(1f, MathF.Round(item.BaseStatValue * 0.25f));
                }
                else if (IsArmorSlot(slot))
                {
                    armor += item.BaseStatValue;
                }

                if (item.Affixes is null)
                {
                    continue;
                }

                foreach (ItemAffix affix in item.Affixes)
                {
                    ApplyAffix(
                        affix.StatId,
                        affix.Value,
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
        armor += strength * 0.5f;
        maxHealth += willpower * 2.5f;
        critChance += dexterity * 0.002f;
        coldResist += willpower * 0.002f;
        lightningResist += willpower * 0.002f;

        if (!isWarrior)
        {
            maxResource = 100f + bonusMaxResource + intelligence * 1.5f;
        }
        else
        {
            maxResource = 100f + bonusMaxResource;
        }

        return new ComputedCharacterStats
        {
            MaxHealth = MathF.Round(maxHealth),
            MaxResource = MathF.Round(maxResource),
            ResourceRegenPerSec = resourceRegen,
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
            ColdResistance = Math.Clamp(coldResist, 0f, 0.80f),
            LightningResistance = Math.Clamp(lightningResist, 0f, 0.80f),
            CoreSkillDamageMultiplier = MathF.Max(1.0f, coreSkillDamage),
            HasUkonVasaraMythic = hasUkonVasara
        };
    }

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
                resourceRegen += rank * 2.5f;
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
                break;
            case "sorc_pohjola_ward":
                maxHealth += rank * 55f;
                coldResist += rank * 0.06f;
                lightningResist += rank * 0.06f;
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
