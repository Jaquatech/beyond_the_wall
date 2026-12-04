using System;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using Godot;
using TokisanGames;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Procedurally constructs the Lapland Frontier 3D world: Terrain3D (in GPU mode) + Jolt Physics collision mesh,
/// Rovakylä Frontier Camp with Blacksmith Forge, Nordic Red Pines, Granite Boulders,
/// the monumental Routamuuri Wall &amp; Iron Gate, and enemy/boss spawns.
/// </summary>
public partial class LaplandWorldBuilder : Node3D
{
    private const float TerrainMinX = -248f;
    private const float TerrainMaxX = 248f;
    private const float TerrainMinZ = -760f;
    private const float TerrainMaxZ = 80f;
    private const float GridStep = 3.0f;
    private const float CrucibleCenterZ = -685f;
    private const float RoutamuuriWallZ = -725f;

    private Node3D? _gateLeftPivot;
    private Node3D? _gateRightPivot;
    private CollisionShape3D? _gateBlockerCollider;
    private StandardMaterial3D? _gateRuneMaterial;
    private bool _subscribedToSession;

    /// <summary>Singleton instance for world queries and gate triggers.</summary>
    public static LaplandWorldBuilder? Instance { get; private set; }

    /// <summary>Player spawn and respawn point inside Rovakylä Frontier Camp.</summary>
    public Vector3 TownSpawnPoint { get; private set; }

    /// <summary>World position of the Rovakylä Blacksmith Forge &amp; Anvil.</summary>
    public Vector3 ForgeWorldPosition { get; private set; }

    /// <summary>True once the Routamuuri double iron gates have been opened.</summary>
    public bool IsGateOpen { get; private set; }

    /// <summary>Initializes spawn/forge coordinates deterministically even prior to entering the scene tree.</summary>
    public LaplandWorldBuilder()
    {
        TownSpawnPoint = new Vector3(0f, SampleLaplandHeight(0f, 2f) + 0.1f, 2f);
        ForgeWorldPosition = new Vector3(7.5f, SampleLaplandHeight(7.5f, -3.5f), -3.5f);
    }

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        Instance = this;
        TownSpawnPoint = new Vector3(0f, SampleLaplandHeight(0f, 2f) + 0.1f, 2f);
        ForgeWorldPosition = new Vector3(7.5f, SampleLaplandHeight(7.5f, -3.5f), -3.5f);

        bool hasGpu = RenderingServer.GetRenderingDevice() != null;
        bool terrain3DActive = false;

        if (hasGpu)
        {
            terrain3DActive = TryBuildTerrain3D();
        }

        BuildPhysicsAndFallbackTerrain(renderVisibleMesh: !terrain3DActive);
        BuildRovakylaCamp();
        BuildZoneSignposts();
        BuildBanditPassAndFenLandmarks();
        BuildNordicForestAndBoulders();
        BuildGateCrucibleArena();
        BuildRoutamuuriWallAndGate();
        SpawnFrontierEnemies();

        if (GameSession.Instance is not null)
        {
            GameSession.Instance.SessionStarted += OnSessionStarted;
            _subscribedToSession = true;
            if (GameSession.Instance.ActiveCharacter?.GateTrialCompleted == true)
            {
                OpenRoutamuuriGateImmediate();
            }
        }
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_subscribedToSession && GameSession.Instance is not null)
        {
            GameSession.Instance.SessionStarted -= OnSessionStarted;
            _subscribedToSession = false;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Returns true when the player position is within interaction distance of the Rovakylä Blacksmith Forge.
    /// </summary>
    public bool IsPlayerNearForge(Vector3 playerPos, float radius = 4.5f)
    {
        float dx = playerPos.X - ForgeWorldPosition.X;
        float dz = playerPos.Z - ForgeWorldPosition.Z;
        float horizontalDist = MathF.Sqrt(dx * dx + dz * dz);
        return horizontalDist <= radius && MathF.Abs(playerPos.Y - ForgeWorldPosition.Y) <= 3.0f;
    }

    /// <summary>
    /// Returns the localized Act I Lapland sub-zone label and recommended enemy level bracket for a world position.
    /// </summary>
    public string GetSubZoneLabelAt(Vector3 worldPos)
    {
        if (worldPos.Z < -728f)
        {
            return "Beyond the Routamuuri (Lv 20+)";
        }
        if (worldPos.Z <= -540f)
        {
            return "Routamuuri Approaches (Lv 16–20)";
        }
        if (worldPos.Z <= -340f)
        {
            return "Mustaneva Frozen Fen (Lv 10–15)";
        }
        if (worldPos.Z <= -140f)
        {
            return "Kainuu Bandit Pass (Lv 5–9)";
        }
        return "Rovakylä Homestead (Lv 1–4)";
    }

    /// <summary>
    /// Center X coordinate of the winding Lapland valley trail at a given north-south Z coordinate.
    /// </summary>
    private static float GetRoadCenterX(float z)
    {
        if (z >= -28f || z <= -640f)
        {
            return 0f;
        }

        float entry = SmoothStep(-28f, -95f, z);
        float exit = 1.0f - SmoothStep(-560f, -640f, z);
        float envelope = entry * exit;
        float wave = MathF.Sin(((-z - 28f) / 612f) * Mathf.Tau) * 28.0f;
        return wave * envelope;
    }

    /// <summary>
    /// Deterministic Lapland Frontier heightfield shared by Terrain3D, Jolt physics collision, props, and AI.
    /// Sculpted into 4 sub-zones with transverse hills blocking direct sightline from Rovakylä to the Wall.
    /// </summary>
    public float SampleLaplandHeight(float x, float z)
    {
        float roadX = GetRoadCenterX(z);
        float distFromRoad = MathF.Abs(x - roadX);

        // Rolling Lapland hills.
        float hills =
            MathF.Sin(x * 0.042f) * MathF.Cos(z * 0.038f) * 2.2f +
            MathF.Sin(x * 0.11f + 1.1f) * MathF.Sin(z * 0.095f - 0.6f) * 0.85f +
            MathF.Cos((x + z) * 0.025f) * 1.1f;

        // North-south valley elevation profile across the 4 sub-zones:
        // Zone A gentle rise -> Zone B Kainuu ridge saddle -> Zone C sunken Mustaneva Fen -> Zone D climb to Crucible.
        float gentleNorth = SmoothStep(-25f, -145f, z) * 2.6f;
        float riseZoneB = MathF.Exp(-MathF.Pow((z + 215f) / 85f, 2f)) * 7.5f;
        float fenDip = MathF.Exp(-MathF.Pow((z + 440f) / 85f, 2f)) * -2.2f;
        float approachClimb = SmoothStep(-510f, -665f, z) * 7.4f;
        float baseElevation = gentleNorth + riseZoneB + fenDip + approachClimb;

        // Flanking valley walls east & west of the winding pass.
        float flankAbs = MathF.Max(0f, distFromRoad - 13.5f);
        float valleyFlanks = MathF.Pow(flankAbs / 28f, 1.38f) * 6.5f;

        // Transverse Lapland ridges off the winding pass blocking direct sightline from Rovakylä to the Wall.
        float ridgeBandB = MathF.Exp(-MathF.Pow((z + 205f) / 56f, 2f));
        float sightlineRidgeB = ridgeBandB * SmoothStep(9.0f, 20.0f, distFromRoad) * 14.5f;

        float ridgeBandC = MathF.Exp(-MathF.Pow((z + 455f) / 58f, 2f));
        float sightlineRidgeC = ridgeBandC * SmoothStep(9.5f, 21.0f, distFromRoad) * 13.0f;

        // Southern ridge behind Rovakylä Camp.
        float southRidge = z > 24f ? MathF.Pow((z - 24f) / 18f, 1.4f) * 6.5f : 0f;

        float rawHeight = baseElevation + hills + valleyFlanks + sightlineRidgeB + sightlineRidgeC + southRidge;

        // Smooth walkable trail dampening along the winding valley road.
        float trailMask = 1.0f - SmoothStep(4.5f, 10.5f, distFromRoad);
        float trailTarget = baseElevation + MathF.Sin(z * 0.04f) * 0.25f;
        rawHeight = Mathf.Lerp(rawHeight, trailTarget, trailMask * 0.82f);

        // Flat Rovakylä Homestead plateau around (0, 0).
        float campDist = MathF.Sqrt(x * x + z * z);
        float campBlend = 1.0f - SmoothStep(19f, 30f, campDist);
        rawHeight = Mathf.Lerp(rawHeight, 0.0f, campBlend);

        // Flat Gate Crucible Arena plateau around (0, -685).
        float crucibleDist = MathF.Sqrt(x * x + (z - CrucibleCenterZ) * (z - CrucibleCenterZ));
        float crucibleBlend = 1.0f - SmoothStep(18.5f, 29.0f, crucibleDist);
        rawHeight = Mathf.Lerp(rawHeight, 10.0f, crucibleBlend);

        // Northern Routamuuri permafrost wall ridge behind Z = -716 (keeping central gateway passable).
        if (z < -716f)
        {
            float wallFactor = SmoothStep(-716f, -734f, z);
            float gatePassMask = SmoothStep(5.5f, 13.0f, MathF.Abs(x));
            rawHeight = Mathf.Lerp(rawHeight, MathF.Max(rawHeight, 10.0f + wallFactor * 14.0f * gatePassMask), wallFactor);
            if (MathF.Abs(x) <= 6.5f)
            {
                rawHeight = Mathf.Lerp(rawHeight, 10.0f, wallFactor * 0.92f);
            }
        }

        return rawHeight;
    }

    /// <summary>
    /// Unlocks and smoothly swings open the monumental double iron doors of the Routamuuri Gate.
    /// </summary>
    public void OpenRoutamuuriGate()
    {
        if (IsGateOpen)
        {
            return;
        }

        IsGateOpen = true;

        if (_gateBlockerCollider is not null && IsInstanceValid(_gateBlockerCollider))
        {
            _gateBlockerCollider.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        }

        if (_gateRuneMaterial is not null)
        {
            _gateRuneMaterial.AlbedoColor = new Color(0.95f, 0.80f, 0.28f);
            _gateRuneMaterial.Emission = new Color(1.0f, 0.78f, 0.24f);
            _gateRuneMaterial.EmissionEnergyMultiplier = 2.6f;
        }

        if (!IsInsideTree())
        {
            OpenRoutamuuriGateImmediate();
            return;
        }

        if (_gateLeftPivot is not null && IsInstanceValid(_gateLeftPivot))
        {
            Tween leftTween = CreateTween();
            leftTween.TweenProperty(_gateLeftPivot, "rotation:y", Mathf.DegToRad(82f), 2.2)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Cubic);
        }

        if (_gateRightPivot is not null && IsInstanceValid(_gateRightPivot))
        {
            Tween rightTween = CreateTween();
            rightTween.TweenProperty(_gateRightPivot, "rotation:y", Mathf.DegToRad(-82f), 2.2)
                .SetEase(Tween.EaseType.Out)
                .SetTrans(Tween.TransitionType.Cubic);
        }
    }

    private void OpenRoutamuuriGateImmediate()
    {
        IsGateOpen = true;
        if (_gateBlockerCollider is not null && IsInstanceValid(_gateBlockerCollider))
        {
            _gateBlockerCollider.Disabled = true;
        }
        if (_gateLeftPivot is not null && IsInstanceValid(_gateLeftPivot))
        {
            _gateLeftPivot.Rotation = new Vector3(0f, Mathf.DegToRad(82f), 0f);
        }
        if (_gateRightPivot is not null && IsInstanceValid(_gateRightPivot))
        {
            _gateRightPivot.Rotation = new Vector3(0f, Mathf.DegToRad(-82f), 0f);
        }
        if (_gateRuneMaterial is not null)
        {
            _gateRuneMaterial.AlbedoColor = new Color(0.95f, 0.80f, 0.28f);
            _gateRuneMaterial.Emission = new Color(1.0f, 0.78f, 0.24f);
        }
    }

    private void OnSessionStarted()
    {
        if (GameSession.Instance?.ActiveCharacter?.GateTrialCompleted == true)
        {
            OpenRoutamuuriGate();
        }
    }

    private bool TryBuildTerrain3D()
    {
        try
        {
            Terrain3D terrain = Terrain3D.Instantiate();
            if (terrain is null)
            {
                return false;
            }

            terrain.Name = "LaplandTerrain3D";
            terrain.RegionSize = Terrain3D.RegionSizeEnum.Size256;
            terrain.FreeEditorTextures = false;
            terrain.CollisionMode = Terrain3DCollision.CollisionMode.Disabled;
            AddChild(terrain);

            Terrain3DMaterial material = terrain.Material ?? Terrain3DMaterial.Instantiate();
            material.AutoShaderEnabled = true;
            material.MacroVariationEnabled = true;
            material.DualScalingEnabled = true;
            material.WorldBackground = Terrain3DMaterial.WorldBackgroundEnum.Flat;
            terrain.Material = material;

            Terrain3DAssets assets = terrain.Assets ?? Terrain3DAssets.Instantiate();
            ConfigureProceduralTerrainTextures(assets);
            terrain.Assets = assets;

            Terrain3DData data = terrain.Data;
            Vector2I[] regionCoords =
            {
                new(-1, -3),
                new(0, -3),
                new(-1, -2),
                new(0, -2),
                new(-1, -1),
                new(0, -1),
                new(-1, 0),
                new(0, 0)
            };

            const int regionSize = 256;
            foreach (Vector2I loc in regionCoords)
            {
                Terrain3DRegion region = data.AddRegionBlank(loc, update: false);
                if (region is null)
                {
                    continue;
                }

                Image? heightMap = region.HeightMap;
                Image? colorMap = region.ColorMap;
                int baseX = loc.X * regionSize;
                int baseZ = loc.Y * regionSize;

                for (int pz = 0; pz < regionSize; pz++)
                {
                    float worldZ = baseZ + pz;
                    for (int px = 0; px < regionSize; px++)
                    {
                        float worldX = baseX + px;
                        float h = SampleLaplandHeight(worldX, worldZ);
                        Color tint = SampleTerrainTint(worldX, worldZ, h);

                        if (heightMap is not null)
                        {
                            heightMap.SetPixel(px, pz, new Color(h, 0f, 0f, 1f));
                        }
                        if (colorMap is not null)
                        {
                            colorMap.SetPixel(px, pz, new Color(tint.R, tint.G, tint.B, 0.55f));
                        }
                    }
                }

                if (heightMap is not null)
                {
                    region.SetMap(Terrain3DRegion.MapType.Height, heightMap);
                }
                if (colorMap is not null)
                {
                    region.SetMap(Terrain3DRegion.MapType.Color, colorMap);
                }

                region.CalcHeightRange();
                region.Modified = true;
            }

            data.CalcHeightRange(recursive: true);
            data.UpdateMaps(Terrain3DRegion.MapType.Max, allRegions: true, generateMipmaps: true);
            material.Update((long)Terrain3DMaterial.UpdateFlags.FullRebuild);
            return true;
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[LaplandWorldBuilder] Terrain3D setup fell back to PBR mesh: {ex.Message}");
            return false;
        }
    }

    private static void ConfigureProceduralTerrainTextures(Terrain3DAssets assets)
    {
        assets.ClearTextures(update: false);

        Terrain3DTextureAsset mossTex = CreateProceduralTerrainTexture(
            id: 0,
            name: "Nordic Pine Moss",
            seed: 101,
            frequency: 0.045f,
            baseColor: new Color(0.19f, 0.24f, 0.14f),
            detailColor: new Color(0.28f, 0.22f, 0.14f),
            roughness: 0.90,
            uvScale: 0.09);

        Terrain3DTextureAsset graniteTex = CreateProceduralTerrainTexture(
            id: 1,
            name: "Lapland Granite",
            seed: 202,
            frequency: 0.065f,
            baseColor: new Color(0.24f, 0.26f, 0.29f),
            detailColor: new Color(0.38f, 0.40f, 0.44f),
            roughness: 0.78,
            uvScale: 0.07);

        Terrain3DTextureAsset snowTex = CreateProceduralTerrainTexture(
            id: 2,
            name: "Arctic Frost Snow",
            seed: 303,
            frequency: 0.035f,
            baseColor: new Color(0.78f, 0.85f, 0.92f),
            detailColor: new Color(0.92f, 0.95f, 0.99f),
            roughness: 0.65,
            uvScale: 0.08);

        assets.SetTextureAsset(0, mossTex);
        assets.SetTextureAsset(1, graniteTex);
        assets.SetTextureAsset(2, snowTex);
        assets.UpdateTextureList();
    }

    private static Terrain3DTextureAsset CreateProceduralTerrainTexture(
        long id,
        string name,
        int seed,
        float frequency,
        Color baseColor,
        Color detailColor,
        double roughness,
        double uvScale)
    {
        const int size = 256;
        FastNoiseLite noise = new FastNoiseLite
        {
            Seed = seed,
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = frequency,
            FractalOctaves = 4
        };

        Image albedoImg = Image.CreateEmpty(size, size, useMipmaps: false, Image.Format.Rgba8);
        Image normalImg = Image.CreateEmpty(size, size, useMipmaps: false, Image.Format.Rgba8);

        float[,] heights = new float[size, size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Toroidal sampling so procedural tile borders blend smoothly.
                float nx = MathF.Sin((x / (float)size) * Mathf.Tau) * 28f;
                float ny = MathF.Cos((x / (float)size) * Mathf.Tau) * 28f;
                float nz = MathF.Sin((y / (float)size) * Mathf.Tau) * 28f;
                float n = noise.GetNoise3D(nx, ny, nz) * 0.5f + 0.5f;
                heights[x, y] = n;

                Color c = baseColor.Lerp(detailColor, n);
                albedoImg.SetPixel(x, y, new Color(c.R, c.G, c.B, Mathf.Clamp(n, 0.1f, 0.9f)));
            }
        }

        for (int y = 0; y < size; y++)
        {
            int ym = (y - 1 + size) % size;
            int yp = (y + 1) % size;
            for (int x = 0; x < size; x++)
            {
                int xm = (x - 1 + size) % size;
                int xp = (x + 1) % size;

                float dx = (heights[xp, y] - heights[xm, y]) * 2.2f;
                float dy = (heights[x, yp] - heights[x, ym]) * 2.2f;
                Vector3 normal = new Vector3(-dx, -dy, 1.0f).Normalized();

                normalImg.SetPixel(x, y, new Color(
                    normal.X * 0.5f + 0.5f,
                    normal.Y * 0.5f + 0.5f,
                    normal.Z * 0.5f + 0.5f,
                    (float)roughness));
            }
        }

        albedoImg.GenerateMipmaps();
        normalImg.GenerateMipmaps();

        Terrain3DTextureAsset asset = Terrain3DTextureAsset.Instantiate();
        asset.Id = id;
        asset.Name = name;
        asset.AlbedoTexture = ImageTexture.CreateFromImage(albedoImg);
        asset.NormalTexture = ImageTexture.CreateFromImage(normalImg);
        asset.Roughness = roughness;
        asset.UvScale = uvScale;
        asset.NormalDepth = 0.85;
        return asset;
    }

    private void BuildPhysicsAndFallbackTerrain(bool renderVisibleMesh)
    {
        int cols = Mathf.RoundToInt((TerrainMaxX - TerrainMinX) / GridStep);
        int rows = Mathf.RoundToInt((TerrainMaxZ - TerrainMinZ) / GridStep);
        int vertCount = (cols + 1) * (rows + 1);

        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Color[] colors = new Color[vertCount];
        Vector2[] uvs = new Vector2[vertCount];

        for (int rz = 0; rz <= rows; rz++)
        {
            float z = TerrainMinZ + rz * GridStep;
            for (int cx = 0; cx <= cols; cx++)
            {
                float x = TerrainMinX + cx * GridStep;
                float h = SampleLaplandHeight(x, z);
                int idx = rz * (cols + 1) + cx;

                vertices[idx] = new Vector3(x, h, z);
                normals[idx] = SampleLaplandNormal(x, z);
                colors[idx] = SampleTerrainTint(x, z, h);
                uvs[idx] = new Vector2(cx / (float)cols, rz / (float)rows);
            }
        }

        int[] indices = new int[cols * rows * 6];
        int ptr = 0;
        for (int rz = 0; rz < rows; rz++)
        {
            for (int cx = 0; cx < cols; cx++)
            {
                int i0 = rz * (cols + 1) + cx;
                int i1 = i0 + 1;
                int i2 = i0 + (cols + 1);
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
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        ArrayMesh terrainMesh = new ArrayMesh();
        terrainMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        StaticBody3D groundBody = new StaticBody3D
        {
            Name = "LaplandTerrainCollisionBody",
            CollisionLayer = 1u | 16u,
            CollisionMask = 1u
        };
        AddChild(groundBody);

        CollisionShape3D groundShape = new CollisionShape3D
        {
            Name = "LaplandTerrainCollider",
            Shape = terrainMesh.CreateTrimeshShape()
        };
        groundBody.AddChild(groundShape);

        if (renderVisibleMesh)
        {
            MeshInstance3D fallbackMesh = new MeshInstance3D
            {
                Name = "LaplandFallbackTerrainMesh",
                Mesh = terrainMesh,
                MaterialOverride = new StandardMaterial3D
                {
                    VertexColorUseAsAlbedo = true,
                    Roughness = 0.88f,
                    Metallic = 0.02f
                }
            };
            AddChild(fallbackMesh);
        }
    }

    private Vector3 SampleLaplandNormal(float x, float z)
    {
        const float eps = 0.75f;
        float hL = SampleLaplandHeight(x - eps, z);
        float hR = SampleLaplandHeight(x + eps, z);
        float hD = SampleLaplandHeight(x, z - eps);
        float hU = SampleLaplandHeight(x, z + eps);
        return new Vector3(hL - hR, 2f * eps, hD - hU).Normalized();
    }

    private static Color SampleTerrainTint(float x, float z, float height)
    {
        // Camp dirt & gravel around origin.
        float campDist = MathF.Sqrt(x * x + z * z);
        if (campDist < 18.5f)
        {
            return new Color(0.42f, 0.36f, 0.28f);
        }

        // Winding muddy/frost frontier trail.
        float roadDist = MathF.Abs(x - GetRoadCenterX(z));
        if (roadDist < 4.5f && z < 0f && z > RoutamuuriWallZ + 4f)
        {
            Color dirtRoad = new Color(0.38f, 0.33f, 0.27f);
            Color frostRoad = new Color(0.56f, 0.61f, 0.68f);
            return dirtRoad.Lerp(frostRoad, SmoothStep(-460f, -640f, z));
        }

        // Sub-zone ground biome tinting.
        Color baseBiomeColor;
        if (z > -140f)
        {
            baseBiomeColor = new Color(0.24f, 0.32f, 0.20f); // Rovakylä pine moss
        }
        else if (z > -340f)
        {
            baseBiomeColor = new Color(0.27f, 0.29f, 0.19f); // Kainuu highland heather & granite
        }
        else if (z > -540f)
        {
            baseBiomeColor = new Color(0.18f, 0.22f, 0.20f); // Mustaneva frozen peat bog
        }
        else
        {
            baseBiomeColor = new Color(0.34f, 0.38f, 0.42f); // Routamuuri rocky approaches
        }

        // Arctic frost & snow on high ridges and northern approaches.
        float snowFactor = Mathf.Clamp((height - 9.5f) / 7.0f, 0f, 1f);
        if (z < -520f)
        {
            snowFactor = Mathf.Max(snowFactor, SmoothStep(-520f, -660f, z) * 0.88f);
        }

        Color arcticSnow = new Color(0.84f, 0.90f, 0.96f);
        return baseBiomeColor.Lerp(arcticSnow, snowFactor);
    }

    private void BuildRovakylaCamp()
    {
        Node3D campRoot = new Node3D { Name = "RovakylaFrontierCamp" };
        AddChild(campRoot);

        StandardMaterial3D timberMat = new StandardMaterial3D { AlbedoColor = new Color(0.34f, 0.22f, 0.13f), Roughness = 0.88f };
        StandardMaterial3D stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.30f, 0.33f), Roughness = 0.82f };
        StandardMaterial3D ironMat = new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.23f, 0.26f), Metallic = 0.85f, Roughness = 0.35f };
        StandardMaterial3D emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.38f, 0.08f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.42f, 0.08f),
            EmissionEnergyMultiplier = 3.2f
        };

        // Central Campfire at (0, h, -4.5).
        float fireY = SampleLaplandHeight(0f, -4.5f);
        Node3D campfire = new Node3D { Name = "Campfire", Position = new Vector3(0f, fireY, -4.5f) };
        campRoot.AddChild(campfire);

        for (int i = 0; i < 8; i++)
        {
            float angle = i * (Mathf.Tau / 8f);
            AddStaticBoxOrMesh(campfire, new SphereMesh { Radius = 0.28f }, stoneMat,
                new Vector3(MathF.Cos(angle) * 0.95f, 0.14f, MathF.Sin(angle) * 0.95f), withCollider: false);
        }
        AddStaticBoxOrMesh(campfire, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.65f, Height = 0.24f }, emberMat, new Vector3(0f, 0.12f, 0f), withCollider: false);
        AddStaticBoxOrMesh(campfire, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.09f, Height = 1.2f }, timberMat, new Vector3(0f, 0.22f, 0f), new Vector3(1.25f, 0.4f, 0f), withCollider: false);
        AddStaticBoxOrMesh(campfire, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.09f, Height = 1.2f }, timberMat, new Vector3(0f, 0.22f, 0f), new Vector3(1.25f, -0.7f, 0f), withCollider: false);

        campfire.AddChild(new OmniLight3D
        {
            Name = "CampfireLight",
            LightColor = new Color(1.0f, 0.56f, 0.20f),
            LightEnergy = 3.0f,
            OmniRange = 16.0f,
            Position = new Vector3(0f, 1.35f, 0f)
        });

        // Town Blacksmith Forge & Anvil at ForgeWorldPosition.
        Node3D forgeNode = new Node3D { Name = "RovakylaBlacksmithForge", Position = ForgeWorldPosition };
        campRoot.AddChild(forgeNode);

        // Stone Forge Hearth & Chimney.
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(2.4f, 1.3f, 1.8f) }, stoneMat, new Vector3(1.6f, 0.65f, 0f), withCollider: true);
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(1.1f, 2.8f, 1.1f) }, stoneMat, new Vector3(2.1f, 2.0f, 0f), withCollider: true);
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(1.1f, 0.35f, 1.0f) }, emberMat, new Vector3(1.2f, 1.28f, 0f), withCollider: false);
        forgeNode.AddChild(new OmniLight3D
        {
            Name = "ForgeHearthLight",
            LightColor = new Color(1.0f, 0.46f, 0.12f),
            LightEnergy = 3.2f,
            OmniRange = 11.0f,
            Position = new Vector3(0.8f, 1.8f, 0f)
        });

        // Blacksmith Anvil.
        AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.48f, Height = 0.65f }, timberMat, new Vector3(-0.35f, 0.32f, 0f), withCollider: true);
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(0.85f, 0.38f, 0.42f) }, ironMat, new Vector3(-0.35f, 0.82f, 0f), withCollider: true);
        AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.16f, Height = 0.45f }, ironMat, new Vector3(-0.88f, 0.86f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);

        Label3D forgeLabel = new Label3D
        {
            Name = "ForgePromptLabel",
            Text = "Rovakylä Forge — Salvage & Craft [F]",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 32,
            OutlineSize = 7,
            PixelSize = 0.0075f,
            Modulate = new Color(1.0f, 0.82f, 0.36f),
            OutlineModulate = new Color(0.04f, 0.03f, 0.02f, 0.95f),
            Position = new Vector3(0.15f, 2.35f, 0f)
        };
        forgeNode.AddChild(forgeLabel);

        // Timber Palisade ring around Rovakylä Camp (leaving north & south trail exits open).
        const float palisadeRadius = 18.2f;
        const int stakeCount = 46;
        for (int i = 0; i < stakeCount; i++)
        {
            float angle = i * (Mathf.Tau / stakeCount);
            float px = MathF.Cos(angle) * palisadeRadius;
            float pz = MathF.Sin(angle) * palisadeRadius;

            // Keep wide north gate opening (Z < -12, |X| < 5.5).
            if (pz < -11f && MathF.Abs(px) < 5.5f)
            {
                continue;
            }

            float py = SampleLaplandHeight(px, pz);
            float stakeHeight = 3.2f + ((i % 3) * 0.35f);
            AddStaticBoxOrMesh(
                campRoot,
                new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.24f, Height = stakeHeight },
                timberMat,
                new Vector3(px, py + stakeHeight * 0.5f, pz),
                withCollider: true);
        }

        // Camp North Exit Watch-Pillars with torches.
        foreach (int side in new[] { -1, 1 })
        {
            float gx = side * 5.6f;
            float gz = -16.5f;
            float gy = SampleLaplandHeight(gx, gz);
            AddStaticBoxOrMesh(campRoot, new BoxMesh { Size = new Vector3(1.1f, 4.4f, 1.1f) }, timberMat, new Vector3(gx, gy + 2.2f, gz), withCollider: true);
            AddStaticBoxOrMesh(campRoot, new SphereMesh { Radius = 0.25f }, emberMat, new Vector3(gx, gy + 4.55f, gz), withCollider: false);
            campRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.55f, 0.18f),
                LightEnergy = 2.2f,
                OmniRange = 10f,
                Position = new Vector3(gx, gy + 4.7f, gz)
            });
        }

        // Rustic timber shelter awning in west camp.
        float shelterY = SampleLaplandHeight(-9.5f, 3.0f);
        AddStaticBoxOrMesh(campRoot, new BoxMesh { Size = new Vector3(4.2f, 0.22f, 3.2f) }, timberMat, new Vector3(-9.5f, shelterY + 2.6f, 3.0f), new Vector3(0.18f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(campRoot, new BoxMesh { Size = new Vector3(0.28f, 2.7f, 0.28f) }, timberMat, new Vector3(-11.2f, shelterY + 1.35f, 1.7f), withCollider: true);
        AddStaticBoxOrMesh(campRoot, new BoxMesh { Size = new Vector3(0.28f, 2.7f, 0.28f) }, timberMat, new Vector3(-7.8f, shelterY + 1.35f, 1.7f), withCollider: true);
    }

    private void BuildZoneSignposts()
    {
        Node3D signsRoot = new Node3D { Name = "ZoneSignposts" };
        AddChild(signsRoot);

        StandardMaterial3D postMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.18f, 0.10f), Roughness = 0.90f };
        StandardMaterial3D boardMat = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.24f, 0.14f), Roughness = 0.85f };

        (float z, float xOffset, string text, Color tint)[] signposts =
        {
            (-26f, 5.2f, "Rovakylä Homestead (Lv 1–4)\nNorth: Timber Wolves & Bears", new Color(0.75f, 0.95f, 0.68f)),
            (-138f, 5.4f, "Kainuu Bandit Pass (Lv 5–9)\nHighwaymen & Highland Grizzlies", new Color(1.0f, 0.84f, 0.42f)),
            (-338f, -5.4f, "Mustaneva Frozen Fen (Lv 10–15)\nWolverines, Cultists & Virvatuli", new Color(0.55f, 0.88f, 1.0f)),
            (-538f, 5.4f, "Routamuuri Approaches (Lv 16–20)\nRime-Sworn Vanguard Ahead", new Color(1.0f, 0.62f, 0.34f)),
            (-654f, 5.8f, "Gate Crucible Arena\nVorna, Iron-Antlered Warden [Lv 20]", new Color(1.0f, 0.38f, 0.34f))
        };

        foreach ((float sz, float xOff, string labelText, Color tint) in signposts)
        {
            float sx = GetRoadCenterX(sz) + xOff;
            float sy = SampleLaplandHeight(sx, sz);

            Node3D signNode = new Node3D { Position = new Vector3(sx, sy, sz) };
            signsRoot.AddChild(signNode);

            AddStaticBoxOrMesh(signNode, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.14f, Height = 2.6f }, postMat,
                new Vector3(0f, 1.3f, 0f), withCollider: true);
            AddStaticBoxOrMesh(signNode, new BoxMesh { Size = new Vector3(2.2f, 0.85f, 0.14f) }, boardMat,
                new Vector3(0f, 2.25f, 0f), withCollider: false);

            Label3D signLabel = new Label3D
            {
                Name = "SignpostLabel",
                Text = labelText,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = false,
                FontSize = 28,
                OutlineSize = 6,
                PixelSize = 0.0072f,
                Modulate = tint,
                OutlineModulate = new Color(0.03f, 0.02f, 0.02f, 0.95f),
                Position = new Vector3(0f, 3.15f, 0f)
            };
            signNode.AddChild(signLabel);
        }
    }

    private void BuildBanditPassAndFenLandmarks()
    {
        Node3D landmarkRoot = new Node3D { Name = "BanditPassAndFenLandmarks" };
        AddChild(landmarkRoot);

        StandardMaterial3D timberMat = new StandardMaterial3D { AlbedoColor = new Color(0.32f, 0.20f, 0.12f), Roughness = 0.88f };
        StandardMaterial3D stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.26f, 0.28f, 0.31f), Roughness = 0.85f };
        StandardMaterial3D emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.40f, 0.10f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.44f, 0.10f),
            EmissionEnergyMultiplier = 3.0f
        };
        StandardMaterial3D wispMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.35f, 0.92f, 1.0f)
        };

        // Bandit Pass outposts: campfires + spiked timber barricades in Zone B (Z = -195 & -268).
        (float z, float offsetX)[] banditOutposts =
        {
            (-195f, 6.2f),
            (-268f, -6.4f)
        };

        foreach ((float oz, float oxOff) in banditOutposts)
        {
            float ox = GetRoadCenterX(oz) + oxOff;
            float oy = SampleLaplandHeight(ox, oz);
            Node3D outpost = new Node3D { Position = new Vector3(ox, oy, oz) };
            landmarkRoot.AddChild(outpost);

            AddStaticBoxOrMesh(outpost, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.65f, Height = 0.22f }, emberMat,
                new Vector3(0f, 0.11f, 0f), withCollider: false);
            AddStaticBoxOrMesh(outpost, new BoxMesh { Size = new Vector3(1.1f, 0.85f, 1.1f) }, timberMat,
                new Vector3(1.8f, 0.42f, -1.2f), new Vector3(0f, 0.35f, 0f), withCollider: true);

            outpost.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.54f, 0.18f),
                LightEnergy = 2.6f,
                OmniRange = 14.0f,
                Position = new Vector3(0f, 1.25f, 0f)
            });

            // Spiked timber barricades flanking the pass trail.
            float sideSign = oxOff >= 0f ? -1f : 1f;
            float barX = GetRoadCenterX(oz) + sideSign * 6.5f;
            float barY = SampleLaplandHeight(barX, oz);
            AddStaticBoxOrMesh(landmarkRoot, new BoxMesh { Size = new Vector3(3.8f, 1.35f, 0.55f) }, timberMat,
                new Vector3(barX, barY + 0.68f, oz), new Vector3(0f, sideSign * 0.32f, 0f), withCollider: true);
            AddStaticBoxOrMesh(landmarkRoot, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.14f, Height = 2.1f }, timberMat,
                new Vector3(barX - 0.8f, barY + 0.9f, oz + 0.3f), new Vector3(0.45f, 0f, 0.2f), withCollider: false);
            AddStaticBoxOrMesh(landmarkRoot, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.14f, Height = 2.1f }, timberMat,
                new Vector3(barX + 0.8f, barY + 0.9f, oz + 0.3f), new Vector3(0.45f, 0f, -0.2f), withCollider: false);
        }

        // Additional timber barricade at the Kainuu Pass crest (Z = -230).
        float crestX = GetRoadCenterX(-230f) + 6.8f;
        float crestY = SampleLaplandHeight(crestX, -230f);
        AddStaticBoxOrMesh(landmarkRoot, new BoxMesh { Size = new Vector3(4.2f, 1.45f, 0.6f) }, stoneMat,
            new Vector3(crestX, crestY + 0.72f, -230f), new Vector3(0f, -0.28f, 0f), withCollider: true);

        // Mustaneva Frozen Fen eerie blue corpse-lights (Virvatuli) in Zone C (Z = -355 .. -525).
        Random wispRng = new Random(1944);
        for (int i = 0; i < 14; i++)
        {
            float wz = Mathf.Lerp(-525f, -355f, i / 13f);
            float roadX = GetRoadCenterX(wz);
            float side = (i % 2 == 0 ? 1f : -1f) * Mathf.Lerp(7.5f, 24f, (float)wispRng.NextDouble());
            float wx = roadX + side;
            float wy = SampleLaplandHeight(wx, wz) + Mathf.Lerp(1.2f, 2.2f, (float)wispRng.NextDouble());

            AddStaticBoxOrMesh(landmarkRoot, new SphereMesh { Radius = 0.22f }, wispMat,
                new Vector3(wx, wy, wz), withCollider: false);

            if (i % 2 == 0)
            {
                landmarkRoot.AddChild(new OmniLight3D
                {
                    LightColor = new Color(0.28f, 0.84f, 1.0f),
                    LightEnergy = 2.0f,
                    OmniRange = 13.0f,
                    Position = new Vector3(wx, wy + 0.25f, wz)
                });
            }
        }
    }

    private void BuildNordicForestAndBoulders()
    {
        Node3D natureRoot = new Node3D { Name = "NordicForestAndBoulders" };
        AddChild(natureRoot);

        StandardMaterial3D barkMat = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.19f, 0.11f), Roughness = 0.90f };
        StandardMaterial3D birchBarkMat = new StandardMaterial3D { AlbedoColor = new Color(0.78f, 0.77f, 0.72f), Roughness = 0.84f };
        StandardMaterial3D pineMat = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.23f, 0.14f), Roughness = 0.85f };
        StandardMaterial3D birchLeafMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.42f, 0.18f), Roughness = 0.82f };
        StandardMaterial3D frostedPineMat = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.36f, 0.33f), Roughness = 0.82f };
        StandardMaterial3D deadBarkMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.29f, 0.31f), Roughness = 0.92f };
        StandardMaterial3D graniteMat = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.29f, 0.32f), Roughness = 0.86f };

        Random rng = new Random(1939);

        // ~350 Nordic Red Pines, Birch groves, & Dead Frost-Pines distributed across the 840m valley.
        int treesPlaced = 0;
        for (int attempt = 0; attempt < 1600 && treesPlaced < 350; attempt++)
        {
            float tz = Mathf.Lerp(-708f, 56f, (float)rng.NextDouble());
            float roadX = GetRoadCenterX(tz);
            float tx = roadX + Mathf.Lerp(-145f, 145f, (float)rng.NextDouble());
            tx = Mathf.Clamp(tx, -218f, 218f);

            if (IsInProtectedClearZone(tx, tz))
            {
                continue;
            }

            float ty = SampleLaplandHeight(tx, tz);
            float scale = Mathf.Lerp(0.85f, 1.55f, (float)rng.NextDouble());

            Node3D tree = new Node3D { Position = new Vector3(tx, ty, tz) };
            natureRoot.AddChild(tree);

            bool isFenDeadTree = tz <= -340f && tz > -540f && rng.NextDouble() < 0.58;
            bool isApproachDeadTree = tz <= -540f && rng.NextDouble() < 0.28;

            if (isFenDeadTree || isApproachDeadTree)
            {
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.11f * scale, BottomRadius = 0.26f * scale, Height = 5.4f * scale }, deadBarkMat,
                    new Vector3(0f, 2.7f * scale, 0f), withCollider: true);
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.11f * scale, Height = 2.0f * scale }, deadBarkMat,
                    new Vector3(0.55f * scale, 3.9f * scale, 0f), new Vector3(0f, 0f, -0.78f), withCollider: false);
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.10f * scale, Height = 1.8f * scale }, deadBarkMat,
                    new Vector3(-0.50f * scale, 4.4f * scale, 0.25f * scale), new Vector3(0.35f, 0f, 0.82f), withCollider: false);
            }
            else if (tz > -135f && rng.NextDouble() < 0.26)
            {
                // Nordic Silver Birch in Rovakylä Homestead meadows.
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.14f * scale, BottomRadius = 0.24f * scale, Height = 4.2f * scale }, birchBarkMat,
                    new Vector3(0f, 2.1f * scale, 0f), withCollider: true);
                AddStaticBoxOrMesh(tree, new SphereMesh { Radius = 1.85f * scale }, birchLeafMat,
                    new Vector3(0f, 4.6f * scale, 0f), withCollider: false);
            }
            else
            {
                Material foliageMat = tz < -360f ? frostedPineMat : pineMat;
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.18f * scale, BottomRadius = 0.32f * scale, Height = 4.6f * scale }, barkMat,
                    new Vector3(0f, 2.3f * scale, 0f), withCollider: true);
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 2.05f * scale, Height = 3.2f * scale }, foliageMat,
                    new Vector3(0f, 4.0f * scale, 0f), withCollider: false);
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 1.60f * scale, Height = 2.7f * scale }, foliageMat,
                    new Vector3(0f, 5.6f * scale, 0f), withCollider: false);
                AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 1.05f * scale, Height = 2.1f * scale }, foliageMat,
                    new Vector3(0f, 7.0f * scale, 0f), withCollider: false);
            }

            treesPlaced++;
        }

        // ~160 Granite Boulders distributed across the 840m valley.
        int bouldersPlaced = 0;
        for (int attempt = 0; attempt < 720 && bouldersPlaced < 160; attempt++)
        {
            float bz = Mathf.Lerp(-712f, 52f, (float)rng.NextDouble());
            float roadX = GetRoadCenterX(bz);
            float bx = roadX + Mathf.Lerp(-135f, 135f, (float)rng.NextDouble());
            bx = Mathf.Clamp(bx, -214f, 214f);

            if (IsInProtectedClearZone(bx, bz))
            {
                continue;
            }

            float by = SampleLaplandHeight(bx, bz);
            float sx = Mathf.Lerp(1.3f, 3.8f, (float)rng.NextDouble());
            float sy = Mathf.Lerp(0.95f, 2.6f, (float)rng.NextDouble());
            float sz = Mathf.Lerp(1.3f, 3.6f, (float)rng.NextDouble());
            Vector3 rot = new Vector3(
                (float)rng.NextDouble() * 0.35f,
                (float)rng.NextDouble() * Mathf.Tau,
                (float)rng.NextDouble() * 0.35f);

            AddStaticBoxOrMesh(
                natureRoot,
                new BoxMesh { Size = new Vector3(sx, sy, sz) },
                graniteMat,
                new Vector3(bx, by + sy * 0.35f, bz),
                rot,
                withCollider: true);

            bouldersPlaced++;
        }
    }

    private void BuildGateCrucibleArena()
    {
        Node3D arenaRoot = new Node3D { Name = "GateCrucibleArena" };
        AddChild(arenaRoot);

        StandardMaterial3D stoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.22f, 0.26f), Roughness = 0.85f };
        StandardMaterial3D frostRuneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.84f, 1.0f),
            EmissionEnabled = true,
            Emission = new Color(0.28f, 0.84f, 1.0f),
            EmissionEnergyMultiplier = 2.2f
        };

        const float arenaRadius = 18.0f;
        const int monolithCount = 8;
        for (int i = 0; i < monolithCount; i++)
        {
            float angle = i * (Mathf.Tau / monolithCount) + 0.38f;
            float mx = MathF.Cos(angle) * arenaRadius;
            float mz = CrucibleCenterZ + MathF.Sin(angle) * arenaRadius;
            float my = SampleLaplandHeight(mx, mz);

            // Leave north/south approach passages open.
            if (MathF.Abs(mx) < 4.8f)
            {
                continue;
            }

            AddStaticBoxOrMesh(arenaRoot, new BoxMesh { Size = new Vector3(1.5f, 4.6f, 1.2f) }, stoneMat,
                new Vector3(mx, my + 2.2f, mz), new Vector3(0f, -angle, 0f), withCollider: true);
            AddStaticBoxOrMesh(arenaRoot, new BoxMesh { Size = new Vector3(0.35f, 2.2f, 1.3f) }, frostRuneMat,
                new Vector3(mx, my + 2.4f, mz), new Vector3(0f, -angle, 0f), withCollider: false);
        }
    }

    private void BuildRoutamuuriWallAndGate()
    {
        Node3D wallRoot = new Node3D { Name = "RoutamuuriPermafrostWall" };
        AddChild(wallRoot);

        StandardMaterial3D blackStoneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.11f, 0.13f, 0.16f),
            Roughness = 0.78f,
            Metallic = 0.15f
        };
        StandardMaterial3D frostCapMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.76f, 0.86f, 0.94f),
            Roughness = 0.65f
        };
        StandardMaterial3D darkIronMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.16f, 0.17f, 0.20f),
            Metallic = 0.88f,
            Roughness = 0.34f
        };
        _gateRuneMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.86f, 1.0f),
            EmissionEnabled = true,
            Emission = new Color(0.28f, 0.86f, 1.0f),
            EmissionEnergyMultiplier = 2.6f
        };

        float gateGroundY = SampleLaplandHeight(0f, RoutamuuriWallZ);

        // Left & Right monumental wall curtains spanning X = -225..-5.2 and X = +5.2..+225.
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(219.8f, 24f, 7.0f) }, blackStoneMat, new Vector3(-115.1f, gateGroundY + 12f, RoutamuuriWallZ), withCollider: true);
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(219.8f, 24f, 7.0f) }, blackStoneMat, new Vector3(115.1f, gateGroundY + 12f, RoutamuuriWallZ), withCollider: true);

        // Frost-crusted battlements on top of the wall.
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(220f, 1.5f, 7.4f) }, frostCapMat, new Vector3(-115.1f, gateGroundY + 24.4f, RoutamuuriWallZ), withCollider: false);
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(220f, 1.5f, 7.4f) }, frostCapMat, new Vector3(115.1f, gateGroundY + 24.4f, RoutamuuriWallZ), withCollider: false);

        // Twin Gate Bastion Towers & Overhead Archway.
        foreach (int side in new[] { -1, 1 })
        {
            float tx = side * 6.8f;
            AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(4.2f, 28f, 8.6f) }, blackStoneMat, new Vector3(tx, gateGroundY + 14f, RoutamuuriWallZ), withCollider: true);
            AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(4.6f, 1.6f, 9.0f) }, frostCapMat, new Vector3(tx, gateGroundY + 28.4f, RoutamuuriWallZ), withCollider: false);
            AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(0.45f, 8.0f, 0.45f) }, _gateRuneMaterial, new Vector3(side * 4.7f, gateGroundY + 5.2f, RoutamuuriWallZ + 4.4f), withCollider: false);

            wallRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.28f, 0.85f, 1.0f),
                LightEnergy = 3.2f,
                OmniRange = 16f,
                Position = new Vector3(side * 4.8f, gateGroundY + 5.5f, RoutamuuriWallZ + 5.5f)
            });
        }

        // Gate Lintel Archway above Z = -725 (clearance height 9.5m).
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(11.0f, 14.5f, 7.2f) }, blackStoneMat, new Vector3(0f, gateGroundY + 16.75f, RoutamuuriWallZ), withCollider: true);

        // Double Iron Gate Doors (Left pivot at X=-4.7, Right pivot at X=+4.7).
        _gateLeftPivot = new Node3D { Name = "RoutamuuriDoorLeftPivot", Position = new Vector3(-4.7f, gateGroundY, RoutamuuriWallZ) };
        _gateRightPivot = new Node3D { Name = "RoutamuuriDoorRightPivot", Position = new Vector3(4.7f, gateGroundY, RoutamuuriWallZ) };
        wallRoot.AddChild(_gateLeftPivot);
        wallRoot.AddChild(_gateRightPivot);

        BuildIronDoorLeaf(_gateLeftPivot, offsetDir: 1f, darkIronMat, _gateRuneMaterial);
        BuildIronDoorLeaf(_gateRightPivot, offsetDir: -1f, darkIronMat, _gateRuneMaterial);

        // Invisible gate blocker collider while closed.
        StaticBody3D gateBlocker = new StaticBody3D
        {
            Name = "RoutamuuriGateBlocker",
            CollisionLayer = 1,
            CollisionMask = 1,
            Position = new Vector3(0f, gateGroundY + 4.75f, RoutamuuriWallZ)
        };
        wallRoot.AddChild(gateBlocker);

        _gateBlockerCollider = new CollisionShape3D
        {
            Name = "GateBlockerShape",
            Shape = new BoxShape3D { Size = new Vector3(9.6f, 9.5f, 1.4f) }
        };
        gateBlocker.AddChild(_gateBlockerCollider);

        // Distant northern horizon landmark light beyond the gate.
        wallRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.55f, 0.82f, 1.0f),
            LightEnergy = 2.6f,
            OmniRange = 22f,
            Position = new Vector3(0f, gateGroundY + 6.0f, RoutamuuriWallZ - 10f)
        });
    }

    private static void BuildIronDoorLeaf(
        Node3D pivot,
        float offsetDir,
        Material ironMat,
        Material runeMat)
    {
        float centerX = offsetDir * 2.35f;
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(4.65f, 9.4f, 0.55f) }, ironMat, new Vector3(centerX, 4.7f, 0f), withCollider: false);
        // Horizontal iron brace bars.
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(4.7f, 0.45f, 0.75f) }, ironMat, new Vector3(centerX, 2.2f, 0f), withCollider: false);
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(4.7f, 0.45f, 0.75f) }, ironMat, new Vector3(centerX, 6.8f, 0f), withCollider: false);
        // Glowing frost-rune sigil bar.
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(0.45f, 4.2f, 0.82f) }, runeMat, new Vector3(centerX, 4.6f, 0f), withCollider: false);
    }

    private void SpawnFrontierEnemies()
    {
        Node3D enemiesRoot = new Node3D { Name = "FrontierEnemies" };
        AddChild(enemiesRoot);

        // Safe Camp Training Dummy inside Rovakylä Homestead.
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.TrainingDummy, 1, -7.2f, -4.8f, canRespawn: true);

        // --- Zone A: Rovakylä Homestead Outskirts (Lv 1–4, Z = -35 .. -135) [10 enemies] ---
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 1, -38f, -6.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 2, -45f, 7.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 2, -56f, -8.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 3, -64f, 4.5f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 3, -78f, -9.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 3, -86f, 8.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 4, -98f, -5.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RabidTimberWolf, 4, -104f, 6.0f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.KontioBear, 4, -118f, -7.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.KontioBear, 4, -128f, 8.0f);

        // --- Zone B: Kainuu Bandit Pass (Lv 5–9, Z = -145 .. -330) [13 enemies] ---
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 5, -152f, -6.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 5, -162f, 6.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 6, -176f, 0.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 6, -184f, -8.5f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 6, -196f, 3.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 7, -206f, -5.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 7, -220f, 5.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.KontioBear, 8, -236f, -9.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 8, -252f, 4.0f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 8, -268f, -3.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 9, -284f, 6.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.OutlawHighwayman, 9, -302f, -5.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.AhmaWolverine, 9, -320f, 7.5f);

        // --- Zone C: Mustaneva Frozen Fen (Lv 10–15, Z = -345 .. -530) [13 enemies] ---
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.AhmaWolverine, 10, -352f, -6.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.AhmaWolverine, 10, -365f, 7.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.AhmaWolverine, 11, -380f, -4.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.KontioBear, 11, -395f, 8.5f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 11, -412f, -6.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 12, -425f, 5.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.AhmaWolverine, 12, -438f, -8.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 12, -452f, 4.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.AhmaWolverine, 13, -465f, -5.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 13, -478f, 7.0f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 14, -495f, -6.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 14, -508f, 6.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 15, -522f, 0.0f);

        // --- Zone D: Routamuuri Approaches & Crucible (Lv 16–20, Z = -550 .. -685) [9 enemies] ---
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 16, -554f, -6.0f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 16, -566f, 6.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.KontioBear, 16, -580f, -8.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.KontioBear, 17, -592f, 8.0f);

        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 17, -608f, -5.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.LouhiCultist, 18, -616f, 5.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 18, -628f, -4.5f);
        SpawnEnemyAlongRoad(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 19, -642f, 4.5f);

        // Gate Trial Boss stationed in the Gate Crucible Arena (Z = -685).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.VornaGateWarden, 20, 0f, CrucibleCenterZ, canRespawn: false);
    }

    private void SpawnEnemyAlongRoad(
        Node3D parent,
        EnemyArchetype archetype,
        int level,
        float z,
        float xOffsetFromRoad,
        bool canRespawn = true)
    {
        float x = GetRoadCenterX(z) + xOffsetFromRoad;
        SpawnEnemyAt(parent, archetype, level, x, z, canRespawn);
    }

    private void SpawnEnemyAt(
        Node3D parent,
        EnemyArchetype archetype,
        int level,
        float x,
        float z,
        bool canRespawn = true)
    {
        float y = SampleLaplandHeight(x, z);
        EnemyAgent3D enemy = EnemyAgent3D.Create(archetype, level, new Vector3(x, y, z), canRespawn);
        parent.AddChild(enemy);
    }

    private static bool IsInProtectedClearZone(float x, float z)
    {
        float campDist = MathF.Sqrt(x * x + z * z);
        if (campDist < 22.5f)
        {
            return true;
        }

        // Keep winding frontier valley trail clear.
        float roadDist = MathF.Abs(x - GetRoadCenterX(z));
        if (roadDist < 7.4f && z <= -12f && z >= RoutamuuriWallZ - 14f)
        {
            return true;
        }

        // Keep Gate Crucible Arena clear.
        float crucibleDist = MathF.Sqrt(x * x + (z - CrucibleCenterZ) * (z - CrucibleCenterZ));
        if (crucibleDist < 20.5f)
        {
            return true;
        }

        // Keep Routamuuri wall corridor clear.
        if (z < RoutamuuriWallZ + 9f)
        {
            return true;
        }

        return false;
    }

    private static void AddStaticBoxOrMesh(
        Node3D parent,
        Mesh mesh,
        Material material,
        Vector3 position,
        Vector3? rotationEuler = null,
        bool withCollider = false)
    {
        MeshInstance3D meshInstance = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
            Rotation = rotationEuler ?? Vector3.Zero
        };
        parent.AddChild(meshInstance);

        if (!withCollider)
        {
            return;
        }

        Shape3D? shape = mesh switch
        {
            BoxMesh box => new BoxShape3D { Size = box.Size },
            CylinderMesh cyl => new CylinderShape3D { Radius = MathF.Max(cyl.TopRadius, cyl.BottomRadius), Height = cyl.Height },
            SphereMesh sph => new SphereShape3D { Radius = sph.Radius },
            _ => null
        };

        if (shape is null)
        {
            return;
        }

        StaticBody3D body = new StaticBody3D
        {
            CollisionLayer = 1,
            CollisionMask = 1,
            Position = position,
            Rotation = rotationEuler ?? Vector3.Zero
        };
        parent.AddChild(body);
        body.AddChild(new CollisionShape3D { Shape = shape });
    }

    private static float SmoothStep(float edge0, float edge1, float value)
    {
        float t = Mathf.Clamp((value - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
