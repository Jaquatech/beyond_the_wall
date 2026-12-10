using System;
using System.Collections.Generic;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Icon category for major Lapland Frontier Points of Interest shown on the Minimap and World Map.
/// </summary>
public enum MapPoiKind
{
    TownHub = 0,
    ForestDen = 1,
    FrozenLake = 2,
    Watchtower = 3,
    BearWoods = 4,
    Mire = 5,
    SacredStones = 6,
    BossGate = 7,
    OccupiedCamp = 8
}

/// <summary>
/// Static metadata describing a named Point of Interest on the Lapland Frontier map.
/// </summary>
public sealed record MapPoiDefinition(
    string Id,
    string Name,
    string LevelLabel,
    string Description,
    Vector2 WorldXZ,
    MapPoiKind Kind,
    Color MarkerColor);

/// <summary>
/// Shared cartography service generating the cached hillshaded topographic map texture of the
/// Lapland Frontier, holding POI definitions, and managing the player's custom map waypoint pin.
/// </summary>
public static class WorldMapService
{
    public const float WorldMinX = -480f;
    public const float WorldMaxX = 480f;
    public const float WorldMinZ = -760f;
    public const float WorldMaxZ = 80f;

    public const float WorldWidth = WorldMaxX - WorldMinX;   // 960m (widened Lapland Frontier!)
    public const float WorldDepth = WorldMaxZ - WorldMinZ;   // 840m

    /// <summary>
    /// Maximum horizontal distance in meters within which live monsters show on the Minimap and World Map.
    /// </summary>
    public const float EnemyRadarRadiusMeters = 50.0f;

    /// <summary>
    /// Fog-of-War grid resolution across the widened 960m × 840m Act I Frontier (20m × 20m cells).
    /// </summary>
    public const int CurrentFogGridVersion = 2;
    public const int FogCols = 48;
    public const int FogRows = 42;
    public const int TotalFogCells = FogCols * FogRows;

    private static readonly bool[] ExploredGrid = new bool[TotalFogCells];
    private static Guid _syncedFogCharacterId = Guid.Empty;
    private static int _syncedExploredCount = -1;
    private static Image? _fogImage;
    private static ImageTexture? _fogTexture;
    private static bool _fogTextureDirty = true;

    private static readonly (Vector2 A, Vector2 B)[] Footpaths =
    {
        (new Vector2(0f, 0f), new Vector2(0f, -240f)),
        (new Vector2(0f, -240f), new Vector2(0f, -480f)),
        (new Vector2(0f, -480f), new Vector2(0f, -685f)),
        (new Vector2(0f, -18f), new Vector2(115f, -95f)),
        (new Vector2(115f, -95f), new Vector2(125f, -285f)),
        (new Vector2(125f, -285f), new Vector2(110f, -475f)),
        (new Vector2(110f, -475f), new Vector2(0f, -640f)),
        (new Vector2(0f, -18f), new Vector2(-95f, -135f)),
        (new Vector2(-95f, -135f), new Vector2(-135f, -295f)),
        (new Vector2(-135f, -295f), new Vector2(-95f, -455f)),
        (new Vector2(-95f, -455f), new Vector2(0f, -640f)),
        // Kultajoki Gold-Panning Dig spur north across the river bridge
        (new Vector2(235f, -152f), new Vector2(228f, -238f)),
        // Outer frontier trails leading far East & West to the 3 Occupied Outpost Camps
        (new Vector2(115f, -95f), new Vector2(235f, -152f)),
        (new Vector2(235f, -152f), new Vector2(328f, -195f)),
        (new Vector2(-135f, -295f), new Vector2(-248f, -324f)),
        (new Vector2(-248f, -324f), new Vector2(-333f, -345f)),
        (new Vector2(110f, -475f), new Vector2(232f, -496f)),
        (new Vector2(232f, -496f), new Vector2(323f, -515f))
    };

    public static IReadOnlyList<MapPoiDefinition> PointsOfInterest { get; } = new List<MapPoiDefinition>
    {
        new(
            "rovakyla",
            "Rovakylä Timber Village",
            "Safe Hub • Forge [F]",
            "Frontier timber homestead with the Blacksmith Forge (Salvage & Tempering), campfire, and training yard.",
            new Vector2(0f, 0f),
            MapPoiKind.TownHub,
            new Color(0.96f, 0.80f, 0.34f)),
        new(
            "ruska_grove",
            "Ruska Birch Grove & Wolf Den",
            "Lv 1–4",
            "Golden-orange autumn birch clearing and boulder den prowled by Rabid Timber Wolves.",
            new Vector2(115f, -95f),
            MapPoiKind.ForestDen,
            new Color(0.55f, 0.86f, 0.48f)),
        new(
            "inarinlampi",
            "Inarinlampi Frozen Tarn",
            "Lv 2–5",
            "Ice-sheeted Lapland lake, fishing pier, and lakeside cabin occupied by frontier poachers.",
            new Vector2(-125f, -145f),
            MapPoiKind.FrozenLake,
            new Color(0.48f, 0.86f, 0.98f)),
        new(
            "kainuu_tower",
            "Kainuu Watchtower Ruin",
            "Lv 5–9",
            "Crumbling stone watchtower on an eastern fell held by Outlaw Highwaymen and raiders.",
            new Vector2(125f, -285f),
            MapPoiKind.Watchtower,
            new Color(0.95f, 0.68f, 0.28f)),
        new(
            "kultajoki_gold",
            "Kultajoki Gold-Panning Dig",
            "Lv 4–7",
            "Riverbend gold-sluice claim seized by outlaw claim-jumpers north of the Kultajoki Bridge. Help Kultakaivaja Heikki reclaim his sluices for rare crafting ores & gems.",
            new Vector2(228f, -238f),
            MapPoiKind.Watchtower,
            new Color(1.0f, 0.84f, 0.28f)),
        new(
            "bear_woods",
            "Western Kontio Bear Woods",
            "Lv 7–9",
            "Deep western pine timberland and mossy dens inhabited by massive Kontio Grizzly Bears.",
            new Vector2(-135f, -295f),
            MapPoiKind.BearWoods,
            new Color(0.94f, 0.56f, 0.26f)),
        new(
            "mustaneva_mire",
            "Mustaneva Mire Boardwalks",
            "Lv 10–15",
            "Sunken peat bog crossed by wooden plank walkways, haunted by Ahma Wolverines and Virvatuli wisps.",
            new Vector2(-95f, -455f),
            MapPoiKind.Mire,
            new Color(0.68f, 0.58f, 0.96f)),
        new(
            "seita_circle",
            "Ancient Seita Stone Circle",
            "Lv 10–15",
            "Ring of seven glowing rune monoliths guarded by Louhi Frost-Cultists and Rime-Sworn Generals.",
            new Vector2(110f, -475f),
            MapPoiKind.SacredStones,
            new Color(0.42f, 0.90f, 0.96f)),
        new(
            "stronghold_kemijoki_mill",
            "Kemijoki Timber-Mill Camp",
            "Lv 7–9 • Outpost Camp",
            "Eastern logging & iron-smelting settlement overrun by 34 Kainuu Deserters and Camp Boss Rauta-Koura. Freeing the camp brings back its Blacksmith [F], Provisioner Shop [E], Personal Strongbox [B] & Waystone Portal! (Resets if defeated)",
            new Vector2(355f, -195f),
            MapPoiKind.OccupiedCamp,
            new Color(1.0f, 0.44f, 0.24f)),
        new(
            "stronghold_tornio_wharf",
            "Tornio Fjord-Wharf Camp",
            "Lv 11–13 • Outpost Camp",
            "Far-western palisaded fur-trapper settlement seized by 36 Norse Fjord-Raiders and Camp Boss Jarl Skarde Iron-Keel. Freeing the camp unlocks its Blacksmith [F], Fur-Trader Shop [E], Personal Strongbox [B] & Waystone Portal! (Resets if defeated)",
            new Vector2(-360f, -345f),
            MapPoiKind.OccupiedCamp,
            new Color(1.0f, 0.44f, 0.24f)),
        new(
            "stronghold_pohjanmaa_mine",
            "Pohjanmaa Iron-Mine Stronghold",
            "Lv 15–18 • Outpost Camp",
            "Northern bog-iron quarry conquered by 38 Louhi Cultists, Draugr Berserkers, and Camp Boss Kalma-Vouti Korpi. Freeing the stronghold restores its Master-Smith [F], Quartermaster Shop [E], Personal Strongbox [B] & Waystone Portal! (Resets if defeated)",
            new Vector2(350f, -515f),
            MapPoiKind.OccupiedCamp,
            new Color(1.0f, 0.44f, 0.24f)),
        new(
            "stronghold_kemitunturi_warfort",
            "Kemi-Tunturi Permafrost Warfort",
            "Lv 17–20 • Large Warfort",
            "Massive northwestern permafrost citadel held by 60 Louhi Cultists, Frost Trolls, Banshees, and Frost Giant War-Chief Pakkanen-Jarl. Wizards hold the inner courtyard—breach the gate to liberate its Master-Smith [F], Shop [E], Strongbox [B] & Waystone Portal!",
            new Vector2(-340f, -565f),
            MapPoiKind.OccupiedCamp,
            new Color(1.0f, 0.36f, 0.22f)),
        new(
            "stronghold_lansikallio_bandits",
            "Länsikallio Bandit Stockade",
            "Lv 3–5 • Bandit Camp",
            "Southwestern timber stockade occupied by 18 pillagers and Kettu-Kalle. Clear the camp to unlock its Forge [F], Shop [E], Strongbox [B] & Waystone Portal!",
            new Vector2(-295f, -95f),
            MapPoiKind.OccupiedCamp,
            new Color(1.0f, 0.56f, 0.28f)),
        new(
            "stronghold_itakorpi_pillagers",
            "Itäkorpi Pillager Camp",
            "Lv 3–5 • Bandit Camp",
            "Southeastern woodland camp overrun by 18 raiders and Rauta-Reijo. Clear the camp to unlock its Forge [F], Shop [E], Strongbox [B] & Waystone Portal!",
            new Vector2(295f, -85f),
            MapPoiKind.OccupiedCamp,
            new Color(1.0f, 0.56f, 0.28f)),
        new(
            "gate_crucible",
            "Routamuuri Gate Crucible",
            "Lv 16–20 • BOSS",
            "Permafrost arena before the Iron Gates of the Great Wall. Defeat Vorna, the Iron-Antlered Warden (Lv 20) to unseal the North.",
            new Vector2(0f, -685f),
            MapPoiKind.BossGate,
            new Color(1.0f, 0.32f, 0.34f))
    };

    private static ImageTexture? _cachedMapTexture;

    /// <summary>
    /// Player-placed custom navigation waypoint on the XZ plane, or <see langword="null"/> when cleared.
    /// </summary>
    public static Vector2? CustomWaypointXZ { get; private set; }

    /// <summary>
    /// Raised when <see cref="CustomWaypointXZ"/> is placed or cleared.
    /// </summary>
    public static event Action? WaypointChanged;

    public static void SetCustomWaypoint(Vector2? worldXZ)
    {
        CustomWaypointXZ = worldXZ;
        WaypointChanged?.Invoke();
    }

    /// <summary>
    /// Synchronizes the in-memory Fog-of-War grid with <paramref name="character"/> and guarantees
    /// Rovakylä Village's starting area is revealed.
    /// </summary>
    public static void SyncCharacterFog(CharacterSaveData? character)
    {
        if (character is null)
        {
            return;
        }

        character.ExploredMapCells ??= new List<int>();

        // Migrate legacy 25x42 (-248..+248) fog saves seamlessly into the widened 48x42 (-480..+480) grid!
        if (character.FogGridVersion < CurrentFogGridVersion)
        {
            const int oldCols = 25;
            const float oldMinX = -248f;
            const float oldWidth = 496f;
            var migrated = new HashSet<int>();
            foreach (int oldIdx in character.ExploredMapCells)
            {
                if (oldIdx < 0 || oldIdx >= oldCols * FogRows)
                {
                    continue;
                }
                int r = oldIdx / oldCols;
                int oldC = oldIdx % oldCols;
                float worldX = oldMinX + ((oldC + 0.5f) / oldCols) * oldWidth;
                int newC = Math.Clamp((int)MathF.Floor(((worldX - WorldMinX) / WorldWidth) * FogCols), 0, FogCols - 1);
                migrated.Add((r * FogCols) + newC);
            }
            character.ExploredMapCells = new List<int>(migrated);
            character.FogGridVersion = CurrentFogGridVersion;
            _syncedFogCharacterId = Guid.Empty;
        }

        if (_syncedFogCharacterId == character.CharacterId && _syncedExploredCount == character.ExploredMapCells.Count)
        {
            return;
        }

        Array.Clear(ExploredGrid, 0, ExploredGrid.Length);
        foreach (int idx in character.ExploredMapCells)
        {
            if (idx >= 0 && idx < TotalFogCells)
            {
                ExploredGrid[idx] = true;
            }
        }

        _syncedFogCharacterId = character.CharacterId;
        _fogTextureDirty = true;

        // Always start with Rovakylä Timber Village & immediate crossroad revealed (~58m radius)
        RevealAround(character, Vector2.Zero, 58f);
        _syncedExploredCount = character.ExploredMapCells.Count;
    }

    /// <summary>
    /// Reveals Fog-of-War cells within <paramref name="radiusMeters"/> around <paramref name="worldPos"/>.
    /// </summary>
    public static void RevealAround(Vector3 worldPos, float radiusMeters = 58f)
    {
        if (GameSession.Instance?.ActiveCharacter is { } character)
        {
            SyncCharacterFog(character);
            RevealAround(character, new Vector2(worldPos.X, worldPos.Z), radiusMeters);
        }
    }

    private static void RevealAround(CharacterSaveData character, Vector2 centerXZ, float radiusMeters)
    {
        float cellW = WorldWidth / FogCols;
        float cellH = WorldDepth / FogRows;
        float rSq = radiusMeters * radiusMeters;

        int minCol = Math.Clamp((int)MathF.Floor((centerXZ.X - radiusMeters - WorldMinX) / cellW), 0, FogCols - 1);
        int maxCol = Math.Clamp((int)MathF.Floor((centerXZ.X + radiusMeters - WorldMinX) / cellW), 0, FogCols - 1);
        int minRow = Math.Clamp((int)MathF.Floor((centerXZ.Y - radiusMeters - WorldMinZ) / cellH), 0, FogRows - 1);
        int maxRow = Math.Clamp((int)MathF.Floor((centerXZ.Y + radiusMeters - WorldMinZ) / cellH), 0, FogRows - 1);

        bool discoveredAny = false;
        for (int r = minRow; r <= maxRow; r++)
        {
            float cz = WorldMinZ + (r + 0.5f) * cellH;
            for (int c = minCol; c <= maxCol; c++)
            {
                int idx = r * FogCols + c;
                if (ExploredGrid[idx])
                {
                    continue;
                }

                float cx = WorldMinX + (c + 0.5f) * cellW;
                float dx = cx - centerXZ.X;
                float dz = cz - centerXZ.Y;
                if ((dx * dx) + (dz * dz) <= rSq)
                {
                    ExploredGrid[idx] = true;
                    character.ExploredMapCells.Add(idx);
                    discoveredAny = true;
                }
            }
        }

        if (discoveredAny)
        {
            _syncedExploredCount = character.ExploredMapCells.Count;
            _fogTextureDirty = true;
        }
    }

    /// <summary>
    /// Returns true if the specified world <c>(X, Z)</c> coordinate has been uncovered on the active character's map.
    /// </summary>
    public static bool IsWorldXZExplored(Vector2 worldXZ)
    {
        SyncCharacterFog(GameSession.Instance?.ActiveCharacter);
        int col = Math.Clamp((int)MathF.Floor(((worldXZ.X - WorldMinX) / WorldWidth) * FogCols), 0, FogCols - 1);
        int row = Math.Clamp((int)MathF.Floor(((worldXZ.Y - WorldMinZ) / WorldDepth) * FogRows), 0, FogRows - 1);
        return ExploredGrid[row * FogCols + col];
    }

    /// <summary>
    /// Returns percentage (<c>0..100</c>) of the Lapland Frontier map uncovered by the active hero.
    /// </summary>
    public static int GetExploredPercentage()
    {
        CharacterSaveData? c = GameSession.Instance?.ActiveCharacter;
        if (c is null)
        {
            return 0;
        }

        SyncCharacterFog(c);
        return Math.Clamp(Mathf.RoundToInt((c.ExploredMapCells.Count / (float)TotalFogCells) * 100f), 1, 100);
    }

    /// <summary>
    /// Returns a GPU-cached <c>25 × 42</c> soft-edged Fog-of-War overlay texture updated only when new cells are discovered.
    /// </summary>
    public static ImageTexture? GetOrCreateFogTexture()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        SyncCharacterFog(GameSession.Instance?.ActiveCharacter);

        if (_fogImage is null)
        {
            _fogImage = Image.CreateEmpty(FogCols, FogRows, useMipmaps: false, Image.Format.Rgba8);
            _fogTextureDirty = true;
        }

        if (_fogTextureDirty || _fogTexture is null || !GodotObject.IsInstanceValid(_fogTexture))
        {
            Color clear = new(0f, 0f, 0f, 0f);
            Color fringeFog = new(0.035f, 0.04f, 0.052f, 0.68f);
            Color deepFog = new(0.030f, 0.034f, 0.045f, 0.96f);

            for (int r = 0; r < FogRows; r++)
            {
                for (int c = 0; c < FogCols; c++)
                {
                    if (ExploredGrid[r * FogCols + c])
                    {
                        _fogImage.SetPixel(c, r, clear);
                        continue;
                    }

                    bool touchesExplored =
                        (c > 0 && ExploredGrid[r * FogCols + (c - 1)]) ||
                        (c + 1 < FogCols && ExploredGrid[r * FogCols + (c + 1)]) ||
                        (r > 0 && ExploredGrid[(r - 1) * FogCols + c]) ||
                        (r + 1 < FogRows && ExploredGrid[(r + 1) * FogCols + c]);

                    _fogImage.SetPixel(c, r, touchesExplored ? fringeFog : deepFog);
                }
            }

            if (_fogTexture is null || !GodotObject.IsInstanceValid(_fogTexture))
            {
                _fogTexture = ImageTexture.CreateFromImage(_fogImage);
            }
            else
            {
                _fogTexture.Update(_fogImage);
            }

            _fogTextureDirty = false;
        }

        return _fogTexture;
    }

    /// <summary>
    /// Converts 3D world coordinates into normalized <c>[0..1]</c> map UV coordinates
    /// (<c>U = West..East</c>, <c>V = North(-760)..South(+80)</c>).
    /// </summary>
    public static Vector2 WorldToMapUv(Vector3 worldPos)
    {
        return WorldXZToMapUv(new Vector2(worldPos.X, worldPos.Z));
    }

    public static Vector2 WorldXZToMapUv(Vector2 worldXZ)
    {
        float u = (worldXZ.X - WorldMinX) / WorldWidth;
        float v = (worldXZ.Y - WorldMinZ) / WorldDepth;
        return new Vector2(Mathf.Clamp(u, 0f, 1f), Mathf.Clamp(v, 0f, 1f));
    }

    /// <summary>
    /// Converts normalized <c>[0..1]</c> map UV coordinates back into world <c>(X, Z)</c> coordinates.
    /// </summary>
    public static Vector2 MapUvToWorldXZ(Vector2 uv)
    {
        float x = WorldMinX + Mathf.Clamp(uv.X, 0f, 1f) * WorldWidth;
        float z = WorldMinZ + Mathf.Clamp(uv.Y, 0f, 1f) * WorldDepth;
        return new Vector2(x, z);
    }

    /// <summary>
    /// Returns (and lazily generates) the shaded topographic map texture for the Lapland Frontier.
    /// Returns <see langword="null"/> in headless CLI mode when no GPU rendering device exists.
    /// </summary>
    public static ImageTexture? GetOrCreateMapTexture()
    {
        if (RenderingServer.GetRenderingDevice() is null)
        {
            return null;
        }

        if (_cachedMapTexture is not null && GodotObject.IsInstanceValid(_cachedMapTexture))
        {
            return _cachedMapTexture;
        }

        LaplandWorldBuilder? world = LaplandWorldBuilder.Instance;
        const int texW = 480;
        const int texH = 420;
        Image img = Image.CreateEmpty(texW, texH, useMipmaps: false, Image.Format.Rgba8);

        Vector2 sunDir = new Vector2(-0.65f, -0.76f).Normalized();

        for (int py = 0; py < texH; py++)
        {
            float v = py / (float)(texH - 1);
            float wz = WorldMinZ + v * WorldDepth;

            for (int px = 0; px < texW; px++)
            {
                float u = px / (float)(texW - 1);
                float wx = WorldMinX + u * WorldWidth;

                float h = world?.SampleLaplandHeight(wx, wz) ?? 0f;
                float hx = world?.SampleLaplandHeight(wx + 2.5f, wz) ?? h;
                float hz = world?.SampleLaplandHeight(wx, wz + 2.5f) ?? h;

                // Biome base palette
                Color col;
                float tarnDist = new Vector2(wx + 125f, wz + 145f).Length();
                float riverDist = MathF.Abs(wz - LaplandWorldBuilder.GetRiverCenterZ(wx));
                if (tarnDist < 25f && h < -0.25f)
                {
                    // Frozen Inarinlampi lake ice
                    col = new Color(0.36f, 0.62f, 0.78f);
                }
                else if (riverDist < 7.8f)
                {
                    // Kultajoki meandering river & bridge crossings
                    float pathCross = DistanceToFootpath(new Vector2(wx, wz));
                    col = pathCross < 3.6f
                        ? new Color(0.62f, 0.46f, 0.28f)
                        : new Color(0.24f, 0.54f, 0.74f);
                }
                else if (wz < -721f && wz > -731f)
                {
                    // The Great Routamuuri Wall across the North
                    col = MathF.Abs(wx) < 9f
                        ? new Color(0.32f, 0.84f, 0.96f) // Iron Gate runes
                        : new Color(0.11f, 0.12f, 0.15f);
                }
                else if (wz < -220f || h > 6.5f)
                {
                    // Snowy Lapland fells & northern permafrost tundra
                    float snowMix = Mathf.Clamp((-wz - 140f) / 360f, 0f, 1f);
                    col = new Color(0.32f, 0.38f, 0.34f).Lerp(
                        new Color(0.76f, 0.82f, 0.88f),
                        MathF.Max(snowMix, Mathf.Clamp((h - 5.5f) / 6.5f, 0f, 1f)));
                }
                else
                {
                    // Frosted early-winter clearings & Ruska birch groves
                    float ruska = Mathf.Clamp((wx + 60f) / 260f, 0f, 1f) * Mathf.Clamp((wz + 220f) / 220f, 0f, 1f);
                    Color baseMoss = new Color(0.32f, 0.40f, 0.32f).Lerp(new Color(0.46f, 0.40f, 0.26f), ruska * 0.55f);
                    float southFrost = (MathF.Sin(wx * 0.048f + 0.7f) * MathF.Cos(wz * 0.044f - 0.5f) * 0.5f + 0.5f) * 0.42f;
                    col = baseMoss.Lerp(new Color(0.70f, 0.76f, 0.82f), southFrost);
                }

                // Footpaths overlay
                float pathDist = DistanceToFootpath(new Vector2(wx, wz));
                if (pathDist < 4.5f)
                {
                    float pathBlend = 1.0f - (pathDist / 4.5f);
                    col = col.Lerp(new Color(0.56f, 0.48f, 0.34f), pathBlend * 0.78f);
                }

                // Directional relief hillshading
                Vector2 grad = new((hx - h) / 2.5f, (hz - h) / 2.5f);
                float shade = Mathf.Clamp(1.0f - grad.Dot(sunDir) * 0.38f, 0.68f, 1.28f);
                col = new Color(
                    Mathf.Clamp(col.R * shade, 0f, 1f),
                    Mathf.Clamp(col.G * shade, 0f, 1f),
                    Mathf.Clamp(col.B * shade, 0f, 1f),
                    1.0f);

                // Subtle topographic contour lines every 4m
                float contourMod = MathF.Abs((h + 20f) % 4.0f);
                if (contourMod < 0.22f && tarnDist >= 25f)
                {
                    col = col.Darkened(0.16f);
                }

                img.SetPixel(px, py, col);
            }
        }

        _cachedMapTexture = ImageTexture.CreateFromImage(img);
        return _cachedMapTexture;
    }

    public static void DrawPoiGlyph(CanvasItem canvas, Vector2 pos, MapPoiKind kind, Color color, float radius)
    {
        Color dark = new(0.05f, 0.06f, 0.08f, 0.92f);
        canvas.DrawCircle(pos, radius + 2.0f, dark);

        switch (kind)
        {
            case MapPoiKind.TownHub:
                // Golden camp shield/house
                Vector2[] house =
                {
                    pos + new Vector2(0f, -radius),
                    pos + new Vector2(radius, -radius * 0.1f),
                    pos + new Vector2(radius * 0.75f, radius * 0.9f),
                    pos + new Vector2(-radius * 0.75f, radius * 0.9f),
                    pos + new Vector2(-radius, -radius * 0.1f)
                };
                canvas.DrawColoredPolygon(house, color);
                break;

            case MapPoiKind.BossGate:
                // Crimson horned boss crown/diamond
                Vector2[] boss =
                {
                    pos + new Vector2(0f, -radius * 1.2f),
                    pos + new Vector2(radius * 1.1f, 0f),
                    pos + new Vector2(0f, radius * 1.2f),
                    pos + new Vector2(-radius * 1.1f, 0f)
                };
                canvas.DrawColoredPolygon(boss, color);
                canvas.DrawCircle(pos, radius * 0.38f, UiThemeHelper.PaleGoldText);
                break;

            case MapPoiKind.OccupiedCamp:
                // Fortified palisade shield / bastion emblem (red/orange when occupied, emerald-gold when liberated!)
                Vector2[] bastion =
                {
                    pos + new Vector2(-radius * 0.95f, -radius * 0.85f),
                    pos + new Vector2(radius * 0.95f, -radius * 0.85f),
                    pos + new Vector2(radius * 0.95f, radius * 0.25f),
                    pos + new Vector2(0f, radius * 1.15f),
                    pos + new Vector2(-radius * 0.95f, radius * 0.25f)
                };
                canvas.DrawColoredPolygon(bastion, color);
                canvas.DrawPolyline(new[]
                {
                    bastion[0], bastion[1], bastion[2], bastion[3], bastion[4], bastion[0]
                }, UiThemeHelper.PaleGoldText, 1.4f);
                canvas.DrawCircle(pos + new Vector2(0f, -radius * 0.1f), radius * 0.28f, dark);
                break;

            case MapPoiKind.FrozenLake:
            case MapPoiKind.SacredStones:
                canvas.DrawCircle(pos, radius * 0.9f, color);
                canvas.DrawArc(pos, radius * 0.9f, 0f, Mathf.Tau, 16, UiThemeHelper.PaleGoldText, 1.4f);
                break;

            default:
                Vector2[] diamond =
                {
                    pos + new Vector2(0f, -radius),
                    pos + new Vector2(radius, 0f),
                    pos + new Vector2(0f, radius),
                    pos + new Vector2(-radius, 0f)
                };
                canvas.DrawColoredPolygon(diamond, color);
                break;
        }
    }

    private static float DistanceToFootpath(Vector2 p)
    {
        float best = float.MaxValue;
        foreach (var (a, b) in Footpaths)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            float t = lenSq > 0.001f ? Mathf.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f) : 0f;
            float d = p.DistanceTo(a + ab * t);
            if (d < best)
            {
                best = d;
            }
        }
        return best;
    }
}
