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
                    CombatVfxFactory.SpawnImpactBurst(parent, hitPoint, new Color(0.32f, 0.92f, 1.0f), 8, 0.25f);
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
                        CombatVfxFactory.SpawnImpactBurst(parent, worldHitPos, new Color(0.32f, 0.92f, 1.0f), 6, 0.22f);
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
            StandardMaterial3D coreMat = new()
            {
                AlbedoColor = new Color(0.78f, 0.98f, 1.0f),
                EmissionEnabled = true,
                Emission = new Color(0.28f, 0.90f, 1.0f),
                EmissionEnergyMultiplier = 4.2f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };

            MeshInstance3D coreMesh = new()
            {
                Mesh = new SphereMesh
                {
                    Radius = 0.16f,
                    Height = 0.32f,
                    RadialSegments = 10,
                    Rings = 6
                },
                MaterialOverride = coreMat
            };
            AddChild(coreMesh);

            StandardMaterial3D trailMat = new()
            {
                AlbedoColor = new Color(0.25f, 0.85f, 1.0f, 0.72f),
                EmissionEnabled = true,
                Emission = new Color(0.20f, 0.80f, 1.0f),
                EmissionEnergyMultiplier = 2.6f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };

            Vector3 tailUp = _direction;
            Vector3 refVec = Mathf.Abs(tailUp.Dot(Vector3.Up)) > 0.92f ? Vector3.Right : Vector3.Up;
            Vector3 tailRight = tailUp.Cross(refVec).Normalized();
            Vector3 tailForward = tailRight.Cross(tailUp).Normalized();

            MeshInstance3D tail = new()
            {
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.03f,
                    BottomRadius = 0.12f,
                    Height = 0.75f,
                    RadialSegments = 8
                },
                MaterialOverride = trailMat,
                Transform = new Transform3D(new Basis(tailRight, tailUp, tailForward), -_direction * 0.35f)
            };
            AddChild(tail);

            OmniLight3D glow = new()
            {
                LightColor = new Color(0.35f, 0.92f, 1.0f),
                LightEnergy = 2.2f,
                OmniRange = 4.5f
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

            StandardMaterial3D shardMat = new()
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
                    Mesh = new PrismMesh { Size = new Vector3(0.14f, 0.45f, 0.14f) },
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

            // Swirling GPU snow-vortex particles inside the Blizzard storm
            var vortexMat = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring,
                EmissionRingAxis = Vector3.Up,
                EmissionRingRadius = _radius * 0.82f,
                EmissionRingInnerRadius = _radius * 0.18f,
                EmissionRingHeight = 3.2f,
                Direction = new Vector3(0.4f, -0.6f, 0.4f),
                Spread = 35f,
                InitialVelocityMin = 2.0f,
                InitialVelocityMax = 4.2f,
                TangentialAccelMin = 3.5f,
                TangentialAccelMax = 6.5f,
                Gravity = new Vector3(0f, -1.8f, 0f),
                ScaleMin = 0.5f,
                ScaleMax = 1.2f,
                Color = new Color(0.75f, 0.94f, 1.0f, 0.72f)
            };
            var vortexDraw = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
                BillboardKeepScale = true
            };
            AddChild(new GpuParticles3D
            {
                Name = "BlizzardSnowVortex",
                Position = new Vector3(0f, 1.8f, 0f),
                Amount = 36,
                Lifetime = 0.9,
                ProcessMaterial = vortexMat,
                DrawPass1 = new SphereMesh { Radius = 0.08f, Height = 0.16f, RadialSegments = 6, Rings = 3, Material = vortexDraw },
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

            MeshInstance3D ring = new()
            {
                Mesh = new TorusMesh
                {
                    InnerRadius = 0.76f,
                    OuterRadius = 1.0f,
                    Rings = 28,
                    RingSegments = 10
                },
                Scale = new Vector3(0.35f, 1f, 0.35f),
                MaterialOverride = ringMat
            };
            vfx.AddChild(ring);
            vfx.TrackFadeMaterial(ringMat);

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

            for (int i = 0; i < burstCount; i++)
            {
                float angle = ((float)i / Mathf.Max(1, burstCount)) * Mathf.Tau + ((float)Rng.NextDouble() * 0.35f);
                float speed = 3.5f + ((float)Rng.NextDouble() * maxRadius * 1.4f);
                Vector3 vel = new(
                    Mathf.Cos(angle) * speed,
                    3.0f + ((float)Rng.NextDouble() * 4.2f),
                    Mathf.Sin(angle) * speed);

                MeshInstance3D chunk = new()
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.20f, 0.20f, 0.20f) },
                    MaterialOverride = burstMat,
                    Position = new Vector3(Mathf.Cos(angle) * 0.35f, 0.1f, Mathf.Sin(angle) * 0.35f),
                    Rotation = new Vector3((float)Rng.NextDouble() * 3f, angle, (float)Rng.NextDouble() * 3f)
                };
                vfx.AddParticle(chunk, vel, 16f);
            }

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

            Color primary = boltColor ?? new Color(0.32f, 0.94f, 1.0f);
            TimedVfxNode vfx = new();

            StandardMaterial3D beamMat = new()
            {
                AlbedoColor = new Color(0.88f, 0.99f, 1.0f, 0.96f),
                EmissionEnabled = true,
                Emission = primary,
                EmissionEnergyMultiplier = 5.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(beamMat);

            StandardMaterial3D haloMat = new()
            {
                AlbedoColor = new Color(primary.R, primary.G, primary.B, 0.45f),
                EmissionEnabled = true,
                Emission = primary,
                EmissionEnergyMultiplier = 2.8f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(haloMat);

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

                    AddBeamSegment(vfx, prev, next, 0.042f, beamMat);
                    AddBeamSegment(vfx, prev, next, 0.11f, haloMat);
                    prev = next;
                }

                // Secondary crackling lightning filament + forked spark branch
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
                    AddBeamSegment(vfx, prevAlt, nextAlt, 0.020f, beamMat);
                    prevAlt = nextAlt;
                }

                // Impact node orb on each hit target.
                MeshInstance3D impactOrb = new()
                {
                    Mesh = new SphereMesh { Radius = 0.24f, Height = 0.48f, RadialSegments = 8, Rings = 6 },
                    MaterialOverride = beamMat,
                    Position = b
                };
                vfx.AddChild(impactOrb);
            }

            OmniLight3D flash = new()
            {
                LightColor = primary,
                LightEnergy = 3.2f,
                OmniRange = 7.5f,
                Position = chainPoints[Mathf.Min(1, chainPoints.Count - 1)]
            };
            vfx.AddChild(flash);

            vfx.Configure(duration, flashLight: flash);
            parent.AddChild(vfx);
        }

        /// <summary>
        /// Spawns a sky-to-ground lightning strike bolt plus a crackling impact shockwave.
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
            Vector3 skyOrigin = groundPosition + new Vector3(
                ((float)Rng.NextDouble() - 0.5f) * 2.2f,
                skyHeight,
                ((float)Rng.NextDouble() - 0.5f) * 2.2f);

            SpawnLightningChain(parent, new[] { skyOrigin, groundPosition }, primary, duration, 0.48f);
            SpawnShockwave(parent, groundPosition, 2.6f, primary, new Color(0.85f, 0.98f, 1.0f), 0.30f, 8);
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

            TimedVfxNode vfx = new() { Position = worldPosition };
            StandardMaterial3D mat = new()
            {
                AlbedoColor = new Color(color.R, color.G, color.B, 0.95f),
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 3.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            vfx.TrackFadeMaterial(mat);

            for (int i = 0; i < count; i++)
            {
                Vector3 vel = new(
                    ((float)Rng.NextDouble() - 0.5f) * 7.5f,
                    1.5f + ((float)Rng.NextDouble() * 4.0f),
                    ((float)Rng.NextDouble() - 0.5f) * 7.5f);

                MeshInstance3D spark = new()
                {
                    Mesh = new SphereMesh { Radius = 0.08f, Height = 0.16f, RadialSegments = 6, Rings = 4 },
                    MaterialOverride = mat
                };
                vfx.AddParticle(spark, vel, 14f);
            }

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
            StandardMaterial3D material)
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
                    RadialSegments = 6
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
