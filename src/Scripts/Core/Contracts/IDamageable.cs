using Godot;

namespace BeyondTheWall.Core.Contracts;

/// <summary>
/// Implemented by any 3D actor (Player, Mob, General, Mini-Boss, Zone Boss, Training Dummy) that can take combat damage.
/// </summary>
public interface IDamageable
{
    /// <summary>Display name shown on floating bars or boss HUD.</summary>
    string DisplayName { get; }

    /// <summary>True if the actor is an enemy relative to the player (`false` for player/allies).</summary>
    bool IsEnemy { get; }

    /// <summary>True when health is above zero.</summary>
    bool IsAlive { get; }

    /// <summary>Current world position of the actor's chest/target center.</summary>
    Vector3 TargetCenterGlobal { get; }

    /// <summary>Applies incoming damage after armor/resistance mitigation and returns actual health lost.</summary>
    float ApplyDamage(DamageInfo damage);
}
