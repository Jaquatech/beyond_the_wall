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
/// Summary statistics produced by <see cref="LootGenerator.SimulateDropDistribution"/>.
/// </summary>
public sealed record LootDistributionSimulationResult(
    int SampleCount,
    double CommonRate,
    double MagicRate,
    double LegendaryRate,
    double UniqueRate,
    double MythicRate,
    double AverageAffixCount,
    double PrimaryStatRate,
    int DuplicateStatViolations);

/// <summary>
/// Procedural loot generator producing Common, Magic, Legendary, Unique, and Mythic Lapland items.
/// </summary>
public static class LootGenerator
{
    /// <summary>
    /// Returns the exact analytical rarity probabilities for <paramref name="dropTier"/>.
    /// </summary>
    public static (double Common, double Magic, double Legendary, double Unique, double Mythic) GetExpectedRarityOdds(
        EnemyDropTier dropTier) => dropTier switch
    {
        EnemyDropTier.NormalMob => (0.79, 0.20, 0.01, 0.0, 0.0),
        EnemyDropTier.EliteGeneral => (0.0, 0.84, 0.15, 0.01, 0.0),
        EnemyDropTier.MiniBoss => (0.0, 0.50, 0.38, 0.12, 0.0),
        EnemyDropTier.ZoneFinalBoss => (0.0, 0.45, 0.30, 0.18, 0.07),
        _ => (1.0, 0.0, 0.0, 0.0, 0.0)
    };

    /// <summary>
    /// Deterministically simulates <paramref name="sampleCount"/> drops using <paramref name="seed"/> and aggregates
    /// empirical rarity rates, mean affix count, class primary-stat frequency, and duplicate-stat integrity.
    /// </summary>
    public static LootDistributionSimulationResult SimulateDropDistribution(
        int areaLevel,
        CharacterClassType preferredClass,
        EnemyDropTier dropTier,
        int sampleCount,
        int seed)
    {
        int n = Math.Max(1, sampleCount);
        var rng = new Random(seed);
        string expectedPrimary = preferredClass == CharacterClassType.Warrior ? "strength" : "intelligence";

        int common = 0, magic = 0, legendary = 0, unique = 0, mythic = 0;
        int totalAffixes = 0;
        int affixBearingDrops = 0;
        int primaryStatHits = 0;
        int duplicateViolations = 0;

        for (int i = 0; i < n; i++)
        {
            ItemData item = GenerateItem(areaLevel, preferredClass, dropTier, rng);
            switch (item.Rarity)
            {
                case ItemRarity.Common: common++; break;
                case ItemRarity.Magic: magic++; break;
                case ItemRarity.Legendary: legendary++; break;
                case ItemRarity.Unique: unique++; break;
                case ItemRarity.Mythic: mythic++; break;
            }

            int affixCount = item.Affixes?.Count ?? 0;
            totalAffixes += affixCount;
            if (affixCount > 0 && item.Affixes is not null)
            {
                affixBearingDrops++;
                var seenStats = new HashSet<string>(StringComparer.Ordinal);
                bool hasPrimary = false;
                foreach (ItemAffix affix in item.Affixes)
                {
                    if (!seenStats.Add(affix.StatId))
                    {
                        duplicateViolations++;
                    }
                    if (string.Equals(affix.StatId, expectedPrimary, StringComparison.Ordinal))
                    {
                        hasPrimary = true;
                    }
                }
                if (hasPrimary)
                {
                    primaryStatHits++;
                }
            }
        }

        return new LootDistributionSimulationResult(
            SampleCount: n,
            CommonRate: common / (double)n,
            MagicRate: magic / (double)n,
            LegendaryRate: legendary / (double)n,
            UniqueRate: unique / (double)n,
            MythicRate: mythic / (double)n,
            AverageAffixCount: totalAffixes / (double)n,
            PrimaryStatRate: affixBearingDrops > 0 ? primaryStatHits / (double)affixBearingDrops : 0.0,
            DuplicateStatViolations: duplicateViolations);
    }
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
        "Ivaldi-Forged",
        "Völsung",
        "Fjord-Raider's",
        "Korvatunturi",
        "Seita-Blessed",
        "Futhark-Inscribed",
        "Nidavellir",
        "Inari-Silver"
    };

    private static readonly string[] LegendaryTitles =
    {
        "Routamuuri Vanguard",
        "Kaleva's Oath",
        "Ukko's Spire",
        "Pohjola Sentinel",
        "Yggdrasil's Bough",
        "Sampo-Forged",
        "the Frozen Drakkar",
        "Asgard's Vigil",
        "Tapio's Greatwood",
        "the Draugr-Breaker",
        "the Allfather's Ravens",
        "the World-Serpent",
        "the Seven Seita"
    };

    private static readonly string[] MythicTemplateIds =
    {
        "ukon_vasara",
        "gungnir_spear",
        "mjolnir_crusher",
        "gram_volsung_blade",
        "gjallarhorn_relic",
        "draupnir_armring",
        "sammon_sirpale",
        "louhen_kruunu",
        "tapion_karhunsydan",
        "korvatunturin_rautasarvi"
    };

    /// <summary>
    /// Generates a level-scaled item rolled using the rarity weights of <paramref name="dropTier"/>.
    /// </summary>
    /// <summary>
    /// Rolls a realistic item drop level anchored to <paramref name="mobLevel"/>:
    /// primarily spanning <c>mobLevel - 4 .. mobLevel</c> with low odds of <c>mobLevel + 1</c>.
    /// </summary>
    public static int RollDropItemLevel(int mobLevel, EnemyDropTier dropTier, Random? rng = null)
    {
        int baseLvl = Math.Clamp(mobLevel, 1, 60);
        double roll = (rng ?? Random.Shared).NextDouble();
        int delta = dropTier == EnemyDropTier.NormalMob
            ? roll switch
            {
                < 0.10 => 1,
                < 0.38 => 0,
                < 0.62 => -1,
                < 0.80 => -2,
                < 0.92 => -3,
                _ => -4
            }
            : roll switch
            {
                < 0.18 => 1,
                < 0.52 => 0,
                < 0.76 => -1,
                < 0.90 => -2,
                _ => -3
            };
        return Math.Clamp(baseLvl + delta, 1, 60);
    }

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

        var item = new ItemData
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
        item.ItemType = item.ResolveItemType();
        return item;
    }

    /// <summary>
    /// Gold cost to gamble a level-scaled Mystery Korvatunturi Spoils item in Rovakylä Town.
    /// </summary>
    public static long ComputeCurioGambleCost(int characterLevel)
    {
        int clamped = Math.Clamp(characterLevel, 1, 60);
        return 140L + (clamped * 28L);
    }

    /// <summary>
    /// Gambles a level-scaled Mystery Frontier item with Magic / Legendary / Unique odds (82% Magic, 15% Legendary, 3% Unique).
    /// </summary>
    public static ItemData GambleMysteryCurio(
        int characterLevel,
        CharacterClassType preferredClass,
        bool weaponsAndRelicsFocus,
        Random? rng = null)
    {
        Random random = rng ?? Random.Shared;
        int clampedLevel = Math.Clamp(characterLevel, 1, 60);
        double roll = random.NextDouble();

        if (roll >= 0.97)
        {
            return CreateUniqueItem(clampedLevel, random);
        }

        ItemRarity rarity = roll >= 0.82 ? ItemRarity.Legendary : ItemRarity.Magic;
        EquipmentSlot[] weaponPool = { EquipmentSlot.MainHand, EquipmentSlot.MainHand, EquipmentSlot.OffHand, EquipmentSlot.Relic };
        EquipmentSlot[] armorPool =
        {
            EquipmentSlot.Helm, EquipmentSlot.Chest, EquipmentSlot.Gloves,
            EquipmentSlot.Pants, EquipmentSlot.Boots, EquipmentSlot.Amulet,
            EquipmentSlot.Ring1, EquipmentSlot.Ring2
        };
        EquipmentSlot slot = weaponsAndRelicsFocus
            ? weaponPool[random.Next(weaponPool.Length)]
            : armorPool[random.Next(armorPool.Length)];

        int itemPower = ComputeItemPower(clampedLevel, rarity);
        float baseStatValue = ComputeBaseStatValue(slot, clampedLevel, rarity);
        int affixCount = rarity == ItemRarity.Legendary ? random.Next(3, 5) : random.Next(1, 3);
        List<ItemAffix> affixes = RollAffixes(clampedLevel, preferredClass, rarity, affixCount, random);
        string displayName = BuildProceduralName(slot, preferredClass, rarity, random);

        var item = new ItemData
        {
            InstanceId = Guid.NewGuid(),
            TemplateId = $"gamble_{rarity.ToString().ToLowerInvariant()}_{slot.ToString().ToLowerInvariant()}_{clampedLevel}",
            DisplayName = displayName,
            Rarity = rarity,
            RequiredLevel = clampedLevel,
            Slot = slot,
            ItemPower = itemPower,
            BaseStatValue = baseStatValue,
            Affixes = affixes,
            MythicLoreText = rarity == ItemRarity.Legendary
                ? "Pulled from an unmarked Korvatunturi spoils crate in Rovakylä—fortune favors the stubborn."
                : null
        };
        item.ItemType = item.ResolveItemType();
        return item;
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

        ItemData mythic = normalizedId switch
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
            "tapion_karhunsydan" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "tapion_karhunsydan",
                DisplayName = "Tapion Karhunsydän",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.Amulet,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Amulet, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "max_health", Value = MathF.Round(110f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "attack_power", Value = MathF.Round(20f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.42f, Tier = 5, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.24f, Tier = 5, IsCrafted = false },
                    new() { StatId = "move_speed", Value = 0.14f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Amber talisman of the Forest-King; its heartbeat thaws black permafrost and lends the fury of Otava's Great Bear."
            },
            "korvatunturin_rautasarvi" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "korvatunturin_rautasarvi",
                DisplayName = "Korvatunturin Rautasarvi",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.OffHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.OffHand, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "armor", Value = MathF.Round(42f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.12f, Tier = 5, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.34f, Tier = 5, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(18f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.25f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Sawed from the elder Pukki caged beneath Korvatunturi Fell—even Vorna's wolves refuse to look directly at it."
            },
            "gungnir_spear" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "gungnir_spear",
                DisplayName = "Gungnir, Spear of the Allfather",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(25f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.14f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.44f, Tier = 5, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.34f, Tier = 5, IsCrafted = false },
                    new() { StatId = "dexterity", Value = MathF.Round(18f * scale), Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Forged by the dwarven Sons of Ivaldi and etched with Elder Futhark oaths upon its tip—Gungnir never misses its mark."
            },
            "mjolnir_crusher" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "mjolnir_crusher",
                DisplayName = "Mjölnir, Thunder-Hammer of Nidavellir",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(26f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(20f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.25f, Tier = 5, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.36f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.40f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Hammered by Sindri and Brokkr; levels mountain granite, commands living lightning, and answers only worthy hands."
            },
            "gram_volsung_blade" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "gram_volsung_blade",
                DisplayName = "Gram, Reforged Blade of Sigurd",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(24f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(17f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.13f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.48f, Tier = 5, IsCrafted = false },
                    new() { StatId = "move_speed", Value = 0.12f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Drawn from Odin's Barnstokkr oak and reforged for Sigurd to cleave Fafnir's iron scales in a single stroke."
            },
            "gjallarhorn_relic" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "gjallarhorn_relic",
                DisplayName = "Gjallarhorn of the Bifrost Watch",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.Relic,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Relic, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "max_health", Value = MathF.Round(105f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(20f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.32f, Tier = 5, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.24f, Tier = 5, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.24f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Heimdall's gold-banded horn studded with frost-gems; one note echoes across all Nine Worlds."
            },
            "draupnir_armring" => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "draupnir_armring",
                DisplayName = "Draupnir, Nine-Night Gold Ring",
                Rarity = ItemRarity.Mythic,
                RequiredLevel = clampedLevel,
                Slot = EquipmentSlot.Ring1,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Ring1, clampedLevel, ItemRarity.Mythic),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(19f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "intelligence", Value = MathF.Round(17f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(17f * scale), Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.12f, Tier = 5, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.42f, Tier = 5, IsCrafted = false }
                },
                MythicLoreText = "Forged in Nidavellir's golden hearth; every ninth night eight equal rings drip from its band."
            },
            _ => throw new ArgumentException($"Unknown mythic item template '{templateId}'.", nameof(templateId))
        };
        mythic.ItemType = mythic.ResolveItemType();
        return mythic;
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
            return MathF.Abs(pct - MathF.Round(pct)) >= 0.05f ? $"{pct:0.0}%" : $"{MathF.Round(pct):0}%";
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
                < 0.79 => ItemRarity.Common,
                < 0.99 => ItemRarity.Magic,
                _ => ItemRarity.Legendary
            },
            EnemyDropTier.EliteGeneral => roll switch
            {
                < 0.84 => ItemRarity.Magic,
                < 0.99 => ItemRarity.Legendary,
                _ => ItemRarity.Unique
            },
            EnemyDropTier.MiniBoss => roll switch
            {
                < 0.50 => ItemRarity.Magic,
                < 0.88 => ItemRarity.Legendary,
                _ => ItemRarity.Unique
            },
            EnemyDropTier.ZoneFinalBoss => roll switch
            {
                < 0.45 => ItemRarity.Magic,
                < 0.75 => ItemRarity.Legendary,
                < 0.93 => ItemRarity.Unique,
                _ => ItemRarity.Mythic
            },
            _ => ItemRarity.Common
        };
    }

    private static ItemData CreateUniqueItem(int areaLevel, Random random)
    {
        int itemPower = ComputeItemPower(areaLevel, ItemRarity.Unique);
        float scale = 1f + (areaLevel - 1) * 0.08f;
        int choice = random.Next(20);

        ItemData unique = choice switch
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
            3 => new ItemData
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
            },
            4 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_gjermundbu_helm",
                DisplayName = "Jarl's Gjermundbu War-Helm",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Helm,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Helm, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "strength", Value = MathF.Round(15f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "armor", Value = MathF.Round(30f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.28f, Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.18f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Dredged from a frozen Norwegian longship; the spectacled iron brow still smells of sea-salt and stubbornness."
            },
            5 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_draugr_greaves",
                DisplayName = "Draugr-Captain's Rime-Treads",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Boots,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Boots, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "move_speed", Value = 0.15f, Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.22f, Tier = 4, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(62f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "armor", Value = MathF.Round(24f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Pried off an undead fjord-raider who marched all the way from Tromsø without noticing winter."
            },
            6 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_pukki_gauntlets",
                DisplayName = "Korvatunturi Cage-Binder Grips",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Gloves,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Gloves, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "crit_chance", Value = 0.09f, Tier = 4, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.22f, Tier = 4, IsCrafted = false },
                    new() { StatId = "attack_power", Value = MathF.Round(15f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "dexterity", Value = MathF.Round(12f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Thick bull-reindeer hide stitched with iron trap-wire strong enough to hold an angry Pukki."
            },
            7 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_vainamon_kantele",
                DisplayName = "Väinämöinen's Pike-Jaw Kantele",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.OffHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.OffHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "intelligence", Value = MathF.Round(16f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(15f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.09f, Tier = 4, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.24f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Strung with iron-horsehair over Inarinlampi pike-bone; a single chord cracks bog-granite."
            },
            8 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_kaamos_ring",
                DisplayName = "Signet of the Polar Night",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Ring1,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Ring1, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "crit_chance", Value = 0.08f, Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.30f, Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.18f, Tier = 4, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.18f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Cast during midwinter Kaamos when the sun refuses to bother rising over Lapland."
            },
            9 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_tyrfing_blade",
                DisplayName = "Tyrfing, Dwarven Curse-Blade",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(20f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.10f, Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.34f, Tier = 4, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(13f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Forged by Durinn and Dvalinn with a gold-hilted edge that never rusts and claims a life whenever unsheathed."
            },
            10 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_skofnung_sword",
                DisplayName = "Skofnung, Blade of Twelve Berserkers",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(19f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(15f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.25f, Tier = 4, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(65f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Renowned in Norse sagas as the sharpest sword of the North, housing the spirits of King Hrólf Kraki's twelve champions."
            },
            11 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_freyr_sunblade",
                DisplayName = "Freyr's Self-Fighting Sun-Blade",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(18f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "dexterity", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.10f, Tier = 4, IsCrafted = false },
                    new() { StatId = "move_speed", Value = 0.11f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Wielded of old in Vanaheim; leaps in the hand of its own accord if wise and steadfast be the one who bears it."
            },
            12 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_laevateinn_staff",
                DisplayName = "Lævateinn, Bough of Yggdrasil",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "intelligence", Value = MathF.Round(17f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "attack_power", Value = MathF.Round(18f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.26f, Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.32f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Carved from a storm-split root of the World-Ash and crowned in frost-quartz crackling with ancient Seiðr."
            },
            13 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_dainsleif_sword",
                DisplayName = "Dáinsleif, Blood-Memory Runeblade",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.MainHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.MainHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "attack_power", Value = MathF.Round(19f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_damage", Value = 0.35f, Tier = 4, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.18f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "King Högni's dwarven heirloom from the Hjaðningavíg saga—its rune-fuller hums until the battle ends."
            },
            14 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_skidbladnir_talisman",
                DisplayName = "Skíðblaðnir Longship Talisman",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Relic,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Relic, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "move_speed", Value = 0.14f, Tier = 4, IsCrafted = false },
                    new() { StatId = "dexterity", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "attack_power", Value = MathF.Round(16f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.20f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Crafted by the Sons of Ivaldi to fold small enough for a coat-pocket while summoning an eternal tailwind."
            },
            15 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_vegvisir_signet",
                DisplayName = "Vegvísir Runic Wayfinder Signet",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Ring1,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Ring1, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "cold_resist", Value = 0.22f, Tier = 4, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.20f, Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.09f, Tier = 4, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Hexagonal silver Norse compass signet: 'Bear this stave and you shall never lose your way in storm or blizzard.'"
            },
            16 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_jormungandr_amulet",
                DisplayName = "Jörmungandr World-Serpent Medallion",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Amulet,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Amulet, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "max_health", Value = MathF.Round(82f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "armor", Value = MathF.Round(28f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "core_skill_damage", Value = 0.24f, Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.20f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Silver-and-bronze Ouroboros dragon biting its own tail around Yggdrasil's golden Valknut."
            },
            17 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_aegishjalmur_shield",
                DisplayName = "Ægishjálmur Buckler of Awe",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.OffHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.OffHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "armor", Value = MathF.Round(38f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(76f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "strength", Value = MathF.Round(14f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.20f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Iron-rimmed Viking round shield inscribed with the eight-pronged Helm of Awe to strike dread into foes."
            },
            18 => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_mimir_focus",
                DisplayName = "Mímir's Well-Phial & Odin's Eye",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.OffHand,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.OffHand, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "intelligence", Value = MathF.Round(17f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(16f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "crit_chance", Value = 0.10f, Tier = 4, IsCrafted = false },
                    new() { StatId = "lightning_resist", Value = 0.20f, Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "One draught from beneath Yggdrasil's frost-root cost an eye—and bought the secrets of every rune."
            },
            _ => new ItemData
            {
                InstanceId = Guid.NewGuid(),
                TemplateId = "unique_vorna_greaves",
                DisplayName = "Vorna's Iron-Tine Legguards",
                Rarity = ItemRarity.Unique,
                RequiredLevel = areaLevel,
                Slot = EquipmentSlot.Pants,
                ItemPower = itemPower,
                BaseStatValue = ComputeBaseStatValue(EquipmentSlot.Pants, areaLevel, ItemRarity.Unique),
                Affixes = new List<ItemAffix>
                {
                    new() { StatId = "armor", Value = MathF.Round(34f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "max_health", Value = MathF.Round(78f * scale), Tier = 4, IsCrafted = false },
                    new() { StatId = "cold_resist", Value = 0.20f, Tier = 4, IsCrafted = false },
                    new() { StatId = "willpower", Value = MathF.Round(13f * scale), Tier = 4, IsCrafted = false }
                },
                MythicLoreText = "Splintered from the Gate-Warden's bog-iron antlers when he rammed the Routamuuri."
            }
        };
        unique.ItemType = unique.ResolveItemType();
        return unique;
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
        string[] warriorWeapons = { "Norse Warhammer", "Bearded Dane-Axe", "Völsung Runeblade", "Ivaldi War-Spear" };
        string[] sorcererWeapons = { "Yggdrasil Seiðr Staff", "Runic Ash Staff", "Lævateinn Rune-Stave" };
        string[] amulets = { "Jörmungandr Serpent Amulet", "Valknut Futhark Medallion", "Pohjola Pendant" };
        string[] rings = { "Vegvísir Compass Signet", "Draupnir Gold Band", "Fenrir Twin-Wolf Ring", "Silver Birch Ring" };
        string[] relics = { "Gjallarhorn War-Horn", "Skíðblaðnir Ship Talisman", "Spirit Totem" };

        string baseNoun = slot switch
        {
            EquipmentSlot.MainHand => preferredClass == CharacterClassType.Warrior
                ? warriorWeapons[random.Next(warriorWeapons.Length)]
                : sorcererWeapons[random.Next(sorcererWeapons.Length)],
            EquipmentSlot.OffHand => preferredClass == CharacterClassType.Warrior
                ? (random.Next(2) == 0 ? "Ægishjálmur Round Shield" : "Iron Viking Buckler")
                : (random.Next(2) == 0 ? "Mímir's Aurora Phial" : "Odin's Eye Focus"),
            EquipmentSlot.Helm => preferredClass == CharacterClassType.Warrior
                ? (random.Next(2) == 0 ? "Gjermundbu Spectacle Helm" : "Basalt Greathelm")
                : "Aurora Antler Circlet",
            EquipmentSlot.Chest => preferredClass == CharacterClassType.Warrior
                ? (random.Next(2) == 0 ? "Ulfhednar Wolf-Pelt Hauberk" : "Ironplate Cuirass")
                : "Tietäjä Rune-Vestments",
            EquipmentSlot.Gloves => preferredClass == CharacterClassType.Warrior
                ? (random.Next(2) == 0 ? "Gleipnir Wolf-Torc Gauntlets" : "Reaver Gauntlets")
                : "Woven Seiðr Handwraps",
            EquipmentSlot.Pants => preferredClass == CharacterClassType.Warrior
                ? "Valkyrie Iron Greaves"
                : "Northern Rune-Breeches",
            EquipmentSlot.Boots => random.Next(2) == 0 ? "Draugr Fur Sabatons" : "Snow-Strider Boots",
            EquipmentSlot.Amulet => amulets[random.Next(amulets.Length)],
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 => rings[random.Next(rings.Length)],
            EquipmentSlot.Relic => relics[random.Next(relics.Length)],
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
