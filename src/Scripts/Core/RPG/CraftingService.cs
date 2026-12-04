using System;
using System.Collections.Generic;
using System.Text;
using BeyondTheWall.Core.Models;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Level-gated Blacksmith Forge tempering recipe definition (1 permanent temper allowed per item).
/// </summary>
public sealed record CraftingRecipeOption(
    string StatId,
    string DisplayLabel,
    int RequiredCharacterLevel,
    int GoldCost,
    string MaterialId,
    int MaterialCost,
    float MinRoll,
    float MaxRoll,
    int Tier);

/// <summary>
/// Gold and crafting-material cost for upgrading an item's <see cref="ItemData.UpgradeRank"/> by <c>+1%</c> (<c>1..20</c>).
/// </summary>
public sealed record ItemUpgradeStepCost(
    int TargetRank,
    int GoldCost,
    IReadOnlyList<(string MaterialId, int Amount)> Materials);

/// <summary>
/// Provides salvaging, single-slot deterministic mod tempering (<em>Taonta</em>),
/// and 20-rank all-stat honing (<c>+1%</c> to <c>+20%</c> across lesser &amp; rarer crafting materials).
/// </summary>
public static class CraftingService
{
    public const int MaxUpgradeRank = 20;

    public const string MaterialIronScraps = "iron_scraps";
    public const string MaterialRuneDust = "rune_dust";
    public const string MaterialThunderFlint = "thunder_flint";
    public const string MaterialHeartOfPohjola = "heart_of_pohjola";

    private static readonly IReadOnlyList<CraftingRecipeOption> AllRecipes = new List<CraftingRecipeOption>
    {
        // Tier 1 (Act I — Level 1..6)
        new("max_health", "Temper Maximum Life (+22 to +42)", 1, 25, MaterialIronScraps, 2, 22f, 42f, 1),
        new("armor", "Temper Armor (+16 to +32)", 1, 25, MaterialIronScraps, 2, 16f, 32f, 1),
        new("attack_power", "Temper Attack Power (+6 to +14)", 1, 35, MaterialIronScraps, 3, 6f, 14f, 1),
        new("strength", "Etch Strength Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("intelligence", "Etch Intelligence Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("willpower", "Etch Willpower Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("dexterity", "Etch Dexterity Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("cold_resist", "Ward Cold Resistance (+6% to +12%)", 1, 35, MaterialRuneDust, 2, 0.06f, 0.12f, 1),
        new("lightning_resist", "Ward Lightning Resistance (+6% to +12%)", 1, 35, MaterialRuneDust, 2, 0.06f, 0.12f, 1),
        new("move_speed", "Wind-Stride Boots/Gear Rune (+4% to +7% Speed)", 4, 45, MaterialRuneDust, 2, 0.04f, 0.07f, 1),
        new("crit_chance", "Keen Edge Rune (+2% to +5% Crit Chance)", 5, 55, MaterialRuneDust, 3, 0.02f, 0.05f, 1),

        // Tier 2 (Level 14+)
        new("crit_chance", "Hone Critical Chance (+4% to +8%)", 14, 120, MaterialThunderFlint, 2, 0.04f, 0.08f, 2),
        new("crit_damage", "Hone Critical Damage (+12% to +24%)", 14, 120, MaterialThunderFlint, 2, 0.12f, 0.24f, 2),
        new("core_skill_damage", "Runic Core Mastery (+8% to +16%)", 15, 135, MaterialThunderFlint, 2, 0.08f, 0.16f, 2),
        new("max_health", "Reinforced Vitality (+55 to +95 Life)", 14, 110, MaterialThunderFlint, 2, 55f, 95f, 2),

        // Tier 3 (Level 20+)
        new("core_skill_damage", "Pohjola Core Mastery (+14% to +24%)", 20, 320, MaterialHeartOfPohjola, 1, 0.14f, 0.24f, 3),
        new("attack_power", "Mythic Edge (+24 to +42 Attack Power)", 20, 320, MaterialHeartOfPohjola, 1, 24f, 42f, 3)
    };

    /// <summary>
    /// Returns the entire catalog of tempering recipes (both currently unlocked and higher-level tiers).
    /// </summary>
    public static IReadOnlyList<CraftingRecipeOption> GetAllRecipes() => AllRecipes;

    /// <summary>
    /// Returns all crafting recipes unlocked at or below <paramref name="characterLevel"/>.
    /// </summary>
    public static IReadOnlyList<CraftingRecipeOption> GetAvailableRecipes(int characterLevel)
    {
        var available = new List<CraftingRecipeOption>();
        foreach (CraftingRecipeOption recipe in AllRecipes)
        {
            if (recipe.RequiredCharacterLevel <= characterLevel)
            {
                available.Add(recipe);
            }
        }

        return available;
    }

    /// <summary>
    /// Returns the Finnish-inspired display name for a crafting material identifier.
    /// </summary>
    public static string GetMaterialDisplayName(string materialId)
    {
        return materialId switch
        {
            MaterialIronScraps => "Rautamalmia (Iron Scraps)",
            MaterialRuneDust => "Loitsupöly (Rune Dust)",
            MaterialThunderFlint => "Ukonkivi (Thunder Flint)",
            MaterialHeartOfPohjola => "Pohjolan Sydän (Heart of Pohjola)",
            _ => materialId
        };
    }

    /// <summary>
    /// Builds a concise BBCode summary of what Base Stat and Affix stats can appear or be tempered on <paramref name="slot"/>.
    /// </summary>
    public static string BuildPossibleStatsSummaryBbcode(EquipmentSlot slot)
    {
        string baseStatDesc = slot switch
        {
            EquipmentSlot.MainHand => "+Weapon Attack Power (scales directly into all class skills)",
            EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Amulet =>
                "+% Elemental Resistance (grants both Cold & Lightning Resist)",
            EquipmentSlot.Relic =>
                "+Maximum Life & +25% of value as bonus Attack Power",
            _ => "+Base Physical Armor (mitigates physical hits)"
        };

        var sb = new StringBuilder();
        sb.AppendLine($"[b][color=#d8b455]POSSIBLE STATS FOR {slot.ToString().ToUpperInvariant()}:[/color][/b]");
        sb.AppendLine($"[color=#f0dcad]• Intrinsic Base Stat:[/color] [color=#c8c4b8]{baseStatDesc}[/color]");
        sb.AppendLine("[color=#f0dcad]• Possible Rolled Affixes (0–4 by Rarity):[/color] [color=#96948c]Max Life, Armor, Attack Power, Strength, Intelligence, Willpower, Dexterity, Crit Chance, Crit Damage, Move Speed, Cold/Lightning Resist, Core Skill Damage.[/color]");
        sb.Append("[color=#61dbf5]• Blacksmith Limits:[/color] [color=#c8c4b8][b]1 Permanent Temper Mod[/b] (choose below) + [b]Up to +20 Upgrades[/b] (+1% to +20% of ALL stats; Ranks 1–10 use Iron/Rune Dust, Ranks 11–20 use rare Ukonkivi & Heart of Pohjola).[/color]");
        return sb.ToString();
    }

    /// <summary>
    /// Salvages an inventory item into crafting materials scaled by rarity and upgrade investment, removing it from inventory.
    /// </summary>
    public static IReadOnlyDictionary<string, int> SalvageItem(CharacterSaveData character, Guid inventoryItemId)
    {
        ArgumentNullException.ThrowIfNull(character);

        int index = character.InventoryItems.FindIndex(item => item.InstanceId == inventoryItemId);
        if (index < 0)
        {
            return new Dictionary<string, int>();
        }

        ItemData item = character.InventoryItems[index];
        character.InventoryItems.RemoveAt(index);

        int levelBonus = Math.Max(0, item.RequiredLevel / 8);
        int upgradeRefundScraps = item.UpgradeRank / 2;
        var gained = new Dictionary<string, int>(StringComparer.Ordinal);

        switch (item.Rarity)
        {
            case ItemRarity.Common:
                gained[MaterialIronScraps] = 2 + levelBonus + upgradeRefundScraps;
                break;
            case ItemRarity.Magic:
                gained[MaterialIronScraps] = 3 + levelBonus + upgradeRefundScraps;
                gained[MaterialRuneDust] = 2 + (item.UpgradeRank / 4);
                if (item.RequiredLevel >= 8 && Random.Shared.NextDouble() < 0.30)
                {
                    gained[MaterialThunderFlint] = 1;
                }
                break;
            case ItemRarity.Legendary:
                gained[MaterialIronScraps] = 5 + levelBonus + upgradeRefundScraps;
                gained[MaterialRuneDust] = 4 + (item.UpgradeRank / 3);
                gained[MaterialThunderFlint] = 2 + (item.UpgradeRank >= 12 ? 1 : 0);
                if (item.RequiredLevel >= 12 && Random.Shared.NextDouble() < 0.25)
                {
                    gained[MaterialHeartOfPohjola] = 1;
                }
                break;
            case ItemRarity.Unique:
                gained[MaterialIronScraps] = 6 + levelBonus + upgradeRefundScraps;
                gained[MaterialRuneDust] = 6;
                gained[MaterialThunderFlint] = 4;
                gained[MaterialHeartOfPohjola] = 1;
                break;
            case ItemRarity.Mythic:
                gained[MaterialIronScraps] = 10 + levelBonus + upgradeRefundScraps;
                gained[MaterialRuneDust] = 10;
                gained[MaterialThunderFlint] = 6;
                gained[MaterialHeartOfPohjola] = 3;
                break;
        }

        foreach ((string materialId, int amount) in gained)
        {
            character.CraftingMaterials[materialId] = character.CraftingMaterials.GetValueOrDefault(materialId, 0) + amount;
        }

        return gained;
    }

    /// <summary>
    /// Bulk-salvages all unequipped bag items up to <paramref name="maxRarity"/> (skipping any upgraded or tempered items so invested gear is safe).
    /// </summary>
    public static IReadOnlyDictionary<string, int> SalvageAllByMaxRarity(
        CharacterSaveData character,
        ItemRarity maxRarity,
        out int itemsSalvaged)
    {
        ArgumentNullException.ThrowIfNull(character);
        itemsSalvaged = 0;
        var totalGained = new Dictionary<string, int>(StringComparer.Ordinal);

        var idsToSalvage = new List<Guid>();
        foreach (ItemData item in character.InventoryItems)
        {
            if (item.Rarity <= maxRarity && item.UpgradeRank == 0 && !item.IsTempered)
            {
                idsToSalvage.Add(item.InstanceId);
            }
        }

        foreach (Guid id in idsToSalvage)
        {
            IReadOnlyDictionary<string, int> piece = SalvageItem(character, id);
            if (piece.Count > 0)
            {
                itemsSalvaged++;
                foreach ((string mat, int amt) in piece)
                {
                    totalGained[mat] = totalGained.GetValueOrDefault(mat, 0) + amt;
                }
            }
        }

        return totalGained;
    }

    /// <summary>
    /// Computes the tiered material and gold cost to upgrade <paramref name="item"/> to its next <c>+1%</c> rank (<c>1..20</c>).
    /// Ranks <c>1..10</c> consume lesser materials (Iron Scraps &amp; Rune Dust); Ranks <c>11..20</c> require rarer materials (Thunder Flint &amp; Heart of Pohjola).
    /// </summary>
    public static ItemUpgradeStepCost? GetNextUpgradeCost(ItemData? item)
    {
        if (item is null || item.UpgradeRank >= MaxUpgradeRank)
        {
            return null;
        }

        int nextRank = Math.Clamp(item.UpgradeRank + 1, 1, MaxUpgradeRank);
        var mats = new List<(string MaterialId, int Amount)>();
        int gold;

        if (nextRank <= 5)
        {
            // Ranks 1–5: Lesser materials (Iron Scraps + 1 Rune Dust)
            mats.Add((MaterialIronScraps, 2 + (nextRank / 2)));
            mats.Add((MaterialRuneDust, 1));
            gold = 20 + (nextRank * 10);
        }
        else if (nextRank <= 10)
        {
            // Ranks 6–10: Lesser materials (Iron Scraps + Rune Dust)
            mats.Add((MaterialIronScraps, 4 + (nextRank - 5)));
            mats.Add((MaterialRuneDust, 2 + ((nextRank - 6) / 2)));
            gold = 65 + ((nextRank - 5) * 18);
        }
        else if (nextRank <= 15)
        {
            // Ranks 11–15: Rarer materials (Ukonkivi / Thunder Flint + Rune Dust)
            mats.Add((MaterialThunderFlint, 1 + ((nextRank - 11) / 2)));
            mats.Add((MaterialRuneDust, 3));
            gold = 160 + ((nextRank - 10) * 32);
        }
        else if (nextRank <= 19)
        {
            // Ranks 16–19: High rare materials (Ukonkivi / Thunder Flint + Rune Dust)
            mats.Add((MaterialThunderFlint, 3 + (nextRank - 16)));
            mats.Add((MaterialRuneDust, 5));
            gold = 330 + ((nextRank - 15) * 55);
        }
        else
        {
            // Rank 20 Capstone (+20% All Stats): Ukonkivi + Pohjolan Sydän (Heart of Pohjola)
            mats.Add((MaterialThunderFlint, 5));
            mats.Add((MaterialHeartOfPohjola, 1));
            gold = 600;
        }

        return new ItemUpgradeStepCost(nextRank, gold, mats);
    }

    /// <summary>
    /// Checks whether <paramref name="character"/> can upgrade <paramref name="item"/> by <c>+1%</c> all stats.
    /// </summary>
    public static bool CanUpgradeItem(
        CharacterSaveData character,
        ItemData item,
        out ItemUpgradeStepCost? cost,
        out string reason)
    {
        cost = null;
        if (character is null || item is null)
        {
            reason = "Select an item first.";
            return false;
        }

        if (item.UpgradeRank >= MaxUpgradeRank)
        {
            reason = "Maximum Forged Quality reached (+20 / 20 — +20% All Stats!).";
            return false;
        }

        cost = GetNextUpgradeCost(item)!;
        if (character.Gold < cost.GoldCost)
        {
            reason = $"Requires {cost.GoldCost} Gold (Owned: {character.Gold:N0}).";
            return false;
        }

        foreach ((string matId, int reqAmt) in cost.Materials)
        {
            int owned = character.CraftingMaterials.GetValueOrDefault(matId, 0);
            if (owned < reqAmt)
            {
                reason = $"Requires {reqAmt}x {GetMaterialDisplayName(matId)} (Owned: {owned}).";
                return false;
            }
        }

        reason = $"Ready to upgrade to +{cost.TargetRank}/20 (+{cost.TargetRank}% All Stats).";
        return true;
    }

    /// <summary>
    /// Consumes tiered materials and gold to permanently increase <see cref="ItemData.UpgradeRank"/> by <c>+1</c> (<c>+1%</c> to all stats on the item).
    /// </summary>
    public static bool TryUpgradeItem(
        CharacterSaveData character,
        ItemData item,
        out string message)
    {
        if (!CanUpgradeItem(character, item, out ItemUpgradeStepCost? cost, out string reason) || cost is null)
        {
            message = reason;
            return false;
        }

        character.Gold -= cost.GoldCost;
        foreach ((string matId, int reqAmt) in cost.Materials)
        {
            character.CraftingMaterials[matId] =
                Math.Max(0, character.CraftingMaterials.GetValueOrDefault(matId, 0) - reqAmt);
        }

        item.UpgradeRank = cost.TargetRank;
        message = $"Upgraded {item.DisplayName} to +{item.UpgradeRank}/20 (+{item.UpgradeRank}% All Stats)!";
        return true;
    }

    /// <summary>
    /// Checks whether <paramref name="character"/> meets all level, gold, material, and 1-temper-per-item requirements
    /// to temper <paramref name="recipe"/> onto <paramref name="item"/>.
    /// </summary>
    public static bool CanCraftMod(
        CharacterSaveData character,
        ItemData item,
        CraftingRecipeOption recipe,
        out string reason)
    {
        if (character is null || item is null || recipe is null)
        {
            reason = "Invalid crafting target or recipe.";
            return false;
        }

        if (item.GetTemperedAffix() is { } existingTemper)
        {
            string existingText = LootGenerator.FormatStatLabel(existingTemper.StatId, item.GetEffectiveAffixValue(existingTemper));
            reason = $"Already tempered ({existingText}) — max 1 temper per item.";
            return false;
        }

        if (character.Level < recipe.RequiredCharacterLevel)
        {
            reason = $"Requires Hero Level {recipe.RequiredCharacterLevel}.";
            return false;
        }

        if (character.Gold < recipe.GoldCost)
        {
            reason = $"Requires {recipe.GoldCost} Gold.";
            return false;
        }

        int ownedMaterial = character.CraftingMaterials.GetValueOrDefault(recipe.MaterialId, 0);
        if (ownedMaterial < recipe.MaterialCost)
        {
            reason = $"Requires {recipe.MaterialCost}x {GetMaterialDisplayName(recipe.MaterialId)}.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    /// <summary>
    /// Consumes gold and materials to permanently etch the single chosen temper (<c>IsCrafted = true</c>) onto <paramref name="item"/>.
    /// </summary>
    public static bool TryCraftMod(
        CharacterSaveData character,
        ItemData item,
        CraftingRecipeOption recipe,
        out string message)
    {
        if (!CanCraftMod(character, item, recipe, out string reason))
        {
            message = reason;
            return false;
        }

        character.Gold -= recipe.GoldCost;
        character.CraftingMaterials[recipe.MaterialId] =
            character.CraftingMaterials.GetValueOrDefault(recipe.MaterialId, 0) - recipe.MaterialCost;

        float t = (float)Random.Shared.NextDouble();
        float rawRoll = recipe.MinRoll + (recipe.MaxRoll - recipe.MinRoll) * t;
        bool isPercentage = IsPercentageStat(recipe.StatId);
        float rolledValue = isPercentage
            ? MathF.Round(rawRoll, 2)
            : MathF.Round(rawRoll);

        item.Affixes ??= new List<ItemAffix>();
        var craftedAffix = new ItemAffix
        {
            StatId = recipe.StatId,
            Value = rolledValue,
            Tier = recipe.Tier,
            IsCrafted = true
        };
        item.Affixes.Add(craftedAffix);

        string formattedStat = LootGenerator.FormatStatLabel(recipe.StatId, item.GetEffectiveAffixValue(craftedAffix));
        message = $"Tempered {formattedStat} onto {item.DisplayName} (1/1 Temper Slot Locked).";
        return true;
    }

    private static bool IsPercentageStat(string statId)
    {
        return statId is "crit_chance"
            or "crit_damage"
            or "move_speed"
            or "cooldown_reduction"
            or "cold_resist"
            or "lightning_resist"
            or "core_skill_damage";
    }
}
