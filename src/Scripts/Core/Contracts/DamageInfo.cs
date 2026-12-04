using Godot;

namespace BeyondTheWall.Core.Contracts;

/// <summary>
/// Elemental or physical damage school in Beyond the Wall.
/// </summary>
public enum DamageElement
{
    Physical = 0,
    Lightning = 1,
    Cold = 2,
    Fire = 3,
    Shadow = 4
}

/// <summary>
/// Immutable combat payload passed from player skills, projectiles, or enemy attacks into <see cref="IDamageable"/>.
/// </summary>
public readonly record struct DamageInfo(
    float RawDamage,
    DamageElement Element,
    bool IsCritical,
    Vector3 HitOrigin,
    float KnockbackForce = 0f,
    float SlowDurationSeconds = 0f,
    Node3D? Attacker = null,
    string AttackName = "",
    int AttackerLevel = 1);
