using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.Save;
using Godot;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Result of evaluating a ground <see cref="ItemData"/> drop against active Loot Filter rules.
/// </summary>
public readonly record struct LootFilterDecision(bool IsVisible, Color? RecolorOverride, bool Emphasize);

/// <summary>
/// Evaluates and persists customizable top-to-bottom Loot Filter rules (Hide All, Show, and Recolor
/// filtered by Item Power, Item Type/Slot, Min Rarity, and Required Affix Stat).
/// </summary>
public static class LootFilterService
{
    public static readonly (string Key, string Label)[] ItemTypeOptions =
    {
        ("Any", "Any Type"),
        ("Weapon", "Weapon (Main/Off-Hand)"),
        ("Armor", "Armor (Any Piece)"),
        ("Jewelry", "Jewelry (Amulet/Ring/Relic)"),
        ("Helm", "Helm"),
        ("Chest", "Chest Armor"),
        ("Gloves", "Gloves"),
        ("Pants", "Pants"),
        ("Boots", "Boots"),
        ("MainHand", "Main-Hand Weapon"),
        ("OffHand", "Off-Hand / Shield / Focus"),
        ("Amulet", "Amulet"),
        ("Ring", "Ring"),
        ("Relic", "Relic")
    };

    public static readonly (string Key, string Label)[] RarityOptions =
    {
        ("Any", "Any Rarity"),
        ("Common", "Common+"),
        ("Magic", "Magic+"),
        ("Legendary", "Legendary+"),
        ("Unique", "Unique+"),
        ("Mythic", "Mythic Only")
    };

    public static readonly (string Key, string Label)[] StatOptions =
    {
        ("Any", "Any Stat"),
        ("attack_power", "Attack Power"),
        ("core_skill_damage", "Core Skill Damage"),
        ("crit_chance", "Crit Chance"),
        ("crit_damage", "Crit Damage"),
        ("max_health", "Max Health"),
        ("armor", "Armor"),
        ("move_speed", "Move Speed"),
        ("strength", "Strength"),
        ("intelligence", "Intelligence"),
        ("willpower", "Willpower"),
        ("dexterity", "Dexterity"),
        ("cold_resist", "Cold Resist"),
        ("lightning_resist", "Lightning Resist")
    };

    public static readonly (LootFilterColorPreset Preset, string Label, Color Color)[] ColorOptions =
    {
        (LootFilterColorPreset.Cyan, "Frost Cyan", new Color(0.22f, 0.91f, 1.00f)),
        (LootFilterColorPreset.Emerald, "Emerald Green", new Color(0.24f, 0.91f, 0.47f)),
        (LootFilterColorPreset.Gold, "Solar Gold", new Color(1.00f, 0.82f, 0.26f)),
        (LootFilterColorPreset.Crimson, "Blood Crimson", new Color(1.00f, 0.28f, 0.35f)),
        (LootFilterColorPreset.Violet, "Mythic Violet", new Color(0.83f, 0.38f, 1.00f)),
        (LootFilterColorPreset.Amber, "Forge Amber", new Color(1.00f, 0.59f, 0.19f)),
        (LootFilterColorPreset.PureWhite, "Pure White", new Color(0.96f, 0.97f, 1.00f))
    };

    public static LootFilterConfig Config { get; private set; } = new();

    public static event Action? FilterChanged;

    /// <summary>Loads persisted loot filter rules from <see cref="SaveManager"/>.</summary>
    public static void InitializeFromSave()
    {
        Config = SaveManager.Instance?.LoadLootFilter() ?? new LootFilterConfig();
        Config.Normalize();
        FilterChanged?.Invoke();
    }

    public static void SetEnabled(bool enabled)
    {
        Config.Enabled = enabled;
        SaveAndNotify();
    }

    /// <summary>
    /// Adds a rule and enables the filter. Non-Hide rules are inserted right above the first catch-all Hide All
    /// rule so "Hide All + exceptions" works automatically regardless of add order.
    /// </summary>
    public static void AddRule(LootFilterRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        rule.Normalize();
        Config.Enabled = true;

        int insertIndex = Config.Rules.Count;
        if (rule.Action != LootFilterAction.Hide)
        {
            int catchAllIdx = Config.Rules.FindIndex(r => r.IsCatchAllHide);
            if (catchAllIdx >= 0)
            {
                insertIndex = catchAllIdx;
            }
        }

        Config.Rules.Insert(insertIndex, rule);
        SaveAndNotify();
    }

    /// <summary>Ensures a bottom catch-all Hide All rule exists and activates the filter.</summary>
    public static void AddHideAllRule()
    {
        Config.Enabled = true;
        LootFilterRule? existing = Config.Rules.Find(r => r.IsCatchAllHide);
        if (existing is not null)
        {
            existing.Enabled = true;
            SaveAndNotify();
            return;
        }

        Config.Rules.Add(new LootFilterRule
        {
            Enabled = true,
            Action = LootFilterAction.Hide,
            MinItemPower = 0,
            ItemTypeFilter = "Any",
            MinRarity = "Any",
            RequiredStatId = "Any"
        });
        SaveAndNotify();
    }

    public static void SetRuleEnabled(string id, bool enabled)
    {
        LootFilterRule? rule = Config.Rules.Find(r => string.Equals(r.Id, id, StringComparison.Ordinal));
        if (rule is null)
        {
            return;
        }

        rule.Enabled = enabled;
        SaveAndNotify();
    }

    public static void MoveRule(string id, int delta)
    {
        int index = Config.Rules.FindIndex(r => string.Equals(r.Id, id, StringComparison.Ordinal));
        if (index < 0)
        {
            return;
        }

        int target = Math.Clamp(index + delta, 0, Config.Rules.Count - 1);
        if (target == index)
        {
            return;
        }

        LootFilterRule item = Config.Rules[index];
        Config.Rules.RemoveAt(index);
        Config.Rules.Insert(target, item);
        SaveAndNotify();
    }

    public static void RemoveRule(string id)
    {
        int removed = Config.Rules.RemoveAll(r => string.Equals(r.Id, id, StringComparison.Ordinal));
        if (removed > 0)
        {
            SaveAndNotify();
        }
    }

    public static void ClearAllRules()
    {
        Config.Rules.Clear();
        SaveAndNotify();
    }

    /// <summary>
    /// Evaluates <paramref name="item"/> top-to-bottom against enabled rules. Returns default visible/unmodified
    /// when disabled, empty, or no rule matches.
    /// </summary>
    public static LootFilterDecision Evaluate(ItemData? item)
    {
        if (item is null || !Config.Enabled || Config.Rules.Count == 0)
        {
            return new LootFilterDecision(true, null, false);
        }

        for (int i = 0; i < Config.Rules.Count; i++)
        {
            LootFilterRule rule = Config.Rules[i];
            if (!rule.Enabled || !MatchesRule(rule, item))
            {
                continue;
            }

            return rule.Action switch
            {
                LootFilterAction.Hide => new LootFilterDecision(false, null, false),
                LootFilterAction.Recolor => new LootFilterDecision(true, GetPresetColor(rule.RecolorPreset), true),
                _ => new LootFilterDecision(true, null, false)
            };
        }

        return new LootFilterDecision(true, null, false);
    }

    public static Color GetPresetColor(LootFilterColorPreset preset)
    {
        for (int i = 0; i < ColorOptions.Length; i++)
        {
            if (ColorOptions[i].Preset == preset)
            {
                return ColorOptions[i].Color;
            }
        }

        return ColorOptions[0].Color;
    }

    public static string GetOptionLabel((string Key, string Label)[] options, string key)
    {
        for (int i = 0; i < options.Length; i++)
        {
            if (string.Equals(options[i].Key, key, StringComparison.OrdinalIgnoreCase))
            {
                return options[i].Label;
            }
        }

        return key;
    }

    public static string FormatRuleSummary(LootFilterRule rule)
    {
        if (rule.IsCatchAllHide)
        {
            return "All Items";
        }

        var parts = new List<string>(4);
        if (rule.MinItemPower > 0)
        {
            parts.Add($"iPwr ≥ {rule.MinItemPower}");
        }
        if (!string.Equals(rule.ItemTypeFilter, "Any", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add(GetOptionLabel(ItemTypeOptions, rule.ItemTypeFilter));
        }
        if (!string.Equals(rule.MinRarity, "Any", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add(GetOptionLabel(RarityOptions, rule.MinRarity));
        }
        if (!string.Equals(rule.RequiredStatId, "Any", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add($"Stat: {GetOptionLabel(StatOptions, rule.RequiredStatId)}");
        }

        return parts.Count > 0 ? string.Join("  •  ", parts) : "All Items";
    }

    private static bool MatchesRule(LootFilterRule rule, ItemData item)
    {
        if (rule.MinItemPower > 0 && item.EffectiveItemPower < rule.MinItemPower)
        {
            return false;
        }

        if (!string.Equals(rule.ItemTypeFilter, "Any", StringComparison.OrdinalIgnoreCase) &&
            !MatchesItemType(rule.ItemTypeFilter, item))
        {
            return false;
        }

        if (!string.Equals(rule.MinRarity, "Any", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse(rule.MinRarity, ignoreCase: true, out ItemRarity minRarity) &&
            (int)item.Rarity < (int)minRarity)
        {
            return false;
        }

        if (!string.Equals(rule.RequiredStatId, "Any", StringComparison.OrdinalIgnoreCase))
        {
            bool hasStat = false;
            if (item.Affixes is { Count: > 0 })
            {
                for (int i = 0; i < item.Affixes.Count; i++)
                {
                    if (string.Equals(item.Affixes[i].StatId, rule.RequiredStatId, StringComparison.OrdinalIgnoreCase))
                    {
                        hasStat = true;
                        break;
                    }
                }
            }

            if (!hasStat)
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesItemType(string filterKey, ItemData item)
    {
        if (string.Equals(filterKey, "Weapon", StringComparison.OrdinalIgnoreCase))
        {
            return item.Slot is EquipmentSlot.MainHand or EquipmentSlot.OffHand;
        }
        if (string.Equals(filterKey, "Armor", StringComparison.OrdinalIgnoreCase))
        {
            return item.Slot is EquipmentSlot.Helm or EquipmentSlot.Chest or EquipmentSlot.Gloves or EquipmentSlot.Pants or EquipmentSlot.Boots;
        }
        if (string.Equals(filterKey, "Jewelry", StringComparison.OrdinalIgnoreCase))
        {
            return item.Slot is EquipmentSlot.Amulet or EquipmentSlot.Ring1 or EquipmentSlot.Ring2 or EquipmentSlot.Relic;
        }
        if (string.Equals(filterKey, "Ring", StringComparison.OrdinalIgnoreCase))
        {
            return item.Slot is EquipmentSlot.Ring1 or EquipmentSlot.Ring2;
        }

        return Enum.TryParse(filterKey, ignoreCase: true, out EquipmentSlot targetSlot) && item.Slot == targetSlot;
    }

    private static void SaveAndNotify()
    {
        Config.Normalize();
        SaveManager.Instance?.SaveLootFilter(Config);
        FilterChanged?.Invoke();
    }
}
