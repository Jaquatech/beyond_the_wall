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
    private const float TerrainMinX = -126f;
    private const float TerrainMaxX = 126f;
    private const float TerrainMinZ = -156f;
    private const float TerrainMaxZ = 44f;
    private const float GridStep = 2.0f;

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
    /// Deterministic Lapland Frontier heightfield shared by Terrain3D, Jolt physics collision, props, and AI.
    /// </summary>
    public float SampleLaplandHeight(float x, float z)
    {
        // Rolling Lapland hills.
        float hills =
            MathF.Sin(x * 0.055f) * MathF.Cos(z * 0.048f) * 2.1f +
            MathF.Sin(x * 0.13f + 1.1f) * MathF.Sin(z * 0.11f - 0.6f) * 0.85f +
            MathF.Cos((x + z) * 0.032f) * 1.15f;

        // Northward climb toward the Gate Crucible and Routamuuri gorge.
        float northSlope = Mathf.Clamp((-z - 22f) / 88f, 0f, 1f) * 4.0f;

        // Flanking valley walls east & west.
        float flankAbs = MathF.Max(0f, MathF.Abs(x) - 28f);
        float valleyFlanks = MathF.Pow(flankAbs / 28f, 1.55f) * 5.2f;

        // Southern ridge behind Rovakylä Camp.
        float southRidge = z > 18f ? MathF.Pow((z - 18f) / 16f, 1.4f) * 4.8f : 0f;

        float rawHeight = northSlope + hills + valleyFlanks + southRidge;

        // Smooth trail dampening along central north path (|x| < 9).
        float trailMask = 1.0f - SmoothStep(4.0f, 10.5f, MathF.Abs(x));
        float trailTarget = northSlope + MathF.Sin(z * 0.05f) * 0.25f;
        rawHeight = Mathf.Lerp(rawHeight, trailTarget, trailMask * 0.65f);

        // Flat Rovakylä Frontier Camp plateau around (0, 0).
        float campDist = MathF.Sqrt(x * x + z * z);
        float campBlend = 1.0f - SmoothStep(18f, 28f, campDist);
        rawHeight = Mathf.Lerp(rawHeight, 0.0f, campBlend);

        // Flat Gate Crucible Arena plateau around (0, -120).
        float crucibleDist = MathF.Sqrt(x * x + (z + 120f) * (z + 120f));
        float crucibleBlend = 1.0f - SmoothStep(17.5f, 26.5f, crucibleDist);
        rawHeight = Mathf.Lerp(rawHeight, 4.0f, crucibleBlend);

        // Northern Routamuuri permafrost wall ridge behind Z = -134 (keeping the central gateway passable).
        if (z < -132f)
        {
            float wallFactor = SmoothStep(-132f, -148f, z);
            float gatePassMask = SmoothStep(5.5f, 12.0f, MathF.Abs(x));
            rawHeight = Mathf.Lerp(rawHeight, MathF.Max(rawHeight, 4.0f + wallFactor * 11.5f * gatePassMask), wallFactor);
            if (MathF.Abs(x) <= 6.5f)
            {
                rawHeight = Mathf.Lerp(rawHeight, 4.0f, wallFactor * 0.9f);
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
            CollisionLayer = 1,
            CollisionMask = 1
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
        if (campDist < 17.5f)
        {
            return new Color(0.40f, 0.34f, 0.26f);
        }

        // Northward muddy road.
        if (MathF.Abs(x) < 4.5f && z < 0f && z > -136f)
        {
            return new Color(0.36f, 0.32f, 0.27f);
        }

        // Frost & Arctic snow in northern crucible & elevated ridges.
        float snowFactor = Mathf.Clamp((height - 4.2f) / 4.5f, 0f, 1f);
        if (z < -102f)
        {
            snowFactor = Mathf.Max(snowFactor, SmoothStep(-102f, -126f, z) * 0.85f);
        }

        Color pineMoss = new Color(0.24f, 0.30f, 0.19f);
        Color arcticSnow = new Color(0.84f, 0.90f, 0.96f);
        return pineMoss.Lerp(arcticSnow, snowFactor);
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

    private void BuildNordicForestAndBoulders()
    {
        Node3D natureRoot = new Node3D { Name = "NordicForestAndBoulders" };
        AddChild(natureRoot);

        StandardMaterial3D barkMat = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.19f, 0.11f), Roughness = 0.90f };
        StandardMaterial3D pineMat = new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.23f, 0.14f), Roughness = 0.85f };
        StandardMaterial3D frostedPineMat = new StandardMaterial3D { AlbedoColor = new Color(0.24f, 0.36f, 0.33f), Roughness = 0.82f };
        StandardMaterial3D graniteMat = new StandardMaterial3D { AlbedoColor = new Color(0.27f, 0.29f, 0.32f), Roughness = 0.86f };

        Random rng = new Random(1939);

        // 115 Nordic Red Pines.
        int treesPlaced = 0;
        for (int attempt = 0; attempt < 420 && treesPlaced < 115; attempt++)
        {
            float tx = Mathf.Lerp(-82f, 82f, (float)rng.NextDouble());
            float tz = Mathf.Lerp(-130f, 28f, (float)rng.NextDouble());

            if (IsInProtectedClearZone(tx, tz))
            {
                continue;
            }

            float ty = SampleLaplandHeight(tx, tz);
            float scale = Mathf.Lerp(0.85f, 1.45f, (float)rng.NextDouble());
            Material foliageMat = tz < -85f ? frostedPineMat : pineMat;

            Node3D tree = new Node3D { Position = new Vector3(tx, ty, tz) };
            natureRoot.AddChild(tree);

            AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.18f * scale, BottomRadius = 0.32f * scale, Height = 4.6f * scale }, barkMat,
                new Vector3(0f, 2.3f * scale, 0f), withCollider: true);
            AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.15f, BottomRadius = 2.05f * scale, Height = 3.2f * scale }, foliageMat,
                new Vector3(0f, 4.0f * scale, 0f), withCollider: false);
            AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 1.60f * scale, Height = 2.7f * scale }, foliageMat,
                new Vector3(0f, 5.6f * scale, 0f), withCollider: false);
            AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 1.05f * scale, Height = 2.1f * scale }, foliageMat,
                new Vector3(0f, 7.0f * scale, 0f), withCollider: false);

            treesPlaced++;
        }

        // 65 Granite Boulders.
        int bouldersPlaced = 0;
        for (int attempt = 0; attempt < 260 && bouldersPlaced < 65; attempt++)
        {
            float bx = Mathf.Lerp(-76f, 76f, (float)rng.NextDouble());
            float bz = Mathf.Lerp(-133f, 25f, (float)rng.NextDouble());

            if (IsInProtectedClearZone(bx, bz))
            {
                continue;
            }

            float by = SampleLaplandHeight(bx, bz);
            float sx = Mathf.Lerp(1.2f, 3.2f, (float)rng.NextDouble());
            float sy = Mathf.Lerp(0.9f, 2.2f, (float)rng.NextDouble());
            float sz = Mathf.Lerp(1.2f, 3.0f, (float)rng.NextDouble());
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

        const float arenaRadius = 17.5f;
        const int monolithCount = 8;
        for (int i = 0; i < monolithCount; i++)
        {
            float angle = i * (Mathf.Tau / monolithCount) + 0.38f;
            float mx = MathF.Cos(angle) * arenaRadius;
            float mz = -120f + MathF.Sin(angle) * arenaRadius;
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

        float gateGroundY = SampleLaplandHeight(0f, -140f);

        // Left & Right monumental wall curtains spanning X = -85..-5.2 and X = +5.2..+85.
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(79.8f, 22f, 6.2f) }, blackStoneMat, new Vector3(-45.1f, gateGroundY + 11f, -140f), withCollider: true);
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(79.8f, 22f, 6.2f) }, blackStoneMat, new Vector3(45.1f, gateGroundY + 11f, -140f), withCollider: true);

        // Frost-crusted battlements on top of the wall.
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(80f, 1.4f, 6.6f) }, frostCapMat, new Vector3(-45.1f, gateGroundY + 22.4f, -140f), withCollider: false);
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(80f, 1.4f, 6.6f) }, frostCapMat, new Vector3(45.1f, gateGroundY + 22.4f, -140f), withCollider: false);

        // Twin Gate Bastion Towers & Overhead Archway.
        foreach (int side in new[] { -1, 1 })
        {
            float tx = side * 6.8f;
            AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(4.2f, 26f, 8.2f) }, blackStoneMat, new Vector3(tx, gateGroundY + 13f, -140f), withCollider: true);
            AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(4.6f, 1.6f, 8.6f) }, frostCapMat, new Vector3(tx, gateGroundY + 26.4f, -140f), withCollider: false);
            AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(0.45f, 8.0f, 0.45f) }, _gateRuneMaterial, new Vector3(side * 4.7f, gateGroundY + 5.2f, -135.8f), withCollider: false);

            wallRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.28f, 0.85f, 1.0f),
                LightEnergy = 3.0f,
                OmniRange = 14f,
                Position = new Vector3(side * 4.8f, gateGroundY + 5.5f, -134.5f)
            });
        }

        // Gate Lintel Archway above Z = -140 (clearance height 9.5m).
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(11.0f, 12.5f, 6.4f) }, blackStoneMat, new Vector3(0f, gateGroundY + 15.75f, -140f), withCollider: true);

        // Double Iron Gate Doors (Left pivot at X=-4.7, Right pivot at X=+4.7).
        _gateLeftPivot = new Node3D { Name = "RoutamuuriDoorLeftPivot", Position = new Vector3(-4.7f, gateGroundY, -140f) };
        _gateRightPivot = new Node3D { Name = "RoutamuuriDoorRightPivot", Position = new Vector3(4.7f, gateGroundY, -140f) };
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
            Position = new Vector3(0f, gateGroundY + 4.75f, -140f)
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
            Position = new Vector3(0f, gateGroundY + 6.0f, -148f)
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

        // Camp Training Dummy inside Rovakylä Camp.
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.TrainingDummy, 1, -7.2f, -4.8f, canRespawn: true);

        // Pack 1: Southern Pine Wolves (Lv 2-3).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 2, -13f, -33f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 3, -9f, -38f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 3, -17f, -40f);

        // Pack 2: Eastern Pine Wolves (Lv 4-5).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 4, 14f, -46f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 4, 18f, -51f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 5, 11f, -54f);

        // Pack 3: Frontier Trail Highwaymen (Lv 5-7).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 5, -7.5f, -64f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 6, 6.5f, -67f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 7, 0f, -72f);

        // Pack 4: Northern Ridge Brigands (Lv 8-10).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 8, 15f, -82f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 9, 10f, -88f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 10, -13f, -85f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RabidTimberWolf, 5, -9f, -89f);

        // Elite Vanguard before Crucible: Rime-Sworn General (Lv 12) + Escorts.
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 12, 0f, -98f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 10, -5.5f, -96f);
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.OutlawHighwayman, 10, 5.5f, -96f);

        // Secondary Elite Patrol on Western Ridge.
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 12, -21f, -102f);

        // Gate Trial Boss stationed in the Gate Crucible Arena (Z = -120).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.VornaGateWarden, 20, 0f, -120f, canRespawn: false);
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
        if (campDist < 21.5f)
        {
            return true;
        }

        // Keep central frontier road clear.
        if (MathF.Abs(x) < 6.8f && z <= -12f && z >= -146f)
        {
            return true;
        }

        // Keep Gate Crucible Arena clear.
        float crucibleDist = MathF.Sqrt(x * x + (z + 120f) * (z + 120f));
        if (crucibleDist < 19.5f)
        {
            return true;
        }

        // Keep Routamuuri wall corridor clear.
        if (z < -133f)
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
