using System;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Contracts;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.Gameplay.Enemies;

/// <summary>
/// Dodgeable 3D Frost-Bolt / Ice-Lance projectile cast from range by Louhi Frost-Cultists,
/// Rime-Sworn Generals, and Vorna, the Iron-Antlered Warden.
/// </summary>
public partial class EnemyFrostProjectile3D : Node3D
{
    private const float HitRadius = 0.72f;

    private Vector3 _direction = Vector3.Forward;
    private float _speed = 13.5f;
    private float _remainingRange = 22.0f;
    private float _heightOffset = 1.15f;
    private float _rawDamage = 18.0f;
    private float _slowSeconds = 1.0f;
    private float _knockbackForce = 1.8f;
    private DamageElement _element = DamageElement.Cold;
    private EnemyAgent3D? _attacker;
    private string _attackName = "Louhi Frost-Bolt";
    private int _attackerLevel = 1;
    private Color _boltColor = new(0.32f, 0.88f, 1.0f);
    private Node3D? _spinVisual;
    private bool _isThrowingAxe;
    private bool _dodgeNotified;
    private bool _expired;

    /// <summary>
    /// Solves the quadratic horizontal intercept equation <c>|r + v·t|² = (s·t)²</c> to return a normalized
    /// flat XZ launch direction that leads a moving target within <paramref name="maxLeadTimeSeconds"/>.
    /// </summary>
    public static Vector3 ComputePredictedInterceptDirection(
        Vector3 shooterPos,
        Vector3 targetPos,
        Vector3 targetVelocity,
        float projectileSpeed,
        float maxLeadTimeSeconds = 1.05f,
        float leadBlend = 0.80f)
    {
        Vector3 r = new(targetPos.X - shooterPos.X, 0f, targetPos.Z - shooterPos.Z);
        float distSq = r.LengthSquared();
        if (distSq < 0.0001f)
        {
            return Vector3.Forward;
        }

        Vector3 direct = r / MathF.Sqrt(distSq);
        Vector3 v = new(targetVelocity.X, 0f, targetVelocity.Z);
        if (projectileSpeed <= 0.1f || v.LengthSquared() < 0.01f)
        {
            return direct;
        }

        float a = v.Dot(v) - (projectileSpeed * projectileSpeed);
        float b = 2f * r.Dot(v);
        float c = distSq;
        float t;

        if (MathF.Abs(a) < 1e-4f)
        {
            t = b < -1e-4f ? (-c / b) : (MathF.Sqrt(distSq) / projectileSpeed);
        }
        else
        {
            float disc = (b * b) - (4f * a * c);
            if (disc < 0f)
            {
                t = MathF.Sqrt(distSq) / projectileSpeed;
            }
            else
            {
                float sqrtD = MathF.Sqrt(disc);
                float t1 = (-b - sqrtD) / (2f * a);
                float t2 = (-b + sqrtD) / (2f * a);

                if (t1 > 0f && t2 > 0f)
                {
                    t = MathF.Min(t1, t2);
                }
                else if (t1 > 0f)
                {
                    t = t1;
                }
                else if (t2 > 0f)
                {
                    t = t2;
                }
                else
                {
                    t = MathF.Sqrt(distSq) / projectileSpeed;
                }
            }
        }

        float clampedTime = Mathf.Clamp(t, 0f, MathF.Max(0f, maxLeadTimeSeconds));
        Vector3 predictedPoint = r + (v * (clampedTime * Mathf.Clamp(leadBlend, 0f, 1f)));
        return predictedPoint.LengthSquared() > 0.0001f ? predictedPoint.Normalized() : direct;
    }

    public static EnemyFrostProjectile3D Spawn(
        Node parent,
        Vector3 startWorldPos,
        Vector3 flatDirection,
        float speed,
        float maxRange,
        float rawDamage,
        DamageElement element,
        float slowSeconds,
        float knockbackForce,
        EnemyAgent3D attacker,
        string attackName,
        Color? customColor = null,
        bool isThrowingAxe = false)
    {
        Vector3 dir = new(flatDirection.X, 0f, flatDirection.Z);
        dir = dir.LengthSquared() > 0.0001f ? dir.Normalized() : Vector3.Forward;

        Color hue = customColor ?? (isThrowingAxe
            ? new Color(1.0f, 0.56f, 0.22f)
            : (element == DamageElement.Lightning
                ? new Color(0.56f, 0.82f, 1.0f)
                : new Color(0.30f, 0.88f, 1.0f)));

        var proj = new EnemyFrostProjectile3D
        {
            Name = isThrowingAxe ? "BanditThrowingAxe" : "EnemyFrostProjectile",
            Position = startWorldPos,
            Rotation = new Vector3(0f, MathF.Atan2(dir.X, dir.Z), 0f),
            _direction = dir,
            _speed = MathF.Max(4.0f, speed),
            _remainingRange = MathF.Max(4.0f, maxRange),
            _rawDamage = MathF.Max(1.0f, rawDamage),
            _element = element,
            _slowSeconds = slowSeconds,
            _knockbackForce = knockbackForce,
            _attacker = attacker,
            _attackName = attackName,
            _attackerLevel = attacker.EnemyLevel,
            _boltColor = hue,
            _isThrowingAxe = isThrowingAxe
        };

        parent.AddChild(proj);
        if (parent.IsInsideTree())
        {
            proj.GlobalPosition = startWorldPos;
        }
        return proj;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        AddToGroup("enemy_projectiles");
        BuildVisuals();
    }

    /// <inheritdoc />
    public override void _PhysicsProcess(double delta)
    {
        if (_expired)
        {
            return;
        }

        float dt = MathF.Min((float)delta, 0.05f);
        if (dt <= 0f)
        {
            return;
        }

        if (_spinVisual is not null)
        {
            if (_isThrowingAxe)
            {
                _spinVisual.RotateX(dt * 15.0f);
            }
            else
            {
                _spinVisual.RotateZ(dt * 9.5f);
            }
        }

        Vector3 prevPos = GlobalPosition;
        float stepDist = _speed * dt;
        Vector3 nextPos = prevPos + (_direction * stepDist);

        // Follow gentle Lapland fell slopes so ranged wizard bolts don't dig into uphill snow or fly over valleys.
        if (LaplandWorldBuilder.Instance is { } world)
        {
            float groundY = world.SampleLaplandHeight(nextPos.X, nextPos.Z);
            nextPos.Y = Mathf.Lerp(prevPos.Y, groundY + _heightOffset, Mathf.Clamp(dt * 9.0f, 0f, 1f));
        }

        GlobalPosition = nextPos;
        _remainingRange -= stepDist;

        // Check swept hit against the hero!
        PlayerController3D? player = PlayerController3D.Instance;
        if (player is not null && IsInstanceValid(player) && player.IsAlive)
        {
            Vector3 heroCenter = player.TargetCenterGlobal;
            float distSq = DistanceSquaredPointToSegmentXZ(heroCenter, prevPos, nextPos);
            float verticalGap = MathF.Abs(heroCenter.Y - nextPos.Y);

            if (distSq <= (HitRadius * HitRadius) && verticalGap <= 1.45f)
            {
                if (player.IsDodging)
                {
                    if (!_dodgeNotified)
                    {
                        _dodgeNotified = true;
                        // Trigger the hero's i-frame DODGED callout while letting the bolt whistle harmlessly past!
                        player.ApplyDamage(new DamageInfo(
                            RawDamage: _rawDamage,
                            Element: _element,
                            IsCritical: false,
                            HitOrigin: prevPos,
                            KnockbackForce: 0f,
                            SlowDurationSeconds: 0f,
                            Attacker: _attacker,
                            AttackName: _attackName,
                            AttackerLevel: _attackerLevel));
                    }
                }
                else
                {
                    player.ApplyDamage(new DamageInfo(
                        RawDamage: _rawDamage,
                        Element: _element,
                        IsCritical: false,
                        HitOrigin: prevPos,
                        KnockbackForce: _knockbackForce,
                        SlowDurationSeconds: _slowSeconds,
                        Attacker: _attacker,
                        AttackName: _attackName,
                        AttackerLevel: _attackerLevel));

                    ShatterAndFree(nextPos);
                    return;
                }
            }
        }

        // Check solid world obstacles (trees, boulders, palisades).
        PhysicsDirectSpaceState3D? space = IsInsideTree() ? GetWorld3D()?.DirectSpaceState : null;
        if (space is not null)
        {
            var ray = PhysicsRayQueryParameters3D.Create(prevPos, nextPos, 1u);
            var hit = space.IntersectRay(ray);
            if (hit.Count > 0 && hit.TryGetValue("collider", out Variant colVar))
            {
                GodotObject? colliderObj = colVar.AsGodotObject();
                if (colliderObj is StaticBody3D sb &&
                    !sb.Name.ToString().Contains("Terrain", StringComparison.OrdinalIgnoreCase))
                {
                    ShatterAndFree(nextPos);
                    return;
                }
            }
        }

        if (_remainingRange <= 0f)
        {
            ShatterAndFree(nextPos, playSound: false);
        }
    }

    private void ShatterAndFree(Vector3 pos, bool playSound = true)
    {
        if (_expired)
        {
            return;
        }
        _expired = true;

        if (GetParent() is { } parent && IsInstanceValid(parent))
        {
            CombatVfxFactory.SpawnImpactBurst(parent, pos, _boltColor, count: 9, duration: 0.24f);
        }
        if (playSound)
        {
            NordicAudioService.Play(NordicSfxKind.FrostWind, 0.55f);
        }
        QueueFree();
    }

    private void BuildVisuals()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        if (_isThrowingAxe)
        {
            _spinVisual = new Node3D { Name = "ThrowingAxeVisual" };
            AddChild(_spinVisual);

            StandardMaterial3D woodMat = new() { AlbedoColor = new Color(0.36f, 0.22f, 0.12f), Roughness = 0.84f };
            StandardMaterial3D steelMat = new()
            {
                AlbedoColor = new Color(0.72f, 0.76f, 0.82f),
                Metallic = 0.86f,
                Roughness = 0.28f,
                RimEnabled = true,
                Rim = 0.45f,
                RimTint = 0.7f
            };
            StandardMaterial3D streakMat = new()
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                AlbedoColor = new Color(_boltColor.R, _boltColor.G, _boltColor.B, 0.42f)
            };

            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.036f, Height = 0.62f },
                MaterialOverride = woodMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.30f, 0.24f) },
                MaterialOverride = steelMat,
                Position = new Vector3(0f, 0.18f, 0.10f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.34f, Rings = 14, RingSegments = 6 },
                MaterialOverride = streakMat,
                Rotation = new Vector3(0f, 0f, MathF.PI * 0.5f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            return;
        }

        _spinVisual = new Node3D { Name = "IceLanceVisual" };
        AddChild(_spinVisual);

        StandardMaterial3D coreMat = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.92f, 0.99f, 1.0f),
            EmissionEnabled = true,
            Emission = _boltColor,
            EmissionEnergyMultiplier = 3.8f
        };

        StandardMaterial3D auraMat = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(_boltColor.R, _boltColor.G, _boltColor.B, 0.48f)
        };

        // Bright glowing core orb + elongated 1.15m icy spear shard oriented along +Z
        _spinVisual.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.17f, Height = 0.34f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = coreMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _spinVisual.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.14f, Height = 1.15f, RadialSegments = 6 },
            MaterialOverride = coreMat,
            Rotation = new Vector3(MathF.PI * 0.5f, 0f, 0f),
            Position = new Vector3(0f, 0f, -0.18f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _spinVisual.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.28f, Height = 1.45f, RadialSegments = 8 },
            MaterialOverride = auraMat,
            Rotation = new Vector3(MathF.PI * 0.5f, 0f, 0f),
            Position = new Vector3(0f, 0f, -0.32f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        AddChild(new OmniLight3D
        {
            LightColor = _boltColor,
            LightEnergy = 1.95f,
            OmniRange = 5.2f
        });
    }

    private static float DistanceSquaredPointToSegmentXZ(Vector3 pt, Vector3 a, Vector3 b)
    {
        Vector2 p = new(pt.X, pt.Z);
        Vector2 s0 = new(a.X, a.Z);
        Vector2 s1 = new(b.X, b.Z);
        Vector2 seg = s1 - s0;
        float lenSq = seg.LengthSquared();
        if (lenSq < 0.00001f)
        {
            return p.DistanceSquaredTo(s0);
        }
        float t = Mathf.Clamp((p - s0).Dot(seg) / lenSq, 0f, 1f);
        Vector2 closest = s0 + (seg * t);
        return p.DistanceSquaredTo(closest);
    }
}
