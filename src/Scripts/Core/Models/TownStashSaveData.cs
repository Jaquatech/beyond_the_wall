using System;
using System.Collections.Generic;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Single numbered storage slot inside a <see cref="TownStashTabData"/> holding at most one <see cref="ItemData"/>.
/// </summary>
public class TownStashSlotEntry
{
    /// <summary>
    /// Zero-based slot index within the tab (<c>0 .. SlotsPerTab - 1</c>).
    /// </summary>
    public int SlotIndex { get; set; }

    /// <summary>
    /// Stored equipment item in this slot.
    /// </summary>
    public ItemData? Item { get; set; }
}

/// <summary>
/// Represents one tab (<c>1..10</c>) inside a class-shared Rovakylä Town Storage Strongbox.
/// </summary>
public class TownStashTabData
{
    /// <summary>
    /// Zero-based tab index (<c>0..9</c>).
    /// </summary>
    public int TabIndex { get; set; }

    /// <summary>
    /// Optional custom label or numeral for this tab.
    /// </summary>
    public string TabName { get; set; } = string.Empty;

    /// <summary>
    /// Occupied individual slots in this tab (1 item per slot).
    /// </summary>
    public List<TownStashSlotEntry> OccupiedSlots { get; set; } = new();
}

/// <summary>
/// Persistent class-shared Town Storage Strongbox payload saved per <see cref="CharacterClassType"/>
/// (<c>stash_warrior.json</c> and <c>stash_sorcerer.json</c>) so all characters of the same class
/// share stored items and unlocked stash tabs in Rovakylä Village.
/// </summary>
public class TownStashSaveData
{
    public const int CurrentVersion = 1;
    public const int MaxTabCount = 10;
    public const int SlotsPerTab = 24;

    private static readonly long[] TabUnlockCosts =
    {
        0L,     // Tab 1 (Free starter tab)
        200L,   // Tab 2
        450L,   // Tab 3
        800L,   // Tab 4
        1300L,  // Tab 5
        2000L,  // Tab 6
        3000L,  // Tab 7
        4200L,  // Tab 8
        5800L,  // Tab 9
        8000L   // Tab 10
    };

    public int SchemaVersion { get; set; } = CurrentVersion;

    /// <summary>
    /// Class archetype that owns and shares this strongbox (<c>Warrior</c> or <c>Sorcerer</c>).
    /// </summary>
    public CharacterClassType ClassType { get; set; }

    /// <summary>
    /// Number of unlocked tabs (<c>1..10</c>). Tab 1 starts unlocked for free.
    /// </summary>
    public int UnlockedTabCount { get; set; } = 1;

    /// <summary>
    /// All 10 stash tabs (<c>0..9</c>).
    /// </summary>
    public List<TownStashTabData> Tabs { get; set; } = new();

    public DateTime LastSavedUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Returns the Gold cost required to unlock zero-based <paramref name="tabIndex"/> (<c>0..9</c>).
    /// </summary>
    public static long GetTabUnlockGoldCost(int tabIndex)
    {
        int clamped = Math.Clamp(tabIndex, 0, MaxTabCount - 1);
        return TabUnlockCosts[clamped];
    }

    /// <summary>
    /// Returns the Roman-numeral tab title (e.g. <c>"Tab I"</c> .. <c>"Tab X"</c>).
    /// </summary>
    public static string GetDefaultTabTitle(int tabIndex)
    {
        return tabIndex switch
        {
            0 => "Tab I",
            1 => "Tab II",
            2 => "Tab III",
            3 => "Tab IV",
            4 => "Tab V",
            5 => "Tab VI",
            6 => "Tab VII",
            7 => "Tab VIII",
            8 => "Tab IX",
            9 => "Tab X",
            _ => $"Tab {tabIndex + 1}"
        };
    }

    /// <summary>
    /// Ensures all 10 tabs exist, slot indices are valid (<c>0..23</c>), and duplicate slot collisions are resolved cleanly.
    /// </summary>
    public void Normalize()
    {
        UnlockedTabCount = Math.Clamp(UnlockedTabCount, 1, MaxTabCount);
        Tabs ??= new List<TownStashTabData>();

        var byIndex = new Dictionary<int, TownStashTabData>();
        foreach (TownStashTabData tab in Tabs)
        {
            if (tab is not null && tab.TabIndex >= 0 && tab.TabIndex < MaxTabCount && !byIndex.ContainsKey(tab.TabIndex))
            {
                byIndex[tab.TabIndex] = tab;
            }
        }

        var normalizedTabs = new List<TownStashTabData>(MaxTabCount);
        for (int t = 0; t < MaxTabCount; t++)
        {
            if (!byIndex.TryGetValue(t, out TownStashTabData? tab))
            {
                tab = new TownStashTabData
                {
                    TabIndex = t,
                    TabName = GetDefaultTabTitle(t),
                    OccupiedSlots = new List<TownStashSlotEntry>()
                };
            }

            if (string.IsNullOrWhiteSpace(tab.TabName))
            {
                tab.TabName = GetDefaultTabTitle(t);
            }

            tab.OccupiedSlots ??= new List<TownStashSlotEntry>();
            var usedIndices = new HashSet<int>();
            var cleanEntries = new List<TownStashSlotEntry>();
            var displaced = new List<ItemData>();

            foreach (TownStashSlotEntry entry in tab.OccupiedSlots)
            {
                if (entry?.Item is null)
                {
                    continue;
                }

                entry.Item.Affixes ??= new List<ItemAffix>();
                if (entry.Item.InstanceId == Guid.Empty)
                {
                    entry.Item.InstanceId = Guid.NewGuid();
                }

                if (entry.SlotIndex >= 0 && entry.SlotIndex < SlotsPerTab && usedIndices.Add(entry.SlotIndex))
                {
                    cleanEntries.Add(entry);
                }
                else
                {
                    displaced.Add(entry.Item);
                }
            }

            foreach (ItemData extra in displaced)
            {
                for (int s = 0; s < SlotsPerTab; s++)
                {
                    if (usedIndices.Add(s))
                    {
                        cleanEntries.Add(new TownStashSlotEntry { SlotIndex = s, Item = extra });
                        break;
                    }
                }
            }

            cleanEntries.Sort(static (a, b) => a.SlotIndex.CompareTo(b.SlotIndex));
            tab.OccupiedSlots = cleanEntries;
            normalizedTabs.Add(tab);
        }

        Tabs = normalizedTabs;
    }

    /// <summary>
    /// Returns the item stored at <paramref name="slotIndex"/> in <paramref name="tabIndex"/>, or <see langword="null"/> if empty.
    /// </summary>
    public ItemData? GetItemAt(int tabIndex, int slotIndex)
    {
        if (tabIndex < 0 || tabIndex >= Tabs.Count)
        {
            return null;
        }

        foreach (TownStashSlotEntry entry in Tabs[tabIndex].OccupiedSlots)
        {
            if (entry.SlotIndex == slotIndex)
            {
                return entry.Item;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the first unoccupied slot index (<c>0..23</c>) in <paramref name="tabIndex"/>, or <c>-1</c> if full.
    /// </summary>
    public int FindFirstFreeSlotInTab(int tabIndex)
    {
        if (tabIndex < 0 || tabIndex >= Tabs.Count)
        {
            return -1;
        }

        var used = new HashSet<int>();
        foreach (TownStashSlotEntry entry in Tabs[tabIndex].OccupiedSlots)
        {
            if (entry.Item is not null)
            {
                used.Add(entry.SlotIndex);
            }
        }

        for (int s = 0; s < SlotsPerTab; s++)
        {
            if (!used.Contains(s))
            {
                return s;
            }
        }

        return -1;
    }

    /// <summary>
    /// Counts total items stored across all tabs in this class strongbox.
    /// </summary>
    public int GetTotalStoredItemCount()
    {
        int total = 0;
        foreach (TownStashTabData tab in Tabs)
        {
            total += tab.OccupiedSlots.Count;
        }
        return total;
    }
}
