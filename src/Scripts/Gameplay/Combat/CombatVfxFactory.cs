using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Contracts;
using Godot;

namespace BeyondTheWall.Gameplay.Combat
{
    /// <summary>
    /// Fast, self-cleaning 3D lightning projectile used by Sorcerer <c>Spark Bolt</c>.
    /// Performs swept hit detection against actors in the <c>"damageable_enemies"</c> group
    /// and terrain/wall geometry on collision layer 1.
    /// </summary>
    public partial class SparkProjectile3D : Node3D
    {
        private const float HitRadius = 0.85f;

        private Vector3 _direction = Vector3.Forward;
        private float _speed = 28f;
        private float _maxRange = 24f;
        private float _distanceTraveled;
        private DamageInfo _damage;
        private Action<IDamageable, Vector3>? _onHitCallback;
        private bool _initialized;
        private bool _hasHit;
        private float _visualSpinTime;
        private Node3D? _arcRingA;
        private Node3D? _arcRingB;

        /// <summary>
        /// Configures flight parameters, payload damage, and an optional on-hit callback.
        /// </summary>
        /// <param name="startPosition">World spawn position.</param>
        /// <param name="direction">Normalized world flight direction.</param>
        /// <param name="speed">Travel speed in meters per second.</param>
        /// <param name="maxRange">Maximum distance before self-destructing.</param>
        /// <param name="damage">Damage payload delivered upon impact.</param>
        /// <param name="onHitCallback">Optional callback invoked when an enemy is struck.</param>
        public void Initialize(
            Vector3 startPosition,
            Vector3 direction,
            float speed,
            float maxRange,
            DamageInfo damage,
            Action<IDamageable, Vector3>? onHitCallback = null)
        {
            GlobalPosition = startPosition;
            _direction = direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Forward;
            _speed = Mathf.Max(4f, speed);
            _maxRange = Mathf.Max(2f, maxRange);
            _damage = damage;
            _onHitCallback = onHitCallback;
            _initialized = true;

            if (CombatVfxFactory.HasGpu)
            {
                BuildVisuals();
            }
        }

        /// <inheritdoc />
        public override void _Process(double delta)
        {
            if (_hasHit || !CombatVfxFactory.HasGpu)
            {
                return;
            }
            float dt = (float)delta;
            _visualSpinTime += dt;
            if (_arcRingA != null && IsInstanceValid(_arcRingA))
            {
                _arcRingA.Rotation = new Vector3(_visualSpinTime * 11f, _visualSpinTime * 7f, _visualSpinTime * 15f);
            }
            if (_arcRingB != null && IsInstanceValid(_arcRingB))
            {
                _arcRingB.Rotation = new Vector3(-_visualSpinTime * 13f, _visualSpinTime * 9f, -_visualSpinTime * 10f);
            }
        }

        /// <inheritdoc />
        public override void _PhysicsProcess(double delta)
        {
            if (!_initialized || _hasHit)
            {
                return;
            }

            float dt = (float)delta;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 prevPos = GlobalPosition;
            float step = _speed * dt;
            Vector3 nextPos = prevPos + (_direction * step);

            IDamageable? hitEnemy = FindFirstHitAlongSegment(prevPos, nextPos, out Vector3 hitPoint);
            if (hitEnemy != null)
            {
                _hasHit = true;
                GlobalPosition = hitPoint;
                DamageInfo payload = _damage with { HitOrigin = prevPos };
                hitEnemy.ApplyDamage(payload);
                _onHitCallback?.Invoke(hitEnemy, hitPoint);

                Node? parent = GetParent();
                if (parent != null)
                {
                    CombatVfxFactory.SpawnLightningImpactBurst(parent, hitPoint, new Color(0.32f, 0.94f, 1.0f), 1.0f);
                }

                QueueFree();
                return;
            }

            // Check world geometry (layer 1) so bolts don't pass through mountains or the Routamuuri wall.
            World3D? world = GetWorld3D();
            if (world != null)
            {
                PhysicsRayQueryParameters3D rayParams = PhysicsRayQueryParameters3D.Create(prevPos, nextPos, 1u);
                Godot.Collections.Dictionary hit = world.DirectSpaceState.IntersectRay(rayParams);
                if (hit.Count > 0)
                {
                    _hasHit = true;
                    Vector3 worldHitPos = hit.TryGetValue("position", out Variant posVar)
                        ? posVar.AsVector3()
                        : nextPos;
                    Node? parent = GetParent();
                    if (parent != null)
                    {
                        CombatVfxFactory.SpawnLightningImpactBurst(parent, worldHitPos, new Color(0.32f, 0.94f, 1.0f), 0.85f);
                    }

                    QueueFree();
                    return;
                }
            }

            GlobalPosition = nextPos;
            _distanceTraveled += step;
            if (_distanceTraveled >= _maxRange)
            {
                QueueFree();
            }
        }

        private IDamageable? FindFirstHitAlongSegment(Vector3 segStart, Vector3 segEnd, out Vector3 hitPoint)
        {
            hitPoint = segEnd;
            SceneTree? tree = GetTree();
            if (tree == null)
            {
                return null;
            }

            IDamageable? closest = null;
            float closestT = float.MaxValue;
            Vector3 seg = segEnd - segStart;
            float segLenSq = seg.LengthSquared();

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not IDamageable target || !target.IsEnemy || !target.IsAlive)
                {
                    continue;
                }

                Vector3 center = target.TargetCenterGlobal;
                float t = segLenSq > 0.00001f
                    ? Mathf.Clamp((center - segStart).Dot(seg) / segLenSq, 0f, 1f)
                    : 0f;
                Vector3 closestOnSeg = segStart + (seg * t);
                float distSq = closestOnSeg.DistanceSquaredTo(center);
                if (distSq <= HitRadius * HitRadius && t < closestT)
                {
                    closestT = t;
                    closest = target;
                    hitPoint = closestOnSeg;
                }
            }

            return closest;
        }

        private void BuildVisuals()
        {
            ElementalVfxShaders.EnsureInitialized();
            Color electricCyan = new(0.35f, 0.94f, 1.0f);

            Material coreMat = (Material?)ElementalVfxShaders.CreateLightningPlasmaMaterial(electricCyan, energy: 7.2f, jitterAmp: 0.018f)
                ?? new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.92f, 1.0f, 1.0f),
                    EmissionEnabled = true,
                    Emission = new Color(0.45f, 0.96f, 1.0f),
                    EmissionEnergyMultiplier = 6.0f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };

            MeshInstance3D coreMesh = new()
            {
                Mesh = new SphereMesh
                {
                    Radius = 0.17f,
                    Height = 0.34f,
                    RadialSegments = 12,
                    Rings = 6
                },
                MaterialOverride = coreMat
            };
            AddChild(coreMesh);

            StandardMaterial3D haloMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SoftGlowTex);
            haloMat.AlbedoColor = new Color(0.32f, 0.92f, 1.0f, 0.72f);
            haloMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
            AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(0.88f, 0.88f) },
                MaterialOverride = haloMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            Material arcMat = (Material?)ElementalVfxShaders.CreateLightningPlasmaMaterial(new Color(0.56f, 0.96f, 1.0f), energy: 5.5f, jitterAmp: 0.024f)
                ?? coreMat;
            _arcRingA = new Node3D();
            _arcRingA.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.30f, Rings = 14, RingSegments = 5 },
                MaterialOverride = arcMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            _arcRingA.AddChild(new MeshInstance3D
            {
                Mesh = new PrismMesh { Size = new Vector3(0.08f, 0.56f, 0.08f) },
                MaterialOverride = arcMat,
                Rotation = new Vector3(0.4f, 0f, 0.8f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            AddChild(_arcRingA);

            _arcRingB = new Node3D { Rotation = new Vector3(1.1f, 0.6f, -0.5f) };
            _arcRingB.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.20f, OuterRadius = 0.25f, Rings = 14, RingSegments = 5 },
                MaterialOverride = arcMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            AddChild(_arcRingB);

            Material trailMat = (Material?)ElementalVfxShaders.CreateLightningPlasmaMaterial(new Color(0.28f, 0.90f, 1.0f, 0.85f), energy: 4.5f, jitterAmp: 0.030f)
                ?? haloMat;

            Vector3 tailUp = _direction;
            Vector3 refVec = Mathf.Abs(tailUp.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
            Vector3 tailRight = tailUp.Cross(refVec).Normalized();
            Vector3 tailForward = tailRight.Cross(tailUp).Normalized();

            MeshInstance3D tail = new()
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.025f,
                    BottomRadius = 0.14f,
                    Height = 1.25f,
                    RadialSegments = 8,
                    Rings = 5
                },
                MaterialOverride = trailMat,
                Transform = new Transform3D(new Basis(tailRight, tailUp, tailForward), -_direction * 0.58f)
            };
            AddChild(tail);

            // Continuous trailing velocity-aligned electric spark streaks
            var trailProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = 0.18f,
                Direction = -_direction,
                Spread = 36f,
                InitialVelocityMin = 1.8f,
                InitialVelocityMax = 4.6f,
                Gravity = Vector3.Zero,
                ScaleMin = 0.65f,
                ScaleMax = 1.35f,
                ParticleFlagAlignY = true,
                ColorRamp = ElementalVfxShaders.LightningSparkRamp,
                ScaleCurve = ElementalVfxShaders.BurstShrinkCurve,
                Color = new Color(0.75f, 0.98f, 1.0f, 1.0f)
            };
            StandardMaterial3D trailDrawMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SparkStreakTex);
            AddChild(new GpuParticles3D
            {
                Name = "SparkTrailParticles",
                Amount = 24,
                Lifetime = 0.24,
                LocalCoords = false,
                ProcessMaterial = trailProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.11f, 0.36f), Material = trailDrawMat },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            OmniLight3D glow = new()
            {
                LightColor = new Color(0.35f, 0.94f, 1.0f),
                LightEnergy = 3.0f,
                OmniRange = 5.5f
            };
            AddChild(glow);
        }
    }

    /// <summary>
    /// Self-cleaning pulsing AoE frost storm spawned by Sorcerer <c>Hallamyrsky / Blizzard</c>.
    /// Deals periodic Cold damage and applies Chill/Slow to enemies inside the storm radius.
    /// </summary>
    public partial class BlizzardZone3D : Node3D
    {
        private readonly List<MeshInstance3D> _shards = new();
        private float _radius = 5.0f;
        private float _duration = 4.0f;
        private float _tickInterval = 0.5f;
        private float _elapsed;
        private float _tickAccumulator;
        private Func<DamageInfo>? _createTickDamage;
        private MeshInstance3D? _ringMesh;
        private StandardMaterial3D? _ringMaterial;
        private OmniLight3D? _frostLight;
        private bool _initialized;

        /// <summary>
        /// Initializes the Blizzard zone dimensions, duration, tick cadence, and damage factory.
        /// </summary>
        /// <param name="centerPosition">World ground center of the blizzard.</param>
        /// <param name="radius">Horizontal effect radius in meters.</param>
        /// <param name="duration">Total storm lifetime in seconds.</param>
        /// <param name="tickInterval">Seconds between damage pulses.</param>
        /// <param name="createTickDamage">Factory producing a fresh <see cref="DamageInfo"/> per pulse.</param>
        public void Initialize(
            Vector3 centerPosition,
            float radius,
            float duration,
            float tickInterval,
            Func<DamageInfo> createTickDamage)
        {
            GlobalPosition = centerPosition;
            _radius = Mathf.Max(1.5f, radius);
            _duration = Mathf.Max(0.5f, duration);
            _tickInterval = Mathf.Max(0.15f, tickInterval);
            _createTickDamage = createTickDamage;
            _tickAccumulator = _tickInterval * 0.8f; // First pulse hits quickly after cast.
            _initialized = true;

            if (CombatVfxFactory.HasGpu)
            {
                BuildVisuals();
            }
        }

        /// <inheritdoc />
        public override void _PhysicsProcess(double delta)
        {
            if (!_initialized)
            {
                return;
            }

            float dt = (float)delta;
            if (dt <= 0f)
            {
                return;
            }

            _elapsed += dt;
            _tickAccumulator += dt;

            if (_tickAccumulator >= _tickInterval)
            {
                _tickAccumulator -= _tickInterval;
                ApplyFrostPulse();
            }

            UpdateVisuals(dt);

            if (_elapsed >= _duration)
            {
                QueueFree();
            }
        }

        private void ApplyFrostPulse()
        {
            SceneTree? tree = GetTree();
            if (tree == null || _createTickDamage == null)
            {
                return;
            }

            float effectiveRadiusSq = (_radius + 0.65f) * (_radius + 0.65f);
            Vector3 center = GlobalPosition;

            foreach (Node node in tree.GetNodesInGroup("damageable_enemies"))
            {
                if (node is not IDamageable target || !target.IsEnemy || !target.IsAlive)
                {
                    continue;
                }

                Vector3 enemyPos = target.TargetCenterGlobal;
                float dx = enemyPos.X - center.X;
                float dz = enemyPos.Z - center.Z;
                float horizSq = (dx * dx) + (dz * dz);
                if (horizSq <= effectiveRadiusSq && Mathf.Abs(enemyPos.Y - center.Y) <= 5.0f)
                {
                    DamageInfo pulse = _createTickDamage() with { HitOrigin = center };
                    target.ApplyDamage(pulse);
                }
            }
        }

        private void BuildVisuals()
        {
            _ringMaterial = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.45f, 0.85f, 1.0f, 0.55f),
                EmissionEnabled = true,
                Emission = new Color(0.32f, 0.78f, 1.0f),
                EmissionEnergyMultiplier = 2.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };

            _ringMesh = new MeshInstance3D
            {
                Mesh = new TorusMesh
                {
                    InnerRadius = Mathf.Max(0.2f, _radius - 0.18f),
                    OuterRadius = _radius,
                    Rings = 24,
                    RingSegments = 8
                },
                Position = new Vector3(0f, 0.12f, 0f),
                MaterialOverride = _ringMaterial
            };
            AddChild(_ringMesh);

            ElementalVfxShaders.EnsureInitialized();

            Material? shardMat = ElementalVfxShaders.CreateCrystallineFrostMaterial(new Color(0.46f, 0.92f, 1.0f, 0.88f), energy: 3.4f);
            shardMat ??= new StandardMaterial3D
            {
                AlbedoColor = new Color(0.78f, 0.95f, 1.0f, 0.82f),
                EmissionEnabled = true,
                Emission = new Color(0.42f, 0.88f, 1.0f),
                EmissionEnergyMultiplier = 2.2f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };

            Random rng = new(GetInstanceId().GetHashCode());
            for (int i = 0; i < 18; i++)
            {
                float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
                float dist = (float)Math.Sqrt(rng.NextDouble()) * (_radius * 0.92f);
                float y = 0.8f + ((float)rng.NextDouble() * 4.5f);

                MeshInstance3D shard = new()
                {
                    Mesh = new PrismMesh { Size = new Vector3(0.16f, 0.48f, 0.16f) },
                    MaterialOverride = shardMat,
                    Position = new Vector3(Mathf.Cos(angle) * dist, y, Mathf.Sin(angle) * dist),
                    Rotation = new Vector3(Mathf.Pi, angle, 0.12f)
                };
                AddChild(shard);
                _shards.Add(shard);
            }

            _frostLight = new OmniLight3D
            {
                LightColor = new Color(0.42f, 0.84f, 1.0f),
                LightEnergy = 2.8f,
                OmniRange = _radius * 1.5f,
                Position = new Vector3(0f, 1.6f, 0f)
            };
            AddChild(_frostLight);

            // Swirling GPU frost-crystal & Arctic mist vortex inside the Blizzard storm
            var vortexMat = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = _radius * 0.85f,
                EmissionRingInnerRadius = _radius * 0.15f,
                EmissionRingHeight = 3.2f,
                Direction = new Vector3(0.4f, -0.6f, 0.4f),
                Spread = 35f,
                InitialVelocityMin = 2.0f,
                InitialVelocityMax = 4.4f,
                TangentialAccelMin = 4.0f,
                TangentialAccelMax = 7.2f,
                Gravity = new Vector3(0f, -1.6f, 0f),
                AngularVelocityMin = -140f,
                AngularVelocityMax = 140f,
                ScaleMin = 0.6f,
                ScaleMax = 1.4f,
                ColorRamp = ElementalVfxShaders.FrostMistRamp,
                Color = new Color(0.85f, 0.97f, 1.0f, 0.92f)
            };
            StandardMaterial3D vortexDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.FrostCrystalTex);
            AddChild(new GpuParticles3D
            {
                Name = "BlizzardSnowVortex",
                Position = new Vector3(0f, 1.8f, 0f),
                Amount = 44,
                Lifetime = 0.95,
                ProcessMaterial = vortexMat,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.32f, 0.32f), Material = vortexDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        private void UpdateVisuals(float dt)
        {
            if (_ringMesh == null)
            {
                return;
            }

            float lifeRatio = Mathf.Clamp(_elapsed / _duration, 0f, 1f);
            float fade = lifeRatio > 0.82f ? Mathf.Clamp((1f - lifeRatio) / 0.18f, 0f, 1f) : 1f;

            _ringMesh.RotateY(dt * 1.4f);
            if (_ringMaterial != null)
            {
                _ringMaterial.AlbedoColor = new Color(0.45f, 0.85f, 1.0f, 0.55f * fade);
            }

            if (_frostLight != null)
            {
                _frostLight.LightEnergy = (2.3f + (0.4f * Mathf.Sin(_elapsed * 10f))) * fade;
            }

            for (int i = 0; i < _shards.Count; i++)
            {
                MeshInstance3D shard = _shards[i];
                Vector3 pos = shard.Position;
                pos.Y -= dt * (6.2f + (i % 3));
                if (pos.Y < 0.05f)
                {
                    pos.Y = 4.6f + ((i % 4) * 0.4f);
                }

                // Gentle cyclonic swirl around blizzard center.
                float swirl = dt * 1.8f;
                float cos = Mathf.Cos(swirl);
                float sin = Mathf.Sin(swirl);
                shard.Position = new Vector3(
                    (pos.X * cos) - (pos.Z * sin),
                    pos.Y,
                    (pos.X * sin) + (pos.Z * cos));
                shard.RotateY(dt * 4.0f);
            }
        }
    }

    /// <summary>
    /// Internal self-cleaning VFX node driving smooth expansion, particle drift, and fade-out
    /// without relying on external tweens or GPU-only features.
    /// </summary>
    internal partial class TimedVfxNode : Node3D
    {
        private readonly List<(MeshInstance3D Mesh, Vector3 Velocity, float Gravity)> _particles = new();
        private readonly List<StandardMaterial3D> _fadeMaterials = new();
        private readonly List<ShaderMaterial> _fadeShaderMaterials = new();
        private readonly List<float> _baseAlphas = new();
        private MeshInstance3D? _expandingRing;
        private Node3D? _followTarget;
        private OmniLight3D? _flashLight;
        private float _startScale = 0.25f;
        private float _endScale = 1.0f;
        private float _baseLightEnergy;
        private float _duration = 0.4f;
        private float _elapsed;

        public void Configure(
            float duration,
            MeshInstance3D? expandingRing = null,
            float startScale = 0.25f,
            float endScale = 1.0f,
            Node3D? followTarget = null,
            OmniLight3D? flashLight = null)
        {
            _duration = Mathf.Max(0.05f, duration);
            _expandingRing = expandingRing;
            _startScale = startScale;
            _endScale = endScale;
            _followTarget = followTarget;
            _flashLight = flashLight;
            _baseLightEnergy = flashLight?.LightEnergy ?? 0f;
        }

        public void TrackFadeMaterial(StandardMaterial3D material)
        {
            _fadeMaterials.Add(material);
            _baseAlphas.Add(material.AlbedoColor.A);
        }

        public void TrackFadeShaderMaterial(ShaderMaterial material)
        {
            _fadeShaderMaterials.Add(material);
        }

        public void AddParticle(MeshInstance3D mesh, Vector3 initialVelocity, float gravity = 14f)
        {
            AddChild(mesh);
            _particles.Add((mesh, initialVelocity, gravity));
        }

        public override void _Process(double delta)
        {
            float dt = (float)delta;
            if (dt <= 0f)
            {
                return;
            }

            _elapsed += dt;
            float t = Mathf.Clamp(_elapsed / _duration, 0f, 1f);

            if (_followTarget != null && IsInstanceValid(_followTarget))
            {
                GlobalPosition = _followTarget.GlobalPosition + new Vector3(0f, 0.15f, 0f);
            }

            if (_expandingRing != null)
            {
                float eased = 1f - Mathf.Pow(1f - t, 2.4f);
                float s = Mathf.Lerp(_startScale, _endScale, eased);
                _expandingRing.Scale = new Vector3(s, 1f, s);
            }

            for (int i = 0; i < _particles.Count; i++)
            {
                (MeshInstance3D mesh, Vector3 vel, float gravity) = _particles[i];
                vel.Y -= gravity * dt;
                mesh.Position += vel * dt;
                mesh.Scale = Vector3.One * Mathf.Max(0.05f, 1f - t);
                _particles[i] = (mesh, vel, gravity);
            }

            float fade = 1f - Mathf.Pow(t, 1.5f);
            for (int i = 0; i < _fadeMaterials.Count; i++)
            {
                StandardMaterial3D mat = _fadeMaterials[i];
                Color c = mat.AlbedoColor;
                mat.AlbedoColor = new Color(c.R, c.G, c.B, _baseAlphas[i] * fade);
            }

            for (int i = 0; i < _fadeShaderMaterials.Count; i++)
            {
                _fadeShaderMaterials[i].SetShaderParameter("u_fade", fade);
            }

            if (_flashLight != null)
            {
                _flashLight.LightEnergy = _baseLightEnergy * fade;
            }

            if (_elapsed >= _duration)
            {
                QueueFree();
            }
        }
    }

    /// <summary>
    /// Static factory spawning visceral, self-cleaning 3D combat VFX for Warrior and Sorcerer abilities.
    /// Safe in both Forward+ GPU mode and <c>--headless</c> verification mode.
    /// </summary>
    public static class CombatVfxFactory
    {
        private static readonly Random Rng = new();

        /// <summary>
        /// True when a hardware/software GPU rendering device is active; false in <c>--headless</c> mode.
        /// </summary>
        public static bool HasGpu => RenderingServer.GetRenderingDevice() != null;

        /// <summary>
        /// Spawns an expanding ground shockwave ring with radial dust/ember burst chunks.
        /// </summary>
        public static void SpawnShockwave(
            Node parent,
            Vector3 worldPosition,
            float maxRadius,
            Color primaryColor,
            Color secondaryColor,
            float duration = 0.45f,
            int burstCount = 14)
        {
            if (!HasGpu)
            {
                return;
            }

            ElementalVfxShaders.EnsureInitialized();
            bool isCold = primaryColor.B >= 0.78f && primaryColor.R <= 0.50f;
            bool isArcane = primaryColor.B >= 0.78f && primaryColor.R > 0.50f;

            TimedVfxNode vfx = new()
            {
                Position = worldPosition + new Vector3(0f, 0.08f, 0f)
            };

            StandardMaterial3D ringMat = new()
            {
                AlbedoColor = new Color(primaryColor.R, primaryColor.G, primaryColor.B, 0.88f),
                EmissionEnabled = true,
                Emission = primaryColor,
                EmissionEnergyMultiplier = 3.2f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(ringMat);

            ShaderMaterial? waveShader = isCold
                ? ElementalVfxShaders.CreateCrystallineFrostMaterial(primaryColor, energy: 3.6f)
                : isArcane
                    ? ElementalVfxShaders.CreateLightningPlasmaMaterial(primaryColor, energy: 5.2f, jitterAmp: 0.03f)
                    : ElementalVfxShaders.CreateVolumetricFireMaterial(secondaryColor, primaryColor, energy: 4.2f);
            Material waveMat = ringMat;
            if (waveShader is not null)
            {
                vfx.TrackFadeShaderMaterial(waveShader);
                waveMat = waveShader;
            }

            MeshInstance3D ring = new()
            {
                Mesh = new TorusMesh
                {
                    InnerRadius = 0.86f,
                    OuterRadius = 1.0f,
                    Rings = 32,
                    RingSegments = 8
                },
                Scale = new Vector3(0.35f, 0.35f, 0.35f),
                MaterialOverride = waveMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            vfx.AddChild(ring);

            StandardMaterial3D flashDiscMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SoftGlowTex);
            flashDiscMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Disabled;
            flashDiscMat.AlbedoColor = new Color(primaryColor.R, primaryColor.G, primaryColor.B, 0.85f);
            vfx.TrackFadeMaterial(flashDiscMat);
            vfx.AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(maxRadius * 1.9f, maxRadius * 1.9f) },
                MaterialOverride = flashDiscMat,
                Rotation = new Vector3(-Mathf.Pi * 0.5f, 0f, 0f),
                Position = new Vector3(0f, 0.04f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            // Radial glowing ground fissure cracks radiating from impact center
            const int crackCount = 8;
            for (int c = 0; c < crackCount; c++)
            {
                float cAng = (c * (Mathf.Tau / crackCount)) + ((float)Rng.NextDouble() * 0.25f);
                float crackLen = maxRadius * (0.58f + (float)Rng.NextDouble() * 0.32f);
                MeshInstance3D fissure = new()
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.11f, 0.04f, crackLen) },
                    MaterialOverride = ringMat,
                    Position = new Vector3(Mathf.Sin(cAng) * crackLen * 0.48f, 0.02f, Mathf.Cos(cAng) * crackLen * 0.48f),
                    Rotation = new Vector3(0f, cAng, 0f)
                };
                vfx.AddChild(fissure);
            }

            StandardMaterial3D burstMat = new()
            {
                AlbedoColor = new Color(secondaryColor.R, secondaryColor.G, secondaryColor.B, 0.90f),
                EmissionEnabled = true,
                Emission = secondaryColor,
                EmissionEnergyMultiplier = 2.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(burstMat);

            int shardCount = Mathf.Clamp(burstCount, 6, 12);
            for (int i = 0; i < shardCount; i++)
            {
                float angle = ((float)i / Mathf.Max(1, shardCount)) * Mathf.Tau + ((float)Rng.NextDouble() * 0.35f);
                float speed = 3.5f + ((float)Rng.NextDouble() * maxRadius * 1.4f);
                Vector3 vel = new(
                    Mathf.Cos(angle) * speed,
                    3.0f + ((float)Rng.NextDouble() * 4.2f),
                    Mathf.Sin(angle) * speed);

                MeshInstance3D chunk = new()
                {
                    Mesh = new PrismMesh { Size = new Vector3(0.16f, 0.30f, 0.16f) },
                    MaterialOverride = burstMat,
                    Position = new Vector3(Mathf.Cos(angle) * 0.35f, 0.1f, Mathf.Sin(angle) * 0.35f),
                    Rotation = new Vector3((float)Rng.NextDouble() * 3f, angle, (float)Rng.NextDouble() * 3f)
                };
                vfx.AddParticle(chunk, vel, 16f);
            }

            // GPU radial streak / crystal burst
            var streakProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = maxRadius * 0.30f,
                EmissionRingInnerRadius = 0.1f,
                Direction = Vector3.Up,
                Spread = 70f,
                InitialVelocityMin = 2.5f + (maxRadius * 0.8f),
                InitialVelocityMax = 5.0f + (maxRadius * 1.9f),
                Gravity = new Vector3(0f, -7.0f, 0f),
                ScaleMin = 0.7f,
                ScaleMax = 1.4f,
                ParticleFlagAlignY = !isCold,
                ColorRamp = isCold ? ElementalVfxShaders.FrostMistRamp : ElementalVfxShaders.LightningSparkRamp,
                ScaleCurve = ElementalVfxShaders.BurstShrinkCurve,
                Color = new Color(primaryColor.R, primaryColor.G, primaryColor.B, 1.0f)
            };
            if (isCold)
            {
                streakProcess.AngularVelocityMin = -160f;
                streakProcess.AngularVelocityMax = 160f;
            }
            StandardMaterial3D streakDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(
                isCold ? ElementalVfxShaders.FrostCrystalTex : ElementalVfxShaders.SparkStreakTex);
            vfx.AddChild(new GpuParticles3D
            {
                Position = new Vector3(0f, 0.15f, 0f),
                Amount = 28,
                Lifetime = 0.46,
                OneShot = true,
                Explosiveness = 0.92f,
                Emitting = true,
                ProcessMaterial = streakProcess,
                DrawPass1 = new QuadMesh { Size = isCold ? new Vector2(0.28f, 0.28f) : new Vector2(0.10f, 0.40f), Material = streakDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            // Expanding billowing dust / mist / ember ring
            var mistProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = maxRadius * 0.55f,
                EmissionRingInnerRadius = maxRadius * 0.2f,
                Direction = Vector3.Up,
                Spread = 45f,
                InitialVelocityMin = 0.8f,
                InitialVelocityMax = 2.6f,
                Gravity = new Vector3(0f, 0.3f, 0f),
                AngularVelocityMin = -70f,
                AngularVelocityMax = 70f,
                ScaleMin = 0.8f,
                ScaleMax = 1.5f,
                ColorRamp = isCold ? ElementalVfxShaders.FrostMistRamp : ElementalVfxShaders.FireSmokeRamp,
                ScaleCurve = ElementalVfxShaders.SmokeExpandCurve,
                Color = new Color(secondaryColor.R, secondaryColor.G, secondaryColor.B, 0.85f)
            };
            StandardMaterial3D mistDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.FlameWispTex);
            vfx.AddChild(new GpuParticles3D
            {
                Position = new Vector3(0f, 0.2f, 0f),
                Amount = 20,
                Lifetime = 0.6,
                OneShot = true,
                Explosiveness = 0.85f,
                Emitting = true,
                ProcessMaterial = mistProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.9f, 0.9f), Material = mistDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            OmniLight3D flash = new()
            {
                LightColor = primaryColor,
                LightEnergy = 3.6f,
                OmniRange = maxRadius * 1.6f,
                Position = new Vector3(0f, 0.9f, 0f)
            };
            vfx.AddChild(flash);

            vfx.Configure(duration, ring, 0.35f, Mathf.Max(1f, maxRadius), null, flash);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns segmented, jagged, glowing cyan 3D lightning bolts chaining sequentially across
        /// <paramref name="chainPoints"/> (<c>caster -&gt; target 1 -&gt; ... -&gt; target N</c>).
        /// </summary>
        public static void SpawnLightningChain(
            Node parent,
            IReadOnlyList<Vector3> chainPoints,
            Color? boltColor = null,
            float duration = 0.26f,
            float jitterAmplitude = 0.34f)
        {
            if (!HasGpu || chainPoints.Count < 2)
            {
                return;
            }

            ElementalVfxShaders.EnsureInitialized();
            Color primary = boltColor ?? new Color(0.32f, 0.94f, 1.0f);
            TimedVfxNode vfx = new();

            ShaderMaterial? plasmaCore = ElementalVfxShaders.CreateLightningPlasmaMaterial(primary, energy: 7.2f, jitterAmp: 0.045f);
            ShaderMaterial? plasmaHalo = ElementalVfxShaders.CreateLightningPlasmaMaterial(new Color(primary.R, primary.G, primary.B, 0.58f), energy: 3.4f, jitterAmp: 0.068f);

            Material beamMat;
            Material haloMat;
            if (plasmaCore is not null && plasmaHalo is not null)
            {
                vfx.TrackFadeShaderMaterial(plasmaCore);
                vfx.TrackFadeShaderMaterial(plasmaHalo);
                beamMat = plasmaCore;
                haloMat = plasmaHalo;
            }
            else
            {
                var stdCore = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.92f, 0.99f, 1.0f, 0.98f),
                    EmissionEnabled = true,
                    Emission = primary,
                    EmissionEnergyMultiplier = 7.5f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                vfx.TrackFadeMaterial(stdCore);
                beamMat = stdCore;
                haloMat = stdCore;
            }

            StandardMaterial3D glowOrbMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SoftGlowTex);
            glowOrbMat.AlbedoColor = new Color(primary.R, primary.G, primary.B, 0.92f);
            glowOrbMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
            vfx.TrackFadeMaterial(glowOrbMat);
            StandardMaterial3D nodeDrawMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SparkStreakTex);

            for (int p = 0; p < chainPoints.Count - 1; p++)
            {
                Vector3 a = chainPoints[p];
                Vector3 b = chainPoints[p + 1];
                float dist = a.DistanceTo(b);
                if (dist < 0.05f)
                {
                    continue;
                }

                int subSegments = Mathf.Clamp((int)(dist * 1.3f), 4, 9);
                Vector3 dir = (b - a).Normalized();
                Vector3 upRef = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
                Vector3 orthoA = dir.Cross(upRef).Normalized();
                Vector3 orthoB = dir.Cross(orthoA).Normalized();

                Vector3 prev = a;
                for (int s = 1; s <= subSegments; s++)
                {
                    float frac = (float)s / subSegments;
                    Vector3 next = a.Lerp(b, frac);
                    if (s < subSegments)
                    {
                        float j1 = ((float)Rng.NextDouble() * 2f - 1f) * jitterAmplitude;
                        float j2 = ((float)Rng.NextDouble() * 2f - 1f) * jitterAmplitude;
                        next += (orthoA * j1) + (orthoB * j2);
                    }

                    AddBeamSegment(vfx, prev, next, 0.048f, beamMat);
                    AddBeamSegment(vfx, prev, next, 0.135f, haloMat);

                    // Forked side-branches sprouting off mid-bolt
                    if (s == (subSegments / 2) || s == (subSegments - 1))
                    {
                        float bLen = 0.8f + ((float)Rng.NextDouble() * 0.8f);
                        float bJ1 = ((float)Rng.NextDouble() * 2f - 1f);
                        float bJ2 = ((float)Rng.NextDouble() * 2f - 1f);
                        Vector3 forkDir = ((dir * 0.45f) + (orthoA * bJ1) + (orthoB * bJ2)).Normalized();
                        Vector3 forkMid = next + (forkDir * (bLen * 0.55f));
                        Vector3 forkTip = forkMid + ((forkDir + (orthoA * 0.35f)).Normalized() * (bLen * 0.5f));
                        AddBeamSegment(vfx, next, forkMid, 0.018f, beamMat);
                        AddBeamSegment(vfx, forkMid, forkTip, 0.012f, beamMat);
                    }

                    prev = next;
                }

                // Secondary crackling lightning filament
                Vector3 prevAlt = a;
                for (int s = 1; s <= subSegments; s++)
                {
                    float frac = (float)s / subSegments;
                    Vector3 nextAlt = a.Lerp(b, frac);
                    if (s < subSegments)
                    {
                        float j1 = ((float)Rng.NextDouble() * 2f - 1f) * jitterAmplitude * 1.45f;
                        float j2 = ((float)Rng.NextDouble() * 2f - 1f) * jitterAmplitude * 1.45f;
                        nextAlt += (orthoA * j1) + (orthoB * j2);
                    }
                    AddBeamSegment(vfx, prevAlt, nextAlt, 0.024f, beamMat);
                    prevAlt = nextAlt;
                }

                // Impact plasma billboard flash + velocity-aligned electric spark streaks on each hit target.
                MeshInstance3D impactOrb = new()
                {
                    Mesh = new QuadMesh { Size = new Vector2(1.05f, 1.05f) },
                    MaterialOverride = glowOrbMat,
                    Position = b,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                vfx.AddChild(impactOrb);

                var nodeSparksMat = new ParticleProcessMaterial
                {
                    EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                    EmissionSphereRadius = 0.16f,
                    Direction = Vector3.Up,
                    Spread = 180f,
                    InitialVelocityMin = 4.2f,
                    InitialVelocityMax = 10.2f,
                    Gravity = new Vector3(0f, -7.5f, 0f),
                    ScaleMin = 0.7f,
                    ScaleMax = 1.45f,
                    ParticleFlagAlignY = true,
                    ColorRamp = ElementalVfxShaders.LightningSparkRamp,
                    ScaleCurve = ElementalVfxShaders.BurstShrinkCurve,
                    Color = new Color(primary.R, primary.G, primary.B, 1.0f)
                };
                vfx.AddChild(new GpuParticles3D
                {
                    Position = b,
                    Amount = 28,
                    Lifetime = 0.30,
                    OneShot = true,
                    Explosiveness = 0.96f,
                    Emitting = true,
                    ProcessMaterial = nodeSparksMat,
                    DrawPass1 = new QuadMesh { Size = new Vector2(0.11f, 0.44f), Material = nodeDrawMat },
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }

            OmniLight3D flash = new()
            {
                LightColor = primary,
                LightEnergy = 4.2f,
                OmniRange = 9.0f,
                Position = chainPoints[Mathf.Min(1, chainPoints.Count - 1)]
            };
            vfx.AddChild(flash);

            vfx.Configure(duration, flashLight: flash);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns intertwined sky-to-ground forked lightning bolts, a blinding flash pillar, electric sparks,
        /// and a cracking shockwave at the strike center.
        /// </summary>
        public static void SpawnLightningStrike(
            Node parent,
            Vector3 groundPosition,
            float skyHeight = 13.5f,
            Color? boltColor = null,
            float duration = 0.28f)
        {
            if (!HasGpu)
            {
                return;
            }

            Color primary = boltColor ?? new Color(0.36f, 0.94f, 1.0f);
            Color secondary = new(0.62f, 0.78f, 1.0f);
            Vector3 skyOriginA = groundPosition + new Vector3(
                ((float)Rng.NextDouble() - 0.5f) * 2.2f,
                skyHeight,
                ((float)Rng.NextDouble() - 0.5f) * 2.2f);
            Vector3 skyOriginB = groundPosition + new Vector3(
                ((float)Rng.NextDouble() - 0.5f) * 3.8f,
                skyHeight * 0.95f,
                ((float)Rng.NextDouble() - 0.5f) * 3.8f);

            SpawnLightningChain(parent, new[] { skyOriginA, groundPosition }, primary, duration, 0.52f);
            SpawnLightningChain(parent, new[] { skyOriginB, groundPosition + new Vector3(0f, 0.35f, 0f) }, secondary, duration * 0.85f, 0.68f);

            // Fast-fading vertical plasma core flash pillar
            TimedVfxNode pillarVfx = new() { Position = groundPosition + new Vector3(0f, skyHeight * 0.45f, 0f) };
            Material? pillarMat = ElementalVfxShaders.CreateLightningPlasmaMaterial(new Color(primary.R, primary.G, primary.B, 0.85f), energy: 6.2f, jitterAmp: 0.08f);
            if (pillarMat is ShaderMaterial pillarShader)
            {
                pillarVfx.TrackFadeShaderMaterial(pillarShader);
            }
            else
            {
                var stdPillar = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.88f, 0.98f, 1.0f, 0.82f),
                    EmissionEnabled = true,
                    Emission = primary,
                    EmissionEnergyMultiplier = 6.5f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                pillarVfx.TrackFadeMaterial(stdPillar);
                pillarMat = stdPillar;
            }
            pillarVfx.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.36f, Height = skyHeight * 0.95f, RadialSegments = 10, Rings = 6 },
                MaterialOverride = pillarMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            pillarVfx.Configure(0.16f);
            parent.AddChild(pillarVfx);

            SpawnLightningImpactBurst(parent, groundPosition + new Vector3(0f, 0.15f, 0f), primary, 1.45f);
            SpawnShockwave(parent, groundPosition, 2.9f, primary, new Color(0.88f, 0.99f, 1.0f), 0.32f, 10);
        }

        /// <summary>
        /// Spawns crackling radial electric arcs, bright light flash, and additive GPU spark particles at an impact point.
        /// </summary>
        public static void SpawnLightningImpactBurst(
            Node parent,
            Vector3 worldPosition,
            Color color,
            float scale = 1.0f)
        {
            if (!HasGpu)
            {
                return;
            }

            ElementalVfxShaders.EnsureInitialized();
            TimedVfxNode vfx = new() { Position = worldPosition };
            Material? arcMat = ElementalVfxShaders.CreateLightningPlasmaMaterial(color, energy: 6.2f, jitterAmp: 0.035f);
            if (arcMat is ShaderMaterial arcShader)
            {
                vfx.TrackFadeShaderMaterial(arcShader);
            }
            else
            {
                var stdArc = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.92f, 0.99f, 1.0f, 0.95f),
                    EmissionEnabled = true,
                    Emission = color,
                    EmissionEnergyMultiplier = 6.0f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                vfx.TrackFadeMaterial(stdArc);
                arcMat = stdArc;
            }

            for (int a = 0; a < 8; a++)
            {
                float yaw = (a * (Mathf.Tau / 8f)) + ((float)Rng.NextDouble() * 0.45f);
                float pitch = 0.15f + ((float)Rng.NextDouble() * 0.78f);
                Vector3 dir = new(Mathf.Cos(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Sin(yaw) * Mathf.Cos(pitch));
                float len = (0.75f + ((float)Rng.NextDouble() * 0.90f)) * scale;
                Vector3 mid = (dir * (len * 0.5f)) + new Vector3(((float)Rng.NextDouble() - 0.5f) * 0.25f, 0.14f, ((float)Rng.NextDouble() - 0.5f) * 0.25f);
                Vector3 tip = dir * len;
                AddBeamSegment(vfx, Vector3.Zero, mid, 0.032f * scale, arcMat);
                AddBeamSegment(vfx, mid, tip, 0.020f * scale, arcMat);
            }

            StandardMaterial3D glowBurstMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SoftGlowTex);
            glowBurstMat.AlbedoColor = new Color(color.R, color.G, color.B, 0.90f);
            glowBurstMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
            vfx.TrackFadeMaterial(glowBurstMat);
            vfx.AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(1.4f * scale, 1.4f * scale) },
                MaterialOverride = glowBurstMat,
                Position = new Vector3(0f, 0.18f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            var sparkProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = 0.18f * scale,
                Direction = Vector3.Up,
                Spread = 165f,
                InitialVelocityMin = 4.5f * scale,
                InitialVelocityMax = 11.0f * scale,
                Gravity = new Vector3(0f, -9.0f, 0f),
                ScaleMin = 0.70f,
                ScaleMax = 1.45f,
                ParticleFlagAlignY = true,
                ColorRamp = ElementalVfxShaders.LightningSparkRamp,
                ScaleCurve = ElementalVfxShaders.BurstShrinkCurve,
                Color = new Color(color.R, color.G, color.B, 1.0f)
            };
            StandardMaterial3D sparkDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SparkStreakTex);
            vfx.AddChild(new GpuParticles3D
            {
                Amount = 34,
                Lifetime = 0.34,
                OneShot = true,
                Explosiveness = 0.96f,
                Emitting = true,
                ProcessMaterial = sparkProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.11f * scale, 0.45f * scale), Material = sparkDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            OmniLight3D flash = new()
            {
                LightColor = color,
                LightEnergy = 3.8f * scale,
                OmniRange = 6.0f * scale,
                Position = new Vector3(0f, 0.35f, 0f)
            };
            vfx.AddChild(flash);

            vfx.Configure(0.30f, flashLight: flash);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns a volumetric fire explosion with additive shockwave ring, molten ground fissures,
        /// central plasma dome, rising flame cones, and a roaring GPU ember/flame burst.
        /// </summary>
        public static void SpawnFireExplosion(
            Node parent,
            Vector3 worldPosition,
            float maxRadius,
            float duration = 0.65f,
            bool withRisingPillars = true)
        {
            if (!HasGpu)
            {
                return;
            }

            ElementalVfxShaders.EnsureInitialized();
            TimedVfxNode vfx = new() { Position = worldPosition + new Vector3(0f, 0.08f, 0f) };
            Color fireGold = new(1.0f, 0.72f, 0.20f);
            Color fireEmber = new(1.0f, 0.34f, 0.08f);

            StandardMaterial3D ringMat = new()
            {
                AlbedoColor = new Color(fireGold.R, fireGold.G, fireGold.B, 0.92f),
                EmissionEnabled = true,
                Emission = fireGold,
                EmissionEnergyMultiplier = 4.8f,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(ringMat);

            MeshInstance3D ring = new()
            {
                Mesh = new TorusMesh { InnerRadius = 0.72f, OuterRadius = 1.0f, Rings = 28, RingSegments = 10 },
                Scale = new Vector3(0.4f, 1f, 0.4f),
                MaterialOverride = ringMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            vfx.AddChild(ring);

            // Molten ground fissure cracks
            for (int c = 0; c < 8; c++)
            {
                float cAng = (c * (Mathf.Tau / 8f)) + ((float)Rng.NextDouble() * 0.22f);
                float crackLen = maxRadius * (0.60f + (float)Rng.NextDouble() * 0.30f);
                vfx.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.14f, 0.05f, crackLen) },
                    MaterialOverride = ringMat,
                    Position = new Vector3(Mathf.Sin(cAng) * crackLen * 0.48f, 0.03f, Mathf.Cos(cAng) * crackLen * 0.48f),
                    Rotation = new Vector3(0f, cAng, 0f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }

            // Central volumetric blazing fireball dome
            Material? coreMat = ElementalVfxShaders.CreateVolumetricFireMaterial(
                new Color(1.0f, 0.95f, 0.64f, 1.0f),
                new Color(1.0f, 0.38f, 0.06f, 0.94f),
                energy: 5.2f);
            if (coreMat is ShaderMaterial coreShader)
            {
                vfx.TrackFadeShaderMaterial(coreShader);
            }
            else
            {
                var stdCore = new StandardMaterial3D
                {
                    AlbedoColor = new Color(1.0f, 0.90f, 0.56f, 0.88f),
                    EmissionEnabled = true,
                    Emission = new Color(1.0f, 0.62f, 0.16f),
                    EmissionEnergyMultiplier = 5.4f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                vfx.TrackFadeMaterial(stdCore);
                coreMat = stdCore;
            }
            MeshInstance3D coreSphere = new()
            {
                Mesh = new SphereMesh { Radius = Mathf.Clamp(maxRadius * 0.28f, 0.7f, 1.9f), Height = Mathf.Clamp(maxRadius * 0.52f, 1.3f, 3.6f), RadialSegments = 16, Rings = 10 },
                MaterialOverride = coreMat,
                Position = new Vector3(0f, 0.45f, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            vfx.AddParticle(coreSphere, new Vector3(0f, 1.6f, 0f), -1.8f);

            // Rising volumetric flame plumes / cones
            Material? plumeMat = ElementalVfxShaders.CreateVolumetricFireMaterial(
                new Color(1.0f, 0.82f, 0.34f, 1.0f),
                new Color(fireEmber.R, fireEmber.G, fireEmber.B, 0.90f),
                energy: 4.4f);
            if (plumeMat is ShaderMaterial plumeShader)
            {
                vfx.TrackFadeShaderMaterial(plumeShader);
            }
            else
            {
                var stdPlume = new StandardMaterial3D
                {
                    AlbedoColor = new Color(1.0f, 0.46f, 0.10f, 0.85f),
                    EmissionEnabled = true,
                    Emission = fireEmber,
                    EmissionEnergyMultiplier = 4.2f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                vfx.TrackFadeMaterial(stdPlume);
                plumeMat = stdPlume;
            }

            if (withRisingPillars)
            {
                for (int p = 0; p < 6; p++)
                {
                    float ang = (p * (Mathf.Tau / 6f)) + ((float)Rng.NextDouble() * 0.35f);
                    float rad = maxRadius * (0.28f + ((float)Rng.NextDouble() * 0.28f));
                    MeshInstance3D plume = new()
                    {
                        Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.56f, Height = 2.2f, RadialSegments = 10, Rings = 5 },
                        MaterialOverride = plumeMat,
                        Position = new Vector3(Mathf.Cos(ang) * rad, 0.75f, Mathf.Sin(ang) * rad),
                        Rotation = new Vector3(((float)Rng.NextDouble() - 0.5f) * 0.35f, ang, ((float)Rng.NextDouble() - 0.5f) * 0.35f),
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                    };
                    vfx.AddParticle(plume, new Vector3(Mathf.Cos(ang) * 1.6f, 3.8f + ((float)Rng.NextDouble() * 2.5f), Mathf.Sin(ang) * 1.6f), -3.5f);
                }
            }

            // 1) Billowing additive flame clouds
            var flameWispProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = maxRadius * 0.38f,
                Direction = Vector3.Up,
                Spread = 70f,
                InitialVelocityMin = 2.2f,
                InitialVelocityMax = 6.2f,
                Gravity = new Vector3(0f, 1.4f, 0f),
                AngularVelocityMin = -90f,
                AngularVelocityMax = 90f,
                ScaleMin = 0.75f,
                ScaleMax = 1.55f,
                ColorRamp = ElementalVfxShaders.FireFlameRamp,
                ScaleCurve = ElementalVfxShaders.SmokeExpandCurve,
                Color = new Color(1.0f, 0.85f, 0.55f, 1.0f)
            };
            StandardMaterial3D flameDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.FlameWispTex);
            vfx.AddChild(new GpuParticles3D
            {
                Amount = 42,
                Lifetime = MathF.Max(0.42f, duration * 0.82f),
                OneShot = true,
                Explosiveness = 0.88f,
                Emitting = true,
                ProcessMaterial = flameWispProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.72f, 0.72f), Material = flameDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            // 2) Velocity-aligned shooting burning embers
            var emberProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = maxRadius * 0.35f,
                Direction = Vector3.Up,
                Spread = 82f,
                InitialVelocityMin = 4.5f,
                InitialVelocityMax = 11.2f,
                Gravity = new Vector3(0f, -6.5f, 0f),
                ScaleMin = 0.70f,
                ScaleMax = 1.50f,
                ParticleFlagAlignY = true,
                ColorRamp = ElementalVfxShaders.FireFlameRamp,
                ScaleCurve = ElementalVfxShaders.BurstShrinkCurve,
                Color = new Color(1.0f, 0.88f, 0.58f, 1.0f)
            };
            StandardMaterial3D emberDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SparkStreakTex);
            vfx.AddChild(new GpuParticles3D
            {
                Amount = 44,
                Lifetime = MathF.Max(0.45f, duration * 0.95f),
                OneShot = true,
                Explosiveness = 0.92f,
                Emitting = true,
                ProcessMaterial = emberProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.10f, 0.38f), Material = emberDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            // 3) Billowing dark soot/ash smoke rising above the fireball
            var smokeProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = maxRadius * 0.32f,
                Direction = Vector3.Up,
                Spread = 52f,
                InitialVelocityMin = 1.6f,
                InitialVelocityMax = 3.8f,
                Gravity = new Vector3(0f, 1.1f, 0f),
                AngularVelocityMin = -45f,
                AngularVelocityMax = 45f,
                ScaleMin = 0.85f,
                ScaleMax = 1.50f,
                ColorRamp = ElementalVfxShaders.FireSmokeRamp,
                ScaleCurve = ElementalVfxShaders.SmokeExpandCurve,
                Color = Color.Color8(255, 255, 255, 255)
            };
            StandardMaterial3D smokeDraw = ElementalVfxShaders.CreateAlphaSmokeMaterial(ElementalVfxShaders.FlameWispTex);
            vfx.AddChild(new GpuParticles3D
            {
                Position = new Vector3(0f, 0.35f, 0f),
                Amount = 22,
                Lifetime = MathF.Max(0.58f, duration * 1.15f),
                OneShot = true,
                Explosiveness = 0.82f,
                Emitting = true,
                ProcessMaterial = smokeProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(1.05f, 1.05f), Material = smokeDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            OmniLight3D flash = new()
            {
                LightColor = new Color(1.0f, 0.54f, 0.14f),
                LightEnergy = 5.2f,
                OmniRange = maxRadius * 2.1f,
                Position = new Vector3(0f, 1.3f, 0f)
            };
            vfx.AddChild(flash);

            vfx.Configure(duration, ring, 0.40f, Mathf.Max(1.2f, maxRadius), null, flash);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns flying crystalline ice shards, mist particles, and cold glow flash (used for Frost-Mist &amp; Permafrost).
        /// </summary>
        public static void SpawnFrostShardBurst(
            Node parent,
            Vector3 worldPosition,
            float radius = 3.5f)
        {
            if (!HasGpu)
            {
                return;
            }

            ElementalVfxShaders.EnsureInitialized();
            TimedVfxNode vfx = new() { Position = worldPosition + new Vector3(0f, 0.45f, 0f) };
            Material? shardMat = ElementalVfxShaders.CreateCrystallineFrostMaterial(new Color(0.46f, 0.92f, 1.0f, 0.92f), energy: 3.8f);
            if (shardMat is ShaderMaterial shardShader)
            {
                vfx.TrackFadeShaderMaterial(shardShader);
            }
            else
            {
                var stdShard = new StandardMaterial3D
                {
                    AlbedoColor = new Color(0.76f, 0.96f, 1.0f, 0.90f),
                    EmissionEnabled = true,
                    Emission = new Color(0.38f, 0.92f, 1.0f),
                    EmissionEnergyMultiplier = 3.4f,
                    BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                };
                vfx.TrackFadeMaterial(stdShard);
                shardMat = stdShard;
            }

            for (int i = 0; i < 12; i++)
            {
                float ang = (i * (Mathf.Tau / 12f)) + ((float)Rng.NextDouble() * 0.25f);
                float spd = 3.8f + ((float)Rng.NextDouble() * radius * 1.15f);
                MeshInstance3D crystal = new()
                {
                    Mesh = new PrismMesh { Size = new Vector3(0.18f, 0.46f, 0.18f) },
                    MaterialOverride = shardMat,
                    Rotation = new Vector3(0.6f, ang, 0.4f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                vfx.AddParticle(crystal, new Vector3(Mathf.Cos(ang) * spd, 2.2f + ((float)Rng.NextDouble() * 2.5f), Mathf.Sin(ang) * spd), 11f);
            }

            // 1) Glittering ice crystal bursts
            var crystalProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = radius * 0.45f,
                EmissionRingInnerRadius = 0.2f,
                Direction = Vector3.Up,
                Spread = 125f,
                InitialVelocityMin = 2.4f,
                InitialVelocityMax = 6.2f,
                Gravity = new Vector3(0f, -2.8f, 0f),
                AngularVelocityMin = -160f,
                AngularVelocityMax = 160f,
                ScaleMin = 0.70f,
                ScaleMax = 1.45f,
                ColorRamp = ElementalVfxShaders.FrostMistRamp,
                Color = new Color(0.88f, 0.98f, 1.0f, 1.0f)
            };
            StandardMaterial3D crystalDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.FrostCrystalTex);
            vfx.AddChild(new GpuParticles3D
            {
                Amount = 36,
                Lifetime = 0.46,
                OneShot = true,
                Explosiveness = 0.90f,
                Emitting = true,
                ProcessMaterial = crystalProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.28f, 0.28f), Material = crystalDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            // 2) Freezing billowing frost mist
            var mistProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = radius * 0.48f,
                EmissionRingInnerRadius = 0.15f,
                Direction = Vector3.Up,
                Spread = 100f,
                InitialVelocityMin = 1.2f,
                InitialVelocityMax = 3.2f,
                Gravity = new Vector3(0f, -0.4f, 0f),
                AngularVelocityMin = -60f,
                AngularVelocityMax = 60f,
                ScaleMin = 0.75f,
                ScaleMax = 1.45f,
                ColorRamp = ElementalVfxShaders.FrostMistRamp,
                ScaleCurve = ElementalVfxShaders.SmokeExpandCurve,
                Color = new Color(0.75f, 0.94f, 1.0f, 0.90f)
            };
            StandardMaterial3D mistDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.FlameWispTex);
            vfx.AddChild(new GpuParticles3D
            {
                Amount = 22,
                Lifetime = 0.56,
                OneShot = true,
                Explosiveness = 0.84f,
                Emitting = true,
                ProcessMaterial = mistProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.76f, 0.76f), Material = mistDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            OmniLight3D flash = new()
            {
                LightColor = new Color(0.45f, 0.92f, 1.0f),
                LightEnergy = 3.2f,
                OmniRange = radius * 1.8f,
                Position = new Vector3(0f, 0.6f, 0f)
            };
            vfx.AddChild(flash);

            vfx.Configure(0.45f, flashLight: flash);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns a light snow-kick puff at a monster's or mount's running footfall.
        /// </summary>
        public static void SpawnStepPuff(
            Node parent,
            Vector3 groundPosition,
            float scale = 1.0f)
        {
            if (!HasGpu)
            {
                return;
            }

            TimedVfxNode vfx = new() { Position = groundPosition };
            StandardMaterial3D snowMat = new()
            {
                AlbedoColor = new Color(0.88f, 0.93f, 0.98f, 0.48f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(snowMat);

            for (int i = 0; i < 3; i++)
            {
                float ang = (float)(Rng.NextDouble() * Mathf.Tau);
                float spd = (0.7f + (float)Rng.NextDouble() * 0.9f) * scale;
                MeshInstance3D puff = new()
                {
                    Mesh = new SphereMesh { Radius = 0.11f * scale, Height = 0.20f * scale, RadialSegments = 6, Rings = 4 },
                    MaterialOverride = snowMat,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                };
                vfx.AddParticle(puff, new Vector3(Mathf.Cos(ang) * spd, (0.9f + (float)Rng.NextDouble() * 0.7f) * scale, Mathf.Sin(ang) * spd), 3.5f);
            }

            vfx.Configure(0.28f);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns a small radial spark/ember burst at an impact point.
        /// </summary>
        public static void SpawnImpactBurst(
            Node parent,
            Vector3 worldPosition,
            Color color,
            int count = 8,
            float duration = 0.26f)
        {
            if (!HasGpu)
            {
                return;
            }

            ElementalVfxShaders.EnsureInitialized();
            TimedVfxNode vfx = new() { Position = worldPosition };

            StandardMaterial3D flashMat = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SoftGlowTex);
            flashMat.AlbedoColor = new Color(color.R, color.G, color.B, 0.85f);
            flashMat.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
            vfx.TrackFadeMaterial(flashMat);
            vfx.AddChild(new MeshInstance3D
            {
                Mesh = new QuadMesh { Size = new Vector2(1.1f, 1.1f) },
                MaterialOverride = flashMat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            var burstProcess = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
                EmissionSphereRadius = 0.12f,
                Direction = Vector3.Up,
                Spread = 150f,
                InitialVelocityMin = 3.0f,
                InitialVelocityMax = 8.5f,
                Gravity = new Vector3(0f, -8.0f, 0f),
                ScaleMin = 0.7f,
                ScaleMax = 1.4f,
                ParticleFlagAlignY = true,
                ColorRamp = ElementalVfxShaders.LightningSparkRamp,
                ScaleCurve = ElementalVfxShaders.BurstShrinkCurve,
                Color = new Color(color.R, color.G, color.B, 1.0f)
            };
            StandardMaterial3D burstDraw = ElementalVfxShaders.CreateAdditiveSpriteMaterial(ElementalVfxShaders.SparkStreakTex);
            vfx.AddChild(new GpuParticles3D
            {
                Amount = Mathf.Clamp(count * 2, 14, 32),
                Lifetime = 0.30,
                OneShot = true,
                Explosiveness = 0.95f,
                Emitting = true,
                ProcessMaterial = burstProcess,
                DrawPass1 = new QuadMesh { Size = new Vector2(0.09f, 0.36f), Material = burstDraw },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });

            vfx.Configure(duration);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns a sweeping melee cleave slash arc in front of the Warrior.
        /// </summary>
        public static void SpawnMeleeCleaveArc(
            Node parent,
            Vector3 origin,
            Vector3 forwardFlat,
            float radius,
            float arcRadians,
            Color slashColor,
            float duration = 0.22f)
        {
            if (!HasGpu)
            {
                return;
            }

            Vector3 dir = forwardFlat.LengthSquared() > 0.0001f ? forwardFlat.Normalized() : Vector3.Forward;
            float baseYaw = Mathf.Atan2(dir.X, dir.Z);

            TimedVfxNode vfx = new() { Position = origin + new Vector3(0f, 1.05f, 0f) };
            StandardMaterial3D mat = new()
            {
                AlbedoColor = new Color(1.0f, 1.0f, 1.0f, 0.90f),
                VertexColorUseAsAlbedo = true,
                EmissionEnabled = true,
                Emission = slashColor,
                EmissionEnergyMultiplier = 3.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(mat);

            // Smooth crescent blade-wave ribbon mesh (replacing blocky segments!)
            const int arcSteps = 18;
            float halfArc = arcRadians * 0.5f;
            float outerR = radius * 0.92f;
            float innerR = radius * 0.48f;

            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.TriangleStrip);
            for (int i = 0; i <= arcSteps; i++)
            {
                float frac = i / (float)arcSteps;
                float edgeTaper = Mathf.Sin(frac * Mathf.Pi);
                float angle = baseYaw + Mathf.Lerp(-halfArc, halfArc, frac);
                float curInner = Mathf.Lerp(outerR - 0.06f, innerR, edgeTaper);

                Vector3 outerPt = new(Mathf.Sin(angle) * outerR, (frac - 0.5f) * 0.14f, Mathf.Cos(angle) * outerR);
                Vector3 innerPt = new(Mathf.Sin(angle) * curInner, (frac - 0.5f) * 0.10f, Mathf.Cos(angle) * curInner);

                st.SetColor(new Color(1.0f, 0.96f, 0.84f, 0.95f * edgeTaper));
                st.AddVertex(outerPt);
                st.SetColor(new Color(slashColor.R, slashColor.G, slashColor.B, 0.18f * edgeTaper));
                st.AddVertex(innerPt);
            }

            MeshInstance3D ribbon = new()
            {
                Mesh = st.Commit(),
                MaterialOverride = mat
            };
            vfx.AddChild(ribbon);

            vfx.Configure(duration);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns expanding glowing aura rings around an actor or location (e.g. Wrath of Kaleva, Permafrost Barrier).
        /// </summary>
        public static void SpawnAuraPulse(
            Node parent,
            Node3D? followTarget,
            Vector3 fallbackPosition,
            float radius,
            Color auraColor,
            float duration = 0.85f,
            int ringCount = 2)
        {
            if (!HasGpu)
            {
                return;
            }

            Vector3 startPos = followTarget != null && GodotObject.IsInstanceValid(followTarget)
                ? followTarget.GlobalPosition + new Vector3(0f, 0.15f, 0f)
                : fallbackPosition + new Vector3(0f, 0.15f, 0f);

            TimedVfxNode vfx = new() { Position = startPos };
            StandardMaterial3D mat = new()
            {
                AlbedoColor = new Color(auraColor.R, auraColor.G, auraColor.B, 0.78f),
                EmissionEnabled = true,
                Emission = auraColor,
                EmissionEnergyMultiplier = 3.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(mat);

            MeshInstance3D? primaryRing = null;
            for (int i = 0; i < Mathf.Max(1, ringCount); i++)
            {
                MeshInstance3D ring = new()
                {
                    Mesh = new TorusMesh
                    {
                        InnerRadius = 0.78f,
                        OuterRadius = 1.0f,
                        Rings = 22,
                        RingSegments = 8
                    },
                    Position = new Vector3(0f, 0.25f + (i * 0.55f), 0f),
                    MaterialOverride = mat
                };
                vfx.AddChild(ring);
                primaryRing ??= ring;
            }

            OmniLight3D light = new()
            {
                LightColor = auraColor,
                LightEnergy = 2.8f,
                OmniRange = radius * 1.5f,
                Position = new Vector3(0f, 1.1f, 0f)
            };
            vfx.AddChild(light);

            vfx.Configure(duration, primaryRing, 0.55f, Mathf.Max(1.0f, radius), followTarget, light);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns a fast glowing <see cref="SparkProjectile3D"/> into the scene tree.
        /// Always active in both GPU and <c>--headless</c> modes so gameplay hit logic runs deterministically.
        /// </summary>
        public static SparkProjectile3D SpawnSparkProjectile(
            Node parent,
            Vector3 startPosition,
            Vector3 direction,
            float speed,
            float maxRange,
            DamageInfo damage,
            Action<IDamageable, Vector3>? onHitCallback = null)
        {
            SparkProjectile3D projectile = new();
            parent.AddChild(projectile);
            projectile.Initialize(startPosition, direction, speed, maxRange, damage, onHitCallback);
            return projectile;
        }

        /// <summary>
        /// Spawns a pulsing <see cref="BlizzardZone3D"/> into the scene tree.
        /// Always active in both GPU and <c>--headless</c> modes so AoE damage pulses run deterministically.
        /// </summary>
        public static BlizzardZone3D SpawnBlizzardZone(
            Node parent,
            Vector3 centerPosition,
            float radius,
            float duration,
            float tickInterval,
            Func<DamageInfo> createTickDamage)
        {
            BlizzardZone3D zone = new();
            parent.AddChild(zone);
            zone.Initialize(centerPosition, radius, duration, tickInterval, createTickDamage);
            return zone;
        }

        private static void AddBeamSegment(
            Node parent,
            Vector3 start,
            Vector3 end,
            float radius,
            Material material)
        {
            Vector3 diff = end - start;
            float length = diff.Length();
            if (length <= 0.001f)
            {
                return;
            }

            MeshInstance3D seg = new()
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = radius,
                    BottomRadius = radius,
                    Height = length,
                    RadialSegments = 8,
                    Rings = 5
                },
                MaterialOverride = material
            };

            Vector3 midpoint = (start + end) * 0.5f;
            Vector3 upDir = diff / length;
            Vector3 forwardRef = Mathf.Abs(upDir.Dot(Vector3.Forward)) > 0.92f
                ? Vector3.Right
                : Vector3.Forward;
            Vector3 right = upDir.Cross(forwardRef).Normalized();
            Vector3 forward = right.Cross(upDir).Normalized();

            seg.Transform = new Transform3D(new Basis(right, upDir, forward), midpoint);
            parent.AddChild(seg);
        }
    }
}
