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
    private float _speed = 26.5f;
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
    private bool _isBoulder;
    private bool _dodgeNotified;
    private bool _expired;

    /// <summary>
    /// Solves the quadratic horizontal intercept equation <c>|r + vÂ·t|Â² = (sÂ·t)Â²</c> to return a normalized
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
        bool isThrowingAxe = false,
        bool isBoulder = false)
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
            Name = isBoulder ? "GiantBoulderProjectile" : isThrowingAxe ? "BanditThrowingAxe" : "EnemyElementalProjectile",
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
            _isThrowingAxe = isThrowingAxe && !isBoulder,
            _isBoulder = isBoulder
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
            if (_isBoulder)
            {
                _spinVisual.RotateX(dt * 5.5f);
                _spinVisual.RotateZ(dt * 3.2f);
            }
            else if (_isThrowingAxe)
            {
                _spinVisual.RotateX(dt * 15.0f);
            }
            else
            {
                _spinVisual.RotateZ(dt * 15.0f);
            }
        }

        Vector3 prevPos = GlobalPosition;
        float stepDist = _speed * dt;
        Vector3 nextPos = prevPos + (_direction * stepDist);

        // Follow gentle Lapland fell slopes so ranged wizard bolts don't dig into uphill snow or fly over valleys.
        if (LaplandWorldBuilder.Instance is { } world)
        {
            float groundY = world.SampleLaplandHeight(nextPos.X, nextPos.Z);
            nextPos.Y = Mathf.Lerp(prevPos.Y, groundY + _heightOffset, Mathf.Clamp(dt * 16.0f, 0f, 1f));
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
            if (_isBoulder)
            {
                CombatVfxFactory.SpawnShockwave(parent, pos, 2.0f, new Color(0.74f, 0.78f, 0.84f), new Color(0.55f, 0.50f, 0.44f), 0.34f, 10);
            }
            else if (_isThrowingAxe)
            {
                CombatVfxFactory.SpawnImpactBurst(parent, pos, _boltColor, count: 12, duration: 0.24f);
            }
            else if (_element == DamageElement.Lightning)
            {
                CombatVfxFactory.SpawnLightningImpactBurst(parent, pos, _boltColor, 0.80f);
            }
            else if (_element == DamageElement.Fire)
            {
                CombatVfxFactory.SpawnFireExplosion(parent, pos, 1.65f, 0.42f, withRisingPillars: false);
            }
            else
            {
                CombatVfxFactory.SpawnFrostShardBurst(parent, pos, 1.55f);
            }
        }
        if (playSound)
        {
            NordicSfxKind impactSfx = _isBoulder ? NordicSfxKind.HeavySlam
                : _isThrowingAxe ? NordicSfxKind.MeleeSwing
                : _element == DamageElement.Lightning ? NordicSfxKind.ArcaneZap
                : _element == DamageElement.Fire ? NordicSfxKind.FireExplosion
                : NordicSfxKind.FrostShatter;
            float impactVol = _isBoulder ? 0.72f : (_isThrowingAxe ? 0.55f : 0.60f);
            NordicAudioService.Play(impactSfx, impactVol);
        }
        QueueFree();
    }

    private void BuildVisuals()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        ElementalVfxShaders.EnsureInitialized();

        if (_isBoulder)
        {
            BuildBoulderVisual();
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
            AddChild(BuildTrailParticles(
                ElementalVfxShaders.SparkStreakTex,
                new Color(0.86f, 0.88f, 0.92f, 0.9f),
                new Vector2(0.06f, 0.30f),
                alignY: true,
                ramp: ElementalVfxShaders.LightningSparkRamp,
                shrink: ElementalVfxShaders.BurstShrinkCurve,
                amount: 16,
                lifetime: 0.22f,
                spin: false));
            _ = streakMat;
            return;
        }

        BuildElementalBolt();
    }

    private void BuildBoulderVisual()
    {
        _spinVisual = new Node3D { Name = "BoulderVisual" };
        AddChild(_spinVisual);

        StandardMaterial3D stoneMat = (NordicPbrLibrary.GraniteRock.Duplicate() as StandardMaterial3D) ?? new StandardMaterial3D
        {
            AlbedoColor = new Color(0.46f, 0.48f, 0.52f),
            Roughness = 0.92f
        };
        stoneMat.AlbedoColor = new Color(0.52f, 0.54f, 0.58f);

        _spinVisual.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.62f, Height = 1.18f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = stoneMat
        });
        Vector3[] facetPos =
        {
            new(0.36f, 0.22f, 0.30f), new(-0.34f, 0.30f, -0.22f), new(0.10f, -0.40f, -0.38f), new(-0.28f, -0.18f, 0.40f)
        };
        for (int i = 0; i < facetPos.Length; i++)
        {
            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = i % 2 == 0
                    ? new PrismMesh { Size = new Vector3(0.46f, 0.44f, 0.40f) }
                    : new BoxMesh { Size = new Vector3(0.40f, 0.34f, 0.44f) },
                MaterialOverride = stoneMat,
                Position = facetPos[i],
                Rotation = new Vector3(0.7f * (i + 1), 0.9f * i, 0.4f * (i + 2))
            });
        }

        AddChild(BuildTrailParticles(
            ElementalVfxShaders.FlameWispTex,
            new Color(0.70f, 0.68f, 0.64f, 0.55f),
            new Vector2(0.80f, 0.80f),
            alignY: false,
            ramp: ElementalVfxShaders.FireSmokeRamp,
            shrink: ElementalVfxShaders.SmokeExpandCurve,
            amount: 18,
            lifetime: 0.50f,
            spin: true,
            alphaBlend: true));
    }

    private GpuParticles3D BuildTrailParticles(
        Texture2D? sprite,
        Color tint,
        Vector2 quadSize,
        bool alignY,
        GradientTexture1D? ramp,
        CurveTexture? shrink,
        int amount,
        float lifetime,
        bool spin,
        bool alphaBlend = false)
    {
        var process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.16f,
            Direction = -_direction,
            Spread = 32f,
            InitialVelocityMin = 1.2f,
            InitialVelocityMax = 3.6f,
            Gravity = Vector3.Zero,
            ScaleMin = 0.65f,
            ScaleMax = 1.35f,
            ParticleFlagAlignY = alignY,
            ColorRamp = ramp,
            ScaleCurve = shrink,
            Color = tint
        };
        if (spin)
        {
            process.AngularVelocityMin = -180f;
            process.AngularVelocityMax = 180f;
        }

        StandardMaterial3D drawMat = alphaBlend
            ? ElementalVfxShaders.CreateAlphaSmokeMaterial(sprite)
            : ElementalVfxShaders.CreateAdditiveSpriteMaterial(sprite);
        return new GpuParticles3D
        {
            Name = "ProjectileTrail",
            Amount = amount,
            Lifetime = lifetime,
            LocalCoords = false,
            ProcessMaterial = process,
            DrawPass1 = new QuadMesh { Size = quadSize, Material = drawMat },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }

    private void BuildElementalBolt()
    {
        bool isLightning = _element == DamageElement.Lightning;
        bool isFire = _element == DamageElement.Fire;
        bool isSpectral = _boltColor.R > 0.55f && _boltColor.B > 0.85f;

        _spinVisual = new Node3D { Name = isFire ? "FireBoltVisual" : (isLightning || isSpectral ? "PlasmaBoltVisual" : "IceLanceVisual") };
        AddChild(_spinVisual);

        Material? shaderMat = isFire
            ? ElementalVfxShaders.CreateVolumetricFireMaterial(new Color(1.0f, 0.92f, 0.56f), _boltColor, 5.0f)
            : (isLightning || isSpectral)
                ? ElementalVfxShaders.CreateLightningPlasmaMaterial(_boltColor, 6.4f, 0.025f)
                : ElementalVfxShaders.CreateCrystallineFrostMaterial(_boltColor, 4.5f);

        StandardMaterial3D fallbackMat = new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.92f, 0.99f, 1.0f),
            EmissionEnabled = true,
            Emission = _boltColor,
            EmissionEnergyMultiplier = 3.8f
        };
        Material coreMat = shaderMat ?? fallbackMat;

        // Glowing core orb + elongated spear/flame shard oriented along +Z.
        _spinVisual.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.19f, Height = 0.38f, RadialSegments = 12, Rings = 6 },
            MaterialOverride = coreMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        if (!isFire && !isLightning && !isSpectral)
        {
            // Faceted crystal spearhead + hexagonal shaft + orbiting ice fins.
            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(0.26f, 0.60f, 0.26f) },
                MaterialOverride = coreMat,
                Rotation = new Vector3(MathF.PI * 0.5f, 0f, 0f),
                Position = new Vector3(0f, 0f, 0.34f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.13f, Height = 1.15f, RadialSegments = 6 },
                MaterialOverride = coreMat,
                Rotation = new Vector3(MathF.PI * 0.5f, 0f, 0f),
                Position = new Vector3(0f, 0f, -0.22f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            for (int f = 0; f < 4; f++)
            {
                float a = f * (MathF.PI * 0.5f);
                _spinVisual.AddChild(new MeshInstance3D
                {
                    Mesh = new PrismMesh { Size = new Vector3(0.10f, 0.34f, 0.07f) },
                    MaterialOverride = coreMat,
                    Position = new Vector3(MathF.Cos(a) * 0.20f, MathF.Sin(a) * 0.20f, -0.12f),
                    Rotation = new Vector3(MathF.PI * 0.5f, 0f, a),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }
        }
        else
        {
            _spinVisual.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = isFire ? 0.20f : 0.12f, Height = isFire ? 1.05f : 1.30f, RadialSegments = 8 },
                MaterialOverride = coreMat,
                Rotation = new Vector3(MathF.PI * 0.5f, 0f, 0f),
                Position = new Vector3(0f, 0f, -0.30f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            if (!isFire)
            {
                // Twin orbiting thin plasma arcs (no solid ring).
                for (int arc = 0; arc < 2; arc++)
                {
                    _spinVisual.AddChild(new MeshInstance3D
                    {
                        Mesh = new PrismMesh { Size = new Vector3(0.05f, 0.62f, 0.05f) },
                        MaterialOverride = coreMat,
                        Rotation = new Vector3(0.5f + arc, 0f, 0.9f + arc * 1.6f),
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                    });
                }
            }
        }

        StandardMaterial3D haloMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SoftGlowTex);
        haloMat.AlbedoColor = new Color(_boltColor.R, _boltColor.G, _boltColor.B, 0.70f);
        haloMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.90f, 0.90f) },
            MaterialOverride = haloMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        if (isLightning)
        {
            AddChild(BuildTrailParticles(ElementalVfxShaders.SparkStreakTex, new Color(0.75f, 0.98f, 1.0f, 1f), new Vector2(0.10f, 0.34f), true,
                ElementalVfxShaders.LightningSparkRamp, ElementalVfxShaders.BurstShrinkCurve, 22, 0.28f, false));
        }
        else if (isFire)
        {
            AddChild(BuildTrailParticles(ElementalVfxShaders.FlameWispTex, new Color(1f, 0.8f, 0.5f, 1f), new Vector2(0.50f, 0.50f), false,
                ElementalVfxShaders.FireFlameRamp, ElementalVfxShaders.BurstShrinkCurve, 22, 0.32f, true));
        }
        else if (isSpectral)
        {
            AddChild(BuildTrailParticles(ElementalVfxShaders.FlameWispTex, new Color(_boltColor.R, _boltColor.G, _boltColor.B, 0.9f), new Vector2(0.55f, 0.55f), false,
                ElementalVfxShaders.FrostMistRamp, ElementalVfxShaders.SmokeExpandCurve, 22, 0.40f, true));
        }
        else
        {
            AddChild(BuildTrailParticles(ElementalVfxShaders.FrostCrystalTex, new Color(0.88f, 0.98f, 1.0f, 1f), new Vector2(0.26f, 0.26f), false,
                ElementalVfxShaders.FrostMistRamp, ElementalVfxShaders.BurstShrinkCurve, 22, 0.34f, true));
        }

        AddChild(new OmniLight3D
        {
            LightColor = _boltColor,
            LightEnergy = 1.95f,
            OmniRange = 5.2f,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 26.0f,
            DistanceFadeLength = 10.0f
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
