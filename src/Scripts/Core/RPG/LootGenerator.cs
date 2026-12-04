using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Enemy tier determining item rarity drop probabilities.
/// </summary>
public enum EnemyDropTier
{
    NormalMob = 0,
    EliteGeneral = 1,
    MiniBoss = 2,
    ZoneFinalBoss = 3
}

/// <summary>
/// Procedural loot generator producing Common, Magic, Legendary, Unique, and Mythic Lapland items.
/// </summary>
public static class LootGenerator
{
    private static readonly EquipmentSlot[] AllSlots =
    {
        EquipmentSlot.Helm,
        EquipmentSlot.Chest,
        EquipmentSlot.Gloves,
        EquipmentSlot.Pants,
        EquipmentSlot.Boots,
        EquipmentSlot.Amulet,
        EquipmentSlot.Ring1,
        EquipmentSlot.Ring2,
        EquipmentSlot.MainHand,
        EquipmentSlot.OffHand,
        EquipmentSlot.Relic
    };

    private static readonly string[] AllAffixStatIds =
    {
        "max_health",
        "attack_power",
        "armor",
        "strength",
        "intelligence",
        "willpower",
        "dexterity",
        "crit_chance",
        "crit_damage",
        "move_speed",
        "cold_resist",
        "lightning_resist",
        "core_skill_damage"
    };

    private static readonly string[] MagicPrefixes =
    {
        "Frost-Tempered",
        "Rime-Etched",
        "Bog-Iron",
        "Fell-Born",
        "Runic",
        "Storm-Touched",
        "Karelia",
        "Tundra"
    };

    private static readonly string[] LegendaryTitles =
    {
        "Routamuuri Vanguard",
        "Kaleva's Oath",
        "Ukko's Spire",
        "Pohjola Sentinel",
        "Aino's Vigil",
        "Sampo-Forged"
    };

    private static readonly string[] MythicTemplateIds =
    {
        "ukon_vasara",
        "sammon_sirpale",
        "louhen_kruunu"
    };

    /// <summary>
    /// Generates a level-scaled item rolled using the rarity weights of <paramref name="dropTier"/>.
    /// </summary>
    public static ItemData GenerateItem(
        int areaLevel,
        CharacterClassType preferredClass,
        EnemyDropTier dropTier,
        Random? rng = null)
    {
        Random random = rng ?? Random.Shared;
        int clampedLevel = Math.Clamp(areaLevel, 1, 60);
        ItemRarity rarity = RollRarity(dropTier, random);

        if (rarity == ItemRarity.Mythic)
        {
            string mythicId = MythicTemplateIds[random.Next(MythicTemplateIds.Length)];
            return CreateMythicItem(mythicId, clampedLevel);
        }

        if (rarity == ItemRarity.Unique)
        {
            return CreateUniqueItem(clampedLevel, random);
        }

        EquipmentSlot slot = AllSlots[random.Next(AllSlots.Length)];
        int itemPower = ComputeItemPower(clampedLevel, rarity);
        float baseStatValue = ComputeBaseStatValue(slot, clampedLevel, rarity);

        int affixCount = rarity switch
        {
            ItemRarity.Common => 0,
            ItemRarity.Magic => random.Next(1, 3),
            ItemRarity.Legendary => random.Next(3, 5),
            _ => 0
        };

        List<ItemAffix> affixes = RollAffixes(clampedLevel, preferredClass, rarity, affixCount, random);
        string displayName = BuildProceduralName(slot, preferredClass, rarity, random);
        string templateId = $"{rarity.ToString().ToLowerInvariant()}_{slot.ToString().ToLowerInvariant()}_{clampedLevel}";

        return new ItemData
        {
            InstanceId = Guid.NewGuid(),
            TemplateId = templateId,
            DisplayName = displayName,
            Rarity = rarity,
            RequiredLevel = clampedLevel,
            Slot = slot,
            ItemPower = itemPower,
            BaseStatValue = baseStatValue,
            Affixes = affixes,
            MythicLoreText = null
        };
    }

    /// <summary>
    /// Instantiates one of the bespoke endgame Mythic artifacts scaled to <paramref name="areaLevel"/>.
    /// </summary>
    public static ItemData CreateMythicItem(string templateId, int areaLevel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateId);

        int clampedLevel = Math.Clamp(areaLevel, 1, 60);
        string normalizedId = templateId.Trim().ToLowerInvariant();
        int itemPower = ComputeItemPower(clampedLevel, ItemRarity.Mythic);
        float scale = 1f + (clampedLevel - 1) * 0.085f;

        return normalizedId switch
        {
            "ukon_vasara" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "ukon_vasara",
                DisplayName = "Ukon Vasara",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(24f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(18f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.25f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.12f, Tier = 5, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.35f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Forged in the thunderheads above Lapland; every Hammer of the Ancients calls down Ukko's wrath."
            },
            "sammon_sirpale" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "sammon_sirpale",
                DisplayName = "Sammon Sirpale",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.Relic,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Relic, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "intelligence", Value = MathF.Round(20f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(18f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(85f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.32f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.45f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "A radiant shard of Ilmarinen's eternal Sampo, humming with inexhaustible väkivoima."
            },
            "louhen_kruunu" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "louhen_kruunu",
                DisplayName = "Louhen Kruunu",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.Helm,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Helm, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "armor", Value = MathF.Round(45f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(95f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.25f, Tier = 5, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.20f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.10f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Iron-horned diadem of Pohjola's mistress; its frost-forged glare breaks armies at the Routamuuri."
            },
            _ => throw new ArgumentException($"Unknown mythic item template '{templateId}'.", nameof(templateId))
        };
    }

    /// <summary>
    /// Formats a stat identifier and numeric value into clean player-facing tooltip text.
    /// </summary>
    public static string FormatStatLabel(string statId, float value)
    {
        static string FmtFlat(float v) =>
            MathF.Abs(v - MathF.Round(v)) >= 0.05f ? $"{v:0.0}" : $"{MathF.Round(v):0}";

        static string FmtPct(float v)
        {
            float pct = v * 100f;
            return MathF.Abs(pct - MathF.Round(pct)) >= 0.05f ? $"{pct:0.1}%" : $"{MathF.Round(pct):0}%";
        }

        return statId switch
        {
            "max_health" => $"+{FmtFlat(value)} Maximum Life",
            "attack_power" => $"+{FmtFlat(value)} Attack Power",
            "armor" => $"+{FmtFlat(value)} Armor",
            "strength" => $"+{FmtFlat(value)} Strength",
            "intelligence" => $"+{FmtFlat(value)} Intelligence",
            "willpower" => $"+{FmtFlat(value)} Willpower",
            "dexterity" => $"+{FmtFlat(value)} Dexterity",
            "crit_chance" => $"+{FmtPct(value)} Critical Strike Chance",
            "crit_damage" => $"+{FmtPct(value)} Critical Strike Damage",
            "move_speed" => $"+{FmtPct(value)} Movement Speed",
            "cooldown_reduction" => $"+{FmtPct(value)} Cooldown Reduction",
            "cold_resist" => $"+{FmtPct(value)} Cold Resistance",
            "lightning_resist" => $"+{FmtPct(value)} Lightning Resistance",
            "core_skill_damage" => $"+{FmtPct(value)} Core Skill Damage",
            _ => $"+{value:0.##} {statId}"
        };
    }

    private static ItemRarity RollRarity(EnemyDropTier dropTier, Random random)
    {
        double roll = random.NextDouble();
        return dropTier switch
        {
            EnemyDropTier.NormalMob => roll switch
            {
                < 0.58 => ItemRarity.Common,
                < 0.98 => ItemRarity.Magic,
                _ => ItemRarity.Legendary
            },
            EnemyDropTier.EliteGeneral => roll switch
            {
                < 0.68 => ItemRarity.Magic,
                < 0.98 => ItemRarity.Legendary,
                _ => ItemRarity.Unique
            },
            EnemyDropTier.MiniBoss => roll switch
            {
                < 0.75 => ItemRarity.Legendary,
                _ => ItemRarity.Unique
            },
            EnemyDropTier.ZoneFinalBoss => roll switch
            {
                < 0.50 => ItemRarity.Legendary,
                < 0.85 => ItemRarity.Unique,
                _ => ItemRarity.Mythic
            },
            _ => ItemRarity.Common
        };
    }

    private static ItemData CreateUniqueItem(int areaLevel, Random random)
    {
        int itemPower = ComputeItemPower(areaLevel, ItemRarity.Unique);
        float scale = 1f + (areaLevel - 1) * 0.08f;
        int choice = random.Next(4);

        return choice switch
        {
            0 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_kullervon_miekka",
                DisplayName = "Kullervon Murtunut Miekka",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(18f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.30f, Tier = 4, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.22f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Shattered yet keen, still thirsting for vengeance across the frozen marches."
            },
            1 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_tuonelan_sulka",
                DisplayName = "Tuonelan Joutsenen Sulka",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Relic,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Relic, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "intelligence", Value = MathF.Round(15f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.18f, Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.08f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Plucked beside the dark river of Tuonela; cold cannot pierce its pale sheen."
            },
            2 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_ilmarisen_haarniska",
                DisplayName = "Ilmarisen Taontahaarniska",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Chest,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Chest, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "armor", Value = MathF.Round(35f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(75f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(12f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.18f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Hammered by the eternal smith on an anvil of mountain basalt."
            },
            _ => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_lemminkaisen_viitta",
                DisplayName = "Lemminkäisen Viitta",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Amulet,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Amulet, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "move_speed", Value = 0.14f, Tier = 4, IsCrafted = false },
                    new() { StatId = "dexterity", Value = MathF.Round(15f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.09f, Tier = 4, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(55f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Woven for reckless journeys beyond the wall, swift as winter wind over snow."
            }
        };
    }

    private static int ComputeItemPower(int areaLevel, ItemRarity rarity)
    {
        int rarityBonus = rarity switch
        {
            ItemRarity.Common => 0,
            ItemRarity.Magic => 10,
            ItemRarity.Legendary => 25,
            ItemRarity.Unique => 40,
            ItemRarity.Mythic => 65,
            _ => 0
        };

        return 10 + areaLevel * 12 + rarityBonus;
    }

    /// <summary>
    /// Retroactively upgrades any legacy saved items that had <c>BaseStatValue == 0</c> (such as early Rings, Amulets, and Relics).
    /// </summary>
    public static bool RepairZeroStatItems(CharacterSaveData character)
    {
        ArgumentNullException.ThrowIfNull(character);
        bool repairedAny = false;

        if (character.EquippedItems is not null)
        {
            foreach (ItemData item in character.EquippedItems.Values)
            {
                if (item is not null && item.BaseStatValue <= 0.01f)
                {
                    item.BaseStatValue = ComputeBaseStatValue(item.Slot, Math.Max(1, item.RequiredLevel), item.Rarity);
                    repairedAny = true;
                }
            }
        }

        if (character.InventoryItems is not null)
        {
            foreach (ItemData item in character.InventoryItems)
            {
                if (item is not null && item.BaseStatValue <= 0.01f)
                {
                    item.BaseStatValue = ComputeBaseStatValue(item.Slot, Math.Max(1, item.RequiredLevel), item.Rarity);
                    repairedAny = true;
                }
            }
        }

        return repairedAny;
    }

    public static float ComputeBaseStatValue(EquipmentSlot slot, int areaLevel, ItemRarity rarity)
    {
        float rarityMult = rarity switch
        {
            ItemRarity.Common => 1.0f,
            ItemRarity.Magic => 1.15f,
            ItemRarity.Legendary => 1.35f,
            ItemRarity.Unique => 1.50f,
            ItemRarity.Mythic => 1.75f,
            _ => 1.0f
        };

        if (slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2)
        {
            return MathF.Max(4f, MathF.Round((3.5f + areaLevel * 0.45f) * rarityMult));
        }

        if (slot == EquipmentSlot.Amulet)
        {
            return MathF.Max(6f, MathF.Round((5.5f + areaLevel * 0.65f) * rarityMult));
        }

        if (slot == EquipmentSlot.Relic)
        {
            return MathF.Max(18f, MathF.Round((14f + areaLevel * 4.8f) * rarityMult));
        }

        if (slot == EquipmentSlot.MainHand)
        {
            return MathF.Round((11f + areaLevel * 4.5f) * rarityMult);
        }

        float slotWeight = slot switch
        {
            EquipmentSlot.Chest => 1.35f,
            EquipmentSlot.Pants => 1.15f,
            EquipmentSlot.Helm => 1.0f,
            EquipmentSlot.OffHand => 1.0f,
            EquipmentSlot.Gloves => 0.75f,
            EquipmentSlot.Boots => 0.75f,
            _ => 1.0f
        };

        return MathF.Round((10f + areaLevel * 4.2f) * slotWeight * rarityMult);
    }

    private static List<ItemAffix> RollAffixes(
        int areaLevel,
        CharacterClassType preferredClass,
        ItemRarity rarity,
        int count,
        Random random)
    {
        var affixes = new List<ItemAffix>(count);
        if (count <= 0)
        {
            return affixes;
        }

        var usedStats = new HashSet<string>(StringComparer.Ordinal);
        int tier = rarity == ItemRarity.Legendary ? 3 : 2;
        float rarityMult = rarity == ItemRarity.Legendary ? 1.25f : 1.0f;

        for (int i = 0; i < count; i++)
        {
            string statId = PickAffixStatId(preferredClass, i == 0, usedStats, random);
            usedStats.Add(statId);

            float value = RollAffixValue(statId, areaLevel, rarityMult, random);
            affixes.Add(new ItemAffix
            {
                StatId = statId,
                Value = value,
                Tier = tier,
                IsCrafted = false
            });
        }

        return affixes;
    }

    private static string PickAffixStatId(
        CharacterClassType preferredClass,
        bool preferPrimaryAttr,
        HashSet<string> usedStats,
        Random random)
    {
        if (preferPrimaryAttr)
        {
            string primary = preferredClass == CharacterClassType.Warrior ? "strength" : "intelligence";
            if (!usedStats.Contains(primary))
            {
                return primary;
            }
        }

        for (int attempt = 0; attempt < 20; attempt++)
        {
            string candidate = AllAffixStatIds[random.Next(AllAffixStatIds.Length)];
            if (!usedStats.Contains(candidate))
            {
                return candidate;
            }
        }

        foreach (string fallback in AllAffixStatIds)
        {
            if (!usedStats.Contains(fallback))
            {
                return fallback;
            }
        }

        return "max_health";
    }

    private static float RollAffixValue(string statId, int areaLevel, float rarityMult, Random random)
    {
        float levelScale = 1f + (areaLevel - 1) * 0.08f;
        float variance = 0.85f + (float)random.NextDouble() * 0.30f;
        float mult = levelScale * rarityMult * variance;

        return statId switch
        {
            "max_health" => MathF.Round(22f * mult),
            "attack_power" => MathF.Round(6f * mult),
            "armor" => MathF.Round(16f * mult),
            "strength" or "intelligence" or "willpower" or "dexterity" => MathF.Round(5f * mult),
            "crit_chance" => MathF.Round(Math.Clamp((0.025f + areaLevel * 0.0012f) * rarityMult * variance, 0.02f, 0.14f), 2),
            "crit_damage" => MathF.Round(Math.Clamp((0.10f + areaLevel * 0.004f) * rarityMult * variance, 0.08f, 0.40f), 2),
            "move_speed" => MathF.Round(Math.Clamp((0.04f + areaLevel * 0.0015f) * rarityMult * variance, 0.03f, 0.16f), 2),
            "cold_resist" or "lightning_resist" => MathF.Round(Math.Clamp((0.06f + areaLevel * 0.003f) * rarityMult * variance, 0.05f, 0.25f), 2),
            "core_skill_damage" => MathF.Round(Math.Clamp((0.08f + areaLevel * 0.004f) * rarityMult * variance, 0.06f, 0.30f), 2),
            _ => MathF.Round(10f * mult)
        };
    }

    private static string BuildProceduralName(
        EquipmentSlot slot,
        CharacterClassType preferredClass,
        ItemRarity rarity,
        Random random)
    {
        string baseNoun = slot switch
        {
            EquipmentSlot.MainHand => preferredClass == CharacterClassType.Warrior
                ? (random.Next(2) == 0 ? "Battle Maul" : "Bearded Axe")
                : (random.Next(2) == 0 ? "Runic Staff" : "Birch Wand"),
            EquipmentSlot.OffHand => preferredClass == CharacterClassType.Warrior ? "Iron Buckler" : "Aurora Focus",
            EquipmentSlot.Helm => preferredClass == CharacterClassType.Warrior ? "Basalt Greathelm" : "Aurora Circlet",
            EquipmentSlot.Chest => preferredClass == CharacterClassType.Warrior ? "Ironplate Cuirass" : "Tietäjä Vestments",
            EquipmentSlot.Gloves => preferredClass == CharacterClassType.Warrior ? "Reaver Gauntlets" : "Woven Handwraps",
            EquipmentSlot.Pants => preferredClass == CharacterClassType.Warrior ? "Highland Greaves" : "Northern Breeches",
            EquipmentSlot.Boots => "Snow-Strider Boots",
            EquipmentSlot.Amulet => "Pohjola Pendant",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 => "Silver Birch Ring",
            EquipmentSlot.Relic => "Spirit Totem",
            _ => "Frontier Gear"
        };

        if (rarity == ItemRarity.Magic)
        {
            string prefix = MagicPrefixes[random.Next(MagicPrefixes.Length)];
            bool overlapsWord = baseNoun.Contains(prefix, StringComparison.OrdinalIgnoreCase)
                || (prefix.Contains("Iron", StringComparison.OrdinalIgnoreCase) && baseNoun.Contains("Iron", StringComparison.OrdinalIgnoreCase))
                || (prefix.Contains("Runic", StringComparison.OrdinalIgnoreCase) && baseNoun.Contains("Runic", StringComparison.OrdinalIgnoreCase));
            return overlapsWord
                ? $"Frost-Forged {baseNoun}"
                : $"{prefix} {baseNoun}";
        }

        return rarity switch
        {
            ItemRarity.Common => $"Worn {baseNoun}",
            ItemRarity.Legendary => $"{baseNoun} of {LegendaryTitles[random.Next(LegendaryTitles.Length)]}",
            _ => baseNoun
        };
    }
}
