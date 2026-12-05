using System;
using System.Collections.Generic;

namespace BeyondTheWall.Core.Models;

/// <summary>
/// Root serializable save payload representing a single character's progression and inventory.
/// </summary>
public class CharacterSaveData
{
    /// <summary>
    /// Latest schema version produced by this build of the game.
    /// </summary>
    public const int CurrentVersion = 1;

    /// <summary>
    /// Schema version of this save file for forward-compatible migrations.
    /// </summary>
    public int SchemaVersion { get; set; } = CurrentVersion;

    /// <summary>
    /// Unique persistent identifier for this character.
    /// </summary>
    public Guid CharacterId { get; set; } = Guid.Empty;

    /// <summary>
    /// Player-chosen display name for the character.
    /// </summary>
    public string CharacterName { get; set; } = string.Empty;

    /// <summary>
    /// Selected character class archetype.
    /// </summary>
    public CharacterClassType ClassType { get; set; }

    /// <summary>
    /// Current character level (1..60).
    /// </summary>
    public int Level { get; set; } = 1;

    /// <summary>
    /// Cumulative experience points earned.
    /// </summary>
    public long Experience { get; set; }

    /// <summary>
    /// Current gold currency held by the character.
    /// </summary>
    public long Gold { get; set; }

    /// <summary>
    /// Number of healing potions currently carried.
    /// </summary>
    public int PotionCount { get; set; }

    /// <summary>
    /// Skill points available to allocate in the skill tree.
    /// </summary>
    public int UnspentSkillPoints { get; set; }

    /// <summary>
    /// Identifiers of world zones unlocked for travel.
    /// </summary>
    public List<string> UnlockedZones { get; set; } = new();

    /// <summary>
    /// Indicates whether the character has completed the Gate Trial progression milestone.
    /// </summary>
    public bool GateTrialCompleted { get; set; }

    /// <summary>
    /// Indicates whether the character has earned Ukko Joulupukki's Lapland Reindeer mount (<c>Valkko</c>).
    /// </summary>
    public bool ReindeerUnlocked { get; set; }

    /// <summary>
    /// Map of skill node identifiers to allocated rank levels.
    /// </summary>
    public Dictionary<string, int> AllocatedSkillNodes { get; set; } = new();

    /// <summary>
    /// Map of crafting material identifiers to owned stack quantities.
    /// </summary>
    public Dictionary<string, int> CraftingMaterials { get; set; } = new();

    /// <summary>
    /// Currently equipped items keyed by equipment slot.
    /// </summary>
    public Dictionary<EquipmentSlot, ItemData> EquippedItems { get; set; } = new();

    /// <summary>
    /// Unequipped items carried in the character's backpack inventory.
    /// </summary>
    public List<ItemData> InventoryItems { get; set; } = new();

    /// <summary>
    /// Quest IDs currently accepted and in progress (awaiting completion/turn-in).
    /// </summary>
    public List<string> ActiveQuestIds { get; set; } = new();

    /// <summary>
    /// Quest IDs whose rewards have already been claimed.
    /// </summary>
    public List<string> CompletedQuestIds { get; set; } = new();

    /// <summary>
    /// Objective progress counters keyed by <c>"{questId}:{objectiveIndex}"</c>.
    /// </summary>
    public Dictionary<string, int> QuestObjectiveProgress { get; set; } = new();

    /// <summary>
    /// Currently pinned quest ID shown on the HUD tracker and map guide.
    /// </summary>
    public string? TrackedQuestId { get; set; }

    /// <summary>
    /// Flattened cell indices on the Act I Cartographer's Map grid revealed by exploring.
    /// </summary>
    public List<int> ExploredMapCells { get; set; } = new();

    /// <summary>
    /// Version of the Fog-of-War grid layout (<c>2</c> = widened <c>48 × 42</c> frontier map).
    /// </summary>
    public int FogGridVersion { get; set; }

    /// <summary>
    /// Persistent IDs of occupied frontier camps liberated by this hero (unlocking local Blacksmith, Merchant, Strongbox &amp; Waystone).
    /// </summary>
    public List<string> LiberatedStrongholdIds { get; set; } = new();

    /// <summary>
    /// Persistent IDs of Frontier Runic Treasure Caches already pried open by this hero.
    /// </summary>
    public List<string> OpenedCacheIds { get; set; } = new();

    /// <summary>
    /// Persistent IDs of Cursed Kalma Cairns purified by this hero.
    /// </summary>
    public List<string> CompletedCairnIds { get; set; } = new();

    /// <summary>
    /// Persistent IDs of Blacksmith Smithing Diagrams (<em>Taontakaavat</em>) unlocked via quests or frontier discoveries.
    /// </summary>
    public List<string> UnlockedCraftingRecipeIds { get; set; } = new();

    /// <summary>
    /// Persistent IDs of Frontier Roadside Signposts visited/attuned by this hero for Rovakylä Town Portal travel.
    /// </summary>
    public List<string> DiscoveredSignpostIds { get; set; } = new();

    /// <summary>
    /// True once the celebratory Act I Completion Herald has been shown upon crossing north through the Routamuuri Gate.
    /// </summary>
    public bool BeyondTheWallHeraldShown { get; set; }

    /// <summary>
    /// Persistent log of Town Elder D&amp;D Challenge Dungeon attempts, outcomes, DPS telemetry, and coaching tips.
    /// </summary>
    public List<ChallengeRunRecord> ChallengeRunHistory { get; set; } = new();

    /// <summary>
    /// UTC timestamp of the most recent save operation.
    /// </summary>
    public DateTime LastSavedUtc { get; set; } = DateTime.UtcNow;
}
