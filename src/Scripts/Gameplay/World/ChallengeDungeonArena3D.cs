using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Gameplay.Enemies;
using Godot;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Isolated seeded <c>440m × 440m</c> uncharted pocket dungeon labyrinth generated at <c>(2400, *, -2400)</c>
/// for Town Elder Challenge Rift portals. Carves multi-branch winding canyons separated by steep 18m granite
/// ridges, shuffles the Boss Sanctum, Side-Vault Treasure Chests, and Seita Shrine across rotated wing alcoves,
/// tracks <c>48 × 48</c> local Fog-of-War, and spawns the Hero's Personal Class Strongbox alongside the
/// Golden Return Portal upon slaying the Yellow Overlord.
/// </summary>
public partial class ChallengeDungeonArena3D : Node3D
{
    public const float ArenaCenterX = 2400f;
    public const float ArenaCenterZ = -2400f;
    public const float ArenaHalfExtent = 220f; // 440m x 440m island: X in [2180..2620], Z in [-2620..-2180]
    public const float PlayableRadius = 192f;
    public const int FogGridSize = 48;

    private readonly record struct DungeonRoom(Vector2 LocalCenter, float Radius, float FloorHeight);
    private readonly record struct DungeonCorridor(Vector2 LocalA, Vector2 LocalB, float HalfWidth);

    private readonly List<EnemyAgent3D> _spawnedEnemies = new();
    private readonly List<Node3D> _extraNodes = new();
    private readonly List<DungeonRoom> _rooms = new();
    private readonly List<DungeonCorridor> _corridors = new();
    private readonly List<Vector2> _packCentersLocal = new();
    private readonly List<Vector2> _torchPositionsLocal = new();
    private readonly bool[,] _fogGrid = new bool[FogGridSize, FogGridSize];
    private readonly bool[,] _walkableFogCell = new bool[FogGridSize, FogGridSize];

    private Vector2 _entryLocal;
    private Vector2 _bossLocal;
    private Vector2 _vaultAlcove1Local;
    private Vector2 _vaultAlcove2Local;
    private Vector2 _shrineAlcoveLocal;
    private float _rotAngle;
    private bool _layoutBuilt;

    private EnemyAgent3D? _rareBoss;
    private RunicCache3D? _victoryCache;
    private Node3D? _exitPortalNode;
    private Node3D? _victoryStrongboxNode;
    private ImageTexture? _minimapTexture;
    private Image? _fogImage;
    private ImageTexture? _fogTexture;
    private bool _fogDirty = true;

    public ChallengeDungeonPlan Plan { get; private set; } = null!;
    public Vector3 EntranceSpawnWorldPosition { get; private set; }
    public Vector3 BossSanctumWorldPosition { get; private set; }
    public Vector3 ExitPortalWorldPosition { get; private set; }
    public Vector3 VictoryStashWorldPosition { get; private set; }
    public bool[,] FogGrid => _fogGrid;
    public bool BossSanctumDiscovered { get; private set; }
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
        EnsureLayoutBuilt();
        BuildTerrainAndCollider();
        BuildBiomeScenery();
        SpawnDungeonEnemies();
        RevealFogAt(EntranceSpawnWorldPosition);
        LaplandWorldBuilder.ApplyOmniLightDistanceFade(this);
    }

    private void EnsureLayoutBuilt()
    {
        if (_layoutBuilt)
        {
            return;
        }

        _layoutBuilt = true;
        _rooms.Clear();
        _corridors.Clear();
        _packCentersLocal.Clear();
        _torchPositionsLocal.Clear();

        var rng = new Random(Plan.Seed ^ 0x4F2B);
        _rotAngle = (rng.Next(4) * MathF.PI * 0.5f) + Mathf.Lerp(-0.22f, 0.22f, (float)rng.NextDouble());
        float cosR = MathF.Cos(_rotAngle);
        float sinR = MathF.Sin(_rotAngle);
        Vector2 Rot(float x, float z) => new((x * cosR) - (z * sinR), (x * sinR) + (z * cosR));

        float signA = rng.Next(2) == 0 ? 1f : -1f;
        float signB = rng.Next(2) == 0 ? 1f : -1f;
        float hubX = Mathf.Lerp(-14f, 14f, (float)rng.NextDouble());

        Vector2 entry = Rot(0f, 152f);
        Vector2 entryBend = Rot(signA * Mathf.Lerp(24f, 36f, (float)rng.NextDouble()), 102f);
        Vector2 hub = Rot(hubX, 38f);

        // West winding canyon branch
        Vector2 wA1 = Rot(-58f, 28f);
        Vector2 wA2 = Rot(-106f, -10f);
        Vector2 wA3 = Rot(-124f, -72f);
        Vector2 alcoveA = Rot(-108f, -112f);

        // Deep central winding canyon branch
        Vector2 wB1 = Rot(signB * 34f, -22f);
        Vector2 wB2 = Rot(-signB * 36f, -84f);
        Vector2 alcoveB = Rot(signB * 16f, -148f);

        // East winding canyon branch
        Vector2 wC1 = Rot(58f, 24f);
        Vector2 wC2 = Rot(108f, -14f);
        Vector2 wC3 = Rot(122f, -76f);
        Vector2 alcoveC = Rot(106f, -114f);

        // Southern lateral spur branching off Wing A or Wing C
        bool spurLeft = rng.Next(2) == 0;
        Vector2 spurOrigin = spurLeft ? wA1 : wC1;
        Vector2 alcoveD = Rot(spurLeft ? -122f : 122f, 82f);

        // Shuffle all 4 wing terminal alcoves so Boss Sanctum, 2 Side-Vaults, and Seita Shrine are truly unknown until explored!
        Vector2[] alcoves = { alcoveA, alcoveB, alcoveC, alcoveD };
        for (int i = alcoves.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (alcoves[i], alcoves[j]) = (alcoves[j], alcoves[i]);
        }

        _entryLocal = entry;
        _bossLocal = alcoves[0];
        _vaultAlcove1Local = alcoves[1];
        _vaultAlcove2Local = alcoves[2];
        _shrineAlcoveLocal = alcoves[3];

        float baseFloor = GetBiomeBaseFloor();
        _rooms.Add(new DungeonRoom(entry, 20f, 2.0f));
        _rooms.Add(new DungeonRoom(entryBend, 14f, baseFloor));
        _rooms.Add(new DungeonRoom(hub, 23f, baseFloor + 0.2f));
        _rooms.Add(new DungeonRoom(wA1, 14f, baseFloor));
        _rooms.Add(new DungeonRoom(wA2, 14.5f, baseFloor + 0.3f));
        _rooms.Add(new DungeonRoom(wA3, 14f, baseFloor + 0.4f));
        _rooms.Add(new DungeonRoom(wB1, 14f, baseFloor + 0.2f));
        _rooms.Add(new DungeonRoom(wB2, 14.5f, baseFloor + 0.4f));
        _rooms.Add(new DungeonRoom(wC1, 14f, baseFloor));
        _rooms.Add(new DungeonRoom(wC2, 14.5f, baseFloor + 0.3f));
        _rooms.Add(new DungeonRoom(wC3, 14f, baseFloor + 0.4f));

        // 4 End Alcoves (Boss Sanctum gets a wider 26m colosseum ring)
        for (int i = 0; i < alcoves.Length; i++)
        {
            bool isBossAlcove = i == 0;
            _rooms.Add(new DungeonRoom(alcoves[i], isBossAlcove ? 26f : 21f, isBossAlcove ? 2.8f : baseFloor + 0.4f));
        }

        // Carve winding corridors (10.5m half-width -> 21m clear canyon width)
        _corridors.Add(new DungeonCorridor(entry, entryBend, 10.5f));
        _corridors.Add(new DungeonCorridor(entryBend, hub, 10.5f));

        _corridors.Add(new DungeonCorridor(hub, wA1, 10.5f));
        _corridors.Add(new DungeonCorridor(wA1, wA2, 10.5f));
        _corridors.Add(new DungeonCorridor(wA2, wA3, 10.5f));
        _corridors.Add(new DungeonCorridor(wA3, alcoveA, 11.0f));

        _corridors.Add(new DungeonCorridor(hub, wB1, 10.5f));
        _corridors.Add(new DungeonCorridor(wB1, wB2, 10.5f));
        _corridors.Add(new DungeonCorridor(wB2, alcoveB, 11.0f));

        _corridors.Add(new DungeonCorridor(hub, wC1, 10.5f));
        _corridors.Add(new DungeonCorridor(wC1, wC2, 10.5f));
        _corridors.Add(new DungeonCorridor(wC2, wC3, 10.5f));
        _corridors.Add(new DungeonCorridor(wC3, alcoveC, 11.0f));

        _corridors.Add(new DungeonCorridor(spurOrigin, alcoveD, 10.0f));

        // Add one random connecting canyon loop on 65% of seeds for organic D&D labyrinth navigation
        int crossRoll = rng.Next(3);
        if (crossRoll == 0)
        {
            _corridors.Add(new DungeonCorridor(wA2, wB1, 8.5f));
        }
        else if (crossRoll == 1)
        {
            _corridors.Add(new DungeonCorridor(wB1, wC2, 8.5f));
        }

        // Distributed monster encounter centers across every corridor junction, midpoint & side alcove (26 centers)
        _packCentersLocal.Add(entryBend);
        _packCentersLocal.Add((entryBend + hub) * 0.5f);
        _packCentersLocal.Add(hub);
        _packCentersLocal.Add((hub + wA1) * 0.5f);
        _packCentersLocal.Add(wA1);
        _packCentersLocal.Add((wA1 + wA2) * 0.5f);
        _packCentersLocal.Add(wA2);
        _packCentersLocal.Add((wA2 + wA3) * 0.5f);
        _packCentersLocal.Add(wA3);
        _packCentersLocal.Add((wA3 + alcoveA) * 0.5f);
        _packCentersLocal.Add((hub + wB1) * 0.5f);
        _packCentersLocal.Add(wB1);
        _packCentersLocal.Add((wB1 + wB2) * 0.5f);
        _packCentersLocal.Add(wB2);
        _packCentersLocal.Add((wB2 + alcoveB) * 0.5f);
        _packCentersLocal.Add((hub + wC1) * 0.5f);
        _packCentersLocal.Add(wC1);
        _packCentersLocal.Add((wC1 + wC2) * 0.5f);
        _packCentersLocal.Add(wC2);
        _packCentersLocal.Add((wC2 + wC3) * 0.5f);
        _packCentersLocal.Add(wC3);
        _packCentersLocal.Add((wC3 + alcoveC) * 0.5f);
        _packCentersLocal.Add((spurOrigin + alcoveD) * 0.5f);
        _packCentersLocal.Add(_vaultAlcove1Local);
        _packCentersLocal.Add(_vaultAlcove2Local);
        _packCentersLocal.Add(_shrineAlcoveLocal);

        // Place guiding canyon braziers along forks and corridors
        _torchPositionsLocal.Add(entryBend + new Vector2(5.5f, 0f));
        _torchPositionsLocal.Add(hub + new Vector2(-8f, 6f));
        _torchPositionsLocal.Add(hub + new Vector2(8f, -6f));
        _torchPositionsLocal.Add(wA1);
        _torchPositionsLocal.Add(wA3);
        _torchPositionsLocal.Add(wB1);
        _torchPositionsLocal.Add(wB2);
        _torchPositionsLocal.Add(wC1);
        _torchPositionsLocal.Add(wC3);

        // Compute walkable fog cell mask for accurate exploration percentage readout
        float worldSpan = ArenaHalfExtent * 2f;
        for (int r = 0; r < FogGridSize; r++)
        {
            float lz = -ArenaHalfExtent + ((r + 0.5f) / FogGridSize) * worldSpan;
            for (int c = 0; c < FogGridSize; c++)
            {
                float lx = -ArenaHalfExtent + ((c + 0.5f) / FogGridSize) * worldSpan;
                _walkableFogCell[c, r] = ComputeCarveSignedDistance(lx, lz) <= 3.0f;
            }
        }

        // Ground Entry, Boss Sanctum, Exit Portal & Victory Personal Strongbox positions
        Vector2 exitDirLocal = (hub - _bossLocal).Normalized();
        Vector2 perpDirLocal = new(-exitDirLocal.Y, exitDirLocal.X);

        float entX = ArenaCenterX + _entryLocal.X;
        float entZ = ArenaCenterZ + _entryLocal.Y;
        EntranceSpawnWorldPosition = new Vector3(entX, SampleHeight(entX, entZ) + 0.35f, entZ);

        float bossX = ArenaCenterX + _bossLocal.X;
        float bossZ = ArenaCenterZ + _bossLocal.Y;
        BossSanctumWorldPosition = new Vector3(bossX, SampleHeight(bossX, bossZ), bossZ);

        Vector2 exitLocal = _bossLocal + (exitDirLocal * 10.2f);
        float exX = ArenaCenterX + exitLocal.X;
        float exZ = ArenaCenterZ + exitLocal.Y;
        ExitPortalWorldPosition = new Vector3(exX, SampleHeight(exX, exZ), exZ);

        Vector2 stashLocal = _bossLocal + (perpDirLocal * 8.5f);
        float stX = ArenaCenterX + stashLocal.X;
        float stZ = ArenaCenterZ + stashLocal.Y;
        VictoryStashWorldPosition = new Vector3(stX, SampleHeight(stX, stZ), stZ);
    }

    private float GetBiomeBaseFloor() => Plan.Biome switch
    {
        ChallengeBiomeKind.FrozenTarnBasin => 0.8f,
        ChallengeBiomeKind.MustanevaBlightFen => 1.2f,
        ChallengeBiomeKind.RoutamuuriFrostSanctum => 3.4f,
        _ => 2.0f
    };

    private float ComputeCarveSignedDistance(float lx, float lz)
    {
        Vector2 pt = new(lx, lz);
        float minSdf = float.MaxValue;

        for (int i = 0; i < _rooms.Count; i++)
        {
            float d = pt.DistanceTo(_rooms[i].LocalCenter) - _rooms[i].Radius;
            if (d < minSdf)
            {
                minSdf = d;
            }
        }

        for (int i = 0; i < _corridors.Count; i++)
        {
            DungeonCorridor c = _corridors[i];
            float d = DistancePointToSegment2D(pt, c.LocalA, c.LocalB) - c.HalfWidth;
            if (d < minSdf)
            {
                minSdf = d;
            }
        }

        return minSdf;
    }

    /// <summary>
    /// Deterministic seeded heightfield for the 440m × 440m labyrinth pocket dungeon.
    /// Carves flat winding canyon valleys bounded by steep 18m sight-blocking granite/frost ridges.
    /// </summary>
    public float SampleHeight(float worldX, float worldZ)
    {
        EnsureLayoutBuilt();

        float lx = worldX - ArenaCenterX;
        float lz = worldZ - ArenaCenterZ;
        float dist = MathF.Sqrt((lx * lx) + (lz * lz));

        float phaseA = (Plan.Seed % 97) * 0.065f;
        float phaseB = ((Plan.Seed / 97) % 89) * 0.072f;
        float swells =
            MathF.Sin(lx * 0.042f + phaseA) * MathF.Cos(lz * 0.040f - phaseB) * 0.85f +
            MathF.Cos((lx + lz) * 0.068f - phaseA) * 0.38f;

        float baseH = GetBiomeBaseFloor() + swells;

        // Flatten Entry & Boss alcoves gently so spawn and boss combat stay level
        Vector2 pt = new(lx, lz);
        float entryDist = pt.DistanceTo(_entryLocal);
        if (entryDist < 24f)
        {
            baseH = Mathf.Lerp(baseH, 2.0f, 1.0f - SmoothStep(10f, 24f, entryDist));
        }

        float bossDist = pt.DistanceTo(_bossLocal);
        if (bossDist < 28f)
        {
            baseH = Mathf.Lerp(baseH, 2.8f, 1.0f - SmoothStep(14f, 28f, bossDist));
        }

        float carveDist = ComputeCarveSignedDistance(lx, lz);
        if (carveDist > 0f)
        {
            float crag = MathF.Sin(lx * 0.14f + phaseA) * MathF.Cos(lz * 0.14f - phaseB) * 2.4f;
            float wallT = SmoothStep(0f, 7.2f, carveDist);
            baseH += wallT * (18.2f + crag);
        }

        // Enclosing perimeter cliffs near the outer island rim (never bury carved rooms or alcoves!)
        if (dist > 194f && carveDist > -1.0f)
        {
            float rimT = SmoothStep(194f, 216f, dist);
            baseH = MathF.Max(baseH, 18.0f + rimT * 10.0f);
        }

        return Mathf.Clamp(baseH, -1.0f, 30.0f);
    }

    private Vector3 SampleNormal(float worldX, float worldZ)
    {
        float hL = SampleHeight(worldX - 1.4f, worldZ);
        float hR = SampleHeight(worldX + 1.4f, worldZ);
        float hD = SampleHeight(worldX, worldZ - 1.4f);
        float hU = SampleHeight(worldX, worldZ + 1.4f);
        return new Vector3(hL - hR, 2.8f, hD - hU).Normalized();
    }

    public bool IsWorldPositionWalkable(Vector3 worldPos)
    {
        EnsureLayoutBuilt();
        if (!IsInsideBounds(worldPos))
        {
            return false;
        }
        return ComputeCarveSignedDistance(worldPos.X - ArenaCenterX, worldPos.Z - ArenaCenterZ) <= -0.5f;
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

    public bool IsWorldPosExplored(Vector3 worldPos)
    {
        if (!IsInsideBounds(worldPos))
        {
            return false;
        }
        Vector2 uv = WorldToNormalized(worldPos);
        int c = Mathf.Clamp(Mathf.FloorToInt(uv.X * FogGridSize), 0, FogGridSize - 1);
        int r = Mathf.Clamp(Mathf.FloorToInt(uv.Y * FogGridSize), 0, FogGridSize - 1);
        return _fogGrid[c, r];
    }

    public int GetExploredPercentage()
    {
        EnsureLayoutBuilt();
        int walkableTotal = 0;
        int walkableSeen = 0;
        for (int r = 0; r < FogGridSize; r++)
        {
            for (int c = 0; c < FogGridSize; c++)
            {
                if (_walkableFogCell[c, r])
                {
                    walkableTotal++;
                    if (_fogGrid[c, r])
                    {
                        walkableSeen++;
                    }
                }
            }
        }
        if (walkableTotal == 0)
        {
            return 0;
        }
        return Mathf.Clamp(Mathf.RoundToInt((walkableSeen * 100f) / walkableTotal), 0, 100);
    }

    public bool RevealFogAt(Vector3 worldPos)
    {
        EnsureLayoutBuilt();
        Vector2 uv = WorldToNormalized(worldPos);
        int centerCol = Mathf.Clamp(Mathf.FloorToInt(uv.X * FogGridSize), 0, FogGridSize - 1);
        int centerRow = Mathf.Clamp(Mathf.FloorToInt(uv.Y * FogGridSize), 0, FogGridSize - 1);
        const int radiusCells = 3; // ~27.5m local discovery radius across 440m labyrinth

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

        if (!BossSanctumDiscovered)
        {
            float bdx = worldPos.X - BossSanctumWorldPosition.X;
            float bdz = worldPos.Z - BossSanctumWorldPosition.Z;
            if ((bdx * bdx + bdz * bdz) <= (34f * 34f) || IsWorldPosExplored(BossSanctumWorldPosition))
            {
                BossSanctumDiscovered = true;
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

        EnsureLayoutBuilt();
        const int texSize = 192;
        Image img = Image.CreateEmpty(texSize, texSize, useMipmaps: false, Image.Format.Rgba8);
        for (int py = 0; py < texSize; py++)
        {
            float wz = (ArenaCenterZ - ArenaHalfExtent) + ((py + 0.5f) / texSize) * (ArenaHalfExtent * 2f);
            for (int px = 0; px < texSize; px++)
            {
                float wx = (ArenaCenterX - ArenaHalfExtent) + ((px + 0.5f) / texSize) * (ArenaHalfExtent * 2f);
                float h = SampleHeight(wx, wz);
                float hR = SampleHeight(wx + 2.8f, wz);
                float hD = SampleHeight(wx, wz + 2.8f);
                float shade = Mathf.Clamp(0.90f + (hR - h) * -0.09f + (hD - h) * -0.07f, 0.45f, 1.28f);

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
                        : new Color(0.025f, 0.032f, 0.052f, 0.94f);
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
    /// Spawns the dungeon's golden hoard chest, Personal Class Storage Strongbox (<c>[E]</c>/<c>[B]</c>),
    /// and Golden Return Portal back to Rovakylä once the Yellow Overlord falls.
    /// </summary>
    public void SpawnVictoryExitAndChest()
    {
        EnsureLayoutBuilt();

        if (_victoryCache is null)
        {
            Vector3 chestPos = BossSanctumWorldPosition + new Vector3(-4.2f, 0f, 1.8f);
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

        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();

        if (_exitPortalNode is null)
        {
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
                Text = "❖ Return Portal",
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                FontSize = 28,
                OutlineSize = 8,
                PixelSize = 0.0075f,
                Modulate = new Color(1.0f, 0.90f, 0.38f),
                OutlineModulate = new Color(0.04f, 0.03f, 0.02f),
                Position = new Vector3(0f, 4.20f, 0f),
                VisibilityRangeEnd = 24.0f,
                VisibilityRangeEndMargin = 5.0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
            });
        }

        // Spawn Player's Personal Class Storage Strongbox beside the Exit Portal so 20/20 bags can store dungeon drops!
        if (_victoryStrongboxNode is null)
        {
            Node3D stash = new()
            {
                Name = "ChallengeVictoryStrongbox",
                Position = VictoryStashWorldPosition,
                Rotation = new Vector3(0f, 0.42f, 0f)
            };
            AddChild(stash);
            _victoryStrongboxNode = stash;
            _extraNodes.Add(stash);

            var ironMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.30f, 0.34f), Metallic = 0.85f, Roughness = 0.35f };
            var brassMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.90f, 0.72f, 0.30f),
                Metallic = 0.88f,
                Roughness = 0.25f,
                EmissionEnabled = true,
                Emission = new Color(0.95f, 0.72f, 0.24f),
                EmissionEnergyMultiplier = 0.55f
            };
            AddPropMeshTo(stash, new BoxMesh { Size = new Vector3(1.85f, 0.80f, 1.25f) }, NordicPbrLibrary.BlackRoutamuuriStone, new Vector3(0f, -0.25f, 0f), withCollider: true);
            if (RenderingServer.GetRenderingDevice() != null &&
                GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ClassStrongbox, Vector3.One * 1.18f, "VictoryStrongboxGlb") is { } victoryGlb)
            {
                victoryGlb.Position = new Vector3(0f, 0.15f, 0f);
                stash.AddChild(victoryGlb);
                var stashBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.72f, 0f) };
                stashBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.68f, 1.18f, 1.08f) } });
                stash.AddChild(stashBody);
            }
            else
            {
                AddPropMeshTo(stash, new BoxMesh { Size = new Vector3(1.62f, 0.84f, 1.02f) }, NordicPbrLibrary.TimberPlanks, new Vector3(0f, 0.55f, 0f), withCollider: true);
                AddPropMeshTo(stash, new BoxMesh { Size = new Vector3(1.68f, 0.22f, 1.06f) }, NordicPbrLibrary.DarkRoofTimber, new Vector3(0f, 1.04f, 0f), withCollider: false);
                AddPropMeshTo(stash, new BoxMesh { Size = new Vector3(0.14f, 1.04f, 1.08f) }, ironMat, new Vector3(-0.54f, 0.65f, 0f), withCollider: false);
                AddPropMeshTo(stash, new BoxMesh { Size = new Vector3(0.14f, 1.04f, 1.08f) }, ironMat, new Vector3(0.54f, 0.65f, 0f), withCollider: false);
                AddPropMeshTo(stash, new BoxMesh { Size = new Vector3(0.28f, 0.30f, 0.10f) }, brassMat, new Vector3(0f, 0.86f, 0.53f), withCollider: false);
            }
            stash.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.82f, 0.40f),
                LightEnergy = 1.9f,
                OmniRange = 7.5f,
                Position = new Vector3(0f, 1.45f, 0.4f)
            });
            stash.AddChild(new Label3D
            {
                Text = "❖ Class Strongbox",
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                FontSize = 26,
                OutlineSize = 7,
                PixelSize = 0.0072f,
                Modulate = new Color(0.98f, 0.88f, 0.46f),
                OutlineModulate = new Color(0.03f, 0.04f, 0.06f),
                Position = new Vector3(0f, 2.35f, 0f),
                VisibilityRangeEnd = 24.0f,
                VisibilityRangeEndMargin = 5.0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
            });
        }
        LaplandWorldBuilder.ApplyOmniLightDistanceFade(this);
    }

    /// <summary>
    /// Cleans up all spawned dungeon enemies, hoard caches, Strongbox, and arena geometry cleanly.
    /// </summary>
    public void DespawnAndCleanup()
    {
        foreach (EnemyAgent3D e in _spawnedEnemies)
        {
            if (IsInstanceValid(e))
            {
                if (e.IsInGroup("damageable_enemies"))
                {
                    e.RemoveFromGroup("damageable_enemies");
                }
                e.Visible = false;
                e.SetProcess(false);
                e.SetPhysicsProcess(false);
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
        _victoryStrongboxNode = null;
        GetParent()?.RemoveChild(this);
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

                normals[idx] = SampleNormal(wx, wz);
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
            NordicPbrLibrary.EnsureInitialized();
            (Color floorTint, Color pathTint, Color cliffTint, float snowAmount) = Plan.Biome switch
            {
                ChallengeBiomeKind.RuskaBloodWoods => (new Color(0.76f, 0.68f, 0.54f), new Color(0.62f, 0.58f, 0.54f), new Color(0.46f, 0.46f, 0.50f), 0.30f),
                ChallengeBiomeKind.FrozenTarnBasin => (new Color(0.58f, 0.72f, 0.82f), new Color(0.56f, 0.64f, 0.74f), new Color(0.44f, 0.50f, 0.58f), 0.72f),
                ChallengeBiomeKind.KontioGraniteRavine => (new Color(0.62f, 0.60f, 0.58f), new Color(0.54f, 0.54f, 0.58f), new Color(0.48f, 0.48f, 0.54f), 0.40f),
                ChallengeBiomeKind.MustanevaBlightFen => (new Color(0.52f, 0.64f, 0.56f), new Color(0.48f, 0.50f, 0.52f), new Color(0.40f, 0.43f, 0.48f), 0.28f),
                _ => (new Color(0.66f, 0.74f, 0.84f), new Color(0.58f, 0.64f, 0.74f), new Color(0.42f, 0.46f, 0.54f), 0.78f)
            };

            AddChild(new MeshInstance3D
            {
                Name = "ChallengeDungeonTerrainMesh",
                Mesh = mesh,
                MaterialOverride = NordicPbrLibrary.CreateDungeonTerrainMaterial(floorTint, pathTint, cliffTint, snowAmount)
            });
        }
    }

    private Color SampleBiomeColor(float worldX, float worldZ, float height)
    {
        float lx = worldX - ArenaCenterX;
        float lz = worldZ - ArenaCenterZ;

        Color floor = Plan.Biome switch
        {
            ChallengeBiomeKind.RuskaBloodWoods => new Color(0.28f, 0.27f, 0.22f),
            ChallengeBiomeKind.FrozenTarnBasin => new Color(0.35f, 0.46f, 0.54f),
            ChallengeBiomeKind.KontioGraniteRavine => new Color(0.32f, 0.30f, 0.34f),
            ChallengeBiomeKind.MustanevaBlightFen => new Color(0.22f, 0.33f, 0.35f),
            _ => new Color(0.48f, 0.56f, 0.66f)
        };

        float carveDist = ComputeCarveSignedDistance(lx, lz);
        float patchNoise = 0.5f + 0.5f * (MathF.Sin(lx * 0.085f + 0.4f) * MathF.Cos(lz * 0.082f - 0.7f));
        Color snowCrust = new Color(0.66f, 0.74f, 0.84f);
        float pathMask = 1.0f - SmoothStep(-4.8f, -0.4f, carveDist);

        if (carveDist > 0.2f || height > 5.8f)
        {
            Color ridgeWall = new Color(0.11f, 0.13f, 0.17f);
            float ridgeT = MathF.Max(SmoothStep(0.2f, 5.0f, carveDist), SmoothStep(5.8f, 11.5f, height));
            Color slopeCol = floor.Lerp(ridgeWall, ridgeT * 0.90f);
            float snowCap = SmoothStep(12.5f, 20.5f, height + (patchNoise - 0.5f) * 3.5f);
            Color ridgeOut = slopeCol.Lerp(snowCrust, snowCap * 0.58f);
            ridgeOut.A = 0.0f;
            return ridgeOut;
        }

        // Subtle frosted pathway & natural snow-drift variation down canyon valleys
        if (carveDist < -4.2f)
        {
            floor = floor.Lerp(new Color(0.42f, 0.45f, 0.52f), 0.36f);
        }
        else if (patchNoise > 0.58f)
        {
            floor = floor.Lerp(snowCrust * 0.78f, (patchNoise - 0.58f) * 0.75f);
        }

        floor.A = pathMask;
        return floor;
    }

    private bool IsNearRiftClearing(float lx, float lz)
    {
        Vector2 pt = new(lx, lz);
        if (pt.DistanceTo(_entryLocal) < 11.5f
            || pt.DistanceTo(_bossLocal) < 14.5f
            || pt.DistanceTo(_vaultAlcove1Local) < 6.5f
            || pt.DistanceTo(_vaultAlcove2Local) < 6.5f
            || pt.DistanceTo(_shrineAlcoveLocal) < 6.5f)
        {
            return true;
        }

        foreach (Vector2 tl in _torchPositionsLocal)
        {
            if (pt.DistanceTo(tl) < 4.5f)
            {
                return true;
            }
        }

        return false;
    }

    private void BuildBiomeScenery()
    {
        EnsureLayoutBuilt();

        // Spawn hidden exploration rewards in side alcoves (work in headless self-tests too!)
        Vector3 v1 = new(ArenaCenterX + _vaultAlcove1Local.X, 0f, ArenaCenterZ + _vaultAlcove1Local.Y);
        v1.Y = SampleHeight(v1.X, v1.Z);
        RunicCache3D vault1 = RunicCache3D.Create(
            $"rift_vault1_{Plan.Seed}_{Plan.AreaLevel}",
            $"{Plan.DungeonTitle} Side-Vault Chest",
            Plan.AreaLevel,
            v1,
            yaw: 0.4f,
            isMasteryChest: false);
        AddChild(vault1);
        _extraNodes.Add(vault1);

        Vector3 v2 = new(ArenaCenterX + _vaultAlcove2Local.X, 0f, ArenaCenterZ + _vaultAlcove2Local.Y);
        v2.Y = SampleHeight(v2.X, v2.Z);
        RunicCache3D vault2 = RunicCache3D.Create(
            $"rift_vault2_{Plan.Seed}_{Plan.AreaLevel}",
            $"{Plan.DungeonTitle} Relic Cache",
            Plan.AreaLevel,
            v2,
            yaw: -0.6f,
            isMasteryChest: false);
        AddChild(vault2);
        _extraNodes.Add(vault2);

        Vector3 shPos = new(ArenaCenterX + _shrineAlcoveLocal.X, 0f, ArenaCenterZ + _shrineAlcoveLocal.Y);
        shPos.Y = SampleHeight(shPos.X, shPos.Z);
        SeitaBlessingKind shrineKind = (SeitaBlessingKind)(1 + (Math.Abs(Plan.Seed) % 3));
        SeitaShrine3D shrine = SeitaShrine3D.Create($"rift_seita_{Plan.Seed}", shrineKind, shPos, yaw: 0.3f);
        AddChild(shrine);
        _extraNodes.Add(shrine);

        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        NordicPbrLibrary.EnsureInitialized();
        var rng = new Random(Plan.Seed ^ 0x5A17);

        // Sealed entry monolith arch behind the entrance point
        Vector2 backDir = (_entryLocal - _packCentersLocal[0]).Normalized();
        float gateX = EntranceSpawnWorldPosition.X + backDir.X * 7.5f;
        float gateZ = EntranceSpawnWorldPosition.Z + backDir.Y * 7.5f;
        Vector3 gatePos = new(gateX, SampleHeight(gateX, gateZ), gateZ);
        float gateYaw = MathF.Atan2(-backDir.X, -backDir.Y);
        Node3D gateArch = new() { Name = "SealedEntryArch", Position = gatePos, Rotation = new Vector3(0f, gateYaw, 0f) };
        AddChild(gateArch);
        _extraNodes.Add(gateArch);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.GraniteWaystoneArch, Vector3.One * 1.35f, "SealedEntryArchGlb") is { } sealedArchGlb)
        {
            sealedArchGlb.Position = new Vector3(0f, -0.08f, 0f);
            gateArch.AddChild(sealedArchGlb);
            foreach (float sideX in new[] { -2.1f, 2.1f })
            {
                var pillarCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(sideX, 2.0f, 0f) };
                pillarCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.95f, 4.2f, 0.95f) } });
                gateArch.AddChild(pillarCol);
            }
        }
        else
        {
            AddPropMeshTo(gateArch, new BoxMesh { Size = new Vector3(0.95f, 4.2f, 0.95f) }, NordicPbrLibrary.BlackRoutamuuriStone, new Vector3(-2.1f, 2.0f, 0f), withCollider: true);
            AddPropMeshTo(gateArch, new BoxMesh { Size = new Vector3(0.95f, 4.2f, 0.95f) }, NordicPbrLibrary.BlackRoutamuuriStone, new Vector3(2.1f, 2.0f, 0f), withCollider: true);
            AddPropMeshTo(gateArch, new BoxMesh { Size = new Vector3(5.6f, 0.85f, 1.1f) }, NordicPbrLibrary.BlackRoutamuuriStone, new Vector3(0f, 4.25f, 0f), withCollider: false);
        }

        var brazierFlameMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.62f, 0.22f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.56f, 0.18f),
            EmissionEnergyMultiplier = 2.6f
        };

        // Torches at major crossroads & winding canyons (sculpted Run 15 Cursed Soul Braziers when GPU active)
        foreach (Vector2 tl in _torchPositionsLocal)
        {
            float tx = ArenaCenterX + tl.X;
            float tz = ArenaCenterZ + tl.Y;
            float ty = SampleHeight(tx, tz);
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.CursedSoulBrazier, Vector3.One * 0.90f, "CursedSoulBrazierGlb") is { } brazierGlb)
            {
                brazierGlb.Position = new Vector3(tx, ty, tz);
                AddChild(brazierGlb);
                _extraNodes.Add(brazierGlb);
                var bCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(tx, ty + 0.95f, tz) };
                bCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.65f, Height = 1.9f } });
                AddChild(bCol);
                _extraNodes.Add(bCol);
            }
            else
            {
                AddPropMeshTo(this, new CylinderMesh { TopRadius = 0.24f, BottomRadius = 0.34f, Height = 1.4f },
                    NordicPbrLibrary.BlackRoutamuuriStone, new Vector3(tx, ty + 0.7f, tz), withCollider: true);
                AddPropMeshTo(this, new SphereMesh { Radius = 0.24f }, brazierFlameMat,
                    new Vector3(tx, ty + 1.52f, tz), withCollider: false);
            }
            AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.68f, 0.28f),
                LightEnergy = 2.1f,
                OmniRange = 15f,
                Position = new Vector3(tx, ty + 2.0f, tz)
            });
        }

        // Boss Sanctum Floor Medallion + Back Rim Ancient Stone Throne & Crypt Skull Pillars (outside central combat lane)
        Vector2 sanctumOutward = _bossLocal.LengthSquared() > 0.01f ? _bossLocal.Normalized() : Vector2.Up;
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.CrackedRuneFloorPedestal, Vector3.One * 1.25f, "BossFloorPedestalGlb") is { } floorPedestalGlb)
        {
            floorPedestalGlb.Position = new Vector3(BossSanctumWorldPosition.X, BossSanctumWorldPosition.Y - 0.55f, BossSanctumWorldPosition.Z);
            AddChild(floorPedestalGlb);
            _extraNodes.Add(floorPedestalGlb);
        }
        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.AncientStoneThrone, Vector3.One * 1.15f, "SanctumThroneGlb") is { } sanctumThroneGlb)
        {
            float trx = BossSanctumWorldPosition.X + sanctumOutward.X * 15.5f;
            float trz = BossSanctumWorldPosition.Z + sanctumOutward.Y * 15.5f;
            float tryY = SampleHeight(trx, trz);
            float throneYaw = MathF.Atan2(-sanctumOutward.X, -sanctumOutward.Y);
            sanctumThroneGlb.Position = new Vector3(trx, tryY, trz);
            sanctumThroneGlb.Rotation = new Vector3(0f, throneYaw, 0f);
            AddChild(sanctumThroneGlb);
            _extraNodes.Add(sanctumThroneGlb);
            var throneCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(trx, tryY + 1.4f, trz), Rotation = new Vector3(0f, throneYaw, 0f) };
            throneCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.5f, 2.8f, 2.2f) } });
            AddChild(throneCol);
            _extraNodes.Add(throneCol);
        }
        Vector2 sanctumSide = new(-sanctumOutward.Y, sanctumOutward.X);
        foreach (float sSign in new[] { -1f, 1f })
        {
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.CryptSkullPillar, Vector3.One * 1.0f, $"SanctumSkullPillar_{sSign}") is { } pillarGlb)
            {
                float px = BossSanctumWorldPosition.X + sanctumOutward.X * 13.5f + sanctumSide.X * (sSign * 6.5f);
                float pz = BossSanctumWorldPosition.Z + sanctumOutward.Y * 13.5f + sanctumSide.Y * (sSign * 6.5f);
                float py = SampleHeight(px, pz);
                pillarGlb.Position = new Vector3(px, py, pz);
                AddChild(pillarGlb);
                _extraNodes.Add(pillarGlb);
                var skullCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(px, py + 2.1f, pz) };
                skullCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.25f, Height = 4.2f } });
                AddChild(skullCol);
                _extraNodes.Add(skullCol);
            }
        }

        // Sculpted GPU-batched GLB Nordic forests, ridge crest silhouettes, shrubs, boulders, fallen logs & frost spires
        var candleSpruceXforms = new List<Transform3D>(180);
        var scotsPineXforms = new List<Transform3D>(90);
        var ruskaBirchXforms = new List<Transform3D>(110);
        var deadSnagXforms = new List<Transform3D>(70);
        var blightTreeXforms = new List<Transform3D>(50);
        var ridgeSpruceXforms = new List<Transform3D>(140);
        var ridgeAltTreeXforms = new List<Transform3D>(80);
        var dwarfSpruceXforms = new List<Transform3D>(64);
        var juniperXforms = new List<Transform3D>(64);
        var boulderXforms = new List<Transform3D>(60);
        var iceSpireXforms = new List<Transform3D>(32);
        var fallenLogXforms = new List<Transform3D>(45);
        var mushroomXforms = new List<Transform3D>(100);
        var reedXforms = new List<Transform3D>(190);
        var flagstoneXforms = new List<Transform3D>(170);
        var wallRuinXforms = new List<Transform3D>(28);
        var sarcophagusXforms = new List<Transform3D>(16);
        var monolithXforms = new List<Transform3D>(24);
        var stumpXforms = new List<Transform3D>(30);

        var riftTrunksBody = new StaticBody3D { Name = "RiftTreeTrunksCollider", CollisionLayer = 1, CollisionMask = 1 };
        AddChild(riftTrunksBody);
        _extraNodes.Add(riftTrunksBody);

        // Pass 1: Canyon-skirt & lower-flank Nordic trees (never blocking corridor centers or boss/entry rings)
        int valleyTreesPlaced = 0;
        for (int attempt = 0; attempt < 2400 && valleyTreesPlaced < 260; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve < -3.8f || carve > 3.5f || IsNearRiftClearing(lx, lz))
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.64f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float scale = Mathf.Lerp(0.85f, 1.48f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float leanX = ((float)rng.NextDouble() - 0.5f) * 0.06f;
            float leanZ = ((float)rng.NextDouble() - 0.5f) * 0.06f;
            float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
            double roll = rng.NextDouble();

            string species = Plan.Biome switch
            {
                ChallengeBiomeKind.RuskaBloodWoods => roll < 0.40 ? GeneratedAssetLibrary.RuskaGoldenBirchTree
                    : roll < 0.75 ? GeneratedAssetLibrary.LaplandCandleSpruce
                    : roll < 0.95 ? GeneratedAssetLibrary.GnarledScotsPineTree
                    : GeneratedAssetLibrary.DeadMireSnagTree,
                ChallengeBiomeKind.MustanevaBlightFen => roll < 0.34 ? GeneratedAssetLibrary.LaplandCandleSpruce
                    : roll < 0.60 ? GeneratedAssetLibrary.DeadMireSnagTree
                    : roll < 0.82 ? GeneratedAssetLibrary.CorruptedBlightTree
                    : GeneratedAssetLibrary.GnarledScotsPineTree,
                ChallengeBiomeKind.FrozenTarnBasin => roll < 0.55 ? GeneratedAssetLibrary.LaplandCandleSpruce
                    : roll < 0.80 ? GeneratedAssetLibrary.SnowBentDwarfSpruce
                    : roll < 0.92 ? GeneratedAssetLibrary.GnarledScotsPineTree
                    : GeneratedAssetLibrary.DeadMireSnagTree,
                ChallengeBiomeKind.KontioGraniteRavine => roll < 0.45 ? GeneratedAssetLibrary.LaplandCandleSpruce
                    : roll < 0.77 ? GeneratedAssetLibrary.GnarledScotsPineTree
                    : roll < 0.92 ? GeneratedAssetLibrary.RuskaGoldenBirchTree
                    : GeneratedAssetLibrary.DeadMireSnagTree,
                _ => roll < 0.48 ? GeneratedAssetLibrary.LaplandCandleSpruce
                    : roll < 0.74 ? GeneratedAssetLibrary.SnowBentDwarfSpruce
                    : roll < 0.88 ? GeneratedAssetLibrary.DeadMireSnagTree
                    : GeneratedAssetLibrary.CorruptedBlightTree
            };

            bool isSpruce = species == GeneratedAssetLibrary.LaplandCandleSpruce;
            float glbScale = isSpruce ? scale * 0.92f : scale * 0.96f;
            float sink = isSpruce
                ? 0.55f + (slopeSin * 2.40f * glbScale)
                : 0.30f + (slopeSin * 1.45f * glbScale);
            Transform3D xform = new(
                Basis.FromEuler(new Vector3(leanX, yaw, leanZ)).Scaled(Vector3.One * glbScale),
                new Vector3(px, py - sink, pz));

            if (species == GeneratedAssetLibrary.RuskaGoldenBirchTree)
            {
                ruskaBirchXforms.Add(xform);
            }
            else if (species == GeneratedAssetLibrary.GnarledScotsPineTree)
            {
                scotsPineXforms.Add(xform);
            }
            else if (species == GeneratedAssetLibrary.DeadMireSnagTree)
            {
                deadSnagXforms.Add(xform);
            }
            else if (species == GeneratedAssetLibrary.CorruptedBlightTree)
            {
                blightTreeXforms.Add(xform);
            }
            else if (species == GeneratedAssetLibrary.SnowBentDwarfSpruce)
            {
                dwarfSpruceXforms.Add(xform);
            }
            else
            {
                candleSpruceXforms.Add(xform);
            }

            if (carve < 1.2f)
            {
                bool dwarfTree = species == GeneratedAssetLibrary.SnowBentDwarfSpruce;
                riftTrunksBody.AddChild(new CollisionShape3D
                {
                    Position = new Vector3(px, py + (dwarfTree ? 1.4f * scale : 2.1f), pz),
                    Shape = new CylinderShape3D
                    {
                        Radius = (dwarfTree ? 0.65f : 0.34f) * scale,
                        Height = dwarfTree ? 2.8f * scale : 4.6f
                    }
                });
            }

            valleyTreesPlaced++;
        }

        // Pass 2: Upper canyon ridge crest & wall flank silhouettes (no colliders, shadow-off)
        int ridgeTreesPlaced = 0;
        for (int attempt = 0; attempt < 1400 && ridgeTreesPlaced < 170; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius - 12f, PlayableRadius + 12f, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius - 12f, PlayableRadius + 12f, (float)rng.NextDouble());
            if ((lx * lx + lz * lz) > (ArenaHalfExtent - 10f) * (ArenaHalfExtent - 10f))
            {
                continue;
            }

            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve <= 3.5f || carve > 15.0f)
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.68f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float sc = Mathf.Lerp(0.85f, 1.38f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
            float sink = 0.95f + (slopeSin * 3.00f * sc);
            Transform3D xform = new(
                Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * sc),
                new Vector3(px, py - sink, pz));

            if (rng.NextDouble() < 0.65)
            {
                ridgeSpruceXforms.Add(xform);
            }
            else
            {
                ridgeAltTreeXforms.Add(xform);
            }

            ridgeTreesPlaced++;
        }

        // Pass 3: Understory dwarf spruces, arctic junipers, boulders, ice spires, reeds, flagstones, ruins & logs
        int understoryPlaced = 0;
        for (int attempt = 0; attempt < 1500 && understoryPlaced < 185; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve < -5.2f || carve > 3.2f || IsNearRiftClearing(lx, lz))
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.62f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float s = Mathf.Lerp(0.82f, 1.42f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
            float sink = 0.16f + (slopeSin * 0.85f * s);
            Transform3D xform = new(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - sink, pz));

            if (carve >= -3.6f && rng.NextDouble() < 0.42)
            {
                dwarfSpruceXforms.Add(xform);
                if (carve < 1.0f)
                {
                    riftTrunksBody.AddChild(new CollisionShape3D
                    {
                        Position = new Vector3(px, py + 1.3f * s, pz),
                        Shape = new CylinderShape3D { Radius = 0.62f * s, Height = 2.6f * s }
                    });
                }
            }
            else
            {
                juniperXforms.Add(xform);
            }

            understoryPlaced++;
        }

        // Pass 3b: Walk-through Frozen Reeds populating canyon corridor edges and fen pockets (no colliders)
        int reedsPlaced = 0;
        for (int attempt = 0; attempt < 1300 && reedsPlaced < 180; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve < -5.2f || carve > 2.4f || IsNearRiftClearing(lx, lz))
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.70f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float s = Mathf.Lerp(0.85f, 1.45f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            reedXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - 0.08f, pz)));
            reedsPlaced++;
        }

        int rocksPlaced = 0;
        bool icyBiome = Plan.Biome is ChallengeBiomeKind.FrozenTarnBasin or ChallengeBiomeKind.RoutamuuriFrostSanctum;
        for (int attempt = 0; attempt < 1100 && rocksPlaced < 90; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve < -3.4f || carve > 4.2f || IsNearRiftClearing(lx, lz))
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.58f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float s = Mathf.Lerp(0.85f, 1.45f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
            float sink = 0.28f + (slopeSin * 1.15f * s);
            Transform3D xform = new(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - sink, pz));

            if (icyBiome && rng.NextDouble() < 0.45)
            {
                iceSpireXforms.Add(xform);
            }
            else
            {
                boulderXforms.Add(xform);
            }

            if (carve < 1.0f)
            {
                riftTrunksBody.AddChild(new CollisionShape3D
                {
                    Position = new Vector3(px, py + 0.85f * s, pz),
                    Shape = new CylinderShape3D { Radius = 1.30f * s, Height = 2.0f * s }
                });
            }

            rocksPlaced++;
        }

        int floorPropsPlaced = 0;
        for (int attempt = 0; attempt < 1100 && floorPropsPlaced < 130; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve < -5.2f || carve > 1.8f || IsNearRiftClearing(lx, lz))
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.72f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            if (carve >= -3.6f && rng.NextDouble() < 0.30)
            {
                float s = Mathf.Lerp(0.85f, 1.25f, (float)rng.NextDouble());
                fallenLogXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - 0.14f, pz)));
                if (carve < 1.0f)
                {
                    riftTrunksBody.AddChild(new CollisionShape3D
                    {
                        Position = new Vector3(px, py + 0.45f * s, pz),
                        Rotation = new Vector3(0f, yaw, 0f),
                        Shape = new BoxShape3D { Size = new Vector3(3.8f * s, 0.9f * s, 1.3f * s) }
                    });
                }
            }
            else
            {
                float s = Mathf.Lerp(0.80f, 1.38f, (float)rng.NextDouble());
                mushroomXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - 0.08f, pz)));
            }

            floorPropsPlaced++;
        }

        // Pass 3c: Flush Walkable Sunken Nordic Flagstones along canyon causeway centers (no colliders)
        var flagstoneCenters = new List<Vector2>(170);
        for (int attempt = 0; attempt < 1500 && flagstoneXforms.Count < 160; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            if (ComputeCarveSignedDistance(lx, lz) > -3.0f)
            {
                continue;
            }

            Vector2 cand = new(lx, lz);
            bool spaced = true;
            for (int f = 0; f < flagstoneCenters.Count; f++)
            {
                if (flagstoneCenters[f].DistanceSquaredTo(cand) < 6.76f)
                {
                    spaced = false;
                    break;
                }
            }
            if (!spaced)
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.84f)
            {
                continue;
            }

            flagstoneCenters.Add(cand);
            float py = SampleHeight(px, pz);
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float stoneW = Mathf.Lerp(1.30f, 2.40f, (float)rng.NextDouble());
            float stoneL = Mathf.Lerp(1.00f, 1.80f, (float)rng.NextDouble());
            Vector3 up = normal.Normalized();
            Vector3 refFwd = MathF.Abs(up.Z) > 0.9f ? Vector3.Right : Vector3.Back;
            Vector3 right = up.Cross(refFwd).Normalized();
            Vector3 fwd = right.Cross(up).Normalized();
            Basis slabBasis = new Basis(right, up, fwd).Rotated(up, yaw).Scaled(new Vector3(stoneW, 0.16f, stoneL));
            flagstoneXforms.Add(new Transform3D(slabBasis, new Vector3(px, py + 0.01f, pz)));
        }

        if (flagstoneXforms.Count > 0)
        {
            var slabMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new BoxMesh { Size = Vector3.One },
                InstanceCount = flagstoneXforms.Count
            };
            for (int f = 0; f < flagstoneXforms.Count; f++)
            {
                slabMesh.SetInstanceTransform(f, flagstoneXforms[f]);
            }
            var slabMmi = new MultiMeshInstance3D
            {
                Name = "RiftSunkenFlagstones",
                Multimesh = slabMesh,
                MaterialOverride = NordicPbrLibrary.MossyGraniteRock,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(slabMmi);
            _extraNodes.Add(slabMmi);
        }

        // Pass 3d: Ancient Barrow Ruins & Monoliths along corridor flanks (crumbled walls, sarcophagi, runestones, stumps)
        int ruinsPlaced = 0;
        for (int attempt = 0; attempt < 950 && ruinsPlaced < 86; attempt++)
        {
            float lx = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float lz = Mathf.Lerp(-PlayableRadius, PlayableRadius, (float)rng.NextDouble());
            float carve = ComputeCarveSignedDistance(lx, lz);
            if (carve < -2.6f || carve > 2.4f || IsNearRiftClearing(lx, lz))
            {
                continue;
            }

            float px = ArenaCenterX + lx;
            float pz = ArenaCenterZ + lz;
            Vector3 normal = SampleNormal(px, pz);
            if (normal.Y < 0.72f)
            {
                continue;
            }

            float py = SampleHeight(px, pz);
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
            int pick = ruinsPlaced % 6;
            if (pick is 0 or 1 && wallRuinXforms.Count < 24)
            {
                float s = Mathf.Lerp(0.78f, 1.18f, (float)rng.NextDouble());
                float sink = 0.22f + slopeSin * 0.90f * s;
                wallRuinXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - sink, pz)));
                if (carve < 1.0f)
                {
                    riftTrunksBody.AddChild(new CollisionShape3D
                    {
                        Position = new Vector3(px, py + 1.1f * s, pz),
                        Rotation = new Vector3(0f, yaw, 0f),
                        Shape = new BoxShape3D { Size = new Vector3(3.2f * s, 2.2f * s, 1.1f * s) }
                    });
                }
            }
            else if (pick == 2 && sarcophagusXforms.Count < 14)
            {
                float s = Mathf.Lerp(0.85f, 1.10f, (float)rng.NextDouble());
                float sink = 0.14f + slopeSin * 0.75f * s;
                sarcophagusXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - sink, pz)));
                if (carve < 1.0f)
                {
                    riftTrunksBody.AddChild(new CollisionShape3D
                    {
                        Position = new Vector3(px, py + 0.7f * s, pz),
                        Rotation = new Vector3(0f, yaw, 0f),
                        Shape = new BoxShape3D { Size = new Vector3(1.5f * s, 1.4f * s, 2.7f * s) }
                    });
                }
            }
            else if (pick == 3 && monolithXforms.Count < 22)
            {
                float s = Mathf.Lerp(0.85f, 1.20f, (float)rng.NextDouble());
                float sink = 0.20f + slopeSin * 0.80f * s;
                monolithXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - sink, pz)));
                if (carve < 1.0f)
                {
                    riftTrunksBody.AddChild(new CollisionShape3D
                    {
                        Position = new Vector3(px, py + 1.8f * s, pz),
                        Shape = new CylinderShape3D { Radius = 0.85f * s, Height = 3.6f * s }
                    });
                }
            }
            else if (stumpXforms.Count < 26)
            {
                float s = Mathf.Lerp(0.80f, 1.25f, (float)rng.NextDouble());
                stumpXforms.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(px, py - 0.12f, pz)));
            }

            ruinsPlaced++;
        }

        string ridgeAltAsset = Plan.Biome == ChallengeBiomeKind.MustanevaBlightFen
            ? GeneratedAssetLibrary.DeadMireSnagTree
            : GeneratedAssetLibrary.GnarledScotsPineTree;

        void AddBatchedProps(string assetId, List<Transform3D> xforms, string namePrefix, GeometryInstance3D.ShadowCastingSetting shadows)
        {
            if (xforms.Count == 0)
            {
                return;
            }

            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                assetId, xforms, namePrefix, shadows))
            {
                AddChild(batch);
                _extraNodes.Add(batch);
            }
        }

        AddBatchedProps(GeneratedAssetLibrary.LaplandCandleSpruce, candleSpruceXforms, "RiftCandleSpruceBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.GnarledScotsPineTree, scotsPineXforms, "RiftScotsPineBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.RuskaGoldenBirchTree, ruskaBirchXforms, "RiftRuskaBirchBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.DeadMireSnagTree, deadSnagXforms, "RiftDeadSnagBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.CorruptedBlightTree, blightTreeXforms, "RiftBlightTreeBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.LaplandCandleSpruce, ridgeSpruceXforms, "RiftRidgeSpruceBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(ridgeAltAsset, ridgeAltTreeXforms, "RiftRidgeAltBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(GeneratedAssetLibrary.SnowBentDwarfSpruce, dwarfSpruceXforms, "RiftDwarfSpruceBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(GeneratedAssetLibrary.ArcticJuniperBush, juniperXforms, "RiftJuniperBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(GeneratedAssetLibrary.MossyGraniteBoulderCluster, boulderXforms, "RiftBouldersBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.JaggedPermafrostIceSpire, iceSpireXforms, "RiftIceSpiresBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.FallenMossyPineLog, fallenLogXforms, "RiftFallenLogsBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(GeneratedAssetLibrary.GlowingFrostMushroomCluster, mushroomXforms, "RiftFrostMushroomsBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(GeneratedAssetLibrary.FrozenReedCluster, reedXforms, "RiftFrozenReedsBatched", GeometryInstance3D.ShadowCastingSetting.Off);
        AddBatchedProps(GeneratedAssetLibrary.CrumbledStoneWallRuin, wallRuinXforms, "RiftWallRuinsBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.CarvedDraugrSarcophagus, sarcophagusXforms, "RiftSarcophagiBatched", GeometryInstance3D.ShadowCastingSetting.On);
        string monolithAsset = icyBiome
            ? GeneratedAssetLibrary.ShatteredFrostMonolith
            : Plan.Biome == ChallengeBiomeKind.MustanevaBlightFen
                ? GeneratedAssetLibrary.CryptSkullPillar
                : GeneratedAssetLibrary.SeitaRunestone;
        AddBatchedProps(monolithAsset, monolithXforms, "RiftMonolithsBatched", GeometryInstance3D.ShadowCastingSetting.On);
        AddBatchedProps(GeneratedAssetLibrary.AncientHollowOakStump, stumpXforms, "RiftOakStumpsBatched", GeometryInstance3D.ShadowCastingSetting.Off);
    }

    private void SpawnDungeonEnemies()
    {
        EnsureLayoutBuilt();
        Node host = LaplandWorldBuilder.Instance ?? GetParent() ?? (Node)this;
        var rng = new Random(Plan.Seed ^ 0x1337);
        int[] pool = Plan.MobArchetypeIds.Length > 0
            ? Plan.MobArchetypeIds
            : new[] { (int)EnemyArchetype.RabidTimberWolf, (int)EnemyArchetype.OutlawHighwayman, (int)EnemyArchetype.VikingRaider };

        for (int i = 0; i < Plan.MobCount; i++)
        {
            Vector2 cOff = _packCentersLocal[i % _packCentersLocal.Count];
            float ang = (float)rng.NextDouble() * Mathf.Tau;
            float rad = Mathf.Lerp(1.2f, 4.2f, (float)rng.NextDouble());
            float lx = cOff.X + MathF.Cos(ang) * rad;
            float lz = cOff.Y + MathF.Sin(ang) * rad;
            if (ComputeCarveSignedDistance(lx, lz) > -3.2f)
            {
                lx = cOff.X;
                lz = cOff.Y;
            }
            float ex = ArenaCenterX + lx;
            float ez = ArenaCenterZ + lz;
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

        // Guarding Yellow Rare Boss hidden in its Sanctum Alcove until discovered!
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

    private static void AddPropMeshTo(Node3D targetParent, Mesh mesh, Material mat, Vector3 pos, bool withCollider)
    {
        targetParent.AddChild(new MeshInstance3D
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
        targetParent.AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = shape });
    }

    private static float DistancePointToSegment2D(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.0001f)
        {
            return p.DistanceTo(a);
        }

        float t = Mathf.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
