using System;
using System.Collections.Generic;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Action applied by a <see cref="LootFilterRule"/> when an item matches its conditions.
/// </summary>
public enum LootFilterAction
{
    Show = 0,
    Recolor = 1,
    Hide = 2
}

/// <summary>
/// High-contrast highlight beam/label color presets for <see cref="LootFilterAction.Recolor"/> rules.
/// </summary>
public enum LootFilterColorPreset
{
    Cyan = 0,
    Emerald = 1,
    Gold = 2,
    Crimson = 3,
    Violet = 4,
    Amber = 5,
    PureWhite = 6
}

/// <summary>
/// Single prioritized rule in the player's customizable Loot Filter.
/// Rules are evaluated top-to-bottom; the first enabled matching rule decides visibility and color.
/// </summary>
public sealed class LootFilterRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public bool Enabled { get; set; } = true;

    public LootFilterAction Action { get; set; } = LootFilterAction.Show;

    /// <summary>Minimum effective item power required (<c>0</c> matches any power).</summary>
    public int MinItemPower { get; set; }

    /// <summary>Slot/category key (<c>"Any"</c>, <c>"Weapon"</c>, <c>"Armor"</c>, <c>"Jewelry"</c>, <c>"Ring"</c>, or <see cref="EquipmentSlot"/> name).</summary>
    public string ItemTypeFilter { get; set; } = "Any";

    /// <summary>Minimum rarity key (<c>"Any"</c> or <see cref="ItemRarity"/> enum name).</summary>
    public string MinRarity { get; set; } = "Any";

    /// <summary>Required affix stat key (<c>"Any"</c> or stat ID such as <c>"crit_chance"</c>).</summary>
    public string RequiredStatId { get; set; } = "Any";

    public LootFilterColorPreset RecolorPreset { get; set; } = LootFilterColorPreset.Cyan;

    /// <summary>True when this rule hides all items without extra conditions.</summary>
    public bool IsCatchAllHide =>
        Action == LootFilterAction.Hide &&
        MinItemPower <= 0 &&
        string.Equals(ItemTypeFilter, "Any", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(MinRarity, "Any", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(RequiredStatId, "Any", StringComparison.OrdinalIgnoreCase);

    public void Normalize()
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            Id = Guid.NewGuid().ToString("N");
        }
        MinItemPower = Math.Max(0, MinItemPower);
        if (string.IsNullOrWhiteSpace(ItemTypeFilter))
        {
            ItemTypeFilter = "Any";
        }
        if (string.IsNullOrWhiteSpace(MinRarity))
        {
            MinRarity = "Any";
        }
        if (string.IsNullOrWhiteSpace(RequiredStatId))
        {
            RequiredStatId = "Any";
        }
    }
}

/// <summary>
/// Serializable top-level Loot Filter configuration saved across characters.
/// </summary>
public sealed class LootFilterConfig
{
    public bool Enabled { get; set; }

    public List<LootFilterRule> Rules { get; set; } = new();

    public DateTime LastSavedUtc { get; set; } = DateTime.UtcNow;

    public void Normalize()
    {
        Rules ??= new List<LootFilterRule>();
        for (int i = Rules.Count - 1; i >= 0; i--)
        {
            if (Rules[i] is null)
            {
                Rules.RemoveAt(i);
                continue;
            }
            Rules[i].Normalize();
        }
    }
}
