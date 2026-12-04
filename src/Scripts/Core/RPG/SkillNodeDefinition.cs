using BeyondTheWall.Core.Models;
using Godot;

namespace BeyondTheWall.Core.RPG;

/// <summary>
/// Structural cluster category for a node within a class skill tree.
/// </summary>
public enum SkillClusterTier
{
    Basic = 0,
    Core = 1,
    Defensive = 2,
    Mastery = 3,
    Ultimate = 4,
    Passive = 5
}

/// <summary>
/// Immutable definition describing an active skill or passive notable node in a class skill tree.
/// </summary>
public sealed class SkillNodeDefinition
{
    /// <summary>
    /// Unique identifier for this skill node.
    /// </summary>
    public string NodeId { get; init; } = "";

    /// <summary>
    /// Player-facing title of the skill or passive notable.
    /// </summary>
    public string DisplayName { get; init; } = "";

    /// <summary>
    /// Detailed tooltip description of the node's combat effect and per-rank scaling.
    /// </summary>
    public string Description { get; init; } = "";

    /// <summary>
    /// Class archetype that owns this skill node.
    /// </summary>
    public CharacterClassType ClassType { get; init; }

    /// <summary>
    /// Cluster tier used for progression grouping and UI styling.
    /// </summary>
    public SkillClusterTier Tier { get; init; }

    /// <summary>
    /// Maximum number of skill points that can be invested into this node.
    /// </summary>
    public int MaxRank { get; init; } = 5;

    /// <summary>
    /// Minimum character level required before allocating the first rank.
    /// </summary>
    public int RequiredCharacterLevel { get; init; } = 1;

    /// <summary>
    /// Optional parent node identifier that must have at least 1 rank before this node unlocks.
    /// </summary>
    public string? PrerequisiteNodeId { get; init; }

    /// <summary>
    /// Canvas coordinates (X in 0..800, Y in 0..500) for rendering the node graph in the Skill Tree UI.
    /// </summary>
    public Vector2 GraphPosition { get; init; }

    /// <summary>
    /// Input action slot bound to this active skill (<c>skill_primary</c>, <c>skill_core</c>,
    /// <c>skill_1</c>.. <c>skill_4</c>), or <see langword="null"/> for passive notables.
    /// </summary>
    public string? ActionSlotBinding { get; init; }
}
