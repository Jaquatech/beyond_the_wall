using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Level-gated Blacksmith Forge tempering recipe definition.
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
/// Provides salvaging and level-gated Blacksmith Forge tempering services for character gear.
/// </summary>
public static class CraftingService
{
    public const string MaterialIronScraps = "iron_scraps";
    public const string MaterialRuneDust = "rune_dust";
    public const string MaterialThunderFlint = "thunder_flint";
    public const string MaterialHeartOfPohjola = "heart_of_pohjola";

    private static readonly IReadOnlyList<CraftingRecipeOption> AllRecipes = new List<CraftingRecipeOption>
    {
        // Tier 1 (Level 1+)
        new("max_health", "Temper Maximum Life (+20 to +40)", 1, 25, MaterialIronScraps, 2, 20f, 40f, 1),
        new("armor", "Temper Armor (+15 to +30)", 1, 25, MaterialIronScraps, 2, 15f, 30f, 1),
        new("attack_power", "Temper Attack Power (+6 to +14)", 1, 35, MaterialIronScraps, 3, 6f, 14f, 1),
        new("strength", "Etch Strength Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("intelligence", "Etch Intelligence Rune (+5 to +10)", 1, 30, MaterialRuneDust, 1, 5f, 10f, 1),
        new("cold_resist", "Ward Cold Resistance (+6% to +12%)", 1, 35, MaterialRuneDust, 2, 0.06f, 0.12f, 1),
        new("lightning_resist", "Ward Lightning Resistance (+6% to +12%)", 1, 35, MaterialRuneDust, 2, 0.06f, 0.12f, 1),

        // Tier 2 (Level 20+)
        new("crit_chance", "Hone Critical Chance (+3% to +7%)", 20, 120, MaterialThunderFlint, 2, 0.03f, 0.07f, 2),
        new("crit_damage", "Hone Critical Damage (+12% to +24%)", 20, 120, MaterialThunderFlint, 2, 0.12f, 0.24f, 2),
        new("move_speed", "Quicksilver Stride (+5% to +10% Speed)", 20, 100, MaterialThunderFlint, 2, 0.05f, 0.10f, 2),
        new("max_health", "Reinforced Life (+55 to +95)", 20, 110, MaterialThunderFlint, 2, 55f, 95f, 2),

        // Tier 3 (Level 40+)
        new("core_skill_damage", "Pohjola Core Mastery (+12% to +22%)", 40, 350, MaterialHeartOfPohjola, 1, 0.12f, 0.22f, 3),
        new("attack_power", "Mythic Edge (+24 to +42 Attack Power)", 40, 350, MaterialHeartOfPohjola, 1, 24f, 42f, 3),
        new("crit_chance", "Heartstrike Precision (+6% to +11% Crit)", 40, 400, MaterialHeartOfPohjola, 2, 0.06f, 0.11f, 3)
    };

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
    /// Salvages an inventory item into crafting materials scaled by rarity, removing the item from inventory.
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

        int levelBonus = Math.Max(0, item.RequiredLevel / 10);
        var gained = new Dictionary<string, int>(StringComparer.Ordinal);

        switch (item.Rarity)
        {
            case ItemRarity.Common:
                gained[MaterialIronScraps] = 2 + levelBonus;
                break;
            case ItemRarity.Magic:
                gained[MaterialIronScraps] = 3 + levelBonus;
                gained[MaterialRuneDust] = 2;
                break;
            case ItemRarity.Legendary:
                gained[MaterialIronScraps] = 5 + levelBonus;
                gained[MaterialRuneDust] = 4;
                gained[MaterialThunderFlint] = 2;
                break;
            case ItemRarity.Unique:
                gained[MaterialIronScraps] = 6 + levelBonus;
                gained[MaterialRuneDust] = 6;
                gained[MaterialThunderFlint] = 4;
                gained[MaterialHeartOfPohjola] = 1;
                break;
            case ItemRarity.Mythic:
                gained[MaterialIronScraps] = 10 + levelBonus;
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
    /// Checks whether <paramref name="character"/> meets all level, gold, and material requirements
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

        if (character.Level < recipe.RequiredCharacterLevel)
        {
            reason = $"Requires Level {recipe.RequiredCharacterLevel}.";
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
    /// Consumes gold and materials to add or replace the crafted affix (<c>IsCrafted = true</c>) on <paramref name="item"/>.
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
        item.Affixes.RemoveAll(static affix => affix.IsCrafted);
        item.Affixes.Add(new ItemAffix
        {
            StatId = recipe.StatId,
            Value = rolledValue,
            Tier = recipe.Tier,
            IsCrafted = true
        });

        string formattedStat = LootGenerator.FormatStatLabel(recipe.StatId, rolledValue);
        message = $"Tempered {formattedStat} onto {item.DisplayName}.";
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
