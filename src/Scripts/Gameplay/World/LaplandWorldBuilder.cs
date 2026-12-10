using System;
using BeyondTheWall.Core.Audio;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Combat;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using Godot;
using TokisanGames;

namespace BeyondTheWall.Gameplay.World;

/// <summary>
/// Selectable sky and celestial lighting mood for Act I: The Lapland Frontier.
/// </summary>
public enum LaplandLightingMode
{
    AutoCycle = 0,
    NordicDaySun = 1,
    RuskaGoldenDusk = 2,
    MoonlitAuroraNight = 3
}

/// <summary>
/// Distance detail &amp; LOD preset trading draw/shadow range against frame rate.
/// </summary>
public enum LaplandDetailPreset
{
    Performance = 0,
    Balanced = 1,
    High = 2
}

/// <summary>
/// Procedurally constructs the open Lapland Frontier 3D world: Terrain3D with native 1:1 Jolt Physics
/// collision (plus headless trimesh fallback), 6 scenic Lapland points of interest across East, Center &amp; West,
/// autumn Ruska birches &amp; snow-dusted spruces, the Routamuuri Wall &amp; Iron Gate, and 2D roaming enemy packs.
/// </summary>
public partial class LaplandWorldBuilder : Node3D
{
    private const float TerrainMinX = -480f;
    private const float TerrainMaxX = 480f;
    private const float TerrainMinZ = -760f;
    private const float TerrainMaxZ = 80f;
    private const float GridStep = 2.0f;
    private const float CrucibleCenterZ = -685f;
    private const float RoutamuuriWallZ = -725f;

    // Scenic POI centers & 3 far-flung Witcher-style Occupied Outpost Camps spread across the widened 960m Frontier!
    private static readonly Vector2 VillageCenter = new(0f, 0f);
    private static readonly Vector2 JoulupukkiSleighSiteCenter = new(-44f, -92f);
    private static readonly Vector2 BirchGroveCenter = new(115f, -95f);
    private static readonly Vector2 FrozenTarnCenter = new(-125f, -145f);
    private static readonly Vector2 WatchtowerCenter = new(125f, -285f);
    private static readonly Vector2 BearWoodsCenter = new(-135f, -295f);
    private static readonly Vector2 MireBoardwalkCenter = new(-95f, -455f);
    private static readonly Vector2 SeitaCircleCenter = new(110f, -475f);
    private static readonly Vector2 KemijokiCampCenter = new(355f, -195f);
    private static readonly Vector2 TornioCampCenter = new(-360f, -345f);
    private static readonly Vector2 PohjanmaaCampCenter = new(350f, -515f);
    private static readonly Vector2 KemiTunturiCampCenter = new(-340f, -565f);
    private static readonly Vector2 LansikallioCampCenter = new(-295f, -95f);
    private static readonly Vector2 ItakorpiCampCenter = new(295f, -85f);
    private static readonly Vector2 GoldDigCenter = new(228f, -238f);
    private static readonly Vector2 VainamoCampCenter = new(32f, -352f);
    private static readonly Vector2 CrucibleCenter = new(0f, CrucibleCenterZ);

    public const float RiverWaterY = 1.2f;

    /// <summary>
    /// Deterministic meandering centerline Z-coordinate of the Kultajoki River across X = [-480..+480].
    /// Separates the southern Rovakylä/Ruska/Inarinlampi lowlands from the Kainuu/Tundra fells and Gold Dig.
    /// </summary>
    public static float GetRiverCenterZ(float x) =>
        -208f +
        26f * MathF.Sin((x - 160f) * 0.0085f) +
        10f * MathF.Cos(x * 0.018f) -
        SmoothStep(225f, 360f, x) * 78f;

    public static bool IsInRiverChannel(float x, float z, float halfWidth = 10.5f) =>
        MathF.Abs(z - GetRiverCenterZ(x)) <= halfWidth;

    // Branching footpath segments linking Rovakylä to East, West, Central, Northern landmarks, Gold Dig, and 3 Outer Outpost Camps.
    private static readonly (Vector2 A, Vector2 B)[] FootpathSegments =
    {
        (new Vector2(0f, 0f), new Vector2(0f, -240f)),
        (new Vector2(0f, -240f), new Vector2(0f, -480f)),
        (new Vector2(0f, -480f), new Vector2(0f, CrucibleCenterZ)),
        (new Vector2(0f, -34f), BirchGroveCenter),
        (BirchGroveCenter, WatchtowerCenter),
        (WatchtowerCenter, SeitaCircleCenter),
        (SeitaCircleCenter, new Vector2(0f, -640f)),
        (new Vector2(0f, -34f), new Vector2(-95f, -135f)),
        (new Vector2(-95f, -135f), BearWoodsCenter),
        (BearWoodsCenter, MireBoardwalkCenter),
        (MireBoardwalkCenter, new Vector2(0f, -640f)),
        // Kultajoki Gold-Panning Dig spur north across the river bridge
        (new Vector2(235f, -152f), GoldDigCenter),
        // Outer frontier roads leading out to the 3 Occupied Outpost Camps
        (BirchGroveCenter, new Vector2(235f, -152f)),
        (new Vector2(235f, -152f), new Vector2(328f, -195f)),
        (BearWoodsCenter, new Vector2(-248f, -324f)),
        (new Vector2(-248f, -324f), new Vector2(-333f, -345f)),
        (SeitaCircleCenter, new Vector2(232f, -496f)),
        (new Vector2(232f, -496f), new Vector2(323f, -515f)),
        // Approach trails for Kemi-Tunturi Warfort (NW), Länsikallio Bandit Stockade (SW), and Itäkorpi Pillager Camp (SE)
        (MireBoardwalkCenter, new Vector2(-235f, -512f)),
        (new Vector2(-235f, -512f), new Vector2(-312f, -565f)),
        (new Vector2(-95f, -135f), new Vector2(-195f, -112f)),
        (new Vector2(-195f, -112f), new Vector2(-268f, -95f)),
        (BirchGroveCenter, new Vector2(205f, -90f)),
        (new Vector2(205f, -90f), new Vector2(268f, -85f))
    };

    private Node3D? _gateLeftPivot;
    private Node3D? _gateRightPivot;
    private CollisionShape3D? _gateBlockerCollider;
    private StandardMaterial3D? _gateRuneMaterial;
    private Node3D? _waypointBeaconRoot;
    private readonly System.Collections.Generic.List<RoadsideSignpostInfo> _roadsideSignposts = new();
    private readonly System.Collections.Generic.List<OccupiedStronghold3D> _occupiedStrongholds = new();
    private bool _subscribedToSession;
    private MeshInstance3D? _elderPortalVeilMesh;
    private OmniLight3D? _elderPortalLight;
    private Label3D? _elderPortalLabel3D;
    private bool _elderPortalSubscribed;

    // Dynamic Nordic Sun / Ruska Sunset / Moonlit Polar Night state
    private const float FullDayCycleDurationSeconds = 720.0f; // 12-minute atmospheric Nordic day/night cycle
    private float _dayNightPhase = 0.45f; // Start in atmospheric Ruska Golden Dusk mood
    private ShaderMaterial? _skyShaderMaterial;
    private DirectionalLight3D? _celestialLight;
    private Godot.Environment? _worldEnvironment;
    private ShaderMaterial? _usvaFogVolumeMaterial;
    private MultiMeshInstance3D? _instancedGrassNode;
    private Node3D? _distantHorizonVistaRoot;
    private float _lastAppliedDayNightPhase = -1f;
    private float _lastAppliedMist = -1f;
    private bool _lastAppliedInRift;
    private LaplandDetailPreset _lastAppliedDetailPreset = (LaplandDetailPreset)(-1);
    private bool _watchtowerAmbushTriggered;
    private Node3D? _watchtowerLurkerEyes;
    private Node3D? _frontierEnemiesRoot;
    private float _lurkerBobPhase;

    /// <summary>
    /// Active sky and sun/moon lighting mode (defaults to atmospheric <see cref="LaplandLightingMode.RuskaGoldenDusk"/>).
    /// </summary>
    public LaplandLightingMode LightingMode { get; private set; } = LaplandLightingMode.RuskaGoldenDusk;

    /// <summary>
    /// Intensity multiplier for low-lying Lapland <i>usva</i> ground mist (<c>0.0 .. 1.5</c>).
    /// </summary>
    public float UsvaMistIntensity { get; private set; } = 1.25f;

    /// <summary>
    /// Active distance detail &amp; LOD preset.
    /// </summary>
    public LaplandDetailPreset ActiveDetailPreset { get; private set; } = LaplandDetailPreset.High;

    /// <summary>
    /// Normalized time-of-day phase in <c>[0..1)</c> (<c>0.24</c> = Nordic Day Sun, <c>0.46</c> = Ruska Dusk, <c>0.70</c> = Moonlit Aurora Night).
    /// </summary>
    public float CurrentDayNightPhase => _dayNightPhase;

    /// <summary>
    /// Metadata for a roadside signpost in the Lapland Frontier (wilderness signposts act as bidirectional town waystones once discovered).
    /// </summary>
    public sealed record RoadsideSignpostInfo(
        string SignpostId,
        string Title,
        string ZoneSummary,
        string ArtResPath,
        Vector3 WorldPosition,
        bool IsTownCrossroad);

    /// <summary>
    /// Read-only list of all Roadside Signposts placed across Act I.
    /// </summary>
    public System.Collections.Generic.IReadOnlyList<RoadsideSignpostInfo> RoadsideSignposts => _roadsideSignposts;

    /// <summary>
    /// Read-only list of the 3 <i>Witcher</i>-style Occupied Outpost Camps across the outer Lapland Frontier.
    /// </summary>
    public System.Collections.Generic.IReadOnlyList<OccupiedStronghold3D> OccupiedStrongholds => _occupiedStrongholds;

    /// <summary>Singleton instance for world queries and gate triggers.</summary>
    public static LaplandWorldBuilder? Instance { get; private set; }

    /// <summary>Player spawn and respawn point inside Rovakylä Timber Village.</summary>
    public Vector3 TownSpawnPoint { get; private set; }

    /// <summary>World position of the Rovakylä Blacksmith Forge &amp; Anvil.</summary>
    public Vector3 ForgeWorldPosition { get; private set; }

    /// <summary>World position of the Rovakylä Healing Well (refills potions &amp; restores full life).</summary>
    public Vector3 HealingWellWorldPosition { get; private set; }

    /// <summary>World position of the Rovakylä Class-Shared Town Storage Strongbox.</summary>
    public Vector3 StashWorldPosition { get; private set; }

    /// <summary>World position of the Rovakylä Town Waystone Portal Arch.</summary>
    public Vector3 PortalWorldPosition { get; private set; }

    /// <summary>World position of the Rovakylä Town Elder's Challenge Rift Portal Arch.</summary>
    public Vector3 ElderPortalWorldPosition { get; private set; }

    /// <summary>World position of the Routamuuri Iron Gate at Z = -725.</summary>
    public Vector3 GateWorldPosition { get; private set; }

    /// <summary>True once the Routamuuri double iron gates have been opened.</summary>
    public bool IsGateOpen { get; private set; }

    /// <summary>World seat position atop Vorna's Trophy Antler Throne at the Routamuuri Crucible.</summary>
    public Vector3 VornaThroneSeatWorldPosition { get; private set; }

    /// <summary>World standing dais position directly in front of Vorna's Trophy Antler Throne.</summary>
    public Vector3 VornaThroneStandWorldPosition { get; private set; }

    /// <summary>Initializes key world coordinates deterministically even prior to entering the scene tree.</summary>
    public LaplandWorldBuilder()
    {
        TownSpawnPoint = new Vector3(0f, SampleLaplandHeight(0f, 5f) + 0.1f, 5f);
        ForgeWorldPosition = new Vector3(15.5f, SampleLaplandHeight(15.5f, -6.2f), -6.2f);
        HealingWellWorldPosition = new Vector3(-10.5f, SampleLaplandHeight(-10.5f, 13.5f), 13.5f);
        StashWorldPosition = new Vector3(-8.5f, SampleLaplandHeight(-8.5f, -5.5f), -5.5f);
        PortalWorldPosition = new Vector3(0.0f, SampleLaplandHeight(0.0f, -21.5f), -21.5f);
        ElderPortalWorldPosition = new Vector3(-21.5f, SampleLaplandHeight(-21.5f, -15.5f), -15.5f);
        GateWorldPosition = new Vector3(0f, SampleLaplandHeight(0f, RoutamuuriWallZ), RoutamuuriWallZ);
        float tz = CrucibleCenterZ - 18.0f;
        float ty = SampleLaplandHeight(0f, tz);
        VornaThroneSeatWorldPosition = new Vector3(0f, ty + 2.95f, tz + 1.15f);
        VornaThroneStandWorldPosition = new Vector3(0f, ty + 1.85f, tz + 2.70f);
    }

    /// <summary>
    /// Returns true when the hero is standing near or atop the front dais of Vorna's Trophy Antler Throne.
    /// </summary>
    public bool IsPlayerNearVornaThrone(Vector3 playerPos, float maxDist = 6.2f)
    {
        if (ChallengeDungeonService.IsPlayerInsideDungeon || VornaThroneSeatWorldPosition == Vector3.Zero)
        {
            return false;
        }

        float dx = playerPos.X - VornaThroneSeatWorldPosition.X;
        float dz = playerPos.Z - (VornaThroneSeatWorldPosition.Z + 0.65f);
        return (dx * dx) + (dz * dz) <= (maxDist * maxDist);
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
        TownSpawnPoint = new Vector3(0f, SampleLaplandHeight(0f, 5f) + 0.1f, 5f);
        ForgeWorldPosition = new Vector3(15.5f, SampleLaplandHeight(15.5f, -6.2f), -6.2f);
        HealingWellWorldPosition = new Vector3(-10.5f, SampleLaplandHeight(-10.5f, 13.5f), 13.5f);
        StashWorldPosition = new Vector3(-8.5f, SampleLaplandHeight(-8.5f, -5.5f), -5.5f);
        PortalWorldPosition = new Vector3(0.0f, SampleLaplandHeight(0.0f, -21.5f), -21.5f);
        ElderPortalWorldPosition = new Vector3(-21.5f, SampleLaplandHeight(-21.5f, -15.5f), -15.5f);
        GateWorldPosition = new Vector3(0f, SampleLaplandHeight(0f, RoutamuuriWallZ), RoutamuuriWallZ);
        float readyTz = CrucibleCenterZ - 18.0f;
        float readyTy = SampleLaplandHeight(0f, readyTz);
        VornaThroneSeatWorldPosition = new Vector3(0f, readyTy + 2.95f, readyTz + 1.15f);
        VornaThroneStandWorldPosition = new Vector3(0f, readyTy + 1.85f, readyTz + 2.70f);

        bool hasGpu = RenderingServer.GetRenderingDevice() != null;
        NordicPbrLibrary.EnsureInitialized();
        bool terrain3DActive = false;

        if (hasGpu)
        {
            UpgradeLaplandAuroraSky();
            terrain3DActive = TryBuildTerrain3D();
            BuildDistantLaplandHorizonVista();
        }
        else
        {
            CacheLightingNodes();
        }
        UpdateCelestialLighting(0f);

        _waypointBeaconRoot?.QueueFree();
        _roadsideSignposts.Clear();
        _occupiedStrongholds.Clear();
        // and only render the fallback ArrayMesh when Terrain3D is inactive (e.g., --headless mode).
        BuildExactJoltHeightmapCollision();
        if (!terrain3DActive)
        {
            BuildPhysicsAndFallbackTerrain(renderVisibleMesh: true);
        }

        BuildRovakylaCamp();
        BuildZoneSignposts();
        BuildEasternRuskaBirchGrove();
        BuildWesternFrozenTarn();
        BuildKainuuWatchtowerAndBearWoods();
        BuildMustanevaMireAndSeitaCircle();
        BuildVainamoSageCamp(hasGpu);
        BuildKultajokiRiverAndBridges(hasGpu);
        BuildGraniteRockFormations();
        BuildGoldProspectorDigSite(hasGpu);
        BuildNordicForestAndBoulders();
        if (hasGpu)
        {
            BuildInstancedNordicGrass();
            BuildLaplandUsvaFogVolumes();
            ApplyDistanceDetailPreset(ActiveDetailPreset);
        }
        BuildGateCrucibleArena();
        BuildRoutamuuriWallAndGate();
        BuildWaypointBeacon3D();
        SpawnQuestNpcs();
        SpawnRunicTreasureCaches();
        SpawnSeitaBlessingShrines();
        SpawnCursedCairnEvents();
        SpawnOccupiedStrongholds();
        SpawnFrontierEnemies();
        ApplyOmniLightDistanceFade(this);
        if (hasGpu)
        {
            OptimizeStaticWorldMeshes();
        }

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
    public override void _Process(double delta)
    {
        float dt = (float)delta;
        UpdateCelestialLighting(dt);
        UpdateWaypointBeacon3D(dt);
        CheckPlayerSignpostDiscovery();
        StepWatchtowerAmbushTrigger(dt);
        ChallengeDungeonService.Tick(dt);
    }

    private void StepWatchtowerAmbushTrigger(float dt)
    {
        if (_watchtowerAmbushTriggered)
        {
            return;
        }

        if (_watchtowerLurkerEyes is not null && IsInstanceValid(_watchtowerLurkerEyes))
        {
            _lurkerBobPhase += dt * 3.1f;
            _watchtowerLurkerEyes.Position = new Vector3(0f, 3.6f + MathF.Sin(_lurkerBobPhase) * 0.14f, 5.6f);
        }

        if (PlayerController3D.Instance is not { IsAlive: true } player)
        {
            return;
        }

        float dist = new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z).DistanceTo(WatchtowerCenter);
        if (dist > 15.0f)
        {
            return;
        }

        _watchtowerAmbushTriggered = true;
        if (_watchtowerLurkerEyes is not null && IsInstanceValid(_watchtowerLurkerEyes))
        {
            _watchtowerLurkerEyes.QueueFree();
            _watchtowerLurkerEyes = null;
        }

        float spawnX = WatchtowerCenter.X;
        float spawnZ = WatchtowerCenter.Y + 9.2f;
        float spawnY = SampleLaplandHeight(spawnX, spawnZ);

        NordicAudioService.Play(NordicSfxKind.HeavySlam, 1.0f);
        NordicAudioService.Play(NordicSfxKind.FrostWind, 0.95f);
        if (RenderingServer.GetRenderingDevice() is not null)
        {
            CombatVfxFactory.SpawnShockwave(
                this,
                new Vector3(spawnX, spawnY + 0.4f, spawnZ),
                8.5f,
                new Color(1.0f, 0.34f, 0.16f),
                new Color(0.95f, 0.82f, 0.48f),
                0.55f);
        }

        GameSession.Instance?.PostNotification(
            "☠ THE IRON BARS SHATTER — KAINUU'S IMPRISONED ABOMINATION BURSTS FROM THE WATCHTOWER!");

        EnemyAgent3D ambushBoss = EnemyAgent3D.Create(
            EnemyArchetype.AbominableYeti,
            10,
            new Vector3(spawnX, spawnY, spawnZ),
            canRespawn: false,
            championAffix: ChampionAffixKind.Bloodthirsty,
            isRare: true,
            secondaryAffix: ChampionAffixKind.Frostbound,
            rareTitle: "Kainuu's Chained Abomination");
        (_frontierEnemiesRoot ?? this).AddChild(ambushBoss);
        ambushBoss.AlertFromSquad(ambushBoss);
    }

    /// <summary>
    /// Switches between automatic Nordic day/night cycling and instant Sun, Ruska Dusk, or Moonlit Night presets.
    /// </summary>
    public void SetLightingMode(LaplandLightingMode mode)
    {
        LightingMode = mode;
        _dayNightPhase = mode switch
        {
            LaplandLightingMode.NordicDaySun => 0.24f,
            LaplandLightingMode.RuskaGoldenDusk => 0.45f,
            LaplandLightingMode.MoonlitAuroraNight => 0.70f,
            _ => _dayNightPhase
        };
        UpdateCelestialLighting(0f);
    }

    /// <summary>
    /// Sets low-lying Lapland <i>usva</i> ground mist intensity (<c>0.0 .. 1.5</c>).
    /// </summary>
    public void SetUsvaMistIntensity(float intensity)
    {
        UsvaMistIntensity = Mathf.Clamp(intensity, 0f, 1.5f);
        UpdateCelestialLighting(0f);
    }

    /// <summary>
    /// Tunes mesh LOD aggressiveness, shadow range, grass draw distance, and camera far clip.
    /// </summary>
    public void ApplyDistanceDetailPreset(LaplandDetailPreset preset)
    {
        ActiveDetailPreset = preset;
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        (float meshLod, float shadowDist, float camFar, float grassDist) = preset switch
        {
            LaplandDetailPreset.Performance => (2.6f, 120f, 480f, 58f),
            LaplandDetailPreset.High => (0.9f, 220f, 750f, 105f),
            _ => (1.6f, 165f, 640f, 82f)
        };

        if (GetViewport() is { } vp)
        {
            vp.MeshLodThreshold = meshLod;
            if (vp.GetCamera3D() is { } cam && IsInstanceValid(cam))
            {
                cam.Far = camFar;
            }
        }

        if (_celestialLight is not null && IsInstanceValid(_celestialLight))
        {
            _celestialLight.DirectionalShadowMaxDistance = shadowDist;
        }

        if (_instancedGrassNode is not null && IsInstanceValid(_instancedGrassNode))
        {
            _instancedGrassNode.VisibilityRangeEnd = grassDist;
        }

        UpdateCelestialLighting(0f);
    }

    /// <summary>
    /// Human-readable HUD badge for the current Lapland sky and celestial light state.
    /// </summary>
    public string GetCurrentSkyMoodLabel()
    {
        float p = _dayNightPhase;
        if (p >= 0.53f && p < 0.87f)
        {
            return "❖ Moonlit Night";
        }
        if (p >= 0.39f && p < 0.53f)
        {
            return "★ Ruska Dusk";
        }
        if (p >= 0.87f || p < 0.13f)
        {
            return "★ Arctic Dawn";
        }
        return "☀ Nordic Sun";
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (_subscribedToSession && GameSession.Instance is not null)
        {
            GameSession.Instance.SessionStarted -= OnSessionStarted;
            _subscribedToSession = false;
        }

        if (_elderPortalSubscribed)
        {
            ChallengeDungeonService.StateChanged -= RefreshElderPortalVisuals;
            _elderPortalSubscribed = false;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Safe hub radius around Rovakylä Village where Seppä Ilmari's Blacksmith Forge can be accessed.
    /// </summary>
    public const float RovakylaTownForgeRadius = 54.0f;

    /// <summary>
    /// Returns true when the player is inside Rovakylä Village safe hub.
    /// </summary>
    public bool IsPlayerInRovakylaTown(Vector3 playerPos, float radius = RovakylaTownForgeRadius)
    {
        float dx = playerPos.X - VillageCenter.X;
        float dz = playerPos.Z - VillageCenter.Y;
        float distSq = (dx * dx) + (dz * dz);
        return distSq <= (radius * radius);
    }

    /// <summary>
    /// Returns true when the player is inside Rovakylä Village OR inside any <b>Liberated Outpost Camp</b>
    /// (allowing full Blacksmith Forge [F], Personal Class Strongbox [B], and Waystone Portal [V] access!).
    /// </summary>
    public bool IsPlayerInSafeSettlement(Vector3 playerPos)
    {
        if (IsPlayerInRovakylaTown(playerPos) || IsPlayerNearForge(playerPos, 6.0f))
        {
            return true;
        }

        foreach (OccupiedStronghold3D camp in _occupiedStrongholds)
        {
            if (IsInstanceValid(camp) && camp.IsLiberatedForActiveHero)
            {
                float dx = playerPos.X - camp.GlobalPosition.X;
                float dz = playerPos.Z - camp.GlobalPosition.Z;
                if ((dx * dx) + (dz * dz) <= (OccupiedStronghold3D.SafeSettlementRadius * OccupiedStronghold3D.SafeSettlementRadius))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// If the player is standing inside an <b>unliberated</b> Occupied Camp, returns that camp so UI hotkeys
    /// (<c>[F]</c>, <c>[B]</c>, <c>[E]</c>) can explain that clearing the raiders &amp; Camp Boss unlocks its services.
    /// </summary>
    public OccupiedStronghold3D? FindContainingOccupiedStronghold(Vector3 playerPos)
    {
        foreach (OccupiedStronghold3D camp in _occupiedStrongholds)
        {
            if (IsInstanceValid(camp) && !camp.IsLiberatedForActiveHero)
            {
                float dx = playerPos.X - camp.GlobalPosition.X;
                float dz = playerPos.Z - camp.GlobalPosition.Z;
                if ((dx * dx) + (dz * dz) <= (34.0f * 34.0f))
                {
                    return camp;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Returns true when the player position is within interaction distance of Rovakylä's Blacksmith Forge
    /// OR any <b>Liberated Outpost Camp's</b> Blacksmith Forge.
    /// </summary>
    public bool IsPlayerNearForge(Vector3 playerPos, float radius = 4.5f)
    {
        float dx = playerPos.X - ForgeWorldPosition.X;
        float dz = playerPos.Z - ForgeWorldPosition.Z;
        if (MathF.Sqrt(dx * dx + dz * dz) <= radius && MathF.Abs(playerPos.Y - ForgeWorldPosition.Y) <= 3.0f)
        {
            return true;
        }

        foreach (OccupiedStronghold3D camp in _occupiedStrongholds)
        {
            if (IsInstanceValid(camp) && camp.IsLiberatedForActiveHero)
            {
                Vector3 fp = camp.ForgeWorldPosition;
                float fdx = playerPos.X - fp.X;
                float fdz = playerPos.Z - fp.Z;
                if (MathF.Sqrt(fdx * fdx + fdz * fdz) <= radius && MathF.Abs(playerPos.Y - fp.Y) <= 3.2f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true when the player position is within interaction distance of Rovakylä's Town Storage Strongbox
    /// OR any <b>Liberated Outpost Camp's</b> Personal Class Strongbox.
    /// </summary>
    public bool IsPlayerNearTownStash(Vector3 playerPos, float radius = 4.2f)
    {
        float dx = playerPos.X - StashWorldPosition.X;
        float dz = playerPos.Z - StashWorldPosition.Z;
        if (MathF.Sqrt(dx * dx + dz * dz) <= radius && MathF.Abs(playerPos.Y - StashWorldPosition.Y) <= 3.0f)
        {
            return true;
        }

        if (ChallengeDungeonService.IsPlayerInsideDungeon &&
            ChallengeDungeonService.IsVictoryReturnReady &&
            ChallengeDungeonService.ActiveArena is { } riftArena &&
            IsInstanceValid(riftArena))
        {
            Vector3 vp = riftArena.VictoryStashWorldPosition;
            float vdx = playerPos.X - vp.X;
            float vdz = playerPos.Z - vp.Z;
            if (MathF.Sqrt(vdx * vdx + vdz * vdz) <= radius + 0.8f && MathF.Abs(playerPos.Y - vp.Y) <= 3.5f)
            {
                return true;
            }
        }

        foreach (OccupiedStronghold3D camp in _occupiedStrongholds)
        {
            if (IsInstanceValid(camp) && camp.IsLiberatedForActiveHero)
            {
                Vector3 sp = camp.StashWorldPosition;
                float sdx = playerPos.X - sp.X;
                float sdz = playerPos.Z - sp.Z;
                if (MathF.Sqrt(sdx * sdx + sdz * sdz) <= radius && MathF.Abs(playerPos.Y - sp.Y) <= 3.2f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true when the player position is within interaction distance of the Rovakylä Town Waystone Portal.
    /// </summary>
    public bool IsPlayerNearTownPortal(Vector3 playerPos, float radius = 4.2f)
    {
        float dx = playerPos.X - PortalWorldPosition.X;
        float dz = playerPos.Z - PortalWorldPosition.Z;
        float horizontalDist = MathF.Sqrt(dx * dx + dz * dz);
        return horizontalDist <= radius && MathF.Abs(playerPos.Y - PortalWorldPosition.Y) <= 3.2f;
    }

    /// <summary>
    /// Returns true when the player position is within interaction distance of Town Elder Otso's Challenge Rift Portal in Rovakylä.
    /// </summary>
    public bool IsPlayerNearElderPortal(Vector3 playerPos, float radius = 4.6f)
    {
        if (ChallengeDungeonService.IsPlayerInsideDungeon)
        {
            return false;
        }

        float dx = playerPos.X - ElderPortalWorldPosition.X;
        float dz = playerPos.Z - ElderPortalWorldPosition.Z;
        float horizontalDist = MathF.Sqrt(dx * dx + dz * dz);
        return horizontalDist <= radius && MathF.Abs(playerPos.Y - ElderPortalWorldPosition.Y) <= 3.2f;
    }

    /// <summary>
    /// Returns true if the player is standing near the Rovakylä Healing Well.
    /// </summary>
    public bool IsPlayerNearHealingWell(Vector3 playerPos, float radius = 4.6f)
    {
        float dx = playerPos.X - HealingWellWorldPosition.X;
        float dz = playerPos.Z - HealingWellWorldPosition.Z;
        return MathF.Sqrt((dx * dx) + (dz * dz)) <= radius
            && MathF.Abs(playerPos.Y - HealingWellWorldPosition.Y) <= 3.2f;
    }

    /// <summary>
    /// Returns true when the hero is inside an active Challenge Dungeon and standing beside the spawned Golden Return Portal.
    /// </summary>
    public bool IsPlayerNearVictoryExitPortal(Vector3 playerPos, float radius = 5.5f)
    {
        if (!ChallengeDungeonService.IsPlayerInsideDungeon ||
            !ChallengeDungeonService.IsVictoryReturnReady ||
            ChallengeDungeonService.ActiveArena is not { } arena ||
            !GodotObject.IsInstanceValid(arena))
        {
            return false;
        }

        Vector3 exitPos = arena.ExitPortalWorldPosition;
        float dx = playerPos.X - exitPos.X;
        float dz = playerPos.Z - exitPos.Z;
        return (dx * dx) + (dz * dz) <= (radius * radius);
    }

    private void RefreshElderPortalVisuals()
    {
        bool open = ChallengeDungeonService.IsPortalOpen;
        if (_elderPortalVeilMesh is not null && GodotObject.IsInstanceValid(_elderPortalVeilMesh))
        {
            _elderPortalVeilMesh.Visible = open;
        }
        if (_elderPortalLight is not null && GodotObject.IsInstanceValid(_elderPortalLight))
        {
            _elderPortalLight.LightEnergy = open ? 3.2f : 1.15f;
            _elderPortalLight.LightColor = open
                ? new Color(1.0f, 0.56f, 0.92f)
                : new Color(0.86f, 0.50f, 0.34f);
        }
        if (_elderPortalLabel3D is not null && GodotObject.IsInstanceValid(_elderPortalLabel3D))
        {
            _elderPortalLabel3D.Text = open && ChallengeDungeonService.ActivePlan is { } plan
                ? $"❖ Active Rift: {plan.DungeonTitle}"
                : "❖ Challenge Rift";
        }
    }

    /// <summary>
    /// Retroactively marks any wilderness signpost inside already-explored Fog-of-War cells as discovered.
    /// </summary>
    private bool IsSignpostLockedByOccupiedCamp(BeyondTheWall.Core.Models.CharacterSaveData? character, string signpostId)
    {
        string? reqCamp = signpostId switch
        {
            "sign_camp_kemijoki" => "stronghold_kemijoki_mill",
            "sign_camp_tornio" => "stronghold_tornio_wharf",
            "sign_camp_pohjanmaa" => "stronghold_pohjanmaa_mine",
            "sign_camp_kemitunturi" => "stronghold_kemitunturi_warfort",
            "sign_camp_lansikallio" => "stronghold_lansikallio_bandits",
            "sign_camp_itakorpi" => "stronghold_itakorpi_pillagers",
            _ => null
        };
        if (reqCamp is null)
        {
            return false;
        }
        return character?.LiberatedStrongholdIds is null || !character.LiberatedStrongholdIds.Contains(reqCamp);
    }

    public void SyncDiscoveredSignpostsFromFog(BeyondTheWall.Core.Models.CharacterSaveData character)
    {
        character.DiscoveredSignpostIds ??= new System.Collections.Generic.List<string>();
        BeyondTheWall.UI.WorldMapService.SyncCharacterFog(character);

        foreach (RoadsideSignpostInfo sign in _roadsideSignposts)
        {
            if (sign.IsTownCrossroad ||
                IsSignpostLockedByOccupiedCamp(character, sign.SignpostId) ||
                character.DiscoveredSignpostIds.Contains(sign.SignpostId))
            {
                continue;
            }

            if (BeyondTheWall.UI.WorldMapService.IsWorldXZExplored(new Vector2(sign.WorldPosition.X, sign.WorldPosition.Z)))
            {
                character.DiscoveredSignpostIds.Add(sign.SignpostId);
            }
        }
    }

    /// <summary>
    /// Returns true if <paramref name="sign"/> has been visited or explored by <paramref name="character"/>
    /// (and, if attached to an Occupied Camp, that camp has been liberated!).
    /// </summary>
    public bool IsSignpostDiscovered(BeyondTheWall.Core.Models.CharacterSaveData character, RoadsideSignpostInfo sign)
    {
        if (sign.IsTownCrossroad)
        {
            return true;
        }
        if (IsSignpostLockedByOccupiedCamp(character, sign.SignpostId))
        {
            return false;
        }

        character.DiscoveredSignpostIds ??= new System.Collections.Generic.List<string>();
        return character.DiscoveredSignpostIds.Contains(sign.SignpostId)
            || BeyondTheWall.UI.WorldMapService.IsWorldXZExplored(new Vector2(sign.WorldPosition.X, sign.WorldPosition.Z));
    }

    private void CheckPlayerSignpostDiscovery()
    {
        if (GameSession.Instance?.ActiveCharacter is not { } character ||
            BeyondTheWall.Gameplay.Player.PlayerController3D.Instance is not { } player ||
            !IsInstanceValid(player))
        {
            return;
        }

        character.DiscoveredSignpostIds ??= new System.Collections.Generic.List<string>();
        Vector2 p2 = new(player.GlobalPosition.X, player.GlobalPosition.Z);
        const float attuneRadiusSq = 26.0f * 26.0f;

        foreach (RoadsideSignpostInfo sign in _roadsideSignposts)
        {
            if (sign.IsTownCrossroad ||
                IsSignpostLockedByOccupiedCamp(character, sign.SignpostId) ||
                character.DiscoveredSignpostIds.Contains(sign.SignpostId))
            {
                continue;
            }

            Vector2 s2 = new(sign.WorldPosition.X, sign.WorldPosition.Z);
            if (p2.DistanceSquaredTo(s2) <= attuneRadiusSq)
            {
                character.DiscoveredSignpostIds.Add(sign.SignpostId);
                NordicAudioService.Play(NordicSfxKind.WaystoneTeleport, 0.55f);
                GameSession.Instance.PostNotification($"❖ Waystone Attuned: {sign.Title} — Unlocked at Rovakylä Town Portal [V]!");
                GameSession.Instance.SaveActiveCharacter();
            }
        }
    }

    /// <summary>
    /// Finds the closest unlocked wilderness Roadside Signpost within <paramref name="maxRadius"/>.
    /// </summary>
    public RoadsideSignpostInfo? FindNearestTeleportSignpost(Vector3 playerPos, float maxRadius = 4.8f)
    {
        RoadsideSignpostInfo? best = null;
        float bestSq = maxRadius * maxRadius;
        var hero = GameSession.Instance?.ActiveCharacter;

        foreach (RoadsideSignpostInfo sign in _roadsideSignposts)
        {
            if (sign.IsTownCrossroad || IsSignpostLockedByOccupiedCamp(hero, sign.SignpostId))
            {
                continue;
            }

            float dx = playerPos.X - sign.WorldPosition.X;
            float dz = playerPos.Z - sign.WorldPosition.Z;
            float dSq = (dx * dx) + (dz * dz);
            if (dSq <= bestSq)
            {
                bestSq = dSq;
                best = sign;
            }
        }

        return best;
    }

    /// <summary>
    /// Teleports the hero from a wilderness Roadside Signpost cleanly back to Rovakylä Timber Village.
    /// </summary>
    public void TeleportPlayerToRovakylaTown(BeyondTheWall.Gameplay.Player.PlayerController3D player, RoadsideSignpostInfo? fromSignpost = null)
    {
        if (fromSignpost is not null && !fromSignpost.IsTownCrossroad && GameSession.Instance?.ActiveCharacter is { } c)
        {
            c.DiscoveredSignpostIds ??= new System.Collections.Generic.List<string>();
            if (!c.DiscoveredSignpostIds.Contains(fromSignpost.SignpostId))
            {
                c.DiscoveredSignpostIds.Add(fromSignpost.SignpostId);
            }
        }

        player.DismountImmediate(playVfx: false);
        Vector3 dest = TownSpawnPoint + new Vector3(0f, 0.35f, 0f);
        player.Velocity = Vector3.Zero;
        player.GlobalPosition = dest;
        BeyondTheWall.Gameplay.Combat.CombatVfxFactory.SpawnAuraPulse(
            this,
            player,
            dest,
            2.6f,
            new Color(0.98f, 0.84f, 0.38f),
            0.55f,
            1);
        string fromLabel = fromSignpost is not null ? $" from {fromSignpost.Title}" : "";
        NordicAudioService.Play(NordicSfxKind.WaystoneTeleport);
        GameSession.Instance?.PostNotification($"Traveled via Roadside Signpost{fromLabel} back to Rovakylä Village!");
    }

    /// <summary>
    /// Teleports the hero from Rovakylä's Town Waystone Portal directly out to a discovered Frontier Roadside Signpost.
    /// </summary>
    public void TeleportPlayerFromTownToSignpost(
        BeyondTheWall.Gameplay.Player.PlayerController3D player,
        RoadsideSignpostInfo destination)
    {
        player.DismountImmediate(playVfx: false);
        float arrivalX = destination.WorldPosition.X + (destination.WorldPosition.X >= 0f ? -2.2f : 2.2f);
        float arrivalZ = destination.WorldPosition.Z + 2.2f;
        float arrivalY = SampleLaplandHeight(arrivalX, arrivalZ) + 0.35f;
        Vector3 dest = new(arrivalX, arrivalY, arrivalZ);

        player.Velocity = Vector3.Zero;
        player.GlobalPosition = dest;
        BeyondTheWall.UI.WorldMapService.RevealAround(dest, 38f);
        BeyondTheWall.Gameplay.Combat.CombatVfxFactory.SpawnAuraPulse(
            this,
            player,
            dest,
            3.0f,
            new Color(0.36f, 0.90f, 1.0f),
            0.65f,
            1);
        NordicAudioService.Play(NordicSfxKind.WaystoneTeleport);
        GameSession.Instance?.PostNotification($"❖ Stepped through the Waystone Portal to {destination.Title}!");
        GameSession.Instance?.SaveActiveCharacter();
    }

    /// <summary>
    /// Finds the closest <see cref="QuestNpc3D"/> within <paramref name="maxRadius"/> of <paramref name="playerPos"/>, if any.
    /// </summary>
    public QuestNpc3D? FindNearestNpc(Vector3 playerPos, float maxRadius = QuestNpc3D.InteractRadius)
    {
        if (!IsInsideTree() || GetTree() is not { } tree)
        {
            return null;
        }

        QuestNpc3D? best = null;
        float bestDistSq = maxRadius * maxRadius;

        foreach (Node node in tree.GetNodesInGroup("quest_npcs"))
        {
            if (node is QuestNpc3D npc && IsInstanceValid(npc))
            {
                Vector2 d = new(playerPos.X - npc.GlobalPosition.X, playerPos.Z - npc.GlobalPosition.Z);
                float dSq = d.LengthSquared();
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = npc;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Finds the closest unopened <see cref="RunicCache3D"/> within <paramref name="maxRadius"/> of <paramref name="playerPos"/>.
    /// </summary>
    public RunicCache3D? FindNearestClosedCache(Vector3 playerPos, float maxRadius = RunicCache3D.InteractRadius)
    {
        if (!IsInsideTree() || GetTree() is not { } tree)
        {
            return null;
        }

        RunicCache3D? best = null;
        float bestSq = maxRadius * maxRadius;
        foreach (Node n in tree.GetNodesInGroup("runic_caches"))
        {
            if (n is RunicCache3D cache && IsInstanceValid(cache) && !cache.IsOpenedForActiveHero)
            {
                Vector2 d = new(playerPos.X - cache.GlobalPosition.X, playerPos.Z - cache.GlobalPosition.Z);
                float dSq = d.LengthSquared();
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = cache;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Finds the closest ready <see cref="SeitaShrine3D"/> within <paramref name="maxRadius"/> of <paramref name="playerPos"/>.
    /// </summary>
    public SeitaShrine3D? FindNearestReadyShrine(Vector3 playerPos, float maxRadius = SeitaShrine3D.InteractRadius)
    {
        if (!IsInsideTree() || GetTree() is not { } tree)
        {
            return null;
        }

        SeitaShrine3D? best = null;
        float bestSq = maxRadius * maxRadius;
        foreach (Node n in tree.GetNodesInGroup("seita_shrines"))
        {
            if (n is SeitaShrine3D shrine && IsInstanceValid(shrine) && shrine.IsReady)
            {
                Vector2 d = new(playerPos.X - shrine.GlobalPosition.X, playerPos.Z - shrine.GlobalPosition.Z);
                float dSq = d.LengthSquared();
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = shrine;
                }
            }
        }

        return best;
    }

    private static readonly (string Id, SeitaBlessingKind Kind, float X, float Z, float Yaw)[] SeitaShrineSpecs =
    {
        ("shrine_ruska_ukko", SeitaBlessingKind.UkkoStormHaste, 48.0f, -68.0f, -0.4f),
        ("shrine_inarinlampi_ahti", SeitaBlessingKind.AhtiHoardSight, -82.0f, -126.0f, 0.9f),
        ("shrine_kainuu_tapio", SeitaBlessingKind.TapioBearMight, 96.0f, -258.0f, -0.7f),
        ("shrine_kontio_tapio", SeitaBlessingKind.TapioBearMight, -108.0f, -274.0f, 0.5f),
        ("shrine_mustaneva_ukko", SeitaBlessingKind.UkkoStormHaste, -58.0f, -438.0f, 0.2f),
        ("shrine_tundra_tapio", SeitaBlessingKind.TapioBearMight, 24.0f, -608.0f, -0.3f)
    };

    private static readonly (string Id, string Title, int Level, float X, float Z, float Yaw)[] CursedCairnSpecs =
    {
        ("cairn_viking_bluff", "Cursed Cairn of the Fjord-Dead", 5, -112.0f, -182.0f, 0.5f),
        ("cairn_kainuu_crossroad", "Cursed Cairn of Iron-Oaths", 8, 62.0f, -268.0f, -0.6f),
        ("cairn_mustaneva_mire", "Cursed Cairn of Kalma's Mire", 13, 38.0f, -456.0f, 0.3f),
        ("cairn_routamuuri_march", "Cursed Cairn of the Frost-Host", 18, -46.0f, -592.0f, -0.4f)
    };

    private void SpawnSeitaBlessingShrines()
    {
        Node3D shrineRoot = new Node3D { Name = "SeitaBlessingShrines" };
        AddChild(shrineRoot);

        foreach ((string id, SeitaBlessingKind kind, float x, float z, float yaw) in SeitaShrineSpecs)
        {
            float y = SampleLaplandHeight(x, z);
            shrineRoot.AddChild(SeitaShrine3D.Create(id, kind, new Vector3(x, y, z), yaw));
        }
    }

    /// <summary>
    /// Finds the closest unsealed <see cref="CursedCairnEvent3D"/> within <paramref name="maxRadius"/> of <paramref name="playerPos"/>.
    /// </summary>
    public CursedCairnEvent3D? FindNearestReadyCairn(Vector3 playerPos, float maxRadius = CursedCairnEvent3D.InteractRadius)
    {
        if (!IsInsideTree() || GetTree() is not { } tree)
        {
            return null;
        }

        CursedCairnEvent3D? best = null;
        float bestSq = maxRadius * maxRadius;
        foreach (Node n in tree.GetNodesInGroup("cursed_cairns"))
        {
            if (n is CursedCairnEvent3D cairn && IsInstanceValid(cairn) && cairn.CanTrigger)
            {
                Vector2 d = new(playerPos.X - cairn.GlobalPosition.X, playerPos.Z - cairn.GlobalPosition.Z);
                float dSq = d.LengthSquared();
                if (dSq <= bestSq)
                {
                    bestSq = dSq;
                    best = cairn;
                }
            }
        }

        return best;
    }

    private void SpawnCursedCairnEvents()
    {
        Node3D cairnRoot = new Node3D { Name = "CursedCairnEvents" };
        AddChild(cairnRoot);

        foreach ((string id, string title, int lvl, float x, float z, float yaw) in CursedCairnSpecs)
        {
            float y = SampleLaplandHeight(x, z);
            cairnRoot.AddChild(CursedCairnEvent3D.Create(id, title, lvl, new Vector3(x, y, z), yaw));
        }
    }

    public static readonly string[] FrontierRunicCacheIds =
    {
        "cache_ruska_den",
        "cache_inarinlampi_pier",
        "cache_viking_drakkar",
        "cache_korvatunturi_drift",
        "cache_kultajoki_gold",
        "cache_kainuu_watchtower",
        "cache_kontio_hollow",
        "cache_mustaneva_fen",
        "cache_seita_sanctum"
    };

    /// <summary>Counts only the overworld Frontier Runic Caches the hero has opened (excludes Rift vaults and cairn chests).</summary>
    public static int CountOpenedFrontierCaches(CharacterSaveData? character)
    {
        if (character?.OpenedCacheIds is not { Count: > 0 } opened)
        {
            return 0;
        }

        int count = 0;
        foreach (string cacheId in FrontierRunicCacheIds)
        {
            if (opened.Contains(cacheId))
            {
                count++;
            }
        }
        return count;
    }

    private void SpawnRunicTreasureCaches()
    {
        Node3D cacheRoot = new Node3D { Name = "RunicTreasureCaches" };
        AddChild(cacheRoot);

        (string id, string title, int lvl, float x, float z, float yaw)[] specs =
        {
            ("cache_ruska_den", "Ruska Hunter's Cache", 3, 121.5f, -92.5f, -0.6f),
            ("cache_inarinlampi_pier", "Inarinlampi Angler's Chest", 4, -99.5f, -143.2f, 1.4f),
            ("cache_viking_drakkar", "Jarl Hrafn's Sea-Chest", 5, -144.2f, -149.2f, 0.7f),
            ("cache_korvatunturi_drift", "Korvatunturi Provision Chest", 4, -47.5f, -94.5f, 0.5f),
            ("cache_kultajoki_gold", "Bandit-Hoarded Gold Ore Strongbox", 5, 218.0f, -244.0f, 0.35f),
            ("cache_kainuu_watchtower", "Kainuu Garrison Strongbox", 7, 125.0f, -285.8f, 0.0f),
            ("cache_kontio_hollow", "Ancient Kontio Reliquary", 9, -138.0f, -291.5f, 0.8f),
            ("cache_mustaneva_fen", "Mustaneva Sunken Strongbox", 13, -92.5f, -451.5f, -0.4f),
            ("cache_seita_sanctum", "Seven Seita Runic Coffer", 15, 110.0f, -475.0f, 0.0f)
        };

        foreach ((string id, string title, int lvl, float x, float z, float yaw) in specs)
        {
            float y = SampleLaplandHeight(x, z);
            if (id == "cache_mustaneva_fen")
            {
                y += 0.66f; // Sit cleanly on top of the raised Mustaneva plank boardwalk!
            }
            else if (id == "cache_viking_drakkar")
            {
                y = MathF.Max(-0.24f, y); // Sit cleanly on the Inarinlampi ice-bank beside the Drakkar!
            }
            cacheRoot.AddChild(RunicCache3D.Create(id, title, lvl, new Vector3(x, y, z), yaw));
        }
    }

    private void SpawnQuestNpcs()
    {
        Node3D npcRoot = new Node3D { Name = "FrontierNpcs" };
        AddChild(npcRoot);

        foreach (NpcDefinition def in QuestCatalog.Npcs)
        {
            float y = SampleLaplandHeight(def.WorldXZ.X, def.WorldXZ.Y);
            QuestNpc3D npc = QuestNpc3D.Create(def, new Vector3(def.WorldXZ.X, y, def.WorldXZ.Y));
            npcRoot.AddChild(npc);
        }
    }

    /// <summary>
    /// Returns the localized Act I Lapland sub-zone label and recommended enemy level bracket for a world position.
    /// </summary>
    public string GetSubZoneLabelAt(Vector3 worldPos)
    {
        if (ChallengeDungeonService.IsInsideDungeonBounds(worldPos))
        {
            return $"{ChallengeDungeonService.ActivePlan?.DungeonTitle ?? "Elder Challenge Rift"} (No Portals)";
        }

        if (worldPos.Z < -728f)
        {
            return "Beyond the Routamuuri (Lv 20+)";
        }

        Vector2 pos2D = new(worldPos.X, worldPos.Z);
        if (worldPos.Z <= -545f || pos2D.DistanceTo(CrucibleCenter) < 42f)
        {
            return "Northern Snow Tundra & Routamuuri (Lv 16–20)";
        }
        if (pos2D.DistanceTo(KemiTunturiCampCenter) < 48f)
        {
            return "Kemi-Tunturi Permafrost Warfort (Lv 17–20)";
        }
        if (pos2D.DistanceTo(PohjanmaaCampCenter) < 48f)
        {
            return "Pohjanmaa Iron-Mine Stronghold (Lv 15–18)";
        }
        if (pos2D.DistanceTo(TornioCampCenter) < 48f)
        {
            return "Tornio Fjord-Wharf Camp (Lv 11–13)";
        }
        if (pos2D.DistanceTo(KemijokiCampCenter) < 48f)
        {
            return "Kemijoki Timber-Mill Camp (Lv 7–9)";
        }
        if (pos2D.DistanceTo(LansikallioCampCenter) < 44f)
        {
            return "Länsikallio Bandit Stockade (Lv 3–5)";
        }
        if (pos2D.DistanceTo(ItakorpiCampCenter) < 44f)
        {
            return "Itäkorpi Pillager Camp (Lv 3–5)";
        }
        if (pos2D.DistanceTo(MireBoardwalkCenter) < 62f)
        {
            return "Mustaneva Mire Boardwalks (Lv 10–15)";
        }
        if (pos2D.DistanceTo(SeitaCircleCenter) < 60f)
        {
            return "Ancient Seita Stone Circle (Lv 10–15)";
        }
        if (worldPos.Z <= -355f)
        {
            return "Mustaneva Frozen Fells (Lv 10–15)";
        }
        if (pos2D.DistanceTo(GoldDigCenter) < 52f)
        {
            return "Kultajoki Gold-Panning Dig (Lv 4–7)";
        }
        if (IsInRiverChannel(worldPos.X, worldPos.Z, 20f))
        {
            return "Kultajoki River Valley";
        }
        if (pos2D.DistanceTo(WatchtowerCenter) < 62f)
        {
            return "Kainuu Fell Watchtower Ruin (Lv 5–9)";
        }
        if (pos2D.DistanceTo(BearWoodsCenter) < 65f)
        {
            return "Western Kontio Bear Woods (Lv 7–9)";
        }
        if (pos2D.DistanceTo(FrozenTarnCenter) < 58f)
        {
            return "Inarinlampi Frozen Tarn (Lv 2–5)";
        }
        if (pos2D.DistanceTo(BirchGroveCenter) < 58f)
        {
            return "Eastern Ruska Birch Grove (Lv 1–4)";
        }
        if (worldPos.Z <= -175f)
        {
            return "Kainuu Rolling Fells (Lv 5–9)";
        }

        return "Rovakylä Timber Village (Lv 1–4)";
    }

    /// <summary>
    /// Deterministic open Tunturi-Lappi heightfield shared by Terrain3D, Jolt physics, POIs, flora, and AI.
    /// Features rolling walkable fells across East, Center &amp; West without restrictive canyon walls.
    /// </summary>
    public float SampleLaplandHeight(float x, float z)
    {
        if (x > 2000f && ChallengeDungeonService.TrySampleActiveDungeonHeight(x, z, out float dungeonHeight))
        {
            return dungeonHeight;
        }

        // Multi-frequency open rolling Tunturi-Lappi swells across both X and Z.
        float rollingFells =
            MathF.Sin(x * 0.022f + 0.4f) * MathF.Cos(z * 0.020f - 0.3f) * 3.6f +
            MathF.Cos(x * 0.048f - 0.9f) * MathF.Sin(z * 0.042f + 0.7f) * 1.60f +
            MathF.Sin((x - z) * 0.014f) * 1.9f;

        // Pronounced mountain ridges & twin fell ranges breaking long direct sightlines from Rovakylä
        // toward the northern Routamuuri Wall while keeping roads & valleys smoothly passable.
        Vector2 pXZ = new(x, z);
        float kuraSaddle = MathF.Exp(-MathF.Pow((z + 168f) / 64f, 2f)) * (10.5f + 2.5f * MathF.Cos(x * 0.02f));
        float kuraWestPeak = MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(-62f, -172f)) / (58f * 58f)) * 18.5f;
        float kuraEastPeak = MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(64f, -176f)) / (58f * 58f)) * 18.0f;

        float tunduraSaddle = MathF.Exp(-MathF.Pow((z + 378f) / 68f, 2f)) * (11.5f + 2.8f * MathF.Sin(x * 0.018f));
        float tunduraWestPeak = MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(-36f, -372f)) / (62f * 62f)) * 18.5f;
        float tunduraEastPeak = MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(46f, -386f)) / (62f * 62f)) * 18.0f;

        float outerFells =
            MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(-265f, -210f)) / (92f * 92f)) * 19.5f +
            MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(285f, -345f)) / (94f * 94f)) * 19.5f +
            MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(-275f, -525f)) / (96f * 96f)) * 21.0f +
            MathF.Exp(-pXZ.DistanceSquaredTo(new Vector2(275f, -62f)) / (82f * 82f)) * 15.0f;

        float southRim = SmoothStep(44f, 82f, z) * (15.0f + 5.0f * MathF.Cos(x * 0.018f));

        // Gradual northern rise toward the Tundra & Routamuuri Plateau.
        float gentleNorthClimb = SmoothStep(-40f, -200f, z) * 2.2f + SmoothStep(-520f, -665f, z) * 7.8f;

        float mountainHeight = kuraSaddle + kuraWestPeak + kuraEastPeak + tunduraSaddle + tunduraWestPeak + tunduraEastPeak + outerFells + southRim;
        float rawHeight = 1.6f + gentleNorthClimb + rollingFells + mountainHeight;

        // Carve wider, gentler mountain passes along footpaths so trails stay comfortably walkable.
        float pathDist = GetNearestFootpathDistance(x, z);
        if (pathDist < 24.0f)
        {
            float passMask = 1.0f - SmoothStep(5.0f, 24.0f, pathDist);
            float roadFlatten = 1.0f - SmoothStep(2.5f, 9.5f, pathDist);
            float passTarget = 1.6f + gentleNorthClimb + (rollingFells * (1.0f - 0.65f * roadFlatten)) + (mountainHeight * 0.52f);
            rawHeight = Mathf.Lerp(rawHeight, passTarget, passMask * 0.85f);
        }

        // POI 1: Flat Rovakylä Timber Village plateau around (0, 0) (expanded spacious village clearing).
        float campDist = MathF.Sqrt(x * x + z * z);
        float campBlend = 1.0f - SmoothStep(40f, 68f, campDist);
        rawHeight = Mathf.Lerp(rawHeight, 0.0f, campBlend);

        // POI 2: Eastern Ruska Birch Grove knoll around (+115, -95).
        float groveDist = new Vector2(x, z).DistanceTo(BirchGroveCenter);
        float groveBlend = 1.0f - SmoothStep(14f, 44f, groveDist);
        rawHeight = Mathf.Lerp(rawHeight, 4.2f, groveBlend * 0.72f);

        // POI 3: Western Frozen Tarn (Inarinlampi) wide lakeside shelf & shallow basin (-1.25m) around (-125, -145).
        float tarnDist = new Vector2(x, z).DistanceTo(FrozenTarnCenter);
        if (tarnDist < 62f)
        {
            float shoreShelf = 1.0f - SmoothStep(30f, 62f, tarnDist);
            float lakeBowl = 1.0f - SmoothStep(18f, 34f, tarnDist);
            rawHeight = Mathf.Lerp(rawHeight, 2.2f, shoreShelf * 0.88f);
            rawHeight = Mathf.Lerp(rawHeight, -1.25f, lakeBowl);
        }

        // Level lakeside homestead terrace for Kalastaja Aino's cabin so it never clips into the western ridge slope.
        Vector2 tarnCabinCenter = FrozenTarnCenter + new Vector2(36f, -18f);
        float tarnCabinDist = pXZ.DistanceTo(tarnCabinCenter);
        if (tarnCabinDist < 19f)
        {
            float cabinPadBlend = 1.0f - SmoothStep(8.5f, 19.0f, tarnCabinDist);
            rawHeight = Mathf.Lerp(rawHeight, 2.4f, cabinPadBlend);
        }

        // Level ridge-shoulder terrace for Tietäjä Väinämö's Seita Sage Camp around (+32, -352).
        float vainamoDist = pXZ.DistanceTo(VainamoCampCenter);
        if (vainamoDist < 24f)
        {
            float vainamoBlend = 1.0f - SmoothStep(10.5f, 24.0f, vainamoDist);
            rawHeight = Mathf.Lerp(rawHeight, 31.4f, vainamoBlend);
        }

        // POI 4a: Kainuu Fell Watchtower Ruin hilltop terrace around (+125, -285).
        float towerDist = new Vector2(x, z).DistanceTo(WatchtowerCenter);
        float towerBlend = 1.0f - SmoothStep(12f, 44f, towerDist);
        rawHeight = Mathf.Lerp(rawHeight, 9.6f, towerBlend);

        // POI 4b: Western Kontio Bear Woods gently undulating clearing around (-135, -295).
        float bearDist = new Vector2(x, z).DistanceTo(BearWoodsCenter);
        float bearBlend = 1.0f - SmoothStep(16f, 48f, bearDist);
        rawHeight = Mathf.Lerp(rawHeight, 6.2f, bearBlend * 0.78f);

        // POI 5a: Mustaneva Mire sunken basin around (-95, -455).
        float mireDist = new Vector2(x, z).DistanceTo(MireBoardwalkCenter);
        float mireBlend = 1.0f - SmoothStep(22f, 56f, mireDist);
        rawHeight = Mathf.Lerp(rawHeight, 1.4f, mireBlend * 0.88f);

        // POI 5b: Ancient Seita Stone Circle sacred terrace around (+110, -475).
        float seitaDist = new Vector2(x, z).DistanceTo(SeitaCircleCenter);
        float seitaBlend = 1.0f - SmoothStep(15f, 46f, seitaDist);
        rawHeight = Mathf.Lerp(rawHeight, 8.6f, seitaBlend);

        // 3 Fortified Outpost Camp Plateaus (Kemijoki +355,-195 | Tornio -360,-345 | Pohjanmaa +350,-515)
        float kemijokiDist = new Vector2(x, z).DistanceTo(KemijokiCampCenter);
        if (kemijokiDist < 56f)
        {
            rawHeight = Mathf.Lerp(rawHeight, 5.4f, 1.0f - SmoothStep(25.5f, 55.0f, kemijokiDist));
        }

        float tornioDist = new Vector2(x, z).DistanceTo(TornioCampCenter);
        if (tornioDist < 56f)
        {
            rawHeight = Mathf.Lerp(rawHeight, 6.6f, 1.0f - SmoothStep(25.5f, 55.0f, tornioDist));
        }

        float pohjanmaaDist = new Vector2(x, z).DistanceTo(PohjanmaaCampCenter);
        if (pohjanmaaDist < 56f)
        {
            rawHeight = Mathf.Lerp(rawHeight, 9.2f, 1.0f - SmoothStep(25.5f, 55.0f, pohjanmaaDist));
        }

        float kemitunturiDist = new Vector2(x, z).DistanceTo(KemiTunturiCampCenter);
        if (kemitunturiDist < 56f)
        {
            rawHeight = Mathf.Lerp(rawHeight, 10.0f, 1.0f - SmoothStep(25.5f, 55.0f, kemitunturiDist));
        }

        float lansikallioDist = new Vector2(x, z).DistanceTo(LansikallioCampCenter);
        if (lansikallioDist < 52f)
        {
            rawHeight = Mathf.Lerp(rawHeight, 4.6f, 1.0f - SmoothStep(24.0f, 51.0f, lansikallioDist));
        }

        float itakorpiDist = new Vector2(x, z).DistanceTo(ItakorpiCampCenter);
        if (itakorpiDist < 52f)
        {
            rawHeight = Mathf.Lerp(rawHeight, 4.8f, 1.0f - SmoothStep(24.0f, 51.0f, itakorpiDist));
        }

        // POI 2b: Kultajoki Gold-Panning Dig terrace around (+228, -238) on the northern river bluff.
        float goldDist = pXZ.DistanceTo(GoldDigCenter);
        if (goldDist < 54f)
        {
            float goldBlend = 1.0f - SmoothStep(18f, 52f, goldDist);
            rawHeight = Mathf.Lerp(rawHeight, 4.6f, goldBlend * 0.92f);
        }

        // POI 6: Flat Gate Crucible Arena plateau around (0, -685).
        float crucibleDist = new Vector2(x, z).DistanceTo(CrucibleCenter);
        float crucibleBlend = 1.0f - SmoothStep(28f, 60f, crucibleDist);
        rawHeight = Mathf.Lerp(rawHeight, 10.0f, crucibleBlend);

        // Kultajoki River Valley Channel meandering across X = [-480..+480] (gradual 48m valley banks to Y = -0.85m riverbed).
        float riverDist = MathF.Abs(z - GetRiverCenterZ(x));
        if (riverDist < 48f)
        {
            float bankT = 1.0f - SmoothStep(11.0f, 48.0f, riverDist);
            float bedT = 1.0f - SmoothStep(4.5f, 11.5f, riverDist);
            rawHeight = Mathf.Lerp(rawHeight, 3.6f, bankT * 0.85f);
            rawHeight = Mathf.Lerp(rawHeight, -0.85f, bedT);
        }

        // Northern Routamuuri permafrost wall ridge behind Z = -716 (keeping central gateway passable).
        if (z < -716f)
        {
            float wallFactor = SmoothStep(-716f, -734f, z);
            float gatePassMask = SmoothStep(5.5f, 13.0f, MathF.Abs(x));
            rawHeight = Mathf.Lerp(rawHeight, MathF.Max(rawHeight, 10.0f + wallFactor * 12.0f * gatePassMask), wallFactor);
            if (MathF.Abs(x) <= 6.5f)
            {
                rawHeight = Mathf.Lerp(rawHeight, 10.0f, wallFactor * 0.94f);
            }
        }

        return Mathf.Clamp(rawHeight, -1.6f, 44.0f);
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
        ChallengeDungeonService.ResetForNewSession();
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
            material.AutoShaderEnabled = false;
            material.ProjectionEnabled = true;
            material.MacroVariationEnabled = true;
            material.DualScalingEnabled = true;
            material.WorldBackground = Terrain3DMaterial.WorldBackgroundEnum.None;
            terrain.Material = material;

            Terrain3DAssets assets = terrain.Assets ?? Terrain3DAssets.Instantiate();
            if (!NordicPbrLibrary.TryConfigureTerrain3DAssets(assets))
            {
                ConfigureProceduralTerrainTextures(assets);
            }
            terrain.Assets = assets;

            // Pre-encode 17-step Terrain3D ControlMap blend LUTs via Terrain3DUtil (0=Forest, 1=Rock, 2=Snow, 3=Trail).
            const int lutSteps = 16;
            float[] trailLut = BuildControlBlendLut(0, 3, lutSteps);
            float[] snowLut = BuildControlBlendLut(0, 2, lutSteps);
            float[] snowTrailLut = BuildControlBlendLut(3, 2, lutSteps);
            float[] rockLut = BuildControlBlendLut(0, 1, lutSteps);
            float[] snowRockLut = BuildControlBlendLut(2, 1, lutSteps);

            Terrain3DData data = terrain.Data;
            Vector2I[] regionCoords =
            {
                new(-2, -3), new(-1, -3), new(0, -3), new(1, -3),
                new(-2, -2), new(-1, -2), new(0, -2), new(1, -2),
                new(-2, -1), new(-1, -1), new(0, -1), new(1, -1),
                new(-2,  0), new(-1,  0), new(0,  0), new(1,  0)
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
                Image? controlMap = region.ControlMap;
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
                            Color mapTint = tint.Lerp(Colors.White, 0.72f);
                            colorMap.SetPixel(px, pz, new Color(
                                MathF.Max(0.75f, mapTint.R),
                                MathF.Max(0.75f, mapTint.G),
                                MathF.Max(0.76f, mapTint.B),
                                0.50f));
                        }
                        if (controlMap is not null)
                        {
                            float ctrlFloat = SampleTerrainControlPixel(
                                worldX, worldZ, h,
                                trailLut, snowLut, snowTrailLut, rockLut, snowRockLut, lutSteps);
                            controlMap.SetPixel(px, pz, new Color(ctrlFloat, 0f, 0f, 1f));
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
                if (controlMap is not null)
                {
                    region.SetMap(Terrain3DRegion.MapType.Control, controlMap);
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

    private static float[] BuildControlBlendLut(long baseId, long overlayId, int steps)
    {
        float[] lut = new float[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            long blend = (long)Mathf.RoundToInt((i / (float)steps) * 255f);
            long bits = Terrain3DUtil.EncBase(baseId)
                | Terrain3DUtil.EncOverlay(overlayId)
                | Terrain3DUtil.EncBlend(blend)
                | Terrain3DUtil.EncAuto(false);
            lut[i] = (float)Terrain3DUtil.AsFloat(bits);
        }
        return lut;
    }

    private float SampleTerrainControlPixel(
        float x,
        float z,
        float h,
        float[] trailLut,
        float[] snowLut,
        float[] snowTrailLut,
        float[] rockLut,
        float[] snowRockLut,
        int steps)
    {
        // Steepness check for exposed Lapland granite cliffs & tarn basin rim.
        Vector3 n = SampleLaplandNormal(x, z);
        float slope = 1.0f - n.Y;
        float tarnDist = new Vector2(x, z).DistanceTo(FrozenTarnCenter);
        float riverDist = MathF.Abs(z - GetRiverCenterZ(x));
        float shoreRock = (tarnDist > 21f && tarnDist < 31f)
            ? (1.0f - SmoothStep(25f, 31f, tarnDist)) * 0.72f
            : (riverDist < 15.5f ? (1.0f - SmoothStep(8.5f, 15.5f, riverDist)) * 0.78f : 0f);
        float rockWeight = Mathf.Max(SmoothStep(0.145f, 0.34f, slope), shoreRock);
        if (h > 13.0f)
        {
            rockWeight *= SmoothStep(0.18f, 0.36f, slope);
        }

        // Deep Finnish Lapland winter snow blanket across valleys and summits (thick snowdrifts everywhere, 100% snow domes on bare hilltops).
        float driftNoise =
            MathF.Sin(x * 0.048f + 0.7f) * MathF.Cos(z * 0.044f - 0.5f) * 0.5f +
            MathF.Sin((x - z) * 0.085f) * 0.25f + 0.40f;
        float northSnowProgress = SmoothStep(75f, -210f, z);
        float elevationSnow = Mathf.Clamp((h - 1.8f) / 4.2f, 0f, 1f);
        float snowWeight = Mathf.Clamp(
            0.62f + (driftNoise * 0.28f) + (northSnowProgress * 0.32f) + (elevationSnow * 0.42f),
            0f,
            1f);
        if (h >= 11.0f)
        {
            snowWeight = MathF.Max(snowWeight, SmoothStep(11.0f, 14.5f, h));
        }

        // Keep clean packed snow across Rovakylä village yards, melting tightly only right beside the Campfire and Forge Hearth.
        float campDist = MathF.Sqrt(x * x + z * z);
        if (campDist < 58f)
        {
            float townSnowFloor = 0.84f * (1.0f - SmoothStep(42f, 58f, campDist));
            snowWeight = MathF.Max(snowWeight, townSnowFloor);
        }

        float fireDist = new Vector2(x, z + 6.5f).Length();
        float forgeDist = new Vector2(x - 15.5f, z + 6.2f).Length();
        snowWeight *= SmoothStep(2.6f, 5.4f, fireDist) * SmoothStep(2.4f, 4.8f, forgeDist);

        if (rockWeight > 0.15f)
        {
            int rIdx = Mathf.Clamp(Mathf.RoundToInt(rockWeight * steps), 0, steps);
            return snowWeight > 0.42f ? snowRockLut[rIdx] : rockLut[rIdx];
        }

        // Frosted slate courtyard, town avenues, & frontier footpaths connecting POIs across the frontier.
        float campPlaza = 1.0f - SmoothStep(6.8f, 9.2f, fireDist);
        float townPath = 1.0f - SmoothStep(1.5f, 2.7f, GetTownPathwayDistance(x, z));
        float pathDist = GetNearestFootpathDistance(x, z);
        float pathGravel = (z < -20f && z > RoutamuuriWallZ + 4f)
            ? (1.0f - SmoothStep(1.8f, 4.6f, pathDist))
            : 0f;
        float trailWeight = Mathf.Max(campPlaza, Mathf.Max(townPath, pathGravel));

        if (trailWeight > 0.18f)
        {
            if (townPath > 0.25f || campPlaza > 0.25f)
            {
                float paveStrength = Mathf.Max(townPath, campPlaza);
                int rIdx = Mathf.Clamp(Mathf.RoundToInt(paveStrength * 0.78f * steps), 0, steps);
                return snowWeight > 0.55f ? snowRockLut[rIdx] : rockLut[rIdx];
            }

            // Keep packed frost-snow patches across frontier footpaths alike
            float trailSnow = Mathf.Clamp(snowWeight * 0.88f, 0.48f, 0.94f);
            if (trailSnow > 0.15f)
            {
                int stIdx = Mathf.Clamp(Mathf.RoundToInt(trailSnow * steps), 0, steps);
                return snowTrailLut[stIdx];
            }

            int tIdx = Mathf.Clamp(Mathf.RoundToInt(trailWeight * steps), 0, steps);
            return trailLut[tIdx];
        }

        int snIdx = Mathf.Clamp(Mathf.RoundToInt(snowWeight * steps), 0, steps);
        return snowLut[snIdx];
    }

    private static void ConfigureProceduralTerrainTextures(Terrain3DAssets assets)
    {
        assets.ClearTextures(update: false);

        Terrain3DTextureAsset mossTex = CreateProceduralTerrainTexture(
            id: 0,
            name: "Nordic Boreal Moss & Needles",
            seed: 101,
            frequency: 0.045f,
            baseColor: new Color(0.20f, 0.25f, 0.22f),
            detailColor: new Color(0.30f, 0.34f, 0.29f),
            roughness: 0.88,
            uvScale: 0.085);

        Terrain3DTextureAsset graniteTex = CreateProceduralTerrainTexture(
            id: 1,
            name: "Lapland Lichen Granite",
            seed: 202,
            frequency: 0.065f,
            baseColor: new Color(0.36f, 0.39f, 0.43f),
            detailColor: new Color(0.48f, 0.51f, 0.56f),
            roughness: 0.78,
            uvScale: 0.068);

        Terrain3DTextureAsset snowTex = CreateProceduralTerrainTexture(
            id: 2,
            name: "Moonlit Arctic Snow",
            seed: 303,
            frequency: 0.035f,
            baseColor: new Color(0.76f, 0.82f, 0.90f),
            detailColor: new Color(0.88f, 0.92f, 0.98f),
            roughness: 0.62,
            uvScale: 0.075);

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

    private void BuildExactJoltHeightmapCollision()
    {
        const int minX = -512;
        const int maxX = 512;
        const int minZ = -768;
        const int maxZ = 96;
        int mapWidth = (maxX - minX) + 1;
        int mapDepth = (maxZ - minZ) + 1;

        float[] mapData = new float[mapWidth * mapDepth];
        for (int zIdx = 0; zIdx < mapDepth; zIdx++)
        {
            float worldZ = minZ + zIdx;
            int rowOffset = zIdx * mapWidth;
            for (int xIdx = 0; xIdx < mapWidth; xIdx++)
            {
                float worldX = minX + xIdx;
                mapData[rowOffset + xIdx] = SampleLaplandHeight(worldX, worldZ);
            }
        }

        HeightMapShape3D heightShape = new HeightMapShape3D
        {
            MapWidth = mapWidth,
            MapDepth = mapDepth,
            MapData = mapData
        };

        StaticBody3D groundBody = new StaticBody3D
        {
            Name = "LaplandExactHeightmapBody",
            CollisionLayer = 1u | 16u,
            CollisionMask = 1u
        };
        AddChild(groundBody);

        CollisionShape3D groundCollider = new CollisionShape3D
        {
            Name = "LaplandExactHeightmapCollider",
            Position = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f),
            Shape = heightShape
        };
        groundBody.AddChild(groundCollider);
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
                    Roughness = 0.86f,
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
        // Cold Nordic slate, deep boreal moss, and moonlit snowdrifts matching storyboard key art.
        Vector2 pos2D = new(x, z);

        float ruskaWave = MathF.Sin(x * 0.036f + 0.5f) * MathF.Cos(z * 0.032f - 0.4f) * 0.5f + 0.5f;
        float heatherPatch = MathF.Sin((x + z) * 0.065f) * 0.5f + 0.5f;

        Color borealMoss = new Color(0.32f, 0.38f, 0.35f);
        Color mutedPeat = new Color(0.45f, 0.40f, 0.35f);
        Color frostHeather = new Color(0.38f, 0.36f, 0.42f);

        Color groundColor = borealMoss.Lerp(mutedPeat, ruskaWave * 0.56f);
        groundColor = groundColor.Lerp(frostHeather, heatherPatch * 0.38f);

        // Eastern Ruska Birch Grove subtle muted amber undergrowth.
        float groveBlend = 1.0f - SmoothStep(24f, 52f, pos2D.DistanceTo(BirchGroveCenter));
        groundColor = groundColor.Lerp(new Color(0.54f, 0.46f, 0.34f), groveBlend * 0.52f);

        // Mustaneva Mire cold peatland & mist tint.
        float mireBlend = 1.0f - SmoothStep(24f, 55f, pos2D.DistanceTo(MireBoardwalkCenter));
        groundColor = groundColor.Lerp(new Color(0.32f, 0.41f, 0.43f), mireBlend * 0.78f);

        // Western Frozen Tarn slate-pebble & blue-ice shoreline.
        float tarnDist = pos2D.DistanceTo(FrozenTarnCenter);
        if (tarnDist < 34f)
        {
            float shoreBlend = 1.0f - SmoothStep(22f, 34f, tarnDist);
            groundColor = groundColor.Lerp(new Color(0.50f, 0.58f, 0.66f), shoreBlend * 0.85f);
        }

        // Kultajoki River dark wet shingle bed & slate-gravel shoreline.
        float riverDist = MathF.Abs(z - GetRiverCenterZ(x));
        if (riverDist < 15.0f)
        {
            float rBlend = 1.0f - SmoothStep(8.0f, 15.0f, riverDist);
            groundColor = groundColor.Lerp(new Color(0.24f, 0.31f, 0.36f), rBlend * 0.88f);
        }

        // High treeless fells above 12.0m transition smoothly into clean windswept arctic summit snow.
        if (height > 12.0f)
        {
            float summitSnowBlend = SmoothStep(12.0f, 16.5f, height);
            groundColor = groundColor.Lerp(new Color(0.94f, 0.97f, 1.00f), summitSnowBlend * 0.88f);
        }

        // Rovakylä Village & Outpost Camp dark wet charcoal-slate cobble courtyards (firelight contrasts warmly!).
        float townDist = pos2D.DistanceTo(VillageCenter);
        float outpostDist = MathF.Min(
            MathF.Min(pos2D.DistanceTo(KemijokiCampCenter), pos2D.DistanceTo(TornioCampCenter)),
            MathF.Min(
                MathF.Min(pos2D.DistanceTo(PohjanmaaCampCenter), pos2D.DistanceTo(KemiTunturiCampCenter)),
                MathF.Min(pos2D.DistanceTo(LansikallioCampCenter), pos2D.DistanceTo(ItakorpiCampCenter))));
        if (townDist < 44f)
        {
            float townPlazaBlend = 1.0f - SmoothStep(26f, 44f, townDist);
            groundColor = groundColor.Lerp(new Color(0.64f, 0.68f, 0.76f), townPlazaBlend * 0.90f);
        }
        else if (outpostDist < 24f)
        {
            float plazaBlend = 1.0f - SmoothStep(13f, 24f, outpostDist);
            groundColor = groundColor.Lerp(new Color(0.64f, 0.68f, 0.76f), plazaBlend * 0.90f);
        }

        // Cold slate-stone footpaths connecting POIs across the frontier.
        float pathDist = GetNearestFootpathDistance(x, z);
        if (pathDist < 4.8f && z < -4f && z > RoutamuuriWallZ + 4f)
        {
            float pathMask = 1.0f - SmoothStep(2.0f, 4.8f, pathDist);
            Color wetSlatePath = new Color(0.41f, 0.44f, 0.50f);
            Color frostPath = new Color(0.66f, 0.74f, 0.84f);
            Color targetPath = wetSlatePath.Lerp(frostPath, SmoothStep(-360f, -640f, z));
            groundColor = groundColor.Lerp(targetPath, pathMask * 0.88f);
        }

        // Moon-tinted Arctic Snow drifts across fells, town perimeter & northern approaches.
        float drift = MathF.Sin(x * 0.048f + 0.7f) * MathF.Cos(z * 0.044f - 0.5f) * 0.5f + 0.5f;
        float snowFactor = MathF.Max(
            0.66f + drift * 0.24f,
            MathF.Max((height - 2.0f) / 4.5f, SmoothStep(65f, -210f, z) * 0.92f + drift * 0.22f));
        if (townDist < 12f)
        {
            snowFactor *= SmoothStep(4.0f, 12f, townDist);
        }
        else if (outpostDist < 21f)
        {
            snowFactor *= SmoothStep(9.5f, 21f, outpostDist) * 0.72f;
        }
        snowFactor = Mathf.Clamp(snowFactor, 0f, 1.0f);

        Color moonlitSnow = new Color(0.90f, 0.94f, 0.99f);
        return groundColor.Lerp(moonlitSnow, snowFactor);
    }

    private void BuildRovakylaCamp()
    {
        Node3D campRoot = new Node3D { Name = "RovakylaFrontierCamp" };
        AddChild(campRoot);

        StandardMaterial3D timberMat = NordicPbrLibrary.TimberPlanks;
        StandardMaterial3D roofMat = NordicPbrLibrary.DarkRoofTimber;
        StandardMaterial3D stoneMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D ironMat = new StandardMaterial3D { AlbedoColor = new Color(0.28f, 0.30f, 0.33f), Metallic = 0.85f, Roughness = 0.35f };
        StandardMaterial3D windowGlowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.72f, 0.34f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.64f, 0.24f),
            EmissionEnergyMultiplier = 2.2f
        };
        StandardMaterial3D emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.42f, 0.10f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.46f, 0.10f),
            EmissionEnergyMultiplier = 3.2f
        };

        // Central Campfire at (0, h, -6.5).
        float fireY = SampleLaplandHeight(0f, -6.5f);
        Node3D campfire = new Node3D { Name = "Campfire", Position = new Vector3(0f, fireY, -6.5f) };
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
            LightColor = new Color(1.0f, 0.58f, 0.22f),
            LightEnergy = 2.8f,
            OmniRange = 16.0f,
            Position = new Vector3(0f, 1.35f, 0f)
        });
        AddStaticCollider(campfire, new CylinderShape3D { Radius = 1.22f, Height = 1.20f }, new Vector3(0f, 0.60f, 0f), name: "CampfireCollider");
        SpawnFireAndEmbersVfx(campfire, new Vector3(0f, 0.24f, 0f), scale: 1.15f);

        // Class-Shared Town Storage Strongbox near the central campfire at StashWorldPosition.
        Node3D stashNode = new Node3D
        {
            Name = "RovakylaClassStrongbox",
            Position = StashWorldPosition,
            Rotation = new Vector3(0f, 0.45f, 0f)
        };
        campRoot.AddChild(stashNode);
        StandardMaterial3D brassMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.84f, 0.66f, 0.28f),
            Metallic = 0.88f,
            Roughness = 0.28f,
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.72f, 0.24f),
            EmissionEnergyMultiplier = 0.45f
        };
        AddStaticBoxOrMesh(stashNode, new BoxMesh { Size = new Vector3(1.85f, 0.90f, 1.25f) }, stoneMat, new Vector3(0f, -0.32f, 0f), withCollider: true);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ClassStrongbox, Vector3.One * 1.18f, "StrongboxGlb") is { } strongboxGlb)
        {
            strongboxGlb.Position = new Vector3(0f, 0.12f, 0f);
            stashNode.AddChild(strongboxGlb);
            var stashBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.72f, 0f) };
            stashBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.68f, 1.18f, 1.08f) } });
            stashNode.AddChild(stashBody);
        }
        else
        {
            AddStaticBoxOrMesh(stashNode, new BoxMesh { Size = new Vector3(1.62f, 0.86f, 1.04f) }, timberMat, new Vector3(0f, 0.56f, 0f), withCollider: true);
            AddStaticBoxOrMesh(stashNode, new BoxMesh { Size = new Vector3(1.68f, 0.24f, 1.08f) }, roofMat, new Vector3(0f, 1.06f, 0f), withCollider: false);
            AddStaticBoxOrMesh(stashNode, new BoxMesh { Size = new Vector3(0.14f, 1.06f, 1.10f) }, ironMat, new Vector3(-0.54f, 0.66f, 0f), withCollider: false);
            AddStaticBoxOrMesh(stashNode, new BoxMesh { Size = new Vector3(0.14f, 1.06f, 1.10f) }, ironMat, new Vector3(0.54f, 0.66f, 0f), withCollider: false);
            AddStaticBoxOrMesh(stashNode, new BoxMesh { Size = new Vector3(0.28f, 0.30f, 0.10f) }, brassMat, new Vector3(0f, 0.88f, 0.54f), withCollider: false);
        }
        stashNode.AddChild(new OmniLight3D
        {
            Name = "StrongboxLanternGlow",
            LightColor = new Color(1.0f, 0.80f, 0.38f),
            LightEnergy = 1.6f,
            OmniRange = 6.5f,
            Position = new Vector3(0f, 1.45f, 0.45f)
        });
        stashNode.AddChild(new Label3D
        {
            Name = "StrongboxLabel3D",
            Text = "❖ Town Stash",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 24,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Modulate = new Color(0.98f, 0.86f, 0.46f),
            OutlineModulate = new Color(0.03f, 0.04f, 0.06f),
            Position = new Vector3(0f, 2.35f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        });

        // Rovakylä Frontier Waystone Portal Arch at PortalWorldPosition (0, h, -10.8)
        Node3D portalNode = new Node3D
        {
            Name = "RovakylaWaystonePortal",
            Position = PortalWorldPosition
        };
        campRoot.AddChild(portalNode);
        var portalRuneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.32f, 0.88f, 1.0f),
            EmissionEnabled = true,
            Emission = new Color(0.28f, 0.85f, 1.0f),
            EmissionEnergyMultiplier = 2.6f
        };
        var portalVeilMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(0.26f, 0.82f, 1.0f, 0.42f)
        };
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.GraniteWaystoneArch, Vector3.One * 1.10f, "WaystoneArchGlb") is { } waystoneGlb)
        {
            waystoneGlb.Position = new Vector3(0f, -0.05f, 0f);
            portalNode.AddChild(waystoneGlb);
            foreach (float sideX in new[] { -1.25f, 1.25f })
            {
                var pillarCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(sideX, 1.90f, 0f) };
                pillarCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.92f, 3.80f, 1.45f) } });
                portalNode.AddChild(pillarCol);
            }
        }
        else
        {
            AddStaticBoxOrMesh(portalNode, new CylinderMesh { TopRadius = 2.15f, BottomRadius = 2.40f, Height = 0.72f, RadialSegments = 16 }, stoneMat, new Vector3(0f, -0.18f, 0f), withCollider: true);
            AddStaticBoxOrMesh(portalNode, new BoxMesh { Size = new Vector3(0.56f, 3.30f, 0.56f) }, stoneMat, new Vector3(-1.35f, 1.65f, 0f), new Vector3(0f, 0f, -0.05f), withCollider: true);
            AddStaticBoxOrMesh(portalNode, new BoxMesh { Size = new Vector3(0.56f, 3.30f, 0.56f) }, stoneMat, new Vector3(1.35f, 1.65f, 0f), new Vector3(0f, 0f, 0.05f), withCollider: true);
            AddStaticBoxOrMesh(portalNode, new BoxMesh { Size = new Vector3(3.45f, 0.52f, 0.68f) }, stoneMat, new Vector3(0f, 3.36f, 0f), withCollider: true);
        }
        AddStaticBoxOrMesh(portalNode, new TorusMesh { InnerRadius = 1.05f, OuterRadius = 1.24f, Rings = 24, RingSegments = 10 }, portalRuneMat,
            new Vector3(0f, 1.82f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(portalNode, new CylinderMesh { TopRadius = 1.08f, BottomRadius = 1.08f, Height = 0.05f, RadialSegments = 20 }, portalVeilMat,
            new Vector3(0f, 1.82f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        portalNode.AddChild(new OmniLight3D
        {
            Name = "WaystonePortalLight",
            LightColor = new Color(0.34f, 0.88f, 1.0f),
            LightEnergy = 2.2f,
            OmniRange = 9.5f,
            Position = new Vector3(0f, 1.9f, 0.35f)
        });
        portalNode.AddChild(new Label3D
        {
            Name = "WaystonePortalLabel3D",
            Text = "❖ Waystone Portal",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 26,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Modulate = new Color(0.46f, 0.94f, 1.0f),
            OutlineModulate = new Color(0.02f, 0.04f, 0.07f),
            Position = new Vector3(0f, 4.95f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        });

        // Rovakylä Town Elder Challenge Rift Portal Arch at ElderPortalWorldPosition (-10.6, h, -8.8)
        Node3D elderPortalNode = new Node3D
        {
            Name = "RovakylaElderChallengePortal",
            Position = ElderPortalWorldPosition,
            Rotation = new Vector3(0f, 0.48f, 0f)
        };
        campRoot.AddChild(elderPortalNode);
        var elderRuneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.96f, 0.56f, 0.22f),
            EmissionEnabled = true,
            Emission = new Color(0.94f, 0.44f, 0.92f),
            EmissionEnergyMultiplier = 2.4f
        };
        var elderVeilMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(0.86f, 0.42f, 0.96f, 0.52f)
        };
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ElderRiftPortalObelisk, Vector3.One * 1.05f, "ElderWaystoneArchGlb") is { } elderArchGlb)
        {
            elderArchGlb.Position = new Vector3(0f, -0.05f, 0f);
            elderPortalNode.AddChild(elderArchGlb);
            foreach (float sideX in new[] { -1.35f, 1.35f })
            {
                var pillarCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(sideX, 1.90f, 0f) };
                pillarCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.05f, 3.80f, 1.65f) } });
                elderPortalNode.AddChild(pillarCol);
            }
        }
        else
        {
            AddStaticBoxOrMesh(elderPortalNode, new CylinderMesh { TopRadius = 2.0f, BottomRadius = 2.25f, Height = 0.65f, RadialSegments = 16 }, stoneMat, new Vector3(0f, -0.16f, 0f), withCollider: true);
            AddStaticBoxOrMesh(elderPortalNode, new BoxMesh { Size = new Vector3(0.54f, 3.25f, 0.54f) }, stoneMat, new Vector3(-1.32f, 1.62f, 0f), new Vector3(0f, 0f, -0.05f), withCollider: true);
            AddStaticBoxOrMesh(elderPortalNode, new BoxMesh { Size = new Vector3(0.54f, 3.25f, 0.54f) }, stoneMat, new Vector3(1.32f, 1.62f, 0f), new Vector3(0f, 0f, 0.05f), withCollider: true);
            AddStaticBoxOrMesh(elderPortalNode, new BoxMesh { Size = new Vector3(3.38f, 0.50f, 0.64f) }, stoneMat, new Vector3(0f, 3.30f, 0f), withCollider: true);
        }
        AddStaticBoxOrMesh(elderPortalNode, new TorusMesh { InnerRadius = 1.02f, OuterRadius = 1.20f, Rings = 24, RingSegments = 10 }, elderRuneMat,
            new Vector3(0f, 1.80f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        _elderPortalVeilMesh = new MeshInstance3D
        {
            Name = "ElderPortalVeilMesh",
            Mesh = new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.05f, Height = 0.05f, RadialSegments = 20 },
            MaterialOverride = elderVeilMat,
            Position = new Vector3(0f, 1.80f, 0f),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0f, 0f),
            Visible = ChallengeDungeonService.IsPortalOpen
        };
        elderPortalNode.AddChild(_elderPortalVeilMesh);
        _elderPortalLight = new OmniLight3D
        {
            Name = "ElderChallengePortalLight",
            LightColor = new Color(0.95f, 0.52f, 0.88f),
            LightEnergy = 1.15f,
            OmniRange = 9.0f,
            Position = new Vector3(0f, 1.9f, 0.35f)
        };
        elderPortalNode.AddChild(_elderPortalLight);
        _elderPortalLabel3D = new Label3D
        {
            Name = "ElderPortalLabel3D",
            Text = "❖ Challenge Rift",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 25,
            OutlineSize = 7,
            PixelSize = 0.007f,
            Modulate = new Color(0.98f, 0.74f, 0.38f),
            OutlineModulate = new Color(0.02f, 0.03f, 0.06f),
            Position = new Vector3(0f, 5.15f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        elderPortalNode.AddChild(_elderPortalLabel3D);

        if (!_elderPortalSubscribed)
        {
            ChallengeDungeonService.StateChanged += RefreshElderPortalVisuals;
            _elderPortalSubscribed = true;
        }
        RefreshElderPortalVisuals();

        // Town Blacksmith Forge & Anvil at ForgeWorldPosition.
        Node3D forgeNode = new Node3D { Name = "RovakylaBlacksmithForge", Position = ForgeWorldPosition };
        campRoot.AddChild(forgeNode);

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.BlacksmithForgeHearth, Vector3.One * 0.95f, "ForgeHearthGlb") is { } hearthGlb)
        {
            hearthGlb.Position = new Vector3(1.75f, 0f, 0f);
            hearthGlb.Rotation = new Vector3(0f, -Mathf.Pi * 0.5f, 0f);
            forgeNode.AddChild(hearthGlb);
            var hearthCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(1.75f, 1.80f, 0f) };
            hearthCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.15f, 3.60f, 3.15f) } });
            forgeNode.AddChild(hearthCol);
        }
        else
        {
            AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(2.4f, 2.8f, 1.8f) }, stoneMat, new Vector3(1.6f, -0.10f, 0f), withCollider: true);
            AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(1.1f, 3.8f, 1.1f) }, stoneMat, new Vector3(2.1f, 1.5f, 0f), withCollider: true);
            AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(1.1f, 0.35f, 1.0f) }, emberMat, new Vector3(1.2f, 1.28f, 0f), withCollider: false);
        }
        forgeNode.AddChild(new OmniLight3D
        {
            Name = "ForgeHearthLight",
            LightColor = new Color(1.0f, 0.48f, 0.14f),
            LightEnergy = 3.0f,
            OmniRange = 11.0f,
            Position = new Vector3(0.8f, 1.8f, 0f)
        });
        SpawnFireAndEmbersVfx(forgeNode, new Vector3(1.2f, 1.44f, 0f), scale: 0.92f);
        SpawnChimneySmokeVfx(forgeNode, new Vector3(2.1f, 3.55f, 0f));

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.SmithyHornedAnvil, Vector3.One * 1.05f, "SmithyAnvilGlb") is { } anvilGlb)
        {
            anvilGlb.Position = new Vector3(-0.35f, 0f, 0f);
            forgeNode.AddChild(anvilGlb);
            var anvilCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(-0.35f, 0.52f, 0f) };
            anvilCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.52f, Height = 1.05f } });
            forgeNode.AddChild(anvilCol);
        }
        else
        {
            AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.48f, Height = 0.65f }, timberMat, new Vector3(-0.35f, 0.32f, 0f), withCollider: true);
            AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(0.85f, 0.38f, 0.42f) }, ironMat, new Vector3(-0.35f, 0.82f, 0f), withCollider: true);
            AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.16f, Height = 0.45f }, ironMat, new Vector3(-0.88f, 0.86f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
        }

        // Smithy Quenching Water Barrel + Bog-Iron Weapon & Shield Rack beside the Anvil
        var quenchWaterMat = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.34f, 0.44f), Roughness = 0.12f, Metallic = 0.25f };
        AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.30f, Height = 0.82f }, timberMat, new Vector3(-1.32f, 0.41f, 0.72f), withCollider: true);
        AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.35f, Height = 0.06f }, ironMat, new Vector3(-1.32f, 0.62f, 0.72f), withCollider: false);
        AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.29f, BottomRadius = 0.29f, Height = 0.04f }, quenchWaterMat, new Vector3(-1.32f, 0.80f, 0.72f), withCollider: false);

        // Open-sided Timber Smithy Pavilion Roof + Leather Forge Bellows + Whetstone Grindstone
        (float px, float pz)[] smithyPosts = { (-1.65f, -1.65f), (-1.65f, 1.65f), (1.95f, -1.65f), (1.95f, 1.65f) };
        foreach ((float px, float pz) in smithyPosts)
        {
            AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.13f, Height = 3.05f }, roofMat,
                new Vector3(px, 1.52f, pz), withCollider: true);
        }
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(4.15f, 0.16f, 2.25f) }, roofMat,
            new Vector3(0.15f, 3.25f, 0.88f), new Vector3(0.32f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(4.15f, 0.16f, 2.25f) }, roofMat,
            new Vector3(0.15f, 3.25f, -0.88f), new Vector3(-0.32f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(4.02f, 0.11f, 2.12f) }, NordicPbrLibrary.ArcticSnowCap,
            new Vector3(0.15f, 3.36f, 0.85f), new Vector3(0.32f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(4.02f, 0.11f, 2.12f) }, NordicPbrLibrary.ArcticSnowCap,
            new Vector3(0.15f, 3.36f, -0.85f), new Vector3(-0.32f, 0f, 0f), withCollider: false);
        // Hearth Bellows (sculpted Run 11 GLB when GPU active)
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.LeatherForgeBellows, Vector3.One * 0.85f, "ForgeBellowsGlb") is { } bellowsGlb)
        {
            bellowsGlb.Position = new Vector3(1.15f, 0.96f, -1.05f);
            bellowsGlb.Rotation = new Vector3(0f, 0.25f, 0f);
            forgeNode.AddChild(bellowsGlb);
        }
        else
        {
            AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(0.75f, 0.42f, 0.54f) }, NordicPbrLibrary.WeatheredLeather,
                new Vector3(1.15f, 1.28f, -1.10f), new Vector3(0.15f, 0.25f, 0f), withCollider: false);
            AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.07f, Height = 0.55f }, ironMat,
                new Vector3(1.22f, 1.25f, -0.62f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        }
        AddStaticCollider(forgeNode, new BoxShape3D { Size = new Vector3(0.70f, 1.45f, 0.85f) }, new Vector3(1.15f, 0.72f, -1.05f));

        // Pedestal Whetstone Grindstone (sculpted Run 11 GLB when GPU active)
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.WhetstoneGrindstone, Vector3.One * 0.85f, "WhetstoneGlb") is { } whetGlb)
        {
            whetGlb.Position = new Vector3(-1.35f, 0f, -0.92f);
            forgeNode.AddChild(whetGlb);
        }
        else
        {
            AddStaticBoxOrMesh(forgeNode, new BoxMesh { Size = new Vector3(0.58f, 0.62f, 0.46f) }, timberMat,
                new Vector3(-1.35f, 0.31f, -0.92f), withCollider: false);
            AddStaticBoxOrMesh(forgeNode, new CylinderMesh { TopRadius = 0.30f, BottomRadius = 0.30f, Height = 0.14f, RadialSegments = 16 }, stoneMat,
                new Vector3(-1.35f, 0.72f, -0.92f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
        }
        AddStaticCollider(forgeNode, new BoxShape3D { Size = new Vector3(1.05f, 1.05f, 1.05f) }, new Vector3(-1.35f, 0.52f, -0.92f));

        Node3D weaponRack = new Node3D { Name = "SmithyWeaponRack", Position = new Vector3(0.25f, 0f, -2.05f), Rotation = new Vector3(0f, 0.22f, 0f) };
        forgeNode.AddChild(weaponRack);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.WeaponAndArmorRack, Vector3.One * 1.0f, "WeaponAndArmorRackGlb") is { } shieldAxeGlb)
        {
            shieldAxeGlb.Position = new Vector3(0f, 0f, 0.15f);
            weaponRack.AddChild(shieldAxeGlb);
            var rackCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.68f, 0.15f) };
            rackCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.1f, 1.35f, 0.6f) } });
            weaponRack.AddChild(rackCol);
        }
        else
        {
            AddStaticBoxOrMesh(weaponRack, new BoxMesh { Size = new Vector3(1.55f, 1.35f, 0.14f) }, timberMat, new Vector3(0f, 0.68f, 0f), new Vector3(-0.14f, 0f, 0f), withCollider: true);
            AddStaticBoxOrMesh(weaponRack, new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.035f, Height = 1.25f }, timberMat, new Vector3(-0.38f, 0.72f, 0.12f), new Vector3(0f, 0f, 0.12f), withCollider: false);
            AddStaticBoxOrMesh(weaponRack, new BoxMesh { Size = new Vector3(0.28f, 0.16f, 0.06f) }, ironMat, new Vector3(-0.44f, 1.22f, 0.14f), withCollider: false);
            AddStaticBoxOrMesh(weaponRack, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.07f, RadialSegments = 14 }, roofMat, new Vector3(0.32f, 0.78f, 0.14f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(weaponRack, new SphereMesh { Radius = 0.10f }, ironMat, new Vector3(0.32f, 0.78f, 0.19f), withCollider: false);
        }

        Label3D forgeLabel = new Label3D
        {
            Name = "ForgePromptLabel",
            Text = "Rovakylä Forge",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 30,
            OutlineSize = 7,
            PixelSize = 0.0075f,
            Modulate = new Color(1.0f, 0.82f, 0.36f),
            OutlineModulate = new Color(0.04f, 0.03f, 0.02f, 0.95f),
            Position = new Vector3(0.15f, 3.85f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        forgeNode.AddChild(forgeLabel);

        // Log Homestead Cabins with pitched roofs & warm lit windows.
        BuildLogCabin(campRoot, new Vector3(-30.5f, SampleLaplandHeight(-30.5f, -20.5f), -20.5f), yawRadians: 0.42f, timberMat, roofMat, stoneMat, windowGlowMat);
        BuildLogCabin(campRoot, new Vector3(-31.5f, SampleLaplandHeight(-31.5f, 16.5f), 16.5f), yawRadians: -0.55f, timberMat, roofMat, stoneMat, windowGlowMat);
        BuildLogCabin(campRoot, new Vector3(29.8f, SampleLaplandHeight(29.8f, 15.5f), 15.5f), yawRadians: 2.55f, timberMat, roofMat, stoneMat, windowGlowMat);
        BuildLogCabin(campRoot, new Vector3(-17.8f, SampleLaplandHeight(-17.8f, -29.8f), -29.8f), yawRadians: 0.22f, timberMat, roofMat, stoneMat, windowGlowMat);
        BuildLogCabin(campRoot, new Vector3(-13.5f, SampleLaplandHeight(-13.5f, 27.8f), 27.8f), yawRadians: -2.75f, timberMat, roofMat, stoneMat, windowGlowMat);

        // Village Well at (-10.5, h, 13.5) with timber axle crank & hanging water bucket.
        float wellY = SampleLaplandHeight(-10.5f, 13.5f);
        Node3D well = new Node3D { Name = "RovakylaVillageWell", Position = new Vector3(-10.5f, wellY, 13.5f) };
        campRoot.AddChild(well);
        well.AddChild(new OmniLight3D
        {
            Name = "HealingWellGlow",
            Position = new Vector3(0f, 1.55f, 0f),
            LightColor = new Color(0.28f, 0.92f, 0.72f),
            LightEnergy = 1.6f,
            OmniRange = 7.5f,
            ShadowEnabled = false,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 42f,
            DistanceFadeLength = 12f
        });
        well.AddChild(new Label3D
        {
            Name = "HealingWellLabel",
            Text = "✦ Healing Well",
            Position = new Vector3(0f, 3.05f, 0f),
            FontSize = 36,
            PixelSize = 0.0055f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = new Color(0.45f, 0.98f, 0.76f),
            OutlineSize = 6
        });
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.RovakylaVillageWell, Vector3.One * 1.05f, "VillageWellGlb") is { } wellGlb)
        {
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 1.32f, BottomRadius = 1.46f, Height = 0.68f, RadialSegments = 16 }, stoneMat, new Vector3(0f, -0.30f, 0f), withCollider: true);
            wellGlb.Position = new Vector3(0f, 0.02f, 0f);
            well.AddChild(wellGlb);
            var wellBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.32f, 0f) };
            wellBody.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.25f, Height = 2.60f } });
            well.AddChild(wellBody);
        }
        else
        {
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 1.05f, BottomRadius = 1.20f, Height = 2.15f }, stoneMat, new Vector3(0f, -0.12f, 0f), withCollider: true);
            AddStaticBoxOrMesh(well, new TorusMesh { InnerRadius = 0.86f, OuterRadius = 1.12f, Rings = 14, RingSegments = 8 }, stoneMat,
                new Vector3(0f, 0.94f, 0f), new Vector3(0f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.11f, Height = 2.4f }, timberMat, new Vector3(-0.85f, 1.2f, 0f), withCollider: true);
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.11f, Height = 2.4f }, timberMat, new Vector3(0.85f, 1.2f, 0f), withCollider: true);
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = 1.72f }, roofMat,
                new Vector3(0f, 1.76f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.72f }, NordicPbrLibrary.WeatheredLeather,
                new Vector3(0f, 1.40f, 0f), withCollider: false);
            AddStaticBoxOrMesh(well, new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.18f, Height = 0.34f }, timberMat,
                new Vector3(0f, 1.04f, 0f), withCollider: false);
            AddStaticBoxOrMesh(well, new BoxMesh { Size = new Vector3(2.3f, 0.18f, 1.4f) }, roofMat, new Vector3(0f, 2.45f, 0.45f), new Vector3(0.45f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(well, new BoxMesh { Size = new Vector3(2.3f, 0.18f, 1.4f) }, roofMat, new Vector3(0f, 2.45f, -0.45f), new Vector3(-0.45f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(well, new BoxMesh { Size = new Vector3(2.22f, 0.11f, 1.32f) }, NordicPbrLibrary.ArcticSnowCap, new Vector3(0f, 2.55f, 0.44f), new Vector3(0.45f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(well, new BoxMesh { Size = new Vector3(2.22f, 0.11f, 1.32f) }, NordicPbrLibrary.ArcticSnowCap, new Vector3(0f, 2.55f, -0.44f), new Vector3(-0.45f, 0f, 0f), withCollider: false);
        }

        // Build detailed granite flagstone walkways, log benches, barrels, pelt rack & hand-cart inside Rovakylä
        BuildRovakylaVillageDetails(campRoot, timberMat, roofMat, stoneMat, ironMat);
        BuildRovakylaGeneratedAssetGallery(campRoot, stoneMat);
        BuildRovakylaFoliageAndNaturalDressing(campRoot);

        // Low rustic wooden homestead fences with wide exits North, East, West & South (~2x spacious perimeter).
        (float x1, float z1, float x2, float z2)[] fenceSpans =
        {
            (-36f, -32f, -12.0f, -40.5f),
            (12.0f, -40.5f, 36f, -30f),
            (-38f, -8f, -36f, 10f),
            (36f, -8f, 36f, 10f),
            (-34f, 29f, -10f, 33f),
            (10f, 33f, 34f, 28f)
        };
        foreach ((float fx1, float fz1, float fx2, float fz2) in fenceSpans)
        {
            BuildWoodenFenceSegment(campRoot, new Vector2(fx1, fz1), new Vector2(fx2, fz2), timberMat);
        }

        // Hanging Forged-Iron Village Gate Lanterns illuminating Rovakylä's four trail exits
        (float lx, float lz, float lyaw)[] gateLanterns =
        {
            (-4.8f, -35.8f, 0f),
            (4.8f, -35.8f, Mathf.Pi),
            (-34.5f, -6.0f, Mathf.Pi * 0.5f),
            (34.5f, -6.0f, -Mathf.Pi * 0.5f)
        };
        foreach ((float lx, float lz, float lyaw) in gateLanterns)
        {
            float ly = SampleLaplandHeight(lx, lz);
            Node3D post = new Node3D { Position = new Vector3(lx, ly, lz), Rotation = new Vector3(0f, lyaw, 0f) };
            campRoot.AddChild(post);
            if (RenderingServer.GetRenderingDevice() != null &&
                GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.HangingIronLanternPost, Vector3.One * 1.12f, "GateLanternGlb") is { } gateLanternGlb)
            {
                post.AddChild(gateLanternGlb);
                var lanternCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.45f, 0f) };
                lanternCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.18f, Height = 2.9f } });
                post.AddChild(lanternCol);
            }
            else
            {
                AddStaticBoxOrMesh(post, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.11f, Height = 3.2f }, roofMat, new Vector3(0f, 1.45f, 0f), withCollider: true);
                AddStaticBoxOrMesh(post, new BoxMesh { Size = new Vector3(0.75f, 0.09f, 0.09f) }, roofMat, new Vector3(0.32f, 2.95f, 0f), withCollider: false);
                AddStaticBoxOrMesh(post, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.11f, Height = 0.30f }, windowGlowMat, new Vector3(0.62f, 2.72f, 0f), withCollider: false);
            }
            post.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.74f, 0.32f),
                LightEnergy = 1.65f,
                OmniRange = 10.5f,
                Position = new Vector3(0.62f, 2.65f, 0f)
            });
        }

        // Ukko Joulupukki's Korvatunturi Sleigh & Waiting White Reindeer (Valkko) at (16.4, h, -11.8),
        // plus his ambushed overturned sleigh out in the northwest snowdrifts at (-44, -92).
        BuildJoulupukkiPaddockAndAmbushedSleigh(campRoot, timberMat, ironMat);

        // Wind-packed perimeter snowdrifts framing Rovakylä's expanded cabins, fences & well.
        (float sx, float sz, float rx, float rz, float ry)[] townSnowdrifts =
        {
            (-32.0f, -30.0f, 5.2f, 3.0f, 0.35f),
            (27.0f, -31.0f, 5.4f, 3.1f, -0.25f),
            (-35.5f, 5.0f, 4.4f, 5.5f, 0.20f),
            (35.0f, 4.0f, 4.2f, 5.2f, -0.40f),
            (-23.0f, 29.0f, 4.8f, 2.8f, 0.15f),
            (23.0f, 27.5f, 4.6f, 2.6f, -0.30f),
            (-19.5f, -21.0f, 3.4f, 2.5f, 0.42f)
        };
        foreach ((float sx, float sz, float rx, float rz, float ry) in townSnowdrifts)
        {
            float sy = SampleLaplandHeight(sx, sz);
            var driftMesh = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 1.0f, Height = 0.75f, RadialSegments = 16, Rings = 8 },
                MaterialOverride = NordicPbrLibrary.ArcticSnowCap,
                Position = new Vector3(sx, sy - 0.12f, sz),
                Rotation = new Vector3(0f, ry, 0f),
                Scale = new Vector3(rx, 0.55f, rz)
            };
            campRoot.AddChild(driftMesh);
        }
    }

    private void BuildJoulupukkiPaddockAndAmbushedSleigh(Node3D parent, Material timberMat, Material ironMat)
    {
        var redLacquerMat = new StandardMaterial3D { AlbedoColor = new Color(0.68f, 0.14f, 0.14f), Roughness = 0.55f };
        var brassBellMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.98f, 0.82f, 0.28f),
            Metallic = 0.80f,
            Roughness = 0.25f,
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.72f, 0.18f),
            EmissionEnergyMultiplier = 1.4f
        };
        var whiteFurMat = new StandardMaterial3D { AlbedoColor = new Color(0.92f, 0.91f, 0.89f), Roughness = 0.84f };
        var antlerMat = new StandardMaterial3D { AlbedoColor = new Color(0.84f, 0.78f, 0.66f), Roughness = 0.72f };

        // 1. Town Sleigh & Valkko Reindeer beside Ukko Joulupukki in Rovakylä
        float paddockY = SampleLaplandHeight(28.5f, -19.8f);
        Node3D sleighNode = new Node3D
        {
            Name = "JoulupukkiTownSleigh",
            Position = new Vector3(28.5f, paddockY, -19.8f),
            Rotation = new Vector3(0f, -0.45f, 0f)
        };
        parent.AddChild(sleighNode);

        // Wooden runners + crimson sleigh carriage + snow-dusted gift sacks (Run 2 GLB when GPU active)
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.JoulupukkiCarvedSleigh, Vector3.One * 1.22f, "TownSleighGlb") is { } townSleighGlb)
        {
            sleighNode.AddChild(townSleighGlb);
            var sleighCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.85f, 0f) };
            sleighCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.40f, 1.70f, 1.42f) } });
            sleighNode.AddChild(sleighCol);
        }
        else
        {
            AddStaticBoxOrMesh(sleighNode, new BoxMesh { Size = new Vector3(0.10f, 0.10f, 2.5f) }, ironMat, new Vector3(-0.62f, 0.08f, 0f), withCollider: false);
            AddStaticBoxOrMesh(sleighNode, new BoxMesh { Size = new Vector3(0.10f, 0.10f, 2.5f) }, ironMat, new Vector3(0.62f, 0.08f, 0f), withCollider: false);
            AddStaticBoxOrMesh(sleighNode, new BoxMesh { Size = new Vector3(1.36f, 0.52f, 2.05f) }, redLacquerMat, new Vector3(0f, 0.44f, 0f), withCollider: true);
            AddStaticBoxOrMesh(sleighNode, new BoxMesh { Size = new Vector3(1.40f, 0.45f, 0.16f) }, timberMat, new Vector3(0f, 0.86f, 0.96f), withCollider: false);
            AddStaticBoxOrMesh(sleighNode, new SphereMesh { Radius = 0.34f, Height = 0.62f }, whiteFurMat, new Vector3(-0.22f, 0.82f, 0.35f), withCollider: false);
            AddStaticBoxOrMesh(sleighNode, new BoxMesh { Size = new Vector3(0.46f, 0.42f, 0.46f) }, timberMat, new Vector3(0.28f, 0.82f, 0.42f), withCollider: false);
        }

        // Waiting Lapland Reindeer ("Valkko") hitched ahead of the town sleigh (Run 06 GLB when GPU active)
        Node3D reindeerProp = new Node3D { Name = "ValkkoTownProp", Position = new Vector3(0f, 0f, -2.45f) };
        sleighNode.AddChild(reindeerProp);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ValkkoReindeerMount, Vector3.One * 1.25f, "ValkkoTownGlb") is { } valkkoGlb)
        {
            valkkoGlb.Rotation = new Vector3(0f, Mathf.Pi * 0.5f, 0f);
            reindeerProp.AddChild(valkkoGlb);
        }
        else
        {
            AddStaticBoxOrMesh(reindeerProp, new CapsuleMesh { Radius = 0.28f, Height = 1.18f }, whiteFurMat,
                new Vector3(0f, 0.88f, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.05f, Height = 0.72f }, whiteFurMat, new Vector3(-0.16f, 0.38f, -0.36f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.05f, Height = 0.72f }, whiteFurMat, new Vector3(0.16f, 0.38f, -0.36f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.05f, Height = 0.72f }, whiteFurMat, new Vector3(-0.16f, 0.38f, 0.36f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.05f, Height = 0.72f }, whiteFurMat, new Vector3(0.16f, 0.38f, 0.36f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CapsuleMesh { Radius = 0.14f, Height = 0.56f }, whiteFurMat,
                new Vector3(0f, 1.18f, -0.48f), new Vector3(0.45f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CapsuleMesh { Radius = 0.13f, Height = 0.44f }, whiteFurMat,
                new Vector3(0f, 1.38f, -0.68f), new Vector3(Mathf.Pi * 0.46f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.032f, Height = 0.52f }, antlerMat,
                new Vector3(-0.14f, 1.66f, -0.58f), new Vector3(-0.28f, 0f, 0.42f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new CylinderMesh { TopRadius = 0.018f, BottomRadius = 0.032f, Height = 0.52f }, antlerMat,
                new Vector3(0.14f, 1.66f, -0.58f), new Vector3(-0.28f, 0f, -0.42f), withCollider: false);
            AddStaticBoxOrMesh(reindeerProp, new SphereMesh { Radius = 0.08f, Height = 0.16f }, brassBellMat,
                new Vector3(0f, 1.02f, -0.54f), withCollider: false);
        }
        AddStaticCollider(reindeerProp, new BoxShape3D { Size = new Vector3(0.85f, 1.80f, 1.75f) }, new Vector3(0f, 0.90f, 0f));

        // 2. Ambushed Overturned Sleigh & Glowing Brass Sleigh-Bells at (-44, -92)
        float wreckY = SampleLaplandHeight(JoulupukkiSleighSiteCenter.X, JoulupukkiSleighSiteCenter.Y);
        Node3D wreckRoot = new Node3D
        {
            Name = "JoulupukkiOverturnedSleigh",
            Position = new Vector3(JoulupukkiSleighSiteCenter.X, wreckY, JoulupukkiSleighSiteCenter.Y)
        };
        parent.AddChild(wreckRoot);

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.JoulupukkiCarvedSleigh, Vector3.One * 1.05f, "OverturnedSleighGlb") is { } wreckSleighGlb)
        {
            wreckSleighGlb.Position = new Vector3(0f, 0.65f, 0f);
            wreckSleighGlb.Rotation = new Vector3(0.14f, 0.52f, 1.12f);
            wreckRoot.AddChild(wreckSleighGlb);
            var wreckCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.55f, 0f), Rotation = new Vector3(0.14f, 0.52f, 1.12f) };
            wreckCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.90f, 1.45f, 1.25f) } });
            wreckRoot.AddChild(wreckCol);
        }
        else
        {
            AddStaticBoxOrMesh(wreckRoot, new BoxMesh { Size = new Vector3(1.45f, 0.56f, 2.2f) }, redLacquerMat,
                new Vector3(0f, 0.55f, 0f), new Vector3(0.14f, 0.52f, 1.12f), withCollider: true);
            AddStaticBoxOrMesh(wreckRoot, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 2.6f) }, ironMat,
                new Vector3(-0.48f, 0.92f, 0.1f), new Vector3(0.14f, 0.52f, 1.12f), withCollider: false);
        }
        AddStaticBoxOrMesh(wreckRoot, new BoxMesh { Size = new Vector3(0.65f, 0.55f, 0.65f) }, timberMat,
            new Vector3(1.55f, 0.28f, -0.85f), new Vector3(0f, 0.35f, 0f), withCollider: true);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.KorvatunturiSleighBell, Vector3.One * 0.80f, "SleighBell1Glb") is { } bell1Glb &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.KorvatunturiSleighBell, Vector3.One * 0.70f, "SleighBell2Glb") is { } bell2Glb)
        {
            bell1Glb.Position = new Vector3(0.95f, 0.02f, 0.75f);
            wreckRoot.AddChild(bell1Glb);
            bell2Glb.Position = new Vector3(1.32f, 0.02f, 0.48f);
            bell2Glb.Rotation = new Vector3(0.3f, 0.8f, 0f);
            wreckRoot.AddChild(bell2Glb);
        }
        else
        {
            AddStaticBoxOrMesh(wreckRoot, new SphereMesh { Radius = 0.22f, Height = 0.44f }, brassBellMat,
                new Vector3(0.95f, 0.24f, 0.75f), withCollider: false);
            AddStaticBoxOrMesh(wreckRoot, new SphereMesh { Radius = 0.18f, Height = 0.36f }, brassBellMat,
                new Vector3(1.32f, 0.20f, 0.48f), withCollider: false);
        }

        wreckRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.84f, 0.32f),
            LightEnergy = 2.4f,
            OmniRange = 10.5f,
            Position = new Vector3(1.1f, 1.2f, 0.6f)
        });

        wreckRoot.AddChild(new Label3D
        {
            Text = "Joulupukki's Sleigh",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FontSize = 26,
            OutlineSize = 7,
            PixelSize = 0.008f,
            Modulate = new Color(1.0f, 0.88f, 0.38f),
            OutlineModulate = new Color(0.05f, 0.04f, 0.02f),
            Position = new Vector3(0.4f, 2.85f, 0f),
            VisibilityRangeEnd = 24.0f,
            VisibilityRangeEndMargin = 5.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        });
    }

    private void BuildLogCabin(
        Node3D parent,
        Vector3 position,
        float yawRadians,
        Material timberMat,
        Material roofMat,
        Material stoneMat,
        Material windowGlowMat)
    {
        // Sample terrain across all 4 corners of the cabin footprint so sloped hillsides never leave corners floating!
        float cosY = MathF.Cos(yawRadians);
        float sinY = MathF.Sin(yawRadians);
        float minCornerY = position.Y;
        float maxCornerY = position.Y;
        (float lx, float lz)[] localCorners = { (-4.6f, -3.6f), (4.6f, -3.6f), (-4.6f, 3.6f), (4.6f, 3.6f), (0f, 3.8f) };
        foreach ((float lx, float lz) in localCorners)
        {
            float wx = position.X + (lx * cosY) + (lz * sinY);
            float wz = position.Z - (lx * sinY) + (lz * cosY);
            float cy = SampleLaplandHeight(wx, wz);
            if (cy < minCornerY) minCornerY = cy;
            if (cy > maxCornerY) maxCornerY = cy;
        }

        // Seat the cabin floor slightly toward the lower slope while keeping the doorway above the upper bank,
        // and extend a deep granite masonry foundation cellar plinth 4.6m down into the hillside!
        float seatedY = Mathf.Lerp(minCornerY, maxCornerY, 0.52f);
        Node3D cabin = new Node3D
        {
            Position = new Vector3(position.X, seatedY, position.Z),
            Rotation = new Vector3(0f, yawRadians, 0f)
        };
        parent.AddChild(cabin);

        // Deep granite foundation plinth extending well down into hillsides (zero floating corners on any slope!)
        AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(10.5f, 4.60f, 10.2f) }, stoneMat, new Vector3(0f, -2.15f, 0f), withCollider: true);

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.HirsiLogCabin, Vector3.One * 1.56f, "HirsiCabinGlb") is { } cabinGlb)
        {
            cabinGlb.Position = new Vector3(0f, 0.08f, 0f);
            cabin.AddChild(cabinGlb);
            var cabinBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 3.40f, 0f) };
            cabinBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(9.90f, 6.80f, 9.70f) } });
            cabin.AddChild(cabinBody);
            cabin.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.68f, 0.28f),
                LightEnergy = 2.1f,
                OmniRange = 12.5f,
                Position = new Vector3(0f, 2.4f, 4.8f)
            });
            SpawnChimneySmokeVfx(cabin, new Vector3(2.75f, 7.60f, -1.85f));
        }
        else
        {
            // Core collider + inner wall backing (slightly inset so stacked round-log courses stand proud!)
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(6.10f, 3.2f, 4.70f) }, timberMat, new Vector3(0f, 1.6f, 0f), withCollider: true);

            // Stacked Horizontal Round-Log (*hirsi*) courses with protruding *hirsinurkka* notched corner joints
            for (int course = 0; course < 8; course++)
            {
                float ly = 0.28f + (course * 0.39f);
                // Front & rear full-width logs (protruding past +-3.05m corners to +-3.42m)
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.19f, BottomRadius = 0.19f, Height = 6.84f, RadialSegments = 10 }, timberMat,
                    new Vector3(0f, ly, 2.38f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.19f, BottomRadius = 0.19f, Height = 6.84f, RadialSegments = 10 }, timberMat,
                    new Vector3(0f, ly, -2.38f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
                // Left & right interlocking logs (protruding past +-2.38m corners to +-2.74m)
                float sideLy = ly + 0.19f;
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.19f, BottomRadius = 0.19f, Height = 5.48f, RadialSegments = 10 }, timberMat,
                    new Vector3(-3.08f, sideLy, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.19f, BottomRadius = 0.19f, Height = 5.48f, RadialSegments = 10 }, timberMat,
                    new Vector3(3.08f, sideLy, 0f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
            }

            // Front doorway stone threshold & steps grounded into the slope
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(2.15f, 3.90f, 1.25f) }, stoneMat, new Vector3(0f, -1.68f, 2.90f), withCollider: true);
            // Hearth chimney grounded down through the plinth + chimney crown & curling woodsmoke plume
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(0.95f, 7.6f, 0.95f) }, stoneMat, new Vector3(2.2f, 1.0f, -1.6f), withCollider: true);
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(1.16f, 0.22f, 1.16f) }, stoneMat, new Vector3(2.2f, 4.82f, -1.6f), withCollider: false);
            SpawnChimneySmokeVfx(cabin, new Vector3(2.2f, 5.02f, -1.6f));

            // Pitched timber roof slopes + ridge beam + winter snow blanket on top (dark timber eaves visible underneath!).
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(7.15f, 0.24f, 3.62f) }, roofMat,
                new Vector3(0f, 3.85f, 1.38f), new Vector3(0.55f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(7.15f, 0.24f, 3.62f) }, roofMat,
                new Vector3(0f, 3.85f, -1.38f), new Vector3(-0.55f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 7.35f, RadialSegments = 10 }, roofMat,
                new Vector3(0f, 4.80f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(6.85f, 0.17f, 3.35f) }, NordicPbrLibrary.ArcticSnowCap,
                new Vector3(0f, 4.01f, 1.33f), new Vector3(0.55f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(6.85f, 0.17f, 3.35f) }, NordicPbrLibrary.ArcticSnowCap,
                new Vector3(0f, 4.01f, -1.33f), new Vector3(-0.55f, 0f, 0f), withCollider: false);

            // Timber Front Porch Awning with twin log support posts & warm iron porch lantern
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(2.45f, 0.15f, 1.28f) }, roofMat,
                new Vector3(0f, 2.52f, 3.00f), new Vector3(0.28f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(2.35f, 0.10f, 1.18f) }, NordicPbrLibrary.ArcticSnowCap,
                new Vector3(0f, 2.61f, 2.98f), new Vector3(0.28f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.10f, Height = 2.40f }, roofMat,
                new Vector3(-1.02f, 1.25f, 3.42f), withCollider: true);
            AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.10f, Height = 2.40f }, roofMat,
                new Vector3(1.02f, 1.25f, 3.42f), withCollider: true);

            // 4-Pane Recessed Mullioned Windows (front + side) & framed Plank Door
            AddMullionedCabinWindow(cabin, new Vector3(-1.72f, 1.75f, 2.52f), 0f, roofMat, windowGlowMat);
            AddMullionedCabinWindow(cabin, new Vector3(1.72f, 1.75f, 2.52f), 0f, roofMat, windowGlowMat);
            AddMullionedCabinWindow(cabin, new Vector3(-3.24f, 1.75f, 0f), Mathf.Pi * 0.5f, roofMat, windowGlowMat);

            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(1.36f, 2.26f, 0.22f) }, roofMat, new Vector3(0f, 1.13f, 2.50f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new BoxMesh { Size = new Vector3(1.08f, 2.08f, 0.26f) }, NordicPbrLibrary.WeatheredLeather, new Vector3(0f, 1.08f, 2.52f), withCollider: false);
            AddStaticBoxOrMesh(cabin, new SphereMesh { Radius = 0.12f, Height = 0.24f }, windowGlowMat, new Vector3(0.84f, 2.08f, 2.68f), withCollider: false);

            // Translucent frost icicles along front & rear roof eaves
            var icicleMat = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.80f, 0.94f, 1.0f, 0.78f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.10f
            };
            for (int ic = -3; ic <= 3; ic++)
            {
                float ix = ic * 0.88f;
                float iLen = 0.34f + ((Math.Abs(ic * 7) % 4) * 0.08f);
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.038f, BottomRadius = 0.005f, Height = iLen, RadialSegments = 6 }, icicleMat,
                    new Vector3(ix, 2.86f - (iLen * 0.5f), 2.82f), withCollider: false);
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.038f, BottomRadius = 0.005f, Height = iLen, RadialSegments = 6 }, icicleMat,
                    new Vector3(ix, 2.86f - (iLen * 0.5f), -2.82f), withCollider: false);
            }
        }

        // Stacked white-birch firewood pile tucked under the right cabin eave
        StandardMaterial3D birchLogMat = NordicPbrLibrary.BirchWhiteBark;
        for (int row = 0; row < 3; row++)
        {
            int logsInRow = 4 - row;
            for (int l = 0; l < logsInRow; l++)
            {
                float lz = -0.75f + (row * 0.13f) + (l * 0.26f);
                AddStaticBoxOrMesh(cabin, new CylinderMesh { TopRadius = 0.10f, BottomRadius = 0.11f, Height = 0.92f, RadialSegments = 8 }, birchLogMat,
                    new Vector3(3.48f, 0.14f + (row * 0.19f), lz), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            }
        }
    }

    private static void AddMullionedCabinWindow(
        Node3D cabin,
        Vector3 localPos,
        float yaw,
        Material frameMat,
        Material glowMat)
    {
        Node3D win = new() { Position = localPos, Rotation = new Vector3(0f, yaw, 0f) };
        cabin.AddChild(win);

        // Glowing warm hearth pane + deep outer timber frame + cross muntin bars + sill
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(1.06f, 0.92f, 0.08f) }, glowMat, Vector3.Zero, withCollider: false);
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(1.22f, 0.10f, 0.14f) }, frameMat, new Vector3(0f, 0.48f, 0.02f), withCollider: false);
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(1.28f, 0.12f, 0.20f) }, frameMat, new Vector3(0f, -0.49f, 0.04f), withCollider: false);
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(0.10f, 0.96f, 0.14f) }, frameMat, new Vector3(-0.56f, 0f, 0.02f), withCollider: false);
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(0.10f, 0.96f, 0.14f) }, frameMat, new Vector3(0.56f, 0f, 0.02f), withCollider: false);
        // Inner 4-pane mullions
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(0.06f, 0.90f, 0.12f) }, frameMat, new Vector3(0f, 0f, 0.03f), withCollider: false);
        AddStaticBoxOrMesh(win, new BoxMesh { Size = new Vector3(1.04f, 0.06f, 0.12f) }, frameMat, new Vector3(0f, 0f, 0.03f), withCollider: false);
    }

    private void BuildRovakylaVillageDetails(
        Node3D campRoot,
        Material timberMat,
        Material roofMat,
        Material stoneMat,
        Material ironMat)
    {
        Node3D detailsRoot = new() { Name = "RovakylaVillageDetails" };
        campRoot.AddChild(detailsRoot);

        // 1. Batched 3D Granite Flagstone Avenues & Timber Cabin Walkways across Rovakylä
        BuildRovakylaBatchedPathways(detailsRoot, stoneMat, timberMat);

        // 2. Hewn Timber Benches ring around the Central Campfire (0, -6.5)
        (float angle, float radius)[] benchSpecs = { (0.65f, 4.2f), (2.75f, 4.2f), (4.85f, 4.2f) };
        foreach ((float ang, float rad) in benchSpecs)
        {
            float bx = MathF.Cos(ang) * rad;
            float bz = -6.5f + (MathF.Sin(ang) * rad);
            float by = SampleLaplandHeight(bx, bz);
            Node3D bench = new() { Position = new Vector3(bx, by, bz), Rotation = new Vector3(0f, -ang + (Mathf.Pi * 0.5f), 0f) };
            detailsRoot.AddChild(bench);
            AddStaticBoxOrMesh(bench, new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.17f, Height = 1.65f, RadialSegments = 8 }, timberMat,
                new Vector3(0f, 0.42f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticBoxOrMesh(bench, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.13f, Height = 0.36f }, roofMat,
                new Vector3(-0.56f, 0.18f, 0f), withCollider: false);
            AddStaticBoxOrMesh(bench, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.13f, Height = 0.36f }, roofMat,
                new Vector3(0.56f, 0.18f, 0f), withCollider: false);
            AddStaticCollider(bench, new BoxShape3D { Size = new Vector3(1.75f, 0.70f, 0.46f) }, new Vector3(0f, 0.35f, 0f));
        }

        // 3. Chopping Block Stump + Embedded Iron Axe beside the Forge Yard (Run 11 GLB when GPU active)
        float chopX = 11.4f;
        float chopZ = -2.2f;
        float chopY = SampleLaplandHeight(chopX, chopZ);
        Node3D chopBlock = new() { Position = new Vector3(chopX, chopY, chopZ) };
        detailsRoot.AddChild(chopBlock);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ChoppingBlockWithAxe, Vector3.One * 0.80f, "ChoppingBlockGlb") is { } chopGlb)
        {
            chopBlock.AddChild(chopGlb);
            var chopCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.45f, 0f) };
            chopCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.42f, Height = 0.90f } });
            chopBlock.AddChild(chopCol);
        }
        else
        {
            AddStaticBoxOrMesh(chopBlock, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.36f, Height = 0.66f }, NordicPbrLibrary.BirchWhiteBark,
                new Vector3(0f, 0.33f, 0f), withCollider: true);
            Node3D axeRoot = new() { Name = "EmbeddedAxe", Position = new Vector3(0.02f, 0.65f, 0f), Rotation = new Vector3(0f, 0.30f, 0.95f) };
            chopBlock.AddChild(axeRoot);
            AddStaticBoxOrMesh(axeRoot, new BoxMesh { Size = new Vector3(0.24f, 0.14f, 0.042f) }, ironMat,
                new Vector3(0f, 0.04f, 0f), withCollider: false);
            AddStaticBoxOrMesh(axeRoot, new CylinderMesh { TopRadius = 0.024f, BottomRadius = 0.028f, Height = 0.72f }, timberMat,
                new Vector3(0.05f, 0.36f, 0f), withCollider: false);
        }

        // 4. Iron-Hooped Provision Barrels & Supply Crates tucked near the cabins & trading post
        (float cx, float cz, bool isCrate)[] storageProps =
        {
            (-18.2f, -11.8f, false),
            (-19.4f, -10.2f, true),
            (-21.2f, 9.6f, false),
            (-20.0f, 11.0f, false),
            (22.4f, 7.2f, true),
            (23.8f, 8.4f, false),
            (11.6f, -16.8f, true)
        };
        foreach ((float px, float pz, bool isCrate) in storageProps)
        {
            float py = SampleLaplandHeight(px, pz);
            if (isCrate)
            {
                AddStaticBoxOrMesh(detailsRoot, new BoxMesh { Size = new Vector3(0.84f, 0.78f, 0.84f) }, timberMat,
                    new Vector3(px, py + 0.39f, pz), new Vector3(0f, (px + pz) * 0.35f, 0f), withCollider: true);
            }
            else
            {
                if (RenderingServer.GetRenderingDevice() != null &&
                    GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.BarrelOakV2, Vector3.One, "BarrelGlb") is { } barrelGlb)
                {
                    barrelGlb.Position = new Vector3(px, py, pz);
                    barrelGlb.Rotation = new Vector3(0f, (px - pz) * 0.45f, 0f);
                    detailsRoot.AddChild(barrelGlb);
                    var barrelBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(px, py + 0.45f, pz) };
                    barrelBody.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.42f, Height = 0.90f } });
                    detailsRoot.AddChild(barrelBody);
                }
                else
                {
                    AddStaticBoxOrMesh(detailsRoot, new CylinderMesh { TopRadius = 0.31f, BottomRadius = 0.28f, Height = 0.86f, RadialSegments = 10 }, timberMat,
                        new Vector3(px, py + 0.43f, pz), withCollider: true);
                    AddStaticBoxOrMesh(detailsRoot, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.05f, RadialSegments = 10 }, ironMat,
                        new Vector3(px, py + 0.65f, pz), withCollider: false);
                    AddStaticBoxOrMesh(detailsRoot, new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.05f, RadialSegments = 10 }, ironMat,
                        new Vector3(px, py + 0.22f, pz), withCollider: false);
                }
            }
        }

        // 5. Trapper's Wolf-Pelt Drying Frame near the western cabin (Run 11 GLB when GPU active)
        float rackX = -22.5f;
        float rackZ = 5.4f;
        float rackY = SampleLaplandHeight(rackX, rackZ);
        Node3D peltRack = new() { Position = new Vector3(rackX, rackY, rackZ), Rotation = new Vector3(0f, 0.55f, 0f) };
        detailsRoot.AddChild(peltRack);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.WolfPeltDryingRack, Vector3.One * 1.0f, "WolfPeltRackGlb") is { } peltGlb)
        {
            peltRack.AddChild(peltGlb);
            var peltCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.95f, 0f) };
            peltCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.5f, 1.9f, 0.9f) } });
            peltRack.AddChild(peltCol);
        }
        else
        {
            AddStaticBoxOrMesh(peltRack, new CylinderMesh { TopRadius = 0.055f, BottomRadius = 0.07f, Height = 1.95f }, roofMat, new Vector3(-0.85f, 0.97f, 0f), withCollider: false);
            AddStaticBoxOrMesh(peltRack, new CylinderMesh { TopRadius = 0.055f, BottomRadius = 0.07f, Height = 1.95f }, roofMat, new Vector3(0.85f, 0.97f, 0f), withCollider: false);
            AddStaticBoxOrMesh(peltRack, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 1.95f }, roofMat,
                new Vector3(0f, 1.82f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticBoxOrMesh(peltRack, new BoxMesh { Size = new Vector3(1.15f, 1.05f, 0.08f) }, NordicPbrLibrary.NordicWolfPelt,
                new Vector3(0f, 1.24f, 0f), withCollider: false);
        }

        // 6. Timber Supply Hand-Cart parked near Rovakylä Crossroad (Run 11 GLB when GPU active)
        float cartX = 6.8f;
        float cartZ = -22.5f;
        float cartY = SampleLaplandHeight(cartX, cartZ);
        Node3D cart = new() { Position = new Vector3(cartX, cartY, cartZ), Rotation = new Vector3(0f, -0.52f, 0f) };
        detailsRoot.AddChild(cart);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.TimberSupplyHandcart, Vector3.One * 0.55f, "SupplyHandcartGlb") is { } cartGlb)
        {
            cart.AddChild(cartGlb);
            var cartCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 0.55f, 0f) };
            cartCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.4f, 1.1f, 1.4f) } });
            cart.AddChild(cartCol);
        }
        else
        {
            AddStaticBoxOrMesh(cart, new BoxMesh { Size = new Vector3(1.22f, 0.44f, 1.65f) }, timberMat, new Vector3(0f, 0.62f, 0f), withCollider: true);
            AddStaticBoxOrMesh(cart, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.12f, RadialSegments = 12 }, roofMat,
                new Vector3(-0.68f, 0.36f, 0.10f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticBoxOrMesh(cart, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.12f, RadialSegments = 12 }, roofMat,
                new Vector3(0.68f, 0.36f, 0.10f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
            AddStaticBoxOrMesh(cart, new SphereMesh { Radius = 0.32f, Height = 0.45f }, NordicPbrLibrary.GraniteRock, new Vector3(0f, 0.94f, -0.15f), withCollider: false);
        }

        // 7. Authentic Rovakylä Village Landmarks (Sauna, Elevated Aitta Storehouse, Market Stalls, Mead Hall, Watchtowers & Yards)
        if (RenderingServer.GetRenderingDevice() != null)
        {
            (string assetId, float lx, float lz, float yaw, float scale, Vector3 colSize)[] townLandmarks =
            {
                (GeneratedAssetLibrary.LaplandSaunaHut, -26.2f, 26.5f, 0.62f, 1.38f, new Vector3(5.8f, 5.0f, 6.4f)),
                (GeneratedAssetLibrary.ElevatedFoodStorehouseAitta, 27.5f, -29.5f, -0.45f, 1.28f, new Vector3(6.2f, 4.9f, 6.3f)),
                (GeneratedAssetLibrary.CoveredMarketStall, 18.5f, 11.5f, -1.85f, 1.0f, new Vector3(2.4f, 2.6f, 2.2f)),
                (GeneratedAssetLibrary.CoveredMarketStall, -14.2f, 1.5f, 1.48f, 0.96f, new Vector3(2.4f, 2.5f, 2.2f)),
                (GeneratedAssetLibrary.StackedFirewoodShelter, -24.0f, -13.5f, 0.38f, 1.0f, new Vector3(1.8f, 1.5f, 1.7f)),
                (GeneratedAssetLibrary.StackedFirewoodShelter, 6.2f, -29.8f, 0.12f, 0.96f, new Vector3(1.8f, 1.5f, 1.7f)),
                (GeneratedAssetLibrary.StackedFirewoodShelter, 24.5f, 19.8f, -0.65f, 0.96f, new Vector3(1.8f, 1.5f, 1.7f)),
                (GeneratedAssetLibrary.NordicFeastTableBench, -6.5f, -10.5f, 0.85f, 0.88f, new Vector3(2.15f, 1.0f, 3.0f)),
                (GeneratedAssetLibrary.NordicMeadHallLonghouse, 16.5f, -29.0f, -0.20f, 1.58f, new Vector3(13.0f, 8.8f, 12.4f)),
                (GeneratedAssetLibrary.WoodenWatchtowerSmall, -33.5f, -29.5f, 0.45f, 1.75f, new Vector3(7.6f, 13.5f, 7.4f)),
                (GeneratedAssetLibrary.WoodenWatchtowerSmall, 33.5f, -26.5f, -0.55f, 1.75f, new Vector3(7.6f, 13.5f, 7.4f)),
                (GeneratedAssetLibrary.ReindeerPaddockShelter, 33.2f, -15.0f, -1.35f, 1.38f, new Vector3(6.1f, 4.0f, 6.3f)),
                (GeneratedAssetLibrary.IronCauldronCampfire, -5.0f, -13.2f, 0.35f, 0.95f, new Vector3(1.3f, 1.1f, 1.3f)),
                (GeneratedAssetLibrary.RunicRoadsideSignpost, -4.4f, -30.5f, 0.30f, 0.95f, new Vector3(0.95f, 2.5f, 0.95f)),
                (GeneratedAssetLibrary.RunicRoadsideSignpost, 4.2f, 28.5f, -2.80f, 0.95f, new Vector3(0.95f, 2.5f, 0.95f)),
                (GeneratedAssetLibrary.AncientHollowOakStump, -16.2f, 18.2f, 0.65f, 0.92f, new Vector3(2.35f, 1.5f, 2.35f))
            };
            foreach ((string assetId, float lx, float lz, float yaw, float scale, Vector3 colSize) in townLandmarks)
            {
                if (GeneratedAssetLibrary.InstantiateAsset(assetId, Vector3.One * scale, $"TownLandmark_{assetId}") is { } lmGlb)
                {
                    float ly = SampleLaplandHeight(lx, lz);
                    if (assetId == GeneratedAssetLibrary.WoodenWatchtowerSmall)
                    {
                        lmGlb.Scale = new Vector3(1.75f, 2.25f, 1.75f);
                        ly -= 0.12f;
                    }
                    Node3D lmHost = new() { Name = $"Landmark_{assetId}", Position = new Vector3(lx, ly, lz), Rotation = new Vector3(0f, yaw, 0f) };
                    detailsRoot.AddChild(lmHost);
                    lmHost.AddChild(lmGlb);
                    var lmCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, colSize.Y * 0.5f, 0f) };
                    lmCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = colSize } });
                    lmHost.AddChild(lmCol);

                    if (assetId == GeneratedAssetLibrary.NordicMeadHallLonghouse)
                    {
                        AddStaticBoxOrMesh(lmHost, new BoxMesh { Size = new Vector3(13.6f, 2.8f, 13.0f) }, stoneMat, new Vector3(0f, -1.30f, 0f), withCollider: true);
                        lmHost.AddChild(new OmniLight3D
                        {
                            LightColor = new Color(1.0f, 0.70f, 0.30f),
                            LightEnergy = 2.2f,
                            OmniRange = 14.0f,
                            Position = new Vector3(0f, 3.0f, 5.4f)
                        });
                        SpawnChimneySmokeVfx(lmHost, new Vector3(2.3f, 7.8f, -1.2f));
                    }
                    else if (assetId == GeneratedAssetLibrary.IronCauldronCampfire)
                    {
                        lmHost.AddChild(new OmniLight3D
                        {
                            LightColor = new Color(1.0f, 0.64f, 0.24f),
                            LightEnergy = 1.4f,
                            OmniRange = 7.5f,
                            Position = new Vector3(0f, 1.0f, 0f)
                        });
                    }
                }
            }

            // Walk-through Palisade Gatehouse Arch spanning the North Village Road (twin bastion tower colliders preserve wide central passage).
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.PalisadeGatehouseArch, new Vector3(3.10f, 2.96f, 2.90f), "RovakylaNorthGatehouseGlb") is { } gateGlb)
            {
                float gateY = SampleLaplandHeight(0f, -41.5f);
                Node3D gateHost = new() { Name = "RovakylaNorthGatehouse", Position = new Vector3(0f, gateY, -41.5f) };
                detailsRoot.AddChild(gateHost);
                gateHost.AddChild(gateGlb);
                foreach (float pillarX in new[] { -7.9f, 7.9f })
                {
                    var pillarCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(pillarX, 7.2f, 0f) };
                    pillarCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(9.0f, 14.4f, 10.6f) } });
                    gateHost.AddChild(pillarCol);
                }
            }
        }
    }

    private static void SetSubtreeVisibilityRange(Node node, float endDist, float margin = 16f)
    {
        if (node is MeshInstance3D mi)
        {
            mi.VisibilityRangeEnd = endDist;
            mi.VisibilityRangeEndMargin = margin;
            mi.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self;
        }
        foreach (Node child in node.GetChildren())
        {
            SetSubtreeVisibilityRange(child, endDist, margin);
        }
    }

    private void BuildRovakylaFoliageAndNaturalDressing(Node3D campRoot)
    {
        if (RenderingServer.GetRenderingDevice() == null)
        {
            return;
        }

        Node3D foliageRoot = new() { Name = "RovakylaFoliageAndGreenery" };
        campRoot.AddChild(foliageRoot);

        // A. Lush Arctic Juniper Bushes breaking up open snow yards and flanking paths, cabins & fences (walkable/no-snag).
        (float x, float z, float scale, float yaw)[] juniperBushes =
        {
            (6.4f, -12.0f, 1.15f, 0.35f),
            (7.8f, -11.0f, 0.85f, 1.85f),
            (-5.6f, 1.8f, 1.10f, -0.75f),
            (-6.9f, 3.0f, 0.82f, 2.15f),
            (5.8f, 2.2f, 1.05f, 0.90f),
            (7.2f, 3.4f, 0.85f, -1.40f),
            (11.8f, 6.0f, 1.15f, 2.40f),
            (13.2f, 5.0f, 0.85f, 0.45f),
            (-13.8f, -1.8f, 1.10f, -2.10f),
            (-4.8f, -17.8f, 1.05f, 1.15f),
            (4.8f, -17.2f, 1.12f, -0.55f),
            (-12.5f, -15.5f, 0.92f, 2.75f),
            (-12.6f, 15.0f, 1.08f, 0.80f),
            (-8.2f, 15.2f, 0.88f, -1.95f),
            (20.2f, -9.2f, 1.18f, 1.60f),
            (20.8f, -2.5f, 0.95f, -0.85f),
            (8.8f, -28.0f, 1.15f, 2.30f),
            (19.2f, -28.2f, 1.10f, 0.25f),
            (-11.8f, -27.2f, 1.05f, -1.25f),
            (-21.2f, -26.5f, 1.15f, 1.90f),
            (-25.8f, -24.2f, 1.20f, -2.45f),
            (-26.2f, 12.8f, 1.12f, 0.70f),
            (-20.2f, 26.8f, 1.18f, -1.10f),
            (24.2f, 11.2f, 1.08f, 2.60f),
            (31.2f, 18.8f, 1.25f, 0.15f),
            (-13.8f, -39.5f, 1.28f, 1.45f),
            (13.8f, -39.5f, 1.22f, -1.75f),
            (-6.8f, 30.8f, 1.25f, 0.60f),
            (6.6f, 30.8f, 1.18f, -0.95f),
            (-34.2f, 2.2f, 1.32f, 2.05f)
        };
        for (int i = 0; i < juniperBushes.Length; i++)
        {
            (float x, float z, float scale, float yaw) = juniperBushes[i];
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.ArcticJuniperBush, Vector3.One * scale, $"TownJuniper_{i}") is { } bush)
            {
                bush.Position = new Vector3(x, SampleLaplandHeight(x, z), z);
                bush.Rotation = new Vector3(0f, yaw, 0f);
                SetSubtreeVisibilityRange(bush, 135f);
                foliageRoot.AddChild(bush);
            }
        }

        // B. Snow-Bent Dwarf Spruces tucked beside cabin yards, fences & corners.
        (float x, float z, float scale, float yaw)[] dwarfSpruces =
        {
            (21.8f, -11.2f, 1.18f, 0.55f),
            (-16.8f, 15.2f, 1.10f, -1.20f),
            (-6.2f, 22.8f, 1.22f, 2.15f),
            (2.6f, 22.5f, 1.05f, 0.30f),
            (-27.2f, -5.8f, 1.25f, -2.40f),
            (26.2f, 2.2f, 1.12f, 1.45f),
            (-22.2f, -28.8f, 1.28f, -0.65f),
            (20.8f, -24.8f, 1.08f, 2.85f),
            (31.5f, 22.8f, 1.32f, 0.90f),
            (-32.2f, 23.5f, 1.26f, -1.80f),
            (14.6f, -42.5f, 1.22f, 1.10f),
            (-14.6f, -42.5f, 1.18f, -0.45f),
            (28.5f, -9.5f, 1.15f, 2.20f),
            (-19.5f, 4.2f, 0.95f, -1.55f)
        };
        for (int i = 0; i < dwarfSpruces.Length; i++)
        {
            (float x, float z, float scale, float yaw) = dwarfSpruces[i];
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.SnowBentDwarfSpruce, Vector3.One * scale, $"TownDwarfSpruce_{i}") is { } spruce)
            {
                float y = SampleLaplandHeight(x, z);
                spruce.Position = new Vector3(x, y, z);
                spruce.Rotation = new Vector3(0f, yaw, 0f);
                SetSubtreeVisibilityRange(spruce, 165f);
                foliageRoot.AddChild(spruce);
                var col = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(x, y + 1.1f, z) };
                col.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.72f * scale, Height = 2.2f } });
                foliageRoot.AddChild(col);
            }
        }

        // C. Sculpted Ruska Birches, Scots Pines & Candle-Spruces weaving Rovakylä into the Lapland forest edge.
        (string assetId, float x, float z, float scale, float yaw)[] canopyTrees =
        {
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, -19.8f, 19.0f, 1.10f, 0.40f),
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, 23.5f, -11.8f, 1.15f, -1.35f),
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, -8.5f, 26.8f, 1.12f, 2.10f),
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, -31.5f, -11.5f, 1.18f, 0.95f),
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, 30.5f, 6.5f, 1.15f, -2.25f),
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, -15.5f, -45.5f, 1.20f, 1.55f),
            (GeneratedAssetLibrary.RuskaGoldenBirchTree, 15.5f, -45.5f, 1.16f, -0.80f),
            (GeneratedAssetLibrary.GnarledScotsPineTree, -37.5f, -24.0f, 1.22f, 0.70f),
            (GeneratedAssetLibrary.GnarledScotsPineTree, 37.5f, -21.0f, 1.25f, -1.15f),
            (GeneratedAssetLibrary.GnarledScotsPineTree, -36.5f, 22.0f, 1.18f, 2.50f),
            (GeneratedAssetLibrary.GnarledScotsPineTree, 36.5f, 20.5f, 1.22f, -0.35f),
            (GeneratedAssetLibrary.GnarledScotsPineTree, -24.5f, -36.5f, 1.20f, 1.85f),
            (GeneratedAssetLibrary.LaplandCandleSpruce, 25.0f, -35.5f, 1.10f, 0.25f),
            (GeneratedAssetLibrary.LaplandCandleSpruce, -26.0f, 33.5f, 1.12f, -1.60f),
            (GeneratedAssetLibrary.LaplandCandleSpruce, 24.5f, 32.5f, 1.15f, 2.35f),
            (GeneratedAssetLibrary.LaplandCandleSpruce, 38.5f, 0.5f, 1.18f, -0.90f)
        };
        for (int i = 0; i < canopyTrees.Length; i++)
        {
            (string assetId, float x, float z, float scale, float yaw) = canopyTrees[i];
            if (GeneratedAssetLibrary.InstantiateAsset(assetId, Vector3.One * scale, $"TownTree_{i}_{assetId}") is { } tree)
            {
                float y = SampleLaplandHeight(x, z);
                tree.Position = new Vector3(x, y, z);
                tree.Rotation = new Vector3(0f, yaw, 0f);
                foliageRoot.AddChild(tree);
                var col = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(x, y + 1.8f, z) };
                col.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.55f, Height = 3.6f } });
                foliageRoot.AddChild(col);
            }
        }

        // D. Mossy Granite Boulder Clusters, Glowing Frost Mushrooms & Fallen Mossy Pine Logs.
        (float x, float z, float scale, float yaw)[] townBoulders =
        {
            (-14.0f, 16.2f, 0.72f, 0.45f),
            (-25.8f, -18.8f, 0.88f, -1.10f),
            (21.5f, -1.8f, 0.78f, 2.20f),
            (-6.8f, 29.2f, 0.85f, 0.80f),
            (5.8f, 28.8f, 0.80f, -1.75f),
            (8.2f, -12.6f, 0.65f, 1.35f),
            (-7.2f, 3.8f, 0.65f, -0.50f),
            (32.5f, 11.5f, 0.92f, 2.65f),
            (-31.8f, 7.8f, 0.90f, -2.15f)
        };
        for (int i = 0; i < townBoulders.Length; i++)
        {
            (float x, float z, float scale, float yaw) = townBoulders[i];
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.MossyGraniteBoulderCluster, Vector3.One * scale, $"TownBoulder_{i}") is { } boulder)
            {
                float y = SampleLaplandHeight(x, z);
                boulder.Position = new Vector3(x, y, z);
                boulder.Rotation = new Vector3(0f, yaw, 0f);
                SetSubtreeVisibilityRange(boulder, 160f);
                foliageRoot.AddChild(boulder);
                var col = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(x, y, z) };
                AddGraniteClusterColliders(col, Vector3.Zero, scale, isIceSpire: false);
                foliageRoot.AddChild(col);
            }
        }

        (float x, float z, float scale, float yaw)[] townMushrooms =
        {
            (-15.5f, 17.6f, 0.85f, 0.25f),
            (-13.4f, 15.6f, 0.75f, 1.65f),
            (-24.8f, -18.2f, 0.90f, -0.85f),
            (7.4f, -12.2f, 0.78f, 2.40f),
            (-6.4f, 2.6f, 0.75f, -1.45f),
            (-6.0f, 28.8f, 0.85f, 0.95f),
            (21.0f, -9.8f, 0.80f, -2.10f),
            (5.4f, -29.2f, 0.80f, 1.15f)
        };
        for (int i = 0; i < townMushrooms.Length; i++)
        {
            (float x, float z, float scale, float yaw) = townMushrooms[i];
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.GlowingFrostMushroomCluster, Vector3.One * scale, $"TownMushrooms_{i}") is { } mush)
            {
                mush.Position = new Vector3(x, SampleLaplandHeight(x, z), z);
                mush.Rotation = new Vector3(0f, yaw, 0f);
                SetSubtreeVisibilityRange(mush, 105f);
                foliageRoot.AddChild(mush);
            }
        }

        (float x, float z, float scale, float yaw)[] townLogs =
        {
            (-28.5f, 27.5f, 0.95f, 0.45f),
            (31.0f, -6.2f, 0.92f, -0.30f)
        };
        for (int i = 0; i < townLogs.Length; i++)
        {
            (float x, float z, float scale, float yaw) = townLogs[i];
            if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.FallenMossyPineLog, Vector3.One * scale, $"TownFallenLog_{i}") is { } logGlb)
            {
                float y = SampleLaplandHeight(x, z);
                logGlb.Position = new Vector3(x, y, z);
                logGlb.Rotation = new Vector3(0f, yaw, 0f);
                SetSubtreeVisibilityRange(logGlb, 140f);
                foliageRoot.AddChild(logGlb);
                var col = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(x, y + 0.35f, z), Rotation = new Vector3(0f, yaw, 0f) };
                col.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.8f * scale, 0.7f * scale, 0.8f * scale) } });
                foliageRoot.AddChild(col);
            }
        }
    }

    private void BuildRovakylaGeneratedAssetGallery(Node3D campRoot, Material stoneMat)
    {
        Node3D galleryRoot = new() { Name = "RovakylaGeneratedAssetGallery" };
        campRoot.AddChild(galleryRoot);

        if (RenderingServer.GetRenderingDevice() == null)
        {
            return;
        }

        (string assetId, float x, float z, float yaw, float scale, float plinthRadius, string label, Color tint)[] exhibits =
        {
            (GeneratedAssetLibrary.SeitaRunestone, 6.2f, 17.5f, -2.78f, 1.0f, 1.15f, "Seita Runestone", new Color(0.45f, 0.95f, 1.0f)),
            (GeneratedAssetLibrary.BogIronWarhammer, 9.8f, 19.2f, -2.67f, 1.15f, 0.72f, "Bog-Iron Maul", new Color(0.55f, 0.92f, 1.0f)),
            (GeneratedAssetLibrary.SoturiWarriorApose, 13.6f, 20.2f, -2.55f, 1.05f, 0.85f, "Soturi Vanguard", new Color(0.96f, 0.84f, 0.48f)),
            (GeneratedAssetLibrary.VornaWardenV2Sharp, 17.8f, 19.6f, -2.55f, 1.05f, 1.10f, "Vorna, Gate Warden", new Color(0.42f, 0.94f, 1.0f)),
            (GeneratedAssetLibrary.FrozenVikingDrakkar, 12.2f, 25.2f, 0.42f, 1.0f, 1.55f, "Viking Drakkar", new Color(0.94f, 0.76f, 0.42f)),
            (GeneratedAssetLibrary.DraugrFrostChampion, 15.8f, 25.2f, -2.55f, 1.05f, 0.85f, "Draugr Champion", new Color(0.50f, 0.94f, 1.0f)),
            (GeneratedAssetLibrary.VikingShieldAndAxe, 6.2f, 24.2f, -2.55f, 1.0f, 0.85f, "Viking Arms", new Color(0.94f, 0.62f, 0.42f)),
            (GeneratedAssetLibrary.LaplandCandleSpruce, 21.5f, 23.8f, 0.20f, 0.62f, 1.15f, "Candle-Spruce", new Color(0.76f, 0.96f, 0.78f))
        };

        foreach ((string assetId, float gx, float gz, float yaw, float scale, float plinthRadius, string labelText, Color tint) in exhibits)
        {
            float gy = SampleLaplandHeight(gx, gz);
            Node3D exhibit = new()
            {
                Name = $"Gallery_{assetId}",
                Position = new Vector3(gx, gy, gz),
                Rotation = new Vector3(0f, yaw, 0f)
            };
            galleryRoot.AddChild(exhibit);

            // Grounded granite plinth extending beneath terrain so every showcase piece is solidly seated
            AddStaticBoxOrMesh(exhibit, new CylinderMesh { TopRadius = plinthRadius, BottomRadius = plinthRadius + 0.18f, Height = 0.90f, RadialSegments = 14 },
                stoneMat, new Vector3(0f, -0.25f, 0f), withCollider: true);

            if (GeneratedAssetLibrary.InstantiateAsset(assetId, Vector3.One * scale, $"{assetId}_Glb") is { } glbNode)
            {
                glbNode.Position = new Vector3(0f, 0.18f, 0f);
                exhibit.AddChild(glbNode);

                if (assetId == GeneratedAssetLibrary.SeitaRunestone)
                {
                    Color seitaCyan = new(0.28f, 0.94f, 1.0f);
                    GeneratedAssetLibrary.AttachSeitaRuneGlyphs(glbNode, seitaCyan, 0.78f);
                    glbNode.AddChild(new MeshInstance3D
                    {
                        Name = "SeitaHoverCrystal",
                        Mesh = new BoxMesh { Size = new Vector3(0.18f, 0.18f, 0.18f) },
                        MaterialOverride = new StandardMaterial3D
                        {
                            AlbedoColor = seitaCyan,
                            EmissionEnabled = true,
                            Emission = seitaCyan,
                            EmissionEnergyMultiplier = 0.95f,
                            Roughness = 0.22f
                        },
                        Position = new Vector3(0f, 2.92f, 0f),
                        Rotation = new Vector3(0.38f, 0.62f, 0.26f)
                    });
                }
            }

            var exhibitBody = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 1.25f, 0f) };
            exhibitBody.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = MathF.Max(0.55f, plinthRadius * 0.75f), Height = 2.4f } });
            exhibit.AddChild(exhibitBody);

            exhibit.AddChild(new Label3D
            {
                Text = labelText,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 21,
                OutlineSize = 6,
                PixelSize = 0.0068f,
                Modulate = tint,
                OutlineModulate = new Color(0.03f, 0.04f, 0.06f),
                Position = new Vector3(0f, assetId == GeneratedAssetLibrary.VornaWardenV2Sharp ? 5.10f : 3.55f, 0f),
                VisibilityRangeEnd = 18.0f,
                VisibilityRangeEndMargin = 4.0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
            });
        }

        galleryRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.72f, 0.88f, 1.0f),
            LightEnergy = 1.55f,
            OmniRange = 17.5f,
            DistanceFadeEnabled = true,
            DistanceFadeBegin = 42f,
            DistanceFadeLength = 14f,
            Position = new Vector3(12.2f, SampleLaplandHeight(12.2f, 20.2f) + 3.6f, 20.2f)
        });
    }

    private void BuildWoodenFenceSegment(Node3D parent, Vector2 start, Vector2 end, Material timberMat)
    {
        float length = start.DistanceTo(end);
        int posts = Math.Max(2, Mathf.RoundToInt(length / 3.0f) + 1);
        for (int i = 0; i < posts; i++)
        {
            float t = posts == 1 ? 0f : i / (float)(posts - 1);
            Vector2 p = start.Lerp(end, t);
            float py = SampleLaplandHeight(p.X, p.Y);
            AddStaticBoxOrMesh(parent, new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.11f, Height = 1.25f }, timberMat,
                new Vector3(p.X, py + 0.62f, p.Y), withCollider: true);
            // Anchoring granite cairn stone beside every second fence post
            if (i % 2 == 0)
            {
                AddStaticBoxOrMesh(parent, new BoxMesh { Size = new Vector3(0.46f, 0.32f, 0.42f) }, NordicPbrLibrary.GraniteRock,
                    new Vector3(p.X + 0.18f, py + 0.12f, p.Y), new Vector3(0f, i * 0.7f, 0f), withCollider: false);
            }
        }

        Vector2 mid = (start + end) * 0.5f;
        float midY = SampleLaplandHeight(mid.X, mid.Y);
        float yaw = MathF.Atan2(end.X - start.X, end.Y - start.Y);
        AddStaticBoxOrMesh(parent, new BoxMesh { Size = new Vector3(0.12f, 0.14f, length) }, timberMat,
            new Vector3(mid.X, midY + 0.95f, mid.Y), new Vector3(0f, yaw, 0f), withCollider: true);
        AddStaticBoxOrMesh(parent, new BoxMesh { Size = new Vector3(0.12f, 0.14f, length) }, timberMat,
            new Vector3(mid.X, midY + 0.48f, mid.Y), new Vector3(0f, yaw, 0f), withCollider: false);
    }

    private void BuildZoneSignposts()
    {
        Node3D signsRoot = new Node3D { Name = "ZoneSignposts" };
        AddChild(signsRoot);

        StandardMaterial3D postMat = NordicPbrLibrary.DarkRoofTimber;
        StandardMaterial3D boardMat = NordicPbrLibrary.TimberPlanks;

        // Roadside signposts placed 4.8m–5.4m OFF the footpath centerline on the grass/snow shoulder, angled toward approaching travelers.
        // Wilderness signposts double as Roadside Waystones ([E] to travel back to Rovakylä Town!).
        (string id, float x, float z, float yaw, string shortTitle, string zoneSummary, string artResPath, string text, Color tint, bool isTownCrossroad)[] signposts =
        {
            ("sign_rovakyla_crossroad", -8.8f, -25.5f, 0.28f, "Rovakylä Crossroad", "Rovakylä Village Hub", "res://Assets/Storyboards/story_rovakyla_village.jpg", "Rovakylä Crossroad\n<- West: Inarinlampi Tarn (Lv 2–5)\n^ North: Fells & Routamuuri\nEast: Ruska Birch Grove (Lv 1–4) ->", new Color(0.98f, 0.92f, 68f / 100f), true),
            ("sign_ruska_birch", 90.5f, -72.0f, -0.58f, "Ruska Birch Signpost", "Lv 1–4  •  Eastern Autumn Birch Woods & Wolf Den", "res://Assets/Storyboards/story_ruska_wolves.jpg", "Eastern Ruska Birch Grove (Lv 1–4)\nWolf Den & Autumn Birch Woods\n[Press E — Waystone Map & Portal]", new Color(1.0f, 0.82f, 0.42f), false),
            ("sign_inarinlampi", -77.0f, -124.0f, 0.58f, "Inarinlampi Signpost", "Lv 2–5  •  Frozen Lake & Viking Longship", "res://Assets/Storyboards/story_frozen_inarinlampi.jpg", "Inarinlampi Frozen Tarn (Lv 2–5)\nFrozen Lake & Poacher Campfires\n[Press E — Waystone Map & Portal]", new Color(0.68f, 0.92f, 1.0f), false),
            ("sign_kainuu_tower", 118.2f, -252.0f, -0.25f, "Kainuu Watchtower Signpost", "Lv 5–8  •  Eastern Bandit Crest", "res://Assets/Storyboards/story_kainuu_watchtower.jpg", "Kainuu Fell Watchtower Ruin (Lv 5–8)\nBandit Stronghold on the East Crest\n[Press E — Waystone Map & Portal]", new Color(1.0f, 0.78f, 0.40f), false),
            ("sign_kontio_woods", -121.8f, -263.0f, 0.28f, "Kontio Bear Woods Signpost", "Lv 7–9  •  Western Grizzly Forest", "res://Assets/Storyboards/story_kontio_bear_woods.jpg", "Western Kontio Bear Woods (Lv 7–9)\nAncient Grizzly Caves\n[Press E — Waystone Map & Portal]", new Color(0.76f, 0.96f, 0.68f), false),
            ("sign_mustaneva_mire", -98.0f, -423.0f, 0.25f, "Mustaneva Mire Signpost", "Lv 10–15  •  Sunken Boardwalks & Wolverines", "res://Assets/Storyboards/story_permafrost_excavation.jpg", "Mustaneva Mire Boardwalks (Lv 10–15)\nWolverines, Cultists & Virvatuli\n[Press E — Waystone Map & Portal]", new Color(0.62f, 0.90f, 1.0f), false),
            ("sign_ancient_seita", 107.2f, -445.0f, -0.25f, "Ancient Seita Signpost", "Lv 10–15  •  Seven Monoliths & Frost-Cultists", "res://Assets/Storyboards/story_seven_seita.jpg", "Ancient Seita Stone Circle (Lv 10–15)\nSacred Standing Stones & Rime-Sworn\n[Press E — Waystone Map & Portal]", new Color(0.72f, 0.88f, 1.0f), false),
            ("sign_camp_kemijoki", 324.0f, -187.0f, -1.35f, "Kemijoki Outpost Signpost", "Lv 7–9  •  Liberated Eastern Mill Outpost", "res://Assets/Storyboards/story_kainuu_watchtower.jpg", "Kemijoki Timber-Mill Camp (Lv 7–9)\nBlacksmith, Shop & Strongbox Outpost\n[Liberate Camp to Unlock Waystone Portal]", new Color(1.0f, 0.78f, 0.38f), false),
            ("sign_camp_tornio", -329.0f, -337.0f, 1.35f, "Tornio Wharf Signpost", "Lv 11–13  •  Liberated Western Wharf Outpost", "res://Assets/Storyboards/story_frozen_inarinlampi.jpg", "Tornio Fjord-Wharf Camp (Lv 11–13)\nBlacksmith, Shop & Strongbox Outpost\n[Liberate Camp to Unlock Waystone Portal]", new Color(0.68f, 0.92f, 1.0f), false),
            ("sign_camp_pohjanmaa", 319.0f, -507.0f, -1.35f, "Pohjanmaa Mine Signpost", "Lv 15–18  •  Liberated Northern Mine Outpost", "res://Assets/Storyboards/story_permafrost_excavation.jpg", "Pohjanmaa Iron-Mine Stronghold (Lv 15–18)\nMaster-Smith, Shop & Strongbox Outpost\n[Liberate Camp to Unlock Waystone Portal]", new Color(0.76f, 0.90f, 1.0f), false),
            ("sign_camp_kemitunturi", -309.0f, -557.0f, 1.35f, "Kemi-Tunturi Warfort Signpost", "Lv 17–20  •  Liberated NW Permafrost Warfort", "res://Assets/Storyboards/story_permafrost_excavation.jpg", "Kemi-Tunturi Permafrost Warfort (Lv 17–20)\n60-Raider Endgame Siege • Master-Smith & Strongbox\n[Liberate Camp to Unlock Waystone Portal]", new Color(0.76f, 0.90f, 1.0f), false),
            ("sign_camp_lansikallio", -264.0f, -91.0f, 1.25f, "Länsikallio Stockade Signpost", "Lv 3–5  •  Liberated SW Bandit Stockade", "res://Assets/Storyboards/story_pillager_stockade.jpg", "Länsikallio Bandit Stockade (Lv 3–5)\nSouthern Outlaw Outpost • Forge & Shop\n[Liberate Camp to Unlock Waystone Portal]", new Color(0.92f, 0.84f, 0.58f), false),
            ("sign_camp_itakorpi", 264.0f, -81.0f, -1.25f, "Itäkorpi Camp Signpost", "Lv 3–5  •  Liberated SE Pillager Camp", "res://Assets/Storyboards/story_pillager_courtyard.jpg", "Itäkorpi Pillager Camp (Lv 3–5)\nSoutheastern Raider Camp • Forge & Shop\n[Liberate Camp to Unlock Waystone Portal]", new Color(0.92f, 0.84f, 0.58f), false),
            ("sign_gate_crucible", 5.2f, -650.0f, -0.32f, "Gate Crucible Signpost", "Lv 16–20  •  Vorna's Northern Arena", "res://Assets/Storyboards/story_routamuuri_wall.jpg", "Gate Crucible Arena\nVorna, Iron-Antlered Warden [Lv 20]\n[Press E — Waystone Map & Portal]", new Color(1.0f, 0.42f, 0.36f), false),
            ("sign_kultajoki_gold", 226.5f, -172.0f, -0.45f, "Kultajoki Gold-Dig Signpost", "Lv 4–7  •  Prospector Sluice & River Bridge", "res://Assets/Storyboards/story_kultajoki_gold_camp.jpg", "Kultajoki Gold-Panning Dig (Lv 4–7)\nRiver Bridge & Sluice Claims North\n[Press E — Waystone Map & Portal]", new Color(1.0f, 0.84f, 0.30f), false)
        };

        var waystoneGlowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.86f, 0.40f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.78f, 0.24f),
            EmissionEnergyMultiplier = 2.8f
        };

        foreach ((string id, float sx, float sz, float yaw, string shortTitle, string zoneSummary, string artResPath, string labelText, Color tint, bool isTownCrossroad) in signposts)
        {
            float sy = SampleLaplandHeight(sx, sz);
            Vector3 worldPos = new(sx, sy, sz);
            _roadsideSignposts.Add(new RoadsideSignpostInfo(id, shortTitle, zoneSummary, artResPath, worldPos, isTownCrossroad));

            Node3D signNode = new Node3D
            {
                Position = worldPos,
                Rotation = new Vector3(0f, yaw, 0f)
            };
            signsRoot.AddChild(signNode);

            // Tall 4.1m carved timber signpost + granite base cairn + pitched snow-capped hood
            AddStaticBoxOrMesh(signNode, new CylinderMesh { TopRadius = 0.48f, BottomRadius = 0.62f, Height = 0.42f, RadialSegments = 10 }, NordicPbrLibrary.GraniteRock,
                new Vector3(0f, 0.14f, 0f), withCollider: true);
            AddStaticBoxOrMesh(signNode, new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.17f, Height = 4.15f }, postMat,
                new Vector3(0f, 1.85f, 0f), withCollider: true);
            AddStaticBoxOrMesh(signNode, new BoxMesh { Size = new Vector3(2.85f, 1.12f, 0.16f) }, boardMat,
                new Vector3(0f, 2.95f, 0f), withCollider: false);
            AddStaticBoxOrMesh(signNode, new BoxMesh { Size = new Vector3(3.05f, 0.14f, 0.28f) }, postMat,
                new Vector3(0f, 3.56f, 0f), withCollider: false);
            AddStaticBoxOrMesh(signNode, new BoxMesh { Size = new Vector3(3.08f, 0.12f, 0.30f) }, NordicPbrLibrary.ArcticSnowCap,
                new Vector3(0f, 3.66f, 0f), withCollider: false);

            if (!isTownCrossroad)
            {
                // Waystone Beacon: hanging golden lantern on a timber arm with warm light (no ground ring).
                AddStaticBoxOrMesh(signNode, new BoxMesh { Size = new Vector3(0.68f, 0.09f, 0.09f) }, postMat,
                    new Vector3(1.48f, 3.22f, 0f), withCollider: false);
                AddStaticBoxOrMesh(signNode, new SphereMesh { Radius = 0.17f, Height = 0.34f }, waystoneGlowMat,
                    new Vector3(1.74f, 2.96f, 0f), withCollider: false);
                signNode.AddChild(new OmniLight3D
                {
                    LightColor = new Color(1.0f, 0.84f, 0.40f),
                    LightEnergy = 2.65f,
                    OmniRange = 11.5f,
                    Position = new Vector3(1.65f, 3.05f, 0.3f)
                });
            }

            Label3D signLabel = new Label3D
            {
                Name = "SignpostLabel",
                Text = shortTitle.Replace(" Signpost", string.Empty),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                NoDepthTest = true,
                FontSize = 30,
                OutlineSize = 9,
                PixelSize = 0.0072f,
                Modulate = tint,
                OutlineModulate = new Color(0.02f, 0.02f, 0.03f, 0.98f),
                Position = new Vector3(0f, 5.10f, 0f),
                VisibilityRangeEnd = 26.0f,
                VisibilityRangeEndMargin = 5.0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
            };
            signNode.AddChild(signLabel);
        }
    }

    private void BuildEasternRuskaBirchGrove()
    {
        Node3D groveRoot = new Node3D { Name = "EasternRuskaBirchGrove" };
        AddChild(groveRoot);

        StandardMaterial3D graniteMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D darkCaveMat = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.08f, 0.10f), Roughness = 0.98f };
        StandardMaterial3D boneMat = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.83f, 0.74f), Roughness = 0.78f };
        StandardMaterial3D birchBarkMat = NordicPbrLibrary.BirchWhiteBark;
        StandardMaterial3D ruskaGoldMat = NordicPbrLibrary.RuskaGoldLeaves;
        StandardMaterial3D ruskaOrangeMat = NordicPbrLibrary.RuskaCopperLeaves;

        // Wolf Den boulder arch at (+120, -100).
        Vector2 denPos = BirchGroveCenter + new Vector2(5f, -5f);
        float denY = SampleLaplandHeight(denPos.X, denPos.Y);
        Node3D denNode = new Node3D { Name = "WolfDen", Position = new Vector3(denPos.X, denY, denPos.Y) };
        groveRoot.AddChild(denNode);

        AddStaticBoxOrMesh(denNode, new BoxMesh { Size = new Vector3(5.2f, 3.2f, 4.4f) }, graniteMat, new Vector3(-2.6f, 1.5f, 0f), new Vector3(0.1f, 0.3f, 0.25f), withCollider: true);
        AddStaticBoxOrMesh(denNode, new BoxMesh { Size = new Vector3(5.0f, 3.0f, 4.2f) }, graniteMat, new Vector3(2.6f, 1.4f, 0.2f), new Vector3(-0.1f, -0.2f, -0.25f), withCollider: true);
        AddStaticBoxOrMesh(denNode, new BoxMesh { Size = new Vector3(6.8f, 1.8f, 4.6f) }, graniteMat, new Vector3(0f, 3.0f, -0.4f), new Vector3(0.12f, 0f, 0f), withCollider: true);
        AddStaticBoxOrMesh(denNode, new BoxMesh { Size = new Vector3(3.4f, 2.2f, 2.2f) }, darkCaveMat, new Vector3(0f, 1.1f, -0.8f), withCollider: true);

        // Scattered bones around the wolf den mouth.
        Random rng = new Random(711);
        for (int i = 0; i < 12; i++)
        {
            float bx = Mathf.Lerp(-4.5f, 4.5f, (float)rng.NextDouble());
            float bz = Mathf.Lerp(1.6f, 7.2f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            AddStaticBoxOrMesh(denNode, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = 0.75f }, boneMat,
                new Vector3(bx, 0.08f, bz), new Vector3(Mathf.Pi * 0.5f, yaw, 0f), withCollider: false);
        }

        // Dense golden-amber & ruska-orange birch stand framing the grove (GPU-instanced GLB birches when GPU active).
        bool useGpuBirchBatch = RenderingServer.GetRenderingDevice() != null;
        int groveTarget = useGpuBirchBatch ? 44 : 24;
        var groveBirchXforms = useGpuBirchBatch ? new System.Collections.Generic.List<Transform3D>(groveTarget) : null;
        StaticBody3D? groveColliderBody = useGpuBirchBatch
            ? new StaticBody3D { Name = "BirchGroveTrunksCollider", CollisionLayer = 1, CollisionMask = 1 }
            : null;
        if (groveColliderBody is not null)
        {
            groveRoot.AddChild(groveColliderBody);
        }

        if (useGpuBirchBatch && groveBirchXforms is not null && groveColliderBody is not null)
        {
            int grovePlaced = 0;
            for (int attempt = 0; attempt < 140 && grovePlaced < groveTarget; attempt++)
            {
                float angle = (attempt * (Mathf.Tau / groveTarget)) + ((float)rng.NextDouble() * 0.35f);
                float radius = Mathf.Lerp(11f, 39f, (float)rng.NextDouble());
                float tx = BirchGroveCenter.X + MathF.Cos(angle) * radius;
                float tz = BirchGroveCenter.Y + MathF.Sin(angle) * radius;
                Vector3 normal = SampleLaplandNormal(tx, tz);
                if (normal.Y < 0.83f)
                {
                    continue;
                }

                float ty = SampleLaplandHeight(tx, tz);
                float scale = Mathf.Lerp(0.95f, 1.48f, (float)rng.NextDouble());
                float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
                float sink = 0.32f + (slopeSin * 1.55f * (scale * 0.96f));
                float yaw = (float)rng.NextDouble() * Mathf.Tau;
                Basis basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * (scale * 0.96f));
                groveBirchXforms.Add(new Transform3D(basis, new Vector3(tx, ty - sink, tz)));
                groveColliderBody.AddChild(new CollisionShape3D
                {
                    Position = new Vector3(tx, ty + 2.1f, tz),
                    Shape = new CylinderShape3D { Radius = 0.34f * scale, Height = 4.6f }
                });
                grovePlaced++;
            }
        }
        else
        {
            for (int i = 0; i < 24; i++)
            {
                float angle = i * (Mathf.Tau / 24f) + (float)rng.NextDouble() * 0.25f;
                float radius = Mathf.Lerp(12f, 38f, (float)rng.NextDouble());
                float tx = BirchGroveCenter.X + MathF.Cos(angle) * radius;
                float tz = BirchGroveCenter.Y + MathF.Sin(angle) * radius;
                float ty = SampleLaplandHeight(tx, tz);
                float scale = Mathf.Lerp(0.95f, 1.45f, (float)rng.NextDouble());

                Node3D birch = new Node3D { Position = new Vector3(tx, ty, tz) };
                groveRoot.AddChild(birch);
                BuildBirchTree(birch, scale, birchBarkMat, ruskaGoldMat, ruskaOrangeMat, rng);
            }
        }

        if (useGpuBirchBatch && groveBirchXforms is not null)
        {
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.RuskaGoldenBirchTree, groveBirchXforms, "BirchGroveRuskaBatched"))
            {
                groveRoot.AddChild(batch);
            }
        }
    }

    private void BuildWesternFrozenTarn()
    {
        Node3D tarnRoot = new Node3D { Name = "WesternFrozenTarn" };
        AddChild(tarnRoot);

        // 48m-wide shimmering pale-blue translucent ice sheet covering the -1.25m basin at Y = -0.32m.
        StandardMaterial3D iceSheetMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.70f, 0.88f, 0.98f, 0.80f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.11f,
            Metallic = 0.16f,
            ClearcoatEnabled = true,
            Clearcoat = 0.85f,
            ClearcoatRoughness = 0.10f
        };

        MeshInstance3D iceMesh = new MeshInstance3D
        {
            Name = "InarinlampiIceSheet",
            Mesh = new CylinderMesh { TopRadius = 25.0f, BottomRadius = 25.0f, Height = 0.16f, RadialSegments = 48 },
            MaterialOverride = iceSheetMat,
            Position = new Vector3(FrozenTarnCenter.X, -0.32f, FrozenTarnCenter.Y)
        };
        tarnRoot.AddChild(iceMesh);

        StaticBody3D iceBody = new StaticBody3D
        {
            Name = "InarinlampiIceCollider",
            CollisionLayer = 1,
            CollisionMask = 1,
            Position = new Vector3(FrozenTarnCenter.X, -0.32f, FrozenTarnCenter.Y)
        };
        tarnRoot.AddChild(iceBody);
        iceBody.AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = 25.0f, Height = 0.16f }
        });

        // Wooden fishing pier extending onto the eastern shore of the frozen tarn.
        StandardMaterial3D pierWoodMat = NordicPbrLibrary.TimberPlanks;
        StandardMaterial3D lanternMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.78f, 0.32f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.70f, 0.24f),
            EmissionEnergyMultiplier = 2.6f
        };

        float pierCenterX = FrozenTarnCenter.X + 21.0f;
        float pierZ = FrozenTarnCenter.Y;
        AddStaticBoxOrMesh(tarnRoot, new BoxMesh { Size = new Vector3(11.5f, 0.26f, 2.8f) }, pierWoodMat,
            new Vector3(pierCenterX, 0.18f, pierZ), withCollider: true);
        for (int p = 0; p < 4; p++)
        {
            float px = pierCenterX - 4.8f + p * 3.2f;
            AddStaticBoxOrMesh(tarnRoot, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.16f, Height = 1.8f }, pierWoodMat,
                new Vector3(px, -0.45f, pierZ - 1.1f), withCollider: true);
            AddStaticBoxOrMesh(tarnRoot, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.16f, Height = 1.8f }, pierWoodMat,
                new Vector3(px, -0.45f, pierZ + 1.1f), withCollider: true);
        }
        AddStaticBoxOrMesh(tarnRoot, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.10f, Height = 2.1f }, pierWoodMat,
            new Vector3(pierCenterX - 5.2f, 1.25f, pierZ + 1.1f), withCollider: true);
        AddStaticBoxOrMesh(tarnRoot, new SphereMesh { Radius = 0.22f }, lanternMat,
            new Vector3(pierCenterX - 5.2f, 2.35f, pierZ + 1.1f), withCollider: false);
        // Pier mooring bollards, stacked brine barrels & rope coil
        foreach (float bzOff in new[] { -1.15f, 1.15f })
        {
            AddStaticBoxOrMesh(tarnRoot, new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.15f, Height = 0.72f }, NordicPbrLibrary.DarkRoofTimber,
                new Vector3(pierCenterX + 4.8f, 0.54f, pierZ + bzOff), withCollider: false);
        }
        AddStaticBoxOrMesh(tarnRoot, new CylinderMesh { TopRadius = 0.30f, BottomRadius = 0.28f, Height = 0.80f, RadialSegments = 10 }, pierWoodMat,
            new Vector3(pierCenterX - 2.6f, 0.68f, pierZ - 0.95f), withCollider: true);
        AddStaticBoxOrMesh(tarnRoot, new BoxMesh { Size = new Vector3(0.75f, 0.58f, 0.65f) }, pierWoodMat,
            new Vector3(pierCenterX - 1.6f, 0.58f, pierZ - 0.95f), withCollider: true);

        // Fractured Jagged Pale-Blue Pressure Ice Ridges across the frozen lake surface
        for (int ir = 0; ir < 11; ir++)
        {
            float iAng = (ir * 1.18f) + 0.4f;
            float iRad = 6.5f + ((ir % 4) * 3.8f);
            float ix = FrozenTarnCenter.X + MathF.Cos(iAng) * iRad;
            float iz = FrozenTarnCenter.Y + MathF.Sin(iAng) * iRad;
            AddStaticBoxOrMesh(tarnRoot, new BoxMesh { Size = new Vector3(2.4f, 0.26f, 1.1f) }, iceSheetMat,
                new Vector3(ix, -0.20f, iz), new Vector3(0.18f, iAng + 0.4f, -0.22f), withCollider: false);
        }

        // Lakeside cabin & two poacher campfires along the shore.
        StandardMaterial3D roofMat = NordicPbrLibrary.DarkRoofTimber;
        StandardMaterial3D stoneMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.42f, 0.10f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.46f, 0.10f),
            EmissionEnergyMultiplier = 3.0f
        };

        Vector2 cabinPos = FrozenTarnCenter + new Vector2(36f, -18f);
        BuildLogCabin(tarnRoot, new Vector3(cabinPos.X, SampleLaplandHeight(cabinPos.X, cabinPos.Y), cabinPos.Y),
            yawRadians: -2.1f, pierWoodMat, roofMat, stoneMat, lanternMat);

        // Kalastaja Aino's wooden pike-drying rack & snow-dusted overturned skiff near the eastern pier
        Vector2 rackPos = FrozenTarnCenter + new Vector2(27.5f, -6.8f);
        float rackY = SampleLaplandHeight(rackPos.X, rackPos.Y);
        Node3D fishRack = new Node3D { Name = "InarinlampiPikeRack", Position = new Vector3(rackPos.X, rackY, rackPos.Y), Rotation = new Vector3(0f, -0.45f, 0f) };
        tarnRoot.AddChild(fishRack);
        AddStaticBoxOrMesh(fishRack, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 2.1f }, pierWoodMat, new Vector3(-1.4f, 0.95f, -0.45f), new Vector3(0.24f, 0f, 0f), withCollider: true);
        AddStaticBoxOrMesh(fishRack, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 2.1f }, pierWoodMat, new Vector3(-1.4f, 0.95f, 0.45f), new Vector3(-0.24f, 0f, 0f), withCollider: true);
        AddStaticBoxOrMesh(fishRack, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 2.1f }, pierWoodMat, new Vector3(1.4f, 0.95f, -0.45f), new Vector3(0.24f, 0f, 0f), withCollider: true);
        AddStaticBoxOrMesh(fishRack, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 2.1f }, pierWoodMat, new Vector3(1.4f, 0.95f, 0.45f), new Vector3(-0.24f, 0f, 0f), withCollider: true);
        AddStaticBoxOrMesh(fishRack, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 3.2f }, pierWoodMat, new Vector3(0f, 1.85f, 0f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
        var silverPikeMat = new StandardMaterial3D { AlbedoColor = new Color(0.72f, 0.78f, 0.84f), Roughness = 0.42f, Metallic = 0.35f };
        for (int fp = -2; fp <= 2; fp++)
        {
            AddStaticBoxOrMesh(fishRack, new CapsuleMesh { Radius = 0.07f, Height = 0.62f }, silverPikeMat, new Vector3(fp * 0.52f, 1.42f, 0f), withCollider: false);
        }

        Vector2 skiffPos = FrozenTarnCenter + new Vector2(23.5f, 5.8f);
        float skiffY = MathF.Max(-0.20f, SampleLaplandHeight(skiffPos.X, skiffPos.Y));
        AddStaticBoxOrMesh(tarnRoot, new CapsuleMesh { Radius = 0.58f, Height = 3.4f }, roofMat,
            new Vector3(skiffPos.X, skiffY + 0.32f, skiffPos.Y), new Vector3(Mathf.Pi * 0.5f, 0.55f, 0.28f), withCollider: true);

        Vector2[] poacherFires =
        {
            FrozenTarnCenter + new Vector2(28f, 12f),
            FrozenTarnCenter + new Vector2(-26f, 18f),
            FrozenTarnCenter + new Vector2(-19.5f, -4.5f)
        };
        foreach (Vector2 pf in poacherFires)
        {
            float py = MathF.Max(-0.24f, SampleLaplandHeight(pf.X, pf.Y));
            Node3D fire = new Node3D { Position = new Vector3(pf.X, py, pf.Y) };
            tarnRoot.AddChild(fire);
            AddStaticBoxOrMesh(fire, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.65f, Height = 0.22f }, emberMat,
                new Vector3(0f, 0.11f, 0f), withCollider: true);
            AddStaticBoxOrMesh(fire, new BoxMesh { Size = new Vector3(1.1f, 0.85f, 1.1f) }, pierWoodMat,
                new Vector3(1.9f, 0.42f, -1.1f), new Vector3(0f, 0.4f, 0f), withCollider: true);
            fire.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.56f, 0.18f),
                LightEnergy = 2.6f,
                LightIndirectEnergy = 1.0f,
                OmniRange = 14f,
                Position = new Vector3(0f, 1.2f, 0f)
            });
            SpawnFireAndEmbersVfx(fire, new Vector3(0f, 0.22f, 0f), scale: 1.0f);
        }

        // Grand Frozen Viking Longship ("Drakkar") locked atop the western lake ice of Inarinlampi (-0.32m ice sheet)
        Vector2 shipPos = FrozenTarnCenter + new Vector2(-14.5f, -10.5f);
        Node3D drakkar = new Node3D
        {
            Name = "FrozenVikingLongship",
            Position = new Vector3(shipPos.X, -0.96f, shipPos.Y),
            Rotation = new Vector3(0.04f, 0.58f, -0.07f)
        };
        tarnRoot.AddChild(drakkar);

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.FrozenVikingDrakkar, Vector3.One * 3.55f, "DrakkarGlb") is { } drakkarGlb)
        {
            drakkarGlb.Position = Vector3.Zero;
            drakkarGlb.Rotation = new Vector3(0f, Mathf.Pi * 0.5f, 0f);
            drakkar.AddChild(drakkarGlb);
            // Airtight multi-segment hull colliders extending below the ice sheet so neither heroes nor monsters pass through or beneath the Drakkar.
            var hullBody = new StaticBody3D { Name = "DrakkarHullCollider", CollisionLayer = 1, CollisionMask = 1 };
            hullBody.AddChild(new CollisionShape3D { Position = new Vector3(0f, 1.90f, 0f), Shape = new BoxShape3D { Size = new Vector3(8.6f, 5.4f, 13.8f) } });
            hullBody.AddChild(new CollisionShape3D { Position = new Vector3(0f, 1.90f, -8.4f), Shape = new BoxShape3D { Size = new Vector3(5.2f, 5.4f, 4.4f) } });
            hullBody.AddChild(new CollisionShape3D { Position = new Vector3(0f, 1.90f, 8.4f), Shape = new BoxShape3D { Size = new Vector3(5.2f, 5.4f, 4.4f) } });
            drakkar.AddChild(hullBody);

            // Heaved pressure-ice slabs bunched along both sides of the hull waterline.
            foreach (float sideSign in new[] { -1f, 1f })
            {
                foreach (float zOff in new[] { -6.0f, 0f, 6.0f })
                {
                    AddStaticBoxOrMesh(
                        drakkar,
                        new BoxMesh { Size = new Vector3(2.4f, 0.28f, 3.6f) },
                        iceSheetMat,
                        new Vector3(sideSign * 3.85f, 0.68f, zOff),
                        new Vector3(0.14f, sideSign * 0.24f, -sideSign * 0.34f),
                        withCollider: false);
                }
            }
        }
        else
        {
            var shieldRedMat = new StandardMaterial3D { AlbedoColor = new Color(0.58f, 0.14f, 0.14f), Roughness = 0.72f };
            var sailClothMat = new StandardMaterial3D { AlbedoColor = new Color(0.68f, 0.65f, 0.58f), Roughness = 0.92f };
            AddStaticBoxOrMesh(drakkar, new BoxMesh { Size = new Vector3(2.4f, 1.15f, 10.5f) }, roofMat, new Vector3(0f, 0.45f, 0f), withCollider: true);
            // Deck cross-thwart beams + high stern-post
            for (int tw = -3; tw <= 3; tw++)
            {
                AddStaticBoxOrMesh(drakkar, new BoxMesh { Size = new Vector3(2.35f, 0.14f, 0.26f) }, pierWoodMat,
                    new Vector3(0f, 1.04f, tw * 1.25f), withCollider: false);
            }
            AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.22f, Height = 2.6f }, roofMat,
                new Vector3(0f, 1.65f, 5.1f), new Vector3(0.28f, 0f, 0f), withCollider: false);
            // Carved dragon-prow stempost, snapping jaws & crest fins rising from the bow
            AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.26f, Height = 3.4f }, roofMat,
                new Vector3(0f, 2.0f, -5.2f), new Vector3(-0.35f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(drakkar, new BoxMesh { Size = new Vector3(0.32f, 0.48f, 0.75f) }, roofMat,
                new Vector3(0f, 3.55f, -5.85f), withCollider: false);
            AddStaticBoxOrMesh(drakkar, new BoxMesh { Size = new Vector3(0.24f, 0.18f, 0.58f) }, roofMat,
                new Vector3(0f, 3.36f, -6.25f), new Vector3(0.28f, 0f, 0f), withCollider: false);
            AddStaticBoxOrMesh(drakkar, new BoxMesh { Size = new Vector3(0.10f, 0.34f, 0.52f) }, roofMat,
                new Vector3(0f, 3.88f, -5.58f), new Vector3(-0.35f, 0f, 0f), withCollider: false);
            // Broken mast + skewed sail yardarm + furled frost-stiffened canvas + frozen oars
            AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.16f, Height = 4.6f }, pierWoodMat,
                new Vector3(0f, 2.5f, 0.2f), new Vector3(0.18f, 0f, 0.12f), withCollider: false);
            AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 4.2f }, pierWoodMat,
                new Vector3(-0.25f, 3.75f, 0.55f), new Vector3(0f, 0.38f, Mathf.Pi * 0.5f + 0.16f), withCollider: false);
            AddStaticBoxOrMesh(drakkar, new BoxMesh { Size = new Vector3(3.4f, 1.35f, 0.10f) }, sailClothMat,
                new Vector3(-0.22f, 3.10f, 0.52f), new Vector3(0.18f, 0.38f, 0.16f), withCollider: false);
            for (int sh = -3; sh <= 3; sh += 2)
            {
                AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.42f, Height = 0.08f, RadialSegments = 14 }, shieldRedMat,
                    new Vector3(-1.24f, 0.92f, sh * 1.15f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
                AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.42f, Height = 0.08f, RadialSegments = 14 }, shieldRedMat,
                    new Vector3(1.24f, 0.92f, sh * 1.15f), new Vector3(0f, 0f, Mathf.Pi * 0.5f), withCollider: false);
                // Frozen protruding rowing oars angled down into the tarn ice
                AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.04f, Height = 2.6f }, pierWoodMat,
                    new Vector3(-1.95f, 0.48f, (sh * 1.15f) + 0.52f), new Vector3(0f, 0f, 0.92f), withCollider: false);
                AddStaticBoxOrMesh(drakkar, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.04f, Height = 2.6f }, pierWoodMat,
                    new Vector3(1.95f, 0.48f, (sh * 1.15f) + 0.52f), new Vector3(0f, 0f, -0.92f), withCollider: false);
            }
        }
    }

    private void BuildKainuuWatchtowerAndBearWoods()
    {
        Node3D midRoot = new Node3D { Name = "KainuuWatchtowerAndBearWoods" };
        AddChild(midRoot);

        StandardMaterial3D stoneMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D mossyStoneMat = NordicPbrLibrary.MossyGraniteRock;
        StandardMaterial3D timberMat = NordicPbrLibrary.TimberPlanks;
        StandardMaterial3D caveDarkMat = new StandardMaterial3D { AlbedoColor = new Color(0.14f, 0.13f, 0.14f), Roughness = 0.96f };
        StandardMaterial3D emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.40f, 0.10f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.45f, 0.10f),
            EmissionEnergyMultiplier = 3.0f
        };

        // 1. Kainuu Fell Watchtower Ruin (+125, -285).
        float towerY = SampleLaplandHeight(WatchtowerCenter.X, WatchtowerCenter.Y);
        Node3D tower = new Node3D { Name = "KainuuWatchtowerRuin", Position = new Vector3(WatchtowerCenter.X, towerY, WatchtowerCenter.Y) };
        midRoot.AddChild(tower);

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.KainuuStoneWatchtower, Vector3.One * 2.50f, "KainuuWatchtowerGlb") is { } towerGlb)
        {
            towerGlb.Position = new Vector3(0f, -0.45f, 0f);
            tower.AddChild(towerGlb);
            var towerCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(0f, 8.75f, 0f) };
            towerCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(16.0f, 17.5f, 15.2f) } });
            tower.AddChild(towerCol);

            foreach (float bxSide in new[] { -1f, 1f })
            {
                if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.BarricadeChevalDeFrise, Vector3.One * 1.65f, $"KainuuBarricade_{bxSide}") is { } barGlb)
                {
                    barGlb.Position = new Vector3(bxSide * 8.8f, 0f, 9.2f);
                    barGlb.Rotation = new Vector3(0f, bxSide * -0.42f, 0f);
                    tower.AddChild(barGlb);
                    var barCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(bxSide * 8.8f, 1.1f, 9.2f), Rotation = new Vector3(0f, bxSide * -0.42f, 0f) };
                    barCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.6f, 2.0f, 1.2f) } });
                    tower.AddChild(barCol);
                }
            }

            // Glowing crimson eyes & dim furnace light peering out from behind the barred tower archway!
            _watchtowerLurkerEyes = new Node3D { Name = "WatchtowerLurkerEyes", Position = new Vector3(0f, 3.6f, 5.6f) };
            var lurkerEyeMat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(1.0f, 0.24f, 0.14f)
            };
            var eyeMesh = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 10, Rings = 6 };
            _watchtowerLurkerEyes.AddChild(new MeshInstance3D { Mesh = eyeMesh, MaterialOverride = lurkerEyeMat, Position = new Vector3(-0.34f, 0f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _watchtowerLurkerEyes.AddChild(new MeshInstance3D { Mesh = eyeMesh, MaterialOverride = lurkerEyeMat, Position = new Vector3(0.34f, 0f, 0f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            _watchtowerLurkerEyes.AddChild(new OmniLight3D { LightColor = new Color(1.0f, 0.26f, 0.14f), LightEnergy = 3.2f, OmniRange = 10.5f, Position = new Vector3(0f, 0f, 0.4f) });
            tower.AddChild(_watchtowerLurkerEyes);
        }
        else
        {
            // Deep stone foundation plinth + crumbling stone walls & corner buttresses (leaving southern entryway open).
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(6.9f, 3.4f, 6.9f) }, stoneMat, new Vector3(0f, -1.55f, 0f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(1.6f, 9.6f, 1.6f) }, stoneMat, new Vector3(-2.6f, 3.4f, -2.6f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(1.6f, 8.2f, 1.6f) }, stoneMat, new Vector3(2.6f, 2.7f, -2.6f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(1.6f, 6.6f, 1.6f) }, stoneMat, new Vector3(-2.6f, 1.9f, 2.6f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(1.6f, 5.4f, 1.6f) }, stoneMat, new Vector3(2.6f, 1.3f, 2.6f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(4.2f, 7.2f, 0.9f) }, stoneMat, new Vector3(0f, 2.2f, -2.6f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(0.9f, 6.0f, 4.2f) }, stoneMat, new Vector3(-2.6f, 1.6f, 0f), withCollider: true);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(0.9f, 4.5f, 4.2f) }, stoneMat, new Vector3(2.6f, 0.85f, 0f), withCollider: true);

            // Broken upper timber platform beams, crenellated corner merlons, outlaw banners, gate lintel & barricades.
            var outlawBannerMat = new StandardMaterial3D { AlbedoColor = new Color(0.52f, 0.12f, 0.14f), Roughness = 0.85f };
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(0.95f, 0.95f, 0.95f) }, stoneMat, new Vector3(-2.6f, 8.65f, -2.6f), withCollider: false);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(0.95f, 0.85f, 0.95f) }, stoneMat, new Vector3(2.6f, 7.25f, -2.6f), withCollider: false);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(2.8f, 0.72f, 1.05f) }, stoneMat, new Vector3(0f, 3.65f, 2.6f), withCollider: false);
            foreach (float bxSide in new[] { -1f, 1f })
            {
                // Hanging crimson outlaw war-banners on upper tower walls
                AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(0.95f, 2.45f, 0.08f) }, outlawBannerMat,
                    new Vector3(bxSide * 2.6f, 3.6f, 3.46f), withCollider: false);
                // Spiked timber defensive barricades flanking the ruin entrance
                AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(3.2f, 1.1f, 0.36f) }, timberMat,
                    new Vector3(bxSide * 4.8f, 0.45f, 5.2f), new Vector3(0f, bxSide * -0.42f, 0f), withCollider: true);
            }
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(5.4f, 0.28f, 0.35f) }, timberMat, new Vector3(0f, 4.5f, -1.2f), new Vector3(0f, 0.08f, 0.06f), withCollider: false);
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(5.4f, 0.28f, 0.35f) }, timberMat, new Vector3(0f, 4.6f, 1.0f), new Vector3(0f, -0.10f, -0.04f), withCollider: false);
        }
        float brazierGroundY = SampleLaplandHeight(WatchtowerCenter.X, WatchtowerCenter.Y + 8.8f) - towerY;
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.IronBrazierWarBeacon, Vector3.One * 1.45f, "KainuuWarBrazierGlb") is { } kainuuBrazierGlb)
        {
            kainuuBrazierGlb.Position = new Vector3(0f, brazierGroundY, 8.8f);
            tower.AddChild(kainuuBrazierGlb);
        }
        else
        {
            AddStaticBoxOrMesh(tower, new CylinderMesh { TopRadius = 0.75f, BottomRadius = 0.95f, Height = 0.50f }, emberMat, new Vector3(0f, brazierGroundY + 0.25f, 8.8f), withCollider: false);
        }
        AddStaticCollider(tower, new CylinderShape3D { Radius = 1.00f, Height = 2.6f }, new Vector3(0f, brazierGroundY + 1.3f, 8.8f));
        tower.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.56f, 0.18f),
            LightEnergy = 4.5f,
            OmniRange = 24.0f,
            Position = new Vector3(0f, brazierGroundY + 2.2f, 8.8f)
        });
        SpawnFireAndEmbersVfx(tower, new Vector3(0f, brazierGroundY + 1.45f, 8.8f), scale: 1.55f);

        // Scattered fallen masonry blocks around the watchtower (each grounded to exact local terrain height!).
        Random rng = new Random(1952);
        for (int i = 0; i < 10; i++)
        {
            float angle = i * (Mathf.Tau / 10f);
            float dist = Mathf.Lerp(4.2f, 8.5f, (float)rng.NextDouble());
            float lx = MathF.Cos(angle) * dist;
            float lz = MathF.Sin(angle) * dist;
            float localGroundY = SampleLaplandHeight(WatchtowerCenter.X + lx, WatchtowerCenter.Y + lz) - towerY;
            AddStaticBoxOrMesh(tower, new BoxMesh { Size = new Vector3(1.1f, 0.95f, 0.9f) }, stoneMat,
                new Vector3(lx, localGroundY + 0.22f, lz),
                new Vector3(0.15f, angle, -0.12f), withCollider: true);
        }

        // 2. Western Kontio Bear Woods caves & fallen logs (-135, -295).
        Vector2[] caveCenters =
        {
            BearWoodsCenter + new Vector2(-4f, -4f),
            BearWoodsCenter + new Vector2(14f, 9f)
        };
        // Kontio Bear Cave Mouths + Warning Antler/Bone Totem Poles
        var antlerBoneMat = new StandardMaterial3D { AlbedoColor = new Color(0.84f, 0.80f, 0.70f), Roughness = 0.76f };
        foreach (Vector2 cc in caveCenters)
        {
            float cy = SampleLaplandHeight(cc.X, cc.Y);
            Node3D cave = new Node3D { Position = new Vector3(cc.X, cy, cc.Y) };
            midRoot.AddChild(cave);
            AddStaticBoxOrMesh(cave, new BoxMesh { Size = new Vector3(5.6f, 3.6f, 4.8f) }, mossyStoneMat, new Vector3(-2.9f, 1.7f, 0f), new Vector3(0.1f, 0.2f, 0.2f), withCollider: true);
            AddStaticBoxOrMesh(cave, new BoxMesh { Size = new Vector3(5.4f, 3.4f, 4.6f) }, mossyStoneMat, new Vector3(2.9f, 1.6f, 0.3f), new Vector3(-0.1f, -0.2f, -0.2f), withCollider: true);
            AddStaticBoxOrMesh(cave, new BoxMesh { Size = new Vector3(7.4f, 2.1f, 5.2f) }, mossyStoneMat, new Vector3(0f, 3.3f, -0.3f), withCollider: true);
            AddStaticBoxOrMesh(cave, new BoxMesh { Size = new Vector3(3.8f, 2.5f, 2.4f) }, caveDarkMat, new Vector3(0f, 1.25f, -0.9f), withCollider: true);
            // Skull & antler warning totem staked outside the bear cave entrance
            AddStaticBoxOrMesh(cave, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.09f, Height = 2.15f }, timberMat, new Vector3(-3.4f, 1.05f, 2.9f), withCollider: false);
            AddStaticBoxOrMesh(cave, new SphereMesh { Radius = 0.18f, Height = 0.34f }, antlerBoneMat, new Vector3(-3.4f, 2.18f, 2.9f), withCollider: false);
            AddStaticBoxOrMesh(cave, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.04f, Height = 0.62f }, antlerBoneMat, new Vector3(-3.65f, 2.38f, 2.9f), new Vector3(0f, 0f, 0.58f), withCollider: false);
            AddStaticBoxOrMesh(cave, new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.04f, Height = 0.62f }, antlerBoneMat, new Vector3(-3.15f, 2.38f, 2.9f), new Vector3(0f, 0f, -0.58f), withCollider: false);
        }

        // Fallen mossy logs in Bear Woods (Run 13 GLB when GPU active).
        float logY = SampleLaplandHeight(BearWoodsCenter.X + 2f, BearWoodsCenter.Y - 12f);
        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.FallenMossyPineLog, Vector3.One * 1.35f, "FallenPineLogGlb") is { } logGlb)
        {
            logGlb.Position = new Vector3(BearWoodsCenter.X + 2f, logY - 0.10f, BearWoodsCenter.Y - 12f);
            logGlb.Rotation = new Vector3(0f, 0.65f, 0f);
            midRoot.AddChild(logGlb);
            var logCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(BearWoodsCenter.X + 2f, logY + 0.55f, BearWoodsCenter.Y - 12f), Rotation = new Vector3(0f, 0.65f, 0f) };
            logCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(5.4f, 1.2f, 1.4f) } });
            midRoot.AddChild(logCol);
        }
        else
        {
            AddStaticBoxOrMesh(midRoot, new CylinderMesh { TopRadius = 0.34f, BottomRadius = 0.42f, Height = 6.5f }, timberMat,
                new Vector3(BearWoodsCenter.X + 2f, logY + 0.34f, BearWoodsCenter.Y - 12f),
                new Vector3(Mathf.Pi * 0.5f, 0.65f, 0f), withCollider: true);
        }
    }

    private void BuildMustanevaMireAndSeitaCircle()
    {
        Node3D fenRoot = new Node3D { Name = "MustanevaMireAndSeitaCircle" };
        AddChild(fenRoot);

        StandardMaterial3D plankMat = NordicPbrLibrary.TimberPlanks;
        StandardMaterial3D mireWaterMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.18f, 0.28f, 0.30f, 0.84f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.18f,
            Metallic = 0.15f
        };
        StandardMaterial3D wispMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.38f, 0.92f, 1.0f)
        };
        StandardMaterial3D seitaStoneMat = NordicPbrLibrary.GraniteRock;

        // 1. Mustaneva Mire Pools & Raised Plank Boardwalks (-95, -455).
        float mireY = SampleLaplandHeight(MireBoardwalkCenter.X, MireBoardwalkCenter.Y);
        Vector2[] poolOffsets =
        {
            new(-6f, -4f),
            new(8f, 5f),
            new(-9f, 10f)
        };
        foreach (Vector2 po in poolOffsets)
        {
            Vector2 wp = MireBoardwalkCenter + po;
            float py = SampleLaplandHeight(wp.X, wp.Y) + 0.08f;
            AddStaticBoxOrMesh(fenRoot, new CylinderMesh { TopRadius = 7.5f, BottomRadius = 7.5f, Height = 0.10f }, mireWaterMat,
                new Vector3(wp.X, py, wp.Y), withCollider: false);
        }

        // Cross-shaped raised wooden boardwalks with colliders over the mire pools.
        AddStaticBoxOrMesh(fenRoot, new BoxMesh { Size = new Vector3(2.4f, 0.22f, 34f) }, plankMat,
            new Vector3(MireBoardwalkCenter.X, mireY + 0.55f, MireBoardwalkCenter.Y), withCollider: true);
        AddStaticBoxOrMesh(fenRoot, new BoxMesh { Size = new Vector3(28f, 0.22f, 2.4f) }, plankMat,
            new Vector3(MireBoardwalkCenter.X, mireY + 0.55f, MireBoardwalkCenter.Y + 2.0f), withCollider: true);

        for (int p = -14; p <= 14; p += 4)
        {
            AddStaticBoxOrMesh(fenRoot, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.14f, Height = 2.8f }, plankMat,
                new Vector3(MireBoardwalkCenter.X - 1.0f, mireY - 0.75f, MireBoardwalkCenter.Y + p), withCollider: false);
            AddStaticBoxOrMesh(fenRoot, new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.14f, Height = 2.8f }, plankMat,
                new Vector3(MireBoardwalkCenter.X + 1.0f, mireY - 0.75f, MireBoardwalkCenter.Y + p), withCollider: false);
            // Handrail guide posts + Virvatuli blue fen-lanterns along the boardwalk
            if (Math.Abs(p) % 8 == 2)
            {
                float sideX = p > 0 ? 1.08f : -1.08f;
                AddStaticBoxOrMesh(fenRoot, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.08f, Height = 1.45f }, NordicPbrLibrary.DarkRoofTimber,
                    new Vector3(MireBoardwalkCenter.X + sideX, mireY + 1.25f, MireBoardwalkCenter.Y + p), withCollider: false);
                AddStaticBoxOrMesh(fenRoot, new SphereMesh { Radius = 0.13f, Height = 0.26f }, wispMat,
                    new Vector3(MireBoardwalkCenter.X + sideX, mireY + 2.02f, MireBoardwalkCenter.Y + p), withCollider: false);
            }
        }
        // Horizontal mire boardwalk handrail beams
        AddStaticBoxOrMesh(fenRoot, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = 32f }, plankMat,
            new Vector3(MireBoardwalkCenter.X - 1.08f, mireY + 1.52f, MireBoardwalkCenter.Y), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(fenRoot, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = 32f }, plankMat,
            new Vector3(MireBoardwalkCenter.X + 1.08f, mireY + 1.52f, MireBoardwalkCenter.Y), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);

        // Eerie blue Virvatuli corpse-lights drifting over the mire.
        Random wispRng = new Random(1944);
        for (int i = 0; i < 12; i++)
        {
            float angle = i * (Mathf.Tau / 12f);
            float radius = Mathf.Lerp(7f, 26f, (float)wispRng.NextDouble());
            float wx = MireBoardwalkCenter.X + MathF.Cos(angle) * radius;
            float wz = MireBoardwalkCenter.Y + MathF.Sin(angle) * radius;
            float wy = SampleLaplandHeight(wx, wz) + Mathf.Lerp(1.3f, 2.3f, (float)wispRng.NextDouble());
            AddStaticBoxOrMesh(fenRoot, new SphereMesh { Radius = 0.22f }, wispMat, new Vector3(wx, wy, wz), withCollider: false);
            if (i % 3 == 0)
            {
                fenRoot.AddChild(new OmniLight3D
                {
                    LightColor = new Color(0.32f, 0.88f, 1.0f),
                    LightEnergy = 2.0f,
                    OmniRange = 12f,
                    Position = new Vector3(wx, wy + 0.2f, wz)
                });
            }
        }

        // 2. Ancient Seita Stone Circle (+110, -475): ring of 7 authentic sculpted standing stones.
        float seitaY = SampleLaplandHeight(SeitaCircleCenter.X, SeitaCircleCenter.Y);
        Node3D seitaNode = new Node3D { Name = "AncientSeitaStoneCircle", Position = new Vector3(SeitaCircleCenter.X, seitaY, SeitaCircleCenter.Y) };
        fenRoot.AddChild(seitaNode);

        bool seitaHasGpu = RenderingServer.GetRenderingDevice() != null;
        const int stoneCount = 7;
        const float ringRadius = 12.2f;
        for (int i = 0; i < stoneCount; i++)
        {
            float angle = i * (Mathf.Tau / stoneCount);
            float sx = MathF.Cos(angle) * ringRadius;
            float sz = MathF.Sin(angle) * ringRadius;
            float stoneY = SampleLaplandHeight(SeitaCircleCenter.X + sx, SeitaCircleCenter.Y + sz) - seitaY;

            (string assetId, float stoneScale) = (i % 3) switch
            {
                0 => (GeneratedAssetLibrary.SeitaRunestone, 1.32f + ((i % 2) * 0.14f)),
                1 => (GeneratedAssetLibrary.ShatteredFrostMonolith, 1.22f + ((i % 2) * 0.12f)),
                _ => (GeneratedAssetLibrary.JotunnIceTotemPillar, 1.22f + ((i % 2) * 0.10f))
            };

            if (seitaHasGpu &&
                GeneratedAssetLibrary.InstantiateAsset(assetId, Vector3.One * stoneScale, $"SeitaCircleStone_{i}") is { } stoneGlb)
            {
                stoneGlb.Position = new Vector3(sx, stoneY, sz);
                stoneGlb.Rotation = new Vector3(0f, -angle + (MathF.PI * 0.5f), 0f);
                seitaNode.AddChild(stoneGlb);
                if (assetId == GeneratedAssetLibrary.SeitaRunestone)
                {
                    GeneratedAssetLibrary.AttachSeitaRuneGlyphs(stoneGlb, new Color(0.28f, 0.94f, 1.0f), 0.78f);
                }
                AddStaticCollider(seitaNode, new CylinderShape3D { Radius = 0.85f, Height = 4.2f }, new Vector3(sx, stoneY + 2.1f, sz));
            }
            else
            {
                float height = 3.8f + ((i % 3) * 0.45f);
                AddStaticBoxOrMesh(seitaNode, new BoxMesh { Size = new Vector3(1.35f, height, 0.95f) }, seitaStoneMat,
                    new Vector3(sx, stoneY + (height * 0.5f), sz), new Vector3(0f, -angle, 0f), withCollider: true);
            }
        }

        // Sculpted offering altar behind the Seven Seita Runic Coffer, leaving the circle center open for the chest.
        float altarWorldX = SeitaCircleCenter.X;
        float altarWorldZ = SeitaCircleCenter.Y - 4.8f;
        float altarY = SampleLaplandHeight(altarWorldX, altarWorldZ) - seitaY;
        if (seitaHasGpu &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.NordicStoneOfferingAltar, Vector3.One * 1.18f, "SeitaOfferingAltar") is { } altarGlb)
        {
            altarGlb.Position = new Vector3(0f, altarY, -4.8f);
            altarGlb.Rotation = new Vector3(0f, MathF.PI, 0f);
            seitaNode.AddChild(altarGlb);
            AddStaticCollider(seitaNode, new CylinderShape3D { Radius = 1.3f, Height = 1.4f }, new Vector3(0f, altarY + 0.7f, -4.8f));
        }
        else
        {
            AddStaticBoxOrMesh(seitaNode, new CylinderMesh { TopRadius = 1.45f, BottomRadius = 1.85f, Height = 1.1f }, seitaStoneMat,
                new Vector3(0f, altarY + 0.55f, -4.8f), withCollider: true);
        }

        seitaNode.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.32f, 0.88f, 1.0f),
            LightEnergy = 2.6f,
            OmniRange = 18.0f,
            Position = new Vector3(0f, 2.4f, 0f)
        });
    }

    private void BuildKultajokiRiverAndBridges(bool hasGpu)
    {
        Node3D riverRoot = new Node3D { Name = "KultajokiRiverAndBridges" };
        AddChild(riverRoot);

        StandardMaterial3D waterMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.14f, 0.34f, 0.48f, 0.86f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.08f,
            Metallic = 0.16f,
            RimEnabled = true,
            Rim = 0.35f,
            RimTint = 0.55f
        };
        StandardMaterial3D foamMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.76f, 0.88f, 0.96f, 0.62f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.25f
        };

        if (hasGpu)
        {
            const float stepX = 8.0f;
            for (float rx = -476f; rx < 476f; rx += stepX)
            {
                float x0 = rx;
                float x1 = rx + stepX;
                float z0 = GetRiverCenterZ(x0);
                float z1 = GetRiverCenterZ(x1);
                Vector2 segMid = new((x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
                float segLen = new Vector2(x1 - x0, z1 - z0).Length() + 0.5f;
                float yaw = MathF.Atan2(x1 - x0, z1 - z0);

                var waterStrip = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(16.8f, 0.14f, segLen) },
                    MaterialOverride = waterMat,
                    Position = new Vector3(segMid.X, RiverWaterY, segMid.Y),
                    Rotation = new Vector3(0f, yaw, 0f)
                };
                riverRoot.AddChild(waterStrip);

                if (((int)MathF.Abs(rx)) % 24 == 0)
                {
                    var foamStrip = new MeshInstance3D
                    {
                        Mesh = new BoxMesh { Size = new Vector3(2.8f, 0.05f, segLen * 0.72f) },
                        MaterialOverride = foamMat,
                        Position = new Vector3(segMid.X, RiverWaterY + 0.09f, segMid.Y + (MathF.Sin(rx * 0.17f) * 2.2f)),
                        Rotation = new Vector3(0f, yaw, 0f)
                    };
                    riverRoot.AddChild(foamStrip);
                }
            }
        }

        // 4 Walkable Nordic Timber & Granite Arched Bridges across all main trail crossings
        (string name, Vector2 a, Vector2 b)[] bridgeRoutes =
        {
            ("Bridge_WestBearTrail", new Vector2(-95f, -135f), BearWoodsCenter),
            ("Bridge_NorthHighroad", new Vector2(0f, 0f), new Vector2(0f, -240f)),
            ("Bridge_EastWatchtower", BirchGroveCenter, WatchtowerCenter),
            ("Bridge_KultajokiProspector", new Vector2(235f, -152f), GoldDigCenter)
        };

        Material timberMat = NordicPbrLibrary.TimberPlanks;
        Material darkWoodMat = NordicPbrLibrary.DarkRoofTimber;
        Material stoneMat = NordicPbrLibrary.GraniteRock;
        var torchGlowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.78f, 0.34f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.65f, 0.22f),
            EmissionEnergyMultiplier = 2.4f
        };

        foreach ((string bridgeName, Vector2 a, Vector2 b) in bridgeRoutes)
        {
            Vector2 crossXZ = FindPathRiverCrossing(a, b);
            Vector2 dir = (b - a).Normalized();
            float yaw = MathF.Atan2(dir.X, dir.Y);

            float groundAtMid = SampleLaplandHeight(crossXZ.X, crossXZ.Y);
            float deckY = MathF.Max(RiverWaterY + 2.35f, groundAtMid + 2.0f);
            Node3D bridge = new Node3D
            {
                Name = bridgeName,
                Position = new Vector3(crossXZ.X, 0f, crossXZ.Y),
                Rotation = new Vector3(0f, yaw, 0f)
            };
            riverRoot.AddChild(bridge);

            // Solid central timber deck spanning the channel (15m long, 5.8m wide)
            AddStaticBoxOrMesh(bridge, new BoxMesh { Size = new Vector3(5.8f, 0.42f, 15.0f) }, timberMat,
                new Vector3(0f, deckY, 0f), withCollider: true);

            // Gently sloped approach ramps anchored deep into north & south riverbanks
            foreach (float endSign in new[] { -1f, 1f })
            {
                Vector2 bankXZ = crossXZ + dir * (endSign * 14.5f);
                float bankY = SampleLaplandHeight(bankXZ.X, bankXZ.Y);
                float rise = deckY - bankY;
                float run = 9.0f;
                float pitch = endSign * MathF.Atan2(rise, run);
                float rampLen = MathF.Sqrt((run * run) + (rise * rise)) + 0.8f;
                AddStaticBoxOrMesh(bridge, new BoxMesh { Size = new Vector3(5.6f, 0.42f, rampLen) }, timberMat,
                    new Vector3(0f, (deckY + bankY) * 0.5f, endSign * 11.4f), new Vector3(pitch, 0f, 0f), withCollider: true);

                // Heavy granite stone abutments & timber piling supports
                AddStaticBoxOrMesh(bridge, new BoxMesh { Size = new Vector3(6.6f, 4.2f, 3.2f) }, stoneMat,
                    new Vector3(0f, deckY - 2.1f, endSign * 7.8f), withCollider: true);

                // Corner bridge rail lantern posts
                foreach (float sideSign in new[] { -1f, 1f })
                {
                    AddStaticBoxOrMesh(bridge, new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.14f, Height = 2.6f }, darkWoodMat,
                        new Vector3(sideSign * 2.75f, deckY + 1.3f, endSign * 7.2f), withCollider: true);
                    if (hasGpu)
                    {
                        AddStaticBoxOrMesh(bridge, new SphereMesh { Radius = 0.16f }, torchGlowMat,
                            new Vector3(sideSign * 2.75f, deckY + 2.65f, endSign * 7.2f), withCollider: false);
                        if (sideSign > 0f)
                        {
                            bridge.AddChild(new OmniLight3D
                            {
                                LightColor = new Color(1.0f, 0.70f, 0.28f),
                                LightEnergy = 1.6f,
                                OmniRange = 11.0f,
                                Position = new Vector3(sideSign * 2.75f, deckY + 2.7f, endSign * 7.2f)
                            });
                        }
                    }
                }
            }

            // Wooden bridge side handrails & vertical balusters
            foreach (float sideSign in new[] { -1f, 1f })
            {
                AddStaticBoxOrMesh(bridge, new BoxMesh { Size = new Vector3(0.24f, 0.22f, 15.6f) }, darkWoodMat,
                    new Vector3(sideSign * 2.75f, deckY + 1.05f, 0f), withCollider: true);
                for (float rz = -5.0f; rz <= 5.01f; rz += 2.5f)
                {
                    AddStaticBoxOrMesh(bridge, new BoxMesh { Size = new Vector3(0.22f, 1.15f, 0.22f) }, darkWoodMat,
                        new Vector3(sideSign * 2.75f, deckY + 0.55f, rz), withCollider: false);
                }
            }
        }
    }

    private static Vector2 FindPathRiverCrossing(Vector2 a, Vector2 b)
    {
        float tLo = 0f;
        float tHi = 1f;
        float fLo = a.Y - GetRiverCenterZ(a.X);
        for (int iter = 0; iter < 18; iter++)
        {
            float tMid = (tLo + tHi) * 0.5f;
            Vector2 p = a.Lerp(b, tMid);
            float fMid = p.Y - GetRiverCenterZ(p.X);
            if ((fLo >= 0f && fMid >= 0f) || (fLo <= 0f && fMid <= 0f))
            {
                tLo = tMid;
                fLo = fMid;
            }
            else
            {
                tHi = tMid;
            }
        }
        return a.Lerp(b, (tLo + tHi) * 0.5f);
    }

    private void BuildGraniteRockFormations()
    {
        Node3D cragsRoot = new Node3D { Name = "NordicGraniteCragFormations" };
        AddChild(cragsRoot);

        bool hasGpu = RenderingServer.GetRenderingDevice() is not null;
        var rng = new Random(7741);

        // 4 Frontier Hilltop Watch Towers overlooking Rovakylä, Frozen Tarn, Kultajoki, Mustaneva, and Routamuuri approaches
        (float x, float z, float yaw)[] hilltopWatchtowers =
        {
            (-62f, -172f, 0.35f),
            (74f, -174f, -0.45f),
            (-36f, -372f, 0.50f),
            (46f, -386f, -0.35f)
        };

        if (!hasGpu)
        {
            Material rockMat = NordicPbrLibrary.GraniteRock;
            Material mossyMat = NordicPbrLibrary.MossyGraniteRock;
            Material snowMat = NordicPbrLibrary.ArcticSnowCap;

            int fallbackPlaced = 0;
            for (int attempt = 0; attempt < 900 && fallbackPlaced < 24; attempt++)
            {
                float cx = Mathf.Lerp(-320f, 320f, (float)rng.NextDouble());
                float cz = Mathf.Lerp(-610f, -65f, (float)rng.NextDouble());
                if (IsInProtectedClearZone(cx, cz) || GetNearestFootpathDistance(cx, cz) < 9.0f)
                {
                    continue;
                }

                float cy = SampleLaplandHeight(cx, cz);
                if (cy < 2.2f)
                {
                    continue;
                }

                float r = Mathf.Lerp(1.6f, 3.2f, (float)rng.NextDouble());
                AddStaticBoxOrMesh(
                    cragsRoot,
                    new SphereMesh { Radius = r, Height = r * 1.15f, RadialSegments = 8, Rings = 4 },
                    rng.NextDouble() < 0.35 ? mossyMat : rockMat,
                    new Vector3(cx, cy + r * 0.32f, cz),
                    withCollider: true);
                AddStaticBoxOrMesh(
                    cragsRoot,
                    new SphereMesh { Radius = r * 0.78f, Height = r * 0.36f, RadialSegments = 8, Rings = 4 },
                    snowMat,
                    new Vector3(cx, cy + r * 0.72f, cz),
                    withCollider: false);
                fallbackPlaced++;
            }
            return;
        }

        var emberMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.62f, 0.22f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.54f, 0.16f),
            EmissionEnergyMultiplier = 2.1f
        };

        for (int i = 0; i < hilltopWatchtowers.Length; i++)
        {
            (float wx, float wz, float wyaw) = hilltopWatchtowers[i];
            float wy = SampleLaplandHeight(wx, wz);

            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.WoodenWatchtowerSmall,
                new Vector3(1.85f, 2.35f, 1.85f),
                $"SummitWatchtower_{i}") is { } towerGlb)
            {
                towerGlb.Position = new Vector3(wx, wy - 0.55f, wz);
                towerGlb.Rotation = new Vector3(0f, wyaw, 0f);
                cragsRoot.AddChild(towerGlb);

                var towerCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(wx, wy + 6.8f, wz), Rotation = new Vector3(0f, wyaw, 0f) };
                towerCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(8.0f, 14.5f, 7.8f) } });
                cragsRoot.AddChild(towerCol);
            }

            float bx = wx + MathF.Cos(wyaw) * 4.4f;
            float bz = wz - MathF.Sin(wyaw) * 4.4f;
            float by = SampleLaplandHeight(bx, bz);
            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.IronBrazierWarBeacon,
                Vector3.One * 1.15f,
                $"SummitBeacon_{i}") is { } beaconGlb)
            {
                beaconGlb.Position = new Vector3(bx, by - 0.10f, bz);
                beaconGlb.Rotation = new Vector3(0f, wyaw + 0.4f, 0f);
                cragsRoot.AddChild(beaconGlb);
                AddStaticCollider(cragsRoot, new CylinderShape3D { Radius = 0.80f, Height = 2.1f }, new Vector3(bx, by + 1.05f, bz));

                cragsRoot.AddChild(new MeshInstance3D
                {
                    Mesh = new SphereMesh { Radius = 0.24f, RadialSegments = 10, Rings = 6 },
                    MaterialOverride = emberMat,
                    Position = new Vector3(bx, by + 1.55f, bz)
                });
                cragsRoot.AddChild(new OmniLight3D
                {
                    LightColor = new Color(1.0f, 0.66f, 0.28f),
                    LightEnergy = 2.4f,
                    OmniRange = 16.0f,
                    Position = new Vector3(bx, by + 2.2f, bz)
                });
            }

            float fx = wx - MathF.Cos(wyaw) * 4.2f;
            float fz = wz + MathF.Sin(wyaw) * 4.2f;
            float fy = SampleLaplandHeight(fx, fz);
            if (GeneratedAssetLibrary.InstantiateAsset(
                GeneratedAssetLibrary.StackedFirewoodShelter,
                Vector3.One,
                $"SummitWoodpile_{i}") is { } woodpileGlb)
            {
                woodpileGlb.Position = new Vector3(fx, fy - 0.12f, fz);
                woodpileGlb.Rotation = new Vector3(0f, wyaw - 0.25f, 0f);
                cragsRoot.AddChild(woodpileGlb);

                var woodCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(fx, fy + 0.85f, fz), Rotation = new Vector3(0f, wyaw - 0.25f, 0f) };
                woodCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.4f, 1.8f, 1.8f) } });
                cragsRoot.AddChild(woodCol);
            }
        }

        // Sculpted low-profile granite boulder clusters & northern ice spires (zero chimney cylinders!)
        var boulderXforms = new System.Collections.Generic.List<Transform3D>(44);
        var iceSpireXforms = new System.Collections.Generic.List<Transform3D>(20);
        var cragColliderBody = new StaticBody3D { Name = "GraniteCragsCollider", CollisionLayer = 1, CollisionMask = 1 };
        cragsRoot.AddChild(cragColliderBody);

        int placed = 0;
        for (int attempt = 0; attempt < 900 && placed < 44; attempt++)
        {
            float cx = Mathf.Lerp(-320f, 320f, (float)rng.NextDouble());
            float cz = (attempt % 3) switch
            {
                0 => Mathf.Lerp(-205f, -138f, (float)rng.NextDouble()),
                1 => Mathf.Lerp(-425f, -330f, (float)rng.NextDouble()),
                _ => Mathf.Lerp(-610f, -65f, (float)rng.NextDouble())
            };

            if (IsInProtectedClearZone(cx, cz) || GetNearestFootpathDistance(cx, cz) < 9.0f)
            {
                continue;
            }

            bool nearSummitTower = false;
            foreach ((float wx, float wz, _) in hilltopWatchtowers)
            {
                float dx = cx - wx;
                float dz = cz - wz;
                if ((dx * dx + dz * dz) < (16.0f * 16.0f))
                {
                    nearSummitTower = true;
                    break;
                }
            }
            if (nearSummitTower)
            {
                continue;
            }

            Vector3 normal = SampleLaplandNormal(cx, cz);
            if (normal.Y < 0.55f)
            {
                continue;
            }

            float cy = SampleLaplandHeight(cx, cz);
            if (cy < 2.2f)
            {
                continue;
            }

            float s = Mathf.Lerp(0.90f, 1.55f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
            float sink = 0.35f + (slopeSin * 1.35f * s);
            float yBase = cy - sink;
            Transform3D xform = new(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(cx, yBase, cz));

            bool isIceSpire = cz < -340f && rng.NextDouble() < 0.35;
            if (isIceSpire)
            {
                iceSpireXforms.Add(xform);
            }
            else
            {
                boulderXforms.Add(xform);
            }

            AddGraniteClusterColliders(cragColliderBody, new Vector3(cx, yBase, cz), s, isIceSpire);
            placed++;
        }

        foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
            GeneratedAssetLibrary.MossyGraniteBoulderCluster, boulderXforms, "SlopeGraniteBouldersBatched"))
        {
            cragsRoot.AddChild(batch);
        }
        foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
            GeneratedAssetLibrary.JaggedPermafrostIceSpire, iceSpireXforms, "SlopePermafrostSpiresBatched"))
        {
            cragsRoot.AddChild(batch);
        }
    }

    private static void AddGraniteClusterColliders(StaticBody3D body, Vector3 basePos, float scale, bool isIceSpire)
    {
        if (isIceSpire)
        {
            body.AddChild(new CollisionShape3D
            {
                Position = basePos + new Vector3(0f, 0.75f * scale, 0f),
                Shape = new CylinderShape3D { Radius = 1.85f * scale, Height = 1.50f * scale }
            });
            body.AddChild(new CollisionShape3D
            {
                Position = basePos + new Vector3(0f, 2.55f * scale, 0f),
                Shape = new CylinderShape3D { Radius = 1.15f * scale, Height = 2.10f * scale }
            });
            return;
        }

        body.AddChild(new CollisionShape3D
        {
            Position = basePos + new Vector3(0f, 0.28f * scale, 0f),
            Shape = new CylinderShape3D { Radius = 1.62f * scale, Height = 0.56f * scale }
        });
        body.AddChild(new CollisionShape3D
        {
            Position = basePos + new Vector3(0f, 0.84f * scale, 0f),
            Shape = new CylinderShape3D { Radius = 1.24f * scale, Height = 0.56f * scale }
        });
        body.AddChild(new CollisionShape3D
        {
            Position = basePos + new Vector3(0f, 1.40f * scale, 0f),
            Shape = new CylinderShape3D { Radius = 0.86f * scale, Height = 0.56f * scale }
        });
    }

    private void BuildGoldProspectorDigSite(bool hasGpu)
    {
        Node3D digRoot = new Node3D { Name = "KultajokiGoldProspectorDig" };
        AddChild(digRoot);

        Material timberMat = NordicPbrLibrary.TimberPlanks;
        Material darkWoodMat = NordicPbrLibrary.DarkRoofTimber;
        Material rockMat = NordicPbrLibrary.GraniteRock;
        var canvasMat = new StandardMaterial3D { AlbedoColor = new Color(0.68f, 0.64f, 0.56f), Roughness = 0.92f };
        var goldVeinMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 0.76f, 0.20f),
            Metallic = 0.88f,
            Roughness = 0.24f,
            EmissionEnabled = true,
            Emission = new Color(0.88f, 0.66f, 0.14f),
            EmissionEnergyMultiplier = 0.55f
        };

        float baseY = SampleLaplandHeight(GoldDigCenter.X, GoldDigCenter.Y);
        Node3D site = new Node3D
        {
            Name = "GoldClaimYard",
            Position = new Vector3(GoldDigCenter.X, baseY, GoldDigCenter.Y)
        };
        digRoot.AddChild(site);

        // Prospector Canvas A-Frame Tent seized by bandits
        AddStaticBoxOrMesh(site, new BoxMesh { Size = new Vector3(3.8f, 0.14f, 4.6f) }, darkWoodMat, new Vector3(-6.5f, 1.45f, -4.5f), new Vector3(0f, 0.35f, 0.62f), withCollider: true);
        AddStaticBoxOrMesh(site, new BoxMesh { Size = new Vector3(3.8f, 0.14f, 4.6f) }, canvasMat, new Vector3(-4.2f, 1.45f, -4.5f), new Vector3(0f, 0.35f, -0.62f), withCollider: true);

        // Twin gold-panning sluice troughs (kultarännit) angled south toward the Kultajoki bank, planted firmly into the slope
        foreach (float sx in new[] { -1.5f, 4.2f })
        {
            float sluiceWorldY = MathF.Max(RiverWaterY + 0.04f, SampleLaplandHeight(GoldDigCenter.X + sx, GoldDigCenter.Y + 12.5f));
            float sluiceLocalY = sluiceWorldY - baseY - 0.08f;
            if (hasGpu &&
                GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.KultajokiGoldSluice, Vector3.One * 1.25f, "GoldSluiceGlb") is { } sluiceGlb)
            {
                sluiceGlb.Position = new Vector3(sx, sluiceLocalY, 12.5f);
                sluiceGlb.Rotation = Vector3.Zero;
                site.AddChild(sluiceGlb);
                var sluiceCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(sx, sluiceLocalY + 0.55f, 12.5f) };
                sluiceCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.6f, 1.1f, 3.8f) } });
                site.AddChild(sluiceCol);
            }
            else
            {
                AddStaticBoxOrMesh(site, new BoxMesh { Size = new Vector3(1.15f, 0.16f, 8.5f) }, timberMat,
                    new Vector3(sx, sluiceLocalY + 0.35f, 12.5f), new Vector3(0.18f, 0f, 0f), withCollider: true);
            }
            float panLocalY = SampleLaplandHeight(GoldDigCenter.X + sx + 1.1f, GoldDigCenter.Y + 7.6f) - baseY + 0.06f;
            AddStaticBoxOrMesh(site, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.22f, Height = 0.12f, RadialSegments = 12 }, goldVeinMat,
                new Vector3(sx + 1.1f, panLocalY, 7.6f), withCollider: false);
        }

        // Stacked Bandit Ore Crates, Gold-Vein Quartz Boulder, Loaded Minecart & Warm Campfire
        float cartLocalY = SampleLaplandHeight(GoldDigCenter.X + 5.8f, GoldDigCenter.Y - 3.2f) - baseY;
        if (hasGpu &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.OreMinecartLoaded, Vector3.One * 1.0f, "GoldMinecartGlb") is { } minecartGlb)
        {
            minecartGlb.Position = new Vector3(5.8f, cartLocalY, -3.2f);
            minecartGlb.Rotation = new Vector3(0f, -0.45f, 0f);
            site.AddChild(minecartGlb);
            var cartCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(5.8f, cartLocalY + 0.60f, -3.2f) };
            cartCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.6f, 1.2f, 1.5f) } });
            site.AddChild(cartCol);
        }
        else
        {
            AddStaticBoxOrMesh(site, new BoxMesh { Size = new Vector3(1.05f, 0.92f, 1.05f) }, timberMat, new Vector3(5.2f, cartLocalY + 0.46f, -3.5f), withCollider: true);
            AddStaticBoxOrMesh(site, new BoxMesh { Size = new Vector3(0.95f, 0.88f, 0.95f) }, darkWoodMat, new Vector3(6.4f, cartLocalY + 0.44f, -2.9f), withCollider: true);
        }

        float quartzLocalY = SampleLaplandHeight(GoldDigCenter.X + 7.5f, GoldDigCenter.Y + 3.2f) - baseY;
        if (hasGpu &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.GoldVeinQuartzOutcrop, Vector3.One * 1.05f, "GoldVeinQuartzGlb") is { } quartzGlb)
        {
            quartzGlb.Position = new Vector3(7.5f, quartzLocalY, 3.2f);
            site.AddChild(quartzGlb);
            var quartzCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(7.5f, quartzLocalY + 0.95f, 3.2f) };
            quartzCol.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.2f, 1.9f, 3.4f) } });
            site.AddChild(quartzCol);
        }
        else
        {
            AddStaticBoxOrMesh(site, new SphereMesh { Radius = 1.65f, Height = 2.4f, RadialSegments = 9, Rings = 5 }, rockMat, new Vector3(7.5f, quartzLocalY + 0.72f, 3.2f), withCollider: true);
            AddStaticBoxOrMesh(site, new BoxMesh { Size = new Vector3(0.55f, 0.75f, 0.35f) }, goldVeinMat, new Vector3(6.3f, quartzLocalY + 0.85f, 2.7f), new Vector3(0.3f, 0.4f, 0.2f), withCollider: false);
        }

        if (hasGpu)
        {
            float fireLocalY = SampleLaplandHeight(GoldDigCenter.X - 0.5f, GoldDigCenter.Y - 0.5f) - baseY;
            SpawnFireAndEmbersVfx(site, new Vector3(-0.5f, fireLocalY + 0.25f, -0.5f), scale: 1.15f);
            site.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.64f, 0.22f),
                LightEnergy = 2.6f,
                OmniRange = 16.0f,
                Position = new Vector3(-0.5f, fireLocalY + 1.6f, -0.5f)
            });
        }
    }

    private void BuildNordicForestAndBoulders()
    {
        Node3D natureRoot = new Node3D { Name = "NordicForestAndBoulders" };
        AddChild(natureRoot);

        StandardMaterial3D barkMat = NordicPbrLibrary.PineBark;
        StandardMaterial3D birchBarkMat = NordicPbrLibrary.BirchWhiteBark;
        StandardMaterial3D pineMat = NordicPbrLibrary.PineNeedles;
        StandardMaterial3D frostedPineMat = NordicPbrLibrary.FrostedPineNeedles;
        StandardMaterial3D snowCapMat = NordicPbrLibrary.ArcticSnowCap;
        StandardMaterial3D ruskaGoldMat = NordicPbrLibrary.RuskaGoldLeaves;
        StandardMaterial3D ruskaOrangeMat = NordicPbrLibrary.RuskaCopperLeaves;
        StandardMaterial3D deadBarkMat = NordicPbrLibrary.DeadMireBark;
        StandardMaterial3D graniteMat = NordicPbrLibrary.GraniteRock;
        StandardMaterial3D mossyGraniteMat = NordicPbrLibrary.MossyGraniteRock;

        Random rng = new Random(1939);

        // Dense Lapland boreal valley & lower-slope forest (3,600 GPU / 1,450 headless) + 420 flank spruces + 1,000 understory shrubs.
        // Enforces paljakka treeline elevation cutoff so high windswept fells remain open, bare, and snow-covered.
        const float TreelineStartY = 15.0f;
        const float TreelineMaxY = 19.5f;
        bool useGpuGlbForest = RenderingServer.GetRenderingDevice() != null;
        int mainTreeTarget = useGpuGlbForest ? 2400 : 1450;
        int mainTreeAttempts = useGpuGlbForest ? 26000 : 8000;
        int ridgeTarget = useGpuGlbForest ? 420 : 210;
        int ridgeAttempts = useGpuGlbForest ? 3600 : 1400;

        var candleSpruceXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(2400) : null;
        var scotsPineXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(750) : null;
        var ruskaBirchXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(550) : null;
        var deadSnagXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(260) : null;
        var ridgeSpruceXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(420) : null;
        var understorySpruceXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(640) : null;
        var understoryJuniperXforms = useGpuGlbForest ? new System.Collections.Generic.List<Transform3D>(360) : null;
        StaticBody3D? forestTrunksBody = useGpuGlbForest
            ? new StaticBody3D { Name = "ForestTreeTrunksCollider", CollisionLayer = 1, CollisionMask = 1 }
            : null;
        if (forestTrunksBody is not null)
        {
            natureRoot.AddChild(forestTrunksBody);
        }

        int treesPlaced = 0;
        for (int attempt = 0; attempt < mainTreeAttempts && treesPlaced < mainTreeTarget; attempt++)
        {
            float tz = Mathf.Lerp(-708f, 58f, (float)rng.NextDouble());
            float tx = Mathf.Lerp(-455f, 455f, (float)rng.NextDouble());

            if (IsInProtectedClearZone(tx, tz))
            {
                continue;
            }

            Vector3 normal = SampleLaplandNormal(tx, tz);
            if (useGpuGlbForest && normal.Y < 0.83f)
            {
                continue;
            }

            float ty = SampleLaplandHeight(tx, tz);
            if (ty >= TreelineMaxY)
            {
                continue;
            }

            if (ty > TreelineStartY)
            {
                float keepProb = 1.0f - SmoothStep(TreelineStartY, TreelineMaxY, ty);
                if (rng.NextDouble() > keepProb)
                {
                    continue;
                }
            }

            float scale = Mathf.Lerp(0.85f, 1.55f, (float)rng.NextDouble());
            scale *= Mathf.Lerp(1.0f, 0.72f, SmoothStep(10.0f, TreelineMaxY, ty));

            bool isMireZone = new Vector2(tx, tz).DistanceTo(MireBoardwalkCenter) < 62f;
            bool isDeadTree = (isMireZone && rng.NextDouble() < 0.52) || (tz <= -540f && rng.NextDouble() < 0.22);

            if (useGpuGlbForest && forestTrunksBody is not null)
            {
                float yaw = (float)rng.NextDouble() * Mathf.Tau;
                float leanX = ((float)rng.NextDouble() - 0.5f) * 0.07f;
                float leanZ = ((float)rng.NextDouble() - 0.5f) * 0.07f;
                bool isBirch = !isDeadTree && tz > -290f && ty < 9.5f && rng.NextDouble() < 0.16;
                bool isScots = !isDeadTree && !isBirch && ty < 12.2f && rng.NextDouble() < 0.20;

                float glbScale = isDeadTree
                    ? scale * 0.95f
                    : isBirch
                        ? scale * 0.96f
                        : isScots ? scale * 0.98f : scale * 0.92f;

                float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (normal.Y * normal.Y)));
                float sink = (!isDeadTree && !isBirch && !isScots)
                    ? 0.65f + (slopeSin * 2.85f * glbScale)
                    : 0.32f + (slopeSin * 1.55f * glbScale);

                Transform3D xform = new Transform3D(
                    Basis.FromEuler(new Vector3(leanX, yaw, leanZ)).Scaled(Vector3.One * glbScale),
                    new Vector3(tx, ty - sink, tz));

                if (isDeadTree)
                {
                    deadSnagXforms!.Add(xform);
                }
                else if (isBirch)
                {
                    ruskaBirchXforms!.Add(xform);
                }
                else if (isScots)
                {
                    scotsPineXforms!.Add(xform);
                }
                else
                {
                    candleSpruceXforms!.Add(xform);
                }

                forestTrunksBody.AddChild(new CollisionShape3D
                {
                    Position = new Vector3(tx, ty + 2.1f, tz),
                    Shape = new CylinderShape3D { Radius = 0.34f * scale, Height = 4.6f }
                });
            }
            else
            {
                Node3D tree = new Node3D { Position = new Vector3(tx, ty, tz) };
                natureRoot.AddChild(tree);

                if (isDeadTree)
                {
                    AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.11f * scale, BottomRadius = 0.26f * scale, Height = 5.4f * scale }, deadBarkMat,
                        new Vector3(0f, 2.7f * scale, 0f), withCollider: true);
                    AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.11f * scale, Height = 2.0f * scale }, deadBarkMat,
                        new Vector3(0.55f * scale, 3.9f * scale, 0f), new Vector3(0f, 0f, -0.78f), withCollider: false);
                    AddStaticBoxOrMesh(tree, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.10f * scale, Height = 1.8f * scale }, deadBarkMat,
                        new Vector3(-0.50f * scale, 4.4f * scale, 0.25f * scale), new Vector3(0.35f, 0f, 0.82f), withCollider: false);
                }
                else if (tz > -290f && ty < 9.5f && rng.NextDouble() < 0.16)
                {
                    BuildBirchTree(tree, scale, birchBarkMat, ruskaGoldMat, ruskaOrangeMat, rng);
                }
                else if (ty < 12.2f && rng.NextDouble() < 0.20)
                {
                    bool frostedCrown = tz < -120f || ty > 4.2f || rng.NextDouble() < 0.72;
                    BuildScotsPineTree(tree, scale, barkMat, frostedCrown ? frostedPineMat : pineMat, snowCapMat, frostedCrown, rng);
                }
                else
                {
                    bool isSnowySpruce = tz < -80f || ty > 3.5f || rng.NextDouble() < 0.85;
                    BuildCandleSpruceTree(tree, scale, barkMat, isSnowySpruce ? frostedPineMat : pineMat, snowCapMat, isSnowySpruce, rng);
                }
            }

            treesPlaced++;
        }

        // Dense Sightline-Screening Candle-Spruces wrapping lower flanks of Kuruvaara & Tunturiselkä (strictly below bare snow summits!)
        int screenPlaced = 0;
        for (int attempt = 0; attempt < ridgeAttempts && screenPlaced < ridgeTarget; attempt++)
        {
            float sx = (attempt % 2 == 0)
                ? Mathf.Lerp(-280f, 280f, (float)rng.NextDouble())
                : Mathf.Lerp(-240f, 240f, (float)rng.NextDouble());
            float sz = (attempt % 2 == 0)
                ? Mathf.Lerp(-220f, -75f, (float)rng.NextDouble())
                : Mathf.Lerp(-460f, -310f, (float)rng.NextDouble());
            if (IsInProtectedClearZone(sx, sz) || GetNearestFootpathDistance(sx, sz) < 6.5f)
            {
                continue;
            }
            Vector3 sNorm = SampleLaplandNormal(sx, sz);
            if (useGpuGlbForest && sNorm.Y < 0.80f)
            {
                continue;
            }
            float sy = SampleLaplandHeight(sx, sz);
            if (sy >= 18.5f)
            {
                continue;
            }
            float tallScale = Mathf.Lerp(1.38f, 1.98f, (float)rng.NextDouble());
            tallScale *= Mathf.Lerp(1.0f, 0.76f, SmoothStep(13.5f, 18.5f, sy));
            if (useGpuGlbForest && ridgeSpruceXforms is not null && forestTrunksBody is not null)
            {
                float glbScale = tallScale * 0.95f;
                float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (sNorm.Y * sNorm.Y)));
                float sink = 0.65f + (slopeSin * 2.85f * glbScale);
                float yaw = (float)rng.NextDouble() * Mathf.Tau;
                Basis basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * glbScale);
                ridgeSpruceXforms.Add(new Transform3D(basis, new Vector3(sx, sy - sink, sz)));
                forestTrunksBody.AddChild(new CollisionShape3D
                {
                    Position = new Vector3(sx, sy + 2.1f, sz),
                    Shape = new CylinderShape3D { Radius = 0.34f * tallScale, Height = 4.6f }
                });
            }
            else
            {
                Node3D screenTree = new Node3D { Position = new Vector3(sx, sy, sz) };
                natureRoot.AddChild(screenTree);
                BuildCandleSpruceTree(screenTree, tallScale, barkMat, sz < -90f ? frostedPineMat : pineMat, snowCapMat, sz < -90f, rng);
            }
            screenPlaced++;
        }

        if (useGpuGlbForest)
        {
            // Sub-alpine Snow-Bent Dwarf Spruces (480) framing the treeline belt below bare summits + Arctic Junipers (240) in lower valleys.
            int dwarfPlaced = 0;
            for (int attempt = 0; attempt < 5000 && dwarfPlaced < 480; attempt++)
            {
                float ux = Mathf.Lerp(-440f, 440f, (float)rng.NextDouble());
                float uz = Mathf.Lerp(-680f, 52f, (float)rng.NextDouble());
                if (IsInProtectedClearZone(ux, uz) || GetNearestFootpathDistance(ux, uz) < 4.5f)
                {
                    continue;
                }
                Vector3 uNorm = SampleLaplandNormal(ux, uz);
                if (uNorm.Y < 0.84f)
                {
                    continue;
                }
                float uy = SampleLaplandHeight(ux, uz);
                if (uy >= 20.5f)
                {
                    continue;
                }
                float s = Mathf.Lerp(0.85f, 1.45f, (float)rng.NextDouble());
                float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (uNorm.Y * uNorm.Y)));
                float sink = 0.28f + (slopeSin * 1.1f * s);
                float yaw = (float)rng.NextDouble() * Mathf.Tau;
                understorySpruceXforms!.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(ux, uy - sink, uz)));
                forestTrunksBody!.AddChild(new CollisionShape3D
                {
                    Position = new Vector3(ux, uy + 1.4f * s, uz),
                    Shape = new CylinderShape3D { Radius = 0.65f * s, Height = 2.8f * s }
                });
                dwarfPlaced++;
            }

            int juniperPlaced = 0;
            for (int attempt = 0; attempt < 2200 && juniperPlaced < 240; attempt++)
            {
                float jx = Mathf.Lerp(-440f, 440f, (float)rng.NextDouble());
                float jz = Mathf.Lerp(-660f, 52f, (float)rng.NextDouble());
                if (IsInProtectedClearZone(jx, jz) || GetNearestFootpathDistance(jx, jz) < 4.2f)
                {
                    continue;
                }
                Vector3 jNorm = SampleLaplandNormal(jx, jz);
                if (jNorm.Y < 0.82f)
                {
                    continue;
                }
                float jy = SampleLaplandHeight(jx, jz);
                if (jy >= 12.8f)
                {
                    continue;
                }
                float s = Mathf.Lerp(0.85f, 1.50f, (float)rng.NextDouble());
                float slopeSin = MathF.Sqrt(MathF.Max(0f, 1.0f - (jNorm.Y * jNorm.Y)));
                float sink = 0.16f + (slopeSin * 0.8f * s);
                float yaw = (float)rng.NextDouble() * Mathf.Tau;
                understoryJuniperXforms!.Add(new Transform3D(Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(Vector3.One * s), new Vector3(jx, jy - sink, jz)));
                juniperPlaced++;
            }

            bool isMac = OS.HasFeature("macos");
            float mainCell = 90f;
            float mainVis = isMac ? 165f : 210f;
            float birchVis = isMac ? 155f : 195f;
            float snagVis = isMac ? 140f : 175f;
            float ridgeVis = isMac ? 300f : 380f;

            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.LaplandCandleSpruce, candleSpruceXforms!, "ForestCandleSpruceBatched",
                cellSizeMeters: mainCell, visibilityRangeEnd: mainVis, visibilityRangeMargin: 28f))
            {
                ApplyForestDepthFade(batch);
                natureRoot.AddChild(batch);
            }
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.GnarledScotsPineTree, scotsPineXforms!, "ForestScotsPineBatched",
                cellSizeMeters: mainCell, visibilityRangeEnd: mainVis, visibilityRangeMargin: 28f))
            {
                ApplyForestDepthFade(batch);
                natureRoot.AddChild(batch);
            }
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.RuskaGoldenBirchTree, ruskaBirchXforms!, "ForestRuskaBirchBatched",
                cellSizeMeters: mainCell, visibilityRangeEnd: birchVis, visibilityRangeMargin: 28f))
            {
                ApplyForestDepthFade(batch);
                natureRoot.AddChild(batch);
            }
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.DeadMireSnagTree, deadSnagXforms!, "ForestDeadMireBatched",
                cellSizeMeters: mainCell, visibilityRangeEnd: snagVis, visibilityRangeMargin: 24f))
            {
                ApplyForestDepthFade(batch);
                natureRoot.AddChild(batch);
            }
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.LaplandCandleSpruce, ridgeSpruceXforms!, "ForestRidgeSpruceBatched",
                GeometryInstance3D.ShadowCastingSetting.Off,
                cellSizeMeters: 120f, visibilityRangeEnd: ridgeVis, visibilityRangeMargin: 35f))
            {
                ApplyForestDepthFade(batch);
                natureRoot.AddChild(batch);
            }
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.SnowBentDwarfSpruce, understorySpruceXforms!, "ForestUnderstoryDwarfSpruce",
                GeometryInstance3D.ShadowCastingSetting.Off,
                cellSizeMeters: 90f, visibilityRangeEnd: 115f, visibilityRangeMargin: 18f))
            {
                natureRoot.AddChild(batch);
            }
            foreach (MultiMeshInstance3D batch in GeneratedAssetLibrary.CreateBatchedMultiMeshInstances(
                GeneratedAssetLibrary.ArcticJuniperBush, understoryJuniperXforms!, "ForestUnderstoryJuniper",
                GeometryInstance3D.ShadowCastingSetting.Off,
                cellSizeMeters: 90f, visibilityRangeEnd: 105f, visibilityRangeMargin: 18f))
            {
                natureRoot.AddChild(batch);
            }
        }

        // ~95 Mossy Tree Stumps & Weathered Fallen Forest Logs across dark clearings
        int floorPropsPlaced = 0;
        for (int attempt = 0; attempt < 650 && floorPropsPlaced < 95; attempt++)
        {
            float px = Mathf.Lerp(-445f, 445f, (float)rng.NextDouble());
            float pz = Mathf.Lerp(-690f, 48f, (float)rng.NextDouble());
            if (IsInProtectedClearZone(px, pz))
            {
                continue;
            }

            float py = SampleLaplandHeight(px, pz);
            if (py >= 13.5f)
            {
                continue;
            }
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            if (floorPropsPlaced % 2 == 0)
            {
                // Mossy / snow-dusted tree stump
                float sr = Mathf.Lerp(0.28f, 0.48f, (float)rng.NextDouble());
                float sh = Mathf.Lerp(0.55f, 1.05f, (float)rng.NextDouble());
                AddStaticBoxOrMesh(natureRoot, new CylinderMesh { TopRadius = sr * 0.85f, BottomRadius = sr * 1.15f, Height = sh, RadialSegments = 9 },
                    barkMat, new Vector3(px, py + (sh * 0.45f), pz), new Vector3(0f, yaw, 0f), withCollider: true);
                AddStaticBoxOrMesh(natureRoot, new CylinderMesh { TopRadius = sr * 0.75f, BottomRadius = sr * 0.88f, Height = 0.14f, RadialSegments = 9 },
                    snowCapMat, new Vector3(px, py + sh - 0.02f, pz), withCollider: false);
            }
            else
            {
                // Fallen deadfall pine trunk resting along terrain
                float logLen = Mathf.Lerp(3.2f, 6.2f, (float)rng.NextDouble());
                AddStaticBoxOrMesh(natureRoot, new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.28f, Height = logLen, RadialSegments = 8 },
                    mossyGraniteMat, new Vector3(px, py + 0.16f, pz), new Vector3(Mathf.Pi * 0.5f, yaw, 0f), withCollider: true);
            }

            floorPropsPlaced++;
        }

        // ~280 Granite Boulders distributed across the widened Lapland expanse.
        int bouldersPlaced = 0;
        for (int attempt = 0; attempt < 1500 && bouldersPlaced < 280; attempt++)
        {
            float bz = Mathf.Lerp(-712f, 52f, (float)rng.NextDouble());
            float bx = Mathf.Lerp(-452f, 452f, (float)rng.NextDouble());

            if (IsInProtectedClearZone(bx, bz))
            {
                continue;
            }

            float by = SampleLaplandHeight(bx, bz);
            float sx = Mathf.Lerp(1.3f, 3.8f, (float)rng.NextDouble());
            float sy = Mathf.Lerp(0.95f, 2.5f, (float)rng.NextDouble());
            float sz = Mathf.Lerp(1.3f, 3.6f, (float)rng.NextDouble());
            Vector3 rot = new Vector3(
                (float)rng.NextDouble() * 0.35f,
                (float)rng.NextDouble() * Mathf.Tau,
                (float)rng.NextDouble() * 0.35f);

            // Organic faceted multi-lobed Lapland granite boulders (replacing blocky rectangular cubes!)
            Material rockMat = (bz > -380f && rng.NextDouble() < 0.45) ? mossyGraniteMat : graniteMat;
            float baseRadius = Mathf.Lerp(0.85f, 1.95f, (float)rng.NextDouble());
            float scaleX = 0.75f + sx * 0.16f;
            float scaleY = 0.58f + sy * 0.14f;
            float scaleZ = 0.75f + sz * 0.15f;
            Node3D boulder = new Node3D
            {
                Position = new Vector3(bx, by + baseRadius * 0.42f, bz),
                Rotation = rot
            };
            natureRoot.AddChild(boulder);

            MeshInstance3D mainLobe = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = baseRadius, Height = baseRadius * 1.45f, RadialSegments = 9, Rings = 5 },
                MaterialOverride = rockMat,
                Scale = new Vector3(scaleX, scaleY, scaleZ)
            };
            boulder.AddChild(mainLobe);

            MeshInstance3D sideLobe = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = baseRadius * 0.68f, Height = baseRadius * 1.05f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = rockMat,
                Position = new Vector3(baseRadius * 0.55f, -baseRadius * 0.12f, baseRadius * 0.24f),
                Scale = new Vector3(1.1f, 0.72f, 0.95f)
            };
            boulder.AddChild(sideLobe);

            // Top snow mantle resting on Lapland boulders
            MeshInstance3D snowCrown = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = baseRadius * 0.82f, Height = baseRadius * 0.55f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = snowCapMat,
                Position = new Vector3(0f, baseRadius * 0.36f, 0f),
                Scale = new Vector3(0.72f + sx * 0.14f, 0.48f, 0.72f + sz * 0.14f)
            };
            boulder.AddChild(snowCrown);

            // Upright flat-topped two-tier cylinders so heroes can jump onto and stand squarely atop every boulder.
            StaticBody3D rockBody = new StaticBody3D
            {
                Position = new Vector3(bx, by, bz),
                Rotation = new Vector3(0f, rot.Y, 0f),
                CollisionLayer = 1,
                CollisionMask = 1
            };
            float mainTopH = MathF.Max(0.55f, (baseRadius * 0.42f) + (baseRadius * 0.725f * scaleY * 0.92f));
            float mainColR = baseRadius * MathF.Max(scaleX, scaleZ) * 0.86f;
            rockBody.AddChild(new CollisionShape3D
            {
                Position = new Vector3(0f, mainTopH * 0.5f, 0f),
                Shape = new CylinderShape3D { Radius = mainColR, Height = mainTopH }
            });
            float sideTopH = MathF.Max(0.40f, (baseRadius * 0.30f) + (baseRadius * 0.38f * 0.90f));
            rockBody.AddChild(new CollisionShape3D
            {
                Position = new Vector3(baseRadius * 0.55f, sideTopH * 0.5f, baseRadius * 0.24f),
                Shape = new CylinderShape3D { Radius = baseRadius * 0.68f, Height = sideTopH }
            });
            natureRoot.AddChild(rockBody);

            bouldersPlaced++;
        }
    }

    private void BuildInstancedNordicGrass()
    {
        const int maxInstances = 16000;
        ArrayMesh tuftMesh = BuildCrossedGrassTuftMesh();

        Shader windShader = new Shader
        {
            Code = @"
shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

void vertex() {
    float sway = sin(TIME * 1.85 + NODE_POSITION_WORLD.x * 0.35 + INSTANCE_CUSTOM.a * 6.283) * 0.12;
    float gust = cos(TIME * 1.15 + NODE_POSITION_WORLD.z * 0.28 + INSTANCE_CUSTOM.a * 3.14) * 0.08;
    float tipWeight = clamp(VERTEX.y / 0.65, 0.0, 1.0);
    VERTEX.x += (sway + gust) * tipWeight * tipWeight;
    VERTEX.z += (gust - sway * 0.5) * tipWeight * tipWeight;
    COLOR.rgb *= INSTANCE_CUSTOM.rgb;
}

void fragment() {
    ALBEDO = COLOR.rgb;
    ROUGHNESS = 0.88;
    BACKLIGHT = vec3(0.06, 0.09, 0.07);
}
"
        };

        ShaderMaterial grassMaterial = new ShaderMaterial { Shader = windShader };

        MultiMesh multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = tuftMesh,
            InstanceCount = maxInstances
        };

        Random rng = new Random(2026);
        int count = 0;
        for (int attempt = 0; attempt < maxInstances * 3 && count < maxInstances; attempt++)
        {
            float gx = Mathf.Lerp(-455f, 455f, (float)rng.NextDouble());
            float gz = Mathf.Lerp(-565f, 55f, (float)rng.NextDouble());

            Vector2 p2 = new(gx, gz);
            if (p2.DistanceTo(VillageCenter) < 16.5f ||
                p2.DistanceTo(new Vector2(15.5f, -6.2f)) < 6.5f || // Forge yard
                p2.DistanceTo(new Vector2(-21.5f, -15.5f)) < 6.0f || // Elder portal
                p2.DistanceTo(new Vector2(0f, -21.5f)) < 5.5f || // Waystone
                (gx >= 4.0f && gx <= 24.0f && gz >= 15.0f && gz <= 28.0f) || // Asset Gallery
                p2.DistanceTo(KemijokiCampCenter) < 26f ||
                p2.DistanceTo(TornioCampCenter) < 26f ||
                p2.DistanceTo(PohjanmaaCampCenter) < 26f ||
                p2.DistanceTo(KemiTunturiCampCenter) < 26f ||
                p2.DistanceTo(LansikallioCampCenter) < 26f ||
                p2.DistanceTo(ItakorpiCampCenter) < 26f ||
                p2.DistanceTo(FrozenTarnCenter) < 28f ||
                p2.DistanceTo(GoldDigCenter) < 22f ||
                IsInRiverChannel(gx, gz, 13.0f) ||
                GetNearestFootpathDistance(gx, gz) < 3.4f)
            {
                continue;
            }

            float gy = SampleLaplandHeight(gx, gz);
            if (gy > 10.5f || gy < RiverWaterY + 0.35f)
            {
                continue; // Above winter snowline or inside river channel
            }

            Vector3 normal = SampleLaplandNormal(gx, gz);
            if (normal.Y < 0.84f)
            {
                continue; // Skip steep rock cliffs
            }

            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            float scaleXZ = Mathf.Lerp(0.75f, 1.38f, (float)rng.NextDouble());
            float scaleY = Mathf.Lerp(0.65f, 1.35f, (float)rng.NextDouble());

            Basis basis = Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(new Vector3(scaleXZ, scaleY, scaleXZ));
            multiMesh.SetInstanceTransform(count, new Transform3D(basis, new Vector3(gx, gy - 0.03f, gz)));

            // Dark Nordic storyboard tundra grass palette: deep boreal sedge, frost heather, muted bronze & arctic frost tips.
            float roll = (float)rng.NextDouble();
            float groveBoost = 1.0f - SmoothStep(18f, 58f, p2.DistanceTo(BirchGroveCenter));
            Color tint;
            if (roll < 0.22f + groveBoost * 0.35f)
            {
                tint = new Color(0.46f, 0.35f, 0.20f, (float)rng.NextDouble()); // Muted Ruska bronze sedge
            }
            else if (roll < 0.46f)
            {
                tint = new Color(0.32f, 0.25f, 0.27f, (float)rng.NextDouble()); // Dark Lapland heather
            }
            else
            {
                tint = new Color(0.22f, 0.30f, 0.25f, (float)rng.NextDouble()); // Deep boreal meadow sedge
            }

            Color frostRime = new Color(0.72f, 0.80f, 0.88f, tint.A);
            tint = tint.Lerp(frostRime, 0.38f + (SmoothStep(-60f, -340f, gz) * 0.48f));

            multiMesh.SetInstanceCustomData(count, tint);
            count++;
        }

        multiMesh.VisibleInstanceCount = count;

        MultiMeshInstance3D grassInstance = new MultiMeshInstance3D
        {
            Name = "InstancedNordicTundraGrass",
            Multimesh = multiMesh,
            MaterialOverride = grassMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 86.0f,
            VisibilityRangeEndMargin = 14.0f,
            VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
        };
        AddChild(grassInstance);
        _instancedGrassNode = grassInstance;
    }

    private void BuildRovakylaBatchedPathways(Node3D parent, Material stoneMat, Material timberMat)
    {
        var rng = new Random(918273);
        var stoneTransforms = new System.Collections.Generic.List<Transform3D>();
        var plankTransforms = new System.Collections.Generic.List<Transform3D>();

        void AddFlagstoneRow(Vector2 a, Vector2 b, float spacing, float widthSpread, bool includeCenter)
        {
            float dist = a.DistanceTo(b);
            Vector2 dir = (b - a).Normalized();
            Vector2 perp = new(-dir.Y, dir.X);
            int steps = Math.Max(2, Mathf.RoundToInt(dist / spacing));
            float baseYaw = MathF.Atan2(dir.X, dir.Y);

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 c = a.Lerp(b, t);
                float[] offsets = includeCenter
                    ? new[] { -widthSpread, 0f, widthSpread }
                    : new[] { -widthSpread * 0.55f, widthSpread * 0.55f };

                foreach (float off in offsets)
                {
                    if ((float)rng.NextDouble() < 0.08f)
                    {
                        continue;
                    }
                    float jFwd = ((float)rng.NextDouble() - 0.5f) * 0.34f;
                    float jSide = ((float)rng.NextDouble() - 0.5f) * 0.28f;
                    Vector2 p = c + dir * jFwd + perp * (off + jSide);
                    float y = SampleLaplandHeight(p.X, p.Y) + 0.025f;
                    Vector3 n = SampleLaplandNormal(p.X, p.Y);
                    Vector3 fwd = new(dir.X, 0f, dir.Y);
                    Vector3 right = fwd.Cross(n).Normalized();
                    fwd = n.Cross(right).Normalized();
                    float yawJitter = ((float)rng.NextDouble() - 0.5f) * 0.55f;
                    Basis rot = new Basis(right, n, fwd).Rotated(n, yawJitter + baseYaw * 0.05f);
                    float sx = 0.78f + (float)rng.NextDouble() * 0.42f;
                    float sz = 0.72f + (float)rng.NextDouble() * 0.38f;
                    stoneTransforms.Add(new Transform3D(rot.Scaled(new Vector3(sx, 1f, sz)), new Vector3(p.X, y, p.Y)));
                }
            }
        }

        // Cobblestone plaza rings around the Central Campfire (0, -6.5)
        foreach (float radius in new[] { 2.65f, 4.45f, 6.25f })
        {
            int count = Mathf.RoundToInt((Mathf.Tau * radius) / 1.25f);
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.Tau + ((float)rng.NextDouble() - 0.5f) * 0.12f;
                float fx = MathF.Cos(ang) * radius;
                float fz = -6.5f + MathF.Sin(ang) * radius;
                float fy = SampleLaplandHeight(fx, fz) + 0.025f;
                Vector3 n = SampleLaplandNormal(fx, fz);
                Basis rot = new Basis(Vector3.Right, n, Vector3.Back).Orthonormalized()
                    .Rotated(n, ang + ((float)rng.NextDouble() - 0.5f) * 0.3f);
                float sx = 0.85f + (float)rng.NextDouble() * 0.38f;
                float sz = 0.75f + (float)rng.NextDouble() * 0.34f;
                stoneTransforms.Add(new Transform3D(rot.Scaled(new Vector3(sx, 1f, sz)), new Vector3(fx, fy, fz)));
            }
        }

        // Main Granite Flagstone Avenues (North, South, East Forge, West Stash & Elder Portal)
        AddFlagstoneRow(new Vector2(0f, -6.5f), new Vector2(0f, -21.5f), 1.35f, 1.05f, includeCenter: true);
        AddFlagstoneRow(new Vector2(0f, -21.5f), new Vector2(0f, -47.0f), 1.45f, 1.00f, includeCenter: true);
        AddFlagstoneRow(new Vector2(0f, -6.5f), new Vector2(0f, 5.0f), 1.35f, 1.05f, includeCenter: true);
        AddFlagstoneRow(new Vector2(0f, 5.0f), new Vector2(0f, 30.0f), 1.45f, 0.95f, includeCenter: false);
        AddFlagstoneRow(new Vector2(0f, -6.5f), new Vector2(15.5f, -6.2f), 1.35f, 0.95f, includeCenter: true);
        AddFlagstoneRow(new Vector2(15.5f, -6.2f), new Vector2(34.0f, -4.0f), 1.50f, 0.90f, includeCenter: false);
        AddFlagstoneRow(new Vector2(0f, -6.5f), new Vector2(-8.5f, -5.5f), 1.30f, 0.95f, includeCenter: true);
        AddFlagstoneRow(new Vector2(-8.5f, -5.5f), new Vector2(-21.5f, -15.5f), 1.35f, 0.90f, includeCenter: false);
        AddFlagstoneRow(new Vector2(-8.5f, -5.5f), new Vector2(-34.0f, -4.0f), 1.50f, 0.90f, includeCenter: false);

        // Weathered Timber Boardwalk Planks leading to Village Well & Homestead Cabins
        void AddTimberWalkway(Vector2 a, Vector2 b)
        {
            float dist = a.DistanceTo(b);
            Vector2 dir = (b - a).Normalized();
            int steps = Math.Max(4, Mathf.RoundToInt(dist / 0.72f));
            float yaw = MathF.Atan2(dir.X, dir.Y);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 p = a.Lerp(b, t);
                float y = SampleLaplandHeight(p.X, p.Y) + 0.035f;
                Vector3 n = SampleLaplandNormal(p.X, p.Y);
                Basis rot = new Basis(Vector3.Right, n, Vector3.Back).Orthonormalized()
                    .Rotated(n, yaw + ((float)rng.NextDouble() - 0.5f) * 0.06f);
                float wScale = 0.92f + (float)rng.NextDouble() * 0.16f;
                plankTransforms.Add(new Transform3D(rot.Scaled(new Vector3(wScale, 1f, 1f)), new Vector3(p.X, y, p.Y)));
            }
        }

        AddTimberWalkway(new Vector2(0f, 5.0f), new Vector2(-10.5f, 13.5f));
        AddTimberWalkway(new Vector2(-10.5f, 13.5f), new Vector2(-26.5f, 16.0f));
        AddTimberWalkway(new Vector2(0f, 5.0f), new Vector2(24.5f, 14.0f));
        AddTimberWalkway(new Vector2(-8.5f, -5.5f), new Vector2(-24.5f, -18.0f));
        AddTimberWalkway(new Vector2(0f, -24.5f), new Vector2(12.2f, -26.2f));
        AddTimberWalkway(new Vector2(0f, -24.5f), new Vector2(-14.0f, -24.5f));
        AddTimberWalkway(new Vector2(-10.5f, 13.5f), new Vector2(-14.5f, 22.5f));

        if (stoneTransforms.Count > 0)
        {
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new BoxMesh { Size = new Vector3(0.88f, 0.08f, 0.74f), Material = stoneMat },
                InstanceCount = stoneTransforms.Count
            };
            for (int i = 0; i < stoneTransforms.Count; i++)
            {
                mm.SetInstanceTransform(i, stoneTransforms[i]);
            }
            parent.AddChild(new MultiMeshInstance3D
            {
                Name = "RovakylaFlagstoneWalkways",
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 135.0f,
                VisibilityRangeEndMargin = 18.0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
            });
        }

        if (plankTransforms.Count > 0)
        {
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new BoxMesh { Size = new Vector3(1.65f, 0.07f, 0.44f), Material = timberMat },
                InstanceCount = plankTransforms.Count
            };
            for (int i = 0; i < plankTransforms.Count; i++)
            {
                mm.SetInstanceTransform(i, plankTransforms[i]);
            }
            parent.AddChild(new MultiMeshInstance3D
            {
                Name = "RovakylaTimberWalkways",
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 125.0f,
                VisibilityRangeEndMargin = 16.0f,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self
            });
        }
    }

    private static ArrayMesh BuildCrossedGrassTuftMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Color rootDark = new Color(0.12f, 0.15f, 0.13f);
        Color tipBright = new Color(0.86f, 0.89f, 0.94f);

        float[] angles = { 0f, Mathf.Pi / 3f, (2f * Mathf.Pi) / 3f };
        foreach (float a in angles)
        {
            float dx = MathF.Cos(a) * 0.26f;
            float dz = MathF.Sin(a) * 0.26f;
            float topHalf = 0.055f;
            float topX = MathF.Cos(a) * topHalf;
            float topZ = MathF.Sin(a) * topHalf;
            Vector3 normal = new Vector3(-MathF.Sin(a), 0.35f, MathF.Cos(a)).Normalized();

            Vector3 bl = new(-dx, 0f, -dz);
            Vector3 br = new(dx, 0f, dz);
            Vector3 tr = new(topX, 0.62f, topZ);
            Vector3 tl = new(-topX, 0.62f, -topZ);

            st.SetNormal(normal);
            st.SetColor(rootDark); st.AddVertex(bl);
            st.SetColor(rootDark); st.AddVertex(br);
            st.SetColor(tipBright); st.AddVertex(tr);

            st.SetColor(rootDark); st.AddVertex(bl);
            st.SetColor(tipBright); st.AddVertex(tr);
            st.SetColor(tipBright); st.AddVertex(tl);
        }

        return st.Commit();
    }

    private static void BuildCandleSpruceTree(
        Node3D treeRoot,
        float scale,
        Material barkMat,
        Material foliageMat,
        Material snowCapMat,
        bool isSnowy,
        Random rng)
    {
        // Narrow, towering 6-tier Lapland Kynttiläkuusi (Candle-Spruce) matching dark Nordic storyboard silhouettes
        float heightScale = scale * Mathf.Lerp(1.18f, 1.48f, (float)rng.NextDouble());
        float leanX = ((float)rng.NextDouble() - 0.5f) * 0.06f;
        float leanZ = ((float)rng.NextDouble() - 0.5f) * 0.06f;

        AddStaticBoxOrMesh(treeRoot, new CylinderMesh { TopRadius = 0.09f * scale, BottomRadius = 0.31f * scale, Height = 7.4f * heightScale, RadialSegments = 8 },
            barkMat, new Vector3(0f, 3.7f * heightScale, 0f), new Vector3(leanX, 0f, leanZ), withCollider: true);

        (float yPos, float botR, float topR, float tierH)[] tiers =
        {
            (2.85f, 1.85f, 0.42f, 2.35f),
            (4.35f, 1.58f, 0.34f, 2.15f),
            (5.75f, 1.32f, 0.26f, 1.95f),
            (7.05f, 1.05f, 0.20f, 1.75f),
            (8.22f, 0.76f, 0.12f, 1.55f),
            (9.28f, 0.46f, 0.02f, 1.35f)
        };

        for (int i = 0; i < tiers.Length; i++)
        {
            (float y, float br, float tr, float h) = tiers[i];
            float jx = ((float)rng.NextDouble() - 0.5f) * 0.09f;
            float jz = ((float)rng.NextDouble() - 0.5f) * 0.09f;
            AddStaticBoxOrMesh(
                treeRoot,
                new CylinderMesh { TopRadius = tr * scale, BottomRadius = br * scale, Height = h * heightScale, RadialSegments = 9 },
                foliageMat,
                new Vector3(leanX * y, y * heightScale, leanZ * y),
                new Vector3(jx, (float)rng.NextDouble() * Mathf.Tau, jz),
                withCollider: false);

            if (isSnowy && i >= 2)
            {
                AddStaticBoxOrMesh(
                    treeRoot,
                    new CylinderMesh { TopRadius = tr * scale * 0.92f, BottomRadius = br * scale * 0.92f, Height = h * heightScale * 0.34f, RadialSegments = 9 },
                    snowCapMat,
                    new Vector3(leanX * y, (y + h * 0.28f) * heightScale, leanZ * y),
                    new Vector3(jx, 0f, jz),
                    withCollider: false);
            }
        }
    }

    private static void BuildScotsPineTree(
        Node3D treeRoot,
        float scale,
        Material barkMat,
        Material foliageMat,
        Material snowCapMat,
        bool isSnowy,
        Random rng)
    {
        // Gnarled sub-arctic Lapland Scots Pine (Mänty): tall bare upper trunk with broad wind-sculpted needle boughs
        float trunkH = 6.2f * scale;
        float swayX = ((float)rng.NextDouble() - 0.5f) * 0.12f;
        float swayZ = ((float)rng.NextDouble() - 0.5f) * 0.12f;
        AddStaticBoxOrMesh(treeRoot, new CylinderMesh { TopRadius = 0.16f * scale, BottomRadius = 0.30f * scale, Height = trunkH, RadialSegments = 8 },
            barkMat, new Vector3(0f, trunkH * 0.5f, 0f), new Vector3(swayX, 0f, swayZ), withCollider: true);

        Vector3[] boughs =
        {
            new(0.0f, 6.4f * scale, 0.0f),
            new(1.05f * scale, 5.55f * scale, 0.55f * scale),
            new(-1.02f * scale, 5.72f * scale, -0.48f * scale),
            new(0.25f * scale, 5.35f * scale, -0.98f * scale)
        };
        float[] radii = { 1.48f, 1.15f, 1.10f, 0.98f };

        for (int i = 0; i < boughs.Length; i++)
        {
            float r = radii[i] * scale;
            AddStaticBoxOrMesh(treeRoot, new SphereMesh { Radius = r, Height = r * 1.15f, RadialSegments = 10, Rings = 5 },
                foliageMat, boughs[i], withCollider: false);
            if (isSnowy && i < 2)
            {
                AddStaticBoxOrMesh(treeRoot, new SphereMesh { Radius = r * 0.88f, Height = r * 0.62f, RadialSegments = 9, Rings = 4 },
                    snowCapMat, boughs[i] + new Vector3(0f, r * 0.28f, 0f), withCollider: false);
            }
        }
    }

    private static void BuildBirchTree(
        Node3D treeRoot,
        float scale,
        Material whiteBarkMat,
        Material ruskaGoldMat,
        Material ruskaOrangeMat,
        Random rng)
    {
        // Slender white-barked trunk + angled secondary limbs.
        AddStaticBoxOrMesh(treeRoot, new CylinderMesh { TopRadius = 0.09f * scale, BottomRadius = 0.20f * scale, Height = 4.6f * scale }, whiteBarkMat,
            new Vector3(0f, 2.3f * scale, 0f), withCollider: true);
        AddStaticBoxOrMesh(treeRoot, new CylinderMesh { TopRadius = 0.04f * scale, BottomRadius = 0.08f * scale, Height = 1.7f * scale }, whiteBarkMat,
            new Vector3(0.45f * scale, 3.9f * scale, 0.2f * scale), new Vector3(0.25f, 0f, -0.60f), withCollider: false);
        AddStaticBoxOrMesh(treeRoot, new CylinderMesh { TopRadius = 0.04f * scale, BottomRadius = 0.08f * scale, Height = 1.6f * scale }, whiteBarkMat,
            new Vector3(-0.42f * scale, 4.1f * scale, -0.2f * scale), new Vector3(-0.22f, 0f, 0.58f), withCollider: false);

        // 4 clustered spherical golden-amber & ruska-orange autumn foliage crowns (no UFO disc!).
        Vector3[] crownOffsets =
        {
            new(0.0f, 5.25f * scale, 0.0f),
            new(0.85f * scale, 4.55f * scale, 0.38f * scale),
            new(-0.82f * scale, 4.65f * scale, -0.35f * scale),
            new(0.12f * scale, 4.35f * scale, -0.78f * scale)
        };
        float[] crownRadii = { 1.18f, 0.96f, 0.92f, 0.88f };

        for (int i = 0; i < crownOffsets.Length; i++)
        {
            Material leafMat = (i + rng.Next(2)) % 2 == 0 ? ruskaGoldMat : ruskaOrangeMat;
            float r = crownRadii[i] * scale;
            AddStaticBoxOrMesh(
                treeRoot,
                new SphereMesh { Radius = r, Height = r * 1.82f, RadialSegments = 12, Rings = 7 },
                leafMat,
                crownOffsets[i],
                withCollider: false);
        }
    }

    private void BuildGateCrucibleArena()
    {
        Node3D arenaRoot = new Node3D { Name = "GateCrucibleArena" };
        AddChild(arenaRoot);

        StandardMaterial3D stoneMat = NordicPbrLibrary.BlackRoutamuuriStone;

        const float arenaRadius = 23.5f;
        const int monolithCount = 8;
        for (int i = 0; i < monolithCount; i++)
        {
            float angle = i * (Mathf.Tau / monolithCount) + 0.38f;
            float mx = MathF.Cos(angle) * arenaRadius;
            float mz = CrucibleCenterZ + MathF.Sin(angle) * arenaRadius;
            float my = SampleLaplandHeight(mx, mz);

            if (MathF.Abs(mx) < 6.2f)
            {
                continue;
            }

            bool useObelisk = i % 2 == 0;
            if (RenderingServer.GetRenderingDevice() != null &&
                GeneratedAssetLibrary.InstantiateAsset(
                    useObelisk ? GeneratedAssetLibrary.PermafrostCrucibleObelisk : GeneratedAssetLibrary.ShatteredFrostMonolith,
                    Vector3.One * (useObelisk ? 1.32f : 1.38f),
                    $"CrucibleMonolith_{i}") is { } monolithGlb)
            {
                monolithGlb.Position = new Vector3(mx, my, mz);
                monolithGlb.Rotation = new Vector3(0f, -angle, 0f);
                arenaRoot.AddChild(monolithGlb);
                AddStaticCollider(arenaRoot, new CylinderShape3D { Radius = 1.12f, Height = 4.8f }, new Vector3(mx, my + 2.4f, mz));
            }
            else
            {
                AddStaticBoxOrMesh(arenaRoot, new BoxMesh { Size = new Vector3(1.5f, 4.6f, 1.2f) }, stoneMat,
                    new Vector3(mx, my + 2.2f, mz), new Vector3(0f, -angle, 0f), withCollider: true);
            }
        }

        // Twin Frost-Fire Gate Braziers & Permafrost Crucible Obelisks flanking Vorna's Crucible + Northern Trophy Throne
        foreach (float sideSign in new[] { -1f, 1f })
        {
            float bx = sideSign * 8.4f;
            float bz = CrucibleCenterZ + 22.8f;
            float by = SampleLaplandHeight(bx, bz);
            AddStaticBoxOrMesh(arenaRoot, new CylinderMesh { TopRadius = 0.52f, BottomRadius = 0.68f, Height = 1.35f }, stoneMat,
                new Vector3(bx, by + 0.65f, bz), withCollider: true);
            SpawnFireAndEmbersVfx(arenaRoot, new Vector3(bx, by + 1.38f, bz), scale: 1.05f, frostTint: true);

            if (RenderingServer.GetRenderingDevice() != null &&
                GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.PermafrostCrucibleObelisk, Vector3.One * 1.28f, $"CrucibleObelisk_{sideSign}") is { } obeliskGlb)
            {
                float ox = sideSign * 12.8f;
                float oz = CrucibleCenterZ + 19.8f;
                float oy = SampleLaplandHeight(ox, oz);
                obeliskGlb.Position = new Vector3(ox, oy, oz);
                obeliskGlb.Rotation = new Vector3(0f, sideSign * -0.35f, 0f);
                arenaRoot.AddChild(obeliskGlb);
                var obeliskCol = new StaticBody3D { CollisionLayer = 1, CollisionMask = 1, Position = new Vector3(ox, oy + 2.2f, oz) };
                obeliskCol.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 1.1f, Height = 4.4f } });
                arenaRoot.AddChild(obeliskCol);
            }
        }

        if (RenderingServer.GetRenderingDevice() != null &&
            GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.VornaTrophyAntlerThrone, Vector3.One * 4.05f, "VornaThroneGlb") is { } throneGlb)
        {
            float tz = CrucibleCenterZ - 18.0f;
            float ty = SampleLaplandHeight(0f, tz);
            throneGlb.Position = new Vector3(0f, ty, tz);
            arenaRoot.AddChild(throneGlb);

            // Walkable stepped stone stairs leading smoothly up onto the dais and jumpable throne seat
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(10.8f, 0.34f, 0.70f) }, new Vector3(0f, ty + 0.17f, tz + 6.00f), name: "ThroneStep1");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(10.4f, 0.34f, 0.70f) }, new Vector3(0f, ty + 0.51f, tz + 5.65f), name: "ThroneStep2");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(10.0f, 0.34f, 0.70f) }, new Vector3(0f, ty + 0.85f, tz + 5.30f), name: "ThroneStep3");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(9.6f, 0.34f, 0.70f) }, new Vector3(0f, ty + 1.19f, tz + 4.95f), name: "ThroneStep4");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(10.2f, 1.70f, 9.6f) }, new Vector3(0f, ty + 0.85f, tz), name: "ThroneDaisDeck");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(3.6f, 1.85f, 2.8f) }, new Vector3(0f, ty + 2.625f, tz + 0.20f), name: "ThroneSeatCushion");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(4.8f, 9.2f, 2.4f) }, new Vector3(0f, ty + 6.30f, tz - 2.40f), name: "ThroneBackrestWall");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(1.0f, 3.6f, 3.0f) }, new Vector3(-2.15f, ty + 3.50f, tz + 0.20f), name: "ThroneArmrestL");
            AddStaticCollider(arenaRoot, new BoxShape3D { Size = new Vector3(1.0f, 3.6f, 3.0f) }, new Vector3(2.15f, ty + 3.50f, tz + 0.20f), name: "ThroneArmrestR");

            foreach (float sideSign in new[] { -1f, 1f })
            {
                float fx = sideSign * 6.2f;
                float fz = tz + 4.2f;
                float fy = SampleLaplandHeight(fx, fz);
                if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.IronBrazierWarBeacon, Vector3.One * 1.45f, $"ThroneFireBrazier_{sideSign}") is { } brazierGlb)
                {
                    brazierGlb.Position = new Vector3(fx, fy, fz);
                    arenaRoot.AddChild(brazierGlb);
                }
                else
                {
                    AddStaticBoxOrMesh(arenaRoot, new CylinderMesh { TopRadius = 0.65f, BottomRadius = 0.85f, Height = 1.6f }, stoneMat, new Vector3(fx, fy + 0.8f, fz), withCollider: true);
                }
                AddStaticCollider(arenaRoot, new CylinderShape3D { Radius = 1.00f, Height = 2.6f }, new Vector3(fx, fy + 1.3f, fz));
                SpawnFireAndEmbersVfx(arenaRoot, new Vector3(fx, fy + 1.85f, fz), scale: 1.60f, frostTint: false);
                arenaRoot.AddChild(new OmniLight3D
                {
                    LightColor = new Color(1.0f, 0.56f, 0.22f),
                    LightEnergy = 4.2f,
                    OmniRange = 22.0f,
                    Position = new Vector3(fx, fy + 2.8f, fz)
                });
            }
        }
    }

    private void BuildVainamoSageCamp(bool hasGpu)
    {
        Node3D campRoot = new Node3D { Name = "VainamoSeitaSageCamp" };
        AddChild(campRoot);

        float fireX = 29.4f;
        float fireZ = -350.0f;
        float fireY = SampleLaplandHeight(fireX, fireZ);

        if (hasGpu && GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.IronCauldronCampfire, Vector3.One * 1.15f, "VainamoCampfireGlb") is { } fireGlb)
        {
            fireGlb.Position = new Vector3(fireX, fireY, fireZ);
            campRoot.AddChild(fireGlb);
        }
        else
        {
            AddStaticBoxOrMesh(campRoot, new CylinderMesh { TopRadius = 0.6f, BottomRadius = 0.8f, Height = 0.4f }, NordicPbrLibrary.GraniteRock, new Vector3(fireX, fireY + 0.2f, fireZ), withCollider: false);
        }
        AddStaticCollider(campRoot, new CylinderShape3D { Radius = 0.78f, Height = 1.4f }, new Vector3(fireX, fireY + 0.70f, fireZ));
        SpawnFireAndEmbersVfx(campRoot, new Vector3(fireX, fireY + 0.35f, fireZ), scale: 1.15f, frostTint: false);
        campRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.62f, 0.28f),
            LightEnergy = 3.4f,
            OmniRange = 18.0f,
            Position = new Vector3(fireX, fireY + 1.4f, fireZ)
        });

        if (hasGpu && GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.RaiderWarTentCanvas, Vector3.One * 0.95f, "VainamoShelterGlb") is { } tentGlb)
        {
            float tx = 36.2f;
            float tz = -355.6f;
            float ty = SampleLaplandHeight(tx, tz);
            tentGlb.Position = new Vector3(tx, ty, tz);
            tentGlb.Rotation = new Vector3(0f, -0.68f, 0f);
            campRoot.AddChild(tentGlb);
            AddStaticCollider(campRoot, new BoxShape3D { Size = new Vector3(3.6f, 3.0f, 3.6f) }, new Vector3(tx, ty + 1.5f, tz), new Vector3(0f, -0.68f, 0f));
        }

        if (hasGpu && GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.SeitaRunestone, Vector3.One * 1.15f, "VainamoSeitaStoneGlb") is { } stoneGlb)
        {
            float sx = 27.2f;
            float sz = -355.2f;
            float sy = SampleLaplandHeight(sx, sz);
            stoneGlb.Position = new Vector3(sx, sy, sz);
            stoneGlb.Rotation = new Vector3(0f, 0.45f, 0f);
            campRoot.AddChild(stoneGlb);
            AddStaticCollider(campRoot, new CylinderShape3D { Radius = 0.85f, Height = 3.2f }, new Vector3(sx, sy + 1.6f, sz));
            campRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.32f, 0.85f, 1.0f),
                LightEnergy = 1.6f,
                OmniRange = 10.0f,
                Position = new Vector3(sx, sy + 1.8f, sz)
            });
        }

        if (hasGpu && GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.NordicFeastTableBench, Vector3.One * 0.90f, "VainamoBenchGlb") is { } benchGlb)
        {
            float bx = 35.2f;
            float bz = -349.0f;
            float by = SampleLaplandHeight(bx, bz);
            benchGlb.Position = new Vector3(bx, by, bz);
            benchGlb.Rotation = new Vector3(0f, -0.52f, 0f);
            campRoot.AddChild(benchGlb);
            AddStaticCollider(campRoot, new BoxShape3D { Size = new Vector3(2.15f, 1.0f, 3.0f) }, new Vector3(bx, by + 0.50f, bz), new Vector3(0f, -0.52f, 0f));
        }

        if (hasGpu && GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.StackedFirewoodShelter, Vector3.One * 0.85f, "VainamoFirewoodGlb") is { } woodGlb)
        {
            float wx = 26.5f;
            float wz = -350.2f;
            float wy = SampleLaplandHeight(wx, wz);
            woodGlb.Position = new Vector3(wx, wy, wz);
            woodGlb.Rotation = new Vector3(0f, 0.95f, 0f);
            campRoot.AddChild(woodGlb);
            AddStaticCollider(campRoot, new BoxShape3D { Size = new Vector3(1.55f, 1.35f, 1.50f) }, new Vector3(wx, wy + 0.68f, wz), new Vector3(0f, 0.95f, 0f));
        }

        if (hasGpu && GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.HangingIronLanternPost, Vector3.One * 1.0f, "VainamoLanternPostGlb") is { } lanternGlb)
        {
            float lx = 30.8f;
            float lz = -346.4f;
            float ly = SampleLaplandHeight(lx, lz);
            lanternGlb.Position = new Vector3(lx, ly, lz);
            campRoot.AddChild(lanternGlb);
            AddStaticCollider(campRoot, new CylinderShape3D { Radius = 0.22f, Height = 2.7f }, new Vector3(lx, ly + 1.35f, lz));
            campRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(1.0f, 0.68f, 0.30f),
                LightEnergy = 2.4f,
                OmniRange = 14.0f,
                Position = new Vector3(lx, ly + 2.4f, lz)
            });
        }
    }

    private void CacheLightingNodes()
    {
        Node? parent = GetParent();
        if (parent is null)
        {
            return;
        }

        _celestialLight = parent.GetNodeOrNull<DirectionalLight3D>("DirectionalLight3D");
        if (parent.GetNodeOrNull<WorldEnvironment>("WorldEnvironment") is { Environment: { } env })
        {
            _worldEnvironment = env;
        }
    }

    private void UpgradeLaplandAuroraSky()
    {
        CacheLightingNodes();
        if (RenderingServer.GetRenderingDevice() is null || _worldEnvironment is not { } env)
        {
            return;
        }

        Shader skyShader = new Shader
        {
            Code = @"
shader_type sky;

uniform vec3 sky_zenith_color = vec3(0.09, 0.24, 0.54);
uniform vec3 sky_mid_color = vec3(0.24, 0.44, 0.72);
uniform vec3 sky_horizon_color = vec3(0.56, 0.65, 0.76);
uniform vec3 sky_ground_color = vec3(0.18, 0.22, 0.27);
uniform vec3 sun_dir = vec3(0.38, 0.42, 0.82);
uniform vec3 sun_color = vec3(1.0, 0.88, 0.66);
uniform float sun_visibility = 1.0;
uniform vec3 moon_dir = vec3(-0.34, 0.50, -0.80);
uniform float moon_visibility = 0.0;
uniform float star_visibility = 0.0;
uniform float aurora_strength = 0.28;
uniform vec3 cloud_tint = vec3(0.86, 0.88, 0.92);

float hash21(vec2 p) {
    p = fract(p * vec2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return fract(p.x * p.y);
}

float value_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

vec3 sample_aurora_curtains(vec3 dir, float t) {
    if (dir.y <= 0.015) {
        return vec3(0.0);
    }

    vec3 accum = vec3(0.0);
    float denom = max(dir.y, 0.085);

    for (int i = 0; i < 16; i++) {
        float s = float(i) / 15.0;
        float alt = 1.05 + s * 1.65;
        vec2 p = dir.xz * (alt / denom);

        vec2 q = p * 0.42;
        float warp = (value_noise(q * 1.45 + vec2(t * 0.055, -t * 0.035)) - 0.5) * 0.46;
        float fold1 = q.y + 0.52 + sin(q.x * 1.35 + t * 0.20) * 0.54 + sin(q.x * 2.85 - t * 0.14) * 0.22 + warp;
        float fold2 = q.y - 0.36 + cos(q.x * 1.12 - t * 0.17 + 1.4) * 0.62 + sin(q.x * 2.35 + t * 0.13) * 0.24 - warp * 0.85;
        float fold3 = q.y + 1.38 + sin(q.x * 0.92 + t * 0.12 - 0.8) * 0.58 + warp * 0.65;

        float sheet = exp(-abs(fold1) * 5.2) + exp(-abs(fold2) * 4.6) * 0.86 + exp(-abs(fold3) * 4.2) * 0.62;

        float rayA = value_noise(vec2(p.x * 6.8 + sin(p.y * 2.1) * 0.75 + t * 0.16, p.y * 2.3 - t * 0.08));
        float rayB = value_noise(vec2(p.x * 15.5 - t * 0.24, p.y * 4.6 + t * 0.11));
        float striations = mix(0.28, 1.30, pow(max(rayA, 0.0001), 1.55) * 0.64 + pow(max(rayB, 0.0001), 2.2) * 0.56);

        float bottomEdge = smoothstep(0.0, 0.11, s) * exp(-s * 2.25);
        float dSkirt = (s - 0.085) / 0.07;
        float skirtHighlight = exp(-(dSkirt * dSkirt)) * 0.68;
        float sliceWeight = (bottomEdge + skirtHighlight) / 16.0;

        vec3 limeSkirt = vec3(0.56, 0.98, 0.42);
        vec3 emeraldLow = vec3(0.20, 0.90, 0.54);
        vec3 mintMid = vec3(0.38, 0.88, 0.68);
        vec3 orchidHigh = vec3(0.64, 0.16, 0.56);
        vec3 violetCrown = vec3(0.32, 0.08, 0.44);

        vec3 lowCol = mix(limeSkirt, emeraldLow, smoothstep(0.04, 0.24, s));
        vec3 midCol = mix(lowCol, mintMid, smoothstep(0.22, 0.52, s));
        vec3 upperCol = mix(orchidHigh, violetCrown, smoothstep(0.58, 1.0, s));
        vec3 curtainCol = mix(midCol, upperCol, smoothstep(0.46, 0.86, s));

        vec3 pocketGlow = vec3(0.30, 0.06, 0.28) * smoothstep(0.28, 0.82, s) * 0.22 * exp(-min(abs(fold1), abs(fold2)) * 1.4);
        accum += ((curtainCol * sheet * striations) + pocketGlow) * sliceWeight * 4.6;
    }

    float horizonFade = smoothstep(0.025, 0.14, dir.y);
    float domeBias = mix(0.50, 1.20, (1.0 - smoothstep(-0.45, 0.68, dir.z)));
    return accum * horizonFade * domeBias;
}

void sky() {
    vec3 dir = normalize(EYEDIR);
    float up = clamp(dir.y, -1.0, 1.0);

    vec3 col;
    if (up >= 0.0) {
        float t1 = pow(max(1.0 - up, 0.0001), 3.0);
        col = mix(mix(sky_zenith_color, sky_mid_color, (1.0 - smoothstep(0.16, 0.68, up))), sky_horizon_color, t1);

        // Warm sunset / dawn glow around the solar azimuth near the horizon
        if (sun_visibility > 0.01) {
            float sunHoriz = max(0.0, dot(normalize(vec3(dir.x, 0.0, dir.z) + vec3(0.0001)), normalize(vec3(sun_dir.x, 0.0, sun_dir.z) + vec3(0.0001))));
            float glowBand = pow(max(sunHoriz, 0.0001), 3.0) * exp(-up * 4.2) * sun_visibility;
            col += sun_color * glowBand * 0.28;
        }
    } else {
        col = mix(sky_horizon_color, sky_ground_color, (1.0 - smoothstep(-0.30, 0.0, up)));
    }

    // Radiance/reflection cubemap pass stays smooth and free of animated noise/stars so static lighting never flickers
    if (!AT_CUBEMAP_PASS && up >= 0.0) {
        // Faint Milky Way & dual-layer crisp twinkling Polar night stars
        if (star_visibility > 0.01 && up > 0.04) {
            float starFade = star_visibility * smoothstep(0.04, 0.26, up);
            float bandDist = abs((dir.x * 0.72 + dir.z * 0.45) - 0.12);
            float milkyWay = exp(-bandDist * 4.6) * value_noise(dir.xz * 3.8 + 7.2) * smoothstep(0.10, 0.55, up);
            col += vec3(0.11, 0.08, 0.18) * milkyWay * 0.42 * starFade;

            vec2 starUvFine = dir.xz / (up + 0.36) * 235.0;
            vec2 fineCell = floor(starUvFine);
            vec2 fineFrac = fract(starUvFine) - 0.5;
            float rndFine = hash21(fineCell + vec2(17.3, 9.1));
            if (rndFine > 0.962) {
                float twinkleF = 0.85 + 0.15 * sin(TIME * 1.1 + rndFine * 71.3);
                float sparkF = (1.0 - smoothstep(0.04, 0.24, length(fineFrac))) * twinkleF;
                vec3 fineTint = mix(vec3(0.72, 0.84, 1.0), vec3(1.0, 0.90, 0.86), fract(rndFine * 41.9));
                col += fineTint * sparkF * starFade * 0.38;
            }

            vec2 starUv = dir.xz / (up + 0.38) * 145.0;
            vec2 starCell = floor(starUv);
            vec2 starFrac = fract(starUv) - 0.5;
            float rnd = hash21(starCell);
            if (rnd > 0.970) {
                float dist = length(starFrac);
                float twinkle = 0.86 + 0.14 * sin(TIME * 0.9 + rnd * 62.8);
                float spark = (1.0 - smoothstep(0.04, 0.26, dist)) * twinkle;
                vec3 starTint = mix(vec3(0.78, 0.88, 1.0), vec3(1.0, 0.94, 0.84), fract(rnd * 31.7));
                col += starTint * spark * starFade * 0.68;
            }
        }

        // Soft drifting boreal cirrus clouds
        vec2 cloudUv = (dir.xz / max(0.14, up + 0.12)) * 1.35 + vec2(TIME * 0.007, -TIME * 0.0035);
        float cNoise = value_noise(cloudUv) * 0.65 + value_noise(cloudUv * 2.3 + 4.1) * 0.35;
        float cloudMask = smoothstep(0.54, 0.84, cNoise) * smoothstep(0.04, 0.28, up) * 0.30;
        col = mix(col, cloud_tint, cloudMask);

        // Layered Volumetric Aurora Borealis (Revontulet) curtains with luminous lime-emerald skirts & violet upper rays
        if (aurora_strength > 0.01) {
            col += sample_aurora_curtains(dir, TIME) * aurora_strength;
        }

        // Low-angle Nordic Sun disc & soft corona
        if (sun_visibility > 0.01) {
            float sunDot = clamp(dot(dir, normalize(sun_dir)), 0.0, 1.0);
            float sunDisc = smoothstep(0.9982, 0.9994, sunDot);
            col = mix(col, sun_color * 1.18, sunDisc * sun_visibility);
            col += sun_color * pow(max(sunDot, 0.0001), 90.0) * 0.36 * sun_visibility;
            col += sun_color * pow(max(sunDot, 0.0001), 10.0) * 0.12 * sun_visibility;
        }

        // Full Silver Polar Moon disc with subtle lunar maria shading & frosty halo
        if (moon_visibility > 0.01) {
            vec3 mDir = normalize(moon_dir);
            float moonDot = clamp(dot(dir, mDir), 0.0, 1.0);
            float moonDisc = smoothstep(0.9984, 0.99925, moonDot);
            if (moonDisc > 0.001) {
                vec3 rightAxis = normalize(cross(vec3(0.0, 1.0, 0.0), mDir));
                vec3 upAxis = cross(mDir, rightAxis);
                vec2 moonLocal = vec2(dot(dir, rightAxis), dot(dir, upAxis)) * 34.0;
                float maria = value_noise(moonLocal * 2.4 + vec2(3.7, 8.1)) * 0.34;
                vec3 moonSurface = mix(vec3(0.90, 0.95, 1.0), vec3(0.62, 0.70, 0.82), maria);
                col = mix(col, moonSurface * 1.10, moonDisc * moon_visibility);
            }
            col += vec3(0.56, 0.72, 0.96) * pow(max(moonDot, 0.0001), 72.0) * 0.28 * moon_visibility;
            col += vec3(0.36, 0.52, 0.82) * pow(max(moonDot, 0.0001), 14.0) * 0.09 * moon_visibility;
        }
    }

    if (any(isnan(col)) || any(isinf(col))) {
        col = sky_horizon_color;
    }
    COLOR = clamp(col, vec3(0.0), vec3(1.35));
}
"
        };

        _skyShaderMaterial = new ShaderMaterial { Shader = skyShader };
        env.Sky ??= new Sky();
        env.Sky.SkyMaterial = _skyShaderMaterial;
        env.Sky.ProcessMode = Sky.ProcessModeEnum.Quality;
        env.Sky.RadianceSize = Sky.RadianceSizeEnum.Size256;
        _lastAppliedDayNightPhase = -1f;
    }

    private void UpdateCelestialLighting(float dt)
    {
        if (LightingMode == LaplandLightingMode.AutoCycle && dt > 0f)
        {
            _dayNightPhase = (_dayNightPhase + (dt / FullDayCycleDurationSeconds)) % 1.0f;
            if (_dayNightPhase < 0f)
            {
                _dayNightPhase += 1.0f;
            }
        }

        bool inRift = ChallengeDungeonService.IsPlayerInsideDungeon;
        float mist = UsvaMistIntensity;
        if (MathF.Abs(_dayNightPhase - _lastAppliedDayNightPhase) < 0.00005f
            && MathF.Abs(mist - _lastAppliedMist) < 0.0005f
            && inRift == _lastAppliedInRift
            && ActiveDetailPreset == _lastAppliedDetailPreset)
        {
            return;
        }

        _lastAppliedDayNightPhase = _dayNightPhase;
        _lastAppliedMist = mist;
        _lastAppliedInRift = inRift;
        _lastAppliedDetailPreset = ActiveDetailPreset;

        if (_distantHorizonVistaRoot is not null && IsInstanceValid(_distantHorizonVistaRoot))
        {
            _distantHorizonVistaRoot.Visible = !inRift;
        }

        // Convert phase [0..1) into solar elevation & azimuth:
        // phase 0.25 = Midday Nordic Sun (elev ~ +28 deg), phase 0.45 = Ruska Sunset, phase 0.72 = Moonlit Midnight
        float angle = (_dayNightPhase - 0.25f) * Mathf.Tau;
        float sunElevSin = MathF.Cos(angle); // +1 at 0.25 (day), 0 at 0.50 (dusk) & 0.00 (dawn), -1 at 0.75 (midnight)
        float sunAzimuth = 0.55f + MathF.Sin(angle) * 0.85f;

        float sunPitchRad = Mathf.Lerp(Mathf.DegToRad(-8f), Mathf.DegToRad(31f), Mathf.Clamp((sunElevSin + 0.25f) / 1.25f, 0f, 1f));
        Vector3 sunDir = new Vector3(
            MathF.Cos(sunPitchRad) * MathF.Sin(sunAzimuth),
            MathF.Sin(sunPitchRad),
            MathF.Cos(sunPitchRad) * MathF.Cos(sunAzimuth)).Normalized();

        // Moon sits high in the opposite northern-western Lapland sky during polar night
        float moonAzimuth = -0.48f + MathF.Cos(angle) * 0.28f;
        float moonPitchRad = Mathf.DegToRad(36f);
        Vector3 moonDir = new Vector3(
            MathF.Cos(moonPitchRad) * MathF.Sin(moonAzimuth),
            MathF.Sin(moonPitchRad),
            -MathF.Cos(moonPitchRad) * MathF.Cos(moonAzimuth)).Normalized();

        float dayWeight = SmoothStep(0.12f, 0.55f, sunElevSin);
        float nightWeight = SmoothStep(0.05f, -0.38f, sunElevSin);
        float duskDawnWeight = Mathf.Clamp(1.0f - dayWeight - nightWeight, 0f, 1f);

        // Palette keyframes: Cold Overcast Day -> Misty Nordic Twilight Dusk -> Moonlit Aurora Night
        Color zenith = new Color(0.055f, 0.135f, 0.30f) * dayWeight
                     + new Color(0.038f, 0.068f, 0.165f) * duskDawnWeight
                     + new Color(0.008f, 0.012f, 0.036f) * nightWeight;

        Color midSky = new Color(0.14f, 0.25f, 0.42f) * dayWeight
                     + new Color(0.14f, 0.14f, 0.26f) * duskDawnWeight
                     + new Color(0.024f, 0.040f, 0.082f) * nightWeight;

        Color horizon = new Color(0.27f, 0.34f, 0.44f) * dayWeight
                      + new Color(0.38f, 0.26f, 0.28f) * duskDawnWeight
                      + new Color(0.145f, 0.095f, 0.125f) * nightWeight;

        Color groundCol = new Color(0.12f, 0.15f, 0.20f) * dayWeight
                        + new Color(0.10f, 0.10f, 0.14f) * duskDawnWeight
                        + new Color(0.03f, 0.045f, 0.08f) * nightWeight;

        Color sunTint = new Color(0.90f, 0.85f, 0.78f).Lerp(new Color(0.88f, 0.52f, 0.30f), duskDawnWeight);
        Color cloudTint = new Color(0.45f, 0.50f, 0.58f) * dayWeight
                        + new Color(0.42f, 0.34f, 0.38f) * duskDawnWeight
                        + new Color(0.09f, 0.14f, 0.24f) * nightWeight;

        float sunVis = SmoothStep(-0.14f, 0.18f, sunElevSin);
        float moonVis = SmoothStep(0.02f, -0.32f, sunElevSin);
        float starVis = SmoothStep(-0.04f, -0.42f, sunElevSin);
        float auroraStr = (0.04f * dayWeight) + (0.62f * duskDawnWeight) + (1.38f * nightWeight);

        if (_skyShaderMaterial is not null)
        {
            _skyShaderMaterial.SetShaderParameter("sky_zenith_color", new Vector3(zenith.R, zenith.G, zenith.B));
            _skyShaderMaterial.SetShaderParameter("sky_mid_color", new Vector3(midSky.R, midSky.G, midSky.B));
            _skyShaderMaterial.SetShaderParameter("sky_horizon_color", new Vector3(horizon.R, horizon.G, horizon.B));
            _skyShaderMaterial.SetShaderParameter("sky_ground_color", new Vector3(groundCol.R, groundCol.G, groundCol.B));
            _skyShaderMaterial.SetShaderParameter("sun_dir", sunDir);
            _skyShaderMaterial.SetShaderParameter("sun_color", new Vector3(sunTint.R, sunTint.G, sunTint.B));
            _skyShaderMaterial.SetShaderParameter("sun_visibility", sunVis);
            _skyShaderMaterial.SetShaderParameter("moon_dir", moonDir);
            _skyShaderMaterial.SetShaderParameter("moon_visibility", moonVis);
            _skyShaderMaterial.SetShaderParameter("star_visibility", starVis);
            _skyShaderMaterial.SetShaderParameter("aurora_strength", auroraStr);
            _skyShaderMaterial.SetShaderParameter("cloud_tint", new Vector3(cloudTint.R, cloudTint.G, cloudTint.B));
        }

        if (_celestialLight is not null && IsInstanceValid(_celestialLight))
        {
            // Smoothly hand off directional shadow casting between the Sun (Day/Dusk) and Silver Moon (Polar Night)
            bool useMoonLight = nightWeight > 0.52f;
            Vector3 activeCelestialDir = useMoonLight
                ? moonDir
                : new Vector3(sunDir.X, MathF.Max(0.22f, sunDir.Y), sunDir.Z).Normalized();

            _celestialLight.GlobalBasis = Basis.LookingAt(-activeCelestialDir, Vector3.Up);

            Color dayDuskLightCol = new Color(0.88f, 0.85f, 0.80f).Lerp(new Color(0.82f, 0.58f, 0.44f), duskDawnWeight);
            Color moonLightCol = new Color(0.56f, 0.72f, 0.96f);
            _celestialLight.LightColor = dayDuskLightCol.Lerp(moonLightCol, nightWeight);

            // Dip slightly right at the sun/moon handoff (nightWeight ~ 0.52) so shadows never pop harshly
            float handoffDip = 1.0f - (0.38f * MathF.Exp(-MathF.Pow((nightWeight - 0.52f) / 0.11f, 2f)));
            float baseEnergy = (0.86f * dayWeight) + (0.92f * duskDawnWeight) + (0.58f * nightWeight);
            _celestialLight.LightEnergy = baseEnergy * handoffDip;
            _celestialLight.ShadowOpacity = Mathf.Lerp(0.68f, 0.66f, nightWeight);
        }

        if (_worldEnvironment is { } env)
        {
            env.TonemapExposure = (0.88f * dayWeight) + (0.94f * duskDawnWeight) + (0.86f * nightWeight);
            env.TonemapWhite = 6.0f;
            env.SsilEnabled = false;
            env.GlowNormalized = true;
            env.GlowHdrLuminanceCap = 2.0f;
            env.GlowIntensity = 0.42f;
            env.GlowBloom = 0.06f;
            env.GlowHdrThreshold = 1.25f;
            env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            env.AmbientLightColor = new Color(0.46f, 0.52f, 0.64f) * dayWeight
                                  + new Color(0.42f, 0.38f, 0.52f) * duskDawnWeight
                                  + new Color(0.20f, 0.29f, 0.46f) * nightWeight;
            env.AmbientLightEnergy = (0.45f * dayWeight) + (0.52f * duskDawnWeight) + (0.36f * nightWeight);

            // Depth-based atmospheric fog: crystal-clear 0..34m around the hero, rolling smoothly across distant ridges (~175..260m)
            Color fogTint = new Color(0.46f, 0.54f, 0.64f) * dayWeight
                          + new Color(0.52f, 0.44f, 0.56f) * duskDawnWeight
                          + new Color(0.18f, 0.28f, 0.44f) * nightWeight;
            env.FogEnabled = mist > 0.02f;
            env.FogMode = Godot.Environment.FogModeEnum.Depth;
            env.FogDepthBegin = inRift ? 22.0f : 34.0f;
            env.FogDepthEnd = inRift ? 145.0f : Mathf.Lerp(260.0f, 175.0f, Mathf.Clamp(mist / 1.5f, 0f, 1f));
            env.FogDepthCurve = 1.25f;
            env.FogDensity = Mathf.Clamp(((0.76f * dayWeight) + (0.84f * duskDawnWeight) + (0.88f * nightWeight)) * mist, 0f, 0.96f);
            env.FogHeight = inRift ? 2.2f : 3.0f;
            env.FogHeightDensity = ((0.035f * dayWeight) + (0.050f * duskDawnWeight) + (0.060f * nightWeight)) * mist * (inRift ? 0.5f : 1.0f);
            env.FogSkyAffect = 0.16f;
            env.FogLightColor = fogTint;
            env.FogLightEnergy = (0.68f * dayWeight) + (0.72f * duskDawnWeight) + (0.55f * nightWeight);

            Color volTint = new Color(0.46f, 0.54f, 0.66f) * dayWeight
                          + new Color(0.40f, 0.36f, 0.46f) * duskDawnWeight
                          + new Color(0.15f, 0.23f, 0.36f) * nightWeight;
            bool enableVolFog = !inRift && mist > 0.02f && ActiveDetailPreset != LaplandDetailPreset.Performance;
            env.VolumetricFogEnabled = enableVolFog;
            env.VolumetricFogDensity = ((0.0006f * dayWeight) + (0.0009f * duskDawnWeight) + (0.0012f * nightWeight)) * mist;
            env.VolumetricFogAlbedo = volTint;
            env.VolumetricFogLength = 96.0f;
            env.VolumetricFogDetailSpread = 1.6f;
            env.VolumetricFogSkyAffect = 0.0f;
            env.VolumetricFogTemporalReprojectionEnabled = false;

            if (_usvaFogVolumeMaterial is not null && IsInstanceValid(_usvaFogVolumeMaterial))
            {
                float volDensity = ((0.036f * dayWeight) + (0.048f * duskDawnWeight) + (0.054f * nightWeight)) * mist * (inRift ? 0.35f : 1.0f);
                _usvaFogVolumeMaterial.SetShaderParameter("mist_density", volDensity);
                _usvaFogVolumeMaterial.SetShaderParameter("mist_albedo", new Vector3(fogTint.R, fogTint.G, fogTint.B));
                _usvaFogVolumeMaterial.SetShaderParameter("mist_emission", new Vector3(volTint.R * 0.08f, volTint.G * 0.10f, volTint.B * 0.14f));
            }

            env.AdjustmentEnabled = true;
            env.AdjustmentContrast = 1.06f;
            env.AdjustmentSaturation = 0.95f;
        }
    }

    private void BuildLaplandUsvaFogVolumes()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        Shader fogShader = new Shader
        {
            Code = @"
shader_type fog;

uniform float mist_density = 0.045;
uniform vec3 mist_albedo = vec3(0.55, 0.65, 0.78);
uniform vec3 mist_emission = vec3(0.02, 0.04, 0.07);
uniform float drift_speed = 0.14;

void fog() {
    float edge_x = smoothstep(0.0, 0.18, UVW.x) * (1.0 - smoothstep(0.82, 1.0, UVW.x));
    float edge_z = smoothstep(0.0, 0.18, UVW.z) * (1.0 - smoothstep(0.82, 1.0, UVW.z));
    float edge_y = smoothstep(0.0, 0.12, UVW.y) * pow(1.0 - smoothstep(0.28, 1.0, UVW.y), 1.4);

    vec2 p = WORLD_POSITION.xz * 0.055;
    float n1 = sin(p.x + TIME * drift_speed + cos(p.y * 0.85 - TIME * drift_speed * 0.6));
    float n2 = cos(p.y * 1.35 - TIME * drift_speed * 0.75 + sin(p.x * 1.1 + TIME * drift_speed * 0.45));
    float wisps = clamp(0.45 + 0.32 * n1 + 0.23 * n2, 0.08, 1.0);

    DENSITY = mist_density * edge_x * edge_z * edge_y * wisps;
    ALBEDO = mist_albedo;
    EMISSION = mist_emission;
}
"
        };

        _usvaFogVolumeMaterial = new ShaderMaterial { Shader = fogShader };
        Node3D usvaRoot = new Node3D { Name = "LaplandUsvaGroundMist" };
        AddChild(usvaRoot);

        (string name, float cx, float cz, float yOffset, Vector3 size)[] mistBasins =
        {
            ("Usva_MustanevaMire", -95f, -455f, 1.6f, new Vector3(185f, 5.2f, 185f)),
            ("Usva_KultajokiWest", -125f, -205f, 1.4f, new Vector3(220f, 4.6f, 115f)),
            ("Usva_KultajokiEast", 125f, -215f, 1.4f, new Vector3(220f, 4.6f, 115f)),
            ("Usva_InarinlampiTarn", -135f, -110f, 1.5f, new Vector3(130f, 4.6f, 130f)),
            ("Usva_NorthMeadow", 0f, -88f, 1.3f, new Vector3(170f, 4.2f, 95f)),
            ("Usva_RoutamuuriFoothills", 0f, -610f, 1.8f, new Vector3(250f, 5.5f, 145f))
        };

        foreach ((string name, float cx, float cz, float yOffset, Vector3 size) in mistBasins)
        {
            float groundY = SampleLaplandHeight(cx, cz);
            usvaRoot.AddChild(new FogVolume
            {
                Name = name,
                Position = new Vector3(cx, groundY + yOffset, cz),
                Size = size,
                Shape = RenderingServer.FogVolumeShape.Box,
                Material = _usvaFogVolumeMaterial
            });
        }
    }

    /// <summary>
    /// Builds a 360-degree non-playable panoramic horizon skirt of snow-mantled Lapland Tunturi fells,
    /// distant mountain ranges, and outer foothill pine forests so looking beyond the playable frontier
    /// shows vast Nordic lands instead of an empty or flat plane.
    /// </summary>
    private void BuildDistantLaplandHorizonVista()
    {
        Node3D vistaRoot = new Node3D { Name = "DistantLaplandHorizonVista" };
        _distantHorizonVistaRoot = vistaRoot;
        AddChild(vistaRoot);

        // Stitch directly just inside the widened Terrain3D outer perimeter (X in [-512..512], Z in [-768..256])
        const float boxMinX = -509.5f;
        const float boxMaxX = 509.5f;
        const float boxMinZ = -765.5f;
        const float boxMaxZ = 253.5f;
        Vector2 center = new(0f, -256f);

        float[] ringOffsets =
        {
            0f, 26f, 65f, 125f, 205f, 305f, 430f, 580f, 760f, 980f, 1240f, 1550f, 1920f, 2350f
        };
        const int azSteps = 128;
        int ringCount = ringOffsets.Length;
        int vertCols = azSteps + 1;
        int vertCount = ringCount * vertCols;

        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        Color[] colors = new Color[vertCount];

        for (int a = 0; a <= azSteps; a++)
        {
            float theta = (a % azSteps) * (Mathf.Tau / azSteps);
            Vector2 dir = new(MathF.Cos(theta), MathF.Sin(theta));
            Vector2 borderPt = RayExitTerrainBox(center, dir, boxMinX, boxMaxX, boxMinZ, boxMaxZ);
            float borderY = SampleLaplandHeight(borderPt.X, borderPt.Y) - 0.32f;

            for (int r = 0; r < ringCount; r++)
            {
                float outDist = ringOffsets[r];
                Vector2 wp = borderPt + (dir * outDist);
                float h = SampleDistantHorizonHeight(wp.X, wp.Y, outDist, borderY);
                int idx = (r * vertCols) + a;
                vertices[idx] = new Vector3(wp.X, h, wp.Y);
            }
        }

        // Compute smooth finite-difference normals & alpine snow/rock/forest vertex shading
        for (int r = 0; r < ringCount; r++)
        {
            int rPrev = Math.Max(0, r - 1);
            int rNext = Math.Min(ringCount - 1, r + 1);
            float outDist = ringOffsets[r];

            for (int a = 0; a <= azSteps; a++)
            {
                int aWrapped = a % azSteps;
                int aPrev = (aWrapped - 1 + azSteps) % azSteps;
                int aNext = (aWrapped + 1) % azSteps;

                int idx = (r * vertCols) + a;
                Vector3 pos = vertices[idx];
                Vector3 dRadial = vertices[(rNext * vertCols) + aWrapped] - vertices[(rPrev * vertCols) + aWrapped];
                Vector3 dAngular = vertices[(r * vertCols) + aNext] - vertices[(r * vertCols) + aPrev];
                Vector3 n = dAngular.Cross(dRadial).Normalized();
                if (n.Y < 0f)
                {
                    n = -n;
                }
                if (n.LengthSquared() < 0.01f)
                {
                    n = Vector3.Up;
                }
                normals[idx] = n;

                float slope = 1.0f - n.Y;
                float northness = SmoothStep(180f, -650f, pos.Z);
                float snowLine = Mathf.Lerp(9.0f, 2.5f, northness);
                float drift = MathF.Sin(pos.X * 0.012f + 0.6f) * MathF.Cos(pos.Z * 0.011f - 0.4f) * 4.5f;
                float snowMask = SmoothStep(snowLine - 6f, snowLine + 14f, pos.Y + drift);

                Color borealBase = new Color(0.16f, 0.22f, 0.21f).Lerp(new Color(0.28f, 0.24f, 0.21f),
                    0.45f * (0.5f + 0.5f * MathF.Sin(pos.X * 0.009f - pos.Z * 0.008f)));
                Color slateRock = new Color(0.22f, 0.26f, 0.34f);
                Color tunturiSnow = new Color(0.86f, 0.91f, 0.98f);

                Color c = borealBase.Lerp(tunturiSnow, MathF.Max(MathF.Max(snowMask, 0.50f), northness * 0.88f));
                float cragMask = SmoothStep(0.18f, 0.46f, slope);
                c = c.Lerp(slateRock, cragMask * 0.42f);

                // Cold Nordic misty aerial perspective beyond 750m
                float haze = SmoothStep(750f, 2300f, outDist) * 0.46f;
                c = c.Lerp(new Color(0.14f, 0.20f, 0.32f), haze);
                colors[idx] = c;
            }
        }

        int[] indices = new int[(ringCount - 1) * azSteps * 6];
        int ptr = 0;
        for (int r = 0; r < ringCount - 1; r++)
        {
            for (int a = 0; a < azSteps; a++)
            {
                int i0 = (r * vertCols) + a;
                int i1 = i0 + 1;
                int i2 = ((r + 1) * vertCols) + a;
                int i3 = i2 + 1;

                // Ensure upward-facing counter-clockwise winding
                indices[ptr++] = i0;
                indices[ptr++] = i2;
                indices[ptr++] = i1;

                indices[ptr++] = i1;
                indices[ptr++] = i2;
                indices[ptr++] = i3;
            }
        }

        Godot.Collections.Array arrays = new();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        ArrayMesh vistaMesh = new ArrayMesh();
        vistaMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        var vistaMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.88f,
            Metallic = 0.0f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };

        vistaRoot.AddChild(new MeshInstance3D
        {
            Name = "DistantLaplandFellsMesh",
            Mesh = vistaMesh,
            MaterialOverride = vistaMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        // Outer foothill boreal spruce forest ring (instanced in 1 draw call, zero colliders!)
        const int outerTrees = 850;
        ArrayMesh distantSpruceMesh = BuildDistantHorizonSpruceMesh();
        MultiMesh treeMm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = distantSpruceMesh,
            InstanceCount = outerTrees
        };

        Random rng = new Random(8411);
        int placed = 0;
        for (int attempt = 0; attempt < outerTrees * 3 && placed < outerTrees; attempt++)
        {
            float theta = (float)rng.NextDouble() * Mathf.Tau;
            Vector2 dir = new(MathF.Cos(theta), MathF.Sin(theta));
            Vector2 borderPt = RayExitTerrainBox(center, dir, boxMinX, boxMaxX, boxMinZ, boxMaxZ);
            float outDist = Mathf.Lerp(10f, 340f, (float)rng.NextDouble());
            Vector2 wp = borderPt + (dir * outDist);
            float borderY = SampleLaplandHeight(borderPt.X, borderPt.Y) - 0.32f;
            float wy = SampleDistantHorizonHeight(wp.X, wp.Y, outDist, borderY);
            if (wy > 34f)
            {
                continue; // Above alpine tunturi snowline
            }

            float sc = Mathf.Lerp(1.1f, 2.2f, (float)rng.NextDouble());
            float yaw = (float)rng.NextDouble() * Mathf.Tau;
            Basis b = Basis.FromEuler(new Vector3(0f, yaw, 0f)).Scaled(new Vector3(sc, sc * 1.12f, sc));
            treeMm.SetInstanceTransform(placed, new Transform3D(b, new Vector3(wp.X, wy - 0.25f, wp.Y)));
            placed++;
        }
        treeMm.VisibleInstanceCount = placed;

        vistaRoot.AddChild(new MultiMeshInstance3D
        {
            Name = "DistantHorizonSpruceRing",
            Multimesh = treeMm,
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                Roughness = 0.88f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static Vector2 RayExitTerrainBox(
        Vector2 origin,
        Vector2 dir,
        float minX,
        float maxX,
        float minZ,
        float maxZ)
    {
        float tx = float.MaxValue;
        if (MathF.Abs(dir.X) > 0.0001f)
        {
            tx = dir.X > 0f ? (maxX - origin.X) / dir.X : (minX - origin.X) / dir.X;
        }

        float tz = float.MaxValue;
        if (MathF.Abs(dir.Y) > 0.0001f)
        {
            tz = dir.Y > 0f ? (maxZ - origin.Y) / dir.Y : (minZ - origin.Y) / dir.Y;
        }

        float t = MathF.Min(tx, tz);
        return origin + (dir * t);
    }

    private static float SampleDistantHorizonHeight(float x, float z, float outDist, float borderY)
    {
        if (outDist <= 0.01f)
        {
            return borderY;
        }

        // Smooth blend from exact playable border height out into grand Lapland Tunturi mountain silhouettes
        float blend = SmoothStep(0f, 165f, outDist);
        float nearFoothill =
            MathF.Sin(x * 0.0095f + 0.5f) * MathF.Cos(z * 0.0088f - 0.3f) * 14.0f +
            MathF.Sin((x + z) * 0.0055f) * 11.0f;

        // Broad rounded Finnish Tunturi domes & distant mountain ridges
        float ridge1 = MathF.Abs(MathF.Sin(x * 0.0032f + MathF.Cos(z * 0.0026f) * 1.4f));
        float ridge2 = MathF.Abs(MathF.Cos(z * 0.0029f - MathF.Sin(x * 0.0024f) * 1.3f));
        float tunturiDomes = (MathF.Pow(ridge1, 1.35f) * 68f + MathF.Pow(ridge2, 1.45f) * 56f) * SmoothStep(160f, 1150f, outDist);

        // Towering Permafrost Peaks far north Beyond the Routamuuri (Z < -780)
        float northCrown = SmoothStep(-740f, -1550f, z) * SmoothStep(120f, 950f, outDist) *
            (58f + 46f * (0.5f + 0.5f * MathF.Cos(x * 0.0046f + 0.8f)));

        // Gentle glacial valley dip at mid-distance (180..420m) before the high distant fells rise
        float valleyDip = -7.5f * MathF.Exp(-MathF.Pow((outDist - 240f) / 130f, 2f));

        float distantTarget = borderY + 4.0f + nearFoothill + valleyDip + tunturiDomes + northCrown;
        return Mathf.Lerp(borderY, distantTarget, blend);
    }

    private static ArrayMesh BuildDistantHorizonSpruceMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Color darkPine = new Color(0.14f, 0.24f, 0.18f);
        Color snowTip = new Color(0.84f, 0.90f, 0.96f);

        AddConeSectionToSurfaceTool(st, 0.4f, 4.4f, 1.85f, 0.12f, darkPine, snowTip, 6);
        AddConeSectionToSurfaceTool(st, 2.8f, 6.6f, 1.35f, 0.06f, darkPine, snowTip, 6);
        return st.Commit();
    }

    private static void AddConeSectionToSurfaceTool(
        SurfaceTool st,
        float yBottom,
        float yTop,
        float rBottom,
        float rTop,
        Color bottomCol,
        Color topCol,
        int segments)
    {
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * (Mathf.Tau / segments);
            float a1 = (i + 1) * (Mathf.Tau / segments);

            Vector3 b0 = new(MathF.Cos(a0) * rBottom, yBottom, MathF.Sin(a0) * rBottom);
            Vector3 b1 = new(MathF.Cos(a1) * rBottom, yBottom, MathF.Sin(a1) * rBottom);
            Vector3 t0 = new(MathF.Cos(a0) * rTop, yTop, MathF.Sin(a0) * rTop);
            Vector3 t1 = new(MathF.Cos(a1) * rTop, yTop, MathF.Sin(a1) * rTop);

            Vector3 normal = (b1 - b0).Cross(t0 - b0).Normalized();
            if (normal.Y < 0f)
            {
                normal = -normal;
            }

            st.SetNormal(normal);
            st.SetColor(bottomCol); st.AddVertex(b0);
            st.SetColor(topCol); st.AddVertex(t0);
            st.SetColor(bottomCol); st.AddVertex(b1);

            st.SetNormal(normal);
            st.SetColor(bottomCol); st.AddVertex(b1);
            st.SetColor(topCol); st.AddVertex(t0);
            st.SetColor(topCol); st.AddVertex(t1);
        }
    }

    private static void SpawnFireAndEmbersVfx(Node3D parent, Vector3 localPos, float scale = 1.0f, bool frostTint = false)
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.EnsureInitialized();
        float visRange = scale >= 1.5f ? 190.0f : 105.0f;
        float sparkVis = scale >= 1.5f ? 175.0f : 95.0f;

        // Inner flickering 3D flame tongue (native Forward+ volumetric fire shader).
        ShaderMaterial? coreShader = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.CreateVolumetricFireMaterial(
            frostTint ? new Color(0.75f, 0.98f, 1.0f) : new Color(1.0f, 0.94f, 0.56f),
            frostTint ? new Color(0.18f, 0.72f, 1.0f, 0.92f) : new Color(1.0f, 0.34f, 0.05f, 0.94f),
            4.8f);
        if (coreShader is not null)
        {
            parent.AddChild(new MeshInstance3D
            {
                Name = "FireFlameTongue",
                Mesh = new CylinderMesh { TopRadius = 0.03f * scale, BottomRadius = 0.24f * scale, Height = 0.82f * scale, RadialSegments = 10, Rings = 5 },
                MaterialOverride = coreShader,
                Position = localPos + new Vector3(0f, 0.34f * scale, 0f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = visRange
            });
        }

        var flameMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.22f * scale,
            Direction = Vector3.Up,
            Spread = 16f,
            InitialVelocityMin = 0.85f * scale,
            InitialVelocityMax = 1.65f * scale,
            Gravity = new Vector3(0f, 1.2f * scale, 0f),
            ScaleMin = 0.65f * scale,
            ScaleMax = 1.15f * scale,
            AngularVelocityMin = -95f,
            AngularVelocityMax = 95f,
            ColorRamp = frostTint
                ? BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.FrostMistRamp
                : BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.FireFlameRamp,
            ScaleCurve = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.BurstShrinkCurve
        };

        parent.AddChild(new GpuParticles3D
        {
            Name = "FireFlamePlume",
            Position = localPos,
            Amount = 22,
            Lifetime = 0.78,
            ProcessMaterial = flameMat,
            DrawPass1 = new QuadMesh
            {
                Size = new Vector2(0.68f * scale, 0.90f * scale),
                Material = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.CreateAdditiveSpriteMaterial(
                    BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.FlameWispTex)
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = visRange
        });

        var sparkMat = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.26f * scale,
            Direction = new Vector3(0.08f, 1.0f, -0.06f),
            Spread = 24f,
            InitialVelocityMin = 1.4f * scale,
            InitialVelocityMax = 2.8f * scale,
            Gravity = new Vector3(0.25f, 0.55f, -0.15f),
            ScaleMin = 0.4f * scale,
            ScaleMax = 0.9f * scale,
            ParticleFlagAlignY = true,
            ColorRamp = frostTint
                ? BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.LightningSparkRamp
                : BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.FireFlameRamp,
            ScaleCurve = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.BurstShrinkCurve
        };

        parent.AddChild(new GpuParticles3D
        {
            Name = "RisingFireSparks",
            Position = localPos + new Vector3(0f, 0.15f, 0f),
            Amount = 14,
            Lifetime = 1.45,
            ProcessMaterial = sparkMat,
            DrawPass1 = new QuadMesh
            {
                Size = new Vector2(0.06f * scale, 0.24f * scale),
                Material = BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.CreateAdditiveSpriteMaterial(
                    BeyondTheWall.Gameplay.Combat.ElementalVfxShaders.SparkStreakTex)
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = sparkVis
        });
    }

    private static void SpawnChimneySmokeVfx(Node3D parent, Vector3 localPos)
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return;
        }

        Gradient smokeGrad = new Gradient();
        smokeGrad.SetColor(0, new Color(0.76f, 0.78f, 0.82f, 0.28f));
        smokeGrad.SetColor(1, new Color(0.85f, 0.88f, 0.92f, 0.0f));

        var smokeProc = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = 0.18f,
            Direction = new Vector3(0.22f, 1.0f, 0.12f),
            Spread = 14f,
            InitialVelocityMin = 0.65f,
            InitialVelocityMax = 1.15f,
            Gravity = new Vector3(0.32f, 0.25f, 0.10f),
            ScaleMin = 0.75f,
            ScaleMax = 1.55f,
            ColorRamp = new GradientTexture1D { Gradient = smokeProcScaleRamp() is { } _ ? smokeGrad : smokeGrad }
        };

        var smokeDraw = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true
        };

        var smoke = new GpuParticles3D
        {
            Name = "ChimneySmokePlume",
            Position = localPos,
            Amount = 14,
            Lifetime = 2.6,
            ProcessMaterial = smokeProc,
            DrawPass1 = new SphereMesh { Radius = 0.30f, Height = 0.56f, RadialSegments = 8, Rings = 4, Material = smokeDraw },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 110.0f
        };
        parent.AddChild(smoke);

        static bool smokeProcScaleRamp() => true;
    }

    private void BuildRoutamuuriWallAndGate()
    {
        Node3D wallRoot = new Node3D { Name = "RoutamuuriPermafrostWall" };
        AddChild(wallRoot);

        Material blackStoneMat = NordicPbrLibrary.CreateRoutamuuriWallMaterial();
        StandardMaterial3D frostCapMat = NordicPbrLibrary.ArcticSnowCap;
        StandardMaterial3D darkIronMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.20f, 0.21f, 0.25f),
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

        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(496.0f, 24f, 7.0f) }, blackStoneMat, new Vector3(-253.2f, gateGroundY + 12f, RoutamuuriWallZ), withCollider: true);
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(496.0f, 24f, 7.0f) }, blackStoneMat, new Vector3(253.2f, gateGroundY + 12f, RoutamuuriWallZ), withCollider: true);

        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(496.4f, 1.5f, 7.4f) }, frostCapMat, new Vector3(-253.2f, gateGroundY + 24.4f, RoutamuuriWallZ), withCollider: false);
        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(496.4f, 1.5f, 7.4f) }, frostCapMat, new Vector3(253.2f, gateGroundY + 24.4f, RoutamuuriWallZ), withCollider: false);

        // Battered Black Granite Buttress Ribs, Parapet Battlements & Hanging Permafrost Icicles along the 960m Routamuuri Wall
        var wallIcicleMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.68f, 0.88f, 1.0f, 0.82f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.12f,
            RimEnabled = true,
            Rim = 0.35f
        };
        for (int b = 1; b <= 9; b++)
        {
            float bx = 24f + ((b - 1) * 48f);
            foreach (float sideSign in new[] { -1f, 1f })
            {
                float wx = sideSign * bx;
                AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(3.4f, 22.0f, 3.6f) }, blackStoneMat,
                    new Vector3(wx, gateGroundY + 10.5f, RoutamuuriWallZ + 4.4f), new Vector3(0.10f, 0f, 0f), withCollider: true);
                AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(3.8f, 1.4f, 4.0f) }, frostCapMat,
                    new Vector3(wx, gateGroundY + 21.8f, RoutamuuriWallZ + 3.8f), withCollider: false);
                if (bx <= 180f)
                {
                    // Parapet stone merlons & huge permafrost icicle spears framing the Gate approach
                    AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(3.2f, 2.2f, 1.4f) }, blackStoneMat,
                        new Vector3(wx, gateGroundY + 25.4f, RoutamuuriWallZ + 2.8f), withCollider: false);
                    AddStaticBoxOrMesh(wallRoot, new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.04f, Height = 5.4f, RadialSegments = 7 }, wallIcicleMat,
                        new Vector3(wx - 4.5f, gateGroundY + 21.2f, RoutamuuriWallZ + 3.8f), withCollider: false);
                    AddStaticBoxOrMesh(wallRoot, new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.04f, Height = 4.2f, RadialSegments = 7 }, wallIcicleMat,
                        new Vector3(wx + 4.5f, gateGroundY + 21.8f, RoutamuuriWallZ + 3.8f), withCollider: false);
                }
            }
        }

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

        AddStaticBoxOrMesh(wallRoot, new BoxMesh { Size = new Vector3(11.0f, 14.5f, 7.2f) }, blackStoneMat, new Vector3(0f, gateGroundY + 16.75f, RoutamuuriWallZ), withCollider: true);

        _gateLeftPivot = new Node3D { Name = "RoutamuuriDoorLeftPivot", Position = new Vector3(-4.7f, gateGroundY, RoutamuuriWallZ) };
        _gateRightPivot = new Node3D { Name = "RoutamuuriDoorRightPivot", Position = new Vector3(4.7f, gateGroundY, RoutamuuriWallZ) };
        wallRoot.AddChild(_gateLeftPivot);
        wallRoot.AddChild(_gateRightPivot);

        BuildIronDoorLeaf(_gateLeftPivot, offsetDir: 1f, darkIronMat, _gateRuneMaterial);
        BuildIronDoorLeaf(_gateRightPivot, offsetDir: -1f, darkIronMat, _gateRuneMaterial);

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

        wallRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.55f, 0.82f, 1.0f),
            LightEnergy = 2.6f,
            OmniRange = 22f,
            Position = new Vector3(0f, gateGroundY + 6.0f, RoutamuuriWallZ - 10f)
        });

        // Twin Colossal Fire-Lit Frozen Warden Statues flanking the Routamuuri Permafrost Gate approach
        if (RenderingServer.GetRenderingDevice() != null)
        {
            // Glowing cyan keystone sigil above the gate lintel.
            AddStaticBoxOrMesh(wallRoot, new PrismMesh { Size = new Vector3(2.4f, 3.2f, 0.4f) }, _gateRuneMaterial,
                new Vector3(0f, gateGroundY + 12.2f, RoutamuuriWallZ + 3.72f), withCollider: false);
            wallRoot.AddChild(new OmniLight3D
            {
                LightColor = new Color(0.28f, 0.86f, 1.0f),
                LightEnergy = 3.8f,
                OmniRange = 20f,
                Position = new Vector3(0f, gateGroundY + 12.4f, RoutamuuriWallZ + 6.0f)
            });

            void PlaceWarBrazier(float wx, float wy, float wz, float brazierScale, float fireScale, float fireLift, float lightEnergy, float lightRange)
            {
                if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.IronBrazierWarBeacon, Vector3.One * brazierScale, "WallWarBrazier") is { } brazierGlb)
                {
                    brazierGlb.Position = new Vector3(wx, wy, wz);
                    wallRoot.AddChild(brazierGlb);
                }
                SpawnFireAndEmbersVfx(wallRoot, new Vector3(wx, wy + fireLift, wz), scale: fireScale, frostTint: false);
                wallRoot.AddChild(new OmniLight3D
                {
                    LightColor = new Color(1.0f, 0.54f, 0.18f),
                    LightEnergy = lightEnergy,
                    OmniRange = lightRange,
                    Position = new Vector3(wx, wy + fireLift + 1.2f, wz + 0.8f)
                });
            }

            // Wall-top: twin gate-tower crown braziers + parapet braziers along both wings.
            foreach (float sideSign in new[] { -1f, 1f })
            {
                PlaceWarBrazier(sideSign * 6.8f, gateGroundY + 29.15f, RoutamuuriWallZ + 1.8f, 2.1f, 2.65f, 2.25f, 7.2f, 36.0f);
                foreach (float topX in new[] { 18f, 34f, 54f, 78f, 108f })
                {
                    PlaceWarBrazier(sideSign * topX, gateGroundY + 25.10f, RoutamuuriWallZ + 2.4f, 1.85f, 2.25f, 2.05f, 5.6f, 28.0f);
                }

                // Wall-bottom: braziers along the foot of the wall.
                foreach (float footX in new[] { 6.2f, 11.2f, 34.5f, 44.0f, 60.0f, 80.0f })
                {
                    float fx = sideSign * footX;
                    float fz = RoutamuuriWallZ + 5.6f;
                    float fy = SampleLaplandHeight(fx, fz);
                    PlaceWarBrazier(fx, fy, fz, 1.55f, 1.95f, 1.95f, 4.6f, 24.0f);
                }
            }
        }

        // Twin Colossal Fire-Lit Frozen Warden Statues flanking the Routamuuri Permafrost Gate approach
        if (RenderingServer.GetRenderingDevice() != null)
        {
            const float colossusScaleMul = 1.12f;
            foreach (float sideSign in new[] { -1f, 1f })
            {
                if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.FrozenWardenStatueColossus, Vector3.One * (5.10f * colossusScaleMul), $"WardenColossus_{sideSign}") is { } colossusGlb)
                {
                    float cx = sideSign * 21.8f;
                    float cz = RoutamuuriWallZ + 12.8f;
                    float cy = SampleLaplandHeight(cx, cz);
                    colossusGlb.Position = new Vector3(cx, cy, cz);
                    colossusGlb.Rotation = new Vector3(0f, sideSign * -0.25f, 0f);
                    wallRoot.AddChild(colossusGlb);
                    var colBody = new StaticBody3D
                    {
                        CollisionLayer = 1,
                        CollisionMask = 1,
                        Position = new Vector3(cx, cy, cz),
                        Rotation = new Vector3(0f, sideSign * -0.25f, 0f)
                    };
                    (Vector3 size, Vector3 pos)[] colossusTiers =
                    {
                        (new Vector3(16.85f, 1.32f, 18.90f) * colossusScaleMul, new Vector3(0f, 0.66f, -0.51f) * colossusScaleMul),
                        (new Vector3(15.40f, 1.32f, 17.20f) * colossusScaleMul, new Vector3(0f, 1.98f, -0.54f) * colossusScaleMul),
                        (new Vector3(12.95f, 1.32f, 14.75f) * colossusScaleMul, new Vector3(0f, 3.30f, -0.63f) * colossusScaleMul),
                        (new Vector3(11.15f, 1.32f, 12.75f) * colossusScaleMul, new Vector3(0f, 4.62f, -0.67f) * colossusScaleMul),
                        (new Vector3(7.80f, 18.0f, 9.20f) * colossusScaleMul, new Vector3(-0.35f, 14.2f, -0.35f) * colossusScaleMul)
                    };
                    foreach ((Vector3 tierSize, Vector3 tierPos) in colossusTiers)
                    {
                        colBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = tierSize }, Position = tierPos });
                    }
                    // Low granite approach step so the hero can walk up onto the first plinth tier.
                    Vector3 stepSize = new Vector3(6.4f, 0.66f, 0.90f) * colossusScaleMul;
                    Vector3 stepPos = new Vector3(0f, 0.33f, 9.25f) * colossusScaleMul;
                    colBody.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = stepSize }, Position = stepPos });
                    colBody.AddChild(new MeshInstance3D
                    {
                        Mesh = new BoxMesh { Size = stepSize },
                        MaterialOverride = blackStoneMat,
                        Position = stepPos
                    });
                    wallRoot.AddChild(colBody);

                    // Blazing war-fire braziers + upper uplight illuminating every colossus against the black Routamuuri wall
                    (float txOff, float tzOff)[] torchOffsets =
                    {
                        (-sideSign * 4.6f, 5.6f),
                        (sideSign * 4.6f, 4.8f)
                    };
                    foreach ((float dx, float dz) in torchOffsets)
                    {
                        float tx = cx + dx;
                        float tz = cz + dz;
                        float ty = SampleLaplandHeight(tx, tz);
                        if (GeneratedAssetLibrary.InstantiateAsset(GeneratedAssetLibrary.IronBrazierWarBeacon, Vector3.One * 1.65f, $"ColossusTorch_{sideSign}_{dx}") is { } torchGlb)
                        {
                            torchGlb.Position = new Vector3(tx, ty, tz);
                            wallRoot.AddChild(torchGlb);
                        }
                        SpawnFireAndEmbersVfx(wallRoot, new Vector3(tx, ty + 2.15f, tz), scale: 1.85f, frostTint: false);
                        wallRoot.AddChild(new OmniLight3D
                        {
                            LightColor = new Color(1.0f, 0.56f, 0.22f),
                            LightEnergy = 5.5f,
                            OmniRange = 30.0f,
                            Position = new Vector3(tx, ty + 3.2f, tz)
                        });
                    }

                    wallRoot.AddChild(new OmniLight3D
                    {
                        LightColor = new Color(1.0f, 0.62f, 0.28f),
                        LightEnergy = 6.0f,
                        OmniRange = 34.0f,
                        Position = new Vector3(cx, cy + 11.5f, cz + 6.5f)
                    });
                }
            }
        }
    }

    private static void BuildIronDoorLeaf(
        Node3D pivot,
        float offsetDir,
        Material ironMat,
        Material runeMat)
    {
        float centerX = offsetDir * 2.35f;
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(4.65f, 9.4f, 0.55f) }, ironMat, new Vector3(centerX, 4.7f, 0f), withCollider: false);
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(4.7f, 0.45f, 0.75f) }, ironMat, new Vector3(centerX, 2.2f, 0f), withCollider: false);
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(4.7f, 0.45f, 0.75f) }, ironMat, new Vector3(centerX, 6.8f, 0f), withCollider: false);
        // Vertical iron portcullis ribs & forged gate ring pull
        foreach (float ribOff in new[] { -1.35f, 1.35f })
        {
            AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(0.26f, 9.2f, 0.72f) }, ironMat,
                new Vector3(centerX + ribOff, 4.7f, 0f), withCollider: false);
        }
        AddStaticBoxOrMesh(pivot, new TorusMesh { InnerRadius = 0.28f, OuterRadius = 0.40f, Rings = 14, RingSegments = 6 }, ironMat,
            new Vector3(centerX + (offsetDir * 1.45f), 2.5f, 0.46f), new Vector3(Mathf.Pi * 0.5f, 0f, 0f), withCollider: false);
        AddStaticBoxOrMesh(pivot, new BoxMesh { Size = new Vector3(0.45f, 4.2f, 0.82f) }, runeMat, new Vector3(centerX, 4.6f, 0f), withCollider: false);
    }

    private void SpawnOccupiedStrongholds()
    {
        Node3D campsRoot = new Node3D { Name = "OccupiedOutpostCamps" };
        AddChild(campsRoot);

        // 1. Far-East Kemijoki Timber-Mill Camp (+355, -195, ~405m from Rovakylä) — 34 Deserters + Camp Boss Rauta-Koura!
        var kemijoki = OccupiedStronghold3D.Create(
            "stronghold_kemijoki_mill",
            "Kemijoki Timber-Mill Camp",
            "sign_camp_kemijoki",
            areaLevel: 8,
            new Vector3(KemijokiCampCenter.X, SampleLaplandHeight(KemijokiCampCenter.X, KemijokiCampCenter.Y), KemijokiCampCenter.Y),
            gateDirX: -1f,
            raiderCount: 34,
            EnemyArchetype.OutlawHighwayman,
            EnemyArchetype.VikingRaider,
            EnemyArchetype.RabidTimberWolf,
            EnemyArchetype.DraugrBerserker,
            "Rauta-Koura, Deserter Warlord",
            ChampionAffixKind.BogIronPlated,
            ChampionAffixKind.Bloodthirsty,
            "npc_kemijoki_smith",
            "npc_kemijoki_merchant");
        campsRoot.AddChild(kemijoki);
        _occupiedStrongholds.Add(kemijoki);

        // 2. Far-West Tornio Fjord-Wharf Camp (-360, -345, ~498m from Rovakylä) — 36 Norse Raiders + Camp Boss Jarl Skarde!
        var tornio = OccupiedStronghold3D.Create(
            "stronghold_tornio_wharf",
            "Tornio Fjord-Wharf Camp",
            "sign_camp_tornio",
            areaLevel: 12,
            new Vector3(TornioCampCenter.X, SampleLaplandHeight(TornioCampCenter.X, TornioCampCenter.Y), TornioCampCenter.Y),
            gateDirX: 1f,
            raiderCount: 36,
            EnemyArchetype.VikingRaider,
            EnemyArchetype.DraugrBerserker,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.RimeSwornGeneral,
            "Jarl Skarde Iron-Keel",
            ChampionAffixKind.Frostbound,
            ChampionAffixKind.Bloodthirsty,
            "npc_tornio_smith",
            "npc_tornio_merchant");
        campsRoot.AddChild(tornio);
        _occupiedStrongholds.Add(tornio);

        // 3. Far-Northeast Pohjanmaa Iron-Mine Stronghold (+350, -515, ~622m from Rovakylä) — 38 Cultists/Draugr + Dread Overseer Korpi!
        var pohjanmaa = OccupiedStronghold3D.Create(
            "stronghold_pohjanmaa_mine",
            "Pohjanmaa Iron-Mine Stronghold",
            "sign_camp_pohjanmaa",
            areaLevel: 16,
            new Vector3(PohjanmaaCampCenter.X, SampleLaplandHeight(PohjanmaaCampCenter.X, PohjanmaaCampCenter.Y), PohjanmaaCampCenter.Y),
            gateDirX: -1f,
            raiderCount: 38,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.DraugrBerserker,
            EnemyArchetype.VikingRaider,
            EnemyArchetype.RimeSwornGeneral,
            "Kalma-Vouti Korpi, Dread Overseer",
            ChampionAffixKind.Frostbound,
            ChampionAffixKind.Stormcharged,
            "npc_pohjanmaa_smith",
            "npc_pohjanmaa_merchant");
        campsRoot.AddChild(pohjanmaa);
        _occupiedStrongholds.Add(pohjanmaa);

        // 4. Far-Northwest Kemi-Tunturi Permafrost Warfort (-340, -565) — 60 Cultists/Trolls/Banshees + Frost Giant War-Chief!
        var kemitunturi = OccupiedStronghold3D.Create(
            "stronghold_kemitunturi_warfort",
            "Kemi-Tunturi Permafrost Warfort",
            "sign_camp_kemitunturi",
            areaLevel: 18,
            new Vector3(KemiTunturiCampCenter.X, SampleLaplandHeight(KemiTunturiCampCenter.X, KemiTunturiCampCenter.Y), KemiTunturiCampCenter.Y),
            gateDirX: 1f,
            raiderCount: 60,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.FrostTroll,
            EnemyArchetype.Banshee,
            EnemyArchetype.FrostGiant,
            "Pakkanen-Jarl, Frostbound War-Chief",
            ChampionAffixKind.Frostbound,
            ChampionAffixKind.Stormcharged,
            "npc_kemitunturi_smith",
            "npc_kemitunturi_merchant");
        campsRoot.AddChild(kemitunturi);
        _occupiedStrongholds.Add(kemitunturi);

        // 5. Southwest Starter Länsikallio Bandit Stockade (-295, -95) — 18 Highwaymen/Wolves/Cultists + Pillager Boss!
        var lansikallio = OccupiedStronghold3D.Create(
            "stronghold_lansikallio_bandits",
            "Länsikallio Bandit Stockade",
            "sign_camp_lansikallio",
            areaLevel: 4,
            new Vector3(LansikallioCampCenter.X, SampleLaplandHeight(LansikallioCampCenter.X, LansikallioCampCenter.Y), LansikallioCampCenter.Y),
            gateDirX: 1f,
            raiderCount: 18,
            EnemyArchetype.OutlawHighwayman,
            EnemyArchetype.RabidTimberWolf,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.OutlawHighwayman,
            "Kettu-Kalle, West-Crag Pillager",
            ChampionAffixKind.Swiftstalker,
            ChampionAffixKind.Bloodthirsty,
            "npc_lansikallio_smith",
            "npc_lansikallio_merchant");
        campsRoot.AddChild(lansikallio);
        _occupiedStrongholds.Add(lansikallio);

        // 6. Southeast Starter Itäkorpi Pillager Camp (+295, -85) — 18 Highwaymen/Vikings/Wolves + Raider Boss!
        var itakorpi = OccupiedStronghold3D.Create(
            "stronghold_itakorpi_pillagers",
            "Itäkorpi Pillager Camp",
            "sign_camp_itakorpi",
            areaLevel: 4,
            new Vector3(ItakorpiCampCenter.X, SampleLaplandHeight(ItakorpiCampCenter.X, ItakorpiCampCenter.Y), ItakorpiCampCenter.Y),
            gateDirX: -1f,
            raiderCount: 18,
            EnemyArchetype.OutlawHighwayman,
            EnemyArchetype.VikingRaider,
            EnemyArchetype.RabidTimberWolf,
            EnemyArchetype.VikingRaider,
            "Rauta-Reijo, East-Wood Raider",
            ChampionAffixKind.BogIronPlated,
            ChampionAffixKind.Bloodthirsty,
            "npc_itakorpi_smith",
            "npc_itakorpi_merchant");
        campsRoot.AddChild(itakorpi);
        _occupiedStrongholds.Add(itakorpi);
    }

    private void SpawnFrontierEnemies()
    {
        Node3D enemiesRoot = new Node3D { Name = "FrontierEnemies" };
        _frontierEnemiesRoot = enemiesRoot;
        AddChild(enemiesRoot);

        // Safe Camp Training Dummy inside Rovakylä Homestead.
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.TrainingDummy, 1, -15.5f, -3.2f, canRespawn: true);

        // --- Region 1 & 2: Rovakylä Outskirts & Eastern Ruska Birch Grove (Lv 1–4) ---
        SpawnEnemyPack(enemiesRoot, new Vector2(24f, -72f), 8.0f, seed: 101,
            (EnemyArchetype.RabidTimberWolf, 1),
            (EnemyArchetype.RabidTimberWolf, 1));

        SpawnEnemyPack(enemiesRoot, new Vector2(-52f, -78f), 9.0f, seed: 102,
            (EnemyArchetype.RabidTimberWolf, 1),
            (EnemyArchetype.RabidTimberWolf, 2));

        SpawnEnemyPack(enemiesRoot, JoulupukkiSleighSiteCenter + new Vector2(-5f, -6f), 8.5f, seed: 105,
            (EnemyArchetype.OutlawHighwayman, 2),
            (EnemyArchetype.RabidTimberWolf, 2),
            (EnemyArchetype.RabidTimberWolf, 2));

        SpawnEnemyPack(enemiesRoot, BirchGroveCenter + new Vector2(-6f, 8f), 11.0f, seed: 103,
            (EnemyArchetype.RabidTimberWolf, 2),
            (EnemyArchetype.RabidTimberWolf, 3),
            (EnemyArchetype.RabidTimberWolf, 3),
            (EnemyArchetype.RabidTimberWolf, 4));

        SpawnEnemyPack(enemiesRoot, new Vector2(158f, -130f), 10.0f, seed: 104,
            (EnemyArchetype.KontioBear, 4),
            (EnemyArchetype.RabidTimberWolf, 4),
            (EnemyArchetype.RabidTimberWolf, 4));

        // --- Region 3: Western Frozen Tarn & Wrecked Viking Longship (Inarinlampi, Lv 2–5) ---
        SpawnEnemyPack(enemiesRoot, FrozenTarnCenter + new Vector2(28f, 14f), 9.5f, seed: 201,
            (EnemyArchetype.VikingRaider, 3),
            (EnemyArchetype.OutlawHighwayman, 4),
            (EnemyArchetype.VikingRaider, 4),
            (EnemyArchetype.RabidTimberWolf, 3));

        SpawnEnemyPack(enemiesRoot, FrozenTarnCenter + new Vector2(-29f, -4f), 8.5f, seed: 202,
            (EnemyArchetype.VikingRaider, 4),
            (EnemyArchetype.VikingRaider, 4),
            (EnemyArchetype.VikingRaider, 5),
            (EnemyArchetype.DraugrBerserker, 6));

        // --- Region 4a: Kainuu Fell Watchtower Ruin (East) & Central Fells (Lv 5–9) ---
        SpawnEnemyPack(enemiesRoot, new Vector2(88f, -238f), 10.0f, seed: 301,
            (EnemyArchetype.VikingRaider, 5),
            (EnemyArchetype.OutlawHighwayman, 6),
            (EnemyArchetype.VikingRaider, 6));

        SpawnEnemyPack(enemiesRoot, WatchtowerCenter + new Vector2(-4f, 9f), 11.5f, seed: 302,
            (EnemyArchetype.OutlawHighwayman, 6),
            (EnemyArchetype.VikingRaider, 7),
            (EnemyArchetype.OutlawHighwayman, 7),
            (EnemyArchetype.DraugrBerserker, 8));

        SpawnEnemyPack(enemiesRoot, new Vector2(14f, -232f), 11.0f, seed: 303,
            (EnemyArchetype.OutlawHighwayman, 6),
            (EnemyArchetype.OutlawHighwayman, 7),
            (EnemyArchetype.AhmaWolverine, 7),
            (EnemyArchetype.AhmaWolverine, 8));

        // --- Region 4b: Western Kontio Bear Woods (Lv 7–9) ---
        SpawnEnemyPack(enemiesRoot, BearWoodsCenter + new Vector2(4f, 6f), 12.0f, seed: 304,
            (EnemyArchetype.KontioBear, 7),
            (EnemyArchetype.KontioBear, 8),
            (EnemyArchetype.AhmaWolverine, 8));

        SpawnEnemyPack(enemiesRoot, new Vector2(-174f, -258f), 11.0f, seed: 305,
            (EnemyArchetype.KontioBear, 8),
            (EnemyArchetype.KontioBear, 9),
            (EnemyArchetype.AhmaWolverine, 9),
            (EnemyArchetype.AhmaWolverine, 9));

        // --- Region 5: Mustaneva Mire Boardwalks & Ancient Seita Stone Circle (Lv 10–15) ---
        SpawnEnemyPack(enemiesRoot, MireBoardwalkCenter + new Vector2(-16f, 12f), 12.0f, seed: 401,
            (EnemyArchetype.AhmaWolverine, 10),
            (EnemyArchetype.AhmaWolverine, 11),
            (EnemyArchetype.AhmaWolverine, 11),
            (EnemyArchetype.LouhiCultist, 11));

        SpawnEnemyPack(enemiesRoot, new Vector2(-148f, -412f), 11.0f, seed: 402,
            (EnemyArchetype.KontioBear, 11),
            (EnemyArchetype.LouhiCultist, 12),
            (EnemyArchetype.AhmaWolverine, 12));

        SpawnEnemyPack(enemiesRoot, new Vector2(10f, -445f), 12.0f, seed: 403,
            (EnemyArchetype.LouhiCultist, 12),
            (EnemyArchetype.LouhiCultist, 13),
            (EnemyArchetype.AhmaWolverine, 13),
            (EnemyArchetype.KontioBear, 13));

        SpawnEnemyPack(enemiesRoot, SeitaCircleCenter, 10.5f, seed: 404,
            (EnemyArchetype.LouhiCultist, 13),
            (EnemyArchetype.LouhiCultist, 14),
            (EnemyArchetype.LouhiCultist, 14),
            (EnemyArchetype.RimeSwornGeneral, 15));

        SpawnEnemyPack(enemiesRoot, new Vector2(162f, -432f), 11.0f, seed: 405,
            (EnemyArchetype.AhmaWolverine, 13),
            (EnemyArchetype.LouhiCultist, 14),
            (EnemyArchetype.LouhiCultist, 14));

        // --- Region 6: Northern Snow Tundra & Routamuuri Approaches (Lv 16–20) ---
        SpawnEnemyPack(enemiesRoot, new Vector2(-118f, -588f), 12.0f, seed: 501,
            (EnemyArchetype.LouhiCultist, 16),
            (EnemyArchetype.LouhiCultist, 16),
            (EnemyArchetype.KontioBear, 17),
            (EnemyArchetype.AhmaWolverine, 16));

        SpawnEnemyPack(enemiesRoot, new Vector2(114f, -598f), 12.0f, seed: 502,
            (EnemyArchetype.LouhiCultist, 17),
            (EnemyArchetype.LouhiCultist, 17),
            (EnemyArchetype.RimeSwornGeneral, 18));

        SpawnEnemyPack(enemiesRoot, new Vector2(-28f, -634f), 10.0f, seed: 503,
            (EnemyArchetype.LouhiCultist, 18),
            (EnemyArchetype.LouhiCultist, 18),
            (EnemyArchetype.RimeSwornGeneral, 18));

        SpawnEnemyPack(enemiesRoot, new Vector2(30f, -638f), 10.0f, seed: 504,
            (EnemyArchetype.LouhiCultist, 18),
            (EnemyArchetype.KontioBear, 18),
            (EnemyArchetype.RimeSwornGeneral, 19));

        // Gate Trial Boss stationed in the Gate Crucible Arena (Z = -685).
        SpawnEnemyAt(enemiesRoot, EnemyArchetype.VornaGateWarden, 20, 0f, CrucibleCenterZ, canRespawn: false);

        // Additional Frontier Patrol Packs across valleys, woods, and trails so 50m exploration feels lively!
        SpawnEnemyPack(enemiesRoot, new Vector2(68f, -56f), 9.5f, seed: 601,
            (EnemyArchetype.RabidTimberWolf, 1),
            (EnemyArchetype.RabidTimberWolf, 2));

        SpawnEnemyPack(enemiesRoot, new Vector2(-18f, -118f), 10.0f, seed: 602,
            (EnemyArchetype.RabidTimberWolf, 2),
            (EnemyArchetype.OutlawHighwayman, 2));

        SpawnEnemyPack(enemiesRoot, new Vector2(54f, -138f), 10.5f, seed: 603,
            (EnemyArchetype.RabidTimberWolf, 3),
            (EnemyArchetype.RabidTimberWolf, 3),
            (EnemyArchetype.OutlawHighwayman, 4));

        SpawnEnemyPack(enemiesRoot, new Vector2(-168f, -96f), 10.5f, seed: 604,
            (EnemyArchetype.VikingRaider, 3),
            (EnemyArchetype.VikingRaider, 4),
            (EnemyArchetype.OutlawHighwayman, 4));

        SpawnEnemyPack(enemiesRoot, new Vector2(44f, -196f), 11.0f, seed: 605,
            (EnemyArchetype.VikingRaider, 5),
            (EnemyArchetype.OutlawHighwayman, 5),
            (EnemyArchetype.VikingRaider, 6));

        SpawnEnemyPack(enemiesRoot, new Vector2(-64f, -208f), 11.0f, seed: 606,
            (EnemyArchetype.VikingRaider, 6),
            (EnemyArchetype.KontioBear, 6),
            (EnemyArchetype.AhmaWolverine, 6));

        SpawnEnemyPack(enemiesRoot, new Vector2(172f, -242f), 11.5f, seed: 607,
            (EnemyArchetype.VikingRaider, 7),
            (EnemyArchetype.VikingRaider, 7),
            (EnemyArchetype.DraugrBerserker, 8));

        SpawnEnemyPack(enemiesRoot, new Vector2(-24f, -315f), 11.5f, seed: 608,
            (EnemyArchetype.KontioBear, 8),
            (EnemyArchetype.VikingRaider, 8),
            (EnemyArchetype.DraugrBerserker, 9));

        SpawnEnemyPack(enemiesRoot, new Vector2(68f, -342f), 11.5f, seed: 609,
            (EnemyArchetype.VikingRaider, 9),
            (EnemyArchetype.DraugrBerserker, 10),
            (EnemyArchetype.LouhiCultist, 10));

        SpawnEnemyPack(enemiesRoot, new Vector2(-172f, -356f), 11.5f, seed: 610,
            (EnemyArchetype.KontioBear, 9),
            (EnemyArchetype.KontioBear, 10),
            (EnemyArchetype.AhmaWolverine, 10));

        SpawnEnemyPack(enemiesRoot, new Vector2(-42f, -396f), 12.0f, seed: 611,
            (EnemyArchetype.AhmaWolverine, 11),
            (EnemyArchetype.AhmaWolverine, 11),
            (EnemyArchetype.LouhiCultist, 12));

        SpawnEnemyPack(enemiesRoot, new Vector2(58f, -412f), 12.0f, seed: 612,
            (EnemyArchetype.LouhiCultist, 11),
            (EnemyArchetype.LouhiCultist, 12),
            (EnemyArchetype.AhmaWolverine, 12));

        SpawnEnemyPack(enemiesRoot, new Vector2(-36f, -518f), 12.0f, seed: 613,
            (EnemyArchetype.LouhiCultist, 14),
            (EnemyArchetype.AhmaWolverine, 14),
            (EnemyArchetype.KontioBear, 15));

        SpawnEnemyPack(enemiesRoot, new Vector2(52f, -532f), 12.0f, seed: 614,
            (EnemyArchetype.LouhiCultist, 14),
            (EnemyArchetype.LouhiCultist, 15),
            (EnemyArchetype.RimeSwornGeneral, 15));

        SpawnEnemyPack(enemiesRoot, new Vector2(-68f, -612f), 12.0f, seed: 615,
            (EnemyArchetype.LouhiCultist, 17),
            (EnemyArchetype.DraugrBerserker, 18),
            (EnemyArchetype.KontioBear, 18));

        SpawnEnemyPack(enemiesRoot, new Vector2(68f, -616f), 12.0f, seed: 616,
            (EnemyArchetype.DraugrBerserker, 18),
            (EnemyArchetype.LouhiCultist, 18),
            (EnemyArchetype.RimeSwornGeneral, 19));

        // --- High-Density Frontier Reinforcement Packs (4–5 per pack across trails, woods & lakeshores) ---
        SpawnEnemyPack(enemiesRoot, new Vector2(36f, -76f), 9.5f, seed: 701,
            (EnemyArchetype.RabidTimberWolf, 2), (EnemyArchetype.RabidTimberWolf, 2), (EnemyArchetype.RabidTimberWolf, 2), (EnemyArchetype.OutlawHighwayman, 3));
        SpawnEnemyPack(enemiesRoot, new Vector2(92f, -118f), 10.5f, seed: 702,
            (EnemyArchetype.RabidTimberWolf, 3), (EnemyArchetype.RabidTimberWolf, 3), (EnemyArchetype.OutlawHighwayman, 3), (EnemyArchetype.OutlawHighwayman, 4));
        SpawnEnemyPack(enemiesRoot, new Vector2(-84f, -78f), 10.0f, seed: 703,
            (EnemyArchetype.RabidTimberWolf, 2), (EnemyArchetype.RabidTimberWolf, 3), (EnemyArchetype.OutlawHighwayman, 3), (EnemyArchetype.VikingRaider, 3));
        SpawnEnemyPack(enemiesRoot, new Vector2(-108f, -168f), 11.0f, seed: 704,
            (EnemyArchetype.VikingRaider, 4), (EnemyArchetype.VikingRaider, 4), (EnemyArchetype.VikingRaider, 5), (EnemyArchetype.OutlawHighwayman, 4));
        SpawnEnemyPack(enemiesRoot, new Vector2(-162f, -178f), 10.5f, seed: 705,
            (EnemyArchetype.VikingRaider, 5), (EnemyArchetype.VikingRaider, 5), (EnemyArchetype.DraugrBerserker, 6), (EnemyArchetype.RabidTimberWolf, 4));
        SpawnEnemyPack(enemiesRoot, new Vector2(12f, -168f), 10.5f, seed: 706,
            (EnemyArchetype.OutlawHighwayman, 4), (EnemyArchetype.OutlawHighwayman, 5), (EnemyArchetype.VikingRaider, 5), (EnemyArchetype.RabidTimberWolf, 4));
        SpawnEnemyPack(enemiesRoot, new Vector2(104f, -192f), 11.0f, seed: 707,
            (EnemyArchetype.OutlawHighwayman, 5), (EnemyArchetype.OutlawHighwayman, 6), (EnemyArchetype.VikingRaider, 6), (EnemyArchetype.VikingRaider, 6));
        SpawnEnemyPack(enemiesRoot, new Vector2(148f, -315f), 11.0f, seed: 708,
            (EnemyArchetype.OutlawHighwayman, 7), (EnemyArchetype.VikingRaider, 7), (EnemyArchetype.VikingRaider, 8), (EnemyArchetype.DraugrBerserker, 8));
        SpawnEnemyPack(enemiesRoot, new Vector2(-88f, -264f), 11.5f, seed: 709,
            (EnemyArchetype.KontioBear, 7), (EnemyArchetype.AhmaWolverine, 7), (EnemyArchetype.AhmaWolverine, 8), (EnemyArchetype.RabidTimberWolf, 7));
        SpawnEnemyPack(enemiesRoot, new Vector2(-142f, -338f), 11.5f, seed: 710,
            (EnemyArchetype.KontioBear, 8), (EnemyArchetype.KontioBear, 9), (EnemyArchetype.AhmaWolverine, 9), (EnemyArchetype.AhmaWolverine, 9));
        SpawnEnemyPack(enemiesRoot, new Vector2(22f, -296f), 11.0f, seed: 711,
            (EnemyArchetype.VikingRaider, 7), (EnemyArchetype.OutlawHighwayman, 8), (EnemyArchetype.AhmaWolverine, 8), (EnemyArchetype.DraugrBerserker, 8));
        SpawnEnemyPack(enemiesRoot, new Vector2(-82f, -352f), 11.5f, seed: 712,
            (EnemyArchetype.AhmaWolverine, 9), (EnemyArchetype.AhmaWolverine, 10), (EnemyArchetype.LouhiCultist, 10), (EnemyArchetype.KontioBear, 10));
        SpawnEnemyPack(enemiesRoot, new Vector2(-128f, -478f), 12.0f, seed: 713,
            (EnemyArchetype.AhmaWolverine, 12), (EnemyArchetype.AhmaWolverine, 13), (EnemyArchetype.LouhiCultist, 13), (EnemyArchetype.LouhiCultist, 13));
        SpawnEnemyPack(enemiesRoot, new Vector2(88f, -508f), 12.0f, seed: 714,
            (EnemyArchetype.LouhiCultist, 13), (EnemyArchetype.LouhiCultist, 14), (EnemyArchetype.AhmaWolverine, 14), (EnemyArchetype.DraugrBerserker, 14));
        SpawnEnemyPack(enemiesRoot, new Vector2(-12f, -568f), 12.0f, seed: 715,
            (EnemyArchetype.LouhiCultist, 16), (EnemyArchetype.LouhiCultist, 17), (EnemyArchetype.DraugrBerserker, 17), (EnemyArchetype.AhmaWolverine, 16));
        SpawnEnemyPack(enemiesRoot, new Vector2(78f, -572f), 12.0f, seed: 716,
            (EnemyArchetype.LouhiCultist, 17), (EnemyArchetype.DraugrBerserker, 17), (EnemyArchetype.KontioBear, 17), (EnemyArchetype.RimeSwornGeneral, 18));

        // --- Named [★ RARE] Overlords Roaming Key Lapland Landmarks (Tough Dual-Affix Mini-Boss Fights!) ---
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.RabidTimberWolf, 3, 126f, -104f, "Halla-Fang, Alpha of Ruska", ChampionAffixKind.Swiftstalker, ChampionAffixKind.Bloodthirsty);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.OutlawHighwayman, 3, -52f, -98f, "Korppi-Mikko the Sleigh-Robber", ChampionAffixKind.BogIronPlated, ChampionAffixKind.Swiftstalker);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.VikingRaider, 5, -148.5f, -149.5f, "Skarde Blood-Oar, Fjord Huscarl", ChampionAffixKind.BogIronPlated, ChampionAffixKind.Bloodthirsty);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.DraugrBerserker, 6, -118f, -134f, "Hrafn's Frost-Bitten Champion", ChampionAffixKind.Frostbound, ChampionAffixKind.Bloodthirsty);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.OutlawHighwayman, 7, 132f, -278f, "Kainuu Iron-Reaver Captain", ChampionAffixKind.BogIronPlated, ChampionAffixKind.Stormcharged);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.KontioBear, 8, -144f, -288f, "Otavan-Kuningas, Star-Scarred Bear", ChampionAffixKind.BogIronPlated, ChampionAffixKind.Bloodthirsty);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.AhmaWolverine, 10, -18f, -338f, "Routa-Kynsi the Fell-Stalker", ChampionAffixKind.Swiftstalker, ChampionAffixKind.Frostbound);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.LouhiCultist, 12, -88f, -448f, "Tuonen-Noita of Mustaneva", ChampionAffixKind.Frostbound, ChampionAffixKind.Stormcharged);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 14, 116f, -468f, "Kalma-Vartija, Seita Defiler", ChampionAffixKind.Frostbound, ChampionAffixKind.BogIronPlated);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.DraugrBerserker, 17, -54f, -604f, "Pohjola War-Bringer", ChampionAffixKind.Bloodthirsty, ChampionAffixKind.Stormcharged);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.RimeSwornGeneral, 19, 44f, -624f, "Vorna's Oath-Sworn Executioner", ChampionAffixKind.Frostbound, ChampionAffixKind.Bloodthirsty);

        // Outer East & West Frontier Trail Patrols along the approaches to the 3 Occupied Outpost Camps
        SpawnEnemyPack(enemiesRoot, new Vector2(235f, -152f), 11.0f, seed: 801,
            (EnemyArchetype.OutlawHighwayman, 6), (EnemyArchetype.OutlawHighwayman, 7), (EnemyArchetype.VikingRaider, 7), (EnemyArchetype.RabidTimberWolf, 6));
        SpawnEnemyPack(enemiesRoot, new Vector2(285f, -245f), 11.5f, seed: 802,
            (EnemyArchetype.VikingRaider, 8), (EnemyArchetype.OutlawHighwayman, 8), (EnemyArchetype.KontioBear, 8));
        SpawnEnemyPack(enemiesRoot, new Vector2(-248f, -324f), 11.5f, seed: 803,
            (EnemyArchetype.VikingRaider, 10), (EnemyArchetype.VikingRaider, 11), (EnemyArchetype.KontioBear, 11), (EnemyArchetype.AhmaWolverine, 10));
        SpawnEnemyPack(enemiesRoot, new Vector2(-285f, -215f), 11.5f, seed: 804,
            (EnemyArchetype.VikingRaider, 8), (EnemyArchetype.VikingRaider, 9), (EnemyArchetype.DraugrBerserker, 9));
        SpawnEnemyPack(enemiesRoot, new Vector2(232f, -496f), 12.0f, seed: 805,
            (EnemyArchetype.LouhiCultist, 14), (EnemyArchetype.LouhiCultist, 15), (EnemyArchetype.DraugrBerserker, 15), (EnemyArchetype.AhmaWolverine, 14));
        SpawnEnemyPack(enemiesRoot, new Vector2(-265f, -505f), 12.0f, seed: 806,
            (EnemyArchetype.LouhiCultist, 14), (EnemyArchetype.AhmaWolverine, 15), (EnemyArchetype.RimeSwornGeneral, 15));

        // --- Kultajoki Gold-Panning Dig Bandit Garrison (q_kultajoki_gold_rush, Lv 4–6) ---
        SpawnEnemyPack(enemiesRoot, GoldDigCenter + new Vector2(-6f, 5f), 9.0f, seed: 851,
            (EnemyArchetype.OutlawHighwayman, 4),
            (EnemyArchetype.OutlawHighwayman, 5),
            (EnemyArchetype.OutlawHighwayman, 5),
            (EnemyArchetype.OutlawHighwayman, 5));
        SpawnEnemyPack(enemiesRoot, GoldDigCenter + new Vector2(9f, -6f), 8.5f, seed: 852,
            (EnemyArchetype.OutlawHighwayman, 5),
            (EnemyArchetype.OutlawHighwayman, 6),
            (EnemyArchetype.OutlawHighwayman, 6));
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.OutlawHighwayman, 6, GoldDigCenter.X + 2f, GoldDigCenter.Y - 9f, "Kulta-Röyhkeä Esko, Claim-Jumper", ChampionAffixKind.BogIronPlated, ChampionAffixKind.Stormcharged);

        // --- D&D Monster Manual Arctic & Dark-Fantasy Frontier Packs ---
        // Frozen Tarn (Lv 3-5): Ice Mephits & Winter Wolf pack
        SpawnEnemyPack(enemiesRoot, FrozenTarnCenter + new Vector2(18f, -22f), 9.5f, seed: 901,
            (EnemyArchetype.IceMephit, 4),
            (EnemyArchetype.IceMephit, 4),
            (EnemyArchetype.WinterWolf, 5));

        // Kainuu Watchtower & Kontio Bear Woods (Lv 6-9): Owlbear & Winter Wolf packs
        SpawnEnemyPack(enemiesRoot, WatchtowerCenter + new Vector2(-24f, -18f), 10.5f, seed: 902,
            (EnemyArchetype.Owlbear, 7),
            (EnemyArchetype.Owlbear, 7),
            (EnemyArchetype.IceMephit, 6));
        SpawnEnemyPack(enemiesRoot, BearWoodsCenter + new Vector2(22f, -18f), 11.0f, seed: 903,
            (EnemyArchetype.Owlbear, 8),
            (EnemyArchetype.WinterWolf, 8),
            (EnemyArchetype.WinterWolf, 9));

        // Mustaneva Mire & Ancient Seita Circle (Lv 10-15): Banshees, Frost Trolls & Ice Mephits
        SpawnEnemyPack(enemiesRoot, MireBoardwalkCenter + new Vector2(22f, 16f), 11.5f, seed: 904,
            (EnemyArchetype.Banshee, 12),
            (EnemyArchetype.IceMephit, 11),
            (EnemyArchetype.FrostTroll, 13));
        SpawnEnemyPack(enemiesRoot, SeitaCircleCenter + new Vector2(-26f, 20f), 11.5f, seed: 905,
            (EnemyArchetype.Banshee, 13),
            (EnemyArchetype.Banshee, 14),
            (EnemyArchetype.FrostTroll, 14));

        // Northern Snow Tundra & Routamuuri Approaches (Lv 16-19): Frost Giants, Frost Trolls, Winter Wolves & Banshees
        SpawnEnemyPack(enemiesRoot, new Vector2(-88f, -595f), 12.0f, seed: 906,
            (EnemyArchetype.FrostGiant, 17),
            (EnemyArchetype.WinterWolf, 16),
            (EnemyArchetype.WinterWolf, 16),
            (EnemyArchetype.Banshee, 17));
        SpawnEnemyPack(enemiesRoot, new Vector2(92f, -610f), 12.0f, seed: 907,
            (EnemyArchetype.FrostGiant, 18),
            (EnemyArchetype.FrostTroll, 18),
            (EnemyArchetype.Banshee, 18));

        // --- Terrifying Colossal Monster Packs & Werebeast/Undead Encounters Across All Frontier Zones ---
        // Frozen Tarn & Ruska Fringe (Lv 5-7)
        SpawnEnemyPack(enemiesRoot, new Vector2(-78f, -152f), 10.5f, seed: 908,
            (EnemyArchetype.WerewolfBerserker, 5),
            (EnemyArchetype.WerewolfBerserker, 6),
            (EnemyArchetype.WinterWolf, 5));
        SpawnEnemyPack(enemiesRoot, new Vector2(96f, -172f), 10.5f, seed: 909,
            (EnemyArchetype.BarrowWight, 6),
            (EnemyArchetype.BarrowWight, 6),
            (EnemyArchetype.Owlbear, 7));

        // Kainuu Watchtower & Kontio Bear Woods (Lv 7-11)
        SpawnEnemyPack(enemiesRoot, BearWoodsCenter + new Vector2(-28f, -34f), 11.5f, seed: 910,
            (EnemyArchetype.FrostTreant, 9),
            (EnemyArchetype.Owlbear, 8),
            (EnemyArchetype.WerewolfBerserker, 8));
        SpawnEnemyPack(enemiesRoot, WatchtowerCenter + new Vector2(32f, -26f), 11.5f, seed: 911,
            (EnemyArchetype.RevenantKnight, 9),
            (EnemyArchetype.BarrowWight, 8),
            (EnemyArchetype.BarrowWight, 9));
        SpawnEnemyPack(enemiesRoot, new Vector2(-110f, -305f), 12.0f, seed: 912,
            (EnemyArchetype.AbominableYeti, 10),
            (EnemyArchetype.Owlbear, 9),
            (EnemyArchetype.WinterWolf, 9));

        // Mustaneva Mire & Ancient Seita Circle (Lv 11-15)
        SpawnEnemyPack(enemiesRoot, MireBoardwalkCenter + new Vector2(-34f, -24f), 12.0f, seed: 913,
            (EnemyArchetype.FrostTreant, 12),
            (EnemyArchetype.FrostTroll, 12),
            (EnemyArchetype.Banshee, 11));
        SpawnEnemyPack(enemiesRoot, SeitaCircleCenter + new Vector2(32f, -18f), 12.0f, seed: 914,
            (EnemyArchetype.IceDevil, 14),
            (EnemyArchetype.RevenantKnight, 13),
            (EnemyArchetype.Banshee, 13));
        SpawnEnemyPack(enemiesRoot, new Vector2(-78f, -490f), 12.5f, seed: 915,
            (EnemyArchetype.Remorhaz, 14),
            (EnemyArchetype.AbominableYeti, 14),
            (EnemyArchetype.FrostTroll, 13));
        SpawnEnemyPack(enemiesRoot, new Vector2(86f, -468f), 12.5f, seed: 916,
            (EnemyArchetype.FrostGiant, 15),
            (EnemyArchetype.FrostTroll, 14),
            (EnemyArchetype.RevenantKnight, 14));

        // Northern Snow Tundra & Routamuuri Approaches (Lv 16-19)
        SpawnEnemyPack(enemiesRoot, new Vector2(-132f, -558f), 12.5f, seed: 917,
            (EnemyArchetype.YoungWhiteDragon, 17),
            (EnemyArchetype.IceDevil, 16),
            (EnemyArchetype.Banshee, 16));
        SpawnEnemyPack(enemiesRoot, new Vector2(138f, -562f), 12.5f, seed: 918,
            (EnemyArchetype.Remorhaz, 17),
            (EnemyArchetype.AbominableYeti, 17),
            (EnemyArchetype.FrostTroll, 17));
        SpawnEnemyPack(enemiesRoot, new Vector2(-46f, -608f), 12.5f, seed: 919,
            (EnemyArchetype.FrostGiant, 18),
            (EnemyArchetype.IceDevil, 18),
            (EnemyArchetype.RimeSwornGeneral, 18));
        SpawnEnemyPack(enemiesRoot, new Vector2(54f, -618f), 12.5f, seed: 920,
            (EnemyArchetype.YoungWhiteDragon, 19),
            (EnemyArchetype.FrostGiant, 19),
            (EnemyArchetype.RevenantKnight, 18));

        // Named [★ RARE] Colossal Overlords roaming frontier landmarks
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.FrostTreant, 10, -158f, -236f, "Kelo-Jätti, Ancient Frost-Bough", ChampionAffixKind.BogIronPlated, ChampionAffixKind.Frostbound);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.AbominableYeti, 13, 38f, -474f, "Tunturi-Mörkö, Horned Yeti Tyrant", ChampionAffixKind.Frostbound, ChampionAffixKind.Bloodthirsty);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.IceDevil, 17, -96f, -622f, "Louhi's Glacial Arch-Fiend", ChampionAffixKind.Frostbound, ChampionAffixKind.Stormcharged);
        SpawnRareOverlord(enemiesRoot, EnemyArchetype.YoungWhiteDragon, 19, 102f, -636f, "Halla-Lohikäärme, Routamuuri Wyrm", ChampionAffixKind.Frostbound, ChampionAffixKind.BogIronPlated);

        // Deterministic off-road wilderness packs & roaming backcountry Rares across Lapland
        SpawnOffRoadWildernessPacks(enemiesRoot);
    }

    private void SpawnRareOverlord(
        Node3D parent,
        EnemyArchetype archetype,
        int level,
        float x,
        float z,
        string rareTitle,
        ChampionAffixKind primaryAffix,
        ChampionAffixKind secondaryAffix)
    {
        float y = SampleLaplandHeight(x, z);
        if (new Vector2(x, z).DistanceTo(FrozenTarnCenter) < 23.5f)
        {
            y = MathF.Max(y, -0.22f);
        }

        EnemyAgent3D rare = EnemyAgent3D.Create(
            archetype,
            level,
            new Vector3(x, y, z),
            canRespawn: true,
            championAffix: primaryAffix,
            isRare: true,
            secondaryAffix: secondaryAffix,
            rareTitle: rareTitle);
        parent.AddChild(rare);
    }

    private void SpawnOffRoadWildernessPacks(Node3D enemiesRoot)
    {
        Random rng = new(4242);
        System.Collections.Generic.List<Vector2> placedCenters = new();
        int roamingRaresSpawned = 0;

        string[] rareTitles =
        {
            "Korpi-Karhu, Deepwood Alpha",
            "Kaira-Peikko, Fell-Ridge Crusher",
            "Pohjan-Piru, Frostbound Stalker",
            "Routa-Jätti, Tundra Breaker"
        };

        EnemyArchetype[] southernRoster =
        {
            EnemyArchetype.RabidTimberWolf,
            EnemyArchetype.OutlawHighwayman,
            EnemyArchetype.KontioBear,
            EnemyArchetype.VikingRaider
        };
        EnemyArchetype[] midFellsRoster =
        {
            EnemyArchetype.WinterWolf,
            EnemyArchetype.AhmaWolverine,
            EnemyArchetype.OutlawHighwayman,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.Owlbear,
            EnemyArchetype.DraugrBerserker
        };
        EnemyArchetype[] mireUpperRoster =
        {
            EnemyArchetype.FrostTreant,
            EnemyArchetype.BarrowWight,
            EnemyArchetype.Banshee,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.FrostTroll,
            EnemyArchetype.RevenantKnight,
            EnemyArchetype.IceMephit
        };
        EnemyArchetype[] seitaBackcountryRoster =
        {
            EnemyArchetype.IceDevil,
            EnemyArchetype.AbominableYeti,
            EnemyArchetype.FrostTroll,
            EnemyArchetype.Banshee,
            EnemyArchetype.LouhiCultist,
            EnemyArchetype.RevenantKnight,
            EnemyArchetype.Remorhaz
        };
        EnemyArchetype[] tundraRoster =
        {
            EnemyArchetype.FrostGiant,
            EnemyArchetype.IceDevil,
            EnemyArchetype.Remorhaz,
            EnemyArchetype.AbominableYeti,
            EnemyArchetype.RimeSwornGeneral,
            EnemyArchetype.YoungWhiteDragon,
            EnemyArchetype.Banshee
        };

        for (float gx = -405f; gx <= 405f && placedCenters.Count < 52; gx += 82f)
        {
            for (float gz = -650f; gz <= -95f && placedCenters.Count < 52; gz += 76f)
            {
                float cx = Mathf.Clamp(gx + (((float)rng.NextDouble() * 2f) - 1f) * 24f, -440f, 440f);
                float cz = Mathf.Clamp(gz + (((float)rng.NextDouble() * 2f) - 1f) * 24f, -660f, -85f);

                if (IsInProtectedClearZone(cx, cz) ||
                    GetNearestFootpathDistance(cx, cz) < 26.0f ||
                    IsInRiverChannel(cx, cz, 22.0f) ||
                    new Vector2(cx, cz).DistanceTo(new Vector2(0f, -685f)) < 52.0f)
                {
                    continue;
                }

                float h0 = SampleLaplandHeight(cx, cz);
                if (MathF.Abs(SampleLaplandHeight(cx + 4.5f, cz) - h0) > 3.2f ||
                    MathF.Abs(SampleLaplandHeight(cx - 4.5f, cz) - h0) > 3.2f ||
                    MathF.Abs(SampleLaplandHeight(cx, cz + 4.5f) - h0) > 3.2f ||
                    MathF.Abs(SampleLaplandHeight(cx, cz - 4.5f) - h0) > 3.2f)
                {
                    continue;
                }

                Vector2 candidate = new(cx, cz);
                bool tooClose = false;
                for (int i = 0; i < placedCenters.Count; i++)
                {
                    if (placedCenters[i].DistanceTo(candidate) < 48.0f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose)
                {
                    continue;
                }

                placedCenters.Add(candidate);

                EnemyArchetype[] roster;
                int minLv;
                int maxLv;
                if (cz > -185f)
                {
                    roster = southernRoster;
                    minLv = 2;
                    maxLv = 5;
                }
                else if (cz > -320f)
                {
                    roster = midFellsRoster;
                    minLv = 6;
                    maxLv = 9;
                }
                else if (cz > -455f)
                {
                    roster = mireUpperRoster;
                    minLv = 10;
                    maxLv = 13;
                }
                else if (cz > -565f)
                {
                    roster = seitaBackcountryRoster;
                    minLv = 14;
                    maxLv = 16;
                }
                else
                {
                    roster = tundraRoster;
                    minLv = 17;
                    maxLv = 19;
                }

                int packSize = rng.Next(3, 5);
                var members = new (EnemyArchetype Type, int Level)[packSize];
                for (int m = 0; m < packSize; m++)
                {
                    EnemyArchetype arch = roster[rng.Next(roster.Length)];
                    int lv = rng.Next(minLv, maxLv + 1);
                    members[m] = (arch, lv);
                }

                SpawnEnemyPack(enemiesRoot, candidate, 11.5f, seed: 5000 + placedCenters.Count, members);

                if (cz <= -240f && placedCenters.Count % 10 == 0 && roamingRaresSpawned < rareTitles.Length)
                {
                    EnemyArchetype rareArch = roster[0];
                    int rareLv = maxLv;
                    SpawnRareOverlord(
                        enemiesRoot,
                        rareArch,
                        rareLv,
                        cx,
                        cz,
                        rareTitles[roamingRaresSpawned],
                        ChampionAffixKind.Frostbound,
                        roamingRaresSpawned % 2 == 0 ? ChampionAffixKind.Stormcharged : ChampionAffixKind.Bloodthirsty);
                    roamingRaresSpawned++;
                }
            }
        }
    }

    private void SpawnEnemyPack(
        Node3D parent,
        Vector2 center,
        float packRadius,
        int seed,
        params (EnemyArchetype Type, int Level)[] members)
    {
        Random rng = new Random(seed);
        float baseAngle = (float)rng.NextDouble() * Mathf.Tau;

        for (int i = 0; i < members.Length; i++)
        {
            float angle = baseAngle + i * (Mathf.Tau / members.Length) + ((float)rng.NextDouble() - 0.5f) * 0.45f;
            float dist = packRadius * Mathf.Lerp(0.45f, 1.0f, (float)rng.NextDouble());
            float sx = Mathf.Clamp(center.X + MathF.Cos(angle) * dist, -455f, 455f);
            float sz = Mathf.Clamp(center.Y + MathF.Sin(angle) * dist, -665f, -35f);

            ChampionAffixKind champ = ChampionAffixKind.None;
            if (i == members.Length - 1 && members[i].Level >= 5 && members[i].Type != EnemyArchetype.RimeSwornGeneral)
            {
                champ = (seed % 3) switch
                {
                    0 => ChampionAffixKind.Frostbound,
                    1 => ChampionAffixKind.BogIronPlated,
                    _ => ChampionAffixKind.Swiftstalker
                };
            }

            SpawnEnemyAt(parent, members[i].Type, members[i].Level, sx, sz, canRespawn: true, champ);
        }
    }

    private void SpawnEnemyAt(
        Node3D parent,
        EnemyArchetype archetype,
        int level,
        float x,
        float z,
        bool canRespawn = true,
        ChampionAffixKind championAffix = ChampionAffixKind.None)
    {
        if (archetype != EnemyArchetype.TrainingDummy && IsInRiverChannel(x, z, 14.0f))
        {
            float riverZ = GetRiverCenterZ(x);
            z = z >= riverZ ? riverZ + 15.5f : riverZ - 15.5f;
        }

        float y = SampleLaplandHeight(x, z);
        if (new Vector2(x, z).DistanceTo(FrozenTarnCenter) < 23.5f)
        {
            y = MathF.Max(y, -0.22f);
        }

        EnemyAgent3D enemy = EnemyAgent3D.Create(archetype, level, new Vector3(x, y, z), canRespawn, championAffix);
        parent.AddChild(enemy);
    }

    private static void ApplyForestDepthFade(MultiMeshInstance3D batch, float minFadeDist = 7.5f, float maxFadeDist = 19.0f)
    {
        if (batch.MaterialOverride is StandardMaterial3D ovMat)
        {
            var copy = (StandardMaterial3D)ovMat.Duplicate();
            copy.DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither;
            copy.DistanceFadeMinDistance = minFadeDist;
            copy.DistanceFadeMaxDistance = maxFadeDist;
            copy.BacklightEnabled = true;
            copy.Backlight = new Color(0.18f, 0.24f, 0.28f);
            batch.MaterialOverride = copy;
            return;
        }

        Mesh? mesh = batch.Multimesh?.Mesh;
        if (mesh is null)
        {
            return;
        }

        int surfCount = mesh.GetSurfaceCount();
        for (int i = 0; i < surfCount; i++)
        {
            if (mesh.SurfaceGetMaterial(i) is StandardMaterial3D surfMat &&
                surfMat.DistanceFadeMode == BaseMaterial3D.DistanceFadeModeEnum.Disabled)
            {
                surfMat.DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither;
                surfMat.DistanceFadeMinDistance = minFadeDist;
                surfMat.DistanceFadeMaxDistance = maxFadeDist;
                surfMat.BacklightEnabled = true;
                surfMat.Backlight = new Color(0.18f, 0.24f, 0.28f);
            }
        }
    }

    private static bool IsInProtectedClearZone(float x, float z)
    {
        Vector2 pos = new(x, z);

        if (pos.DistanceTo(VillageCenter) < 46.0f)
        {
            return true;
        }
        if (MathF.Abs(x) < 34.0f && z is > -86.0f and < -32.0f)
        {
            return true;
        }
        if (pos.DistanceTo(JoulupukkiSleighSiteCenter) < 11.5f)
        {
            return true;
        }
        if (pos.DistanceTo(BirchGroveCenter) < 12.5f)
        {
            return true;
        }
        if (pos.DistanceTo(FrozenTarnCenter) < 35.0f)
        {
            return true;
        }
        if (pos.DistanceTo(WatchtowerCenter) < 22.0f)
        {
            return true;
        }
        foreach (NpcDefinition npc in QuestCatalog.Npcs)
        {
            if (pos.DistanceTo(npc.WorldXZ) < 15.0f)
            {
                return true;
            }
        }
        if (pos.DistanceTo(BearWoodsCenter) < 18.0f)
        {
            return true;
        }
        if (pos.DistanceTo(MireBoardwalkCenter) < 22.0f)
        {
            return true;
        }
        if (pos.DistanceTo(SeitaCircleCenter) < 18.5f)
        {
            return true;
        }
        foreach ((string _, string _, int _, float cx, float cz, float _) in CursedCairnSpecs)
        {
            if (pos.DistanceTo(new Vector2(cx, cz)) < 12.5f)
            {
                return true;
            }
        }
        foreach ((string _, SeitaBlessingKind _, float sx, float sz, float _) in SeitaShrineSpecs)
        {
            if (pos.DistanceTo(new Vector2(sx, sz)) < 8.5f)
            {
                return true;
            }
        }
        if (pos.DistanceTo(KemijokiCampCenter) < 31.0f ||
            pos.DistanceTo(TornioCampCenter) < 31.0f ||
            pos.DistanceTo(PohjanmaaCampCenter) < 31.0f ||
            pos.DistanceTo(KemiTunturiCampCenter) < 31.0f ||
            pos.DistanceTo(LansikallioCampCenter) < 31.0f ||
            pos.DistanceTo(ItakorpiCampCenter) < 31.0f ||
            pos.DistanceTo(KemijokiCampCenter + new Vector2(-28f, 0f)) < 22.0f ||
            pos.DistanceTo(TornioCampCenter + new Vector2(28f, 0f)) < 22.0f ||
            pos.DistanceTo(PohjanmaaCampCenter + new Vector2(-28f, 0f)) < 22.0f ||
            pos.DistanceTo(KemiTunturiCampCenter + new Vector2(28f, 0f)) < 22.0f ||
            pos.DistanceTo(LansikallioCampCenter + new Vector2(28f, 0f)) < 22.0f ||
            pos.DistanceTo(ItakorpiCampCenter + new Vector2(-28f, 0f)) < 22.0f)
        {
            return true;
        }
        if (pos.DistanceTo(CrucibleCenter) < 32.0f ||
            pos.DistanceTo(new Vector2(-21.8f, RoutamuuriWallZ + 12.8f)) < 16.0f ||
            pos.DistanceTo(new Vector2(21.8f, RoutamuuriWallZ + 12.8f)) < 16.0f)
        {
            return true;
        }
        if (pos.DistanceTo(GoldDigCenter) < 28.0f ||
            pos.DistanceTo(new Vector2(226.5f, -172.0f)) < 7.5f ||
            IsInRiverChannel(x, z, 14.5f))
        {
            return true;
        }
        if (GetNearestFootpathDistance(x, z) < 5.2f)
        {
            return true;
        }
        if (z < RoutamuuriWallZ + 18f)
        {
            return true;
        }

        return false;
    }

    private void BuildWaypointBeacon3D()
    {
        _waypointBeaconRoot = new Node3D
        {
            Name = "CustomWaypointBeacon3D",
            Visible = false
        };
        AddChild(_waypointBeaconRoot);

        var beamMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = new Color(1.0f, 0.84f, 0.30f, 0.28f)
        };

        var ringMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoColor = new Color(1.0f, 0.86f, 0.34f, 0.72f)
        };

        _waypointBeaconRoot.AddChild(new MeshInstance3D
        {
            Name = "WaypointSkyBeam",
            Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.55f, Height = 32f, RadialSegments = 16 },
            MaterialOverride = beamMat,
            Position = new Vector3(0f, 16f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _waypointBeaconRoot.AddChild(new MeshInstance3D
        {
            Name = "WaypointGroundRing",
            Mesh = new TorusMesh { InnerRadius = 1.35f, OuterRadius = 1.75f, Rings = 24, RingSegments = 8 },
            MaterialOverride = ringMat,
            Position = new Vector3(0f, 0.16f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _waypointBeaconRoot.AddChild(new OmniLight3D
        {
            LightColor = new Color(1.0f, 0.84f, 0.32f),
            LightEnergy = 2.2f,
            OmniRange = 9.0f,
            Position = new Vector3(0f, 1.8f, 0f)
        });
    }

    private void UpdateWaypointBeacon3D(float dt)
    {
        if (_waypointBeaconRoot is null || !IsInstanceValid(_waypointBeaconRoot))
        {
            return;
        }

        if (BeyondTheWall.UI.WorldMapService.CustomWaypointXZ is not { } wp)
        {
            _waypointBeaconRoot.Visible = false;
            return;
        }

        float wy = SampleLaplandHeight(wp.X, wp.Y);
        _waypointBeaconRoot.GlobalPosition = new Vector3(wp.X, wy, wp.Y);
        _waypointBeaconRoot.Visible = true;
        _waypointBeaconRoot.RotateY(dt * 1.2f);

        // Auto-clear waypoint pin once the player arrives within 5.5m!
        if (BeyondTheWall.Gameplay.Player.PlayerController3D.Instance is { } player)
        {
            Vector2 playerXZ = new(player.GlobalPosition.X, player.GlobalPosition.Z);
            if (playerXZ.DistanceTo(wp) <= 5.5f)
            {
                BeyondTheWall.UI.WorldMapService.SetCustomWaypoint(null);
                GameSession.Instance?.PostNotification("◆ Reached Waypoint Destination.");
            }
        }
    }

    /// <summary>
    /// Returns the shortest horizontal distance in meters from <c>(x, z)</c> to any frontier footpath centerline.
    /// </summary>
    public static float GetDistanceToNearestFootpath(float x, float z) => GetNearestFootpathDistance(x, z);

    private static float GetTownPathwayDistance(float x, float z)
    {
        if (MathF.Abs(x) > 44f || MathF.Abs(z) > 44f)
        {
            return 999f;
        }

        Vector2 p = new(x, z);
        float minDist = float.MaxValue;
        void CheckSeg(float ax, float az, float bx, float bz)
        {
            float d = DistanceToSegment2D(p, new Vector2(ax, az), new Vector2(bx, bz));
            if (d < minDist)
            {
                minDist = d;
            }
        }

        // Main North, South, East Forge & West Stash/Elder avenues
        CheckSeg(0f, -6.5f, 0f, -21.5f);
        CheckSeg(0f, -21.5f, 0f, -40f);
        CheckSeg(0f, -6.5f, 0f, 5.0f);
        CheckSeg(0f, 5.0f, 0f, 32f);
        CheckSeg(0f, -6.5f, 15.5f, -6.2f);
        CheckSeg(15.5f, -6.2f, 36f, -4f);
        CheckSeg(0f, -6.5f, -8.5f, -5.5f);
        CheckSeg(-8.5f, -5.5f, -21.5f, -15.5f);
        CheckSeg(-8.5f, -5.5f, -36f, -4f);

        // Side timber walkways to Well & homestead cabins
        CheckSeg(0f, 5.0f, -10.5f, 13.5f);
        CheckSeg(-10.5f, 13.5f, -26f, 16f);
        CheckSeg(0f, 5.0f, 24f, 14f);
        CheckSeg(-8.5f, -5.5f, -24f, -18f);

        return minDist;
    }

    private static float GetNearestFootpathDistance(float x, float z)
    {
        Vector2 p = new(x, z);
        float minDist = float.MaxValue;
        foreach ((Vector2 a, Vector2 b) in FootpathSegments)
        {
            float d = DistanceToSegment2D(p, a, b);
            if (d < minDist)
            {
                minDist = d;
            }
        }
        return minDist;
    }

    private static float DistanceToSegment2D(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.0001f)
        {
            return p.DistanceTo(a);
        }

        float t = Mathf.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f);
        Vector2 closest = a + ab * t;
        return p.DistanceTo(closest);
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

        AddStaticCollider(parent, shape, position, rotationEuler);
    }

    private static void AddStaticCollider(
        Node3D parent,
        Shape3D shape,
        Vector3 position,
        Vector3? rotationEuler = null,
        string name = "PropCollider")
    {
        StaticBody3D body = new StaticBody3D
        {
            Name = name,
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

    /// <summary>
    /// Recursively enables distance-based attenuation &amp; culling on every <see cref="OmniLight3D"/> under
    /// <paramref name="root"/> (excluding <paramref name="excludeSubtree"/>) so distant torches, shrines,
    /// and braziers leave Forward+ light clustering cleanly.
    /// </summary>
    public static void ApplyOmniLightDistanceFade(Node root, Node? excludeSubtree = null)
    {
        if (root is null || !IsInstanceValid(root))
        {
            return;
        }

        var stack = new System.Collections.Generic.Stack<Node>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            Node cur = stack.Pop();
            if (cur == excludeSubtree || cur is PlayerController3D)
            {
                continue;
            }

            if (cur is OmniLight3D omni && !omni.DistanceFadeEnabled)
            {
                omni.DistanceFadeEnabled = true;
                if (omni.OmniRange <= 8.5f)
                {
                    omni.DistanceFadeBegin = 28.0f;
                    omni.DistanceFadeLength = 12.0f;
                }
                else if (omni.OmniRange <= 16.0f)
                {
                    omni.DistanceFadeBegin = 44.0f;
                    omni.DistanceFadeLength = 16.0f;
                }
                else
                {
                    omni.DistanceFadeBegin = 68.0f;
                    omni.DistanceFadeLength = 22.0f;
                }
            }

            foreach (Node child in cur.GetChildren())
            {
                stack.Push(child);
            }
        }
    }

    private void OptimizeStaticWorldMeshes()
    {
        var stack = new System.Collections.Generic.Stack<Node>();
        stack.Push(this);
        while (stack.Count > 0)
        {
            Node cur = stack.Pop();
            if (cur.IsClass("Terrain3D") ||
                cur is EnemyAgent3D or QuestNpc3D or SeitaShrine3D or RunicCache3D or CursedCairnEvent3D or MultiMeshInstance3D)
            {
                continue;
            }

            string nodeName = cur.Name;
            if (nodeName is "RoutamuuriPermafrostWall" or "GateCrucibleArena" or "KultajokiRiverAndBridges" or "DistantLaplandHorizonVista")
            {
                continue;
            }

            if (cur is MeshInstance3D mi && mi.Mesh is not null)
            {
                Aabb aabb = mi.Mesh.GetAabb();
                Vector3 localScale = mi.Scale.Abs();
                float parentScale = 1.0f;
                if (mi.GetParent() is Node3D parent3D && parent3D != this)
                {
                    Vector3 ps = parent3D.Scale.Abs();
                    parentScale = MathF.Max(ps.X, MathF.Max(ps.Y, ps.Z));
                }

                float maxWorldDim = MathF.Max(
                    aabb.Size.X * localScale.X,
                    MathF.Max(aabb.Size.Y * localScale.Y, aabb.Size.Z * localScale.Z)) * parentScale;

                if (maxWorldDim < 1.15f && mi.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off)
                {
                    mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                }

                if (mi.VisibilityRangeEnd <= 0f && maxWorldDim < 2.40f)
                {
                    mi.VisibilityRangeEnd = 82.0f;
                    mi.VisibilityRangeEndMargin = 12.0f;
                }
            }

            foreach (Node child in cur.GetChildren())
            {
                stack.Push(child);
            }
        }
    }
}
