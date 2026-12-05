using System;
using System.Collections.Generic;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Represents a single stat modifier rolled or crafted onto an item.
/// </summary>
public class ItemAffix
{
    /// <summary>
    /// Identifier of the affected stat (for example, <c>"flat_damage"</c> or <c>"frost_resist"</c>).
    /// </summary>
    public string StatId { get; set; } = string.Empty;

    /// <summary>
    /// Numeric magnitude of the modifier.
    /// </summary>
    public float Value { get; set; }

    /// <summary>
    /// Roll quality tier of this affix.
    /// </summary>
    public int Tier { get; set; }

    /// <summary>
    /// Indicates whether this affix was added or modified via crafting.
    /// </summary>
    public bool IsCrafted { get; set; }
}

/// <summary>
/// Serializable item instance data stored in character equipment and inventory.
/// </summary>
public class ItemData
{
    /// <summary>
    /// Unique identifier for this specific item instance.
    /// </summary>
    public Guid InstanceId { get; set; } = Guid.Empty;

    /// <summary>
    /// Identifier of the base item template definition.
    /// </summary>
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>
    /// Localized or player-facing item name.
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Quality tier of the item.
    /// </summary>
    public ItemRarity Rarity { get; set; }

    /// <summary>
    /// Minimum character level required to equip this item.
    /// </summary>
    public int RequiredLevel { get; set; } = 1;

    /// <summary>
    /// Target equipment slot for this item.
    /// </summary>
    public EquipmentSlot Slot { get; set; }

    /// <summary>
    /// Overall item power rating used for stat scaling and comparison.
    /// </summary>
    public int ItemPower { get; set; }

    /// <summary>
    /// Primary intrinsic stat value (such as weapon base damage or armor rating).
    /// </summary>
    public float BaseStatValue { get; set; }

    /// <summary>
    /// List of rolled or crafted affixes attached to this item.
    /// </summary>
    public List<ItemAffix> Affixes { get; set; } = new();

    /// <summary>
    /// Blacksmith upgrade rank (<c>0..20</c>), granting <c>+1%</c> per rank (up to <c>+20%</c>) to ALL stats on this item.
    /// </summary>
    public int UpgradeRank { get; set; }

    /// <summary>
    /// Optional lore inscription displayed on Mythic or Unique items.
    /// </summary>
    public string? MythicLoreText { get; set; }

    /// <summary>
    /// Multiplier (<c>1.00 .. 1.20</c>) applied to all base, rolled, and tempered stats from <see cref="UpgradeRank"/>.
    /// </summary>
    public float UpgradeStatMultiplier => 1.0f + (Math.Clamp(UpgradeRank, 0, 20) * 0.01f);

    /// <summary>
    /// Effective primary base stat value including the <c>+1%..+20%</c> Forge upgrade bonus.
    /// </summary>
    public float EffectiveBaseStatValue => BaseStatValue * UpgradeStatMultiplier;

    /// <summary>
    /// Effective affix magnitude including the <c>+1%..+20%</c> Forge upgrade bonus.
    /// </summary>
    public float GetEffectiveAffixValue(ItemAffix affix) => affix.Value * UpgradeStatMultiplier;

    /// <summary>
    /// Returns the single Blacksmith-tempered affix on this item, or <see langword="null"/> if untempered.
    /// </summary>
    public ItemAffix? GetTemperedAffix()
    {
        if (Affixes is null)
        {
            return null;
        }

        foreach (ItemAffix affix in Affixes)
        {
            if (affix.IsCrafted)
            {
                return affix;
            }
        }

        return null;
    }

    /// <summary>
    /// Carry weight of this item in kilograms based on equipment slot class.
    /// </summary>
    public float WeightKg => GetSlotWeightKg(Slot);

    /// <summary>
    /// Returns the canonical carry weight in kilograms for an item in <paramref name="slot"/>.
    /// </summary>
    public static float GetSlotWeightKg(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.Chest => 5.0f,
        EquipmentSlot.MainHand => 4.2f,
        EquipmentSlot.Pants => 3.6f,
        EquipmentSlot.Helm => 2.8f,
        EquipmentSlot.OffHand => 2.5f,
        EquipmentSlot.Boots => 2.2f,
        EquipmentSlot.Gloves => 1.6f,
        EquipmentSlot.Relic => 1.4f,
        EquipmentSlot.Amulet => 0.6f,
        EquipmentSlot.Ring1 or EquipmentSlot.Ring2 => 0.4f,
        _ => 2.5f
    };

    /// <summary>
    /// True once this item has used its single permanent Blacksmith temper slot (<c>1/1</c>).
    /// </summary>
    public bool IsTempered => GetTemperedAffix() is not null;
}
