namespace BeyondTheWall.Core.Models;

/// <summary>
/// Item quality tiers determining affix count, visual framing, and lore presence.
/// </summary>
public enum ItemRarity
{
    /// <summary>
    /// Standard baseline gear with no magical affixes.
    /// </summary>
    Common = 0,

    /// <summary>
    /// Enchanted gear carrying one or two rolled affixes.
    /// </summary>
    Magic = 1,

    /// <summary>
    /// High-tier gear with multiple affixes and potent power scaling.
    /// </summary>
    Legendary = 2,

    /// <summary>
    /// Named bespoke item with fixed signature properties.
    /// </summary>
    Unique = 3,

    /// <summary>
    /// Pinnacle endgame artifact bearing mythic Lapland lore.
    /// </summary>
    Mythic = 4
}
