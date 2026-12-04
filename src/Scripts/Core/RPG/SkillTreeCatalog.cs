using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Static catalog of Warrior (Soturi) and Sorcerer (Tietäjä) skill tree cluster graphs and allocation rules.
/// </summary>
public static class SkillTreeCatalog
{
    private static readonly IReadOnlyList<SkillNodeDefinition> WarriorNodes = new List<SkillNodeDefinition>
    {
        new()
        {
            NodeId = "war_iron_bash",
            DisplayName = "Iron Bash",
            Description = "Cleave foes in a heavy maul arc, dealing Physical damage and generating +18 Fury. (+2 Attack Power per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Basic,
            MaxRank = 5,
            RequiredCharacterLevel = 1,
            PrerequisiteNodeId = null,
            GraphPosition = new Vector2(90f, 250f),
            ActionSlotBinding = "skill_primary"
        },
        new()
        {
            NodeId = "war_hammer_ancients",
            DisplayName = "Hammer of the Ancients",
            Description = "Spend 30 Fury to slam the frozen earth in a 4.5m shockwave. Calls Ukko's lightning when wielding Ukon Vasara. (+5% Core Skill Damage per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Core,
            MaxRank = 5,
            RequiredCharacterLevel = 1,
            PrerequisiteNodeId = "war_iron_bash",
            GraphPosition = new Vector2(230f, 250f),
            ActionSlotBinding = "skill_core"
        },
        new()
        {
            NodeId = "war_bog_iron_might",
            DisplayName = "Bog-Iron Might",
            Description = "Passive Notable: Tempered Lapland iron hardens your frame. (+12 Strength, +30 Max Health, +6% Attack Power per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 2,
            PrerequisiteNodeId = "war_iron_bash",
            GraphPosition = new Vector2(230f, 110f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_rallying_warcry",
            DisplayName = "Rallying Warcry",
            Description = "Unleash a battle roar across the fell, surging +35 Fury and hastening your stride. (+2% Move Speed & Cooldown Reduction per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 2,
            PrerequisiteNodeId = "war_hammer_ancients",
            GraphPosition = new Vector2(390f, 140f),
            ActionSlotBinding = "skill_1"
        },
        new()
        {
            NodeId = "war_granite_skin",
            DisplayName = "Granite Skin",
            Description = "Turn flesh to Routamuuri stone, restoring 30% Health and bracing against blows. (+25 Armor, +20 Max Health per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 3,
            PrerequisiteNodeId = "war_hammer_ancients",
            GraphPosition = new Vector2(390f, 360f),
            ActionSlotBinding = "skill_2"
        },
        new()
        {
            NodeId = "war_fury_of_fells",
            DisplayName = "Fury of the Fells",
            Description = "Passive Notable: Relentless momentum empowers your heavy strikes. (+8% Core Skill Damage, +4% Attack Power per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 4,
            PrerequisiteNodeId = "war_hammer_ancients",
            GraphPosition = new Vector2(390f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_fell_leap",
            DisplayName = "Fell Leap",
            Description = "Bound forward across snow and crag, crashing down in a seismic AoE slam. (+3% Attack Power, +2% Cooldown Reduction per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Mastery,
            MaxRank = 5,
            RequiredCharacterLevel = 5,
            PrerequisiteNodeId = "war_rallying_warcry",
            GraphPosition = new Vector2(560f, 140f),
            ActionSlotBinding = "skill_3"
        },
        new()
        {
            NodeId = "war_sisu_endurance",
            DisplayName = "Sisu Endurance",
            Description = "Passive Notable: Unbreakable Finnish resolve in the face of frost and steel. (+65 Max Health, +45 Armor, +5% Cold Resist per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 6,
            PrerequisiteNodeId = "war_granite_skin",
            GraphPosition = new Vector2(560f, 360f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_rime_breaker_crit",
            DisplayName = "Rime-Breaker Crit",
            Description = "Passive Notable: Shatter frozen defenses with surgical precision. (+3% Crit Chance, +12% Crit Damage per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 7,
            PrerequisiteNodeId = "war_fury_of_fells",
            GraphPosition = new Vector2(560f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_wrath_of_kaleva",
            DisplayName = "Wrath of Kaleva",
            Description = "Ultimate: Channel ancestral Kalevala wrath into a massive burst shockwave and empowering battle aura. (+5% Attack Power, +5% Crit Damage per rank)",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Ultimate,
            MaxRank = 3,
            RequiredCharacterLevel = 10,
            PrerequisiteNodeId = "war_rime_breaker_crit",
            GraphPosition = new Vector2(730f, 250f),
            ActionSlotBinding = "skill_4"
        }
    };

    private static readonly IReadOnlyList<SkillNodeDefinition> SorcererNodes = new List<SkillNodeDefinition>
    {
        new()
        {
            NodeId = "sorc_spark_bolt",
            DisplayName = "Spark Bolt",
            Description = "Loose a swift runic lightning bolt that restores +8 Mana on hit. (+2 Attack Power per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Basic,
            MaxRank = 5,
            RequiredCharacterLevel = 1,
            PrerequisiteNodeId = null,
            GraphPosition = new Vector2(90f, 250f),
            ActionSlotBinding = "skill_primary"
        },
        new()
        {
            NodeId = "sorc_chain_lightning",
            DisplayName = "Chain Lightning",
            Description = "Spend 25 Mana to arc crackling cyan lightning across up to 6 enemies within 10m. (+5% Core Skill Damage per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Core,
            MaxRank = 5,
            RequiredCharacterLevel = 1,
            PrerequisiteNodeId = "sorc_spark_bolt",
            GraphPosition = new Vector2(230f, 250f),
            ActionSlotBinding = "skill_core"
        },
        new()
        {
            NodeId = "sorc_vakivoima_flow",
            DisplayName = "Väkivoima Flow",
            Description = "Passive Notable: Draw ancient spirit-power from the Lapland aurora. (+12 Intelligence, +15 Max Mana, +2.5 Mana/s per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 2,
            PrerequisiteNodeId = "sorc_spark_bolt",
            GraphPosition = new Vector2(230f, 110f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_frost_mist_teleport",
            DisplayName = "Frost-Mist Teleport",
            Description = "Blink 8m through freezing mist, unleashing a chilling nova at your origin. (+2% Move Speed & Cooldown Reduction per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 2,
            PrerequisiteNodeId = "sorc_chain_lightning",
            GraphPosition = new Vector2(390f, 140f),
            ActionSlotBinding = "skill_1"
        },
        new()
        {
            NodeId = "sorc_permafrost_barrier",
            DisplayName = "Permafrost Barrier",
            Description = "Wrap yourself in runic rime, restoring Health and chilling nearby attackers. (+25 Armor, +20 Max Health per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 3,
            PrerequisiteNodeId = "sorc_chain_lightning",
            GraphPosition = new Vector2(390f, 360f),
            ActionSlotBinding = "skill_2"
        },
        new()
        {
            NodeId = "sorc_forked_arcs",
            DisplayName = "Forked Arcs",
            Description = "Passive Notable: Split storm surges amplify every spellcast. (+9% Core Skill Damage, +4% Attack Power per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 4,
            PrerequisiteNodeId = "sorc_chain_lightning",
            GraphPosition = new Vector2(390f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_blizzard",
            DisplayName = "Hallamyrsky (Blizzard)",
            Description = "Conjure a 4s pulsing ice storm over the target ground that damages and slows foes. (+4% Cold Resist, +2% Cooldown Reduction per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Mastery,
            MaxRank = 5,
            RequiredCharacterLevel = 5,
            PrerequisiteNodeId = "sorc_frost_mist_teleport",
            GraphPosition = new Vector2(560f, 140f),
            ActionSlotBinding = "skill_3"
        },
        new()
        {
            NodeId = "sorc_pohjola_ward",
            DisplayName = "Pohjola Ward",
            Description = "Passive Notable: Weave northern wards against freezing winds and skyfire. (+55 Max Health, +6% Cold & Lightning Resist per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 6,
            PrerequisiteNodeId = "sorc_permafrost_barrier",
            GraphPosition = new Vector2(560f, 360f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_ukkos_resonance",
            DisplayName = "Ukko's Resonance",
            Description = "Passive Notable: Attune spells to thunderhead harmonics. (+3% Crit Chance, +12% Crit Damage, +4% Cooldown Reduction per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 7,
            PrerequisiteNodeId = "sorc_forked_arcs",
            GraphPosition = new Vector2(560f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_tempest_of_ukko",
            DisplayName = "Tempest of Ukko",
            Description = "Ultimate: Summon Ukko's sky-wrath to rain repeated lightning bolts around the Tietäjä. (+5% Attack Power, +5% Crit Damage per rank)",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Ultimate,
            MaxRank = 3,
            RequiredCharacterLevel = 10,
            PrerequisiteNodeId = "sorc_ukkos_resonance",
            GraphPosition = new Vector2(730f, 250f),
            ActionSlotBinding = "skill_4"
        }
    };

    private static readonly Dictionary<string, SkillNodeDefinition> NodesById = BuildLookup();

    /// <summary>
    /// Returns the full ordered list of skill nodes defined for the given character class.
    /// </summary>
    public static IReadOnlyList<SkillNodeDefinition> GetNodesForClass(CharacterClassType classType)
    {
        return classType switch
        {
            CharacterClassType.Warrior => WarriorNodes,
            CharacterClassType.Sorcerer => SorcererNodes,
            _ => Array.Empty<SkillNodeDefinition>()
        };
    }

    /// <summary>
    /// Looks up a skill node definition by its unique identifier, or <see langword="null"/> if not found.
    /// </summary>
    public static SkillNodeDefinition? GetNode(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
        {
            return null;
        }

        return NodesById.TryGetValue(nodeId, out SkillNodeDefinition? node) ? node : null;
    }

    /// <summary>
    /// Validates whether the given character can currently invest one skill point into <paramref name="nodeId"/>.
    /// </summary>
    public static bool CanAllocateNode(CharacterSaveData character, string nodeId, out string reason)
    {
        if (character is null)
        {
            reason = "No active character.";
            return false;
        }

        SkillNodeDefinition? node = GetNode(nodeId);
        if (node is null)
        {
            reason = "Unknown skill node.";
            return false;
        }

        if (node.ClassType != character.ClassType)
        {
            reason = "Skill belongs to another class.";
            return false;
        }

        if (character.UnspentSkillPoints <= 0)
        {
            reason = "No unspent skill points available.";
            return false;
        }

        int currentRank = character.AllocatedSkillNodes.TryGetValue(nodeId, out int rank) ? rank : 0;
        if (currentRank >= node.MaxRank)
        {
            reason = "Skill is already at maximum rank.";
            return false;
        }

        if (character.Level < node.RequiredCharacterLevel)
        {
            reason = $"Requires Level {node.RequiredCharacterLevel}.";
            return false;
        }

        if (!string.IsNullOrEmpty(node.PrerequisiteNodeId))
        {
            int prereqRank = character.AllocatedSkillNodes.TryGetValue(node.PrerequisiteNodeId, out int pr) ? pr : 0;
            if (prereqRank <= 0)
            {
                string prereqName = GetNode(node.PrerequisiteNodeId)?.DisplayName ?? node.PrerequisiteNodeId;
                reason = $"Requires {prereqName} (Rank 1+).";
                return false;
            }
        }

        reason = string.Empty;
        return true;
    }

    private static Dictionary<string, SkillNodeDefinition> BuildLookup()
    {
        var map = new Dictionary<string, SkillNodeDefinition>(StringComparer.Ordinal);
        foreach (SkillNodeDefinition node in WarriorNodes)
        {
            map[node.NodeId] = node;
        }

        foreach (SkillNodeDefinition node in SorcererNodes)
        {
            map[node.NodeId] = node;
        }

        return map;
    }
}
