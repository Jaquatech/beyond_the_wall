using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Gameplay.Enemies;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Isolated seeded <c>220m × 220m</c> 3D pocket dungeon island generated at <c>(2400, *, -2400)</c>
/// for Town Elder Challenge Rift portals. Contains its own Jolt trimesh heightfield, biome scenery,
/// local <c>24 × 24</c> Fog-of-War &amp; minimap texture, randomized current-biome monster packs,
/// and a single Yellow Rare Boss guarding the victory hoard and return portal.
/// </summary>
public partial class ChallengeDungeonArena3D : Node3D
{
    public const float ArenaCenterX = 2400f;
    public const float ArenaCenterZ = -2400f;
    public const float ArenaHalfExtent = 110f; // 220m x 220m island: X in [2290..2510], Z in [-2510..-2290]
    public const float PlayableRadius = 88f;
    public const int FogGridSize = 24;

    private readonly List<EnemyAgent3D> _spawnedEnemies = new();
    private readonly List<Node3D> _extraNodes = new();
    private readonly bool[,] _fogGrid = new bool[FogGridSize, FogGridSize];

    private EnemyAgent3D? _rareBoss;
    private RunicCache3D? _victoryCache;
    private Node3D? _exitPortalNode;
    private ImageTexture? _minimapTexture;
    private Image? _fogImage;
    private ImageTexture? _fogTexture;
    private bool _fogDirty = true;

    public ChallengeDungeonPlan Plan { get; private set; } = null!;
    public Vector3 EntranceSpawnWorldPosition { get; private set; }
    public Vector3 BossSanctumWorldPosition { get; private set; }
    public Vector3 ExitPortalWorldPosition { get; private set; }
    public bool[,] FogGrid => _fogGrid;
    public bool IsBossAlive => _rareBoss is not null && IsInstanceValid(_rareBoss) && _rareBoss.IsAlive;

    public int AliveMobCount
    {
        get
        {
            int count = 0;
            foreach (EnemyAgent3D e in _spawnedEnemies)
            {
                if (IsInstanceValid(e) && e.IsAlive && !e.HasMeta("challenge_dungeon_boss"))
                {
                    count++;
                }
            }
            return count;
        }
    }

    public static ChallengeDungeonArena3D Create(ChallengeDungeonPlan plan)
    {
        return new ChallengeDungeonArena3D
        {
            Name = $"ChallengeDungeonArena_{plan.Seed}",
            Plan = plan
        };
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        EntranceSpawnWorldPosition = new Vector3(
            ArenaCenterX,
            SampleHeight(ArenaCenterX, ArenaCenterZ + 76f) + 0.25f,
            ArenaCenterZ + 76f);
        BossSanctumWorldPosition = new Vector3(
            ArenaCenterX,
            SampleHeight(ArenaCenterX, ArenaCenterZ - 70f),
            ArenaCenterZ - 70f);
        ExitPortalWorldPosition = new Vector3(
            ArenaCenterX,
            SampleHeight(ArenaCenterX, ArenaCenterZ - 60f),
            ArenaCenterZ - 60f);

        BuildTerrainAndCollider();
        BuildBiomeScenery();
        SpawnDungeonEnemies();
        RevealFogAt(EntranceSpawnWorldPosition);
    }

    /// <summary>
    /// Deterministic seeded heightfield for the pocket challenge map.
    /// </summary>
    public float SampleHeight(float worldX, float worldZ)
    {
        float lx = worldX - ArenaCenterX;
        float lz = worldZ - ArenaCenterZ;
        float dist = MathF.Sqrt(lx * lx + lz * lz);

        float phaseA = (Plan.Seed % 97) * 0.065f;
        float phaseB = ((Plan.Seed / 97) % 89) * 0.072f;
        float swells =
            MathF.Sin(lx * 0.045f + phaseA) * MathF.Cos(lz * 0.042f - phaseB) * 2.1f +
            MathF.Cos((lx + lz) * 0.075f - phaseA) * 0.85f;

        float baseH = Plan.Biome switch
        {
            ChallengeBiomeKind.FrozenTarnBasin => 0.4f + swells * 0.65f,
            ChallengeBiomeKind.MustanevaBlightFen => 0.8f + swells * 0.55f,
            ChallengeBiomeKind.RoutamuuriFrostSanctum => 4.2f + swells * 0.90f,
            _ => 2.2f + swells * 0.85f
        };

        // Flatten Southern Entry Clearing (0, +76)
        float entryDist = new Vector2(lx, lz - 76f).Length();
        if (entryDist < 22f)
        {
            float flatFactor = 1.0f - SmoothStep(10f, 22f, entryDist);
            baseH = Mathf.Lerp(baseH, 2.0f, flatFactor);
        }

        // Flatten Northern Boss Sanctum (0, -70)
        float bossDist = new Vector2(lx, lz + 70f).Length();
        if (bossDist < 24f)
        {
            float flatFactor = 1.0f - SmoothStep(12f, 24f, bossDist);
            baseH = Mathf.Lerp(baseH, 3.2f, flatFactor);
        }

        // Steep enclosing perimeter cliffs so hero never falls off the pocket world
        if (dist > 82f)
        {
            float rimT = SmoothStep(82f, 102f, dist);
            baseH += rimT * (16.0f + MathF.Sin(MathF.Atan2(lz, lx) * 9f + phaseA) * 2.5f);
        }

        return Mathf.Clamp(baseH, -1.0f, 26.0f);
    }

    public bool IsInsideBounds(Vector3 worldPos)
    {
        return MathF.Abs(worldPos.X - ArenaCenterX) <= ArenaHalfExtent
            && MathF.Abs(worldPos.Z - ArenaCenterZ) <= ArenaHalfExtent;
    }

    public Vector2 WorldToNormalized(Vector3 worldPos)
    {
        float u = Mathf.Clamp(((worldPos.X - (ArenaCenterX - ArenaHalfExtent)) / (ArenaHalfExtent * 2f)), 0f, 1f);
        float v = Mathf.Clamp(((worldPos.Z - (ArenaCenterZ - ArenaHalfExtent)) / (ArenaHalfExtent * 2f)), 0f, 1f);
        return new Vector2(u, v);
    }

    public bool RevealFogAt(Vector3 worldPos)
    {
        Vector2 uv = WorldToNormalized(worldPos);
        int centerCol = Mathf.Clamp(Mathf.FloorToInt(uv.X * FogGridSize), 0, FogGridSize - 1);
        int centerRow = Mathf.Clamp(Mathf.FloorToInt(uv.Y * FogGridSize), 0, FogGridSize - 1);
        const int radiusCells = 3;

        bool newlyRevealed = false;
        for (int dz = -radiusCells; dz <= radiusCells; dz++)
        {
            for (int dx = -radiusCells; dx <= radiusCells; dx++)
            {
                if ((dx * dx + dz * dz) > (radiusCells * radiusCells + 1))
                {
                    continue;
                }
                int c = centerCol + dx;
                int r = centerRow + dz;
                if (c >= 0 && c < FogGridSize && r >= 0 && r < FogGridSize && !_fogGrid[c, r])
                {
                    _fogGrid[c, r] = true;
                    newlyRevealed = true;
                }
            }
        }

        if (newlyRevealed)
        {
            _fogDirty = true;
        }
        return newlyRevealed;
    }

    public ImageTexture? GetOrBuildMinimapTexture()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        if (_minimapTexture is not null)
        {
            return _minimapTexture;
        }

        const int texSize = 128;
        Image img = Image.CreateEmpty(texSize, texSize, useMipmaps: false, Image.Format.Rgba8);
        for (int py = 0; py < texSize; py++)
        {
            float wz = (ArenaCenterZ - ArenaHalfExtent) + ((py + 0.5f) / texSize) * (ArenaHalfExtent * 2f);
            for (int px = 0; px < texSize; px++)
            {
                float wx = (ArenaCenterX - ArenaHalfExtent) + ((px + 0.5f) / texSize) * (ArenaHalfExtent * 2f);
                float h = SampleHeight(wx, wz);
                float hR = SampleHeight(wx + 2.5f, wz);
                float hD = SampleHeight(wx, wz + 2.5f);
                float shade = Mathf.Clamp(0.86f + (hR - h) * -0.10f + (hD - h) * -0.08f, 0.52f, 1.24f);

                Color baseCol = SampleBiomeColor(wx, wz, h) * shade;
                baseCol.A = 1f;
                img.SetPixel(px, py, baseCol);
            }
        }

        _minimapTexture = ImageTexture.CreateFromImage(img);
        return _minimapTexture;
    }

    public ImageTexture? GetOrUpdateFogTexture()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        if (_fogImage is null)
        {
            _fogImage = Image.CreateEmpty(FogGridSize, FogGridSize, useMipmaps: false, Image.Format.Rgba8);
            _fogDirty = true;
        }

        if (_fogDirty)
        {
            for (int r = 0; r < FogGridSize; r++)
            {
                for (int c = 0; c < FogGridSize; c++)
                {
                    Color col = _fogGrid[c, r]
                        ? new Color(0f, 0f, 0f, 0f)
                        : new Color(0.03f, 0.04f, 0.06f, 0.90f);
                    _fogImage.SetPixel(c, r, col);
                }
            }
            if (_fogTexture is null)
            {
                _fogTexture = ImageTexture.CreateFromImage(_fogImage);
            }
            else
            {
                _fogTexture.Update(_fogImage);
            }
            _fogDirty = false;
        }

        return _fogTexture;
    }

    /// <summary>
    /// Spawns the dungeon's golden hoard chest and return portal back to Rovakylä once the Yellow Boss falls.
    /// </summary>
    public void SpawnVictoryExitAndChest()
    {
        if (_victoryCache is null)
        {
            Vector3 chestPos = BossSanctumWorldPosition + new Vector3(-3.8f, 0f, 1.5f);
            chestPos.Y = SampleHeight(chestPos.X, chestPos.Z);
            _victoryCache = RunicCache3D.Create(
                $"challenge_hoard_{Plan.Seed}_{Plan.AreaLevel}",
                $"{Plan.DungeonTitle} Boss Hoard",
                Plan.AreaLevel + 1,
                chestPos,
                yaw: 0.35f,
                isMasteryChest: true);
            AddChild(_victoryCache);
            _extraNodes.Add(_victoryCache);
        }

        if (_exitPortalNode is not null || RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        Node3D portal = new()
        {
            Name = "ChallengeVictoryReturnPortal",
            Position = ExitPortalWorldPosition
        };
        AddChild(portal);
        _exitPortalNode = portal;
        _extraNodes.Add(portal);

        var goldRuneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.84f, 0.28f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.78f, 0.20f),
            EmissionEnergyMultiplier = 3.0f
        };
        portal.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 2.0f, BottomRadius = 2.25f, Height = 0.45f, RadialSegments = 16 },
            MaterialOverride = NordicPbrLibrary.BlackRoutamuuriStone,
            Position = new Vector3(0f, 0.15f, 0f)
        });
        portal.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 1.1f, OuterRadius = 1.32f, Rings = 20, RingSegments = 8 },
            MaterialOverride = goldRuneMat,
            Position = new Vector3(0f, 1.85f, 0f),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f)
        });
        portal.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.82f, 0.30f),
            LightEnergy = 2.8f,
            OmniRange = 11.0f,
            Position = new Vector3(0f, 1.9f, 0.3f)
        });
        portal.AddChild(new Label3D
        {
            Text = "❖ Boss Vanquished!\n<Press [E] — Return to Rovakylä>",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 28,
            OutlineSize = 8,
            PixelSize = 0.0075f,
            Modulate = new Color(1.0f, 0.90f, 0.38f),
            OutlineModulate = new Color(0.04f, 0.03f, 0.02f),
            Position = new Vector3(0f, 3.65f, 0f)
        });
    }

    /// <summary>
    /// Cleans up all spawned dungeon enemies, hoard caches, and arena geometry cleanly.
    /// </summary>
    public void DespawnAndCleanup()
    {
        foreach (EnemyAgent3D e in _spawnedEnemies)
        {
            if (IsInstanceValid(e))
            {
                e.QueueFree();
            }
        }
        _spawnedEnemies.Clear();

        foreach (Node3D extra in _extraNodes)
        {
            if (IsInstanceValid(extra))
            {
                extra.QueueFree();
            }
        }
        _extraNodes.Clear();
        _rareBoss = null;
        _victoryCache = null;
        _exitPortalNode = null;
        QueueFree();
    }

    private void BuildTerrainAndCollider()
    {
        const float step = 4.0f;
        int cells = Mathf.RoundToInt((ArenaHalfExtent * 2f) / step);
        int vertsPerSide = cells + 1;
        int totalVerts = vertsPerSide * vertsPerSide;

        Vector3[] vertices = new Vector3[totalVerts];
        Vector3[] normals = new Vector3[totalVerts];
        Color[] colors = new Color[totalVerts];
        int[] indices = new int[cells * cells * 6];

        float minX = ArenaCenterX - ArenaHalfExtent;
        float minZ = ArenaCenterZ - ArenaHalfExtent;

        for (int gz = 0; gz <= cells; gz++)
        {
            float wz = minZ + gz * step;
            for (int gx = 0; gx <= cells; gx++)
            {
                float wx = minX + gx * step;
                float h = SampleHeight(wx, wz);
                int idx = gz * vertsPerSide + gx;
                vertices[idx] = new Vector3(wx, h, wz);

                float hL = SampleHeight(wx - 1.2f, wz);
                float hR = SampleHeight(wx + 1.2f, wz);
                float hD = SampleHeight(wx, wz - 1.2f);
                float hU = SampleHeight(wx, wz + 1.2f);
                normals[idx] = new Vector3(hL - hR, 2.4f, hD - hU).Normalized();
                colors[idx] = SampleBiomeColor(wx, wz, h);
            }
        }

        int ptr = 0;
        for (int gz = 0; gz < cells; gz++)
        {
            for (int gx = 0; gx < cells; gx++)
            {
                int i0 = gz * vertsPerSide + gx;
                int i1 = i0 + 1;
                int i2 = i0 + vertsPerSide;
                int i3 = i2 + 1;
                indices[ptr++] = i0;
                indices[ptr++] = i1;
                indices[ptr++] = i2;
                indices[ptr++] = i1;
                indices[ptr++] = i3;
                indices[ptr++] = i2;
            }
        }

        Godot.Collections.Array arrays = new();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        StaticBody3D groundBody = new()
        {
            Name = "ChallengeDungeonTerrainBody",
            CollisionLayer = 1u | 16u,
            CollisionMask = 1u
        };
        AddChild(groundBody);
        groundBody.AddChild(new CollisionShape3D { Shape = mesh.CreateTrimeshShape() });

        if (RenderingServer.GetRenderingDevice() is not null)
        {
            AddChild(new MeshInstance3D
            {
                Name = "ChallengeDungeonTerrainMesh",
                Mesh = mesh,
                MaterialOverride = new StandardMaterial3D
                {
                    VertexColorUseAsAlbedo = true,
                    Roughness = 0.88f,
                    Metallic = 0.04f
                }
            });
        }
    }

    private Color SampleBiomeColor(float worldX, float worldZ, float height)
    {
        float lx = worldX - ArenaCenterX;
        float lz = worldZ - ArenaCenterZ;
        float dist = MathF.Sqrt(lx * lx + lz * lz);

        Color floor = Plan.Biome switch
        {
            ChallengeBiomeKind.RuskaBloodWoods => new Color(0.24f, 0.25f, 0.22f),
            ChallengeBiomeKind.FrozenTarnBasin => new Color(0.32f, 0.42f, 0.50f),
            ChallengeBiomeKind.KontioGraniteRavine => new Color(0.28f, 0.27f, 0.30f),
            ChallengeBiomeKind.MustanevaBlightFen => new Color(0.20f, 0.29f, 0.31f),
            _ => new Color(0.46f, 0.54f, 0.64f)
        };

        // Trail leading south-to-north through the pocket valley
        if (MathF.Abs(lx) < 5.5f && MathF.Abs(lz) < 80f)
        {
            floor = floor.Lerp(new Color(0.36f, 0.38f, 0.44f), 0.72f);
        }

        // Rocky cliff border
        if (dist > 78f || height > 6.5f)
        {
            floor = floor.Lerp(new Color(0.18f, 0.20f, 0.26f), SmoothStep(76f, 92f, dist));
        }

        return floor;
    }

    private void BuildBiomeScenery()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        var rng = new Random(Plan.Seed ^ 0x5A17);

        // Sealed entry monolith arch (visual reminder: no portals inside!)
        Vector3 gatePos = EntranceSpawnWorldPosition + new Vector3(0f, 0f, 6.2f);
        gatePos.Y = SampleHeight(gatePos.X, gatePos.Z);
        AddPropMesh(new BoxMesh { Size = new Vector3(0.95f, 4.2f, 0.95f) }, NordicPbrLibrary.BlackRoutamuuriStone,
            gatePos + new Vector3(-2.1f, 2.0f, 0f), withCollider: true);
        AddPropMesh(new BoxMesh { Size = new Vector3(0.95f, 4.2f, 0.95f) }, NordicPbrLibrary.BlackRoutamuuriStone,
            gatePos + new Vector3(2.1f, 2.0f, 0f), withCollider: true);
        AddPropMesh(new BoxMesh { Size = new Vector3(5.6f, 0.85f, 1.1f) }, NordicPbrLibrary.BlackRoutamuuriStone,
            gatePos + new Vector3(0f, 4.25f, 0f), withCollider: false);

        var brazierFlameMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.62f, 0.22f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.56f, 0.18f),
            EmissionEnergyMultiplier = 2.6f
        };

        // Torches along central valley leading to Boss Sanctum
        for (int t = -2; t <= 2; t++)
        {
            float tz = ArenaCenterZ + (t * 24f);
            float tx = ArenaCenterX + ((t % 2 == 0) ? -6.8f : 6.8f);
            float ty = SampleHeight(tx, tz);
            AddPropMesh(new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.34f, Height = 1.4f },
                NordicPbrLibrary.BlackRoutamuuriStone, new Vector3(tx, ty + 0.7f, tz), withCollider: true);
            AddPropMesh(new SphereMesh { Radius = 0.24f }, brazierFlameMat,
                new Vector3(tx, ty + 1.52f, tz), withCollider: false);
            AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.68f, 0.28f),
                LightEnergy = 2.2f,
                OmniRange = 14f,
                Position = new Vector3(tx, ty + 2.0f, tz)
            });
        }

        // Perimeter boulders & deadfall trees around playable ring
        for (int i = 0; i < 42; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.Tau;
            float rad = Mathf.Lerp(26f, 82f, (float)rng.NextDouble());
            float px = ArenaCenterX + MathF.Cos(ang) * rad;
            float pz = ArenaCenterZ + MathF.Sin(ang) * rad;
            if (MathF.Abs(px - ArenaCenterX) < 8.5f && MathF.Abs(pz - ArenaCenterZ) < 82f)
            {
                continue;
            }
            float py = SampleHeight(px, pz);

            if (i % 3 == 0)
            {
                float r = Mathf.Lerp(1.1f, 2.2f, (float)rng.NextDouble());
                AddPropMesh(new SphereMesh { Radius = r, Height = r * 1.4f, RadialSegments = 8, Rings = 4 },
                    NordicPbrLibrary.GraniteRock, new Vector3(px, py + r * 0.4f, pz), withCollider: true);
            }
            else
            {
                Material treeMat = Plan.Biome is ChallengeBiomeKind.FrozenTarnBasin or ChallengeBiomeKind.RoutamuuriFrostSanctum
                    ? NordicPbrLibrary.FrostedPineNeedles
                    : NordicPbrLibrary.PineNeedles;
                float s = Mathf.Lerp(0.9f, 1.45f, (float)rng.NextDouble());
                AddPropMesh(new CylinderMesh { TopRadius = 0.14f * s, BottomRadius = 0.28f * s, Height = 5.5f * s },
                    NordicPbrLibrary.PineBark, new Vector3(px, py + 2.75f * s, pz), withCollider: true);
                AddPropMesh(new CylinderMesh { TopRadius = 0.08f, BottomRadius = 1.65f * s, Height = 5.0f * s },
                    treeMat, new Vector3(px, py + 5.8f * s, pz), withCollider: false);
            }
        }
    }

    private void SpawnDungeonEnemies()
    {
        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;
        var rng = new Random(Plan.Seed ^ 0x1337);
        int[] pool = Plan.MobArchetypeIds.Length > 0
            ? Plan.MobArchetypeIds
            : new[] { (int)EnemyArchetype.RabidTimberWolf, (int)EnemyArchetype.OutlawHighwayman, (int)EnemyArchetype.VikingRaider };

        // 5 encounter clusters progressing north through the pocket valley
        Vector2[] clusterOffsets =
        {
            new(-16f, 42f),
            new(18f, 26f),
            new(-12f, 2f),
            new(16f, -18f),
            new(0f, -38f)
        };

        for (int i = 0; i < Plan.MobCount; i++)
        {
            Vector2 cOff = clusterOffsets[i % clusterOffsets.Length];
            float ang = (float)rng.NextDouble() * Mathf.Tau;
            float rad = Mathf.Lerp(2.2f, 9.5f, (float)rng.NextDouble());
            float ex = ArenaCenterX + cOff.X + MathF.Cos(ang) * rad;
            float ez = ArenaCenterZ + cOff.Y + MathF.Sin(ang) * rad;
            float ey = SampleHeight(ex, ez);

            EnemyArchetype arch = (EnemyArchetype)pool[i % pool.Length];
            int mobLvl = Math.Max(1, Plan.AreaLevel + ((i % 4 == 3) ? 1 : 0));
            ChampionAffixKind affix = (i % 6 == 5 && Plan.AreaLevel >= 4)
                ? (ChampionAffixKind)(1 + (i % 5))
                : ChampionAffixKind.None;

            EnemyAgent3D mob = EnemyAgent3D.Create(arch, mobLvl, new Vector3(ex, ey, ez), canRespawn: false, championAffix: affix);
            mob.SetMeta("challenge_dungeon_mob", true);
            host.AddChild(mob);
            _spawnedEnemies.Add(mob);
        }

        // Guarding Yellow Rare Boss at BossSanctumWorldPosition
        EnemyArchetype bossArch = (EnemyArchetype)Plan.BossArchetypeId;
        ChampionAffixKind aff1 = (ChampionAffixKind)Math.Clamp(Plan.BossAffix1Id, 1, 5);
        ChampionAffixKind aff2 = (ChampionAffixKind)Math.Clamp(Plan.BossAffix2Id, 1, 5);
        EnemyAgent3D boss = EnemyAgent3D.Create(
            bossArch,
            Math.Max(1, Plan.AreaLevel + 1),
            BossSanctumWorldPosition,
            canRespawn: false,
            championAffix: aff1,
            isRare: true,
            secondaryAffix: aff2,
            rareTitle: $"{Plan.BossName} [RIFT BOSS]");
        boss.SetMeta("challenge_dungeon_boss", true);
        host.AddChild(boss);
        boss.PromoteToStrongholdBoss(1.75f);
        _rareBoss = boss;
        _spawnedEnemies.Add(boss);
    }

    private void AddPropMesh(Mesh mesh, Material mat, Vector3 pos, bool withCollider)
    {
        AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = mat,
            Position = pos
        });

        if (!withCollider)
        {
            return;
        }

        Shape3D? shape = mesh switch
        {
            BoxMesh b => new BoxShape3D { Size = b.Size },
            CylinderMesh c => new CylinderShape3D { Radius = MathF.Max(c.TopRadius, c.BottomRadius), Height = c.Height },
            SphereMesh s => new SphereShape3D { Radius = s.Radius },
            _ => null
        };
        if (shape is null)
        {
            return;
        }

        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = pos };
        AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = shape });
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
