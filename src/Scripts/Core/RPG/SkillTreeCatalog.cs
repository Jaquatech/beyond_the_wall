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
            Description = "Cleave foes in a heavy maul arc, dealing Physical damage and generating Fury. Each rank increases cleave damage, Fury gained, and Attack Power.",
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
            Description = "Spend 30 Fury to slam the frozen earth in a crushing shockwave. Calls Ukko's lightning when wielding Ukon Vasara.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Core,
            MaxRank = 5,
            RequiredCharacterLevel = 2,
            PrerequisiteNodeId = "war_iron_bash",
            GraphPosition = new Vector2(230f, 250f),
            ActionSlotBinding = "skill_core"
        },
        new()
        {
            NodeId = "war_bog_iron_might",
            DisplayName = "Bog-Iron Might",
            Description = "Passive Notable: Tempered Lapland bog-iron hardens your frame, boosting Strength, Maximum Life, and Attack Power.",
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
            Description = "Unleash a battle roar across the fell, surging Fury, healing wounds, and hastening your stride.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 3,
            PrerequisiteNodeId = "war_hammer_ancients",
            GraphPosition = new Vector2(390f, 140f),
            ActionSlotBinding = "skill_1"
        },
        new()
        {
            NodeId = "war_granite_skin",
            DisplayName = "Granite Skin",
            Description = "Turn flesh to Routamuuri stone, restoring Health and reducing incoming damage by 45% while active.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 4,
            PrerequisiteNodeId = "war_hammer_ancients",
            GraphPosition = new Vector2(390f, 360f),
            ActionSlotBinding = "skill_2"
        },
        new()
        {
            NodeId = "war_fury_of_fells",
            DisplayName = "Fury of the Fells",
            Description = "Passive Notable: Relentless momentum empowers your heavy Core strikes and overall Attack Power.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 5,
            PrerequisiteNodeId = "war_hammer_ancients",
            GraphPosition = new Vector2(390f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_fell_leap",
            DisplayName = "Fell Leap",
            Description = "Bound forward across snow and crag, generating Fury and crashing down in a seismic AoE slam.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Mastery,
            MaxRank = 5,
            RequiredCharacterLevel = 6,
            PrerequisiteNodeId = "war_rallying_warcry",
            GraphPosition = new Vector2(560f, 140f),
            ActionSlotBinding = "skill_3"
        },
        new()
        {
            NodeId = "war_sisu_endurance",
            DisplayName = "Sisu Endurance",
            Description = "Passive Notable: Unbreakable Finnish resolve in the face of frost and steel.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 7,
            PrerequisiteNodeId = "war_granite_skin",
            GraphPosition = new Vector2(560f, 360f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_rime_breaker_crit",
            DisplayName = "Rime-Breaker Crit",
            Description = "Passive Notable: Shatter frozen defenses with surgical precision.",
            ClassType = CharacterClassType.Warrior,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 8,
            PrerequisiteNodeId = "war_fury_of_fells",
            GraphPosition = new Vector2(560f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "war_wrath_of_kaleva",
            DisplayName = "Wrath of Kaleva",
            Description = "Ultimate: Channel ancestral Kalevala wrath into a massive burst shockwave, +50 Fury, and an empowering battle aura.",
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
            Description = "Loose a swift runic lightning bolt that restores Mana on hit. Each rank increases bolt damage, Mana restored, and Attack Power.",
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
            Description = "Spend 25 Mana to arc crackling cyan lightning across nearby enemies within 10m. Higher ranks add extra chain bounces and heavier arc damage.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Core,
            MaxRank = 5,
            RequiredCharacterLevel = 2,
            PrerequisiteNodeId = "sorc_spark_bolt",
            GraphPosition = new Vector2(230f, 250f),
            ActionSlotBinding = "skill_core"
        },
        new()
        {
            NodeId = "sorc_vakivoima_flow",
            DisplayName = "Väkivoima Flow",
            Description = "Passive Notable: Draw ancient spirit-power from the Lapland aurora, expanding Intelligence, Max Mana, and Mana regeneration.",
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
            Description = "Blink through freezing mist with brief invulnerability, unleashing a chilling Cold nova at your origin.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 3,
            PrerequisiteNodeId = "sorc_chain_lightning",
            GraphPosition = new Vector2(390f, 140f),
            ActionSlotBinding = "skill_1"
        },
        new()
        {
            NodeId = "sorc_permafrost_barrier",
            DisplayName = "Permafrost Barrier",
            Description = "Wrap yourself in runic rime, restoring Life, reducing incoming damage by 35%, and chilling attackers.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Defensive,
            MaxRank = 5,
            RequiredCharacterLevel = 4,
            PrerequisiteNodeId = "sorc_chain_lightning",
            GraphPosition = new Vector2(390f, 360f),
            ActionSlotBinding = "skill_2"
        },
        new()
        {
            NodeId = "sorc_forked_arcs",
            DisplayName = "Forked Arcs",
            Description = "Passive Notable: Split storm surges amplify Core spells and total Attack Power.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 5,
            PrerequisiteNodeId = "sorc_chain_lightning",
            GraphPosition = new Vector2(390f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_blizzard",
            DisplayName = "Hallamyrsky (Blizzard)",
            Description = "Conjure a pulsing Lapland ice storm over the target ground that repeatedly damages and slows foes.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Mastery,
            MaxRank = 5,
            RequiredCharacterLevel = 6,
            PrerequisiteNodeId = "sorc_frost_mist_teleport",
            GraphPosition = new Vector2(560f, 140f),
            ActionSlotBinding = "skill_3"
        },
        new()
        {
            NodeId = "sorc_pohjola_ward",
            DisplayName = "Pohjola Ward",
            Description = "Passive Notable: Weave northern wards against freezing winds and skyfire.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 7,
            PrerequisiteNodeId = "sorc_permafrost_barrier",
            GraphPosition = new Vector2(560f, 360f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_ukkos_resonance",
            DisplayName = "Ukko's Resonance",
            Description = "Passive Notable: Attune spells to thunderhead harmonics.",
            ClassType = CharacterClassType.Sorcerer,
            Tier = SkillClusterTier.Passive,
            MaxRank = 3,
            RequiredCharacterLevel = 8,
            PrerequisiteNodeId = "sorc_forked_arcs",
            GraphPosition = new Vector2(560f, 250f),
            ActionSlotBinding = null
        },
        new()
        {
            NodeId = "sorc_tempest_of_ukko",
            DisplayName = "Tempest of Ukko",
            Description = "Ultimate: Summon Ukko's sky-wrath to rain repeated lightning bolts around the Tietäjä.",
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

    /// <summary>
    /// Looks up the active skill node bound to <paramref name="actionSlotBinding"/> (e.g. <c>skill_core</c>, <c>skill_1</c>) for <paramref name="classType"/>.
    /// </summary>
    public static SkillNodeDefinition? GetNodeForActionSlot(CharacterClassType classType, string actionSlotBinding)
    {
        if (string.IsNullOrWhiteSpace(actionSlotBinding))
        {
            return null;
        }

        foreach (SkillNodeDefinition node in GetNodesForClass(classType))
        {
            if (string.Equals(node.ActionSlotBinding, actionSlotBinding, StringComparison.Ordinal))
            {
                return node;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the character's currently allocated rank for the skill bound to <paramref name="actionSlotBinding"/> (<c>0</c> if still locked).
    /// </summary>
    public static int GetAllocatedActionSkillRank(CharacterSaveData? character, string actionSlotBinding)
    {
        if (character is null)
        {
            return 0;
        }

        SkillNodeDefinition? node = GetNodeForActionSlot(character.ClassType, actionSlotBinding);
        if (node is null)
        {
            return 0;
        }

        return character.AllocatedSkillNodes.TryGetValue(node.NodeId, out int rank) ? Math.Max(0, rank) : 0;
    }

    /// <summary>
    /// Formats the concrete combat & passive stat bonuses of <paramref name="nodeId"/> at <paramref name="rank"/> (<c>1..MaxRank</c>)
    /// so the Skill Tree Inspector can compare Current Rank vs Next Rank side-by-side.
    /// </summary>
    public static IReadOnlyList<string> GetRankEffectBulletLines(string nodeId, int rank)
    {
        int r = Math.Max(1, rank);
        int extra = r - 1;

        return nodeId switch
        {
            // Warrior Active & Passive Nodes
            "war_iron_bash" => new[]
            {
                $"Cleave Damage: {MathF.Round((0.86f + extra * 0.14f) * 100f):0}% Attack Power",
                $"Fury Generated: +{18 + extra * 3} Fury per swing",
                $"Passive Stat: +{r * 2} Attack Power"
            },
            "war_hammer_ancients" => new[]
            {
                $"Shockwave Damage: {MathF.Round((1.55f + extra * 0.22f) * 100f):0}% Physical Damage",
                $"Slam Radius: {4.5f + extra * 0.4f:0.0}m  •  Cost: 30 Fury",
                $"Passive Stat: +{r * 5}% Core Skill Damage"
            },
            "war_bog_iron_might" => new[]
            {
                $"+{r * 12} Strength  •  +{r * 30} Maximum Life",
                $"+{r * 6}% Bonus Attack Power"
            },
            "war_rallying_warcry" => new[]
            {
                $"Fury Surge: +{35 + extra * 7} Fury  •  Heal: {18 + extra * 4}% Max Life",
                $"Warcry Haste Duration: {5.0f + extra * 0.8f:0.0}s  •  Base CD: {12.0f - extra * 0.6f:0.0}s",
                $"Passive Stat: +{r * 2}% Move Speed & +{r * 2}% Cooldown Reduction"
            },
            "war_granite_skin" => new[]
            {
                $"Instant Heal: {30 + extra * 5}% Max Life  •  45% Damage Mitigation",
                $"Stoneward Duration: {5.0f + extra * 0.8f:0.0}s  •  Base CD: {14.0f - extra * 0.6f:0.0}s",
                $"Passive Stat: +{r * 25} Armor & +{r * 20} Maximum Life"
            },
            "war_fury_of_fells" => new[]
            {
                $"+{r * 8}% Core Skill Damage",
                $"+{r * 4}% Bonus Attack Power"
            },
            "war_fell_leap" => new[]
            {
                $"Crash Slam Damage: {MathF.Round((1.58f + extra * 0.28f) * 100f):0}% Physical Damage",
                $"Fury Gained: +{15 + extra * 4} Fury  •  Base CD: {8.0f - extra * 0.6f:0.0}s",
                $"Passive Stat: +{r * 3}% Attack Power & +{r * 2}% Cooldown Reduction"
            },
            "war_sisu_endurance" => new[]
            {
                $"+{r * 65} Maximum Life  •  +{r * 45} Armor",
                $"+{r * 5}% Cold Resistance  •  +{r * 1.5f:0.0}/s Health Regen"
            },
            "war_rime_breaker_crit" => new[]
            {
                $"+{r * 3}% Critical Strike Chance",
                $"+{r * 12}% Critical Strike Damage"
            },
            "war_wrath_of_kaleva" => new[]
            {
                $"Ancestral Burst: {MathF.Round((2.70f + extra * 0.65f) * 100f):0}% AoE Damage  •  +50 Fury",
                $"Empowering Battle Aura: {8.0f + extra * 2.0f:0.0}s  •  Base CD: {25.0f - extra * 2.0f:0.0}s",
                $"Passive Stat: +{r * 5}% Attack Power & +{r * 5}% Crit Damage"
            },

            // Sorcerer Active & Passive Nodes
            "sorc_spark_bolt" => new[]
            {
                $"Bolt Damage: {MathF.Round((0.92f + extra * 0.14f) * 100f):0}% Lightning Damage",
                $"Mana Restored on Hit: +{10 + extra * 2} Mana",
                $"Passive Stat: +{r * 2} Attack Power"
            },
            "sorc_chain_lightning" => new[]
            {
                $"Primary / Arc Damage: {MathF.Round((1.55f + extra * 0.22f) * 100f):0}% / {MathF.Round((1.25f + extra * 0.18f) * 100f):0}% Lightning",
                $"Max Chain Targets: Up to {4 + extra} enemies  •  Cost: 25 Mana",
                $"Passive Stat: +{r * 5}% Core Skill Damage"
            },
            "sorc_vakivoima_flow" => new[]
            {
                $"+{r * 12} Intelligence  •  +{r * 15} Max Mana  •  +{r * 6}% Attack Power",
                $"+{r * 1.6f:0.0} Mana Regeneration / sec"
            },
            "sorc_frost_mist_teleport" => new[]
            {
                $"Blink Range: {8.0f + extra * 0.8f:0.0}m  •  Origin Frost Nova: {MathF.Round((0.90f + extra * 0.20f) * 100f):0}% Cold",
                $"Base Cooldown: {7.0f - extra * 0.5f:0.0}s",
                $"Passive Stat: +{r * 2}% Move Speed & +{r * 2}% Cooldown Reduction"
            },
            "sorc_permafrost_barrier" => new[]
            {
                $"Instant Heal: {28 + extra * 5}% Max Life  •  35% Damage Mitigation",
                $"Barrier Duration: {5.0f + extra * 0.6f:0.0}s  •  Rime Pulse: {MathF.Round((0.82f + extra * 0.18f) * 100f):0}% Cold",
                $"Passive Stat: +{r * 25} Armor & +{r * 20} Maximum Life"
            },
            "sorc_forked_arcs" => new[]
            {
                $"+{r * 9}% Core Skill Damage",
                $"+{r * 4}% Bonus Attack Power"
            },
            "sorc_blizzard" => new[]
            {
                $"Storm Pulse (every 0.5s): {MathF.Round((0.64f + extra * 0.12f) * 100f):0}% Cold Damage",
                $"Storm Duration: {4.0f + extra * 0.5f:0.0}s  •  Radius: {5.2f + extra * 0.4f:0.0}m",
                $"Passive Stat: +{r * 3}% Attack Power, +{r * 4}% Cold Resist & +{r * 2}% Cooldown Reduction"
            },
            "sorc_pohjola_ward" => new[]
            {
                $"+{r * 55} Maximum Life  •  +{r * 30} Armor  •  +{r * 1.0f:0.0}/s Health Regen",
                $"+{r * 6}% Cold Resist & +{r * 6}% Lightning Resist"
            },
            "sorc_ukkos_resonance" => new[]
            {
                $"+{r * 3}% Crit Chance  •  +{r * 12}% Crit Damage",
                $"+{r * 4}% Cooldown Reduction"
            },
            "sorc_tempest_of_ukko" => new[]
            {
                $"Sky-Bolt Strike: {MathF.Round((1.45f + extra * 0.35f) * 100f):0}% Lightning Damage per bolt",
                $"Tempest Duration: {5.0f + extra * 1.5f:0.0}s  •  Base CD: {25.0f - extra * 2.0f:0.0}s",
                $"Passive Stat: +{r * 5}% Attack Power & +{r * 5}% Crit Damage"
            },
            _ => Array.Empty<string>()
        };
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
