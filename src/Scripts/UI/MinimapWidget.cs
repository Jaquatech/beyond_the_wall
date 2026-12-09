using System;
using BeyondTheWall.Core.Models;
using BeyondTheWall.Core.RPG;
using BeyondTheWall.Gameplay.Enemies;
using BeyondTheWall.Gameplay.Player;
using BeyondTheWall.Gameplay.World;
using Godot;

namespace BeyondTheWall.UI;

/// <summary>
/// Lower-left HUD Minimap Radar displaying local hillshaded terrain, live threat-colored enemies,
/// Elite/Boss markers, dropped equipment stars, POIs, Deathstone direction, and Custom Waypoint direction.
/// </summary>
public partial class MinimapWidget : PanelContainer
{
    public event Action? OpenFullMapRequested;

    private static readonly float[] ZoomRangesMeters = { 85f, 135f, 210f };
    private const float RedrawIntervalSeconds = 0.083f;

    private RadarCanvas _canvas = null!;
    private Label _coordsLabel = null!;
    private int _zoomIndex = 1; // Default 135m radius
    private float _redrawAccum = RedrawIntervalSeconds;

    /// <inheritdoc />
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(222f, 252f);

        SetAnchorsPreset(LayoutPreset.BottomLeft);
        OffsetLeft = 18f;
        OffsetRight = 240f;
        OffsetTop = -270f;
        OffsetBottom = -18f;

        AddThemeStyleboxOverride(
            "panel",
            UiThemeHelper.CreatePanelStyle(UiThemeHelper.ObsidianBg, UiThemeHelper.BronzeBorder, 2, 5, 8, 7));

        BuildLayout();
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        _redrawAccum += (float)delta;
        if (_redrawAccum < RedrawIntervalSeconds)
        {
            return;
        }
        _redrawAccum = 0f;

        if (PlayerController3D.Instance is { } player)
        {
            Vector3 p = player.GlobalPosition;
            if (ChallengeDungeonService.IsPlayerInsideDungeon && ChallengeDungeonService.ActivePlan is { } riftPlan)
            {
                _coordsLabel.Text =
                    $"❖ Rift Lv {riftPlan.AreaLevel} ({Mathf.RoundToInt(p.X - ChallengeDungeonArena3D.ArenaCenterX)}, {Mathf.RoundToInt(p.Z - ChallengeDungeonArena3D.ArenaCenterZ)})";
            }
            else
            {
                string wpSuffix = "";
                if (WorldMapService.CustomWaypointXZ is { } wp)
                {
                    float d = new Vector2(p.X - wp.X, p.Z - wp.Y).Length();
                    wpSuffix = $" • Pin {Mathf.RoundToInt(d)}m";
                }
                _coordsLabel.Text = $"({Mathf.RoundToInt(p.X)}, {Mathf.RoundToInt(p.Z)}){wpSuffix}";
            }
        }

        _canvas.QueueRedraw();
    }

    private void BuildLayout()
    {
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        AddChild(vbox);

        // Top header bar: N/Map button + Zoom -/+
        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 4);
        vbox.AddChild(headerRow);

        var openMapBtn = new Button
        {
            Text = "[M] World Map",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 24f)
        };
        UiThemeHelper.ApplyButtonTheme(openMapBtn, fontSize: 11);
        openMapBtn.Pressed += () => OpenFullMapRequested?.Invoke();
        headerRow.AddChild(openMapBtn);

        var zoomInBtn = new Button { Text = "+", CustomMinimumSize = new Vector2(24f, 24f) };
        UiThemeHelper.ApplyButtonTheme(zoomInBtn, fontSize: 12);
        zoomInBtn.Pressed += () =>
        {
            _zoomIndex = Math.Max(0, _zoomIndex - 1);
            _redrawAccum = RedrawIntervalSeconds;
        };
        headerRow.AddChild(zoomInBtn);

        var zoomOutBtn = new Button { Text = "-", CustomMinimumSize = new Vector2(24f, 24f) };
        UiThemeHelper.ApplyButtonTheme(zoomOutBtn, fontSize: 12);
        zoomOutBtn.Pressed += () =>
        {
            _zoomIndex = Math.Min(ZoomRangesMeters.Length - 1, _zoomIndex + 1);
            _redrawAccum = RedrawIntervalSeconds;
        };
        headerRow.AddChild(zoomOutBtn);

        _canvas = new RadarCanvas(this)
        {
            CustomMinimumSize = new Vector2(202f, 192f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ClipContents = true
        };
        vbox.AddChild(_canvas);

        _coordsLabel = UiThemeHelper.CreateStyledLabel("(0, 0)", UiThemeHelper.MutedText, 11);
        _coordsLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vbox.AddChild(_coordsLabel);
    }

    private float CurrentRadiusMeters => ZoomRangesMeters[_zoomIndex];

    private sealed partial class RadarCanvas : Control
    {
        private readonly MinimapWidget _owner;

        public RadarCanvas(MinimapWidget owner)
        {
            _owner = owner;
            MouseFilter = MouseFilterEnum.Stop;
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                _owner.OpenFullMapRequested?.Invoke();
                AcceptEvent();
            }
        }

        public override void _Draw()
        {
            Rect2 rect = new(Vector2.Zero, Size);
            DrawRect(rect, new Color(0.06f, 0.08f, 0.09f, 1f), true);

            PlayerController3D? player = PlayerController3D.Instance;
            Vector2 centerPx = rect.Size * 0.5f;
            Vector2 playerXZ = player is not null
                ? new Vector2(player.GlobalPosition.X, player.GlobalPosition.Z)
                : Vector2.Zero;

            float radiusMeters = _owner.CurrentRadiusMeters;
            float pxPerMeter = (Mathf.Min(rect.Size.X, rect.Size.Y) * 0.5f) / radiusMeters;
            ChallengeDungeonArena3D? activeArena = ChallengeDungeonService.IsPlayerInsideDungeon
                ? ChallengeDungeonService.ActiveArena
                : null;
            bool inDungeon = activeArena is not null && IsInstanceValid(activeArena);

            // 1. Cropped Topographic Terrain Sub-Rect (Overworld or Isolated Elder Challenge Pocket Map)
            ImageTexture? mapTex = inDungeon
                ? activeArena!.GetOrBuildMinimapTexture()
                : WorldMapService.GetOrCreateMapTexture();
            ImageTexture? fogTex = inDungeon
                ? activeArena!.GetOrUpdateFogTexture()
                : WorldMapService.GetOrCreateFogTexture();
            float mapMinX = inDungeon
                ? ChallengeDungeonArena3D.ArenaCenterX - ChallengeDungeonArena3D.ArenaHalfExtent
                : WorldMapService.WorldMinX;
            float mapMinZ = inDungeon
                ? ChallengeDungeonArena3D.ArenaCenterZ - ChallengeDungeonArena3D.ArenaHalfExtent
                : WorldMapService.WorldMinZ;
            float mapWidth = inDungeon
                ? ChallengeDungeonArena3D.ArenaHalfExtent * 2f
                : WorldMapService.WorldWidth;
            float mapDepth = inDungeon
                ? ChallengeDungeonArena3D.ArenaHalfExtent * 2f
                : WorldMapService.WorldDepth;

            if (mapTex is not null)
            {
                Vector2 texSize = mapTex.GetSize();
                Vector2 halfWorldSpan = new(
                    (rect.Size.X * 0.5f) / pxPerMeter,
                    (rect.Size.Y * 0.5f) / pxPerMeter);

                Vector2 uvMin = new(
                    (playerXZ.X - halfWorldSpan.X - mapMinX) / mapWidth,
                    (playerXZ.Y - halfWorldSpan.Y - mapMinZ) / mapDepth);
                Vector2 uvMax = new(
                    (playerXZ.X + halfWorldSpan.X - mapMinX) / mapWidth,
                    (playerXZ.Y + halfWorldSpan.Y - mapMinZ) / mapDepth);

                // Clamp source rect safely within texture bounds
                float dstLeft = 0f;
                float dstTop = 0f;
                float dstRight = rect.Size.X;
                float dstBottom = rect.Size.Y;

                if (uvMin.X < 0f) { dstLeft = (-uvMin.X / (uvMax.X - uvMin.X)) * rect.Size.X; uvMin.X = 0f; }
                if (uvMax.X > 1f) { dstRight = rect.Size.X - ((uvMax.X - 1f) / (uvMax.X - uvMin.X)) * rect.Size.X; uvMax.X = 1f; }
                if (uvMin.Y < 0f) { dstTop = (-uvMin.Y / (uvMax.Y - uvMin.Y)) * rect.Size.Y; uvMin.Y = 0f; }
                if (uvMax.Y > 1f) { dstBottom = rect.Size.Y - ((uvMax.Y - 1f) / (uvMax.Y - uvMin.Y)) * rect.Size.Y; uvMax.Y = 1f; }

                if (dstRight > dstLeft + 1f && dstBottom > dstTop + 1f && uvMax.X > uvMin.X && uvMax.Y > uvMin.Y)
                {
                    Rect2 srcRect = new(
                        uvMin.X * texSize.X,
                        uvMin.Y * texSize.Y,
                        (uvMax.X - uvMin.X) * texSize.X,
                        (uvMax.Y - uvMin.Y) * texSize.Y);
                    Rect2 dstRect = new(dstLeft, dstTop, dstRight - dstLeft, dstBottom - dstTop);
                    DrawTextureRectRegion(mapTex, dstRect, srcRect);

                    if (fogTex is not null)
                    {
                        Vector2 fogSize = fogTex.GetSize();
                        Rect2 fogSrc = new(
                            uvMin.X * fogSize.X,
                            uvMin.Y * fogSize.Y,
                            (uvMax.X - uvMin.X) * fogSize.X,
                            (uvMax.Y - uvMin.Y) * fogSize.Y);
                        DrawTextureRectRegion(fogTex, dstRect, fogSrc);
                    }
                }
            }

            if (inDungeon && activeArena is not null)
            {
                Vector2 halfRadar = rect.Size * 0.5f - new Vector2(9f, 9f);
                if (activeArena.IsBossAlive && activeArena.BossSanctumDiscovered)
                {
                    Vector2 bossXZ = new(activeArena.BossSanctumWorldPosition.X, activeArena.BossSanctumWorldPosition.Z);
                    Vector2 bp = ClampToRadarEdge(centerPx, (bossXZ - playerXZ) * pxPerMeter, halfRadar);
                    WorldMapService.DrawPoiGlyph(this, bp, MapPoiKind.SacredStones, UiThemeHelper.GoldAccent, 6.2f);
                }

                if (ChallengeDungeonService.IsVictoryReturnReady)
                {
                    Vector2 exitXZ = new(activeArena.ExitPortalWorldPosition.X, activeArena.ExitPortalWorldPosition.Z);
                    Vector2 ep = ClampToRadarEdge(centerPx, (exitXZ - playerXZ) * pxPerMeter, halfRadar);
                    DrawCircle(ep, 6.0f, new Color(0.05f, 0.10f, 0.08f, 0.96f));
                    DrawArc(ep, 6.0f, 0f, Mathf.Tau, 16, UiThemeHelper.GoldAccent, 2.0f);
                    DrawCircle(ep, 2.5f, UiThemeHelper.CraftedCyan);

                    Vector2 stashXZ = new(activeArena.VictoryStashWorldPosition.X, activeArena.VictoryStashWorldPosition.Z);
                    Vector2 sp = ClampToRadarEdge(centerPx, (stashXZ - playerXZ) * pxPerMeter, halfRadar);
                    DrawRect(new Rect2(sp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), new Color(0.06f, 0.05f, 0.03f, 0.95f), true);
                    DrawRect(new Rect2(sp - new Vector2(4.5f, 3.5f), new Vector2(9f, 7f)), UiThemeHelper.GoldAccent, false, 1.6f);
                }
            }

            // 2. POIs, Roadside Waystone Signposts & Quest NPC (! / ?) Markers within radar view
            if (!inDungeon && LaplandWorldBuilder.Instance is { } worldBuilder)
            {
                // Rovakylä Town Portal Arch on Minimap
                Vector2 portalXZ = new(worldBuilder.PortalWorldPosition.X, worldBuilder.PortalWorldPosition.Z);
                Vector2 pp = centerPx + (portalXZ - playerXZ) * pxPerMeter;
                if (rect.Grow(-5f).HasPoint(pp))
                {
                    DrawCircle(pp, 5.2f, new Color(0.04f, 0.08f, 0.12f, 0.95f));
                    DrawArc(pp, 5.2f, 0f, Mathf.Tau, 16, UiThemeHelper.CraftedCyan, 1.8f);
                    DrawCircle(pp, 2.0f, UiThemeHelper.CraftedCyan);
                }

                // Rovakylä Elder Challenge Rift Portal Arch on Minimap
                Vector2 elderXZ = new(worldBuilder.ElderPortalWorldPosition.X, worldBuilder.ElderPortalWorldPosition.Z);
                Vector2 epp = centerPx + (elderXZ - playerXZ) * pxPerMeter;
                if (rect.Grow(-5f).HasPoint(epp))
                {
                    Color elderCol = ChallengeDungeonService.IsPortalOpen
                        ? new Color(1.0f, 0.54f, 0.92f)
                        : new Color(0.95f, 0.68f, 0.30f);
                    DrawCircle(epp, 5.0f, new Color(0.08f, 0.04f, 0.10f, 0.95f));
                    DrawArc(epp, 5.0f, 0f, Mathf.Tau, 16, elderCol, 1.8f);
                    DrawCircle(epp, 2.0f, elderCol);
                }

                // Roadside Signposts (T-post + glowing cyan-gold signboard icon)
                foreach (LaplandWorldBuilder.RoadsideSignpostInfo sign in worldBuilder.RoadsideSignposts)
                {
                    if (sign.IsTownCrossroad)
                    {
                        continue;
                    }
                    Vector2 signXZ = new(sign.WorldPosition.X, sign.WorldPosition.Z);
                    Vector2 sp = centerPx + (signXZ - playerXZ) * pxPerMeter;
                    if (!rect.Grow(-5f).HasPoint(sp))
                    {
                        continue;
                    }
                    DrawCircle(sp, 5.6f, new Color(0.04f, 0.06f, 0.09f, 0.95f));
                    DrawArc(sp, 5.6f, 0f, Mathf.Tau, 14, UiThemeHelper.CraftedCyan, 1.5f);
                    DrawLine(sp + new Vector2(0f, -3.5f), sp + new Vector2(0f, 3.8f), UiThemeHelper.PaleGoldText, 1.6f);
                    DrawRect(new Rect2(sp + new Vector2(-3.6f, -3.2f), new Vector2(7.2f, 3.4f)), UiThemeHelper.GoldAccent, true);
                }
            }

            if (!inDungeon)
            {
                foreach (MapPoiDefinition poi in WorldMapService.PointsOfInterest)
                {
                    if (!WorldMapService.IsWorldXZExplored(poi.WorldXZ) &&
                        poi.Kind is not MapPoiKind.TownHub and not MapPoiKind.OccupiedCamp)
                    {
                        continue;
                    }

                    Vector2 p = centerPx + (poi.WorldXZ - playerXZ) * pxPerMeter;
                    if (rect.Grow(-4f).HasPoint(p))
                    {
                        Color col = poi.Kind == MapPoiKind.OccupiedCamp
                            ? (GameSession.Instance?.ActiveCharacter?.LiberatedStrongholdIds?.Contains(poi.Id) == true
                                ? UiThemeHelper.SuccessGreen
                                : new Color(1.0f, 0.38f, 0.24f))
                            : poi.MarkerColor;
                        WorldMapService.DrawPoiGlyph(this, p, poi.Kind, col, 4.8f);
                    }
                }

                CharacterSaveData? activeChar = GameSession.Instance?.ActiveCharacter;
                Font miniFont = ThemeDB.FallbackFont;
                foreach (NpcDefinition npc in QuestCatalog.Npcs)
                {
                    NpcQuestMarkerKind marker = QuestService.GetNpcMarkerState(activeChar, npc.NpcId);
                    if (marker == NpcQuestMarkerKind.None)
                    {
                        continue;
                    }

                    Vector2 p = centerPx + (npc.WorldXZ - playerXZ) * pxPerMeter;
                    if (!rect.Grow(-6f).HasPoint(p) && marker != NpcQuestMarkerKind.ReadyToTurnIn)
                    {
                        continue;
                    }

                    Vector2 clamped = ClampToRadarEdge(centerPx, (npc.WorldXZ - playerXZ) * pxPerMeter, rect.Size * 0.5f - new Vector2(9f, 9f));
                    string sym = marker == NpcQuestMarkerKind.ReadyToTurnIn ? "?" : marker == NpcQuestMarkerKind.AvailableQuest ? "!" : "…";
                    Color col = marker == NpcQuestMarkerKind.ReadyToTurnIn
                        ? new Color(0.50f, 0.98f, 0.58f)
                        : marker == NpcQuestMarkerKind.AvailableQuest
                            ? new Color(1.0f, 0.86f, 0.24f)
                            : new Color(0.75f, 0.80f, 0.88f);
                    DrawCircle(clamped, 6.2f, new Color(0.04f, 0.05f, 0.07f, 0.92f));
                    DrawString(miniFont, clamped + new Vector2(-3.2f, 4.2f), sym, HorizontalAlignment.Left, -1f, 12, col);
                }
            }

            // 3. Dropped Equipment Stars & Unopened Runic Treasure Caches
            if (GetTree() is { } tree)
            {
                foreach (Node n in tree.GetNodesInGroup("runic_caches"))
                {
                    if (n is RunicCache3D cache && IsInstanceValid(cache) && !cache.IsOpenedForActiveHero)
                    {
                        if (inDungeon && (!activeArena!.IsInsideBounds(cache.GlobalPosition) || !activeArena.IsWorldPosExplored(cache.GlobalPosition))) continue;
                        Vector2 cacheXZ = new(cache.GlobalPosition.X, cache.GlobalPosition.Z);
                        if (!inDungeon && !WorldMapService.IsWorldXZExplored(cacheXZ))
                        {
                            continue;
                        }
                        Vector2 cp = centerPx + (cacheXZ - playerXZ) * pxPerMeter;
                        if (rect.Grow(-4f).HasPoint(cp))
                        {
                            DrawRect(new Rect2(cp - new Vector2(4f, 3f), new Vector2(8f, 6f)), new Color(0.05f, 0.08f, 0.12f, 0.95f), true);
                            DrawRect(new Rect2(cp - new Vector2(4f, 3f), new Vector2(8f, 6f)), UiThemeHelper.CraftedCyan, false, 1.4f);
                        }
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("seita_shrines"))
                {
                    if (n is SeitaShrine3D shrine && IsInstanceValid(shrine) && shrine.IsReady)
                    {
                        if (inDungeon && (!activeArena!.IsInsideBounds(shrine.GlobalPosition) || !activeArena.IsWorldPosExplored(shrine.GlobalPosition))) continue;
                        Vector2 shrineXZ = new(shrine.GlobalPosition.X, shrine.GlobalPosition.Z);
                        if (!inDungeon && !WorldMapService.IsWorldXZExplored(shrineXZ))
                        {
                            continue;
                        }
                        Vector2 sp = centerPx + (shrineXZ - playerXZ) * pxPerMeter;
                        if (rect.Grow(-4f).HasPoint(sp))
                        {
                            WorldMapService.DrawPoiGlyph(this, sp, MapPoiKind.SacredStones, SeitaShrine3D.GetBlessingAccentColor(shrine.Kind), 4.4f);
                        }
                    }
                }

                if (!inDungeon)
                {
                    foreach (Node n in tree.GetNodesInGroup("cursed_cairns"))
                    {
                        if (n is CursedCairnEvent3D cairn && IsInstanceValid(cairn) && !cairn.IsPurifiedForActiveHero)
                        {
                            Vector2 cairnXZ = new(cairn.GlobalPosition.X, cairn.GlobalPosition.Z);
                            if (!WorldMapService.IsWorldXZExplored(cairnXZ))
                            {
                                continue;
                            }
                            Vector2 cp = centerPx + (cairnXZ - playerXZ) * pxPerMeter;
                            if (rect.Grow(-4f).HasPoint(cp))
                            {
                                WorldMapService.DrawPoiGlyph(this, cp, MapPoiKind.BossGate, new Color(1.0f, 0.26f, 0.30f), 4.8f);
                            }
                        }
                    }
                }

                foreach (Node n in tree.GetNodesInGroup("world_loot_drops"))
                {
                    if (n is LootPickup3D { Kind: LootDropKind.Equipment, Item: { } item } drop && IsInstanceValid(drop))
                    {
                        if (inDungeon && (!activeArena!.IsInsideBounds(drop.GlobalPosition) || !activeArena.IsWorldPosExplored(drop.GlobalPosition))) continue;
                        Vector2 p = centerPx + (new Vector2(drop.GlobalPosition.X, drop.GlobalPosition.Z) - playerXZ) * pxPerMeter;
                        if (rect.Grow(-3f).HasPoint(p))
                        {
                            Color col = UiThemeHelper.GetRarityColor(item.Rarity);
                            DrawCircle(p, item.Rarity >= ItemRarity.Legendary ? 4.2f : 2.8f, col);
                        }
                    }
                }

                // 4. Live Enemy Radar Dots (strictly within 50m detection radius & fog-explored inside rifts!)
                int playerLvl = GameSession.Instance?.ActiveCharacter?.Level ?? 1;
                float radarSq = WorldMapService.EnemyRadarRadiusMeters * WorldMapService.EnemyRadarRadiusMeters;
                foreach (Node n in tree.GetNodesInGroup("damageable_enemies"))
                {
                    if (n is EnemyAgent3D enemy && IsInstanceValid(enemy) && enemy.IsAlive && enemy.Archetype != EnemyArchetype.TrainingDummy)
                    {
                        if (inDungeon && !activeArena!.IsInsideBounds(enemy.GlobalPosition))
                        {
                            continue;
                        }
                        if (!inDungeon && ChallengeDungeonArena3D.ArenaHalfExtent > 0f && ChallengeDungeonService.IsInsideDungeonBounds(enemy.GlobalPosition))
                        {
                            continue;
                        }

                        bool isDungeonBoss = enemy.HasMeta("challenge_dungeon_boss");
                        if (inDungeon)
                        {
                            if (isDungeonBoss && !activeArena!.BossSanctumDiscovered)
                            {
                                continue;
                            }
                            if (!isDungeonBoss && !activeArena!.IsWorldPosExplored(enemy.GlobalPosition))
                            {
                                continue;
                            }
                        }

                        Vector2 enemyXZ = new(enemy.GlobalPosition.X, enemy.GlobalPosition.Z);
                        if (!isDungeonBoss && enemyXZ.DistanceSquaredTo(playerXZ) > radarSq)
                        {
                            continue;
                        }

                        Vector2 p = centerPx + (enemyXZ - playerXZ) * pxPerMeter;
                        if (!rect.Grow(-3f).HasPoint(p))
                        {
                            continue;
                        }

                        if (enemy.Archetype == EnemyArchetype.VornaGateWarden)
                        {
                            WorldMapService.DrawPoiGlyph(this, p, MapPoiKind.BossGate, new Color(1f, 0.25f, 0.28f), 5.5f);
                        }
                        else if (isDungeonBoss || enemy.IsRareMonster)
                        {
                            WorldMapService.DrawPoiGlyph(this, p, MapPoiKind.SacredStones, UiThemeHelper.GoldAccent, 5.2f);
                        }
                        else if (enemy.DropTier == EnemyDropTier.EliteGeneral)
                        {
                            WorldMapService.DrawPoiGlyph(this, p, MapPoiKind.SacredStones, new Color(0.45f, 0.90f, 1.0f), 4.0f);
                        }
                        else
                        {
                            int diff = enemy.EnemyLevel - playerLvl;
                            Color dotCol = diff >= 4
                                ? new Color(1.0f, 0.24f, 0.24f)
                                : diff >= 2
                                    ? new Color(1.0f, 0.58f, 0.20f)
                                    : new Color(0.92f, 0.42f, 0.36f);
                            DrawCircle(p, 2.5f, dotCol);
                        }
                    }
                }
            }

            // 5. Deathstone Beacon & Custom Golden Waypoint Pin (Overworld only)
            if (!inDungeon && PlayerDeathstone3D.ActiveDeathstone is { } stone && IsInstanceValid(stone))
            {
                Vector2 stoneXZ = new(stone.GlobalPosition.X, stone.GlobalPosition.Z);
                Vector2 p = ClampToRadarEdge(centerPx, (stoneXZ - playerXZ) * pxPerMeter, rect.Size * 0.5f - new Vector2(8f, 8f));
                DrawCircle(p, 5.2f, new Color(0.04f, 0.08f, 0.12f, 0.95f));
                DrawCircle(p, 3.8f, new Color(0.40f, 0.92f, 1.0f));
            }

            if (WorldMapService.CustomWaypointXZ is { } wp &&
                (!inDungeon || (activeArena is not null && activeArena.IsInsideBounds(new Vector3(wp.X, 0f, wp.Y)))))
            {
                Vector2 p = ClampToRadarEdge(centerPx, (wp - playerXZ) * pxPerMeter, rect.Size * 0.5f - new Vector2(8f, 8f));
                DrawDashedLine(centerPx, p, new Color(1.0f, 0.84f, 0.28f, 0.80f), 1.8f, 5.0f);
                Vector2[] pin =
                {
                    p + new Vector2(0f, -5.5f),
                    p + new Vector2(4.5f, 0f),
                    p + new Vector2(0f, 5.5f),
                    p + new Vector2(-4.5f, 0f)
                };
                DrawCircle(p, 6.2f, new Color(0.06f, 0.05f, 0.02f, 0.92f));
                DrawColoredPolygon(pin, UiThemeHelper.GoldAccent);
            }

            // 7. Camera View Cone & Player Directional Arrow at Center
            if (ThirdPersonCameraRig.Instance is { } camRig)
            {
                Vector3 cf = camRig.ForwardFlat;
                Vector2 camDir2D = new Vector2(cf.X, cf.Z).Normalized();
                Vector2 leftRay = camDir2D.Rotated(Mathf.DegToRad(-28f)) * 28f;
                Vector2 rightRay = camDir2D.Rotated(Mathf.DegToRad(28f)) * 28f;
                DrawColoredPolygon(
                    new[] { centerPx, centerPx + leftRay, centerPx + rightRay },
                    new Color(0.95f, 0.88f, 0.62f, 0.14f));
            }

            Vector2 heroDir = Vector2.Up;
            if (player is not null)
            {
                Vector3 ff = player.FacingForwardFlat;
                if (new Vector2(ff.X, ff.Z).LengthSquared() > 0.001f)
                {
                    heroDir = new Vector2(ff.X, ff.Z).Normalized();
                }
            }

            Vector2 perp = new(-heroDir.Y, heroDir.X);
            Vector2[] arrow =
            {
                centerPx + heroDir * 7.5f,
                centerPx - heroDir * 5.0f + perp * 4.8f,
                centerPx - heroDir * 2.5f,
                centerPx - heroDir * 5.0f - perp * 4.8f
            };
            DrawCircle(centerPx, 8.2f, new Color(0.05f, 0.05f, 0.07f, 0.85f));
            DrawColoredPolygon(arrow, new Color(1.0f, 0.92f, 0.45f));

            // 8. Ornate Compass Bezel, 50m Enemy Detection Ring, Corner Rivets & Cardinal Plaques
            float radarRingPx = WorldMapService.EnemyRadarRadiusMeters * pxPerMeter;
            if (radarRingPx > 14f && radarRingPx < MathF.Min(rect.Size.X, rect.Size.Y) * 0.48f)
            {
                DrawArc(centerPx, radarRingPx, 0f, Mathf.Tau, 36, new Color(0.95f, 0.84f, 0.48f, 0.16f), 1.0f, true);
            }

            DrawRect(rect, UiThemeHelper.BronzeBorder, false, 2.0f);
            DrawRect(rect.Grow(-3f), new Color(0.95f, 0.82f, 0.48f, 0.30f), false, 1.0f);
            DrawCircle(new Vector2(5f, 5f), 1.8f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(rect.Size.X - 5f, 5f), 1.8f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(5f, rect.Size.Y - 5f), 1.8f, UiThemeHelper.PaleGoldText);
            DrawCircle(new Vector2(rect.Size.X - 5f, rect.Size.Y - 5f), 1.8f, UiThemeHelper.PaleGoldText);

            Font font = ThemeDB.FallbackFont;
            DrawCircle(new Vector2(centerPx.X, 10f), 7.5f, new Color(0.04f, 0.045f, 0.065f, 0.92f));
            DrawArc(new Vector2(centerPx.X, 10f), 7.5f, 0f, Mathf.Tau, 14, UiThemeHelper.GoldAccent, 1.2f);
            DrawString(font, new Vector2(centerPx.X - 4f, 14f), "N", HorizontalAlignment.Left, -1f, 11, UiThemeHelper.GoldAccent);
            DrawString(font, new Vector2(centerPx.X - 3.5f, rect.Size.Y - 5f), "S", HorizontalAlignment.Left, -1f, 10, UiThemeHelper.PaleGoldText);
            DrawString(font, new Vector2(5f, centerPx.Y + 4f), "W", HorizontalAlignment.Left, -1f, 10, UiThemeHelper.PaleGoldText);
            DrawString(font, new Vector2(rect.Size.X - 13f, centerPx.Y + 4f), "E", HorizontalAlignment.Left, -1f, 10, UiThemeHelper.PaleGoldText);
        }

        private static Vector2 ClampToRadarEdge(Vector2 center, Vector2 offsetPx, Vector2 halfBounds)
        {
            float scaleX = MathF.Abs(offsetPx.X) > halfBounds.X ? halfBounds.X / MathF.Abs(offsetPx.X) : 1f;
            float scaleY = MathF.Abs(offsetPx.Y) > halfBounds.Y ? halfBounds.Y / MathF.Abs(offsetPx.Y) : 1f;
            float scale = MathF.Min(scaleX, scaleY);
            return center + offsetPx * scale;
        }
    }
}
